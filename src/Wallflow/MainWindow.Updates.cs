using System.Diagnostics;
using System.Net.Http;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;
using Wallflow.Core;

namespace Wallflow;

public sealed partial class MainWindow
{
#if PANE_UPDATE_TEST_BUILD
    private static readonly HttpClient UpdateHttp = LocalUpdateFeedHandler.CreateClient();
#else
    private static readonly HttpClient UpdateHttp = new() { Timeout = Timeout.InfiniteTimeSpan };
#endif
    private readonly CancellationTokenSource _updateLifetime = new();
    private CancellationTokenSource? _downloadCancellation;
    private PaneUpdate? _availableUpdate;
    private string? _updateJob;
    private bool _updateBusy;
    private bool _updateDialogOpen;
    private bool _updateHandedOff;
    private PaneUpdateShutdown? _setupShutdown;
    private bool _savingForSetup;

    private async Task ExitForSetupAsync()
    {
        if (_exitRequested || _savingForSetup) return;
        _savingForSetup = true;
        try
        {
            await CloseLiveCustomizationAsync(save: true);
            CommitEditorToProfile();
            if (!await SaveSetupStateAsync())
            {
                ShowAndActivate();
                ShowUpdateNotice("Pane couldn't save your settings. Setup will wait; resolve the save problem before updating.", severity: InfoBarSeverity.Warning);
                return;
            }
            PaneDiagnostics.Record("Saved settings; exiting at Setup's request.");
            ExitFromTray();
        }
        catch (Exception error) { PaneDiagnostics.Failure("Saving Pane before a setup update", error); }
        finally { _savingForSetup = false; }
    }
    private static string CurrentUpdateVersion => typeof(MainWindow).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
        .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().First().InformationalVersion;

