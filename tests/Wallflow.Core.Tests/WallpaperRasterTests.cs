using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using Wallflow.Core;

namespace Wallflow.Core.Tests;

[TestClass]
public class WallpaperRasterTests
{
    [DataTestMethod]
    [DataRow(1920,1080)]
    [DataRow(2560,1440)]
    [DataRow(3840,2160)]
    [DataRow(7680,4320)]
    [DataRow(3440,1440)]
    [DataRow(1080,1920)]
    public void TransparentWebpUsesMonitorBackground(int width,int height)
    {
        using var bitmap = new SKBitmap(8,8);
        bitmap.Erase(SKColors.Transparent);
        bitmap.SetPixel(4,4,SKColors.Red);
        using var data = bitmap.Encode(SKEncodedImageFormat.Webp,100);
        using var stream = new MemoryStream(data.ToArray());
        using var output = new MemoryStream();
        WallpaperRaster.Render(stream,output,width,height,WallpaperFit.Center,"#112233");
        using var result = SKBitmap.Decode(output.ToArray());
        Assert.AreEqual(width,result.Width);
        Assert.AreEqual(height,result.Height);
        Assert.AreEqual(new SKColor(17,34,51),result.GetPixel(0,0));
        Assert.IsTrue(result.GetPixel(width/2,height/2).Red > 150);
    }

