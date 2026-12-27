using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI.Dispatching;
using Microsoft.Web.WebView2.Core;
using Wallflow.Core;
using Forms = System.Windows.Forms;

namespace Wallflow;

internal sealed class LiveWallpaperService
{
    private readonly LiveWallpaperCatalog _catalog;
    private readonly LiveWallpaperRuntime _runtime = new();
    private readonly string _browserData;
    private readonly Func<string, Rectangle?> _findDisplay;
    private readonly Func<DesktopWallpaperWindow.DesktopLayer> _findLayer;
    private readonly DispatcherQueueTimer _timer;
    private readonly Dictionary<string, Assignment> _playing = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CancellationTokenSource> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LiveWallpaperPreset> _pendingPresets = new(StringComparer.OrdinalIgnoreCase);
    private Task<CoreWebView2Environment>? _environment;
    private readonly SemaphoreSlim _rendererGate = new(1, 1);
    private LoopbackAudio? _audio;
    private long _nextDesktopCheck;
    private string? _outputId;
    private bool _desktopForeground;

    public LiveWallpaperService(LiveWallpaperCatalog catalog, string settingsDirectory, DispatcherQueue dispatcher, string? outputId,
        Func<string, Rectangle?>? findDisplay = null, Func<DesktopWallpaperWindow.DesktopLayer>? findLayer = null)
    {
        _catalog = catalog;
        _browserData = Path.Combine(settingsDirectory, "LiveWallpaperWebView2");
        _findDisplay = findDisplay ?? FindDisplay;
        _findLayer = findLayer ?? DesktopWallpaperWindow.FindLayer;
        _outputId = outputId;
        _timer = dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(40);
        _timer.Tick += (_, _) => Tick();
    }

    public async Task PlayAsync(MonitorInfo monitor, LiveWallpaperPreset preset, IReadOnlyDictionary<string, JsonElement>? values, CancellationToken token = default)
    {
        CancelPending(monitor.Id);
        using var pending = CancellationTokenSource.CreateLinkedTokenSource(token);
        _pending[monitor.Id] = pending;
        _pendingPresets[monitor.Id] = preset;
        var assignment = new Assignment(monitor, preset, values is null ? [] : new(values));
        var entered = false;
        try
        {
            var bounds = _findDisplay(monitor.DeviceName) ?? throw new InvalidOperationException("This display is disconnected.");
            // Check the package before releasing the current scene. Serialize controller
            // creation so a cancelled start finishes cleaning up before its replacement.
            _ = _catalog.PathFor(preset);
            await _rendererGate.WaitAsync(pending.Token);
            entered = true;
            pending.Token.ThrowIfCancellationRequested();
            if (_playing.TryGetValue(monitor.Id, out var previous))
            {
                PaneDiagnostics.Record($"Releasing {previous.Preset.Id} before starting {preset.Id}.");
                previous.CloseView();
                if (!_playing.Values.Any(item => item.View is not null && item.UsesAudio)) StopCapture();
            }
            await OpenAsync(assignment, bounds, pending.Token);
            pending.Token.ThrowIfCancellationRequested();
            if (_playing.Remove(monitor.Id, out var old)) old.Dispose();
            _playing.Add(monitor.Id, assignment);
            _nextDesktopCheck = 0;
            _timer.Start();
        }
        catch
        {
            assignment.Dispose();
            throw;
        }
        finally
        {
            if (entered) _rendererGate.Release();
            if (_pending.TryGetValue(monitor.Id, out var current) && current == pending)
            {
                _pending.Remove(monitor.Id);
                _pendingPresets.Remove(monitor.Id);
            }
        }
    }

    public async Task UpdateOptionsAsync(string monitorId, LiveWallpaperPreset preset, IReadOnlyDictionary<string, JsonElement> options,
        IReadOnlyDictionary<string, JsonElement> effectiveValues)
    {
        if (!_playing.TryGetValue(monitorId, out var assignment) || assignment.Preset != preset) return;
        assignment.Values = new(effectiveValues);
        if (assignment.View is not null) await assignment.View.SendOptionsAsync(options);
        _nextDesktopCheck = 0;
    }

