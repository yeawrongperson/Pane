using SkiaSharp;

namespace Wallflow.Core;

/// <summary>Checks that the shipped image engine really decodes, places and encodes pixels.</summary>
public static class WallpaperEngineCheck
{
    // Small pictures with red, green, blue and yellow quarters. The transparent ones have no green or blue.
    private static readonly (string Name, bool Opaque, string Data)[] Samples =
    [
        ("JPEG", true, "/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAAMCAgMCAgMDAwMEAwMEBQgFBQQEBQoHBwYIDAoMDAsKCwsNDhIQDQ4RDgsLEBYQERMUFRUVDA8XGBYUGBIUFRT/2wBDAQMEBAUEBQkFBQkUDQsNFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBT/wAARCAAYACADAREAAhEBAxEB/8QAHwAAAQUBAQEBAQEAAAAAAAAAAAECAwQFBgcICQoL/8QAtRAAAgEDAwIEAwUFBAQAAAF9AQIDAAQRBRIhMUEGE1FhByJxFDKBkaEII0KxwRVS0fAkM2JyggkKFhcYGRolJicoKSo0NTY3ODk6Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqDhIWGh4iJipKTlJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5usLDxMXGx8jJytLT1NXW19jZ2uHi4+Tl5ufo6erx8vP09fb3+Pn6/8QAHwEAAwEBAQEBAQEBAQAAAAAAAAECAwQFBgcICQoL/8QAtREAAgECBAQDBAcFBAQAAQJ3AAECAxEEBSExBhJBUQdhcRMiMoEIFEKRobHBCSMzUvAVYnLRChYkNOEl8RcYGRomJygpKjU2Nzg5OkNERUZHSElKU1RVVldYWVpjZGVmZ2hpanN0dXZ3eHl6goOEhYaHiImKkpOUlZaXmJmaoqOkpaanqKmqsrO0tba3uLm6wsPExcbHyMnK0tPU1dbX2Nna4uPk5ebn6Onq8vP09fb3+Pn6/9oADAMBAAIRAxEAPwDxKvyo/v0KAPda+MP8QgoA+Y/+E1/6c/8AyL/9av7Y/wCIH/8AUy/8pf8A3Q/0k/4jR/1L/wDyr/8Acw/4TX/pz/8AIv8A9aj/AIgf/wBTL/yl/wDdA/4jR/1L/wDyr/8Acz75/wCFAf8AUe/8k/8A7ZX+dX+tX/Tj/wAm/wDtT+Vv+IWf9Rv/AJT/APtw/wCFAf8AUe/8k/8A7ZR/rV/04/8AJv8A7UP+IWf9Rv8A5T/+3Pzfr/bo9AKAP1+r/Ac/agoA/9k="),
        ("rotated JPEG", true, "/9j/4AAQSkZJRgABAQAAAQABAAD/4QAiRXhpZgAATU0AKgAAAAgAAQESAAMAAAABAAYAAAAAAAD/2wBDAAMCAgMCAgMDAwMEAwMEBQgFBQQEBQoHBwYIDAoMDAsKCwsNDhIQDQ4RDgsLEBYQERMUFRUVDA8XGBYUGBIUFRT/2wBDAQMEBAUEBQkFBQkUDQsNFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBT/wAARCAAgABgDAREAAhEBAxEB/8QAHwAAAQUBAQEBAQEAAAAAAAAAAAECAwQFBgcICQoL/8QAtRAAAgEDAwIEAwUFBAQAAAF9AQIDAAQRBRIhMUEGE1FhByJxFDKBkaEII0KxwRVS0fAkM2JyggkKFhcYGRolJicoKSo0NTY3ODk6Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqDhIWGh4iJipKTlJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5usLDxMXGx8jJytLT1NXW19jZ2uHi4+Tl5ufo6erx8vP09fb3+Pn6/8QAHwEAAwEBAQEBAQEBAQAAAAAAAAECAwQFBgcICQoL/8QAtREAAgECBAQDBAcFBAQAAQJ3AAECAxEEBSExBhJBUQdhcRMiMoEIFEKRobHBCSMzUvAVYnLRChYkNOEl8RcYGRomJygpKjU2Nzg5OkNERUZHSElKU1RVVldYWVpjZGVmZ2hpanN0dXZ3eHl6goOEhYaHiImKkpOUlZaXmJmaoqOkpaanqKmqsrO0tba3uLm6wsPExcbHyMnK0tPU1dbX2Nna4uPk5ebn6Onq8vP09fb3+Pn6/9oADAMBAAIRAxEAPwCxX87n8fnrvwA/5j3/AGw/9qV8FxV/y4/7e/8AbT978LP+Y3/uH/7eevV8CfvR8iV+9n8FHrvwA/5j3/bD/wBqV8FxV/y4/wC3v/bT978LP+Y3/uH/AO3nr1fAn70fmfX9XH9kHMeNf+XP/gf/ALLX9S+B/wDzMv8AuF/7kP5m8aP+Zf8A9xf/AHGcxX9Sn8zHp1f5an+mRzHjX/lz/wCB/wDstf1L4H/8zL/uF/7kP5m8aP8AmX/9xf8A3GcxX9Sn8zH/2Q=="),
        ("PNG", true, "iVBORw0KGgoAAAANSUhEUgAAACAAAAAYCAIAAAAUMWhjAAAAN0lEQVR42mO8IyfHQApwWsVFknomBhqDUQtGLRi1YDhYwOLEtY8kDSdEnEbjYNSCUQtGLaA2AAAAJwRowfLVFQAAAABJRU5ErkJggg=="),
        ("BMP", true, "Qk1GAwAAAAAAAEYAAAAoAAAAIAAAABgAAAABAAgAAAAAAAADAADEDgAAxA4AAAQAAAAEAAAAHtzmACjIHgDcKB4AHh7cAAICAgICAgICAgICAgICAgIAAAAAAAAAAAAAAAAAAAAAAgICAgICAgICAgICAgICAgAAAAAAAAAAAAAAAAAAAAACAgICAgICAgICAgICAgICAAAAAAAAAAAAAAAAAAAAAAICAgICAgICAgICAgICAgIAAAAAAAAAAAAAAAAAAAAAAgICAgICAgICAgICAgICAgAAAAAAAAAAAAAAAAAAAAACAgICAgICAgICAgICAgICAAAAAAAAAAAAAAAAAAAAAAICAgICAgICAgICAgICAgIAAAAAAAAAAAAAAAAAAAAAAgICAgICAgICAgICAgICAgAAAAAAAAAAAAAAAAAAAAACAgICAgICAgICAgICAgICAAAAAAAAAAAAAAAAAAAAAAICAgICAgICAgICAgICAgIAAAAAAAAAAAAAAAAAAAAAAgICAgICAgICAgICAgICAgAAAAAAAAAAAAAAAAAAAAACAgICAgICAgICAgICAgICAAAAAAAAAAAAAAAAAAAAAAMDAwMDAwMDAwMDAwMDAwMBAQEBAQEBAQEBAQEBAQEBAwMDAwMDAwMDAwMDAwMDAwEBAQEBAQEBAQEBAQEBAQEDAwMDAwMDAwMDAwMDAwMDAQEBAQEBAQEBAQEBAQEBAQMDAwMDAwMDAwMDAwMDAwMBAQEBAQEBAQEBAQEBAQEBAwMDAwMDAwMDAwMDAwMDAwEBAQEBAQEBAQEBAQEBAQEDAwMDAwMDAwMDAwMDAwMDAQEBAQEBAQEBAQEBAQEBAQMDAwMDAwMDAwMDAwMDAwMBAQEBAQEBAQEBAQEBAQEBAwMDAwMDAwMDAwMDAwMDAwEBAQEBAQEBAQEBAQEBAQEDAwMDAwMDAwMDAwMDAwMDAQEBAQEBAQEBAQEBAQEBAQMDAwMDAwMDAwMDAwMDAwMBAQEBAQEBAQEBAQEBAQEBAwMDAwMDAwMDAwMDAwMDAwEBAQEBAQEBAQEBAQEBAQEDAwMDAwMDAwMDAwMDAwMDAQEBAQEBAQEBAQEBAQEBAQ=="),
        ("WebP", true, "UklGRpAAAABXRUJQVlA4IIQAAACwBgCdASogABgAPhUGgkEhBvwEAFEsgA8gfgH4AfqB/YOQC7AfsBagP4B+AF3/3YB/AOz/BOWHJ3DBd02i0AD+/hLef0uw//+87LvpVuv/zMTLRoXv//2zJo1wIUbYsh1ozyW/x7f/UN0jiBafFzwoAq8BnjX813QixBKbmlgf9zrQAAA="),
        ("transparent PNG", false, "iVBORw0KGgoAAAANSUhEUgAAACAAAAAYCAYAAACbU/80AAAAPklEQVR42mO8Iyf3n4ECoPLoESMl+pkYBhiMOmDUAaMOGHXAqAMYKTXg2R3K6pLRKBh1wKgDRh0w6oABdwAApZsHDuLlRFgAAAAASUVORK5CYII="),
        ("transparent WebP", false, "UklGRjgAAABXRUJQVlA4TCwAAAAvH8AFEBcgEEhi2x9hMLFgMn/QELrHY/4D7gYE2TaVnORZDxDR/9g2+IWqXw=="),
    ];

