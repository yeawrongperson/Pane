using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Composition;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Media.Animation;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Wallflow.Core;
using Windows.Graphics;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace Wallflow;

public sealed partial class MainWindow : Window
{
    private const string TitleBarLogoResourceName = "Pane.Assets.Square44x44Logo.altform-unplated_targetsize-32.png";
    private readonly PaneStartupOptions _startupOptions;
    private readonly PaneStartupPreferenceStore _startupPreferenceStore;
    private readonly IMonitorService? _monitors;
    private readonly IWallpaperService? _wallpaper;
    private readonly string? _settingsFolder;
    private readonly SetupStateStore? _setupStore;
    private readonly AppWindow _appWindow;
    private readonly InputNonClientPointerSource _nonClientInputSource;
    private readonly TrayIconService? _trayIcon;
    private System.Drawing.Icon? _windowIcon;
    private readonly Dictionary<string, SlideshowSession> _sessions = [];
    private readonly LatestScanCoordinator<string> _folderScans = new();
    // One wallpaper change per display. A newer change or a Setup switch cancels the older one.
    private readonly LatestScanCoordinator<string> _applies = new();
    // Above zero while the old Setup is being stopped. Nothing new may start for it then.
    private int _setupChanges;
    private WallpaperPreviewScope? _monitorPreviews;
    private WallpaperPreviewScope? _setupPreviews;
    private WallpaperPreviewScope? _editorPreview;
    private string? _previewPath;
    private readonly LatestSetupSwitchCoordinator _setupSwitches = new();
    private readonly SetupUndoTracker _undoTracker = new();
    private List<MonitorInfo> _displayList = []; private List<MonitorWallpaperProfile> _profiles = []; private MonitorInfo? _selected;
    private SetupManager? _setupManager;
    private DispatcherQueueTimer? _statusTimer;
    private Storyboard? _statusStoryboard;
    private readonly ConditionalWeakTable<Button, ButtonMotionState> _buttonMotionStates = new();
    private bool _canSaveSetupState;
    private bool _updatingEditor;
    private bool _updatingStartupPreference;
    private bool _showMonitorNames;
    private bool _initialized;
    private bool _exitRequested;
    private bool _windowClosed;
    private bool _draggingSetupPanel;
    private uint _setupPanelPointerId;
    private Windows.Foundation.Point _setupPanelDragStart;
    private FloatingPanelPosition _setupPanelDragOrigin;
    private bool _editingMonitorName;
    private MonitorInfo? _monitorNameEditTarget;
    private string? _editingSetupNameId;
    private TextBox? _setupNameEditor;
    private TextBlock? _setupNameDisplay;
    private Button? _setupNameFocusTarget;
    private SpriteVisual? _setupPanelShadowVisual;
    private CompositionRoundedRectangleGeometry? _setupPanelShadowGeometry;

