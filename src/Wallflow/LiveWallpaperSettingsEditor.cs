using System.Globalization;
using System.Text.Json;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Wallflow;

internal sealed class LiveWallpaperSettingsEditor : Grid
{
    private readonly List<Section> _sections = [];
    private readonly ColumnDefinition _navigationColumn = new();
    private readonly ListView _navigation = new() { SelectionMode = ListViewSelectionMode.Single };
    private readonly ComboBox _compactNavigation = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly Grid _cards = new() { RowSpacing = 12, ColumnSpacing = 12 };
    private readonly ScrollViewer _scroll;
    private readonly Func<LiveWallpaperControl, Task> _runCommand;
    private readonly Func<Dictionary<string, JsonElement>, Task> _preview;
    private readonly TextBlock _status = new() { Text = "Changes preview immediately. Done keeps them; Cancel restores your previous settings.",
        TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new(0, 0, 0, 10) };
    private readonly Brush _mutedText = (Brush)Application.Current.Resources["SecondaryTextBrush"];
    private readonly Brush _borderBrush = (Brush)Application.Current.Resources["BorderBrush"];
    private int _selectedSection = -1;
    private int _columnCount;
    private Window? _window;
    private ContentDialogResult _closeResult;

    internal Window? SettingsWindow => _window;
    public bool IsOpen => _window is not null;

    public void Activate()
    {
        if (_window is null) return;
        if (_window.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter) presenter.Restore();
        _window.AppWindow.Show();
        _window.Activate();
    }

    public void Close(bool save = false)
    {
        if (_window is null) return;
        _closeResult = save ? ContentDialogResult.Primary : ContentDialogResult.None;
        _window.Close();
    }

    public Dictionary<string, JsonElement> Values { get; }

