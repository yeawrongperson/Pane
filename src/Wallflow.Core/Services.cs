using System.Text.Json;
using System.Runtime.InteropServices;
using System.Diagnostics;

namespace Wallflow.Core;

public interface IMonitorService { Task<IReadOnlyList<MonitorInfo>> GetMonitorsAsync(CancellationToken token = default); }
public interface IWallpaperService
{
    /// <param name="beforeCommit">Runs after the image is ready and just before Windows changes the wallpaper.</param>
    Task SetWallpaperAsync(string monitorId, string imagePath, WallpaperFit fit, CancellationToken token = default,
        string? backgroundColor = null, Func<Task>? beforeCommit = null);
    Task<string?> GetWallpaperAsync(string monitorId, CancellationToken token = default);
}
public interface IWallpaperTransitionService
{
    Task ApplyAsync(MonitorInfo monitor, string imagePath, MonitorWallpaperProfile profile, CancellationToken token = default);
}

/// <summary>One image cannot be used. Another image may still work.</summary>
public class WallpaperItemException(string message, Exception innerException) : Exception(message, innerException);

/// <summary>The PC ran out of memory for this image. Trying more images at once would make that worse.</summary>
public sealed class WallpaperMemoryException(string message, Exception innerException) : WallpaperItemException(message, innerException);

/// <summary>Windows or the display refused the change. Trying other images would fail in the same way.</summary>
public sealed class WallpaperDisplayException(string message, Exception innerException) : Exception(message, innerException);

public sealed class ProfileStore(string settingsPath)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    public async Task<List<MonitorWallpaperProfile>> LoadAsync(CancellationToken token = default)
    {
        if (!File.Exists(settingsPath)) return [];
        await using var stream = File.OpenRead(settingsPath);
        var profiles = await JsonSerializer.DeserializeAsync<List<MonitorWallpaperProfile>>(stream, JsonOptions, token) ?? [];
        foreach (var profile in profiles) SlideshowPolicy.NormalizeProfile(profile);
        return profiles;
    }
    public async Task SaveAsync(IEnumerable<MonitorWallpaperProfile> profiles, CancellationToken token = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        var temporary = settingsPath + ".tmp";
        await using (var stream = File.Create(temporary))
            await JsonSerializer.SerializeAsync(stream, profiles, JsonOptions, token);
        File.Move(temporary, settingsPath, true);
    }
}

