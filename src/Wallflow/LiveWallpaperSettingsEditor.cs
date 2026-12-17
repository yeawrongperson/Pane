using System.Globalization;
using System.Text.Json;
using Microsoft.UI;
using Microsoft.UI.Text;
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
    private readonly Brush _mutedText = (Brush)Application.Current.Resources["SecondaryTextBrush"];
    private readonly Brush _borderBrush = (Brush)Application.Current.Resources["BorderBrush"];
    private int _selectedSection = -1;
    private int _columnCount;

    public Dictionary<string, JsonElement> Values { get; }

    public LiveWallpaperSettingsEditor(IReadOnlyList<LiveWallpaperControl> controls, Dictionary<string, JsonElement>? saved,
        Func<LiveWallpaperControl, Task> runCommand)
    {
        Values = saved is null ? [] : new(saved);
        _runCommand = runCommand;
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
        RowDefinitions.Add(new());
        _navigation.Margin = new(0, 0, 16, 0);
        SetRowSpan(_navigation, 2);
        SetColumnSpan(_compactNavigation, 2);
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
        SetRow(_scroll, 1);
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

    public async Task<ContentDialogResult> ShowAsync(XamlRoot root, string title, string display, string? thumbnail)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = CreateTitle(title, display, thumbnail),
            PrimaryButtonText = "Save",
            SecondaryButtonText = "Reset all",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            Content = this
        };
        dialog.Resources["ContentDialogMaxWidth"] = 960d;
        dialog.Resources["ContentDialogMaxHeight"] = 760d;
        dialog.SecondaryButtonClick += (_, args) =>
        {
            args.Cancel = true;
            Values.Clear();
            BuildCards();
        };

        void Fit()
        {
            Width = Math.Clamp(root.Size.Width - 96, 200, 896);
            Height = Math.Clamp(root.Size.Height - 192, 100, 540);
        }

        Fit();
        Windows.Foundation.TypedEventHandler<XamlRoot, XamlRootChangedEventArgs> resize = (_, _) => Fit();
        root.Changed += resize;
        try { return await dialog.ShowAsync(); }
        finally { root.Changed -= resize; }
    }

    private static FrameworkElement CreateTitle(string title, string display, string? thumbnail)
    {
        var header = new Grid { ColumnSpacing = 20 };
        header.ColumnDefinitions.Add(new());
        header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var text = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = title, FontSize = 25, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = display, FontSize = 13, TextWrapping = TextWrapping.Wrap,
            Foreground = (Brush)Application.Current.Resources["SecondaryTextBrush"] });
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
        void Change<T>(T next) => Values[control.Key] = JsonSerializer.SerializeToElement(next);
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
                button.Click += async (_, _) => await _runCommand(control);
                input = button;
                break;
            default:
                input = new TextBlock();
                break;
        }
        AutomationProperties.SetName(input, control.Label);
        return input;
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
