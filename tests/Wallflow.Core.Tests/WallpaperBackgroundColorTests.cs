using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wallflow.Core;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class WallpaperBackgroundColorTests
{
    [DataTestMethod]
    [DataRow(null, "#000000")]
    [DataRow("", "#000000")]
    [DataRow("#123", "#000000")]
    [DataRow("#12345678", "#000000")]
    [DataRow("#GG0000", "#000000")]
    [DataRow("  #a1b2c3  ", "#A1B2C3")]
    [DataRow("#FFFFFF", "#FFFFFF")]
    public void Colors_are_opaque_rgb_with_black_fallback(string? input, string expected)
    {
        Assert.AreEqual(expected, WallpaperBackgroundColor.Normalize(input));
    }

    [TestMethod]
    public void Parse_preserves_each_color_channel()
    {
        Assert.AreEqual(((byte)0x12, (byte)0x80, (byte)0xFE), WallpaperBackgroundColor.Parse("#1280fe"));
        Assert.AreEqual(((byte)0, (byte)0, (byte)0), WallpaperBackgroundColor.Parse(null));
    }

    [TestMethod]
    public void Existing_profiles_without_background_color_keep_black()
    {
        var profile = JsonSerializer.Deserialize<MonitorWallpaperProfile>("""{"MonitorId":"legacy"}""");
        Assert.AreEqual(WallpaperBackgroundColor.Default, profile!.BackgroundColor);
    }

    [TestMethod]
    public void Changing_background_cannot_reuse_the_previous_render()
    {
        var black = Key("#000000");
        Assert.AreNotEqual(black, Key("#123456"));
        Assert.AreEqual(black, Key(null));
        Assert.AreEqual(black, Key("invalid"));
        Assert.AreEqual(Key("#aabbcc"), Key(" #AABBCC "));
    }

    private static string Key(string? color)
        => WallpaperRenderCacheKey.Create("wallpaper.jpg", 123, 1920, 1080, WallpaperFit.Fit, color);
}
