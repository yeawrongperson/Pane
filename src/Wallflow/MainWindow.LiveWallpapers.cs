using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Wallflow.Core;

namespace Wallflow;

public sealed partial class MainWindow
{
    private LiveWallpaperCatalog? _liveCatalog;
    private LiveWallpaperService? _liveWallpapers;
    private bool _loadingAudioOutputs;
    private Task<IReadOnlyList<AudioOutput>>? _readingAudioOutputs;
    private bool _checkedLiveWallpaperSupport;

    private WallpaperMode EditorWallpaperMode => WallpaperModeBar.SelectedItem == LiveModeItem ? WallpaperMode.Live
        : WallpaperModeBar.SelectedItem == SlideshowModeItem ? WallpaperMode.Slideshow : WallpaperMode.Static;

    private void InitializeLiveWallpapers()
    {
        _liveCatalog = new(SettingsFolder);
        _liveWallpapers = new(_liveCatalog, SettingsFolder, DispatcherQueue, _startupPreferenceStore.Load().LiveAudioOutputId);
        try { _liveCatalog.ReloadImports(); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        LiveWallpaperBox.ItemsSource = _liveCatalog.All;
        UpdateLiveAudioOutputs([new AudioOutput(null, "Windows default output")]);
        LiveAudioOutputBox.DropDownOpened += (_, _) => _ = RefreshLiveAudioOutputsAsync();
    }

    private static string DescribeWallpaperModes(WallpaperSetup setup)
    {
        var categories = new List<string>();
        var slideshows = setup.MonitorProfiles.Count(profile => profile.Enabled && profile.Mode == WallpaperMode.Slideshow);
        var live = setup.MonitorProfiles.Count(profile => profile.Enabled && profile.Mode == WallpaperMode.Live);
        if (slideshows > 0) categories.Add(slideshows == 1 ? "1 slideshow" : $"{slideshows} slideshows");
        if (live > 0) categories.Add($"{live} live");
        return categories.Count == 0 ? "Static" : string.Join(", ", categories);
    }

    private void WallpaperModeBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (_updatingEditor || _selected is null) return;
        if (EditorWallpaperMode != WallpaperMode.Slideshow) _folderScans.Cancel(_selected.Id);
        if (EditorWallpaperMode == WallpaperMode.Live)
        {
            if (LiveWallpaperBox.SelectedItem is null) LiveWallpaperBox.SelectedIndex = 0;
            _ = RefreshLiveAudioOutputsAsync();
        }
        CommitEditorToProfile();
        UpdateWallpaperModePanels();
        var profile = Profile(_selected);
        SetPreview(EditorWallpaperMode == WallpaperMode.Live ? LivePreview(profile.LiveWallpaperId) : WallpaperPath(profile));
        ValidationText.Text = "";
        RenderMonitors();
    }

    private void UpdateWallpaperModePanels()
    {
        var mode = EditorWallpaperMode;
        StaticPanel.Visibility = mode == WallpaperMode.Static ? Visibility.Visible : Visibility.Collapsed;
        SlideshowPanel.Visibility = mode == WallpaperMode.Slideshow ? Visibility.Visible : Visibility.Collapsed;
        var live = mode == WallpaperMode.Live;
        LivePanel.Visibility = live ? Visibility.Visible : Visibility.Collapsed;
        LiveActions.Visibility = live ? Visibility.Visible : Visibility.Collapsed;
        WallpaperLayoutOptions.Visibility = live ? Visibility.Collapsed : Visibility.Visible;
        StopLiveButton.Visibility = live && _selected is not null && _liveWallpapers?.IsPlaying(_selected.Id) == true
            ? Visibility.Visible : Visibility.Collapsed;
        var preset = LiveWallpaperBox.SelectedItem as LiveWallpaperPreset;
        LiveWallpaperDescription.Text = preset?.Description ?? "";
        LiveCustomizeButton.IsEnabled = preset?.ControlsFile is not null;
        LiveAudioOutputBox.IsEnabled = preset?.AudioEnabled == true;
        if (live && _liveWallpapers is not null && !_checkedLiveWallpaperSupport)
        {
            _checkedLiveWallpaperSupport = true;
            _ = CheckLiveWallpaperSupportAsync();
        }
        if (live && _readingAudioOutputs is null && LiveAudioOutputBox.Items.Count <= 2) _ = RefreshLiveAudioOutputsAsync();
    }

