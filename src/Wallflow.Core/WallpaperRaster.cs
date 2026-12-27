using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace Wallflow.Core;

public static class WallpaperRaster
{
    private const int MaxSourceSide = 65_535;
    private const long MaxSourcePixels = 400_000_000;
    private const int MaxDecodedSide = 32_768;
    private const long MaxOutputPixels = 100_000_000;
    // Decoded source plus output surface, both at four bytes per pixel, for all renders together.
    private static readonly ImageMemoryBudget Memory = new(640L * 1024 * 1024);
    private const string DamagedMessage = "This image file is incomplete or damaged. Try opening and saving it again, or choose another image.";
    private const string TooLargeMessage = "This image is too large for Pane to use safely. Choose a smaller version.";

    // Previews have their own slot, so a queue of them never delays an Apply or a slideshow.
    private static readonly SemaphoreSlim DesktopSlot = new(1, 1);
    private static readonly SemaphoreSlim PreviewSlot = new(1, 1);

    /// <summary>Renders the exact, opaque image that Windows shows on one display.</summary>
    public static void Render(Stream input, Stream output, int width, int height,
        WallpaperFit fit, string? background, CancellationToken token = default)
    {
        var rgb = WallpaperBackgroundColor.Parse(background);
        RenderCore(input, output, width, height, fit, 1, 1, new SKColor(rgb.R, rgb.G, rgb.B), token);
    }

    /// <summary>Renders the same composition at preview size. Uncovered areas stay transparent.</summary>
    public static void RenderPreview(Stream input, Stream output, int width, int height,
        int displayWidth, int displayHeight, WallpaperFit fit, CancellationToken token = default)
        => RenderCore(input, output, width, height, fit,
            width / (double)Math.Max(1, displayWidth), height / (double)Math.Max(1, displayHeight), null, token);

