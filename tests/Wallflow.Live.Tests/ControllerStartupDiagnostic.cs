using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Wallflow.Core;

namespace Wallflow;

// Diagnostic only: no saved user configuration, wallpaper navigation, audio,
// installation, update checks, or desktop placement. Hosts stay invisible.
public static class ControllerStartupDiagnostic
{
    private static readonly string Root = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath!)!, "controller-diagnostic-data");
    private static readonly List<DesktopWallpaperWindow> Hosts = [];
    private static readonly List<CoreWebView2Controller> Controllers = [];
    private static System.Windows.Forms.Form? _fallbackHost;

    [STAThread]
    public static void Main()
    {
        Directory.CreateDirectory(Root);
        File.WriteAllText(Path.Combine(Root, "result.txt"), "Pane controller-creation diagnostic\n");
        Log("BEFORE WinRT initialization");
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Log("BEFORE Application.Start");
        Application.Start(parameters =>
        {
            try
            {
                Log("INSIDE Application.Start");
                SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
                _ = new DiagnosticApp();
                Log("Diagnostic application constructed");
            }
            catch (Exception error) { Log("APPLICATION CONSTRUCTION FAILED: " + error); Environment.ExitCode = 1; Application.Current?.Exit(); }
        });
    }

    private sealed class DiagnosticApp : App
    {
        public DiagnosticApp() : base(new SingleInstanceActivationCoordinator(), PaneStartupOptions.Parse(["--smoke-test"]),
            new PaneStartupPreferenceStore(Path.Combine(Root, "preferences.json")))
        {
            UnhandledException += (_, args) =>
            {
                Log("XAML EXCEPTION: " + args.Exception);
                args.Handled = true;
                Environment.ExitCode = 1; Exit();
            };
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            Log("OnLaunched: constructing offscreen Grid");
            var content = new Grid();
            var window = new Window { Title = "Pane controller diagnostic", Content = content };
            window.AppWindow.Move(new(-24000, -24000));
            content.Loaded += async (_, _) =>
            {
                try { await RunAsync(); }
                catch (Exception error) { Log("DIAGNOSTIC FAILED: " + error); Environment.ExitCode = 1; }
                finally
                {
                    foreach (var controller in Controllers)
                        try { controller.Close(); } catch { }
                    foreach (var host in Hosts) host.Dispose();
                    _fallbackHost?.Dispose();
                    Log("Diagnostic complete. No saved settings or desktop wallpapers were changed.");
                    window.Close(); Exit();
                }
            };
            window.Activate();
        }
    }

    private static void Log(string text) => File.AppendAllText(Path.Combine(Root, "result.txt"),
        DateTimeOffset.Now.ToString("O") + " " + text + Environment.NewLine);

    private static string Context(nint window = 0) =>
        $"thread={GetCurrentThreadId()} apartment={Thread.CurrentThread.GetApartmentState()} sync={SynchronizationContext.Current?.GetType().FullName ?? "none"} " +
        $"threadDpi=0x{GetThreadDpiAwarenessContext():X} threadAwareness={GetAwarenessFromDpiAwarenessContext(GetThreadDpiAwarenessContext())} " +
        (window == 0 ? "" : $"windowDpi=0x{GetWindowDpiAwarenessContext(window):X} windowAwareness={GetAwarenessFromDpiAwarenessContext(GetWindowDpiAwarenessContext(window))} DPI={GetDpiForWindow(window)}");

    private static T UnderContext<T>(nint context, Func<T> start)
    {
        var previous = SetThreadDpiAwarenessContext(context);
        if (previous == 0) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        try { Log("CONTROLLED REQUEST: " + Context()); return start(); }
        finally { SetThreadDpiAwarenessContext(previous); }
    }

    private static async Task RunAsync()
    {
        Log($"Windows={Environment.OSVersion.Version}; process={Environment.ProcessId}; SDK={typeof(CoreWebView2Environment).Assembly.FullName}");
        Log($"Executable={Environment.ProcessPath}; runtime base={AppContext.BaseDirectory}");
        if (Environment.GetCommandLineArgs().Contains("--update-location-only"))
        {
            var program = PaneProgramLocation.DirectoryFor(Environment.ProcessPath);
            // This isolated executable is not registered. Use its real directory
            // as the installation fixture while keeping the real bundled runtime.
            var legacy = string.Equals(program.TrimEnd('\\'), AppContext.BaseDirectory.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            var installed = PaneProgramLocation.IsInstalled(program, Environment.ProcessPath);
            var helper = PaneProgramLocation.UpdateHelperFor(Environment.ProcessPath);
            Log($"BUNDLED LOCATION CHECK: program={program}; legacy fixture classification={legacy}; corrected fixture classification={installed}; helper={helper}; helperExists={File.Exists(helper)}.");
            if (!installed || !File.Exists(helper)) throw new InvalidOperationException("Bundled updater program/helper location check failed.");
            Log(legacy ? "RESULT: program/helper resolution passed; this run did not reproduce the legacy runtime-directory mismatch."
                : "RESULT: legacy extracted-runtime misclassification reproduced; corrected program-directory classification and actual helper lookup passed.");
            return;
        }
        using var tray = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application, Text = "Pane controller diagnostic", Visible = true
        };
        var capturedContext = GetThreadDpiAwarenessContext();
        Log("BEFORE ENVIRONMENT: " + Context());
        var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: Path.Combine(Root, "browser"),
            options: new CoreWebView2EnvironmentOptions
            {
                AdditionalBrowserArguments = $"--enable-logging --log-file=\"{Path.Combine(Root, "browser.log")}\""
            });
        Log("AFTER ENVIRONMENT: " + Context() + "; runtime=" + environment.BrowserVersionString);
        DesktopWallpaperWindow.DesktopLayer layer;
        try
        {
            layer = DesktopWallpaperWindow.FindLayer();
            Log($"Native desktop parent found; raised={layer.Raised}.");
        }
        catch (InvalidOperationException error)
        {
            Log($"Desktop parent unavailable: {error.Message} Using an isolated offscreen parent instead; this does not test Explorer attachment.");
            _fallbackHost = UnderContext(new nint(-4), () =>
            {
                var host = new System.Windows.Forms.Form
                {
                    ShowInTaskbar = false, StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                    Location = new System.Drawing.Point(-24000, -24000), ClientSize = new System.Drawing.Size(640, 360)
                };
                _ = host.Handle;
                return host;
            });
            layer = new(_fallbackHost.Handle, 0);
        }
        var reproduced = false;
        nint? firstControllerContext = null;
        for (var index = 0; index < 3; index++)
        {
            // Yield between displays as normal scene navigation does. This also
            // records the DPI context restored by WinUI's dispatcher callback.
            await Task.Delay(100);
            Log($"BEFORE HOST {index + 1}: " + Context());
            var host = new DesktopWallpaperWindow(layer);
            Hosts.Add(host);
            host.Place(new System.Drawing.Rectangle(System.Windows.Forms.SystemInformation.VirtualScreen.Left - 1024,
                -24000, 640, 360));
            host.Show();
            Log($"BEFORE CONTROLLER {index + 1}: " + Context(host.Handle));
            var requestContext = GetThreadDpiAwarenessContext();
            try
            {
                var controller = await environment.CreateCoreWebView2ControllerAsync(host.Handle).WaitAsync(TimeSpan.FromSeconds(15));
                Controllers.Add(controller);
                controller.IsVisible = false;
                firstControllerContext ??= requestContext;
                Log($"BASELINE CONTROLLER {index + 1} CREATED: " + Context(host.Handle) +
                    $" browserProcess={controller.CoreWebView2.BrowserProcessId}");
                controller.CoreWebView2.ProcessFailed += (_, failure) =>
                    Log($"BROWSER PROCESS FAILURE: {failure.ProcessFailedKind}; {failure.Reason}; exit=0x{failure.ExitCode:X8}");
            }
            catch (Exception error)
            {
                Log($"BASELINE CONTROLLER {index + 1} FAILED: {error}");
                if ((uint)error.HResult != 0x8007139F) throw;
                reproduced = true;
                var referenceContext = GetWindowDpiAwarenessContext(host.Handle);
                Log($"CONTROLLED COMPARISON: same environment and host; window DPI=0x{referenceContext:X}, failing request DPI=0x{requestContext:X}; first successful request DPI=0x{firstControllerContext ?? capturedContext:X}.");
                foreach (var comparison in new[] { ("window A1", referenceContext), ("baseline B1", requestContext),
                    ("window A2", referenceContext), ("baseline B2", requestContext) })
                {
                    try
                    {
                        var request = UnderContext(comparison.Item2, () => environment.CreateCoreWebView2ControllerAsync(host.Handle));
                        var controller = await request.WaitAsync(TimeSpan.FromSeconds(15));
                        Controllers.Add(controller); controller.IsVisible = false;
                        Log($"CONTROLLED {comparison.Item1} CONTROLLER {index + 1} CREATED: " + Context(host.Handle) +
                            $" browserProcess={controller.CoreWebView2.BrowserProcessId}");
                    }
                    catch (Exception compared) { Log($"CONTROLLED {comparison.Item1} CONTROLLER {index + 1} FAILED: {compared}"); }
                }
            }
        }
        Log(reproduced ? "RESULT: invalid-state failure reproduced. Compare baseline and controlled requests above."
            : "RESULT: invalid-state failure NOT reproduced. This run does not establish its cause.");
    }

    [DllImport("user32")] private static extern nint GetThreadDpiAwarenessContext();
    [DllImport("user32", SetLastError = true)] private static extern nint SetThreadDpiAwarenessContext(nint context);
    [DllImport("user32")] private static extern nint GetWindowDpiAwarenessContext(nint window);
    [DllImport("user32")] private static extern int GetAwarenessFromDpiAwarenessContext(nint context);
    [DllImport("user32")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("kernel32")] private static extern uint GetCurrentThreadId();
}