    public Task SendCommandAsync(string monitorId, LiveWallpaperPreset preset, string key, JsonElement value)
        => _playing.TryGetValue(monitorId, out var assignment) && assignment.Preset == preset && assignment.View is { } view
            ? view.SendOptionsAsync(new Dictionary<string, JsonElement> { [key] = value })
            : Task.CompletedTask;

    public void SetAudioOutput(string? outputId)
    {
        if (_outputId == outputId) return;
        _outputId = outputId;
        StopCapture();
        _nextDesktopCheck = 0;
    }

    public void Stop(string monitorId)
    {
        CancelPending(monitorId);
        if (_playing.Remove(monitorId, out var assignment)) assignment.Dispose();
        if (_playing.Count > 0) return;
        _timer.Stop();
        StopCapture();
    }

    public void StopAll()
    {
        foreach (var pending in _pending.Values) pending.Cancel();
        _pending.Clear();
        _pendingPresets.Clear();
        foreach (var assignment in _playing.Values) assignment.Dispose();
        _playing.Clear();
        _timer.Stop();
        StopCapture();
    }

    private void CancelPending(string monitorId)
    {
        _pendingPresets.Remove(monitorId);
        if (_pending.Remove(monitorId, out var pending)) pending.Cancel();
    }

    public void StopWallpaper(string wallpaperId)
    {
        var monitors = _playing.Where(pair => pair.Value.Preset.Id == wallpaperId).Select(pair => pair.Key)
            .Concat(_pendingPresets.Where(pair => pair.Value.Id == wallpaperId).Select(pair => pair.Key)).Distinct().ToArray();
        foreach (var monitor in monitors) Stop(monitor);
    }

    public bool IsPlaying(string monitorId) => _playing.ContainsKey(monitorId) || _pending.ContainsKey(monitorId);

    public bool IsPlaying(string monitorId, LiveWallpaperPreset preset)
        => _playing.TryGetValue(monitorId, out var assignment) && assignment.Preset == preset;

    public PlaybackSnapshot? CapturePlayback(string monitorId)
        => _playing.TryGetValue(monitorId, out var assignment)
            ? new(assignment.Monitor, assignment.Preset, new Dictionary<string, JsonElement>(assignment.Values), assignment.Id) : null;

    public bool IsCurrentPlayback(PlaybackSnapshot snapshot)
        => !_pending.ContainsKey(snapshot.Monitor.Id) && _playing.TryGetValue(snapshot.Monitor.Id, out var assignment) && assignment.Id == snapshot.Id;

    internal sealed record PlaybackSnapshot(MonitorInfo Monitor, LiveWallpaperPreset Preset, IReadOnlyDictionary<string, JsonElement> Values, Guid Id);

    public async Task CheckReadinessAsync()
    {
        PaneDiagnostics.Record("Checking live wallpaper support.");
        await EnvironmentAsync().WaitAsync(TimeSpan.FromSeconds(15));
        var layer = _findLayer();
        PaneDiagnostics.Record(layer.Raised ? "Windows raised desktop layer is ready." : "Windows desktop wallpaper layer is ready.");
    }

