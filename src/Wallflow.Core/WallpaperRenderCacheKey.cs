using System.Security.Cryptography;
using System.Text;

namespace Wallflow.Core;

public static class WallpaperRenderCacheKey
{
    public static string Create(string sourcePath, long modifiedTicks, int width, int height, WallpaperFit fit, string? backgroundColor)
    {
        var signature = FormattableString.Invariant(
            $"skia2|{sourcePath}|{modifiedTicks}|{width}x{height}|{fit}|{WallpaperBackgroundColor.Normalize(backgroundColor)}");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(signature))) + ".png";
    }
}