    public LiveWallpaperSettingsEditor(IReadOnlyList<LiveWallpaperControl> controls, Dictionary<string, JsonElement>? saved,
        Func<LiveWallpaperControl, Task> runCommand, Func<Dictionary<string, JsonElement>, Task> preview)
    {
        Values = saved is null ? [] : new(saved);
        _runCommand = runCommand;
        _preview = preview;
        foreach (var control in controls)
        {
            if (control.Type == "label")
                _sections.Add(new(SectionTitle(control), []));
            else
            {
                if (_sections.Count == 0) _sections.Add(new("General", []));
                _sections[^1].Controls.Add(control);
            }
        }

        // Open on audio, the adjustment most commonly shared by these wallpapers.
        var audio = _sections.FindIndex(section => section.Title == "Audio");
        if (audio > 0)
        {
            var section = _sections[audio];
            _sections.RemoveAt(audio);
            _sections.Insert(0, section);
        }

        ColumnDefinitions.Add(_navigationColumn);
        ColumnDefinitions.Add(new());
        RowDefinitions.Add(new() { Height = GridLength.Auto });
        RowDefinitions.Add(new() { Height = GridLength.Auto });
        RowDefinitions.Add(new());
        SetColumnSpan(_status, 2);
        Children.Add(_status);
        SetRow(_navigation, 1);
        _navigation.Margin = new(0, 0, 16, 0);
        SetRowSpan(_navigation, 2);
        SetColumnSpan(_compactNavigation, 2);
        SetRow(_compactNavigation, 1);
        _compactNavigation.Margin = new(0, 0, 0, 12);
        AutomationProperties.SetName(_navigation, "Wallpaper settings categories");
        AutomationProperties.SetName(_compactNavigation, "Wallpaper settings category");
        foreach (var section in _sections)
        {
            _navigation.Items.Add(new ListViewItem
            {
                Content = new TextBlock { Text = section.Title, TextWrapping = TextWrapping.Wrap },
                MinHeight = 40
            });
            _compactNavigation.Items.Add(section.Title);
        }

        _scroll = new ScrollViewer
        {
            Content = _cards,
            Padding = new(0, 0, 12, 2),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        SetRow(_scroll, 2);
        SetColumn(_scroll, 1);
        Children.Add(_navigation);
        Children.Add(_compactNavigation);
        Children.Add(_scroll);

        _navigation.SelectionChanged += (_, _) => SelectSection(_navigation.SelectedIndex);
        _compactNavigation.SelectionChanged += (_, _) => SelectSection(_compactNavigation.SelectedIndex);
        SizeChanged += (_, args) => ArrangeSettings(args.NewSize.Width);
        ArrangeSettings(0);
        SelectSection(0);
    }

    public async Task<ContentDialogResult> ShowAsync(XamlRoot root, string title, string display, string? thumbnail,
        string? credits = null, string? creditsUrl = null, Window? placementReference = null)
    {
        var closed = new TaskCompletionSource<ContentDialogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var window = _window = new Window { Title = $"Customize {title} - {display}" };
        var page = new Grid
        {
            Padding = new(24), RowSpacing = 18,
            Background = (Brush)Application.Current.Resources["BackgroundBrush"],
            RequestedTheme = ElementTheme.Dark
        };
        page.RowDefinitions.Add(new() { Height = GridLength.Auto });
        page.RowDefinitions.Add(new());
        page.RowDefinitions.Add(new() { Height = GridLength.Auto });
        page.Children.Add(CreateTitle(title, display, thumbnail, credits, creditsUrl));
        SetRow(this, 1);
        page.Children.Add(this);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right };
        var reset = new Button { Content = "Reset all", Name = "ResetWallpaperSettings" };
        reset.Click += (_, _) =>
        {
            Values.Clear();
            BuildCards();
            Preview();
        };
        var cancel = new Button { Content = "Cancel", Name = "CancelWallpaperSettings" };
        cancel.Click += (_, _) => Close();
        var done = new Button { Content = "Done", Name = "SaveWallpaperSettings", Style = (Style)Application.Current.Resources["JellyAccentButtonStyle"] };
        done.Click += (_, _) => Close(save: true);
        actions.Children.Add(reset);
        actions.Children.Add(cancel);
        actions.Children.Add(done);
        SetRow(actions, 2);
        page.Children.Add(actions);
        page.KeyDown += (_, args) =>
        {
            if (!args.Handled && args.Key == Windows.System.VirtualKey.Escape) { args.Handled = true; Close(); }
        };
        window.Content = page;
        var area = DisplayArea.GetFromWindowId(placementReference?.AppWindow.Id ?? window.AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        var scale = root.RasterizationScale;
        var width = Math.Min(area.Width, (int)Math.Ceiling(980 * scale));
        var height = Math.Min(area.Height, (int)Math.Ceiling(760 * scale));
        var origin = placementReference?.AppWindow.Position ?? new Windows.Graphics.PointInt32(area.X, area.Y);
        window.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(
            Math.Clamp(origin.X + 36, area.X, Math.Max(area.X, area.X + area.Width - width)),
            Math.Clamp(origin.Y + 36, area.Y, Math.Max(area.Y, area.Y + area.Height - height)), width, height));
        void UpdateMinimumSize()
        {
            if (window.AppWindow.Presenter is not OverlappedPresenter presenter) return;
            var work = DisplayArea.GetFromWindowId(window.AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
            var dpi = page.XamlRoot?.RasterizationScale ?? scale;
            var minimumWidth = Math.Min(work.Width, (int)Math.Ceiling(480 * dpi));
            var minimumHeight = Math.Min(work.Height, (int)Math.Ceiling(440 * dpi));
            if (presenter.PreferredMinimumWidth != minimumWidth) presenter.PreferredMinimumWidth = minimumWidth;
            if (presenter.PreferredMinimumHeight != minimumHeight) presenter.PreferredMinimumHeight = minimumHeight;
        }
        page.SizeChanged += (_, _) => { if (_window is not null) UpdateMinimumSize(); };
        System.Drawing.Icon? icon = null;
        try
        {
            if (Environment.ProcessPath is { } path) icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
            if (icon is not null) window.AppWindow.SetIcon(Win32Interop.GetIconIdFromIcon(icon.Handle));
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException) { }
        window.Closed += (_, _) =>
        {
            _window = null;
            icon?.Dispose();
            closed.TrySetResult(_closeResult);
        };
        UpdateMinimumSize();
        window.Activate();
        return await closed.Task;
    }

    private static FrameworkElement CreateTitle(string title, string display, string? thumbnail, string? credits, string? creditsUrl)
    {
        var header = new Grid { ColumnSpacing = 20 };
        header.ColumnDefinitions.Add(new());
        header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var text = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = title, FontSize = 25, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = display, FontSize = 13, TextWrapping = TextWrapping.Wrap,
            Foreground = (Brush)Application.Current.Resources["SecondaryTextBrush"] });
        if (credits is not null)
        {
            text.Children.Add(new TextBlock { Text = credits, FontSize = 12, TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)Application.Current.Resources["SecondaryTextBrush"] });
            if (creditsUrl is not null) text.Children.Add(new HyperlinkButton
                { Content = "Original project and license", NavigateUri = new Uri(creditsUrl), FontSize = 12, Padding = new(0) });
        }
        header.Children.Add(text);
        if (File.Exists(thumbnail))
        {
            var preview = new Border
            {
                Width = 108, Height = 60, CornerRadius = new(8),
                Child = new Image { Source = new BitmapImage(new Uri(thumbnail!)), Stretch = Stretch.UniformToFill }
            };
            SetColumn(preview, 1);
            header.Children.Add(preview);
            header.SizeChanged += (_, args) => preview.Visibility = args.NewSize.Width >= 360 ? Visibility.Visible : Visibility.Collapsed;
        }
        return header;
    }

    private void SelectSection(int index)
    {
        if (index < 0 || index >= _sections.Count || index == _selectedSection) return;
        _selectedSection = index;
        _navigation.SelectedIndex = index;
        _compactNavigation.SelectedIndex = index;
        BuildCards();
        _scroll.ChangeView(null, 0, null, disableAnimation: true);
    }

    private void BuildCards()
    {
        _cards.Children.Clear();
        if (_selectedSection < 0) return;
        foreach (var control in _sections[_selectedSection].Controls)
        {
            var value = Values.GetValueOrDefault(control.Key, control.Value);
            _cards.Children.Add(CreateCard(control, value));
        }
        PositionCards();
    }

    private void ArrangeSettings(double width)
    {
        var sidebar = width >= 705;
        _navigationColumn.Width = new(sidebar ? 170 : 0);
        _navigation.Visibility = sidebar ? Visibility.Visible : Visibility.Collapsed;
        _compactNavigation.Visibility = sidebar ? Visibility.Collapsed : Visibility.Visible;
        var columns = width - _navigationColumn.Width.Value >= 535 ? 2 : 1;
        if (_columnCount == columns) return;
        _columnCount = columns;
        _cards.ColumnDefinitions.Clear();
        for (var index = 0; index < columns; index++) _cards.ColumnDefinitions.Add(new());
        PositionCards();
    }

    private void PositionCards()
    {
        _cards.RowDefinitions.Clear();
        for (var index = 0; index < _cards.Children.Count; index++)
        {
            if (index % _columnCount == 0) _cards.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var card = (FrameworkElement)_cards.Children[index];
            SetRow(card, index / _columnCount);
            SetColumn(card, index % _columnCount);
        }
    }

    private Border CreateCard(LiveWallpaperControl control, JsonElement value)
    {
        var card = new Grid { RowSpacing = 6 };
        card.RowDefinitions.Add(new() { Height = GridLength.Auto });
        card.RowDefinitions.Add(new());
        card.RowDefinitions.Add(new() { Height = GridLength.Auto });

        var heading = new Grid { ColumnSpacing = 12 };
        heading.ColumnDefinitions.Add(new());
        heading.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        heading.Children.Add(new TextBlock { Text = control.Label, FontSize = 14, FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
        if (control.Type != "button") card.Children.Add(heading);

        var input = CreateInput(control, value, heading);
        SetRow(input, control.Type == "checkbox" ? 0 : 2);
        if (control.Type == "checkbox")
        {
            SetColumn(input, 1);
            heading.Children.Add(input);
        }
        else card.Children.Add(input);

        if (!string.IsNullOrWhiteSpace(control.Help))
        {
            var help = new TextBlock { Text = control.Help, Foreground = _mutedText, FontSize = 12, TextWrapping = TextWrapping.Wrap };
            SetRow(help, 1);
            card.Children.Add(help);
            AutomationProperties.SetHelpText(input, control.Help);
        }

        return new Border
        {
            Background = (Brush)Application.Current.Resources["SurfaceBrush"],
            BorderBrush = _borderBrush,
            BorderThickness = new(1),
            CornerRadius = new(12),
            Padding = new(14, 11, 14, 10),
            Child = card
        };
    }

    private FrameworkElement CreateInput(LiveWallpaperControl control, JsonElement value, Grid heading)
    {
        void Change<T>(T next)
        {
            Values[control.Key] = JsonSerializer.SerializeToElement(next);
            Preview();
        }
        FrameworkElement input;
        switch (control.Type)
        {
            case "checkbox":
                var toggle = new ToggleSwitch { MinWidth = 0, IsOn = value.ValueKind == JsonValueKind.True, OnContent = "", OffContent = "" };
                toggle.Toggled += (_, _) => Change(toggle.IsOn);
                input = toggle;
                break;
            case "slider":
                var readout = new TextBlock { Foreground = _mutedText, FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
                SetColumn(readout, 1);
                heading.Children.Add(readout);
                var slider = new Slider
                {
                    Minimum = control.Minimum,
                    Maximum = control.Maximum,
                    StepFrequency = control.Step,
                    IsThumbToolTipEnabled = false,
                    Value = value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) ? number : control.Value.GetDouble()
                };
                readout.Text = slider.Value.ToString(CultureInfo.CurrentCulture);
                slider.ValueChanged += (_, _) =>
                {
                    readout.Text = slider.Value.ToString(CultureInfo.CurrentCulture);
                    Change(slider.Value);
                };
                input = slider;
                break;
            case "dropdown":
            case "folderDropdown":
                var folder = control.Type == "folderDropdown";
                var combo = new ComboBox { ItemsSource = control.Choices, HorizontalAlignment = HorizontalAlignment.Stretch };
                if (folder) combo.SelectedItem = value.ValueKind == JsonValueKind.String ? value.GetString() : control.Value.GetString();
                else combo.SelectedIndex = value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var index) ? index : control.Value.GetInt32();
                combo.SelectionChanged += (_, _) =>
                {
                    if (folder)
                    {
                        if (combo.SelectedItem is string file) Change(file);
                    }
                    else if (combo.SelectedIndex >= 0) Change(combo.SelectedIndex);
                };
                input = combo;
                break;
            case "color":
                input = CreateColorInput(control, value, Change);
                break;
            case "button":
                var button = new Button { Content = control.Label };
                button.Click += async (_, _) =>
                {
                    try { await _runCommand(control); }
                    catch (Exception exception) when (MainWindow.IsLiveWallpaperFailure(exception)) { ShowPreviewFailure(exception); }
                };
                input = button;
                break;
            default:
                input = new TextBlock();
                break;
        }
        AutomationProperties.SetName(input, control.Label);
        return input;
    }

    private async void Preview()
    {
        try { await _preview(new(Values)); }
        catch (Exception exception) when (MainWindow.IsLiveWallpaperFailure(exception)) { ShowPreviewFailure(exception); }
    }

    private void ShowPreviewFailure(Exception exception)
    {
        PaneDiagnostics.Failure("Previewing wallpaper settings", exception);
        _status.Text = "Pane couldn't preview this change. Try again or cancel to restore your settings.";
    }

    private static Button CreateColorInput(LiveWallpaperControl control, JsonElement value, Action<string> change)
    {
        var hex = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        if (hex is null || hex.Length != 7 || !uint.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
            rgb = uint.Parse(control.Value.GetString()!.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var picker = new ColorPicker
        {
            Color = ColorHelper.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb),
            IsAlphaEnabled = false,
            IsHexInputVisible = true,
            IsColorSliderVisible = true
        };
        var swatch = new Border { Width = 24, Height = 16, CornerRadius = new(3), Background = new SolidColorBrush(picker.Color) };
        var code = new TextBlock { Text = $"#{rgb:X6}" };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(swatch);
        row.Children.Add(code);
        picker.ColorChanged += (_, args) =>
        {
            var color = args.NewColor;
            swatch.Background = new SolidColorBrush(color);
            code.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
            change(code.Text.ToLowerInvariant());
        };
        return new Button { Content = row, Flyout = new Flyout { Content = picker } };
    }

    private static string SectionTitle(LiveWallpaperControl control) => control.Label switch
    {
        "Music and bass" or "Music visualizer" or "System audio" => "Audio",
        "Optional kick accents" => "Kick accents",
        "City and atmosphere" => "City and weather",
        "Rain on the viewing glass" => "Glass and rain",
        "Preview and diagnostics" => "Test lighting",
        _ => control.Label
    };

    private sealed record Section(string Title, List<LiveWallpaperControl> Controls);
}