    /// <summary>
    /// Moves running wallpapers to a WebView2 that was just updated. An open browser keeps its old version, so every
    /// renderer closes first. The timer then opens them again. Returns false when the old browser is still running.
    /// </summary>
    public async Task<bool> UseUpdatedRuntimeAsync(CancellationToken token, Version? minimum = null)
    {
        await _rendererGate.WaitAsync(token);
        try
        {
            if (_environment is not { IsCompletedSuccessfully: true } created)
            {
                _environment = null;
                return true;
            }
            var environment = created.Result;
            if (!PaneRuntimePolicy.NeedsUpgrade(environment.BrowserVersionString.Split(' ')[0], minimum ?? PaneRuntimePolicy.MinimumWebView2)) return true;
            PaneDiagnostics.Record($"Closing WebView2 {environment.BrowserVersionString} to use the updated version.");
            var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            environment.BrowserProcessExited += (_, _) => exited.TrySetResult();
            var running = environment.GetProcessInfos().Count > 0;
            foreach (var assignment in _playing.Values) assignment.CloseView();
            _environment = null;
            if (!running) return true;
            try { await exited.Task.WaitAsync(TimeSpan.FromSeconds(10), token); }
            catch (TimeoutException) { return false; }
            return true;
        }
        finally { _rendererGate.Release(); }
    }

    private async Task<CoreWebView2Environment> EnvironmentAsync()
    {
        // Reuse one browser process and cache for all displays.
        var task = _environment ??= CreateEnvironmentAsync();
        try { return await task; }
        catch
        {
            if (_environment == task) _environment = null;
            throw;
        }
    }