    [DataTestMethod]
    [DataRow(12000, 9000, "jpg")]
    [DataRow(7680, 4320, "png")]
    public void Very_large_sources_render_every_fit(int width, int height, string format)
    {
        // One byte per pixel keeps the 108-megapixel test picture itself small.
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Gray8, SKAlphaType.Opaque));
        bitmap.Erase(SKColors.Black);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint { Color = SKColors.White })
            canvas.DrawRect(SKRect.Create(width / 2f, 0, width / 2f, height), paint);
        using var pixels = bitmap.PeekPixels();
        using var data = format == "jpg" ? pixels.Encode(new SKJpegEncoderOptions(80)) : pixels.Encode(new SKPngEncoderOptions(SKPngEncoderFilterFlags.Sub, 1));
        var file = data.ToArray();
        foreach (var fit in new[] { WallpaperFit.Fill, WallpaperFit.Center })
        {
            using var result = Render(file, 1920, 1080, fit);
            Assert.IsTrue(result.GetPixel(400, 540).Red < 10 && result.GetPixel(1500, 540).Red > 245, $"{width}x{height} {fit}");
        }
    }

    [TestMethod]
    public void CorruptImageIsRecoverable()
    {
        using var input = new MemoryStream([1,2,3]);
        Assert.ThrowsException<WallpaperItemException>(() =>
            WallpaperRaster.Render(input,Stream.Null,100,100,WallpaperFit.Fill,null));
    }

    [DataTestMethod]
    [DataRow("jpg")]
    [DataRow("png")]
    [DataRow("webp")]
    [DataRow("bmp")]
    public void Every_format_keeps_its_corners_at_full_and_reduced_size(string format)
    {
        var image = Quadrants(1600, 1200, format);
        foreach (var (width, height) in new[] { (1600, 1200), (800, 600), (300, 225), (100, 75), (3200, 2400) })
            AssertCorners(Render(image, width, height, WallpaperFit.Fill), Red, Green, Blue, Yellow, $"{format} {width}x{height}");
    }

    [DataTestMethod]
    [DataRow(1)] [DataRow(2)] [DataRow(3)] [DataRow(4)]
    [DataRow(5)] [DataRow(6)] [DataRow(7)] [DataRow(8)]
    public void Every_exif_orientation_is_upright_at_full_and_reduced_size(int orientation)
    {
        // Store the picture so that applying the orientation gives red, green, blue, yellow.
        var stored = orientation switch
        {
            1 => (Red, Green, Blue, Yellow),
            2 => (Green, Red, Yellow, Blue),
            3 => (Yellow, Blue, Green, Red),
            4 => (Blue, Yellow, Red, Green),
            5 => (Red, Blue, Green, Yellow),
            6 => (Green, Yellow, Red, Blue),
            7 => (Yellow, Green, Blue, Red),
            _ => (Blue, Red, Yellow, Green)
        };
        var swapped = orientation >= 5;
        var jpeg = WithOrientation(Quadrants(swapped ? 600 : 800, swapped ? 800 : 600, "jpg", stored), orientation);
        foreach (var (width, height) in new[] { (800, 600), (160, 120) })
        {
            AssertCorners(Render(jpeg, width, height, WallpaperFit.Fill), Red, Green, Blue, Yellow, $"desktop {orientation}");
            AssertCorners(Preview(jpeg, width, height, 800, 600, WallpaperFit.Center), Red, Green, Blue, Yellow, $"preview {orientation}");
        }
    }

    [TestMethod]
    public void Fit_modes_place_the_image_correctly()
    {
        var wide = Quadrants(1600, 400, "jpg");
        using var fit = Render(wide, 400, 400, WallpaperFit.Fit, "#112233");
        Assert.AreEqual(new SKColor(17, 34, 51), fit.GetPixel(200, 100));
        AssertNear(Red, fit.GetPixel(10, 160), "fit");
        AssertNear(Yellow, fit.GetPixel(390, 240), "fit");
        using var fill = Render(wide, 400, 400, WallpaperFit.Fill);
        AssertCorners(fill, Red, Green, Blue, Yellow, "fill");
        using var stretch = Render(wide, 400, 400, WallpaperFit.Stretch);
        AssertCorners(stretch, Red, Green, Blue, Yellow, "stretch");
        using var center = Render(wide, 2000, 1000, WallpaperFit.Center, "#112233");
        Assert.AreEqual(new SKColor(17, 34, 51), center.GetPixel(195, 500));
        AssertNear(Red, center.GetPixel(210, 310), "center");
        AssertNear(Yellow, center.GetPixel(1790, 690), "center");
    }

    [DataTestMethod]
    [DataRow(WallpaperFit.Fill)]
    [DataRow(WallpaperFit.Fit)]
    [DataRow(WallpaperFit.Stretch)]
    [DataRow(WallpaperFit.Center)]
    public void Preview_matches_the_desktop_composition(WallpaperFit fit)
    {
        foreach (var (imageWidth, imageHeight) in new[] { (1000, 400), (2600, 1500), (300, 900) })
        {
            var image = Quadrants(imageWidth, imageHeight, "png");
            using var desktop = Render(image, 1920, 1080, fit, "#FF00FF");
            using var preview = Preview(image, 480, 270, 1920, 1080, fit);
            for (var y = 6; y < 270; y += 12)
                for (var x = 6; x < 480; x += 12)
                {
                    // Skip samples beside an edge, where filtering legitimately differs.
                    var expected = desktop.GetPixel(x * 4, y * 4);
                    if (new[] { (-12, 0), (12, 0), (0, -12), (0, 12) }.Any(offset =>
                        Distance(expected, desktop.GetPixel(Math.Clamp(x * 4 + offset.Item1, 0, 1919), Math.Clamp(y * 4 + offset.Item2, 0, 1079))) > 8)) continue;
                    var actual = preview.GetPixel(x, y);
                    if (Distance(expected, new SKColor(255, 0, 255)) < 8) Assert.AreEqual(0, actual.Alpha, $"{fit} {imageWidth}x{imageHeight} at {x},{y}");
                    else AssertNear(expected, actual, $"{fit} {imageWidth}x{imageHeight} at {x},{y}");
                }
        }
    }

    [TestMethod]
    public void Alpha_is_blended_with_the_background_and_kept_in_previews()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(64, 64, SKColorType.Bgra8888, SKAlphaType.Unpremul));
        bitmap.Erase(new SKColor(255, 0, 0, 128));
        foreach (var format in new[] { SKEncodedImageFormat.Png, SKEncodedImageFormat.Webp })
        {
            using var data = bitmap.Encode(format, 100);
            using var desktop = Render(data.ToArray(), 64, 64, WallpaperFit.Fill, "#0000FF");
            AssertNear(new SKColor(128, 0, 127), desktop.GetPixel(32, 32), $"{format} desktop");
            using var preview = Preview(data.ToArray(), 32, 32, 64, 64, WallpaperFit.Fill);
            Assert.AreEqual(128, preview.GetPixel(16, 16).Alpha, 2, $"{format} preview");
        }
    }

    [TestMethod]
    public void Desktop_output_is_an_opaque_lossless_png()
    {
        using var noise = new SKBitmap(new SKImageInfo(320, 200, SKColorType.Bgra8888, SKAlphaType.Opaque, SKColorSpace.CreateSrgb()));
        var random = new Random(3);
        for (var y = 0; y < 200; y++)
            for (var x = 0; x < 320; x++)
                noise.SetPixel(x, y, new SKColor((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)));
        using var data = noise.Encode(SKEncodedImageFormat.Png, 100);
        using var output = new MemoryStream();
        WallpaperRaster.Render(new MemoryStream(data.ToArray()), output, 320, 200, WallpaperFit.Fill, null);
        var bytes = output.ToArray();
        Assert.AreEqual(2, bytes[25], "The PNG should have no alpha channel.");
        using var result = SKBitmap.Decode(bytes);
        for (var y = 0; y < 200; y++)
            for (var x = 0; x < 320; x++)
                Assert.AreEqual(noise.GetPixel(x, y), result.GetPixel(x, y));
    }

    [DataTestMethod]
    [DataRow("jpg", 2)]
    [DataRow("jpg", 4000)]
    [DataRow("png", 4000)]
    [DataRow("webp", 4000)]
    [DataRow("bmp", 4000)]
    public void Incomplete_files_are_refused_with_a_clear_message(string format, int missing)
    {
        using var source = new SKBitmap(640, 480);
        var random = new Random(5);
        for (var y = 0; y < 480; y++) for (var x = 0; x < 640; x++) source.SetPixel(x, y, new SKColor((uint)random.Next() | 0xFF000000));
        var bytes = Encode(source, format);
        foreach (var width in new[] { 640, 80 })
        {
            using var output = new MemoryStream();
            var failure = Assert.ThrowsException<WallpaperItemException>(() =>
                WallpaperRaster.Render(new MemoryStream(bytes[..^missing]), output, width, width * 3 / 4, WallpaperFit.Fill, null));
            StringAssert.Contains(failure.Message, "incomplete or damaged");
            Assert.AreEqual(0, output.Length);
        }
    }

    [TestMethod]
    public void Damaged_bitmap_with_a_negative_offset_is_an_ordinary_item_failure()
    {
        // This header made the image library ask for more bytes than fit in an int.
        var bytes = new byte[54 + 64 * 48 * 3];
        Convert.FromHexString("424D3624000000000000360000F328000000400000005C00000001001800000000000000000000000000000000000000000000000000").CopyTo(bytes, 0);
        AssertDamaged(bytes);
    }

    [TestMethod]
    public void Randomly_damaged_files_only_raise_item_failures()
    {
        var random = new Random(11);
        var sources = new[] { "jpg", "png", "webp", "bmp" }.Select(format => Quadrants(96, 64, format)).ToArray();
        for (var index = 0; index < 4000; index++)
        {
            var bytes = (byte[])sources[index % 4].Clone();
            for (var change = random.Next(1, 6); change > 0; change--)
                bytes[random.Next(index % 3 == 0 ? Math.Min(80, bytes.Length) : bytes.Length)] = (byte)random.Next(256);
            if (index % 5 == 0) bytes = bytes[..random.Next(1, bytes.Length)];
            try { WallpaperRaster.Render(new MemoryStream(bytes), Stream.Null, 48, 32, WallpaperFit.Fill, null); }
            catch (WallpaperItemException) { }
        }
    }

    [TestMethod]
    public void Other_formats_with_a_supported_extension_are_refused()
    {
        var gif = Convert.FromBase64String("R0lGODdhAQABAIAAAP///////ywAAAAAAQABAAACAkQBADs=");
        Assert.ThrowsException<WallpaperItemException>(() =>
            WallpaperRaster.Render(new MemoryStream(gif), Stream.Null, 10, 10, WallpaperFit.Fill, null));
    }

    [TestMethod]
    public void A_read_error_is_reported_as_the_original_failure()
    {
        using var input = new FailingStream(Quadrants(800, 600, "jpg"));
        var failure = Assert.ThrowsException<IOException>(() =>
            WallpaperRaster.Render(input, Stream.Null, 800, 600, WallpaperFit.Fill, null));
        Assert.AreEqual("Drive removed.", failure.Message);
    }

    [TestMethod]
    public void Cancellation_during_decoding_stops_the_render()
    {
        using var cancellation = new CancellationTokenSource();
        using var input = new CallbackStream(Quadrants(1600, 1200, "png"), cancellation.Cancel);
        using var output = new MemoryStream();
        Assert.ThrowsException<OperationCanceledException>(() =>
            WallpaperRaster.Render(input, output, 1600, 1200, WallpaperFit.Fill, null, cancellation.Token));
        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    public async Task Waiting_previews_do_not_block_an_apply_or_lock_their_files()
    {
        var folder = Directory.CreateTempSubdirectory("pane-raster-").FullName;
        try
        {
            var source = Path.Combine(folder, "large.png");
            File.WriteAllBytes(source, Quadrants(5000, 4000, "png"));
            var queued = Path.Combine(folder, "queued.png");
            File.Copy(source, queued);
            var small = Path.Combine(folder, "small.jpg");
            File.WriteAllBytes(small, Quadrants(64, 64, "jpg"));
            using var cancellation = new CancellationTokenSource();
            var previews = Enumerable.Range(0, 20)
                .Select(_ => WallpaperRaster.RenderPreviewFileAsync(source, 320, 180, 1920, 1080, WallpaperFit.Fill, cancellation.Token)).ToArray();
            var last = WallpaperRaster.RenderPreviewFileAsync(queued, 320, 180, 1920, 1080, WallpaperFit.Fill, cancellation.Token);
            File.Delete(queued);

            var destination = Path.Combine(folder, "out.png");
            await WallpaperRaster.RenderFileAsync(small, destination, 64, 64, WallpaperFit.Fill, null);
            Assert.IsTrue(previews.Count(task => task.IsCompleted) < previews.Length, "The apply should finish before the queued previews.");
            Assert.IsTrue(WallpaperRaster.IsCompleteRender(destination, 64, 64));

            var watch = Stopwatch.StartNew();
            cancellation.Cancel();
            foreach (var preview in previews.Append(last))
                try { (await preview).Dispose(); } catch (OperationCanceledException) { }
            Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(3), "Cancelled previews should leave the queue promptly.");
        }
        finally { Directory.Delete(folder, true); }
    }

    [TestMethod]
    public void Shipped_engine_check_passes() => WallpaperEngineCheck.Run();

    [TestMethod]
    public void Cached_renders_are_checked_for_size_and_completeness()
    {
        var path = Path.GetTempFileName();
        try
        {
            using (var output = File.Create(path)) WallpaperRaster.Render(new MemoryStream(Quadrants(64, 64, "png")), output, 64, 64, WallpaperFit.Fill, null);
            Assert.IsTrue(WallpaperRaster.IsCompleteRender(path, 64, 64));
            Assert.IsFalse(WallpaperRaster.IsCompleteRender(path, 64, 65));
            File.WriteAllBytes(path, File.ReadAllBytes(path)[..^3]);
            Assert.IsFalse(WallpaperRaster.IsCompleteRender(path, 64, 64));
            File.WriteAllBytes(path, new byte[4096]);
            Assert.IsFalse(WallpaperRaster.IsCompleteRender(path, 64, 64));
            File.WriteAllBytes(path, []);
            Assert.IsFalse(WallpaperRaster.IsCompleteRender(path, 64, 64));
        }
        finally { File.Delete(path); }
    }

    private static readonly SKColor Red = new(220, 30, 30), Green = new(30, 200, 40), Blue = new(30, 40, 220), Yellow = new(230, 220, 30);

    private static byte[] Quadrants(int width, int height, string format, (SKColor, SKColor, SKColor, SKColor)? colors = null)
    {
        var (topLeft, topRight, bottomLeft, bottomRight) = colors ?? (Red, Green, Blue, Yellow);
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint())
            foreach (var (color, x, y) in new[] { (topLeft, 0, 0), (topRight, 1, 0), (bottomLeft, 0, 1), (bottomRight, 1, 1) })
            {
                paint.Color = color;
                canvas.DrawRect(SKRect.Create(x * width / 2f, y * height / 2f, width / 2f, height / 2f), paint);
            }
        return Encode(bitmap, format);
    }

    private static byte[] Encode(SKBitmap bitmap, string format)
    {
        if (format == "bmp")
        {
            var stride = (bitmap.Width * 3 + 3) / 4 * 4;
            var bytes = new byte[54 + stride * bitmap.Height];
            bytes[0] = (byte)'B'; bytes[1] = (byte)'M';
            foreach (var (offset, value) in new[] { (2, bytes.Length), (10, 54), (14, 40), (18, bitmap.Width), (22, bitmap.Height), (26, 1 | 24 << 16) })
                BitConverter.GetBytes(value).CopyTo(bytes, offset);
            for (var y = 0; y < bitmap.Height; y++)
                for (var x = 0; x < bitmap.Width; x++)
                {
                    var color = bitmap.GetPixel(x, y);
                    var index = 54 + (bitmap.Height - 1 - y) * stride + x * 3;
                    (bytes[index], bytes[index + 1], bytes[index + 2]) = (color.Blue, color.Green, color.Red);
                }
            return bytes;
        }
        using var data = bitmap.Encode(format switch
        {
            "jpg" => SKEncodedImageFormat.Jpeg, "png" => SKEncodedImageFormat.Png, _ => SKEncodedImageFormat.Webp
        }, 95);
        return data.ToArray();
    }

    private static byte[] WithOrientation(byte[] jpeg, int orientation)
    {
        byte[] exif = [0xFF, 0xE1, 0, 34, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0, (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8,
            0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, (byte)orientation, 0, 0, 0, 0, 0, 0];
        return [.. jpeg[..2], .. exif, .. jpeg[2..]];
    }

    private static SKBitmap Render(byte[] image, int width, int height, WallpaperFit fit, string? background = null)
    {
        using var output = new MemoryStream();
        WallpaperRaster.Render(new MemoryStream(image), output, width, height, fit, background);
        return SKBitmap.Decode(output.ToArray());
    }

    private static SKBitmap Preview(byte[] image, int width, int height, int displayWidth, int displayHeight, WallpaperFit fit)
    {
        using var output = new MemoryStream();
        WallpaperRaster.RenderPreview(new MemoryStream(image), output, width, height, displayWidth, displayHeight, fit);
        return SKBitmap.Decode(output.ToArray());
    }

    private static void AssertCorners(SKBitmap bitmap, SKColor topLeft, SKColor topRight, SKColor bottomLeft, SKColor bottomRight, string context)
    {
        using (bitmap)
        {
            int x = bitmap.Width / 8, y = bitmap.Height / 8;
            AssertNear(topLeft, bitmap.GetPixel(x, y), $"{context} top left");
            AssertNear(topRight, bitmap.GetPixel(bitmap.Width - 1 - x, y), $"{context} top right");
            AssertNear(bottomLeft, bitmap.GetPixel(x, bitmap.Height - 1 - y), $"{context} bottom left");
            AssertNear(bottomRight, bitmap.GetPixel(bitmap.Width - 1 - x, bitmap.Height - 1 - y), $"{context} bottom right");
        }
    }

    private static int Distance(SKColor left, SKColor right)
        => Math.Max(Math.Abs(left.Red - right.Red), Math.Max(Math.Abs(left.Green - right.Green), Math.Abs(left.Blue - right.Blue)));

    private static void AssertNear(SKColor expected, SKColor actual, string context)
        => Assert.IsTrue(Distance(expected, actual) <= 8, $"{context}: expected {expected}, got {actual}.");

    private static void AssertDamaged(byte[] bytes)
        => StringAssert.Contains(Assert.ThrowsException<WallpaperItemException>(() =>
            WallpaperRaster.Render(new MemoryStream(bytes), Stream.Null, 64, 48, WallpaperFit.Fill, null)).Message, "incomplete or damaged");

    private class CallbackStream(byte[] bytes, Action onLateRead) : MemoryStream(bytes)
    {
        public override int Read(byte[] buffer, int offset, int count)
        {
            if (Position > 1000) onLateRead();
            return base.Read(buffer, offset, Math.Min(count, 512));
        }
    }

    private sealed class FailingStream(byte[] bytes) : CallbackStream(bytes, () => throw new IOException("Drive removed."));
}
