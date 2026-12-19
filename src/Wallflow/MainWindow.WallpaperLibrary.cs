using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Wallflow.Core;

namespace Wallflow;

public sealed partial class MainWindow
{
    private async Task RemoveWallpaperFromLibraryAsync(LiveWallpaperPreset preset)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = $"Remove {preset.Title}?",
            Content = "This stops the wallpaper wherever it is playing and removes its saved options from your Setups. " +
                "Your original files outside Pane stay untouched. Use Restore removed in the gallery to add the wallpaper back.",
            PrimaryButtonText = "Remove",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || _exitRequested) return;
        await CloseLiveCustomizationAsync(presetId: preset.Id);
        CommitEditorToProfile();
        var snapshots = WallpaperLibraryAssignments.Change(Setups.State, preset.Id);
        // A selected wallpaper may only be a draft while a different scene is still playing.
        // Removing that draft must keep the actual playing scene selected and running.
        foreach (var snapshot in snapshots.Where(snapshot => snapshot.Mode == WallpaperMode.Live &&
            snapshot.Id == preset.Id && _profiles.Contains(snapshot.Profile)))
        {
            if (_liveWallpapers!.CapturePlayback(snapshot.Profile.MonitorId) is not { } playing || playing.Preset.Id == preset.Id) continue;
            snapshot.Profile.Mode = WallpaperMode.Live;
            snapshot.Profile.LiveWallpaperId = playing.Preset.Id;
            snapshot.Profile.LiveWallpaperSettings[playing.Preset.Id] = new(playing.Values);
        }
        if (!await SaveSetupStateAsync())
        {
            foreach (var snapshot in snapshots) snapshot.Restore();
            return;
        }
        try
        {
            _liveWallpapers!.StopWallpaper(preset.Id);
            _liveCatalog!.Remove(preset);
        }
        catch
        {
            foreach (var snapshot in snapshots) snapshot.Restore();
            await SaveSetupStateAsync();
            await RestoreLiveWallpapersAsync();
            throw;
        }
        finally { RefreshWallpaperLibraryView(); }
        ReportLiveImport($"Removed {preset.Title} from the library.", success: true);
    }

    private void RefreshWallpaperLibraryView()
    {
        _updatingEditor = true;
        try { LiveWallpaperBox.ItemsSource = _liveCatalog!.All; }
        finally { _updatingEditor = false; }
        if (_selected is not null) SelectMonitor(_selected);
        else RenderMonitors();
        UpdateSetupPresentation();
        if (SetupPanel.Visibility == Visibility.Visible) RenderSetupCards();
    }

    private async Task RetireLegacyOutpostAsync()
    {
        if (_liveCatalog is null || !_canSaveSetupState) return;
        try
        {
            foreach (var legacy in _liveCatalog.LegacyOutposts().ToArray())
            {
                var snapshots = WallpaperLibraryAssignments.Change(Setups.State, legacy.Id, "northern-lights-outpost-4k");
                if (!await SaveSetupStateAsync())
                {
                    foreach (var snapshot in snapshots) snapshot.Restore();
                    return;
                }
                try { _liveCatalog.Library.RetireImport(legacy.Id); }
                catch
                {
                    foreach (var snapshot in snapshots) snapshot.Restore();
                    await SaveSetupStateAsync();
                    throw;
                }
                PaneDiagnostics.Record($"Replaced {legacy.Title} with the current built-in Outpost; retained its imported files for recovery.");
            }
            _liveCatalog.ReloadImports();
            LiveWallpaperBox.ItemsSource = _liveCatalog.All;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            PaneDiagnostics.Failure("Replacing the legacy Outpost wallpaper", exception);
            ShowSetupStatus("Pane couldn't remove the older Outpost entry. You can retry from its gallery options.", showUndo: false);
        }
    }

    private async Task MigrateLegacyNeonHeightsAsync()
    {
        if (_liveCatalog is null || !_canSaveSetupState) return;
        var snapshots = WallpaperLibraryAssignments.MigrateLegacyNeonHeights(Setups.State);
        if (snapshots.Count == 0) return;
        if (!await SaveSetupStateAsync())
        {
            foreach (var snapshot in snapshots) snapshot.Restore();
            return;
        }
        PaneDiagnostics.Record("Replaced the original Neon Heights with Neon Heights 4K in saved Setups; retained saved options and existing 4K preferences.");
    }

    private async Task UpgradeLegacyFluidAsync()
    {
        if (!_canSaveSetupState) return;
        var snapshots = WallpaperLibraryAssignments.UpgradeLegacyFluid(Setups.State);
        if (snapshots.Count == 0) return;
        if (!await SaveSetupStateAsync())
        {
            foreach (var snapshot in snapshots) snapshot.Restore();
            return;
        }
        PaneDiagnostics.Record("Upgraded legacy Fluid motion settings to smooth neon autoplay; retained palettes and performance choices. Bass remains opt-in.");
    }
}
