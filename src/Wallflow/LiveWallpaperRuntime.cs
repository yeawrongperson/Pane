using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Web.WebView2.Core;

namespace Wallflow;

/// <summary>Live wallpapers can't start because WebView2 is missing or older than Pane supports.</summary>
internal sealed class LiveWallpaperRuntimeException(string message, Exception innerException) : InvalidOperationException(message, innerException);

/// <summary>Checks the shared WebView2 Runtime and updates it with the setup helper beside Pane.</summary>
internal sealed class LiveWallpaperRuntime(Func<string?>? installedVersion = null, Func<Task<int>>? runUpdate = null)
{
    private readonly Func<string?> _installedVersion = installedVersion ?? FindVersion;
    private readonly Func<Task<int>> _runUpdate = runUpdate ?? RunHelperAsync;
    private Task<int>? _update;

    public bool IsMissing => PaneRuntimePolicy.ParseVersion(_installedVersion()) is null;
    public bool NeedsUpdate => PaneRuntimePolicy.NeedsUpgrade(_installedVersion(), PaneRuntimePolicy.MinimumWebView2);

    public string Explanation => IsMissing
        ? "Live wallpapers need Microsoft Edge WebView2. Select Apply to install it."
        : "Live wallpapers need a newer version of Microsoft Edge WebView2. Select Apply to update it.";

    /// <summary>Returns null when WebView2 is ready, or the reason that it isn't.</summary>
    public async Task<string?> UpdateAsync(CancellationToken token)
    {
        int exitCode;
        try
        {
            // Two displays share one update. Cancelling stops the wait, and the helper still finishes its own work.
            if (_update is not { IsCompleted: false })
            {
                PaneDiagnostics.Record($"Updating WebView2 (installed: {_installedVersion() ?? "missing"}).");
                _update = _runUpdate();
            }
            exitCode = await _update.WaitAsync(token);
        }
        catch (Exception exception) when (exception is IOException or Win32Exception or UnauthorizedAccessException)
        {
            PaneDiagnostics.Failure("Starting the WebView2 update", exception);
            return exception is FileNotFoundException ? exception.Message : "Pane couldn't start the WebView2 update. Run Pane Runtime Setup.exe from Pane's folder.";
        }
        PaneDiagnostics.Record($"WebView2 update finished with {exitCode} (installed: {_installedVersion() ?? "missing"}).");
        if (PaneRuntimePolicy.RequiresRestart(exitCode)) return "Restart Windows to finish updating WebView2, then apply the live wallpaper again.";
        return exitCode == 0 && !NeedsUpdate ? null
            : "WebView2 wasn't updated. Check your internet connection, then select Apply to try again.";
    }

    private static string? FindVersion()
    {
        // Ask the loader first, because it chooses the runtime that Pane will use.
        // Preview channels add their name after the number.
        try { return CoreWebView2Environment.GetAvailableBrowserVersionString()?.Split(' ')[0]; }
        catch (WebView2RuntimeNotFoundException) { return null; }
        catch (Exception exception) when (exception is DllNotFoundException or System.Runtime.InteropServices.COMException)
        {
            return PanePrerequisites.WebView2Version;
        }
    }

    private static async Task<int> RunHelperAsync()
    {
        var helper = PaneProgramLocation.UpdateHelperFor(Environment.ProcessPath);
        if (!File.Exists(helper))
            throw new FileNotFoundException("Pane Runtime Setup.exe is missing from Pane's folder. Extract the complete portable ZIP or repair the Pane installation.");
        using var process = Process.Start(new ProcessStartInfo(helper, "--update-webview2") { UseShellExecute = false })
            ?? throw new IOException("Windows didn't start the setup helper.");
        await process.WaitForExitAsync();
        return process.ExitCode;
    }
}