    private async Task<CoreWebView2Environment> CreateEnvironmentAsync()
    {
        try
        {
            Directory.CreateDirectory(_browserData);
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: _browserData);
            PaneDiagnostics.Record($"WebView2 environment ready ({environment.BrowserVersionString}).");
            return environment;
        }
        catch (WebView2RuntimeNotFoundException exception)
        {
            PaneDiagnostics.Failure("Finding WebView2", exception);
            throw new LiveWallpaperRuntimeException(_runtime.Explanation, exception);
        }
        catch (UnauthorizedAccessException exception)
        {
            PaneDiagnostics.Failure("Creating the WebView2 data folder", exception);
            throw new InvalidOperationException("Pane couldn't write to its local live wallpaper browser folder.", exception);
        }
        catch (Exception exception) when (exception is COMException or DllNotFoundException or FileNotFoundException)
        {
            PaneDiagnostics.Failure("Starting the WebView2 environment", exception);
            if (_runtime.NeedsUpdate) throw new LiveWallpaperRuntimeException(_runtime.Explanation, exception);
            throw new InvalidOperationException($"The live wallpaper browser couldn't start (0x{exception.HResult:X8}). {exception.Message}", exception);
        }
    }

    private async Task OpenAsync(Assignment assignment, Rectangle bounds, CancellationToken token)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await OpenRendererAsync(assignment, bounds, token);
                return;
            }
            catch (Exception exception) when (LiveWallpaperStartPolicy.ShouldRetry(exception, attempt))
            {
                token.ThrowIfCancellationRequested();
                PaneDiagnostics.Record($"WebView2 is still changing state; retrying {assignment.Preset.Id} (attempt {attempt + 2}).");
                // An active controller owns this shared browser environment. Keep it
                // while opening another display rather than creating competing environments.
                if (!_playing.Values.Any(item => item.View is not null)) _environment = null;
                await Task.Delay(250 * (attempt + 1), token);
            }
        }
    }

    private async Task OpenRendererAsync(Assignment assignment, Rectangle bounds, CancellationToken token)
    {
        var environment = await EnvironmentAsync().WaitAsync(TimeSpan.FromSeconds(15), token);
        token.ThrowIfCancellationRequested();
        var path = _catalog.PathFor(assignment.Preset);
        DesktopWallpaperWindow window;
        try { window = new DesktopWallpaperWindow(_findLayer()); }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            PaneDiagnostics.Failure("Preparing the Explorer wallpaper layer", exception);
            throw;
        }
        var view = new WallpaperView(window);
        try
        {
            PaneDiagnostics.Record($"Starting {assignment.Preset.Source} wallpaper at {bounds.Width} × {bounds.Height}.");
            await view.OpenAsync(environment, assignment.Preset, path, bounds, assignment.Values, token);
            token.ThrowIfCancellationRequested();
            PaneDiagnostics.Record("Wallpaper renderer is ready and attached to the desktop.");
            assignment.View = view;
            if (assignment.Preset.ThumbnailFile == LiveWallpaperImports.PreviewFile &&
                !File.Exists(_catalog.PathFor(assignment.Preset, LiveWallpaperImports.PreviewFile)))
                _ = CaptureImportedPreviewAsync(assignment, view);
        }
        catch (Exception exception)
        {
            if (exception is not OperationCanceledException) PaneDiagnostics.Failure("Opening the wallpaper renderer", exception);
            view.Dispose();
            throw;
        }
    }

    private async Task CaptureImportedPreviewAsync(Assignment assignment, WallpaperView view)
    {
        try
        {
            var token = assignment.Lifetime.Token;
            await Task.Delay(500, token);
            using var image = new MemoryStream();
            if (!await view.TryCapturePreviewAsync(image) || image.Length == 0 || token.IsCancellationRequested) return;
            image.Position = 0;
            await _catalog.Imports.SavePreviewAsync(assignment.Preset, image);
        }
        catch (Exception exception) when (exception is OperationCanceledException or COMException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            // Playback can continue when a page or video doesn't have a capturable preview.
        }
    }

    private void Tick()
    {
        var now = Environment.TickCount64;
        if (now >= _nextDesktopCheck)
        {
            _nextDesktopCheck = now + 500;
            UpdateDesktop(now);
        }
        var spectrum = _audio?.Spectrum;
        var cursor = _desktopForeground ? Forms.Cursor.Position : (Point?)null;
        foreach (var assignment in _playing.Values)
            assignment.View?.SendFrame(assignment.UsesAudio ? spectrum : null,
                assignment.Preset.Source is LiveWallpaperSource.BuiltIn or LiveWallpaperSource.Html ? cursor : null);
    }

    private void UpdateDesktop(long now)
    {
        var foreground = DesktopWallpaperWindow.GetForegroundWindow();
        _desktopForeground = DesktopWallpaperWindow.IsDesktopForeground(foreground);
        var foregroundBounds = DesktopWallpaperWindow.FullScreenCandidate(foreground);
        var needsAudio = false;
        foreach (var assignment in _playing.Values)
        {
            // A replacement owns this display until it either commits or fails.
            if (_pending.ContainsKey(assignment.Monitor.Id)) continue;
            var bounds = _findDisplay(assignment.Monitor.DeviceName);
            if (bounds is null)
            {
                assignment.CloseView();
                continue;
            }
            if (assignment.View is { IsAttached: false }) assignment.CloseView();
            if (assignment.View is null)
            {
                if (now >= assignment.NextRetry && !assignment.Reopening)
                    _ = RestoreAsync(assignment, bounds.Value);
                continue;
            }

            var paused = foregroundBounds is { } cover && cover.Contains(bounds.Value);
            try
            {
                assignment.View.Place(bounds.Value);
                assignment.View.SetPaused(paused);
                needsAudio |= !paused && assignment.UsesAudio;
            }
            catch (Exception exception) when (exception is COMException or System.ComponentModel.Win32Exception)
            {
                assignment.CloseView();
                assignment.NextRetry = now + 2000;
            }
        }
        if (needsAudio) _audio ??= new LoopbackAudio(_outputId);
        else StopCapture();
    }

    private async Task RestoreAsync(Assignment assignment, Rectangle bounds)
    {
        assignment.Reopening = true;
        // Capture the token before the first await; Stop can dispose the assignment.
        var token = assignment.Lifetime.Token;
        var entered = false;
        try
        {
            await _rendererGate.WaitAsync(token);
            entered = true;
            token.ThrowIfCancellationRequested();
            if (_pending.ContainsKey(assignment.Monitor.Id) || assignment.View is not null) return;
            await OpenAsync(assignment, bounds, token);
        }
        catch (Exception exception) when (exception is COMException or System.ComponentModel.Win32Exception or
            InvalidOperationException or IOException or UnauthorizedAccessException or OperationCanceledException or TimeoutException)
        {
            assignment.NextRetry = Environment.TickCount64 + 4000;
        }
        finally
        {
            if (entered) _rendererGate.Release();
            assignment.Reopening = false;
        }
    }

    private void StopCapture()
    {
        _audio?.Stop();
        _audio = null;
    }

    private static Rectangle? FindDisplay(string deviceName)
        => Forms.Screen.AllScreens.FirstOrDefault(screen => string.Equals(screen.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase))?.Bounds;

    private sealed class Assignment(MonitorInfo monitor, LiveWallpaperPreset preset, Dictionary<string, JsonElement> values) : IDisposable
    {
        public Guid Id { get; } = Guid.NewGuid();
        public MonitorInfo Monitor { get; } = monitor;
        public LiveWallpaperPreset Preset { get; } = preset;
        public Dictionary<string, JsonElement> Values { get; set; } = values;
        public CancellationTokenSource Lifetime { get; } = new();
        public WallpaperView? View { get; set; }
        public bool Reopening { get; set; }
        public long NextRetry { get; set; }
        public bool UsesAudio => LiveWallpaperAudioPolicy.UsesAudio(Preset.Id, Preset.AudioEnabled, Values);

        public void CloseView()
        {
            View?.Dispose();
            View = null;
        }

        public void Dispose()
        {
            Lifetime.Cancel();
            Lifetime.Dispose();
            CloseView();
        }
    }

    private sealed class WallpaperView(DesktopWallpaperWindow window) : IDisposable
    {
        private CoreWebView2Controller? _controller;
        private CoreWebView2? _web;
        private Rectangle _bounds;
        private string? _lastSpectrum;
        private Point? _lastCursor;
        private bool _sending;
        private bool _paused;
        private bool _failed;
        private LiveWallpaperSource _source;

        public bool IsAttached => !_failed && window.IsAttached;

        public async Task<bool> TryCapturePreviewAsync(Stream target)
        {
            if (_web is null || _failed || _paused) return false;
            await _web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, target);
            return true;
        }

        public async Task OpenAsync(CoreWebView2Environment environment, LiveWallpaperPreset preset, string path, Rectangle bounds,
            IReadOnlyDictionary<string, JsonElement> options, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            // Keep the renderer visible during navigation and position it offscreen until the scene is ready.
            var stagingBounds = new Rectangle(Forms.SystemInformation.VirtualScreen.Left - bounds.Width - 16,
                bounds.Top, bounds.Width, bounds.Height);
            window.Place(stagingBounds);
            window.Show();
            _source = preset.Source;
            PaneDiagnostics.Record($"Creating WebView2 controller for {preset.Id}.");
            if (preset.IsWebsite)
            {
                var profile = environment.CreateCoreWebView2ControllerOptions();
                profile.ProfileName = "PaneOnlineWallpapers";
                profile.IsInPrivateModeEnabled = true;
                _controller = await WindowDpiContext.Invoke(window.Handle,
                    () => environment.CreateCoreWebView2ControllerAsync(window.Handle, profile));
            }
            else _controller = await WindowDpiContext.Invoke(window.Handle,
                () => environment.CreateCoreWebView2ControllerAsync(window.Handle));
            token.ThrowIfCancellationRequested();
            PaneDiagnostics.Record($"Configuring WebView2 controller for {preset.Id}.");
            _controller.IsVisible = true;
            _controller.AllowExternalDrop = false;
            Place(stagingBounds);

            var web = _web = _controller.CoreWebView2;
            var loaded = new TaskCompletionSource<CoreWebView2NavigationCompletedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
            web.IsMuted = true;
            web.Settings.AreHostObjectsAllowed = false;
            web.Settings.IsWebMessageEnabled = false;
            web.Settings.AreDevToolsEnabled = false;
            web.Settings.AreDefaultContextMenusEnabled = false;
            web.Settings.AreDefaultScriptDialogsEnabled = false;
            web.Settings.AreBrowserAcceleratorKeysEnabled = false;
            web.NewWindowRequested += (_, args) => args.Handled = true;
            web.DownloadStarting += (_, args) => args.Cancel = true;
            web.PermissionRequested += (_, args) => args.State = CoreWebView2PermissionState.Deny;
            web.LaunchingExternalUriScheme += (_, args) => args.Cancel = true;
            if (preset.IsWebsite)
            {
                web.NavigationStarting += (sender, args) => args.Cancel = !LiveWallpaperImports.TryParseLink(args.Uri, out _);
                web.FrameNavigationStarting += (sender, args) => args.Cancel = args.Uri != "about:blank" &&
                    !LiveWallpaperImports.TryParseLink(args.Uri, out _);
            }
            else
            {
                web.NavigationStarting += (_, args) => args.Cancel = args.Uri != preset.Url;
                web.FrameNavigationStarting += (_, args) => args.Cancel = true;
                web.SetVirtualHostNameToFolderMapping(preset.Host, path, CoreWebView2HostResourceAccessKind.Deny);
                if (preset.Source == LiveWallpaperSource.Html)
                {
                    web.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
                    web.WebResourceRequested += (_, args) =>
                    {
                        if (Uri.TryCreate(args.Request.Uri, UriKind.Absolute, out var uri) &&
                            (uri.Scheme is "blob" or "data" || uri.Scheme == "https" && uri.Host == preset.Host)) return;
                        args.Response = environment.CreateWebResourceResponse(null, 403, "External resource blocked", "");
                    };
                }
            }
            web.ProcessFailed += (_, args) =>
            {
                if (args.ProcessFailedKind is not (CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited))
                    return;
                PaneDiagnostics.Record($"WebView2 process exited ({args.ProcessFailedKind}, {args.Reason}, 0x{args.ExitCode:X8}).");
                _failed = true;
                loaded.TrySetException(new InvalidOperationException($"The live wallpaper renderer stopped while loading {preset.Title} ({args.ProcessFailedKind})."));
            };
            EventHandler<CoreWebView2NavigationCompletedEventArgs> onLoaded = (_, args) => loaded.TrySetResult(args);
            web.NavigationCompleted += onLoaded;
            try
            {
                PaneDiagnostics.Record($"Navigating wallpaper {preset.Id}.");
                web.Navigate(preset.Url);
                var navigation = await loaded.Task.WaitAsync(TimeSpan.FromSeconds(15), token);
                if (!navigation.IsSuccess)
                {
                    PaneDiagnostics.Record($"Wallpaper page navigation failed ({navigation.WebErrorStatus}).");
                    throw new InvalidOperationException($"Pane couldn't load {preset.Title} ({navigation.WebErrorStatus}).");
                }
                if (preset.Source == LiveWallpaperSource.BuiltIn &&
                    await web.ExecuteScriptAsync("typeof livelyWallpaperPlaybackChanged === 'function' && !document.querySelector('#error:not([hidden])')") != "true")
                    throw new InvalidOperationException($"{preset.Title} couldn't start its animation. This scene needs a working WebGL renderer.");
                if (preset.Source == LiveWallpaperSource.Media)
                    await WaitForMediaAsync(web, token);
                await SendOptionsAsync(options);
                token.ThrowIfCancellationRequested();
                Place(bounds);
            }
            catch (TimeoutException exception)
            {
                throw new InvalidOperationException($"The live wallpaper browser took too long to load {preset.Title}.", exception);
            }
            finally { web.NavigationCompleted -= onLoaded; }
        }

        public void Place(Rectangle bounds)
        {
            if (_controller is null || _bounds == bounds) return;
            window.Place(bounds);
            _controller.Bounds = new Rectangle(0, 0, bounds.Width, bounds.Height);
            _controller.NotifyParentWindowPositionChanged();
            _bounds = bounds;
        }

        public void SetPaused(bool paused)
        {
            if (_paused == paused || _web is null || _controller is null) return;
            _paused = paused;
            _ = UpdatePlaybackAsync(_web, _controller, paused);
        }

        private async Task UpdatePlaybackAsync(CoreWebView2 web, CoreWebView2Controller controller, bool paused)
        {
            try
            {
                if (!paused && _source != LiveWallpaperSource.BuiltIn)
                {
                    web.Resume();
                    controller.IsVisible = true;
                }
                if (_source is LiveWallpaperSource.BuiltIn or LiveWallpaperSource.Html)
                    await ExecuteAsync($"window.livelyWallpaperPlaybackChanged?.({{IsPaused:{(paused ? "true" : "false")}}})");
                else
                    await ExecuteAsync(paused ? "document.querySelectorAll('video,audio').forEach(media => media.pause());"
                        : "document.querySelectorAll('video').forEach(media => media.play().catch(() => {}));");

                if (!paused || !_paused || _web != web || _source == LiveWallpaperSource.BuiltIn) return;
                controller.IsVisible = false;
                await web.TrySuspendAsync();
                if (!_paused && _web == web) web.Resume();
            }
            catch (Exception exception) when (exception is COMException or InvalidOperationException)
            {
                // A page can be disposed while a pause request is still running.
            }
        }

        private static async Task WaitForMediaAsync(CoreWebView2 web, CancellationToken token)
        {
            const string script = """
                (() => {
                  const video = document.querySelector('video');
                  if (video) return video.error ? -1 : (video.readyState >= 2 ? 1 : 0);
                  const image = document.querySelector('img');
                  return image?.complete ? (image.naturalWidth > 0 ? 1 : -1) : 0;
                })()
                """;
            for (var attempt = 0; attempt < 40; attempt++)
            {
                token.ThrowIfCancellationRequested();
                var status = await web.ExecuteScriptAsync(script);
                if (status == "1") return;
                if (status == "-1") break;
                await Task.Delay(200, token);
            }
            throw new InvalidOperationException("Pane couldn't play this media. Check that the link is direct and that the format is playable in WebView2.");
        }

        public Task SendOptionsAsync(IReadOnlyDictionary<string, JsonElement> options)
            => options.Count == 0 ? Task.CompletedTask : ExecuteAsync(
                "for (const [name, value] of Object.entries(" + JsonSerializer.Serialize(options) + ")) window.livelyPropertyListener?.(name, value);");

        public void SendFrame(string? audio, Point? cursor)
        {
            if (_paused || _sending || _web is null || _controller is null) return;
            var script = "";
            if (audio is not null && !ReferenceEquals(audio, _lastSpectrum))
                script = "window.livelyAudioListener?.(" + audio + ");";
            _lastSpectrum = audio;
            if (cursor is { } point && _bounds.Contains(point) && _lastCursor != point)
            {
                var scale = _controller.RasterizationScale;
                var x = (int)((point.X - _bounds.X) / scale);
                var y = (int)((point.Y - _bounds.Y) / scale);
                script += $"document.querySelector('canvas')?.dispatchEvent(new MouseEvent('mousemove',{{clientX:{x},clientY:{y},bubbles:true}}));";
                script += $"window.dispatchEvent(new PointerEvent('pointermove',{{clientX:{x},clientY:{y}}}));";
            }
            _lastCursor = cursor;
            if (script.Length > 0) _ = ExecuteFrameAsync(script);
        }

        private async Task ExecuteFrameAsync(string script)
        {
            _sending = true;
            try { await ExecuteAsync(script); }
            finally { _sending = false; }
        }

        private async Task ExecuteAsync(string script)
        {
            if (_web is null) return;
            try { await _web.ExecuteScriptAsync(script); }
            catch (Exception exception) when (exception is COMException or ObjectDisposedException) { _failed = true; }
        }

        public void Dispose()
        {
            _web = null;
            try { _controller?.Close(); }
            catch (Exception exception) when (exception is COMException or InvalidOperationException) { }
            finally
            {
                _controller = null;
                window.Dispose();
            }
        }
    }
}
