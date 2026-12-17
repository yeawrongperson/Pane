using Microsoft.UI.Xaml;
using Wallflow.Core;
namespace Wallflow;
public partial class App : Application
{
    private readonly SingleInstanceActivationCoordinator _activationCoordinator;
    private readonly PaneStartupOptions _startupOptions;
    private readonly PaneStartupPreferenceStore _startupPreferenceStore;
    private Window? _window;
    public App(
        SingleInstanceActivationCoordinator activationCoordinator,
        PaneStartupOptions startupOptions,
        PaneStartupPreferenceStore startupPreferenceStore)
    {
        _activationCoordinator = activationCoordinator;
        _startupOptions = startupOptions;
        _startupPreferenceStore = startupPreferenceStore;
        InitializeComponent();
        UnhandledException += (_, args) =>
        {
            if (args.Exception is { } exception) PaneDiagnostics.Failure("Unhandled Pane window error", exception);
        };
    }
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var window = new MainWindow(_startupOptions, _startupPreferenceStore);
        _window = window;
        var dispatcherQueue = window.DispatcherQueue;
        _activationCoordinator.RegisterWindowActivationHandler(() =>
            dispatcherQueue.TryEnqueue(window.ShowAndActivate));
        window.Activate();
        if (!_startupOptions.ActivatesWindowOnLaunch)
            window.HideForStartup();
    }
}
