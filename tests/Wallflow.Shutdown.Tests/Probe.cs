using System.Reflection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Wallflow.Core;

namespace Wallflow;

// Exercises the actual tray-exit callback while customization is still closing.
// Smoke-test services prevent persistent data, wallpaper or tray changes.
public static class ShutdownProbe
{
    private static readonly string Result = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath!)!, "shutdown-result.txt");

    [STAThread]
    public static void Main()
    {
        File.WriteAllText(Result, "Starting shutdown probe\n");
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(parameters =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new ProbeApp();
        });
        File.AppendAllText(Result, "PASS: application event loop exited after tray shutdown\n");
    }

    private sealed class ProbeApp() : App(new SingleInstanceActivationCoordinator(), PaneStartupOptions.Parse(["--smoke-test"]),
        new PaneStartupPreferenceStore(Path.Combine(AppContext.BaseDirectory, "unused-preferences.json")))
    {
        private MainWindow? _window;
        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            try
            {
                _window = new MainWindow(PaneStartupOptions.Parse(["--smoke-test"]),
                    new PaneStartupPreferenceStore(Path.Combine(AppContext.BaseDirectory, "unused-preferences.json")));
                _window.AppWindow.Move(new(-20000, -20000));
                var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(MainWindow).GetField("_liveCustomizationTask", flags)!.SetValue(_window, pending.Task);
                var exit = typeof(MainWindow).GetMethod("ExitFromTray", flags)!;
                exit.Invoke(_window, null);
                if (!(bool)typeof(MainWindow).GetField("_exitRequested", flags)!.GetValue(_window)!)
                    throw new InvalidOperationException("Exit was not marked before pending customization finished.");
                _window.ShowAndActivate();
                if (_window.AppWindow.IsVisible) throw new InvalidOperationException("An activation reopened a window during exit.");
                exit.Invoke(_window, null); // Repeated Exit must be harmless.
                File.AppendAllText(Result, "PASS: pending exit blocks activation and repeated exit\n");
                pending.SetResult(); // Production shutdown must close the loop itself.
            }
            catch (Exception error)
            {
                Environment.ExitCode = 1;
                File.AppendAllText(Result, error + "\n");
                Exit();
            }
        }
    }
}