    public static async Task RenderFileAsync(string sourcePath, string destinationPath, int width, int height,
        WallpaperFit fit, string? background, CancellationToken token = default)
    {
        // The source is opened only after admission, so waiting work does not lock the user's file.
        await DesktopSlot.WaitAsync(token).ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                using var input = OpenSource(sourcePath);
                using var output = File.Create(destinationPath);
                Render(input, output, width, height, fit, background, token);
            }, token).ConfigureAwait(false);
        }
        finally { DesktopSlot.Release(); }
    }

    public static async Task<MemoryStream> RenderPreviewFileAsync(string sourcePath, int width, int height,
        int displayWidth, int displayHeight, WallpaperFit fit, CancellationToken token = default)
    {
        await PreviewSlot.WaitAsync(token).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                using var input = OpenSource(sourcePath);
                var output = new MemoryStream();
                try { RenderPreview(input, output, width, height, displayWidth, displayHeight, fit, token); }
                catch { output.Dispose(); throw; }
                output.Position = 0;
                return output;
            }, token).ConfigureAwait(false);
        }
        finally { PreviewSlot.Release(); }
    }

    /// <summary>Cheap check that a cached render was written completely and has the expected size.</summary>
    public static bool IsCompleteRender(string path, int width, int height)
    {
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        ReadOnlySpan<byte> end = [0, 0, 0, 0, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82];
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length < 45) return false;
            Span<byte> head = stackalloc byte[24];
            Span<byte> tail = stackalloc byte[12];
            stream.ReadExactly(head);
            stream.Seek(-tail.Length, SeekOrigin.End);
            stream.ReadExactly(tail);
            return head[..8].SequenceEqual(signature) && tail.SequenceEqual(end)
                && System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(head[16..]) == width
                && System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(head[20..]) == height;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static FileStream OpenSource(string path)
        => new(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);

    private static void RenderCore(Stream input, Stream output, int width, int height, WallpaperFit fit,
        double centerScaleX, double centerScaleY, SKColor? background, CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            using var source = new SourceStream(input, token);
            using var codec = SKCodec.Create(source);
            token.ThrowIfCancellationRequested();
            ThrowReadFailure(source);
            if (codec is null)
                throw new InvalidDataException(DamagedMessage);
            if (codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp or SKEncodedImageFormat.Bmp))
                throw new InvalidDataException("This file is not a JPEG, PNG, BMP or WebP image. Choose another image.");
            int w = codec.Info.Width, h = codec.Info.Height;
            if (w <= 0 || h <= 0) throw new InvalidDataException(DamagedMessage);
            if (w > MaxSourceSide || h > MaxSourceSide || (long)w * h > MaxSourcePixels)
                throw new InvalidDataException(TooLargeMessage);
            if (width <= 0 || height <= 0 || width > MaxDecodedSide || height > MaxDecodedSide || (long)width * height > MaxOutputPixels)
                throw new InvalidDataException("The display size exceeds Pane's image limits.");

            int origin = (int)codec.EncodedOrigin;
            var (iw, ih) = origin >= 5 ? (h, w) : (w, h);
            var sx = (double)width / iw;
            var sy = (double)height / ih;
            var cover = fit == WallpaperFit.Fit ? Math.Min(sx, sy) : Math.Max(sx, sy);
            double dw, dh;
            if (fit == WallpaperFit.Stretch) (dw, dh) = (width, height);
            else if (fit == WallpaperFit.Center) (dw, dh) = (iw * centerScaleX, ih * centerScaleY);
            else (dw, dh) = (Math.Max(1, Math.Round(iw * cover)), Math.Max(1, Math.Round(ih * cover)));

            // JPEG and WebP can decode straight to a smaller size. Other formats report their full size.
            var needed = Math.Max(dw / iw, dh / ih);
            var decoded = DecodeSize(codec, needed);
            if (decoded.Width > MaxDecodedSide || decoded.Height > MaxDecodedSide
                || ((long)decoded.Width * decoded.Height + (long)width * height) * 4 > Memory.Capacity)
                throw new InvalidDataException(TooLargeMessage);
            using var reservation = Memory.Reserve(((long)decoded.Width * decoded.Height + (long)width * height) * 4, background is null, token);

            using var space = SKColorSpace.CreateSrgb();
            using var bitmap = new SKBitmap();
            if (!bitmap.TryAllocPixels(new SKImageInfo(decoded.Width, decoded.Height, SKColorType.Bgra8888, SKAlphaType.Premul, space)))
                throw new InsufficientMemoryException();
            // Decode frame zero only, including for animated WebP. A partial result is refused, never shown.
            var result = codec.GetPixels(bitmap.Info, bitmap.GetPixels());
            token.ThrowIfCancellationRequested();
            ThrowReadFailure(source);
            if (result != SKCodecResult.Success) throw new InvalidDataException(DamagedMessage);
            bitmap.SetImmutable();

            using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Bgra8888,
                background is null ? SKAlphaType.Premul : SKAlphaType.Opaque, space)) ?? throw new InsufficientMemoryException();
            var canvas = surface.Canvas;
            canvas.Clear(background ?? SKColors.Transparent);
            // Whole-pixel placement keeps full-size desktop renders sharp.
            if (background is null) canvas.Translate(width / 2f, height / 2f);
            else canvas.Translate((width - (int)dw) / 2 + (int)dw / 2f, (height - (int)dh) / 2 + (int)dh / 2f);
            canvas.Scale((float)(dw / iw), (float)(dh / ih));
            if (origin is 2 or 3 or 6 or 7) canvas.Scale(-1, 1);
            if (origin is 3 or 4 or 7 or 8) canvas.Scale(1, -1);
            if (origin >= 5) { canvas.RotateDegrees(90); canvas.Scale(1, -1); }
            canvas.Scale((float)w / decoded.Width, (float)h / decoded.Height);
            // Cubic is sharpest for small changes, but would soften an image that is already the right size.
            var resize = needed * w / decoded.Width;
            var sampling = resize > 0.5 && Math.Abs(resize - 1) > 0.002
                ? new SKSamplingOptions(SKCubicResampler.Mitchell)
                : new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Nearest);
            canvas.DrawBitmap(bitmap, -decoded.Width / 2f, -decoded.Height / 2f, sampling);
            token.ThrowIfCancellationRequested();

            // PNG stays lossless at every setting. Sub filtering with level 1 is much faster and slightly larger.
            using var pixels = surface.PeekPixels() ?? throw new IOException("Wallpaper encoding failed.");
            if (!pixels.Encode(output, new SKPngEncoderOptions(SKPngEncoderFilterFlags.Sub, 1)))
                throw new IOException("Wallpaper encoding failed.");
            token.ThrowIfCancellationRequested();
        }
        catch (InvalidDataException ex) { throw new WallpaperItemException(ex.Message, ex); }
        catch (OverflowException ex) { throw new WallpaperItemException(DamagedMessage, ex); }
        catch (OutOfMemoryException ex)
        {
            throw new WallpaperMemoryException("There is not enough free memory to open this image. Close other apps or choose a smaller image.", ex);
        }
    }

    private static void ThrowReadFailure(SourceStream source)
    {
        if (source.Failure is { } failure) ExceptionDispatchInfo.Throw(failure);
    }

    private static SKSizeI DecodeSize(SKCodec codec, double needed)
    {
        // WebP can decode to the exact size, which avoids a second, softer resize.
        if (codec.EncodedFormat == SKEncodedImageFormat.Webp && needed < 1)
        {
            var exact = codec.GetScaledDimensions((float)needed);
            if (exact.Width >= codec.Info.Width * needed - 1 && exact.Height >= codec.Info.Height * needed - 1
                && exact.Width > 0 && exact.Height > 0) return exact;
        }
        for (var eighth = 1; eighth < 8; eighth++)
        {
            if (eighth / 8d < needed) continue;
            var size = codec.GetScaledDimensions(eighth / 8f);
            // Codecs round to a supported size, so confirm that it still covers the output.
            if (size.Width > 0 && size.Height > 0 && size.Width < codec.Info.Width
                && size.Width >= codec.Info.Width * needed - 1 && size.Height >= codec.Info.Height * needed - 1)
                return size;
        }
        return codec.Info.Size;
    }

    // Native decoding must never see a managed exception. Read failures are kept and reported
    // afterwards, damaged offsets are clamped, and cancellation looks like the end of the file.
    private sealed class SourceStream(Stream inner, CancellationToken token) : SKAbstractManagedStream
    {
        private readonly byte[] _buffer = new byte[64 * 1024];
        public Exception? Failure { get; private set; }

        protected override IntPtr OnRead(IntPtr buffer, IntPtr size)
        {
            long total = 0;
            try
            {
                var wanted = Math.Min((long)size, inner.Length - inner.Position);
                if (buffer == IntPtr.Zero)
                {
                    if (wanted <= 0) return 0;
                    inner.Position += wanted;
                    return (nint)wanted;
                }
                while (total < wanted && Failure is null && !token.IsCancellationRequested)
                {
                    var read = inner.Read(_buffer, 0, (int)Math.Min(_buffer.Length, wanted - total));
                    if (read == 0) break;
                    Marshal.Copy(_buffer, 0, buffer + (nint)total, read);
                    total += read;
                }
            }
            catch (Exception ex) { Failure ??= ex; }
            return (nint)total;
        }

        protected override IntPtr OnPeek(IntPtr buffer, IntPtr size)
        {
            var position = OnGetPosition();
            var read = OnRead(buffer, size);
            OnSeek(position);
            return read;
        }

        protected override bool OnIsAtEnd() => token.IsCancellationRequested || Failure is not null || (long)OnGetPosition() >= (long)OnGetLength();
        protected override bool OnHasPosition() => true;
        protected override bool OnHasLength() => true;
        protected override bool OnRewind() => OnSeek(0);
        protected override IntPtr OnGetPosition() => (nint)Guard(() => inner.Position);
        protected override IntPtr OnGetLength() => (nint)Guard(() => inner.Length);
        protected override bool OnMove(int offset) => OnSeek((nint)((long)OnGetPosition() + offset));
        protected override IntPtr OnCreateNew() => IntPtr.Zero;

        protected override bool OnSeek(IntPtr position)
        {
            Guard(() => inner.Position = Math.Clamp((long)position, 0, inner.Length));
            return Failure is null;
        }

        private long Guard(Func<long> action)
        {
            try { return action(); }
            catch (Exception ex) { Failure ??= ex; return 0; }
        }
    }
}