    public MainWindow(PaneStartupOptions startupOptions, PaneStartupPreferenceStore startupPreferenceStore)
    {
        _startupOptions = startupOptions;
        _startupPreferenceStore = startupPreferenceStore;
        if (startupOptions.UsesPersistentProfileState)
        {
            _monitors = new WindowsMonitorService();
            _settingsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pane");
            _setupStore = new SetupStateStore(
                Path.Combine(_settingsFolder, "setups.json"),
                Path.Combine(_settingsFolder, "profiles.json"),
                Path.Combine(_settingsFolder, "setup-name.txt"));
        }
        if (startupOptions.AllowsWallpaperChanges) _wallpaper = new DesktopWallpaperService();
        InitializeComponent();
        if (startupOptions.AllowsWallpaperChanges) InitializeLiveWallpapers();
        LoadEmbeddedTitleBarLogo(); ExtendsContentIntoTitleBar = true; SetTitleBar(AppTitleBar);
        _appWindow = GetAppWindow(); _appWindow.Resize(new SizeInt32(1100, 800));
        _nonClientInputSource = InputNonClientPointerSource.GetForWindowId(_appWindow.Id);
        AppTitleBar.Loaded += (_, _) => UpdateTitleBarInputRegion();
        AppTitleBar.SizeChanged += (_, _) => UpdateTitleBarInputRegion();
        SetEmbeddedWindowIcon();
        _appWindow.TitleBar.ButtonBackgroundColor = Colors.Transparent; _appWindow.TitleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        _appWindow.TitleBar.ButtonForegroundColor = Colors.White;
        _appWindow.TitleBar.ButtonInactiveForegroundColor = ColorHelper.FromArgb(255, 189, 198, 214);
        InitializeWindowFrameAppearance();
        if (startupOptions.CreatesTrayIcon) _trayIcon = new TrayIconService(ShowAndActivate, ExitFromTray);
        _appWindow.Closing += (_, args) =>
        {
            if (_startupOptions.IsSmokeTest || _exitRequested) return;
            args.Cancel = true; _appWindow.Hide(); _trayIcon!.ShowBackgroundNotice();
        };
        RootGrid.Loaded += async (_, _) =>
        {
            if (_initialized) return;
            _initialized = true;
            InitializeWindowSizing();
            if (_startupOptions.IsSmokeTest)
            {
                RootGrid.IsHitTestVisible = false;
                if (!DispatcherQueue.TryEnqueue(CompleteSmokeTest))
                    throw new InvalidOperationException("Pane smoke test could not schedule clean shutdown.");
                return;
            }
            _showMonitorNames = _startupPreferenceStore.Load().ShowMonitorNames;
            AttachButtonMotionTree(RootGrid);
            EnableButtonMotion(ApplyButton);
            await InitializeAsync();
            if (_exitRequested) return;
            await InitializeUpdateChecksAsync();
        };
        RootGrid.SizeChanged += RootGrid_SizeChanged;
        RootGrid.KeyDown += RootGrid_KeyDown;
        RootGrid.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(RootGrid_PointerPressed), true);
        SetupPanel.SizeChanged += SetupPanel_SizeChanged;
        Closed += async (_, _) =>
        {
            _windowClosed = true;
            _exitRequested = true;
            _updateLifetime.Cancel();
            _setupShutdown?.Dispose();
            if (!_updateBusy) RemoveUpdateJob();
            PaneDiagnostics.Record("Main window closed; completing shutdown.");
            try
            {
                _liveCustomizationCancellation?.Cancel();
                _liveSettingsEditor?.Close();
                _topEdgePainter?.Dispose();
                _topEdgePainter = null;
                await _setupSwitches.DisposeAsync();
                _folderScans.Dispose();
                _applies.Dispose();
                _trayIcon?.Dispose();
                _windowIcon?.Dispose();
                _windowIcon = null;
                if (_startupOptions.IsSmokeTest) return;
                CommitEditorToProfile();
                await StopAllSessionsAsync();
                await SaveSetupStateAsync(showFailure: false);
            }
            catch (Exception exception)
            {
                PaneDiagnostics.Failure("Completing Pane shutdown", exception);
            }
            finally
            {
                PaneDiagnostics.Record("Shutdown complete; exiting application.");
                Application.Current.Exit();
            }
        };
    }
    private string SettingsFolder => _settingsFolder ?? throw new InvalidOperationException("Persistent Pane state is disabled.");
    private SetupStateStore SetupStore => _setupStore ?? throw new InvalidOperationException("Persistent Pane state is disabled.");
    private SetupManager Setups => _setupManager ?? throw new InvalidOperationException("Pane setups have not been initialized.");
    private IMonitorService Monitors => _monitors ?? throw new InvalidOperationException("Monitor initialization is disabled.");
    private IWallpaperService Wallpaper => _wallpaper ?? throw new InvalidOperationException("Wallpaper changes are disabled.");
    private void LoadEmbeddedTitleBarLogo()
    {
        try
        {
            using var resourceStream = typeof(MainWindow).Assembly.GetManifestResourceStream(TitleBarLogoResourceName);
            if (resourceStream is null) return;
            using var imageStream = resourceStream.AsRandomAccessStream();
            var image = new BitmapImage();
            image.SetSource(imageStream);
            TitleBarLogo.Source = image;
        }
        catch
        {
            TitleBarLogo.Source = null;
        }
    }
    private void SetEmbeddedWindowIcon()
    {
        try
        {
            var executablePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(executablePath)) return;
            _windowIcon = System.Drawing.Icon.ExtractAssociatedIcon(executablePath);
            if (_windowIcon is not null)
                _appWindow.SetIcon(Win32Interop.GetIconIdFromIcon(_windowIcon.Handle));
        }
        catch
        {
            _windowIcon?.Dispose();
            _windowIcon = null;
        }
    }
    private void CompleteSmokeTest() { _exitRequested = true; Close(); }
    internal void ShowAndActivate()
    {
        if (_exitRequested) return;
        if (_appWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
            presenter.Restore();
        _appWindow.Show(); Activate();
    }
    internal void HideForStartup() => _appWindow.Hide();
    private void PaneMenuButton_Click(object sender, RoutedEventArgs e)
    {
        _updatingStartupPreference = true;
        StartMinimizedToggle.IsOn = _startupPreferenceStore.Load().StartMinimized;
        ShowMonitorNamesToggle.IsOn = _showMonitorNames;
        LoadUpdatePreferences();
        _updatingStartupPreference = false;
        StartupPreferenceSaveError.Visibility = Visibility.Collapsed;
    }
    private void ShowMonitorNamesToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_updatingStartupPreference) return;
        var showNames = ShowMonitorNamesToggle.IsOn;
        if (!_startupPreferenceStore.TrySave(_startupPreferenceStore.Load() with { ShowMonitorNames = showNames }))
        {
            _updatingStartupPreference = true;
            ShowMonitorNamesToggle.IsOn = _showMonitorNames;
            _updatingStartupPreference = false;
            StartupPreferenceSaveError.Visibility = Visibility.Visible;
            return;
        }
        _showMonitorNames = showNames;
        StartupPreferenceSaveError.Visibility = Visibility.Collapsed;
        RenderMonitors();
    }

    private void StartMinimizedToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_updatingStartupPreference) return;
        if (_startupPreferenceStore.TrySave(_startupPreferenceStore.Load() with { StartMinimized = StartMinimizedToggle.IsOn }))
        {
            StartupPreferenceSaveError.Visibility = Visibility.Collapsed;
            return;
        }

        _updatingStartupPreference = true;
        StartMinimizedToggle.IsOn = !StartMinimizedToggle.IsOn;
        _updatingStartupPreference = false;
        StartupPreferenceSaveError.Visibility = Visibility.Visible;
    }
    private void UpdateTitleBarInputRegion()
    {
        if (!ExtendsContentIntoTitleBar || AppTitleBar.XamlRoot is null) return;
        var scale = AppTitleBar.XamlRoot.RasterizationScale;
        var bounds = PaneMenuButton.TransformToVisual(null).TransformBounds(
            new Windows.Foundation.Rect(0, 0, PaneMenuButton.ActualWidth, PaneMenuButton.ActualHeight));
        _nonClientInputSource.SetRegionRects(NonClientRegionKind.Passthrough,
        [
            new RectInt32(
                (int)Math.Round(bounds.X * scale),
                (int)Math.Round(bounds.Y * scale),
                (int)Math.Round(bounds.Width * scale),
                (int)Math.Round(bounds.Height * scale))
        ]);
    }
    private async void ExitFromTray()
    {
        if (_exitRequested) return;
        _exitRequested = true;
        PaneDiagnostics.Record("Exit requested from notification area.");
        try { await CloseLiveCustomizationAsync(); }
        catch (Exception exception) { PaneDiagnostics.Failure("Closing customization during exit", exception); }
        finally { if (!_windowClosed) Close(); }
    }
    private AppWindow GetAppWindow() => AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(WindowNative.GetWindowHandle(this)));
    private async Task InitializeAsync()
    {
        if (_startupOptions.RunsLegacyProfileMigration) MigrateLegacyProfiles();
        var loadResult = await SetupStore.LoadOrCreateAsync();
        _canSaveSetupState = loadResult.CanSave;
        _setupManager = new SetupManager(loadResult.State);
        _profiles = Setups.ActiveSetup.MonitorProfiles;
        await UpgradeLegacyFluidAsync();
        await MigrateLegacyNeonHeightsAsync();
        await RetireLegacyOutpostAsync();
        await RefreshAsync();
        _setupShutdown = new PaneUpdateShutdown(() => DispatcherQueue.TryEnqueue(async () => await ExitForSetupAsync()));
        if (_startupOptions.StartsPersistedSlideshows)
        {
            // A slow slideshow folder must not hold back the live wallpapers on other displays.
            await Task.WhenAll(_displayList.Select(InitializePersistedSlideshowAsync).Append(RestoreLiveWallpapersAsync()));
        }
        if (loadResult.Failure is not null)
            ShowSetupStatus("Setup data needs attention · existing file preserved", showUndo: false);
    }
    private async Task InitializePersistedSlideshowAsync(MonitorInfo display)
    {
        var setupId = Setups.ActiveSetup.Id;
        var profile = Profile(display);
        if (profile.Mode != WallpaperMode.Slideshow || !profile.Enabled) return;
        using var operation = _applies.Begin(display.Id);
        try { await StartSlideshowAsync(display, profile, null, setupId, operation.Token, keepTrying: true); }
        catch (OperationCanceledException) { }
    }
    private void MigrateLegacyProfiles()
    {
        Directory.CreateDirectory(SettingsFolder);
        var paneProfiles = Path.Combine(SettingsFolder, "profiles.json");
        var legacyProfiles = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Wallflow", "profiles.json");
        if (!File.Exists(paneProfiles) && File.Exists(legacyProfiles)) File.Copy(legacyProfiles, paneProfiles);
    }
    private async Task RefreshAsync()
    {
        _folderScans.CancelAll();
        _displayList = (await Monitors.GetMonitorsAsync()).ToList();
        Setups.ReconcileActiveMonitors(_displayList);
        Setups.ReconcileMonitorAliases(_displayList);
        Setups.ReconcileMonitorVisualPreferences(_displayList);
        _profiles = Setups.ActiveSetup.MonitorProfiles;
        await SaveSetupStateAsync();
        UpdateSetupPresentation();
        if (_displayList.Count == 0)
        {
            RenderMonitors();
            _selected = null;
            _updatingEditor = true;
            DisplayStyleBox.SelectedIndex = -1;
            _updatingEditor = false;
            DisplayStyleBox.IsEnabled = false;
            MonitorOptionsButton.IsEnabled = false;
            DetectedDisplayStyleText.Text = "";
            AutomationProperties.SetName(DisplayStyleBox, "Display style for selected display");
            Editor.IsHitTestVisible = false;
            Editor.Opacity = 0.55;
            SelectedName.Text = "No displays detected";
            MonitorNameButton.IsEnabled = false;
            SelectedDetails.Text = "Refresh when a display is connected.";
        }
        else
        {
            var selected = _displayList.FirstOrDefault(display => display.Id == _selected?.Id) ?? _displayList[0];
            SelectMonitor(selected);
        }
    }
    private async Task<bool> SaveSetupStateAsync(bool showFailure = true)
    {
        if (!_canSaveSetupState || _setupManager is null) return false;
        try
        {
            await SetupStore.SaveAsync(Setups.State);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            if (showFailure) ShowSetupStatus("Setup changes are in memory · save unavailable", showUndo: false);
            return false;
        }
    }

    private void UpdateSetupPresentation()
    {
        if (_setupManager is null) return;
        var setup = Setups.ActiveSetup;
        ActiveSetupName.Text = setup.Name;
        AutomationProperties.SetName(SetupSwitcherButton, $"Open setups. Active setup: {setup.Name}");
        var inventory = Setups.AnalyzeMonitorProfiles(setup.Id, _displayList);
        var displayText = SetupConnectionSummaryFormatter.Format(inventory);
        SetupSummary.Text = $"{displayText} · {DescribeWallpaperModes(setup)}";
    }

    private void SetupSwitcherButton_Click(object sender, RoutedEventArgs e)
    {
        if (SetupPanel.Visibility == Visibility.Visible) CloseSetupPanel();
        else OpenSetupPanel();
    }

    private void OpenSetupPanel()
    {
        RenderSetupCards();
        SetupPanelDismissLayer.Visibility = Visibility.Visible;
        SetupPanel.Visibility = Visibility.Visible;
        SetupPanel.UpdateLayout();
        EnsureSetupPanelComposition();
        AttachButtonMotionTree(SetupPanel);
        if (SetupCardsPanel.Children.FirstOrDefault() is Grid firstCardHost &&
            firstCardHost.Children.OfType<Button>().FirstOrDefault() is Button firstCard)
            firstCard.Focus(FocusState.Programmatic);
        if (!DispatcherQueue.TryEnqueue(PlaceSetupPanelAtDefaultAnchor))
            PlaceSetupPanelAtDefaultAnchor();
    }

    private void PlaceSetupPanelAtDefaultAnchor()
    {
        if (SetupPanel.Visibility != Visibility.Visible) return;
        var anchor = SetupSwitcherButton.TransformToVisual(RootGrid).TransformPoint(
            new Windows.Foundation.Point(0, SetupSwitcherButton.ActualHeight + 6));
        SetSetupPanelPosition(anchor.X, anchor.Y);
    }

    private void CloseSetupPanel()
    {
        _draggingSetupPanel = false;
        SetupPanelDragHeader.ReleasePointerCaptures();
        SetupPanel.Visibility = Visibility.Collapsed;
        SetupPanelDismissLayer.Visibility = Visibility.Collapsed;
        SetupSwitcherButton.Focus(FocusState.Programmatic);
    }

    private void RootGrid_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Escape || SetupPanel.Visibility != Visibility.Visible) return;
        CloseSetupPanel();
        e.Handled = true;
    }

    private async void RootGrid_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        if (_editingMonitorName && !IsWithinElement(source, MonitorNameEditor))
            await CompleteMonitorNameEditAsync(save: true, restoreNeutralFocus: false);
        if (_editingSetupNameId is not null && !IsWithinElement(source, _setupNameEditor))
            await CompleteSetupNameEditAsync(save: true, restoreNeutralFocus: false);
    }

    private static bool IsWithinElement(DependencyObject? source, DependencyObject? target)
    {
        if (source is null || target is null) return false;
        for (var current = source; current is not null; current = VisualTreeHelper.GetParent(current))
            if (ReferenceEquals(current, target)) return true;
        return false;
    }

    private void SetupPanelDismissLayer_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        CloseSetupPanel();
        e.Handled = true;
    }

    private void SetupPanelDragHeader_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(RootGrid);
        if (!point.Properties.IsLeftButtonPressed || IsInteractiveSetupHeaderSource(e.OriginalSource as DependencyObject) || !SetupPanelDragHeader.CapturePointer(e.Pointer)) return;
        _draggingSetupPanel = true;
        _setupPanelPointerId = e.Pointer.PointerId;
        _setupPanelDragStart = point.Position;
        _setupPanelDragOrigin = GetSetupPanelPosition();
        e.Handled = true;
    }

    private bool IsInteractiveSetupHeaderSource(DependencyObject? source)
    {
        for (var current = source; current is not null && current != SetupPanelDragHeader; current = VisualTreeHelper.GetParent(current))
            if (current is Control) return true;
        return false;
    }

    private void SetupPanelDragHeader_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_draggingSetupPanel || e.Pointer.PointerId != _setupPanelPointerId) return;
        var point = e.GetCurrentPoint(RootGrid);
        SetSetupPanelPosition(
            _setupPanelDragOrigin.X + point.Position.X - _setupPanelDragStart.X,
            _setupPanelDragOrigin.Y + point.Position.Y - _setupPanelDragStart.Y);
        e.Handled = true;
    }

    private void SetupPanelDragHeader_PointerReleased(object sender, PointerRoutedEventArgs e)
        => EndSetupPanelDrag(e);

    private void SetupPanelDragHeader_PointerCanceled(object sender, PointerRoutedEventArgs e)
        => EndSetupPanelDrag(e);

    private void SetupPanelDragHeader_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerId == _setupPanelPointerId) _draggingSetupPanel = false;
    }

    private void EndSetupPanelDrag(PointerRoutedEventArgs e)
    {
        if (!_draggingSetupPanel || e.Pointer.PointerId != _setupPanelPointerId) return;
        _draggingSetupPanel = false;
        SetupPanelDragHeader.ReleasePointerCapture(e.Pointer);
        e.Handled = true;
    }

    private void RootGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (SetupPanel.Visibility == Visibility.Visible)
        {
            var position = GetSetupPanelPosition();
            SetSetupPanelPosition(position.X, position.Y);
        }
    }

    private void SetupPanel_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateSetupPanelShadowSize();
        if (SetupPanel.Visibility == Visibility.Visible)
        {
            var position = GetSetupPanelPosition();
            SetSetupPanelPosition(position.X, position.Y);
        }
    }

    private FloatingPanelPosition GetSetupPanelPosition()
    {
        EnsureSetupPanelComposition();
        var visual = ElementCompositionPreview.GetElementVisual(SetupPanel);
        visual.Properties.TryGetVector3("Translation", out var translation);
        return new(translation.X, translation.Y);
    }

    private void SetSetupPanelPosition(double x, double y)
    {
        var position = FloatingPanelPlacement.Clamp(
            x,
            y,
            SetupPanel.ActualWidth > 0 ? SetupPanel.ActualWidth : SetupPanel.Width,
            SetupPanel.ActualHeight > 0 ? SetupPanel.ActualHeight : SetupPanel.MaxHeight,
            RootGrid.ActualWidth,
            RootGrid.ActualHeight);
        EnsureSetupPanelComposition();
        ElementCompositionPreview.GetElementVisual(SetupPanel).Properties.InsertVector3(
            "Translation", new Vector3((float)position.X, (float)position.Y, 0));
    }

    private void EnsureSetupPanelComposition()
    {
        ElementCompositionPreview.SetIsTranslationEnabled(SetupPanel, true);
        if (_setupPanelShadowVisual is not null)
        {
            UpdateSetupPanelShadowSize();
            return;
        }

        var compositor = ElementCompositionPreview.GetElementVisual(SetupPanel).Compositor;
        _setupPanelShadowGeometry = compositor.CreateRoundedRectangleGeometry();
        _setupPanelShadowGeometry.CornerRadius = new Vector2(20, 20);
        _setupPanelShadowVisual = compositor.CreateSpriteVisual();
        _setupPanelShadowVisual.Brush = compositor.CreateColorBrush(Colors.Black);
        _setupPanelShadowVisual.Clip = compositor.CreateGeometricClip(_setupPanelShadowGeometry);
        var shadow = compositor.CreateDropShadow();
        shadow.Color = Colors.Black;
        shadow.BlurRadius = 26;
        shadow.Opacity = 0.28f;
        shadow.Offset = new Vector3(0, 8, 0);
        _setupPanelShadowVisual.Shadow = shadow;
        ElementCompositionPreview.SetElementChildVisual(SetupPanelShadowHost, _setupPanelShadowVisual);
        UpdateSetupPanelShadowSize();
    }

    private void UpdateSetupPanelShadowSize()
    {
        if (_setupPanelShadowVisual is null || _setupPanelShadowGeometry is null) return;
        var size = new Vector2((float)SetupPanel.ActualWidth, (float)SetupPanel.ActualHeight);
        _setupPanelShadowVisual.Size = size;
        _setupPanelShadowGeometry.Size = size;
    }

    private void RenderSetupCards()
    {
        using var previous = _setupPreviews;
        _setupPreviews = new(PreviewScale);
        SetupCardsPanel.Children.Clear();
        if (_setupManager is null) return;
        foreach (var setup in Setups.State.Setups) SetupCardsPanel.Children.Add(CreateSetupCard(setup));
        if (SetupPanel.Visibility == Visibility.Visible)
        {
            SetupCardsPanel.UpdateLayout();
            AttachButtonMotionTree(SetupCardsPanel);
            var position = GetSetupPanelPosition();
            SetSetupPanelPosition(position.X, position.Y);
        }
    }

    private FrameworkElement CreateSetupCard(WallpaperSetup setup)
    {
        var isActive = setup.Id == Setups.State.ActiveSetupId;
        var inventory = Setups.AnalyzeMonitorProfiles(setup.Id, _displayList);
        var connectionSummary = SetupConnectionSummaryFormatter.Format(inventory);
        var summary = $"{connectionSummary} · {DescribeWallpaperModes(setup)}";

        var content = new Grid { ColumnSpacing = 13, Margin = new Thickness(0, 0, 34, 0) };
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(122) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var topology = CreateMiniTopology(setup);
        Grid.SetColumn(topology, 0);
        content.Children.Add(topology);
        var editingName = string.Equals(_editingSetupNameId, setup.Id, StringComparison.Ordinal);
        var text = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        var nameDisplay = new TextBlock { Text = setup.Name, FontSize = 16, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 190, Opacity = editingName ? 0 : 1 };
        text.Children.Add(nameDisplay);
        text.Children.Add(new TextBlock { Text = summary, FontSize = 12, Foreground = (Brush)Application.Current.Resources["SecondaryTextBrush"], TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(text, 1);
        content.Children.Add(text);
        if (isActive)
        {
            var active = new SymbolIcon(Symbol.Accept) { Foreground = (Brush)Application.Current.Resources["AccentBrush"], VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(active, 2);
            content.Children.Add(active);
        }

        var card = new Button
        {
            Content = content,
            Tag = setup.Id,
            Style = (Style)Application.Current.Resources["SetupCardStyle"],
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Background = isActive ? (Brush)Application.Current.Resources["SetupActiveCardBackgroundBrush"] : (Brush)Application.Current.Resources["SetupCardBackgroundBrush"]
        };
        AutomationProperties.SetName(card, $"{setup.Name}. {summary}{(isActive ? ". Active setup" : string.Empty)}");
        card.Click += SetupCard_Click;

        var more = new Button
        {
            Content = new SymbolIcon(Symbol.More),
            Style = (Style)Application.Current.Resources["SetupMoreButtonStyle"],
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        };
        AutomationProperties.SetName(more, $"More options for {setup.Name}");
        ToolTipService.SetToolTip(more, "Setup options");
        var menu = new MenuFlyout();
        var rename = new MenuFlyoutItem { Text = "Rename", Icon = new SymbolIcon(Symbol.Edit) };
        rename.Click += async (_, _) => await BeginSetupNameEditAsync(setup.Id);
        var duplicate = new MenuFlyoutItem { Text = "Duplicate", Icon = new SymbolIcon(Symbol.Copy) };
        duplicate.Click += async (_, _) => await DuplicateSetupAsync(setup.Id);
        var manageDisplays = new MenuFlyoutItem { Text = "Manage displays…", Icon = new SymbolIcon(Symbol.Setting) };
        manageDisplays.Click += async (_, _) => await ManageSetupDisplaysAsync(setup.Id);
        var removeDisconnected = new MenuFlyoutItem
        {
            Text = $"Remove disconnected displays ({inventory.DisconnectedDisplayCount})",
            Icon = new SymbolIcon(Symbol.Remove),
            IsEnabled = inventory.DisconnectedDisplayCount > 0
        };
        removeDisconnected.Click += async (_, _) => await RemoveDisconnectedDisplaysAsync(setup.Id, inventory.DisconnectedDisplayCount);
        var delete = new MenuFlyoutItem { Text = "Delete", Icon = new SymbolIcon(Symbol.Delete), IsEnabled = Setups.State.Setups.Count > 1 };
        delete.Click += async (_, _) => await DeleteSetupAsync(setup.Id);
        menu.Items.Add(rename);
        menu.Items.Add(duplicate);
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(manageDisplays);
        menu.Items.Add(removeDisconnected);
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(delete);
        more.Flyout = menu;

        var host = new Grid();
        host.Children.Add(card);
        host.Children.Add(more);
        if (editingName)
        {
            var editor = new TextBox
            {
                Text = setup.Name,
                MaxLength = SetupManager.MaximumSetupNameLength,
                FontSize = 16,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Style = (Style)Application.Current.Resources["InlineRenameTextBoxStyle"],
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(149, 10, 52, 0)
            };
            editor.KeyDown += SetupNameEditor_KeyDown;
            editor.LostFocus += SetupNameEditor_LostFocus;
            host.Children.Add(editor);
            _setupNameEditor = editor;
            _setupNameDisplay = nameDisplay;
            _setupNameFocusTarget = card;
            DispatcherQueue.TryEnqueue(() =>
            {
                if (!ReferenceEquals(_setupNameEditor, editor) || editor.Visibility != Visibility.Visible) return;
                editor.Focus(FocusState.Programmatic);
                editor.SelectAll();
            });
        }
        return host;
    }

    private Canvas CreateMiniTopology(WallpaperSetup setup)
    {
        const double canvasWidth = 112;
        const double canvasHeight = 48;
        const int visibleLimit = 5;
        var canvas = new Canvas { Width = canvasWidth, Height = canvasHeight, VerticalAlignment = VerticalAlignment.Center,
            Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, canvasWidth, canvasHeight) } };
        var profiles = setup.MonitorProfiles.Take(visibleLimit).ToArray();
        var inventory = Setups.AnalyzeMonitorProfiles(setup.Id, _displayList);
        if (profiles.Length == 0)
        {
            canvas.Children.Add(new Border { Width = 42, Height = 25, CornerRadius = new CornerRadius(4), Background = CreateTopologyGradient(), BorderBrush = (Brush)Application.Current.Resources["BorderBrush"], BorderThickness = new Thickness(1) });
            Canvas.SetLeft(canvas.Children[0], 35);
            Canvas.SetTop(canvas.Children[0], 11);
            return canvas;
        }

        var entries = profiles.Select((profile, index) =>
        {
            var live = inventory.Profiles.First(status => ReferenceEquals(status.Profile, profile)).Monitor;
            var descriptor = live is null ? SavedMonitorVisualResolver.Resolve(profile, Setups.State.MonitorVisualPreferences)
                : Setups.GetMonitorVisualDescriptor(live, _displayList);
            return new { Profile = profile, Live = live, Descriptor = descriptor, Key = $"{index}:{profile.MonitorId}" };
        }).ToArray();
        var topologyWidth = setup.MonitorProfiles.Count > visibleLimit ? 94d : canvasWidth;
        var layout = MonitorTopologyLayout.Calculate(entries.Select(item => new MonitorTopologyItem(item.Key,
            item.Profile.DisplayX, item.Profile.DisplayY, item.Profile.DisplayWidth, item.Profile.DisplayHeight,
            item.Descriptor, item.Live is not null)), topologyWidth, canvasHeight, 3, 2);
        foreach (var placement in layout.Placements)
        {
            var item = entries.First(entry => entry.Key == placement.Key);
            var shell = MonitorShellRenderer.Create(new(item.Descriptor, placement.Width, placement.Height,
                item.Live?.Width ?? item.Profile.DisplayWidth, item.Live?.Height ?? item.Profile.DisplayHeight,
                WallpaperPath(item.Profile), item.Profile.Mode == WallpaperMode.Live ? WallpaperFit.Fill : item.Profile.FitMode,
                item.Profile.Mode == WallpaperMode.Live ? null : item.Profile.BackgroundColor,
                false, placement.IsConnected, MonitorShellRenderMode.Compact, IsLiveWallpaper: item.Profile.Mode == WallpaperMode.Live), _setupPreviews!);
            Canvas.SetLeft(shell, placement.X);
            Canvas.SetTop(shell, placement.Y);
            canvas.Children.Add(shell);
        }
        if (setup.MonitorProfiles.Count > profiles.Length)
        {
            var remaining = new TextBlock { Text = $"+{setup.MonitorProfiles.Count - profiles.Length}", FontSize = 10, Foreground = (Brush)Application.Current.Resources["SecondaryTextBrush"] };
            Canvas.SetLeft(remaining, 94);
            Canvas.SetTop(remaining, 34);
            canvas.Children.Add(remaining);
        }
        return canvas;
    }

    private string? WallpaperPath(MonitorWallpaperProfile profile)
    {
        if (profile.Mode == WallpaperMode.Live) return LivePreview(profile.LiveWallpaperId);
        var candidates = profile.Mode == WallpaperMode.Slideshow
            ? new[] { profile.LastWallpaperPath }
            : new[] { profile.LastWallpaperPath, profile.StaticImagePath };
        foreach (var candidate in candidates)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(candidate) && ImageCatalog.IsSupported(candidate) && File.Exists(candidate)) return candidate;
            }
            catch { }
        }
        return null;
    }

    private static Brush CreateTopologyGradient() => new LinearGradientBrush
    {
        StartPoint = new(.1, 0),
        EndPoint = new(.9, 1),
        GradientStops =
        {
            new GradientStop { Color = ColorHelper.FromArgb(255, 45, 59, 94) },
            new GradientStop { Color = ColorHelper.FromArgb(255, 92, 66, 112), Offset = 1 }
        }
    };

    private async void SetupCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string setupId }) return;
        CloseSetupPanel();
        await SwitchSetupAsync(setupId, offerUndo: true);
    }

    private SetupChange BeginSetupChange() => new(this);

    private sealed class SetupChange : IDisposable
    {
        private MainWindow? _window;
        public SetupChange(MainWindow window) { _window = window; window._setupChanges++; }
        public void Dispose() { if (_window is { } window) { _window = null; window._setupChanges--; } }
    }

    private async Task SwitchSetupAsync(string setupId, bool offerUndo, bool force = false, string? completionMessage = null)
    {
        if (_setupManager is null || (!force && setupId == Setups.ActiveSetup.Id)) return;
        var destinationName = Setups.Find(setupId).Name;
        // Stop an unfinished Apply now, before anything here waits, and hold back new ones
        // until the new Setup is active.
        using var change = BeginSetupChange();
        _applies.CancelAll();
        CommitEditorToProfile();
        try
        {
            await SaveSetupStateAsync();
            var previousSetupId = Setups.ActiveSetup.Id;
            var completed = await _setupSwitches.RunLatestAsync(async token =>
            {
                _folderScans.CancelAll();
                _applies.CancelAll();
                await StopAllSessionsAsync();
                token.ThrowIfCancellationRequested();
                var destination = Setups.Activate(setupId);
                change.Dispose();
                var resolution = Setups.ReconcileActiveMonitors(_displayList);
                _profiles = destination.MonitorProfiles;
                _selected = null;
                UpdateSetupPresentation();
                if (_displayList.Count > 0) SelectMonitor(_displayList[0]); else RenderMonitors();
                var unavailable = await ApplyActiveSetupAsync(destination.Id, resolution, token);
                token.ThrowIfCancellationRequested();
                await SaveSetupStateAsync();
                UpdateSetupPresentation();
                RenderMonitors();
                var feedback = completionMessage ?? $"{destinationName} applied";
                if (unavailable > 0) feedback += $" · {unavailable} source{(unavailable == 1 ? string.Empty : "s")} unavailable";
                if (offerUndo && Setups.State.Setups.Any(setup => setup.Id == previousSetupId))
                {
                    _undoTracker.Offer(previousSetupId, destination.Id);
                    ShowSetupStatus(feedback, showUndo: true);
                }
                else
                {
                    _undoTracker.Clear();
                    ShowSetupStatus(feedback, showUndo: false);
                }
            });
            if (!completed) RenderSetupCards();
        }
        catch (OperationCanceledException) { }
        catch (Exception)
        {
            ShowSetupStatus($"{destinationName} could not be fully applied", showUndo: false);
        }
    }

    private async Task<int> ApplyActiveSetupAsync(string setupId, SetupMonitorResolution resolution, CancellationToken token)
    {
        var matches = resolution.Matches.Where(match => match.Profile.Enabled).ToArray();
        // Displays are independent. One slow folder or failed display must not hold back the others.
        var live = ApplyLiveWallpapersAsync(matches.Where(match => match.Profile.Mode == WallpaperMode.Live), token);
        var others = matches.Where(match => match.Profile.Mode != WallpaperMode.Live)
            .Select(async match => await ApplySavedWallpaperAsync(match.Monitor, match.Profile, setupId, token) ? 0 : 1);
        return (await Task.WhenAll(others.Append(live))).Sum();
    }

    private async Task<int> ApplyLiveWallpapersAsync(IEnumerable<SetupMonitorMatch> matches, CancellationToken token)
    {
        var unavailable = 0;
        // Claim every display now, so an Apply that someone makes while the first one starts is kept.
        var pending = matches.Where(match => !match.Profile.LiveWallpaperStopped)
            .Select(match => (match.Monitor, match.Profile, Apply: _applies.Begin(match.Monitor.Id))).ToArray();
        try
        {
            foreach (var (monitor, profile, apply) in pending)
            {
                token.ThrowIfCancellationRequested();
                if (!apply.IsCurrent) continue;
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, apply.Token);
                try { await StartLiveWallpaperAsync(monitor, profile, linked.Token); }
                catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
                catch (Exception exception) when (IsLiveWallpaperFailure(exception)) { unavailable++; }
            }
        }
        finally { foreach (var item in pending) item.Apply.Dispose(); }
        return unavailable;
    }

    /// <summary>Returns false when the saved source is unavailable. A newer Apply on the display wins silently.</summary>
    private async Task<bool> ApplySavedWallpaperAsync(MonitorInfo monitor, MonitorWallpaperProfile profile, string setupId, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var apply = _applies.Begin(monitor.Id);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, apply.Token);
        try
        {
            if (profile.Mode == WallpaperMode.Slideshow)
                return await StartSlideshowAsync(monitor, profile, null, setupId, linked.Token, keepTrying: true);
            var imagePath = profile.StaticImagePath;
            if (!File.Exists(imagePath) || !ImageCatalog.IsSupported(imagePath)) return false;
            await Wallpaper.SetWallpaperAsync(monitor.Id, imagePath, profile.FitMode, linked.Token, profile.BackgroundColor);
            if (apply.IsCurrent) profile.LastWallpaperPath = imagePath;
            return true;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return true; }
        catch (Exception ex) when (IsRecoverableSourceFailure(ex)) { return false; }
    }

    private static bool IsRecoverableSourceFailure(Exception exception)
        => exception is WallpaperItemException or WallpaperDisplayException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    private async void NewSetup_Click(object sender, RoutedEventArgs e)
    {
        CloseSetupPanel();
        if (_setupManager is null) return;
        var nameBox = new TextBox
        {
            PlaceholderText = "Setup name",
            MaxLength = SetupManager.MaximumSetupNameLength,
            Style = (Style)Application.Current.Resources["JellyTextBoxStyle"]
        };
        var useCurrent = new RadioButton { Content = "Use current setup", IsChecked = true, GroupName = "SetupCreationMode" };
        var startFresh = new RadioButton { Content = "Start fresh", GroupName = "SetupCreationMode" };
        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(nameBox);
        content.Children.Add(useCurrent);
        content.Children.Add(startFresh);
        var dialog = CreateDialog("New Setup", content, "Create");
        dialog.Opened += (_, _) => nameBox.Focus(FocusState.Programmatic);
        dialog.PrimaryButtonClick += (_, args) =>
        {
            if (!string.IsNullOrWhiteSpace(nameBox.Text)) return;
            args.Cancel = true;
            nameBox.Header = "Name is required";
            nameBox.Focus(FocusState.Programmatic);
        };
        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary) return;
        var name = nameBox.Text.Trim();

        CommitEditorToProfile();
        using var change = BeginSetupChange();
        _applies.CancelAll();
        await _setupSwitches.RunLatestAsync(async token =>
        {
            _folderScans.CancelAll();
            _applies.CancelAll();
            await StopAllSessionsAsync();
            token.ThrowIfCancellationRequested();
            var setup = useCurrent.IsChecked == true
                ? Setups.CreateFromCurrent(name)
                : Setups.CreateFresh(name, _displayList);
            change.Dispose();
            Setups.ReconcileActiveMonitors(_displayList);
            _profiles = setup.MonitorProfiles;
            _selected = null;
            await SaveSetupStateAsync();
            UpdateSetupPresentation();
            if (_displayList.Count > 0) SelectMonitor(_displayList[0]); else RenderMonitors();
            _undoTracker.Clear();
            ShowSetupStatus($"{setup.Name} created", showUndo: false);
        });
    }

    private async Task DuplicateSetupAsync(string setupId)
    {
        var duplicate = Setups.Duplicate(setupId);
        await SaveSetupStateAsync();
        RenderSetupCards();
        ShowSetupStatus($"{duplicate.Name} created", showUndo: false);
    }

    private async Task ManageSetupDisplaysAsync(string setupId)
    {
        if (_setupManager is null || !Setups.State.Setups.Any(setup => setup.Id == setupId)) return;
        CloseSetupPanel();
        var setup = Setups.Find(setupId);
        var inventory = Setups.AnalyzeMonitorProfiles(setupId, _displayList);
        string? requestedRemovalId = null;
        ContentDialog? dialog = null;
        var rows = new StackPanel { Spacing = 8 };
        if (inventory.SavedDisplayCount == 0)
        {
            rows.Children.Add(new TextBlock
            {
                Text = "No saved displays",
                Foreground = (Brush)Application.Current.Resources["SecondaryTextBrush"]
            });
        }
        else
        {
            foreach (var status in inventory.Profiles)
            {
                var row = new Grid
                {
                    ColumnSpacing = 12,
                    Padding = new Thickness(12, 10, 12, 10),
                    Background = (Brush)Application.Current.Resources["SetupCardBackgroundBrush"]
                };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var label = new TextBlock
                {
                    Text = SavedDisplayLabel(status.Profile),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center,
                    MaxWidth = 220
                };
                row.Children.Add(label);
                var state = new TextBlock
                {
                    Text = status.Connection switch
                    {
                        SetupMonitorProfileConnection.Connected => "Connected",
                        SetupMonitorProfileConnection.Disconnected => "Disconnected",
                        _ => "Connection uncertain"
                    },
                    Foreground = (Brush)Application.Current.Resources["SecondaryTextBrush"],
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(state, 1);
                row.Children.Add(state);
                if (status.Connection == SetupMonitorProfileConnection.Disconnected)
                {
                    var monitorId = status.Profile.MonitorId;
                    var remove = new Button { Content = "Remove", VerticalAlignment = VerticalAlignment.Center };
                    remove.Click += (_, _) =>
                    {
                        requestedRemovalId = monitorId;
                        dialog?.Hide();
                    };
                    Grid.SetColumn(remove, 2);
                    row.Children.Add(remove);
                }
                rows.Children.Add(row);
            }
        }

        dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = $"Displays in {setup.Name}",
            Content = new ScrollViewer { Content = rows, MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            CloseButtonText = "Done"
        };
        await dialog.ShowAsync();
        if (requestedRemovalId is null) return;
        if (await ConfirmRemoveDisconnectedDisplayAsync(setupId, requestedRemovalId))
            await ManageSetupDisplaysAsync(setupId);
    }

    private string SavedDisplayLabel(MonitorWallpaperProfile profile)
    {
        var alias = Setups.State.MonitorAliases.FirstOrDefault(candidate =>
            string.Equals(candidate.MonitorId, profile.MonitorId, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(alias?.Name)) return alias.Name;
        var preference = Setups.State.MonitorVisualPreferences.FirstOrDefault(candidate =>
            string.Equals(candidate.MonitorId, profile.MonitorId, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(preference?.LastKnownModelName)) return preference.LastKnownModelName;
        return profile.DisplayWidth > 0 && profile.DisplayHeight > 0
            ? $"Saved display · {profile.DisplayWidth} × {profile.DisplayHeight}"
            : "Saved display";
    }

    private async Task<bool> ConfirmRemoveDisconnectedDisplayAsync(string setupId, string monitorId)
    {
        if (_setupManager is null || !Setups.State.Setups.Any(setup => setup.Id == setupId)) return false;
        var setup = Setups.Find(setupId);
        var confirmation = CreateDialog($"Remove this disconnected display from {setup.Name}?", new TextBlock
        {
            Text = "Only Pane’s saved wallpaper and slideshow settings for this display will be removed. Wallpaper files, folders, and Windows display settings will not be changed.",
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 380
        }, "Remove");
        if (await confirmation.ShowAsync() != ContentDialogResult.Primary) return false;
        var freshMonitors = await GetFreshMonitorsForCleanupAsync();
        if (freshMonitors is null) return false;
        var previousProfiles = setup.MonitorProfiles.ToArray();
        var result = Setups.RemoveDisconnectedMonitorProfile(setupId, monitorId, freshMonitors);
        if (!result.WasRemoved)
        {
            ShowSetupStatus(result.Outcome switch
            {
                SetupMonitorProfileRemovalOutcome.RefusedConnected => "This display reconnected and was not removed",
                SetupMonitorProfileRemovalOutcome.RefusedIndeterminate => "Pane could not safely identify this display, so it was not removed",
                _ => "This saved display was not found"
            }, showUndo: false);
            return false;
        }
        if (!await SaveSetupStateAsync())
        {
            setup.MonitorProfiles.Clear();
            setup.MonitorProfiles.AddRange(previousProfiles);
            return false;
        }
        RefreshAfterDisplayCleanup(setup);
        ShowSetupStatus("Disconnected display removed", showUndo: false);
        return true;
    }

    private async Task RemoveDisconnectedDisplaysAsync(string setupId, int expectedCount)
    {
        if (_setupManager is null || expectedCount <= 0 || !Setups.State.Setups.Any(setup => setup.Id == setupId)) return;
        CloseSetupPanel();
        var setup = Setups.Find(setupId);
        var displayWord = expectedCount == 1 ? "display" : "displays";
        var confirmation = CreateDialog($"Remove {expectedCount} disconnected {displayWord} from {setup.Name}?", new TextBlock
        {
            Text = "Only Pane’s saved settings for these displays will be removed. Wallpaper files, folders, and Windows display settings will not be changed.",
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 380
        }, "Remove displays");
        if (await confirmation.ShowAsync() != ContentDialogResult.Primary) return;
        var freshMonitors = await GetFreshMonitorsForCleanupAsync();
        if (freshMonitors is null) return;
        var previousProfiles = setup.MonitorProfiles.ToArray();
        var result = Setups.RemoveDisconnectedMonitorProfiles(setupId, freshMonitors);
        if (result.RemovedCount == 0)
        {
            ShowSetupStatus("No disconnected displays were removed", showUndo: false);
            RenderSetupCards();
            return;
        }
        if (!await SaveSetupStateAsync())
        {
            setup.MonitorProfiles.Clear();
            setup.MonitorProfiles.AddRange(previousProfiles);
            return;
        }
        RefreshAfterDisplayCleanup(setup);
        ShowSetupStatus($"{result.RemovedCount} disconnected {(result.RemovedCount == 1 ? "display" : "displays")} removed", showUndo: false);
    }

    private async Task<IReadOnlyList<MonitorInfo>?> GetFreshMonitorsForCleanupAsync()
    {
        try
        {
            return await Monitors.GetMonitorsAsync();
        }
        catch (Exception)
        {
            ShowSetupStatus("Pane could not verify connected displays, so nothing was removed", showUndo: false);
            return null;
        }
    }

    private void RefreshAfterDisplayCleanup(WallpaperSetup setup)
    {
        if (setup.Id == Setups.ActiveSetup.Id) _profiles = setup.MonitorProfiles;
        UpdateSetupPresentation();
        RenderSetupCards();
        if (setup.Id == Setups.ActiveSetup.Id) RenderMonitors();
    }

    private async Task BeginSetupNameEditAsync(string setupId)
    {
        if (_editingMonitorName)
            await CompleteMonitorNameEditAsync(save: true, restoreNeutralFocus: false);
        if (_editingSetupNameId is not null)
            await CompleteSetupNameEditAsync(save: true, restoreNeutralFocus: false);
        _editingSetupNameId = setupId;
        RenderSetupCards();
    }

    private async void SetupNameEditor_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            e.Handled = true;
            await CompleteSetupNameEditAsync(save: true, restoreNeutralFocus: true);
        }
        else if (e.Key == Windows.System.VirtualKey.Escape)
        {
            e.Handled = true;
            await CompleteSetupNameEditAsync(save: false, restoreNeutralFocus: true);
        }
        else if (e.Key == Windows.System.VirtualKey.Tab)
        {
            e.Handled = true;
            await CompleteSetupNameEditAsync(save: true, restoreNeutralFocus: true);
            FocusManager.TryMoveFocus(FocusNavigationDirection.Next);
        }
    }

    private async void SetupNameEditor_LostFocus(object sender, RoutedEventArgs e)
        => await CompleteSetupNameEditAsync(save: true, restoreNeutralFocus: false);

    private async Task CompleteSetupNameEditAsync(bool save, bool restoreNeutralFocus)
    {
        if (_editingSetupNameId is null) return;
        var setupId = _editingSetupNameId;
        var editor = _setupNameEditor;
        var display = _setupNameDisplay;
        var focusTarget = _setupNameFocusTarget;
        _editingSetupNameId = null;
        _setupNameEditor = null;
        _setupNameDisplay = null;
        _setupNameFocusTarget = null;
        if (editor is not null) editor.Visibility = Visibility.Collapsed;
        if (display is not null) display.Opacity = 1;
        if (restoreNeutralFocus) focusTarget?.Focus(FocusState.Pointer);

        if (!save || editor is null) return;
        if (!Setups.Rename(setupId, editor.Text))
        {
            ShowSetupStatus("Setup name cannot be empty", showUndo: false);
            return;
        }

        var setup = Setups.Find(setupId);
        if (display is not null) display.Text = setup.Name;
        await SaveSetupStateAsync();
        UpdateSetupPresentation();
        ShowSetupStatus("Setup renamed", showUndo: false);
    }

    private async Task DeleteSetupAsync(string setupId)
    {
        var setup = Setups.Find(setupId);
        var deletingActive = setup.Id == Setups.ActiveSetup.Id;
        if (deletingActive)
        {
            CloseSetupPanel();
            var confirmation = CreateDialog("Delete active setup?", new TextBlock
            {
                Text = $"{setup.Name} will be removed from Pane. Wallpaper files and folders will not be deleted.",
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 360
            }, "Delete");
            if (await confirmation.ShowAsync() != ContentDialogResult.Primary) return;
        }
        CommitEditorToProfile();
        var deleteResult = Setups.Delete(setupId);
        if (!deleteResult.ActiveSetupChanged)
        {
            await SaveSetupStateAsync();
            RenderSetupCards();
            ShowSetupStatus($"{setup.Name} deleted", showUndo: false);
            return;
        }
        _undoTracker.Clear();
        await SwitchSetupAsync(deleteResult.ActiveSetupId, offerUndo: false, force: true);
    }

    private ContentDialog CreateDialog(string title, object content, string primaryText) => new()
    {
        XamlRoot = RootGrid.XamlRoot,
        Title = title,
        Content = content,
        PrimaryButtonText = primaryText,
        CloseButtonText = "Cancel",
        DefaultButton = ContentDialogButton.Primary
    };

    private async void SetupUndo_Click(object sender, RoutedEventArgs e)
    {
        HideSetupStatus();
        if (!_undoTracker.TryTake(out var setupId) || _setupManager is null || !Setups.State.Setups.Any(setup => setup.Id == setupId)) return;
        var setupName = Setups.Find(setupId).Name;
        await SwitchSetupAsync(setupId, offerUndo: false, completionMessage: $"Restored {setupName}");
    }

    private void ShowSetupStatus(string message, bool showUndo)
    {
        var wasVisible = SetupStatusSurface.Visibility == Visibility.Visible;
        var fromOpacity = wasVisible ? SetupStatusSurface.Opacity : 0;
        var fromY = wasVisible ? SetupStatusTransform.TranslateY : 8;
        SetupStatusText.Text = message;
        SetupUndoButton.Visibility = showUndo ? Visibility.Visible : Visibility.Collapsed;
        SetupStatusSurface.Visibility = Visibility.Visible;
        AnimateStatus(fromOpacity, 1, fromY, 0, 170, null);
        _statusTimer ??= CreateStatusTimer();
        _statusTimer.Stop();
        _statusTimer.Interval = TimeSpan.FromSeconds(showUndo ? 4.5 : 3);
        _statusTimer.Start();
    }

    private DispatcherQueueTimer CreateStatusTimer()
    {
        var timer = DispatcherQueue.CreateTimer();
        timer.IsRepeating = false;
        timer.Tick += (_, _) => HideSetupStatus();
        return timer;
    }

    private void HideSetupStatus()
    {
        _statusTimer?.Stop();
        if (SetupStatusSurface.Visibility != Visibility.Visible) return;
        AnimateStatus(SetupStatusSurface.Opacity, 0, SetupStatusTransform.TranslateY, 8, 130,
            () => SetupStatusSurface.Visibility = Visibility.Collapsed);
    }

    private void AnimateStatus(double fromOpacity, double toOpacity, double fromY, double toY, int milliseconds, Action? completed)
    {
        var previous = _statusStoryboard;
        _statusStoryboard = null;
        previous?.Stop();
        SetupStatusSurface.Opacity = fromOpacity;
        SetupStatusTransform.TranslateY = fromY;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var opacity = new DoubleAnimation { From = fromOpacity, To = toOpacity, Duration = TimeSpan.FromMilliseconds(milliseconds), EnableDependentAnimation = true, EasingFunction = ease };
        var translate = new DoubleAnimation { From = fromY, To = toY, Duration = TimeSpan.FromMilliseconds(milliseconds), EnableDependentAnimation = true, EasingFunction = ease };
        Storyboard.SetTarget(opacity, SetupStatusSurface);
        Storyboard.SetTargetProperty(opacity, "Opacity");
        Storyboard.SetTarget(translate, SetupStatusTransform);
        Storyboard.SetTargetProperty(translate, "TranslateY");
        var storyboard = new Storyboard();
        storyboard.Children.Add(opacity);
        storyboard.Children.Add(translate);
        _statusStoryboard = storyboard;
        storyboard.Completed += (_, _) =>
        {
            if (!ReferenceEquals(_statusStoryboard, storyboard)) return;
            _statusStoryboard = null;
            completed?.Invoke();
        };
        storyboard.Begin();
    }

    private sealed class ButtonMotionState
    {
        public bool IsPointerOver { get; set; }
        public bool IsPressed { get; set; }
    }

    private void AttachButtonMotionTree(DependencyObject root)
    {
        if (root is Button button && !ReferenceEquals(button, PaneMenuButton)) EnableButtonMotion(button);
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            AttachButtonMotionTree(VisualTreeHelper.GetChild(root, index));
    }

    private void EnableButtonMotion(Button button)
    {
        if (_buttonMotionStates.TryGetValue(button, out _)) return;
        _buttonMotionStates.Add(button, new ButtonMotionState());
        ElementCompositionPreview.SetIsTranslationEnabled(button, true);
        UpdateButtonMotionCenter(button);
        button.SizeChanged += ButtonMotion_SizeChanged;
        button.PointerEntered += ButtonMotion_PointerEntered;
        button.PointerExited += ButtonMotion_PointerExited;
        button.PointerPressed += ButtonMotion_PointerPressed;
        button.PointerReleased += ButtonMotion_PointerReleased;
        button.PointerCanceled += ButtonMotion_PointerCanceled;
        button.PointerCaptureLost += ButtonMotion_PointerCaptureLost;
    }

    private static void UpdateButtonMotionCenter(Button button)
    {
        var visual = ElementCompositionPreview.GetElementVisual(button);
        visual.CenterPoint = new Vector3((float)(button.ActualWidth / 2), (float)(button.ActualHeight / 2), 0);
    }

    private void ButtonMotion_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is Button button) UpdateButtonMotionCenter(button);
    }

    private void ButtonMotion_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not Button button || !_buttonMotionStates.TryGetValue(button, out var state)) return;
        state.IsPointerOver = true;
        if (!state.IsPressed) AnimateButtonMotion(button, -1, 1, 130);
    }

    private void ButtonMotion_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not Button button || !_buttonMotionStates.TryGetValue(button, out var state)) return;
        state.IsPointerOver = false;
        if (!state.IsPressed) AnimateButtonMotion(button, 0, 1, 120);
    }

    private void ButtonMotion_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not Button button || !_buttonMotionStates.TryGetValue(button, out var state)) return;
        state.IsPressed = true;
        AnimateButtonMotion(button, 0, 0.98f, 95);
    }

    private void ButtonMotion_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not Button button || !_buttonMotionStates.TryGetValue(button, out var state)) return;
        state.IsPressed = false;
        AnimateButtonMotion(button, state.IsPointerOver ? -1 : 0, 1, 120);
    }

    private void ButtonMotion_PointerCanceled(object sender, PointerRoutedEventArgs e)
        => ResetButtonMotion(sender);

    private void ButtonMotion_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
        => ResetButtonMotion(sender);

    private void ResetButtonMotion(object sender)
    {
        if (sender is not Button button || !_buttonMotionStates.TryGetValue(button, out var state)) return;
        state.IsPressed = false;
        AnimateButtonMotion(button, state.IsPointerOver ? -1 : 0, 1, 120);
    }

    private static void AnimateButtonMotion(Button button, float translateY, float scale, int milliseconds)
    {
        var visual = ElementCompositionPreview.GetElementVisual(button);
        var compositor = visual.Compositor;
        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0), new Vector2(0, 1));
        var translation = compositor.CreateScalarKeyFrameAnimation();
        translation.InsertKeyFrame(1, translateY, easing);
        translation.Duration = TimeSpan.FromMilliseconds(milliseconds);
        visual.StartAnimation("Translation.Y", translation);
        var scaling = compositor.CreateVector3KeyFrameAnimation();
        scaling.InsertKeyFrame(1, new Vector3(scale, scale, 1), easing);
        scaling.Duration = TimeSpan.FromMilliseconds(milliseconds);
        visual.StartAnimation("Scale", scaling);
    }
    private void RenderMonitors()
    {
        ValidateLiveCustomizationContext();
        MonitorCanvas.Children.Clear();
        // Release the old previews after the new ones are requested, so unchanged images are reused.
        using var previous = _monitorPreviews;
        _monitorPreviews = new(PreviewScale);
        if (_displayList.Count == 0 || MonitorCanvas.ActualWidth <= 0 || MonitorCanvas.ActualHeight <= 0) return;
        var labelHeight = _showMonitorNames ? 24d : 0;
        const double shellChromeHeight = 18;
        const double minimumCanvasHeight = 181;
        var descriptors = _displayList.ToDictionary(display => display.Id,
            display => Setups.GetMonitorVisualDescriptor(display, _displayList), StringComparer.OrdinalIgnoreCase);
        var layout = MonitorTopologyLayout.CalculateWithFooters(_displayList.Select(display => new MonitorTopologyItem(
            display.Id, display.X, display.Y, display.Width, display.Height, descriptors[display.Id], true)),
            MonitorCanvas.ActualWidth, minimumCanvasHeight, 8, 16, labelHeight + shellChromeHeight);
        var canvasHeight = Math.Max(minimumCanvasHeight, Math.Ceiling(layout.ContentHeight) + 16);
        if (MonitorCanvas.Height != canvasHeight) MonitorCanvas.Height = canvasHeight;
        MonitorTopologyCard.Height = canvasHeight + 30;
        foreach (var placement in layout.Placements)
        {
            var display = _displayList.First(item => string.Equals(item.Id, placement.Key, StringComparison.OrdinalIgnoreCase));
            var card = CreateMonitorShell(display, descriptors[display.Id], placement.Width, placement.Height, labelHeight);
            Canvas.SetLeft(card, placement.X);
            Canvas.SetTop(card, placement.Y);
            MonitorCanvas.Children.Add(card);
        }
    }

    private FrameworkElement CreateMonitorShell(MonitorInfo display, MonitorVisualDescriptor descriptor, double width, double height, double labelHeight)
    {
        var profile = Profile(display);
        var selected = _selected?.Id == display.Id;
        var chromeHeight = MonitorShellRenderer.FullChromeHeight(height);
        var container = new Grid { Width = width, Height = height + chromeHeight + labelHeight, Tag = display };
        container.RowDefinitions.Add(new RowDefinition { Height = new GridLength(height + chromeHeight) });
        container.RowDefinitions.Add(new RowDefinition { Height = new GridLength(labelHeight) });
        var name = MonitorDisplayName(display) + (display.IsPrimary ? "  •  PRIMARY" : "");
        container.Children.Add(MonitorShellRenderer.Create(new(descriptor, width, height, display.Width, display.Height, WallpaperPath(profile),
            profile.Mode == WallpaperMode.Live ? WallpaperFit.Fill : profile.FitMode,
            profile.Mode == WallpaperMode.Live ? null : profile.BackgroundColor, selected, true, MonitorShellRenderMode.Full, name,
            IsLiveWallpaper: profile.Mode == WallpaperMode.Live), _monitorPreviews!));
        if (labelHeight > 0)
        {
            var label = new TextBlock { Text = name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = Math.Max(1, width) };
            Grid.SetRow(label, 1);
            container.Children.Add(label);
        }
        AutomationProperties.SetName(container, name);
        ToolTipService.SetToolTip(container, name);
        container.PointerPressed += (_, _) => SelectMonitor(display, rebuildPreviews: false);
        return container;
    }

    private MonitorWallpaperProfile Profile(MonitorInfo info) => _profiles.First(profile => string.Equals(profile.MonitorId, info.Id, StringComparison.OrdinalIgnoreCase));
    private void SelectMonitor(MonitorInfo monitor, bool rebuildPreviews = true)
    {
        if (!rebuildPreviews && _selected?.Id == monitor.Id) return;
        _selected = monitor; var profile = Profile(monitor); Editor.IsHitTestVisible = true; Editor.Opacity = 1; SelectedName.Text = MonitorDisplayName(monitor); MonitorNameButton.IsEnabled = true;
        UpdateWallpaperPreviewViewport();
        AutomationProperties.SetName(MonitorNameButton, $"Rename {SelectedName.Text}");
        var displayDetails = new List<string> { monitor.Resolution };
        if (monitor.IsPrimary) displayDetails.Add("Primary display");
        displayDetails.Add(monitor.RefreshRate > 1 ? $"{monitor.RefreshRate} Hz" : "Refresh rate unavailable");
        SelectedDetails.Text = string.Join("  •  ", displayDetails);
        _updatingEditor = true;
        WallpaperModeBar.SelectedItem = profile.Mode switch
        {
            WallpaperMode.Live => LiveModeItem,
            WallpaperMode.Slideshow => SlideshowModeItem,
            _ => StaticModeItem
        };
        LiveWallpaperBox.SelectedItem = _liveCatalog?.Find(profile.LiveWallpaperId);
        UpdateWallpaperModePanels();
        ImagePathText.Text = profile.StaticImagePath ?? "No image selected";
        FolderPathText.Text = profile.SlideshowFolderPath ?? "No folder selected";
        ShuffleToggle.IsOn = profile.ShuffleEnabled;
        LoopToggle.IsOn = profile.LoopEnabled;
        FitBox.SelectedIndex = (int)profile.FitMode;
        UpdateWallpaperBackgroundControls(profile.BackgroundColor);
        TransitionBox.SelectedIndex = profile.Transition == TransitionKind.None ? 0 : 1;
        var intervalMinutes = Math.Max(1, (int)Math.Round(profile.SlideshowInterval.TotalMinutes));
        IntervalBox.SelectedIndex = Enumerable.Range(0, IntervalBox.Items.Count)
            .FirstOrDefault(index => IntervalBox.Items[index] is ComboBoxItem item && item.Tag?.ToString() == intervalMinutes.ToString(), 2);
        var descriptor = Setups.GetMonitorVisualDescriptor(monitor, _displayList);
        var styleOverride = descriptor.StyleSource == DisplayStyleSource.ManualOverride
            ? descriptor.ResolvedShellStyle
            : DisplayShellStyle.Auto;
        DisplayStyleBox.SelectedItem = FindDisplayStyleItem(styleOverride);
        DisplayStyleBox.IsEnabled = true;
        MonitorOptionsButton.IsEnabled = true;
        UpdateDisplayStyleHelper(monitor, styleOverride);
        AutomationProperties.SetName(DisplayStyleBox, $"Display style for {SelectedName.Text}");
        _updatingEditor = false;
        SetPreview(profile.Mode == WallpaperMode.Live ? LivePreview(profile.LiveWallpaperId) : profile.LastWallpaperPath ?? profile.StaticImagePath);
        ValidationText.Text = "";
        ShowSlideshowProblem(monitor.Id);
        if (rebuildPreviews) RenderMonitors();
        else
        {
            foreach (var card in MonitorCanvas.Children.OfType<Grid>())
            {
                if (card.Tag is MonitorInfo display && card.Children.FirstOrDefault() is FrameworkElement shell)
                    MonitorShellRenderer.SetSelected(shell, string.Equals(display.Id, monitor.Id, StringComparison.OrdinalIgnoreCase));
            }
        }
    }
    private ComboBoxItem? FindDisplayStyleItem(DisplayShellStyle style)
        => DisplayStyleBox.Items.OfType<ComboBoxItem>().FirstOrDefault(item =>
            Enum.TryParse<DisplayShellStyle>(item.Tag?.ToString(), out var itemStyle) && itemStyle == style);
    private string DisplayStyleLabel(DisplayShellStyle style)
        => FindDisplayStyleItem(style)?.Content?.ToString() ?? "Display style";
    private void UpdateDisplayStyleHelper(MonitorInfo monitor, DisplayShellStyle styleOverride)
    {
        var automaticDescriptor = MonitorVisualResolver.Resolve(monitor);
        var prefix = styleOverride == DisplayShellStyle.Auto ? "Detected" : "Auto detects";
        var details = new List<string> { DisplayStyleLabel(automaticDescriptor.ResolvedShellStyle) };
        if (automaticDescriptor is
            {
                PhysicalSizeConfidence: PhysicalSizeConfidence.EdidReported,
                PhysicalDiagonalInches: double diagonalInches
            })
            details.Add($"{diagonalInches:F1}\"");
        details.Add(DisplayOrientationLabel(automaticDescriptor.Orientation));
        DetectedDisplayStyleText.Text = $"{prefix}: {string.Join(" · ", details)}";
    }
    private static string DisplayOrientationLabel(DisplayOrientation orientation) => orientation switch
    {
        DisplayOrientation.Landscape => "Landscape",
        DisplayOrientation.Portrait => "Portrait",
        DisplayOrientation.LandscapeFlipped => "Landscape (flipped)",
        DisplayOrientation.PortraitFlipped => "Portrait (flipped)",
        _ => "Landscape"
    };
    private async void DisplayStyleBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingEditor || _selected is null ||
            DisplayStyleBox.SelectedItem is not ComboBoxItem item ||
            !Enum.TryParse<DisplayShellStyle>(item.Tag?.ToString(), out var styleOverride) ||
            !Enum.IsDefined(styleOverride)) return;

        Setups.SetMonitorVisualStyle(_selected, styleOverride, _displayList);
        UpdateDisplayStyleHelper(_selected, styleOverride);
        await SaveSetupStateAsync();
        RenderMonitors();
        if (SetupPanel.Visibility == Visibility.Visible) RenderSetupCards();
    }
    private string MonitorDisplayName(MonitorInfo monitor)
        => _setupManager is null ? monitor.FriendlyName : Setups.GetMonitorDisplayName(monitor, _displayList);

    private async void MonitorNameButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null || _editingMonitorName) return;
        if (_editingSetupNameId is not null)
            await CompleteSetupNameEditAsync(save: true, restoreNeutralFocus: false);
        _editingMonitorName = true;
        _monitorNameEditTarget = _selected;
        MonitorNameEditor.Text = MonitorDisplayName(_selected);
        MonitorNameButton.Visibility = Visibility.Collapsed;
        MonitorNameEditor.Visibility = Visibility.Visible;
        MonitorNameEditor.Focus(FocusState.Programmatic);
        MonitorNameEditor.SelectAll();
    }

    private async void MonitorNameEditor_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            e.Handled = true;
            await CompleteMonitorNameEditAsync(save: true, restoreNeutralFocus: true);
        }
        else if (e.Key == Windows.System.VirtualKey.Escape)
        {
            e.Handled = true;
            await CompleteMonitorNameEditAsync(save: false, restoreNeutralFocus: true);
        }
        else if (e.Key == Windows.System.VirtualKey.Tab)
        {
            e.Handled = true;
            await CompleteMonitorNameEditAsync(save: true, restoreNeutralFocus: true);
            FocusManager.TryMoveFocus(FocusNavigationDirection.Next);
        }
    }

    private async void MonitorNameEditor_LostFocus(object sender, RoutedEventArgs e)
        => await CompleteMonitorNameEditAsync(save: true, restoreNeutralFocus: false);

    private async Task CompleteMonitorNameEditAsync(bool save, bool restoreNeutralFocus)
    {
        if (!_editingMonitorName) return;
        _editingMonitorName = false;
        var target = _monitorNameEditTarget;
        _monitorNameEditTarget = null;
        MonitorNameEditor.Visibility = Visibility.Collapsed;
        MonitorNameButton.Visibility = Visibility.Visible;
        if (restoreNeutralFocus) MonitorNameButton.Focus(FocusState.Pointer);
        if (save && target is not null && _setupManager is not null)
        {
            if (!Setups.SetMonitorAlias(target, MonitorNameEditor.Text))
            {
                ShowSetupStatus($"Monitor names can contain at most {SetupManager.MaximumMonitorAliasLength} characters", showUndo: false);
            }
            else
            {
                await SaveSetupStateAsync();
                RenderMonitors();
            }
        }
        if (_selected is not null)
        {
            SelectedName.Text = MonitorDisplayName(_selected);
            AutomationProperties.SetName(MonitorNameButton, $"Rename {SelectedName.Text}");
        }
    }
    private double PreviewScale => RootGrid.XamlRoot?.RasterizationScale ?? 1;
    private void WallpaperPreviewStage_SizeChanged(object sender, SizeChangedEventArgs e) => SetPreview(_previewPath);
    private void UpdateWallpaperPreviewViewport()
    {
        var viewport = WallpaperPreviewLayout.Calculate(
            WallpaperPreviewStage.ActualWidth,
            WallpaperPreviewStage.ActualHeight,
            _selected?.Width ?? 0,
            _selected?.Height ?? 0);
        WallpaperPreviewViewport.Width = viewport.Width;
        WallpaperPreviewViewport.Height = viewport.Height;
        var width = Math.Max(1, viewport.Width);
        var height = Math.Max(1, viewport.Height);
        WallpaperPreviewSurface.Width = width;
        WallpaperPreviewSurface.Height = height;
        WallpaperPreviewSurface.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, width, height) };
    }
    private void SetPreview(string? path)
    {
        _previewPath = path;
        var exists = File.Exists(path);
        UpdateWallpaperPreviewViewport();
        EmptyPreview.Visibility = exists ? Visibility.Collapsed : Visibility.Visible;
        var live = EditorWallpaperMode == WallpaperMode.Live;
        // Pane composes the fit mode into still previews. Live wallpapers supply their own thumbnail.
        WallpaperPreview.Stretch = live ? Stretch.UniformToFill : Stretch.Fill;
        using var previous = _editorPreview;
        _editorPreview = new(PreviewScale);
        var monitor = _selected;
        WallpaperPreview.Source = !exists ? null : live ? new BitmapImage(new Uri(path!)) : _editorPreview.Create(path!,
            WallpaperPreviewSurface.Width, WallpaperPreviewSurface.Height, monitor?.Width ?? 0, monitor?.Height ?? 0,
            monitor is null ? WallpaperFit.Fit : Profile(monitor).FitMode, message =>
            {
                if (EditorWallpaperMode == WallpaperMode.Static && string.IsNullOrEmpty(ValidationText.Text)) SetWallpaperFeedback(message, success: false);
            });
        UpdateWallpaperPreviewBackground();
    }
    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        CommitEditorToProfile();
        var knownDisplays = _displayList.Select(monitor => monitor.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        await RefreshAsync();
        await RestoreLiveWallpapersAsync(_displayList.Where(monitor => !knownDisplays.Contains(monitor.Id)));
    }
    private void Canvas_SizeChanged(object sender, SizeChangedEventArgs e) => RenderMonitors();
    private void Identify_Click(object sender, RoutedEventArgs e)
    {
        ValidationText.Text = "Display identification overlays are planned; refresh and topology detection are active now.";
    }
    private void FitBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingEditor || _selected is null || FitBox.SelectedIndex < 0) return;
        Profile(_selected).FitMode = (WallpaperFit)FitBox.SelectedIndex;
        SetPreview(_previewPath);
        RenderMonitors();
    }
    private void EditorSelection_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_updatingEditor) CommitEditorToProfile();
    }
    private void EditorToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_updatingEditor) CommitEditorToProfile();
    }
    private void CommitEditorToProfile()
    {
        if (_updatingEditor || _selected is null || !_profiles.Any(profile => profile.MonitorId == _selected.Id)) return;
        var profile = Profile(_selected);
        profile.Mode = EditorWallpaperMode;
        if (profile.Mode == WallpaperMode.Live && LiveWallpaperBox.SelectedItem is LiveWallpaperPreset preset)
            profile.LiveWallpaperId = preset.Id;
        profile.ShuffleEnabled = ShuffleToggle.IsOn;
        profile.LoopEnabled = LoopToggle.IsOn;
        if (FitBox.SelectedIndex >= 0) profile.FitMode = (WallpaperFit)FitBox.SelectedIndex;
        profile.Transition = TransitionBox.SelectedIndex == 0 ? TransitionKind.None : TransitionKind.SoftFade;
        if (IntervalBox.SelectedItem is ComboBoxItem item && int.TryParse(item.Tag?.ToString(), out var minutes))
            profile.SlideshowInterval = TimeSpan.FromMinutes(minutes);
    }
    private async void ChooseImage_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return; var picker = new FileOpenPicker(); InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this)); foreach (var ext in new[] { ".jpg", ".jpeg", ".png", ".bmp", ".webp" }) picker.FileTypeFilter.Add(ext);
        var file = await picker.PickSingleFileAsync(); if (file is null) return; Profile(_selected).StaticImagePath = file.Path; ImagePathText.Text = file.Path; SetPreview(file.Path); ValidationText.Text = ""; await SaveSetupStateAsync();
    }
    private async void ChooseFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var monitor = _selected;
        var picker = new FolderPicker(); InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this)); picker.FileTypeFilter.Add("*");
        var folder = await picker.PickSingleFolderAsync();
        if (folder is null) return;
        var setupId = Setups.ActiveSetup.Id;
        var profile = Profile(monitor); profile.SlideshowFolderPath = folder.Path;
        await SaveSetupStateAsync();
        if (_selected?.Id == monitor.Id) { FolderPathText.Text = folder.Path; ValidationText.Text = "Scanning folder…"; }
        using var operation = _folderScans.Begin(monitor.Id);
        try
        {
            var result = await ImageCatalog.ScanAsync(folder.Path, operation.Token);
            if (!operation.IsCurrent || Setups.ActiveSetup.Id != setupId || profile.SlideshowFolderPath != folder.Path || _selected?.Id != monitor.Id) return;
            ShowScanResult(result);
        }
        catch (OperationCanceledException) when (operation.Token.IsCancellationRequested) { }
    }
    private async void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null || !ApplyButton.IsEnabled) return;
        var customizationMonitor = _selected.Id;
        var customizationSetup = Setups.ActiveSetup.Id;
        if (_liveSettingsMonitorId == customizationMonitor && _liveCustomizationTask is not null)
        {
            ApplyButton.IsEnabled = false;
            try { await CloseLiveCustomizationAsync(save: true, monitorId: customizationMonitor); }
            finally { if (!_exitRequested) ApplyButton.IsEnabled = true; }
            if (_exitRequested || _selected?.Id != customizationMonitor || Setups.ActiveSetup.Id != customizationSetup) return;
        }
        if (_setupChanges > 0)
        {
            SetWallpaperFeedback("Pane is switching Setups. Select Apply again in a moment.", success: false);
            return;
        }
        CommitEditorToProfile();
        var monitor = _selected;
        var setupId = Setups.ActiveSetup.Id;
        var profile = Profile(monitor);
        var mode = profile.Mode;
        ApplyButton.IsEnabled = false;
        WallpaperModeBar.IsEnabled = false;
        LiveWallpaperBox.IsEnabled = false;
        LiveCustomizeButton.IsEnabled = false;
        using var apply = _applies.Begin(monitor.Id);
        bool Current() => apply.IsCurrent && Setups.ActiveSetup.Id == setupId;
        try
        {
            if (mode == WallpaperMode.Live)
            {
                if (!await PrepareLiveRuntimeAsync(monitor, apply.Token) || !Current()) return;
                _folderScans.Cancel(monitor.Id);
                if (_selected?.Id == monitor.Id) SetWallpaperFeedback("Starting live wallpaper…", success: true);
                await StartLiveWallpaperAsync(monitor, profile, apply.Token);
                if (!Current()) return;
                await StopSlideshowAsync(monitor.Id);
            }
            else if (mode == WallpaperMode.Static)
            {
                _folderScans.Cancel(monitor.Id);
                if (!File.Exists(profile.StaticImagePath) || !ImageCatalog.IsSupported(profile.StaticImagePath!)) { ValidationText.Text = "Choose a supported wallpaper image first."; return; }
                var imagePath = profile.StaticImagePath!;
                SlideshowSession? replaced = null;
                try
                {
                    // The current slideshow keeps running until the new image is ready to show.
                    await Wallpaper.SetWallpaperAsync(monitor.Id, imagePath, profile.FitMode, apply.Token, profile.BackgroundColor, async () =>
                    {
                        replaced = _sessions.GetValueOrDefault(monitor.Id);
                        await StopSlideshowAsync(monitor.Id);
                    });
                }
                catch when (replaced is not null && Current())
                {
                    ResumeSlideshow(monitor.Id, replaced);
                    throw;
                }
                if (!Current()) return;
                profile.LastWallpaperPath = imagePath;
                _liveWallpapers?.Stop(monitor.Id);
            }
            else
            {
                var folder = profile.SlideshowFolderPath ?? "";
                using var operation = _folderScans.Begin(monitor.Id);
                ValidationText.Text = "Scanning folder…";
                var result = await ImageCatalog.ScanAsync(folder, operation.Token);
                if (!operation.IsCurrent || !Current() || profile.Mode != WallpaperMode.Slideshow || profile.SlideshowFolderPath != folder) return;
                if (!result.IsAvailable || result.Files.Count == 0) { ShowScanResult(result); return; }
                if (!await StartSlideshowAsync(monitor, profile, result.Files, setupId, apply.Token, keepTrying: false))
                {
                    if (Current() && _selected?.Id == monitor.Id)
                        SetWallpaperFeedback("Slideshow could not apply any images. Check the files and display.", success: false);
                    return;
                }
                if (!Current()) return;
                _liveWallpapers?.Stop(monitor.Id);
            }
            if (!Current()) return;
            await SaveSetupStateAsync();
            if (!Current()) return;
            if (_selected?.Id == monitor.Id)
            {
                UpdateWallpaperModePanels();
                SetWallpaperFeedback(mode switch
                {
                    WallpaperMode.Live => "Live wallpaper started",
                    WallpaperMode.Slideshow => "Slideshow started",
                    _ => "Wallpaper applied"
                }, success: true);
            }
            UpdateSetupPresentation();
            RenderMonitors();
            if (_liveRuntimeUpdated)
            {
                // The update may also let saved live wallpapers on other displays start.
                _liveRuntimeUpdated = false;
                await RestoreLiveWallpapersAsync();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { if (_selected?.Id == monitor.Id) SetWallpaperFeedback(ex.Message, success: false); }
        finally
        {
            ApplyButton.IsEnabled = true;
            WallpaperModeBar.IsEnabled = true;
            LiveWallpaperBox.IsEnabled = true;
            LiveCustomizeButton.IsEnabled = LiveWallpaperBox.SelectedItem is LiveWallpaperPreset { ControlsFile: not null };
        }
    }
    private void ShowScanResult(ImageCatalogScanResult result)
    {
        ValidationText.Foreground = new SolidColorBrush(result.IsAvailable ? ColorHelper.FromArgb(255, 183, 190, 209) : ColorHelper.FromArgb(255, 255, 123, 134));
        ValidationText.Text = result.Failure?.Message ?? (result.Files.Count == 0
            ? "This folder doesn't contain any supported images."
            : result.WasTruncated ? $"{result.Files.Count:N0} supported images (folder limit reached)" : $"{result.Files.Count:N0} supported images");
    }
    /// <summary>
    /// Starts a slideshow and reports whether its first image was applied. The display's current slideshow
    /// keeps running until that image is ready. With <paramref name="keepTrying"/> the new slideshow stays
    /// and waits when its folder, images or display are unavailable; otherwise the current one is kept.
    /// </summary>
    private async Task<bool> StartSlideshowAsync(MonitorInfo monitor, MonitorWallpaperProfile profile, IReadOnlyList<string>? files,
        string setupId, CancellationToken token, bool keepTrying)
    {
        token.ThrowIfCancellationRequested();
        SlideshowSession? session = null;
        SlideshowSession? replaced = null;
        bool Owns() => session is not null && _sessions.GetValueOrDefault(monitor.Id) == session;
        async Task TakeOverAsync()
        {
            if (Owns()) return;
            replaced = _sessions.GetValueOrDefault(monitor.Id);
            await StopSlideshowAsync(monitor.Id);
            token.ThrowIfCancellationRequested();
            _sessions[monitor.Id] = session!;
        }
        session = new SlideshowSession(monitor, profile, new WallpaperTransitionService(Wallpaper, TakeOverAsync), files);
        session.WallpaperChanged += (_, path) => DispatcherQueue.TryEnqueue(() =>
        {
            // A replaced slideshow can still have a notification waiting here.
            if (!Owns() || _setupManager?.ActiveSetup.Id != setupId) return;
            if (_selected?.Id == monitor.Id && EditorWallpaperMode == WallpaperMode.Slideshow) SetPreview(path);
            RenderMonitors();
        });
        session.ProblemChanged += (_, _) => DispatcherQueue.TryEnqueue(() =>
        {
            if (!Owns() || _setupManager?.ActiveSetup.Id != setupId || _selected?.Id != monitor.Id) return;
            if (session.Problem is null && EditorWallpaperMode == WallpaperMode.Slideshow) SetWallpaperFeedback("Slideshow resumed", success: true);
            else ShowSlideshowProblem(monitor.Id);
        });
        if (keepTrying) await TakeOverAsync();
        bool applied;
        using (token.Register(session.Stop))
        {
            session.Start();
            applied = await session.FirstApplied;
        }
        if (token.IsCancellationRequested || Setups.ActiveSetup.Id != setupId)
        {
            if (Owns()) _sessions.Remove(monitor.Id);
            await session.DisposeAsync();
            throw new OperationCanceledException(token);
        }
        if (applied || keepTrying) return applied && Owns();
        if (Owns()) _sessions.Remove(monitor.Id);
        await session.DisposeAsync();
        if (replaced is not null && !token.IsCancellationRequested) ResumeSlideshow(monitor.Id, replaced);
        return false;
    }
    private void ResumeSlideshow(string monitorId, SlideshowSession session)
    {
        _sessions[monitorId] = session;
        session.Start();
    }
    private void ShowSlideshowProblem(string monitorId)
    {
        if (EditorWallpaperMode == WallpaperMode.Slideshow && _sessions.GetValueOrDefault(monitorId)?.Problem is { } problem)
            SetWallpaperFeedback(problem, success: false);
    }
    private async Task StopSlideshowAsync(string monitorId)
    {
        if (!_sessions.Remove(monitorId, out var session)) return;
        session.Stop();
        await session.DisposeAsync();
    }
    private async Task StopAllSessionsAsync()
    {
        await CloseLiveCustomizationAsync();
        _liveWallpapers?.StopAll();
        var sessions = _sessions.Values.ToArray();
        _sessions.Clear();
        foreach (var session in sessions) session.Stop();
        foreach (var session in sessions) await session.DisposeAsync();
    }
}

