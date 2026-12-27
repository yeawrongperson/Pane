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
    private LiveWallpaperRuntime _liveRuntime = new();
    private bool _liveRuntimeUpdated;
    private bool _savedLiveNeedsUpdate;
    private bool _savedLiveUpdateOffered;
    private bool _offeringSavedLiveUpdate;
    private bool _windowActive;
    private bool _loadingAudioOutputs;
    private Task<IReadOnlyList<AudioOutput>>? _readingAudioOutputs;
    private bool _checkedLiveWallpaperSupport;
    private bool _customizingLiveWallpaper;
    private Task? _liveCustomizationTask;
    private CancellationTokenSource? _liveCustomizationCancellation;
    private LiveWallpaperSettingsEditor? _liveSettingsEditor;
    private string? _liveSettingsMonitorId;
    private string? _liveSettingsPresetId;
    private string? _liveSettingsSetupId;

    private WallpaperMode EditorWallpaperMode => WallpaperModeBar.SelectedItem == LiveModeItem ? WallpaperMode.Live
        : WallpaperModeBar.SelectedItem == SlideshowModeItem ? WallpaperMode.Slideshow : WallpaperMode.Static;

    private void InitializeLiveWallpapers()
    {
        _liveCatalog = new(SettingsFolder);
        Activated += LiveRuntime_WindowActivated;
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
            if (LiveWallpaperBox.SelectedItem is null && LiveWallpaperBox.Items.Count > 0) LiveWallpaperBox.SelectedIndex = 0;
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
        LiveCustomizeButton.IsEnabled = ApplyButton.IsEnabled && preset?.ControlsFile is not null && (!_customizingLiveWallpaper || _liveSettingsEditor?.IsOpen == true);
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

    /// <summary>
    /// Offers to install or update WebView2 before a live wallpaper is applied. Returns false when the wallpaper
    /// can't start. Someone who keeps an older version can still try it.
    /// </summary>
    private async Task<bool> PrepareLiveRuntimeAsync(MonitorInfo monitor, CancellationToken token)
    {
        if (!_liveRuntime.NeedsUpdate) return true;
        void Explain(string message) { if (_selected?.Id == monitor.Id) SetWallpaperFeedback(message, success: false); }
        var missing = _liveRuntime.IsMissing;
        var accepted = await AskToUpdateLiveRuntimeAsync(missing);
        token.ThrowIfCancellationRequested();
        if (!accepted)
        {
            if (missing) Explain(_liveRuntime.Explanation);
            return !missing;
        }
        if (_selected?.Id == monitor.Id) SetWallpaperFeedback(missing ? "Installing WebView2…" : "Updating WebView2…", success: true);
        var problem = await UpdateLiveRuntimeAsync(token);
        token.ThrowIfCancellationRequested();
        if (problem is not null) Explain(problem);
        else _liveRuntimeUpdated = true;
        return problem is null;
    }

    private async Task<string?> UpdateLiveRuntimeAsync(CancellationToken token)
    {
        if (await _liveRuntime.UpdateAsync(token) is { } problem) return problem;
        return _liveWallpapers is null || await _liveWallpapers.UseUpdatedRuntimeAsync(token) ? null
            : "WebView2 was updated. Exit Pane from the notification area and open it again to use it.";
    }

    private async Task<bool> AskToUpdateLiveRuntimeAsync(bool missing)
    {
        var dialog = CreateDialog(missing ? "Install WebView2?" : "Update WebView2?", new TextBlock
        {
            Text = $"Live wallpapers need {(missing ? "" : "a newer version of ")}Microsoft Edge WebView2. Pane can download it from Microsoft and install it now.\n\n" +
                "This needs an internet connection, and Windows may ask for permission. Photos and slideshows work without it.",
            TextWrapping = TextWrapping.Wrap
        }, missing ? "Install now" : "Update now");
        dialog.CloseButtonText = "Not now";
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    /// <summary>
    /// Offers the update once when a saved live wallpaper couldn't start without it, for example after a portable
    /// update of Pane. Waits until someone opens the window, and brings the saved wallpapers back afterwards.
    /// </summary>
    private async Task OfferSavedLiveUpdateAsync()
    {
        if (!_savedLiveNeedsUpdate || _savedLiveUpdateOffered || _offeringSavedLiveUpdate || !_windowActive ||
            _exitRequested || _setupChanges > 0 || RootGrid.XamlRoot is null || !SavedLiveWallpaperIsWaiting()) return;
        _offeringSavedLiveUpdate = true;
        try
        {
            if (_liveRuntime.NeedsUpdate)
            {
                var accepted = await AskToUpdateLiveRuntimeAsync(_liveRuntime.IsMissing);
                _savedLiveUpdateOffered = true;
                if (!accepted) return;
                ShowSetupStatus("Preparing WebView2 for your live wallpaper…", showUndo: false);
                if (await UpdateLiveRuntimeAsync(_updateLifetime.Token) is { } problem)
                {
                    ShowSetupStatus(problem, showUndo: false);
                    return;
                }
            }
            _savedLiveNeedsUpdate = false;
            await RestoreLiveWallpapersAsync();
        }
        catch (OperationCanceledException) { }
        // Another prompt can already be open. The offer returns the next time that the window is activated.
        catch (Exception exception) when (IsLiveWallpaperFailure(exception)) { PaneDiagnostics.Failure("Offering the WebView2 update", exception); }
        finally { _offeringSavedLiveUpdate = false; }
    }

    // The Setup can change between the failed start and the offer.
    private bool SavedLiveWallpaperIsWaiting()
        => _liveWallpapers is not null && _profiles.Any(profile =>
            profile is { Mode: WallpaperMode.Live, Enabled: true, LiveWallpaperStopped: false } && !_liveWallpapers.IsPlaying(profile.MonitorId) &&
            _displayList.Any(monitor => string.Equals(monitor.Id, profile.MonitorId, StringComparison.OrdinalIgnoreCase)));

    private async void LiveRuntime_WindowActivated(object sender, WindowActivatedEventArgs args)
    {
        _windowActive = args.WindowActivationState != WindowActivationState.Deactivated;
        await OfferSavedLiveUpdateAsync();
    }

    private async Task StartLiveWallpaperAsync(MonitorInfo monitor, MonitorWallpaperProfile profile, CancellationToken token = default)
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
        await _liveWallpapers!.PlayAsync(monitor, preset, values, token);
        profile.LiveWallpaperStopped = false;
    }

    private async Task RestoreLiveWallpapersAsync(IEnumerable<MonitorInfo>? displays = null)
    {
        if (_liveWallpapers is null) return;
        var setupId = Setups.ActiveSetup.Id;
        var recoveries = new List<(MonitorInfo Monitor, MonitorWallpaperProfile Profile, string? PresetId)>();
        foreach (var monitor in (displays ?? _displayList).ToArray())
        {
            if (_exitRequested || _setupChanges > 0 || Setups.ActiveSetup.Id != setupId) return;
            var profile = Profile(monitor);
            if (profile.Mode != WallpaperMode.Live || profile.LiveWallpaperStopped || !profile.Enabled || _liveWallpapers.IsPlaying(monitor.Id)) continue;
            try { await StartLiveWallpaperAsync(monitor, profile); }
            catch (OperationCanceledException) { return; }
            catch (Exception exception) when (IsLiveWallpaperFailure(exception))
            {
                PaneDiagnostics.Failure($"Restoring saved {profile.LiveWallpaperId} on {monitor.FriendlyName}", exception);
                if (LiveWallpaperStartPolicy.IsTransientFailure(exception))
                    recoveries.Add((monitor, profile, profile.LiveWallpaperId));
                // An old WebView2 can also create its environment and then fail in a later step.
                _savedLiveNeedsUpdate |= exception is LiveWallpaperRuntimeException || _liveRuntime.NeedsUpdate;
                if (exception is LiveWallpaperRuntimeException)
                {
                    ShowSetupStatus("A saved live wallpaper needs Microsoft Edge WebView2. Select its display and choose Apply.", showUndo: false);
                }
                if (_selected?.Id == monitor.Id) SetWallpaperFeedback(exception.Message, success: false);
            }
        }
        await Task.WhenAll(recoveries.Select(async saved =>
        {
            bool Current() => !_exitRequested && _setupChanges == 0 && Setups.ActiveSetup.Id == setupId &&
                _profiles.Contains(saved.Profile) && _displayList.Any(display => display.Id == saved.Monitor.Id) &&
                saved.Profile.Mode == WallpaperMode.Live && saved.Profile.Enabled && !saved.Profile.LiveWallpaperStopped &&
                saved.Profile.LiveWallpaperId == saved.PresetId && !_liveWallpapers.IsPlaying(saved.Monitor.Id);
            try
            {
                await LiveWallpaperStartPolicy.RetrySavedAsync(async () =>
                {
                    PaneDiagnostics.Record($"Retrying saved {saved.PresetId} on {saved.Monitor.FriendlyName} after startup.");
                    await StartLiveWallpaperAsync(saved.Monitor, saved.Profile, _updateLifetime.Token);
                    if (_selected?.Id == saved.Monitor.Id) SetWallpaperFeedback("Saved live wallpaper restored", success: true);
                }, Current, _updateLifetime.Token);
            }
            catch (OperationCanceledException) { }
            catch (Exception exception) when (IsLiveWallpaperFailure(exception))
            {
                PaneDiagnostics.Failure($"Restoring saved {saved.PresetId} after delayed retries", exception);
                if (!_exitRequested && Setups.ActiveSetup.Id == setupId)
                {
                    ShowSetupStatus("A saved live wallpaper couldn't start. Select its display and try Apply.", showUndo: false);
                    if (_selected?.Id == saved.Monitor.Id) SetWallpaperFeedback(exception.Message, success: false);
                }
            }
        }));
        if (_exitRequested) return;
        UpdateWallpaperModePanels();
        // Not awaited, because an open prompt must not hold up startup.
        _ = OfferSavedLiveUpdateAsync();
    }

    private async void StopLive_Click(object sender, RoutedEventArgs args)
    {
        if (_selected is null || !ApplyButton.IsEnabled) return;
        var monitor = _selected;
        var setupId = Setups.ActiveSetup.Id;
        await CloseLiveCustomizationAsync(monitorId: monitor.Id);
        if (_exitRequested || Setups.ActiveSetup.Id != setupId) return;
        _liveWallpapers?.Stop(monitor.Id);
        Profile(monitor).LiveWallpaperStopped = true;
        if (_selected?.Id == monitor.Id) SelectMonitor(monitor);
        await SaveSetupStateAsync();
        if (_selected?.Id == monitor.Id) SetWallpaperFeedback("Live wallpaper stopped", success: true);
        UpdateSetupPresentation();
    }

    internal static bool IsLiveWallpaperFailure(Exception exception)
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
        => await OpenLiveCustomizationAsync();

    private async Task OpenLiveCustomizationAsync()
    {
        while (_liveCustomizationTask is { IsCompleted: false })
        {
            if (_liveSettingsEditor?.IsOpen == true && _selected?.Id == _liveSettingsMonitorId &&
                (LiveWallpaperBox.SelectedItem as LiveWallpaperPreset)?.Id == _liveSettingsPresetId && Setups.ActiveSetup.Id == _liveSettingsSetupId)
            {
                _liveSettingsEditor.Activate();
                return;
            }
            await CloseLiveCustomizationAsync();
        }
        if (_exitRequested || _selected is null) return;
        var cancellation = new CancellationTokenSource();
        _liveCustomizationCancellation = cancellation;
        _customizingLiveWallpaper = true;
        LiveCustomizeButton.IsEnabled = false;
        var task = CustomizeLiveWallpaperAsync(cancellation.Token);
        _liveCustomizationTask = task;
        try { await task; }
        catch (OperationCanceledException) { }
        catch (Exception exception) when (IsLiveWallpaperFailure(exception))
        {
            PaneDiagnostics.Failure("Wallpaper customization window", exception);
            if (!_exitRequested) SetWallpaperFeedback("Pane couldn't finish changing the wallpaper settings.", success: false);
        }
        finally
        {
            cancellation.Dispose();
            if (ReferenceEquals(_liveCustomizationTask, task))
            {
                _liveCustomizationTask = null;
                _liveCustomizationCancellation = null;
                _liveSettingsEditor = null;
                _liveSettingsMonitorId = _liveSettingsPresetId = _liveSettingsSetupId = null;
                _customizingLiveWallpaper = false;
                if (!_exitRequested) UpdateWallpaperModePanels();
            }
        }
    }

    private async Task CloseLiveCustomizationAsync(bool save = false, string? monitorId = null, string? presetId = null)
    {
        if (monitorId is not null && monitorId != _liveSettingsMonitorId || presetId is not null && presetId != _liveSettingsPresetId) return;
        var task = _liveCustomizationTask;
        if (task is null) return;
        if (_liveSettingsEditor is null) _liveCustomizationCancellation?.Cancel();
        else if (_liveSettingsEditor.IsOpen)
        {
            if (!save) _liveCustomizationCancellation?.Cancel();
            _liveSettingsEditor.Close(save);
        }
        try { await task; }
        catch (OperationCanceledException) { }
        catch (Exception exception) when (IsLiveWallpaperFailure(exception)) { PaneDiagnostics.Failure("Closing wallpaper customization", exception); }
    }

    private void ValidateLiveCustomizationContext()
    {
        if (_liveSettingsEditor?.IsOpen != true || _setupManager is null) return;
        var profile = Setups.ActiveSetup.MonitorProfiles.FirstOrDefault(profile => profile.MonitorId == _liveSettingsMonitorId);
        if (_exitRequested || Setups.ActiveSetup.Id != _liveSettingsSetupId || profile?.Mode != WallpaperMode.Live ||
            profile.LiveWallpaperId != _liveSettingsPresetId || !_displayList.Any(display => display.Id == _liveSettingsMonitorId))
        {
            _liveCustomizationCancellation?.Cancel();
            _liveSettingsEditor.Close();
        }
    }

    private async Task CustomizeLiveWallpaperAsync(CancellationToken cancellation)
    {
        if (_selected is null || _liveCatalog is null || _liveWallpapers is null ||
            LiveWallpaperBox.SelectedItem is not LiveWallpaperPreset preset) return;

        var monitor = _selected;
        var profile = Profile(monitor);
        var setupId = Setups.ActiveSetup.Id;
        _liveSettingsMonitorId = monitor.Id;
        _liveSettingsPresetId = preset.Id;
        _liveSettingsSetupId = setupId;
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
        Dictionary<string, JsonElement> Effective(IReadOnlyDictionary<string, JsonElement>? values)
            => controls.Where(control => control.Type is not ("label" or "button")).ToDictionary(
                control => control.Key, control => values?.GetValueOrDefault(control.Key, control.Value) ?? control.Value);
        var original = Effective(saved);
        var previousPlayback = _liveWallpapers.CapturePlayback(monitor.Id);
        var startedPreview = !_liveWallpapers.IsPlaying(monitor.Id, preset);
        LiveWallpaperService.PlaybackSnapshot? previewPlayback = null;
        var committed = false;
        bool CurrentContext() => !_exitRequested && Setups.ActiveSetup.Id == setupId &&
            Setups.ActiveSetup.MonitorProfiles.Contains(profile) && profile.Mode == WallpaperMode.Live &&
            profile.LiveWallpaperId == preset.Id && _displayList.Any(display => display.Id == monitor.Id);
        var previews = new LiveWallpaperOptionsQueue(original, (changes, effective) =>
            !cancellation.IsCancellationRequested && CurrentContext()
                ? _liveWallpapers.UpdateOptionsAsync(monitor.Id, preset, changes, effective)
                : Task.CompletedTask);
        try
        {
            if (startedPreview)
                await _liveWallpapers.PlayAsync(monitor, preset, original, cancellation);
            previewPlayback = _liveWallpapers.CapturePlayback(monitor.Id);
            if (cancellation.IsCancellationRequested || !CurrentContext()) return;
            var editor = _liveSettingsEditor = new LiveWallpaperSettingsEditor(controls, saved,
                async control =>
                {
                    await previews.FlushAsync();
                    if (!cancellation.IsCancellationRequested && CurrentContext())
                        await _liveWallpapers.SendCommandAsync(monitor.Id, preset, control.Key, control.Value);
                }, values => previews.UpdateAsync(Effective(values)));
            using var registration = cancellation.Register(() => DispatcherQueue.TryEnqueue(() => editor.Close()));
            var show = editor.ShowAsync(RootGrid.XamlRoot, preset.Title, MonitorDisplayName(monitor), LivePreview(preset.Id),
                preset.Credits, preset.CreditsUrl, this);
            UpdateWallpaperModePanels();
            var result = await show;
            await previews.FlushAsync();
            if (result != ContentDialogResult.Primary || cancellation.IsCancellationRequested || !CurrentContext()) return;
            var effective = Effective(editor.Values);
            await _liveWallpapers.UpdateOptionsAsync(monitor.Id, preset, effective, effective);
            if (cancellation.IsCancellationRequested || !CurrentContext()) return;
            profile.LiveWallpaperSettings[preset.Id] = new(editor.Values);
            profile.LiveWallpaperStopped = false;
            await SaveSetupStateAsync();
            committed = true;
        }
        finally
        {
            // A main-window action can replace the renderer while this window is closing.
            // Restore only our own playback instance, never a newer wallpaper or Setup.
            if (!committed && !_exitRequested && Setups.ActiveSetup.Id == setupId && previewPlayback is not null)
            {
                try { await previews.FlushAsync(); }
                catch (Exception exception) when (IsLiveWallpaperFailure(exception)) { PaneDiagnostics.Failure("Finishing wallpaper previews", exception); }
                if (_liveWallpapers.IsCurrentPlayback(previewPlayback))
                {
                    await _liveWallpapers.UpdateOptionsAsync(monitor.Id, preset, original, original);
                    if (startedPreview && _liveWallpapers.IsCurrentPlayback(previewPlayback))
                    {
                        _liveWallpapers.Stop(monitor.Id);
                        if (previousPlayback is not null && _displayList.Any(display => display.Id == monitor.Id))
                            await _liveWallpapers.PlayAsync(previousPlayback.Monitor, previousPlayback.Preset, previousPlayback.Values);
                    }
                }
            }
        }
    }
}