    private static bool IsInstalledCopy()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{8D06FCBA-5ACB-46B1-B76E-B84C2911559A}_is1");
        var location = key?.GetValue("InstallLocation") as string;
        // The bundled WinUI runtime can use an extracted AppContext.BaseDirectory.
        // Installation identity belongs to the actual Pane.exe, not that cache.
        return PaneProgramLocation.IsInstalled(location, Environment.ProcessPath);
    }

    private async Task InitializeUpdateChecksAsync()
    {
        await CleanUpdateFilesAsync();
        // A helper that just relaunched Pane may still have its executable open.
        _ = CleanUpdateFilesAfterRelaunchAsync();
        if (!_exitRequested && _startupPreferenceStore.Load().CheckForUpdatesOnLaunch)
            await CheckForUpdatesAsync(manual: false);
    }

    private static async Task CleanUpdateFilesAsync()
    {
        try { await Task.Run(PaneUpdateWorker.CleanAbandonedJobs); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { PaneDiagnostics.Failure("Removing temporary update files", error); }
    }

    private async Task CleanUpdateFilesAfterRelaunchAsync()
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), _updateLifetime.Token);
            // Never clean the current session's download or pending update.
            if (_updateJob is null) await CleanUpdateFilesAsync();
        }
        catch (OperationCanceledException) { }
    }

    private void LoadUpdatePreferences()
    {
        var preferences = _startupPreferenceStore.Load();
        CheckUpdatesToggle.IsOn = preferences.CheckForUpdatesOnLaunch;
        AutoDownloadUpdatesToggle.IsOn = preferences.DownloadUpdatesAutomatically;
        UpdateVersionText.Text = "Installed version: " + CurrentUpdateVersion;
    }

    private void UpdatePreference_Toggled(object sender, RoutedEventArgs args)
    {
        if (_updatingStartupPreference) return;
        _updatingStartupPreference = true;
        try
        {
            if (ReferenceEquals(sender, AutoDownloadUpdatesToggle) && AutoDownloadUpdatesToggle.IsOn) CheckUpdatesToggle.IsOn = true;
            if (!CheckUpdatesToggle.IsOn) AutoDownloadUpdatesToggle.IsOn = false;
            var saved = _startupPreferenceStore.TrySave(_startupPreferenceStore.Load() with
            {
                CheckForUpdatesOnLaunch = CheckUpdatesToggle.IsOn,
                DownloadUpdatesAutomatically = AutoDownloadUpdatesToggle.IsOn
            });
            StartupPreferenceSaveError.Visibility = saved ? Visibility.Collapsed : Visibility.Visible;
            if (!saved) LoadUpdatePreferences();
        }
        finally { _updatingStartupPreference = false; }
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs args)
    {
        PaneMenuButton.Flyout?.Hide();
        await CheckForUpdatesAsync(manual: true);
    }

    private void ShowUpdateNotice(string message, bool action = false, InfoBarSeverity severity = InfoBarSeverity.Informational)
    {
        if (_exitRequested) return;
        UpdateNotice.Message = message;
        UpdateNotice.Severity = severity;
        UpdateNotice.IsOpen = true;
        UpdateActionButton.Visibility = action ? Visibility.Visible : Visibility.Collapsed;
        UpdateActionButton.Content = _updateJob is null ? "View update" : "Restart and install";
    }

    private async Task CheckForUpdatesAsync(bool manual)
    {
        if (_updateBusy || _exitRequested) return;
        if (_updateJob is not null)
        {
            ShowUpdateNotice($"Pane {_availableUpdate!.Version} is ready to install.", action: true);
            return;
        }
        _updateBusy = true;
        CheckUpdatesButton.IsEnabled = false;
        if (manual) ShowUpdateNotice("Checking for updates...");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_updateLifetime.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(25));
            var installed = IsInstalledCopy();
            PaneDiagnostics.Record($"Update check: {(installed ? "installed" : "portable")} copy; program folder {PaneProgramLocation.DirectoryFor(Environment.ProcessPath)}; runtime folder {AppContext.BaseDirectory}.");
            _availableUpdate = await new PaneUpdateClient(UpdateHttp).CheckAsync(CurrentUpdateVersion, installed, timeout.Token);
            if (_exitRequested) return;
            if (_availableUpdate is null)
            {
                if (manual) ShowUpdateNotice("You're using the latest version of Pane.", severity: InfoBarSeverity.Success);
                return;
            }
            ShowUpdateNotice($"Pane {_availableUpdate.Version} is available.", action: true);
        }
        catch (Exception error)
        {
            if (_exitRequested) return;
            PaneDiagnostics.Failure("Checking for Pane updates", error);
            if (manual) ShowUpdateNotice(error is OperationCanceledException
                ? "The update check timed out. Try again when you're connected."
                : error is HttpRequestException ? "Couldn't reach the update service. Check your connection and try again."
                : error.Message, severity: InfoBarSeverity.Warning);
            return;
        }
        finally { _updateBusy = false; CheckUpdatesButton.IsEnabled = true; }
        if (_startupPreferenceStore.Load().DownloadUpdatesAutomatically)
            await DownloadUpdateAsync();
        else
            _trayIcon?.ShowUpdateNotice($"Pane {_availableUpdate.Version} is available. Open Pane to review the update.");
    }

    private async void UpdateAction_Click(object sender, RoutedEventArgs args)
    {
        if (_availableUpdate is null || _updateBusy || _updateDialogOpen || _exitRequested) return;
        _updateDialogOpen = true;
        try
        {
            var ready = _updateJob is not null;
            var dialog = CreateDialog($"Pane {_availableUpdate.Version}", new TextBlock
            {
                Text = ready
                    ? "Pane will save your settings, close, install the update and reopen. Your Setups, wallpaper settings and imported wallpapers will be kept."
                    : $"Download the new version ({_availableUpdate.Size / 1048576d:0} MB)? Your Setups, wallpaper settings and imported wallpapers will be kept.",
                TextWrapping = TextWrapping.Wrap, MaxWidth = 420
            }, ready ? "Restart and install" : "Download update");
            dialog.CloseButtonText = "Later";
            if (await dialog.ShowAsync() != ContentDialogResult.Primary || _exitRequested) return;
            if (ready) await InstallUpdateAsync();
            else await DownloadUpdateAsync();
        }
        catch (Exception error)
        {
            PaneDiagnostics.Failure("Opening the Pane update prompt", error);
            ShowUpdateNotice("Close the open dialog and try the update again.", action: true, severity: InfoBarSeverity.Warning);
        }
        finally { _updateDialogOpen = false; }
    }

    private async Task DownloadUpdateAsync()
    {
        if (_availableUpdate is null || _updateBusy || _exitRequested || _updateJob is not null) return;
        _updateBusy = true; CheckUpdatesButton.IsEnabled = false;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_updateLifetime.Token);
        cancellation.CancelAfter(TimeSpan.FromMinutes(20));
        _downloadCancellation = cancellation;
        string? job = null;
        try
        {
            PaneUpdateWorker.RejectLinks(PaneUpdateWorker.UpdatesRoot);
            job = Path.Combine(PaneUpdateWorker.UpdatesRoot, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(job);
            _updateJob = job;
            using (var lease = new FileStream(Path.Combine(job, "active.lock"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                ShowUpdateNotice($"Downloading Pane {_availableUpdate.Version}...");
                UpdateProgress.Value = 0; UpdateProgress.Visibility = Visibility.Visible;
                CancelUpdateDownloadButton.Visibility = Visibility.Visible;
                await new PaneUpdateClient(UpdateHttp).DownloadAsync(_availableUpdate,
                    Path.Combine(job, _availableUpdate.Installed ? "package.exe" : "package.zip"),
                    new Progress<double>(value => { if (!_exitRequested) UpdateProgress.Value = value; }), cancellation.Token);
            }
            if (_exitRequested) { RemoveUpdateJob(); return; }
            ShowUpdateNotice($"Pane {_availableUpdate.Version} is ready. Restart Pane to install it.", action: true);
            _trayIcon?.ShowUpdateNotice($"Pane {_availableUpdate.Version} is ready. Open Pane when you're ready to install.");
        }
        catch (Exception error)
        {
            RemoveUpdateJob();
            PaneDiagnostics.Failure("Downloading a Pane update", error);
            ShowUpdateNotice(error is OperationCanceledException ? "The update download was cancelled. You can try again."
                : "The update couldn't be downloaded. " + error.Message, action: _availableUpdate is not null, severity: InfoBarSeverity.Warning);
        }
        finally
        {
            _downloadCancellation = null; _updateBusy = false;
            CheckUpdatesButton.IsEnabled = true;
            UpdateProgress.Visibility = Visibility.Collapsed;
            CancelUpdateDownloadButton.Visibility = Visibility.Collapsed;
        }
    }

    private void CancelUpdateDownload_Click(object sender, RoutedEventArgs args) => _downloadCancellation?.Cancel();

    private async Task InstallUpdateAsync()
    {
        if (_updateBusy || _availableUpdate is null || _updateJob is null || _exitRequested) return;
        _updateBusy = true;
        try
        {
            await CloseLiveCustomizationAsync(save: true);
            CommitEditorToProfile();
            if (!await SaveSetupStateAsync()) throw new IOException("Pane couldn't save your settings. Resolve that before installing the update.");
            var helper = PaneProgramLocation.UpdateHelperFor(Environment.ProcessPath);
            if (!File.Exists(helper)) throw new FileNotFoundException("The update helper is missing. Extract the complete portable ZIP or repair the Pane installation.");
            PaneUpdateWorker.RejectLinks(_updateJob);
            var worker = Path.Combine(_updateJob, "worker.exe");
            File.Copy(helper, worker, true);
            using var parent = Process.GetCurrentProcess();
            var start = new ProcessStartInfo(worker) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = _updateJob };
            foreach (var argument in new[] { "--apply-update", Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                parent.StartTime.ToUniversalTime().Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture), Environment.ProcessPath!,
                Path.Combine(_updateJob, _availableUpdate.Installed ? "package.exe" : "package.zip"),
                _availableUpdate.Sha256, _availableUpdate.Version, _availableUpdate.Installed ? "installed" : "portable" }) start.ArgumentList.Add(argument);
            File.Delete(Path.Combine(_updateJob, "ready"));
            using var process = Process.Start(start) ?? throw new IOException("Windows couldn't start the update helper.");
            try
            {
                var ready = Path.Combine(_updateJob, "ready");
                var deadline = DateTime.UtcNow.AddSeconds(15);
                while (!File.Exists(ready))
                {
                    if (process.HasExited || DateTime.UtcNow >= deadline) throw new IOException("The update helper didn't start. Pane will stay open; try again.");
                    await Task.Delay(100, _updateLifetime.Token);
                }
            }
            catch { if (!process.HasExited) process.Kill(); throw; }
            _updateHandedOff = true;
            ExitFromTray();
        }
        catch (Exception error)
        {
            PaneDiagnostics.Failure("Starting the Pane update installer", error);
            ShowUpdateNotice(error.Message, action: true, severity: InfoBarSeverity.Warning);
        }
        finally { _updateBusy = false; }
    }

    private void RemoveUpdateJob()
    {
        if (_updateHandedOff || _updateJob is null) return;
        try { PaneUpdateWorker.DeleteJob(_updateJob); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { PaneDiagnostics.Failure("Cleaning up a Pane update download", error); }
        _updateJob = null;
    }
}