    private void LiveWallpaperBox_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_updatingEditor || _selected is null || EditorWallpaperMode != WallpaperMode.Live) return;
        CommitEditorToProfile();
        UpdateWallpaperModePanels();
        SetPreview(LivePreview(Profile(_selected).LiveWallpaperId));
        ValidationText.Text = "";
        RenderMonitors();
    }

    private async Task RefreshLiveAudioOutputsAsync()
    {
        if (_readingAudioOutputs is not null) return;
        _readingAudioOutputs = Task.Run(LoopbackAudio.ListOutputs);
        try
        {
            var outputs = await _readingAudioOutputs;
            if (!_exitRequested) UpdateLiveAudioOutputs(outputs);
        }
        finally { _readingAudioOutputs = null; }
    }

    private void UpdateLiveAudioOutputs(IReadOnlyList<AudioOutput> outputs)
    {
        var outputId = _startupPreferenceStore.Load().LiveAudioOutputId;
        var items = outputs.ToList();
        var selected = items.FirstOrDefault(item => item.Id == outputId);
        if (selected is null)
        {
            selected = new AudioOutput(outputId, "Previously selected output (disconnected)");
            items.Add(selected);
        }
        if (LiveAudioOutputBox.ItemsSource is IEnumerable<AudioOutput> current && current.SequenceEqual(items) &&
            Equals(LiveAudioOutputBox.SelectedItem, selected)) return;
        _loadingAudioOutputs = true;
        try
        {
            LiveAudioOutputBox.ItemsSource = items;
            LiveAudioOutputBox.SelectedItem = selected;
        }
        finally { _loadingAudioOutputs = false; }
    }

    private void LiveAudioOutputBox_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_loadingAudioOutputs || LiveAudioOutputBox.SelectedItem is not AudioOutput output) return;
        var preferences = _startupPreferenceStore.Load();
        if (_startupPreferenceStore.TrySave(preferences with { LiveAudioOutputId = output.Id }))
        {
            _liveWallpapers?.SetAudioOutput(output.Id);
            return;
        }
        UpdateLiveAudioOutputs(LiveAudioOutputBox.Items.OfType<AudioOutput>().ToArray());
        SetWallpaperFeedback("Pane couldn't save the audio output.", success: false);
    }

    private string? LivePreview(string? id)
    {
        if (_liveCatalog?.Find(id) is not { ThumbnailFile: { } thumbnail } preset) return null;
        try { return _liveCatalog.PathFor(preset, thumbnail); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return null; }
    }

    private Task StartLiveWallpaperAsync(MonitorInfo monitor, MonitorWallpaperProfile profile, CancellationToken token = default)
    {
        var preset = _liveCatalog?.Find(profile.LiveWallpaperId) ?? throw new InvalidOperationException("Choose a live wallpaper.");
        profile.LiveWallpaperSettings ??= [];
        profile.LiveWallpaperSettings.TryGetValue(preset.Id, out var values);
        if (preset.Source == LiveWallpaperSource.Html && preset.ControlsFile is not null)
        {
            try
            {
                values = _liveCatalog!.GetControls(preset).Where(control => control.Type is not ("label" or "button"))
                    .ToDictionary(control => control.Key, control => values?.GetValueOrDefault(control.Key, control.Value) ?? control.Value);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
            {
                // A missing or invalid control file should not stop the wallpaper from loading.
            }
        }
        return _liveWallpapers!.PlayAsync(monitor, preset, values, token);
    }

    private async Task RestoreLiveWallpapersAsync(IEnumerable<MonitorInfo>? displays = null)
    {
        if (_liveWallpapers is null) return;
        var setupId = Setups.ActiveSetup.Id;
        foreach (var monitor in (displays ?? _displayList).ToArray())
        {
            if (Setups.ActiveSetup.Id != setupId) return;
            var profile = Profile(monitor);
            if (profile.Mode != WallpaperMode.Live || !profile.Enabled || _liveWallpapers.IsPlaying(monitor.Id)) continue;
            try { await StartLiveWallpaperAsync(monitor, profile); }
            catch (OperationCanceledException) { return; }
            catch (Exception exception) when (IsLiveWallpaperFailure(exception))
            {
                if (_selected?.Id == monitor.Id) SetWallpaperFeedback(exception.Message, success: false);
            }
        }
        UpdateWallpaperModePanels();
    }

    private async void StopLive_Click(object sender, RoutedEventArgs args)
    {
        if (_selected is null || !ApplyButton.IsEnabled) return;
        var monitor = _selected;
        _liveWallpapers?.Stop(monitor.Id);
        Profile(monitor).Mode = WallpaperMode.Static;
        SelectMonitor(monitor);
        await SaveSetupStateAsync();
        if (_selected?.Id == monitor.Id) SetWallpaperFeedback("Live wallpaper stopped", success: true);
        UpdateSetupPresentation();
    }

    private static bool IsLiveWallpaperFailure(Exception exception)
        => exception is COMException or Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException or TimeoutException;

    private async Task CheckLiveWallpaperSupportAsync()
    {
        try { await _liveWallpapers!.CheckReadinessAsync(); }
        catch (Exception exception) when (IsLiveWallpaperFailure(exception))
        {
            PaneDiagnostics.Failure("Live wallpaper support check", exception);
            if (!_exitRequested && EditorWallpaperMode == WallpaperMode.Live && string.IsNullOrEmpty(ValidationText.Text))
                SetWallpaperFeedback(exception.Message, success: false);
        }
    }

    private void SetWallpaperFeedback(string message, bool success)
    {
        ValidationText.Foreground = new SolidColorBrush(success ? ColorHelper.FromArgb(255, 116, 221, 164) : ColorHelper.FromArgb(255, 255, 123, 134));
        ValidationText.Text = message;
    }

    private async void LiveCustomize_Click(object sender, RoutedEventArgs args)
    {
        if (_selected is null || _liveCatalog is null || _liveWallpapers is null ||
            LiveWallpaperBox.SelectedItem is not LiveWallpaperPreset preset) return;

        var monitor = _selected;
        var profile = Profile(monitor);
        var setupId = Setups.ActiveSetup.Id;
        IReadOnlyList<LiveWallpaperControl> controls;
        try { controls = _liveCatalog.GetControls(preset); }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            SetWallpaperFeedback("Pane couldn't load the wallpaper controls.", success: false);
            return;
        }
        if (!controls.Any(control => control.Type != "label"))
        {
            SetWallpaperFeedback("This wallpaper doesn't provide customizable settings.", success: false);
            return;
        }
        profile.LiveWallpaperSettings ??= [];
        profile.LiveWallpaperSettings.TryGetValue(preset.Id, out var saved);
        var editor = new LiveWallpaperSettingsEditor(controls, saved,
            control => _liveWallpapers.SendCommandAsync(monitor.Id, preset, control.Key, control.Value));
        var result = await editor.ShowAsync(RootGrid.XamlRoot, preset.Title, MonitorDisplayName(monitor), LivePreview(preset.Id));
        if (result != ContentDialogResult.Primary || Setups.ActiveSetup.Id != setupId) return;
        profile.LiveWallpaperSettings[preset.Id] = editor.Values;
        var effective = controls.Where(control => control.Type is not ("label" or "button")).ToDictionary(
            control => control.Key, control => editor.Values.GetValueOrDefault(control.Key, control.Value));
        await _liveWallpapers.UpdateOptionsAsync(monitor.Id, preset, effective, effective);
        await SaveSetupStateAsync();
    }
}
