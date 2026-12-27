using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Wallflow.Core;

namespace Wallflow;

/// <summary>
/// The previews used by one part of the window. Create the new scope before disposing the old one:
/// images that both use are shared, and unfinished images that nobody uses any more are cancelled.
/// Everything here runs on the UI thread except the rendering itself.
/// </summary>
internal sealed class WallpaperPreviewScope(double scale) : IDisposable
{
    // Decoded previews that nobody shows are kept up to this size. Shown previews don't count.
    private const long MaximumIdleBytes = 64L * 1024 * 1024;
    private static readonly int[] Widths = [160, 320, 640, 960, 1280, 1920, 2560, 3840];
    private static readonly Dictionary<Key, Preview> Previews = [];
    private static long _use;
    private readonly List<Preview> _used = [];

    /// <summary>Returns the wallpaper as this display would show it, at about the size it is drawn.</summary>
    public ImageSource Create(string path, double width, double height, int displayWidth, int displayHeight,
        WallpaperFit fit, Action<string>? refused = null)
    {
        if (displayWidth <= 0 || displayHeight <= 0)
            (displayWidth, displayHeight) = ((int)Math.Ceiling(Math.Max(1, width)), (int)Math.Ceiling(Math.Max(1, height)));
        // A few fixed sizes let a resize or another display card reuse the same image.
        var needed = Math.Max(width, height * displayWidth / displayHeight) * scale;
        var pixelWidth = Math.Min(displayWidth, Widths.FirstOrDefault(size => size >= needed, Widths[^1]));
        var pixelHeight = Math.Max(1, (int)Math.Round((double)pixelWidth * displayHeight / displayWidth));
        var key = new Key(path, File.GetLastWriteTimeUtc(path).Ticks, pixelWidth, pixelHeight, displayWidth, displayHeight, fit);
        if (!Previews.TryGetValue(key, out var preview))
        {
            Previews[key] = preview = new Preview(key);
            _ = LoadAsync(preview);
        }
        preview.Users++;
        preview.LastUse = ++_use;
        _used.Add(preview);
        if (refused is not null)
        {
            if (preview.Refusal is { } message) refused(message);
            else if (!preview.Loaded) preview.Refused += text => { if (_used.Contains(preview)) refused(text); };
        }
        return preview.Image;
    }

    public void Dispose()
    {
        foreach (var preview in _used)
            if (--preview.Users == 0 && !preview.Finished)
            {
                Previews.Remove(preview.Key);
                preview.Cancellation.Cancel();
            }
        _used.Clear();
        var kept = 0L;
        foreach (var idle in Previews.Values.Where(item => item.Users == 0).OrderByDescending(item => item.LastUse).ToArray())
            if ((kept += (long)idle.Key.Width * idle.Key.Height * 4) > MaximumIdleBytes) Previews.Remove(idle.Key);
    }

    private static async Task LoadAsync(Preview preview)
    {
        var key = preview.Key;
        try
        {
            using var png = await WallpaperRaster.RenderPreviewFileAsync(key.Path, key.Width, key.Height,
                key.DisplayWidth, key.DisplayHeight, key.Fit, preview.Cancellation.Token);
            using var stream = png.AsRandomAccessStream();
            await preview.Image.SetSourceAsync(stream);
            preview.Loaded = true;
        }
        catch (OperationCanceledException) { }
        catch (WallpaperItemException ex) when (ex is not WallpaperMemoryException)
        {
            // The key includes the modified time, so a repaired file is tried again.
            preview.Loaded = true;
            preview.Refusal = ex.Message;
            PaneDiagnostics.Failure("Wallpaper preview", ex);
            preview.Refused?.Invoke(ex.Message);
        }
        catch (Exception ex)
        {
            if (Previews.GetValueOrDefault(key) == preview) Previews.Remove(key);
            PaneDiagnostics.Failure("Wallpaper preview", ex);
        }
        finally
        {
            preview.Refused = null;
            preview.Finished = true;
            preview.Cancellation.Dispose();
        }
    }

    private sealed record Key(string Path, long Modified, int Width, int Height, int DisplayWidth, int DisplayHeight, WallpaperFit Fit);

    private sealed class Preview(Key key)
    {
        public Key Key { get; } = key;
        public BitmapImage Image { get; } = new();
        public CancellationTokenSource Cancellation { get; } = new();
        public int Users { get; set; }
        public long LastUse { get; set; }
        public bool Loaded { get; set; }
        public bool Finished { get; set; }
        public string? Refusal { get; set; }
        public Action<string>? Refused { get; set; }
    }
}
