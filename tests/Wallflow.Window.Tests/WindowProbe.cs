using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using SkiaSharp;
using Wallflow.Core;

namespace Wallflow;

public static class WindowProbe
{
    internal static readonly string Root = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath!)!, "probe-data");

    [STAThread]
    public static void Main()
    {
        if (Directory.Exists(Root)) Directory.Delete(Root, true);
        Directory.CreateDirectory(Root);
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(parameters =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new ProbeApp();
        });
    }

    internal static void Report(string text) => File.AppendAllText(Path.Combine(Root, "result.txt"), text + "\n");

    private sealed class ProbeApp() : App(new SingleInstanceActivationCoordinator(), PaneStartupOptions.Parse(["--smoke-test"]),
        new PaneStartupPreferenceStore(Path.Combine(Root, "preferences.json")))
    {
        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            PaneDiagnostics.Start(Root);
            var window = new MainWindow(PaneStartupOptions.Parse(["--smoke-test"]), new PaneStartupPreferenceStore(Path.Combine(Root, "preferences.json")));
            window.AppWindow.Move(new(-20000, -20000));
            window.RunProbe();
            window.Activate();
        }
    }

    internal sealed class RecordingWallpaperService : IWallpaperService
    {
        public List<(string Monitor, string File)> Commits { get; } = [];
        public List<(string Monitor, string File)> Started { get; } = [];
        public Dictionary<string, TaskCompletionSource> Gates { get; } = [];
        public HashSet<string> BadFiles { get; } = [];
        public HashSet<string> FailingDisplays { get; } = [];

        // Follows the same order as the real service: prepare, check, beforeCommit, check, commit.
        public async Task SetWallpaperAsync(string monitorId, string imagePath, WallpaperFit fit, CancellationToken token = default,
            string? backgroundColor = null, Func<Task>? beforeCommit = null)
        {
            var file = Path.GetFileName(imagePath);
            Started.Add((monitorId, file));
            if (Gates.TryGetValue(file, out var gate)) await gate.Task;
            await Task.Yield();
            if (BadFiles.Contains(file)) throw new WallpaperItemException("Damaged probe image.", new InvalidDataException());
            token.ThrowIfCancellationRequested();
            if (beforeCommit is not null) { await beforeCommit(); token.ThrowIfCancellationRequested(); }
            if (FailingDisplays.Contains(monitorId)) throw new WallpaperDisplayException("Probe display is unavailable.", new COMException());
            Commits.Add((monitorId, file));
        }

        public Task<string?> GetWallpaperAsync(string monitorId, CancellationToken token = default) => Task.FromResult<string?>(null);
        private sealed class COMException() : System.Runtime.InteropServices.COMException("Probe");
    }

    internal sealed class PretendMonitors : IMonitorService
    {
        public Task<IReadOnlyList<MonitorInfo>> GetMonitorsAsync(CancellationToken token = default) => Task.FromResult<IReadOnlyList<MonitorInfo>>(
        [
            new("probe-main", "PROBE1", "Main", 0, 0, 3840, 2160, true),
            new("probe-tall", "PROBE2", "Tall", 3840, 0, 1080, 1920, false),
            new("probe-wide", "PROBE3", "Wide", 0, 2160, 3440, 1440, false)
        ]);
    }

    internal static string Picture(string name, int width, int height, SKEncodedImageFormat format = SKEncodedImageFormat.Jpeg)
    {
        var path = Path.Combine(Root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint())
            foreach (var (color, x, y) in new[] { (SKColors.Red, 0, 0), (SKColors.Lime, 1, 0), (SKColors.Blue, 0, 1), (SKColors.Yellow, 1, 1) })
            {
                paint.Color = color;
                canvas.DrawRect(SKRect.Create(x * width / 2f, y * height / 2f, width / 2f, height / 2f), paint);
            }
        using var data = bitmap.Encode(format, 92);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }
}

public sealed partial class MainWindow
{
    private WindowProbe.RecordingWallpaperService _probe = null!;

