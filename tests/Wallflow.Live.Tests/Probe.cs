using System.Collections;
using System.Drawing;
using System.Reflection;
using System.Text.Json;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Wallflow.Core;
using Forms = System.Windows.Forms;

namespace Wallflow;

// Runs the real service/controllers on an offscreen native host, without changing
// the user's desktop, saved configuration, audio routing, or running Pane instance.
public static class LiveSwitchingProbe
{
    private static readonly string Root = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath!)!, "probe-data");
    [STAThread]
    public static void Main()
    {
        Directory.CreateDirectory(Root);
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(parameters =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new ProbeApp();
        });
    }

    private sealed class ProbeApp() : App(new SingleInstanceActivationCoordinator(), PaneStartupOptions.Parse(["--smoke-test"]),
        new PaneStartupPreferenceStore(Path.Combine(Root, "preferences.json")))
    {
        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            var root = new Grid();
            var window = new Window { Content = root, Title = "Pane offscreen switching test" };
            window.AppWindow.Move(new(-20000, -20000));
            root.Loaded += async (_, _) =>
            {
                try { await RunAsync(); }
                catch (Exception error)
                {
                    File.AppendAllText(Path.Combine(Root, "result.txt"), error + "\n");
                    Environment.ExitCode = 1;
                }
                finally { window.Close(); Exit(); }
            };
            window.Activate();
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static async Task RunAsync()
    {
        File.WriteAllText(Path.Combine(Root, "result.txt"), "Starting real WebView2 switching test\n");
        PaneDiagnostics.Start(Root);
        void Report(string text) => File.AppendAllText(Path.Combine(Root, "result.txt"), text + "\n");
        using var host = new Forms.Form
        {
            ShowInTaskbar = false, StartPosition = Forms.FormStartPosition.Manual,
            Location = new Point(-20000, -20000), ClientSize = new Size(640, 360)
        };
        host.Show();
        var catalog = new LiveWallpaperCatalog(Root);
        LiveWallpaperService? service = null;
        string? openingMonitor = null;
        object? View(string id)
        {
            var playing = (IDictionary)typeof(LiveWallpaperService).GetField("_playing", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(service)!;
            var assignment = playing[id];
            return assignment?.GetType().GetProperty("View")!.GetValue(assignment);
        }
        service = new(catalog, Root, DispatcherQueue.GetForCurrentThread(), null,
            _ => new Rectangle(-20000, -20000, 640, 360), () =>
            {
                if (openingMonitor is not null) Check(View(openingMonitor) is null, "Old renderer overlapped replacement controller creation.");
                return new(host.Handle, 0);
            });
        var first = new MonitorInfo("test-a", "OFFSCREEN-A", "Test A", -20000, -20000, 640, 360, true);
        var second = first with { Id = "test-b", DeviceName = "OFFSCREEN-B", IsPrimary = false };
        var silent = new Dictionary<string, JsonElement>
        {
            ["audioMode"] = JsonSerializer.SerializeToElement(0), ["audioReact"] = JsonSerializer.SerializeToElement(false)
        };
        async Task Play(MonitorInfo monitor, LiveWallpaperPreset preset)
        {
            openingMonitor = monitor.Id;
            try { await service.PlayAsync(monitor, preset, silent); }
            finally { openingMonitor = null; }
            Check(service.IsPlaying(monitor.Id, preset) && View(monitor.Id) is not null, "Replacement didn't commit.");
        }
        try
        {
            foreach (var preset in LiveWallpaperCatalog.Presets.Concat(LiveWallpaperCatalog.Presets.Reverse()))
                await Play(first, preset);
            Report("PASS: all bundled scenes switch directly in both directions without overlapping renderers.");
            await Play(second, LiveWallpaperCatalog.Presets[0]);
            var unaffected = View(second.Id);
            await Play(first, catalog.Find("fluids")!);
            Check(ReferenceEquals(unaffected, View(second.Id)), "Switching one display disturbed another display.");
            service.Stop(first.Id);
            await Play(first, catalog.Find("stormbound-4k")!);
            Check(ReferenceEquals(unaffected, View(second.Id)), "Stopping one display disturbed another display.");
            Report("PASS: Stop/Apply and independent displays.");

            // No browser is this new, so the service has to replace the one that is running.
            var environmentField = typeof(LiveWallpaperService).GetField("_environment", BindingFlags.Instance | BindingFlags.NonPublic)!;
            uint BrowserProcess() => ((Task<Microsoft.Web.WebView2.Core.CoreWebView2Environment>)environmentField.GetValue(service)!).Result
                .GetProcessInfos().Single(item => item.Kind == Microsoft.Web.WebView2.Core.CoreWebView2ProcessKind.Browser).ProcessId is var id ? (uint)id : 0;
            var oldBrowser = BrowserProcess();
            Check(await service.UseUpdatedRuntimeAsync(default) && BrowserProcess() == oldBrowser, "A current browser was replaced.");
            Check(await service.UseUpdatedRuntimeAsync(default, new Version(9999, 0)), "The old browser didn't close.");
            for (var attempt = 0; attempt < 150 && (View(first.Id) is null || View(second.Id) is null); attempt++) await Task.Delay(100);
            Check(View(first.Id) is not null && View(second.Id) is not null && BrowserProcess() != oldBrowser, "The wallpapers didn't move to a new browser.");
            Report("PASS: after a WebView2 update, both displays move to a new browser process by themselves.");

            var cancelled = service.PlayAsync(first, catalog.Find("fluids")!, silent);
            var latest = service.PlayAsync(first, catalog.Find("northern-lights-outpost-4k")!, silent);
            try { await cancelled; throw new Exception("Superseded start wasn't cancelled."); }
            catch (OperationCanceledException) { }
            await latest;
            Check(service.IsPlaying(first.Id, catalog.Find("northern-lights-outpost-4k")!), "Latest request didn't win.");
            var interrupted = service.PlayAsync(first, catalog.Find("fluids")!, silent);
            service.Stop(first.Id);
            try { await interrupted; throw new Exception("Stopped start wasn't cancelled."); }
            catch (OperationCanceledException) { }
            Check(!service.IsPlaying(first.Id), "Stop allowed pending wallpaper to return.");
            await Play(first, catalog.Find("stormbound-4k")!);
            Report("PASS: rapid replacement and Stop during controller initialization, followed by successful Apply.");

            var beforeFailure = service.CapturePlayback(first.Id)!;
            try
            {
                await service.PlayAsync(first, catalog.Find("fluids")! with { EntryFile = "missing-test-page.html" }, silent);
                throw new Exception("Invalid wallpaper unexpectedly started.");
            }
            catch (InvalidOperationException) { }
            for (var attempt = 0; attempt < 80 && View(first.Id) is null; attempt++) await Task.Delay(100);
            Check(service.IsCurrentPlayback(beforeFailure) && View(first.Id) is not null, "Failed replacement didn't restore previous renderer.");
            Report("PASS: failed replacement restores previous wallpaper; no saved settings were changed.");
        }
        finally { service.StopAll(); }
    }
}
