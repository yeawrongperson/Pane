using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class FluidUpgradeTests
{
    [TestMethod]
    public void Legacy_motion_is_replaced_once_and_can_be_rolled_back()
    {
        var profile = new MonitorWallpaperProfile { MonitorId = "hp", Mode = WallpaperMode.Live, LiveWallpaperId = "fluids" };
        profile.LiveWallpaperSettings["fluids"] = new()
        {
            ["audioReact"] = JsonSerializer.SerializeToElement(true),
            ["beatStyle"] = JsonSerializer.SerializeToElement(0),
            ["velocityDiffusion"] = JsonSerializer.SerializeToElement(316),
            ["vorticity"] = JsonSerializer.SerializeToElement(8),
            ["simResolution"] = JsonSerializer.SerializeToElement(3),
            ["palette"] = JsonSerializer.SerializeToElement(12),
            ["colorOneA"] = JsonSerializer.SerializeToElement("#00ccff")
        };
        var state = new PaneSetupState { ActiveSetupId = "main", Setups = [new() { Id = "main", Name = "Main", MonitorProfiles = [profile] }] };
        var snapshots = WallpaperLibraryAssignments.UpgradeLegacyFluid(state);
        Assert.AreEqual(1, snapshots.Count);
        var values = profile.LiveWallpaperSettings["fluids"];
        Assert.IsFalse(values.ContainsKey("audioReact"));
        Assert.IsFalse(values.ContainsKey("beatStyle"));
        Assert.IsFalse(values.ContainsKey("velocityDiffusion"));
        Assert.IsFalse(values.ContainsKey("vorticity"));
        Assert.AreEqual(3, values["simResolution"].GetInt32());
        Assert.AreEqual(12, values["palette"].GetInt32());
        Assert.AreEqual("#00ccff", values["colorOneA"].GetString());
        Assert.IsFalse(LiveWallpaperAudioPolicy.UsesAudio("fluids", true, values));
        Assert.AreEqual(0, WallpaperLibraryAssignments.UpgradeLegacyFluid(state).Count);
        snapshots[0].Restore();
        Assert.AreEqual(316, profile.LiveWallpaperSettings["fluids"]["velocityDiffusion"].GetInt32());
        Assert.AreEqual("fluids", profile.LiveWallpaperId);
        Assert.AreEqual(WallpaperMode.Live, profile.Mode);
    }

    [TestMethod]
    public void New_fluid_preferences_and_other_wallpapers_are_unchanged()
    {
        var profile = new MonitorWallpaperProfile { MonitorId = "hp", LiveWallpaperId = "northern-lights-outpost-4k" };
        var values = new Dictionary<string, JsonElement> { ["bassReact"] = JsonSerializer.SerializeToElement(true), ["vorticity"] = JsonSerializer.SerializeToElement(12) };
        profile.LiveWallpaperSettings["fluids"] = values;
        var state = new PaneSetupState { ActiveSetupId = "main", Setups = [new() { Id = "main", Name = "Main", MonitorProfiles = [profile] }] };
        Assert.AreEqual(0, WallpaperLibraryAssignments.UpgradeLegacyFluid(state).Count);
        Assert.AreSame(values, profile.LiveWallpaperSettings["fluids"]);
        Assert.IsTrue(LiveWallpaperAudioPolicy.UsesAudio("fluids", true, values));
        Assert.AreEqual("northern-lights-outpost-4k", profile.LiveWallpaperId);
    }
}