    internal void RunProbe()
    {
        // The normal startup reads the user's data, so the probe replaces it.
        _initialized = true;
        _probe = new();
        void Set(string field, object value) => typeof(MainWindow).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(this, value);
        Set(nameof(_monitors), new WindowProbe.PretendMonitors());
        Set(nameof(_wallpaper), _probe);
        Set(nameof(_settingsFolder), WindowProbe.Root);
        Set(nameof(_setupStore), new SetupStateStore(Path.Combine(WindowProbe.Root, "setups.json"),
            Path.Combine(WindowProbe.Root, "profiles.json"), Path.Combine(WindowProbe.Root, "setup-name.txt")));
        RootGrid.Loaded += async (_, _) =>
        {
            try { await ProbeAsync(); WindowProbe.Report("PASS: all window checks."); }
            catch (Exception error) { WindowProbe.Report("FAIL: " + error); Environment.ExitCode = 1; }
            finally { _exitRequested = true; Close(); }
        };
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        WindowProbe.Report("ok: " + message);
    }

    private static async Task Until(Func<bool> condition, string message)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            if (watch.Elapsed > TimeSpan.FromSeconds(10)) throw new TimeoutException(message);
            await Task.Delay(15);
        }
        WindowProbe.Report($"ok: {message} ({watch.ElapsedMilliseconds} ms)");
    }

    private MonitorWallpaperProfile ProbeProfile(int display) => Profile(_displayList[display]);
    private bool Committed(string file) => _probe.Commits.Any(item => item.File == file);
    private void ProbeSelect(int display) => SelectMonitor(_displayList[display]);

    private async Task ProbeAsync()
    {
        InitializeWindowSizing();
        var photo = WindowProbe.Picture("photo.jpg", 6000, 3000);
        var next = WindowProbe.Picture("next.jpg", 800, 600);
        var other = WindowProbe.Picture("other.jpg", 800, 600);
        var small = WindowProbe.Picture("small.png", 1000, 500, SKEncodedImageFormat.Png);
        foreach (var name in new[] { "a1.jpg", "a2.jpg", "b1.jpg", "b2.jpg", "bad1.jpg", "bad2.jpg" })
            WindowProbe.Picture(Path.Combine("folder-" + name[..^5], name), 640, 360);
        _probe.BadFiles.UnionWith(["bad1.jpg", "bad2.jpg", "damaged.jpg"]);

        var loaded = await SetupStore.LoadOrCreateAsync();
        _canSaveSetupState = loaded.CanSave;
        _setupManager = new SetupManager(loaded.State);
        _profiles = Setups.ActiveSetup.MonitorProfiles;
        await RefreshAsync();

        // Startup: one missing folder, one working folder.
        (ProbeProfile(0).Mode, ProbeProfile(0).SlideshowFolderPath) = (WallpaperMode.Slideshow, Path.Combine(WindowProbe.Root, "missing"));
        (ProbeProfile(1).Mode, ProbeProfile(1).SlideshowFolderPath) = (WallpaperMode.Slideshow, Path.Combine(WindowProbe.Root, "folder-a"));
        ProbeProfile(1).ShuffleEnabled = false;
        ProbeSelect(0);
        await Task.WhenAll(_displayList.Select(InitializePersistedSlideshowAsync));
        Check(Committed("a1.jpg"), "a missing folder does not hold back another display");
        await Until(() => ValidationText.Text.Contains("will start when it is available"), "the waiting slideshow explains itself");
        ProbeSelect(1); ProbeSelect(0);
        Check(ValidationText.Text.Contains("will start when it is available"), "the explanation returns when the display is selected again");

        // Static Apply over a running slideshow.
        ProbeSelect(1);
        WallpaperModeBar.SelectedItem = StaticModeItem;
        ProbeProfile(1).StaticImagePath = next;
        var running = _sessions[_displayList[1].Id];
        var gate = _probe.Gates["next.jpg"] = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Apply_Click(this, new());
        await Until(() => _probe.Started.Any(item => item.File == "next.jpg"), "the replacement starts preparing");
        Check(_sessions.GetValueOrDefault(_displayList[1].Id) == running && !running.Completion.IsCompleted, "the slideshow keeps running while its replacement is prepared");
        gate.SetResult();
        await Until(() => ApplyButton.IsEnabled, "the static Apply finishes");
        Check(_probe.Commits[^1].File == "next.jpg" && !_sessions.ContainsKey(_displayList[1].Id) && running.Completion.IsCompleted, "the slideshow stops when the new wallpaper lands");

        // Slideshow, then failed replacements.
        WallpaperModeBar.SelectedItem = SlideshowModeItem;
        Apply_Click(this, new());
        await Until(() => ApplyButton.IsEnabled && _sessions.ContainsKey(_displayList[1].Id), "a slideshow starts again");
        running = _sessions[_displayList[1].Id];
        WallpaperModeBar.SelectedItem = StaticModeItem;
        ProbeProfile(1).StaticImagePath = WindowProbe.Picture("damaged.jpg", 100, 100);
        Apply_Click(this, new());
        await Until(() => ApplyButton.IsEnabled, "a damaged image is refused");
        Check(ValidationText.Text == "Damaged probe image." && _sessions[_displayList[1].Id] == running && !running.Completion.IsCompleted, "the slideshow survives a damaged replacement");
        WallpaperModeBar.SelectedItem = SlideshowModeItem;
        ProbeProfile(1).SlideshowFolderPath = Path.Combine(WindowProbe.Root, "folder-bad");
        Apply_Click(this, new());
        await Until(() => ApplyButton.IsEnabled, "a folder of damaged images is refused");
        Check(_sessions[_displayList[1].Id] == running && !running.Completion.IsCompleted, "the slideshow survives a folder of damaged images");
        _probe.FailingDisplays.Add(_displayList[1].Id);
        WallpaperModeBar.SelectedItem = StaticModeItem;
        ProbeProfile(1).StaticImagePath = other;
        var attempts = _probe.Started.Count;
        Apply_Click(this, new());
        await Until(() => ApplyButton.IsEnabled && _probe.Started.Count >= attempts + 2, "a display failure is reported");
        await Task.Delay(500);
        Check(_sessions[_displayList[1].Id] == running && !running.Completion.IsCompleted && _probe.Started.Count == attempts + 2,
            "the slideshow resumes after a display failure and makes one attempt");
        _probe.FailingDisplays.Clear();

        // An unfinished Apply must not land in the next Setup.
        ProbeSelect(2);
        WallpaperModeBar.SelectedItem = StaticModeItem;
        ProbeProfile(2).StaticImagePath = other;
        var second = Setups.CreateFromCurrent("Second");
        Setups.Activate(Setups.State.Setups.First(setup => setup.Id != second.Id).Id);
        _profiles = Setups.ActiveSetup.MonitorProfiles;
        foreach (var profile in second.MonitorProfiles) (profile.Mode, profile.StaticImagePath) = (WallpaperMode.Static, photo);
        ProbeSelect(2);
        ProbeProfile(2).StaticImagePath = other;
        gate = _probe.Gates["other.jpg"] = new(TaskCreationOptions.RunContinuationsAsynchronously);
        attempts = _probe.Started.Count;
        Apply_Click(this, new());
        await Until(() => _probe.Started.Count > attempts, "an Apply is waiting");
        var commits = _probe.Commits.Count;
        await SwitchSetupAsync(second.Id, offerUndo: false);
        gate.SetResult();
        await Until(() => ApplyButton.IsEnabled, "the cancelled Apply ends");
        await Task.Delay(200);
        Check(_probe.Commits.Skip(commits).Count(item => item.File == "photo.jpg") == 3 && !Committed("other.jpg"), "the Setup switch wins on every display");
        Check(_sessions.Count == 0, "the old Setup's slideshows are stopped");

        // One slow display does not hold back the others during a Setup switch.
        var third = Setups.CreateFromCurrent("Third");
        Setups.Activate(second.Id);
        _profiles = second.MonitorProfiles;
        third.MonitorProfiles[0].StaticImagePath = next;
        gate = _probe.Gates["next.jpg"] = new(TaskCreationOptions.RunContinuationsAsynchronously);
        commits = _probe.Commits.Count;
        var switching = SwitchSetupAsync(third.Id, offerUndo: false);
        await Until(() => _probe.Commits.Count == commits + 2, "the other displays finish while one is slow");
        gate.SetResult();
        await switching;
        Check(_probe.Commits[^1].File == "next.jpg", "the slow display finishes last");

        await ProbeApplyDuringSwitchAsync();
        await ProbeWebViewUpdateAsync();
        await ProbePreviewsAsync(photo, small);
    }

    // A display that the next Setup leaves alone gets no new Apply that could cancel an older one.
    private async Task ProbeApplyDuringSwitchAsync()
    {
        var destination = Setups.State.Setups.First(setup => setup.Name == "Second");
        destination.MonitorProfiles[2].Enabled = false;
        var from = Setups.ActiveSetup;
        ProbeSelect(1);
        (ProbeProfile(1).Mode, ProbeProfile(1).SlideshowFolderPath) = (WallpaperMode.Slideshow, Path.Combine(WindowProbe.Root, "folder-b"));
        ProbeSelect(1);
        var hold = _probe.Gates["b1.jpg"] = _probe.Gates["b2.jpg"] = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var slideshow = InitializePersistedSlideshowAsync(_displayList[1]);
        await Until(() => _probe.Started[^1].File.StartsWith('b'), "a slideshow is busy when the switch begins");
        ProbeSelect(2);
        WallpaperModeBar.SelectedItem = StaticModeItem;
        ProbeProfile(2).StaticImagePath = WindowProbe.Picture("late.jpg", 640, 360);
        var late = _probe.Gates["late.jpg"] = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var switching = SwitchSetupAsync(destination.Id, offerUndo: false);
        await Task.Delay(300);
        Check(Setups.ActiveSetup == from && !switching.IsCompleted, "the switch is waiting for the old slideshow");
        Apply_Click(this, new());
        await Task.Delay(100);
        hold.SetResult();
        await switching;
        await slideshow;
        late.SetResult();
        await Until(() => ApplyButton.IsEnabled, "Apply is available after the switch");
        await Task.Delay(200);
        Check(Setups.ActiveSetup == destination && !Committed("late.jpg") && _sessions.Count == 0, "an Apply made during a switch never lands in the new Setup");
        destination.MonitorProfiles[2].Enabled = true;
    }

    // No real update runs here. The display lookup returns nothing, so a start that is
    // allowed to go ahead stops with a known message before it creates a renderer.
    private async Task ProbeWebViewUpdateAsync()
    {
        const string started = "This display is disconnected.";
        var version = (string?)"143.0.0.0";
        System.Drawing.Rectangle? display = null;
        var (exitCode, installs, updates) = (0, "159.0.1.1", 0);
        _liveRuntime = new(() => version, () => { updates++; if (exitCode == 0) version = installs; return Task.FromResult(exitCode); });
        _liveCatalog = new(WindowProbe.Root);
        _liveWallpapers = new(_liveCatalog, WindowProbe.Root, DispatcherQueue, null, _ => display);
        var live = LiveWallpaperCatalog.Presets[0];

        async Task<string> ApplyAsync(string? button)
        {
            foreach (var index in Enumerable.Range(0, 3)) (ProbeProfile(index).Mode, ProbeProfile(index).LiveWallpaperId) = (WallpaperMode.Live, live.Id);
            ProbeSelect(0);
            ValidationText.Text = "";
            Apply_Click(this, new());
            if (button is not null) await PressAsync(button);
            await Until(() => ApplyButton.IsEnabled, "the live Apply ends");
            return ValidationText.Text;
        }
        async Task PressAsync(string button)
        {
            Microsoft.UI.Xaml.Controls.Button? found = null;
            await Until(() => (found = Descendants(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(RootGrid.XamlRoot).Select(popup => popup.Child))
                .OfType<Microsoft.UI.Xaml.Controls.Button>().FirstOrDefault(item => item.Content as string == button)) is not null, $"the prompt offers \"{button}\"");
            if (updates == 0) await Task.Delay(400);
            new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(found!).Invoke();
        }
        static IEnumerable<DependencyObject> Descendants(IEnumerable<DependencyObject> roots) => roots.SelectMany(root => Descendants(
            Enumerable.Range(0, Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root)).Select(index => Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, index))).Prepend(root));

        Check(await ApplyAsync("Not now") == started && updates == 0, "an old WebView2 is still tried after Not now");
        version = null;
        Check((await ApplyAsync("Not now")).Contains("Select Apply to install it") && updates == 0, "a missing WebView2 is explained after Not now");
        exitCode = 1;
        Check((await ApplyAsync("Install now")).Contains("wasn't updated") && updates == 1, "a failed install is explained and starts nothing");
        exitCode = 3010;
        Check((await ApplyAsync("Install now")).Contains("Restart Windows"), "a required restart is explained");
        (exitCode, installs) = (0, "140.0.0.0");
        Check((await ApplyAsync("Install now")).Contains("wasn't updated"), "a version that is still too old is not accepted");
        installs = "159.0.1.1";
        Check(await ApplyAsync("Update now") == started && updates == 4, "the wallpaper starts by itself after the update");
        Check(await ApplyAsync(null) == started && updates == 4, "a current WebView2 gets no prompt");

        // The real loader, pointed at an empty folder, behaves like a PC without WebView2.
        const string setting = "WEBVIEW2_BROWSER_EXECUTABLE_FOLDER";
        Environment.SetEnvironmentVariable(setting, Directory.CreateDirectory(Path.Combine(WindowProbe.Root, "no-webview")).FullName);
        try
        {
            Check(new LiveWallpaperRuntime().IsMissing, "a missing WebView2 is detected by the real check");
            var message = "";
            try { await new LiveWallpaperService(_liveCatalog, Path.Combine(WindowProbe.Root, "fresh"), DispatcherQueue, null).CheckReadinessAsync(); }
            catch (LiveWallpaperRuntimeException error) { message = error.Message; }
            Check(message.Contains("Select Apply to install it"), "the real renderer reports a missing WebView2");

            // A saved live wallpaper after a portable update, on a PC without WebView2. The start fails before
            // it reaches the desktop. After the pretend update the display lookup stops it again.
            foreach (var index in Enumerable.Range(0, 3)) (ProbeProfile(index).Mode, ProbeProfile(index).LiveWallpaperStopped) = (WallpaperMode.Static, false);
            (ProbeProfile(0).Mode, ProbeProfile(0).LiveWallpaperId) = (WallpaperMode.Live, live.Id);
            ProbeSelect(0);
            _liveWallpapers = new(_liveCatalog, Path.Combine(WindowProbe.Root, "saved"), DispatcherQueue, null, _ => display);
            (version, updates, display, _windowActive) = (null, 0, new(-20000, -20000, 64, 36), false);
            await RestoreLiveWallpapersAsync();
            await Task.Delay(100);
            Check(_savedLiveNeedsUpdate && !_savedLiveUpdateOffered && SetupStatusText.Text.Contains("needs Microsoft Edge WebView2"),
                "a saved live wallpaper explains itself and waits for the window");
            (_windowActive, display) = (true, null);
            ProbeProfile(0).Mode = WallpaperMode.Static;
            await OfferSavedLiveUpdateAsync();
            Check(!_savedLiveUpdateOffered && !_offeringSavedLiveUpdate, "nothing is offered while the Setup has no live wallpaper waiting");
            ProbeProfile(0).Mode = WallpaperMode.Live;
            var other = CreateDialog("Another prompt", "Pretend", "OK");
            var opened = other.ShowAsync();
            await Task.Delay(300);
            await OfferSavedLiveUpdateAsync();
            Check(!_savedLiveUpdateOffered && updates == 0, "another open prompt only delays the offer");
            other.Hide();
            await opened;
            var offer = OfferSavedLiveUpdateAsync();
            await PressAsync("Install now");
            await offer.WaitAsync(TimeSpan.FromSeconds(10));
            Check(updates == 1 && ValidationText.Text == started, "the saved wallpaper starts again after the update");
            await OfferSavedLiveUpdateAsync();
            Check(updates == 1, "the update is offered only once");
        }
        finally { Environment.SetEnvironmentVariable(setting, null); }
        Check(!new LiveWallpaperRuntime().NeedsUpdate, "this PC's WebView2 is accepted by the real check");

        // Photos never look at WebView2.
        version = null;
        WallpaperModeBar.SelectedItem = StaticModeItem;
        ProbeProfile(0).StaticImagePath = WindowProbe.Picture("plain.jpg", 640, 360);
        Apply_Click(this, new());
        await Until(() => ApplyButton.IsEnabled && Committed("plain.jpg"), "a photo applies without a prompt");
        _liveWallpapers = null;
    }

    private async Task ProbePreviewsAsync(string photo, string small)
    {
        ProbeSelect(0);
        WallpaperModeBar.SelectedItem = StaticModeItem;
        foreach (var (path, fit) in new[] { photo, small }.SelectMany(path => Enumerable.Range(0, FitBox.Items.Count).Select(fit => (path, fit))))
        {
            foreach (var index in Enumerable.Range(0, 3)) (ProbeProfile(index).StaticImagePath, ProbeProfile(index).LastWallpaperPath, ProbeProfile(index).FitMode, ProbeProfile(index).BackgroundColor) = (path, path, (WallpaperFit)fit, "#FF00FF");
            var watch = Stopwatch.StartNew();
            ProbeSelect(0);
            while (WallpaperPreview.Source is BitmapImage { PixelWidth: 0 }) { if (watch.ElapsedMilliseconds > 10000) throw new TimeoutException("preview"); await Task.Delay(5); }
            var elapsed = watch.ElapsedMilliseconds;
            await Task.Delay(400);
            var name = $"{Path.GetFileNameWithoutExtension(path)}-{(WallpaperFit)fit}";
            await SaveAsync(WallpaperPreviewViewport, name + "-editor.png");
            await SaveAsync(MonitorCanvas, name + "-displays.png");
            WindowProbe.Report($"preview {name}: {elapsed} ms at {((BitmapImage)WallpaperPreview.Source!).PixelWidth}px");

            // Compare the editor preview with what the display itself would show.
            using var desktop = new MemoryStream();
            using (var input = File.OpenRead(path)) WallpaperRaster.Render(input, desktop, 3840, 2160, (WallpaperFit)fit, "#FF00FF");
            using var expected = SKBitmap.Decode(desktop.ToArray());
            using var actual = SKBitmap.Decode(Path.Combine(WindowProbe.Root, name + "-editor.png"));
            var wrong = 0;
            for (var y = 1; y < 20; y++)
                for (var x = 1; x < 20; x++)
                {
                    SKColor At(SKBitmap bitmap) => bitmap.GetPixel((int)(bitmap.Width * (x / 20d + .013)), (int)(bitmap.Height * (y / 20d + .013)));
                    var (left, right) = (At(expected), At(actual));
                    if (Math.Abs(left.Red - right.Red) + Math.Abs(left.Green - right.Green) + Math.Abs(left.Blue - right.Blue) > 60) wrong++;
                }
            Check(wrong <= 3, $"the {name} preview matches the display ({wrong} of 361 samples differ)");
        }

        var damaged = Path.Combine(WindowProbe.Root, "truncated.jpg");
        File.WriteAllBytes(damaged, File.ReadAllBytes(photo)[..^2000]);
        ValidationText.Text = "";
        SetPreview(damaged);
        await Until(() => ValidationText.Text.Contains("incomplete or damaged"), "a damaged photo explains why it has no preview");
        OpenSetupPanel();
        await Task.Delay(700);
        await SaveAsync(SetupCardsPanel, "setups.png");
    }

    private static async Task SaveAsync(UIElement element, string name)
    {
        var target = new RenderTargetBitmap();
        await target.RenderAsync(element);
        var pixels = (await target.GetPixelsAsync()).ToArray();
        using var bitmap = new SKBitmap(new SKImageInfo(target.PixelWidth, target.PixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul));
        System.Runtime.InteropServices.Marshal.Copy(pixels, 0, bitmap.GetPixels(), pixels.Length);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        await File.WriteAllBytesAsync(Path.Combine(WindowProbe.Root, name), data.ToArray());
    }
}
