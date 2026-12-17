using System.Globalization;

namespace Wallflow.Core;

public static class WallpaperBackgroundColor
{
    public const string Default = "#000000";

    public static string Normalize(string? value)
    {
        var text = value?.Trim();
        return text is { Length: 7 } && text[0] == '#' &&
            uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb)
            ? $"#{rgb:X6}" : Default;
    }

    public static (byte R, byte G, byte B) Parse(string? value)
    {
        var rgb = uint.Parse(Normalize(value).AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        return ((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }
}
