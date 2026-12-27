using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Wallflow.Core;

namespace Wallflow;

public static class Program
{
    private static AppInstance? _primaryInstance;

    [STAThread]
    private static void Main(string[] args)
    {
        if (args is ["--check-wallpaper-engine"])
        {
            try
            {
                var assembly = typeof(Program).Assembly;
                var names = assembly.GetManifestResourceNames();
                foreach (var suffix in new[] { "scene.webp", "thumbnail.jpg", "targetsize-32.png" })
                {
                    using var input = assembly.GetManifestResourceStream(names.First(n => n.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)))!;
                    using var output = new MemoryStream();
                    WallpaperRaster.Render(input, output, 64, 36, WallpaperFit.Fill, null);
                    if (output.Length < 32) throw new InvalidDataException();
                }
                WallpaperEngineCheck.Run();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
                Environment.ExitCode = 1;
            }
            return;
        }
        // WebView2 needs the actual process entry point to start WinUI on an STA.
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            throw new InvalidOperationException("Pane must start on a single-threaded apartment.");
        WinRT.ComWrappersSupport.InitializeComWrappers();

        var settingsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pane");
        var startupPreferenceStore = new PaneStartupPreferenceStore(Path.Combine(settingsFolder, "preferences.json"));
        var startupOptions = PaneStartupOptions.Parse(args, startupPreferenceStore.Load().StartMinimized);
        if (!startupOptions.IsSmokeTest) PaneDiagnostics.Start(settingsFolder);
        using var guard = startupOptions.IsSmokeTest ? null : PaneInstanceGuard.TryAcquire();
        var activationArgs = AppInstance.GetCurrent().GetActivatedEventArgs();
        if (!startupOptions.IsSmokeTest && guard is null)
        {
            var running = AppInstance.GetInstances().FirstOrDefault(instance => !instance.IsCurrent && instance.Key == startupOptions.InstanceKey);
            if (running is not null) RedirectActivation(running, activationArgs);
            else PaneInstanceGuard.ShowAlreadyRunning();
            return;
        }

        if (!startupOptions.IsSmokeTest && PaneInstanceGuard.HasExistingPaneWindow())
        {
            PaneInstanceGuard.ShowAlreadyRunning();
            return;
        }
        var keyInstance = AppInstance.FindOrRegisterForKey(startupOptions.InstanceKey);
        if (!keyInstance.IsCurrent)
        {
            RedirectActivation(keyInstance, activationArgs);
            return;
        }

        var activationCoordinator = new SingleInstanceActivationCoordinator();
        _primaryInstance = keyInstance;
        _primaryInstance.Activated += (_, _) => activationCoordinator.RequestWindowActivation();

        Application.Start(_ =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            new App(activationCoordinator, startupOptions, startupPreferenceStore);
        });
    }

    private static void RedirectActivation(AppInstance instance, AppActivationArguments arguments)
    {
        // Pump messages on the secondary instance until WinRT delivers the activation.
        var controller = DispatcherQueueController.CreateOnCurrentThread();
        var dispatcher = controller.DispatcherQueue;
        try
        {
            var redirection = instance.RedirectActivationToAsync(arguments).AsTask();
            _ = redirection.ContinueWith(_ => dispatcher.EnqueueEventLoopExit(), TaskScheduler.Default);
            dispatcher.RunEventLoop();
            redirection.GetAwaiter().GetResult();
        }
        finally
        {
            controller.ShutdownQueue();
        }
    }
}