    /// <summary>Throws with the name of the first sample that is not rendered correctly.</summary>
    public static void Run()
    {
        SKColor red = new(220, 30, 30), green = new(30, 200, 40), blue = new(30, 40, 220), yellow = new(230, 220, 30), back = new(17, 34, 51);
        foreach (var (name, opaque, data) in Samples)
        {
            var bytes = Convert.FromBase64String(data);
            foreach (var (width, height) in new[] { (320, 240), (16, 12) })
            {
                using var output = new MemoryStream();
                WallpaperRaster.Render(new MemoryStream(bytes), output, width, height, WallpaperFit.Fill, "#112233");
                Expect(output, width, height, name, red, opaque ? green : back, opaque ? blue : back, yellow);
            }
            using var preview = new MemoryStream();
            WallpaperRaster.RenderPreview(new MemoryStream(bytes), preview, 160, 120, 320, 240, WallpaperFit.Fill);
            Expect(preview, 160, 120, name + " preview", red, opaque ? green : default, opaque ? blue : default, yellow);

            try
            {
                WallpaperRaster.Render(new MemoryStream(bytes[..(bytes.Length * 3 / 4)]), Stream.Null, 32, 24, WallpaperFit.Fill, null);
            }
            catch (WallpaperItemException) { continue; }
            throw new InvalidDataException($"An incomplete {name} was accepted.");
        }
    }

    private static void Expect(MemoryStream png, int width, int height, string name, params SKColor[] quarters)
    {
        using var bitmap = SKBitmap.Decode(png.ToArray());
        if (bitmap is null || bitmap.Width != width || bitmap.Height != height) throw new InvalidDataException($"{name}: wrong output size.");
        for (var index = 0; index < 4; index++)
        {
            var actual = bitmap.GetPixel(width / 4 + index % 2 * (width / 2), height / 4 + index / 2 * (height / 2));
            var expected = quarters[index];
            if (Math.Abs(actual.Alpha - expected.Alpha) > 2 || expected.Alpha > 0 && (Math.Abs(actual.Red - expected.Red) > 24
                || Math.Abs(actual.Green - expected.Green) > 24 || Math.Abs(actual.Blue - expected.Blue) > 24))
                throw new InvalidDataException($"{name}: expected {expected}, got {actual}.");
        }
    }
}