public sealed class SlideshowSession : IAsyncDisposable
{
    private readonly MonitorInfo _monitor; private readonly MonitorWallpaperProfile _profile;
    private readonly IWallpaperTransitionService _transition; private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    // Bounds the work done on a folder of bad files before the session waits for its interval.
    public const int MaximumConsecutiveFailures = 25;
    private static readonly TimeSpan MaximumFolderRetryDelay = TimeSpan.FromMinutes(1);
    private readonly IReadOnlyList<string>? _initialFiles;
    private readonly string _folder;
    // The position is this session's own until an image lands, so preparing a replacement
    // slideshow doesn't move the one that is still running.
    private int? _index;
    private CancellationTokenSource? _cts; private Task? _worker;
    public SlideshowSession(
        MonitorInfo monitor,
        MonitorWallpaperProfile profile,
        IWallpaperTransitionService transition,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
        : this(monitor, profile, transition, null, delay) { }

    public SlideshowSession(
        MonitorInfo monitor,
        MonitorWallpaperProfile profile,
        IWallpaperTransitionService transition,
        IReadOnlyList<string>? initialFiles)
        : this(monitor, profile, transition, initialFiles, null) { }

    private SlideshowSession(
        MonitorInfo monitor,
        MonitorWallpaperProfile profile,
        IWallpaperTransitionService transition,
        IReadOnlyList<string>? initialFiles,
        Func<TimeSpan, CancellationToken, Task>? delay)
    {
        (_monitor, _profile, _transition, _initialFiles) = (monitor, profile, transition, initialFiles);
        _delay = delay ?? Task.Delay;
        // A folder that is chosen later belongs to the next Apply, not to this session.
        _folder = profile.SlideshowFolderPath ?? "";
    }
    public event EventHandler<string>? WallpaperChanged;
    /// <summary>Raised when the slideshow starts waiting on a problem, and again when it recovers.</summary>
    public event EventHandler? ProblemChanged;
    /// <summary>Why the slideshow is waiting, or null while it is working.</summary>
    public string? Problem { get; private set; }
    private TaskCompletionSource<bool> _first = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Task<bool> FirstApplied => _first.Task;
    public Exception? Failure { get; private set; }
    public Task Completion => _worker ?? Task.CompletedTask;
    public void Start()
    {
        if (_worker is { IsCompleted: false }) return;
        _cts?.Dispose(); SlideshowPolicy.NormalizeProfile(_profile); Failure = null; Problem = null;
        _first = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _cts = new(); _worker = ObserveWorkerAsync(_cts.Token);
    }
    public void Stop() => _cts?.Cancel();
    private async Task ObserveWorkerAsync(CancellationToken token)
    {
        try { await RunAsync(token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            Failure = ex;
            Debug.WriteLine($"Pane slideshow worker stopped after an unexpected {ex.GetType().Name}: {ex.Message}");
        }
        finally { _first.TrySetResult(false); }
    }
    private async Task RunAsync(CancellationToken token)
    {
        var order = await LoadOrderAsync(_initialFiles, token);
        var attempts = 0;
        var failures = 0;
        while (!token.IsCancellationRequested)
        {
            var position = _index ??= _profile.CurrentSlideshowIndex;
            var imagePath = order[position % order.Count];
            _index = position == int.MaxValue ? 0 : position + 1;
            attempts++;
            var reload = false;
            try
            {
                // A sleeping or disconnected drive can take seconds to answer.
                if (!await Task.Run(() => File.Exists(imagePath), token)) throw new FileNotFoundException("Slideshow image was not found.", imagePath);
                await _transition.ApplyAsync(_monitor, imagePath, _profile, token);
                failures = 0;
                _profile.LastWallpaperPath = imagePath;
                _profile.CurrentSlideshowIndex = _index.Value;
                Report(null);
                _first.TrySetResult(true); WallpaperChanged?.Invoke(this, imagePath);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (Exception ex) when (IsDisplayFailure(ex))
            {
                // The image is fine, so keep it for the next interval instead of trying the whole folder.
                _index = position;
                attempts--;
                Report("Windows couldn't change this display. The slideshow will try again at its next interval.");
                _first.TrySetResult(false);
            }
            catch (WallpaperMemoryException)
            {
                // Move on to the next image, but give the PC time to recover first.
                Report("There isn't enough free memory for this image. The slideshow will try the next one at its next interval.");
                _first.TrySetResult(false);
            }
            catch (Exception ex) when (IsRecoverableItemFailure(ex))
            {
                var finished = !_profile.LoopEnabled && attempts >= order.Count;
                if (++failures < Math.Min(order.Count, MaximumConsecutiveFailures))
                {
                    if (finished) return;
                    continue;
                }
                failures = 0;
                reload = true;
                Report(finished ? "None of the images in this folder could be opened."
                    : "The images in this folder couldn't be opened. The slideshow will try again at its next interval.");
                _first.TrySetResult(false);
            }

            if (!_profile.LoopEnabled && attempts >= order.Count) return;
            await _delay(_profile.SlideshowInterval, token);
            // Files may have been repaired, replaced or reconnected while waiting.
            if (reload) order = await LoadOrderAsync(null, token);
        }
    }

    private async Task<IReadOnlyList<string>> LoadOrderAsync(IReadOnlyList<string>? files, CancellationToken token)
    {
        while (files is null || files.Count == 0)
        {
            var scan = await ImageCatalog.ScanAsync(_folder, token);
            files = scan.Files;
            if (files.Count > 0) break;
            Report(scan.Failure is { } failure
                ? $"{failure.Message} The slideshow will start when it is available."
                : "This folder doesn't contain any supported images. The slideshow will start when some are added.");
            _first.TrySetResult(false);
            await _delay(_profile.SlideshowInterval < MaximumFolderRetryDelay ? _profile.SlideshowInterval : MaximumFolderRetryDelay, token);
        }
        return _profile.ShuffleEnabled ? files.OrderBy(_ => Random.Shared.Next()).ToArray() : files;
    }

    private void Report(string? problem)
    {
        if (Problem == problem) return;
        Problem = problem;
        ProblemChanged?.Invoke(this, EventArgs.Empty);
    }

    // The renderer reports image problems itself, so a raw system error comes from the desktop.
    private static bool IsDisplayFailure(Exception exception)
        => exception is WallpaperDisplayException or ExternalException;

    private static bool IsRecoverableItemFailure(Exception exception)
        => exception is WallpaperItemException or IOException or UnauthorizedAccessException or ArgumentException;

    public async ValueTask DisposeAsync()
    {
        var cts = _cts; var worker = _worker;
        _cts = null; _worker = null;
        cts?.Cancel();
        try { if (worker is not null) await worker; }
        finally { cts?.Dispose(); }
    }
}


