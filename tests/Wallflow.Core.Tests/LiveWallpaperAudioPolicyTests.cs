using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class LiveWallpaperAudioPolicyTests
{
    [TestMethod]
    public void Fluid_stays_silent_until_explicitly_enabled_even_with_legacy_audio_settings()
    {
        var values = new Dictionary<string, JsonElement>();
        Assert.IsFalse(LiveWallpaperAudioPolicy.UsesAudio("fluids", true, values));
        values["audioReact"] = JsonSerializer.SerializeToElement(true);
        Assert.IsFalse(LiveWallpaperAudioPolicy.UsesAudio("fluids", true, values));
        values["bassReact"] = JsonSerializer.SerializeToElement(true);
        Assert.IsTrue(LiveWallpaperAudioPolicy.UsesAudio("fluids", true, values));
        // A stale legacy false setting must not block the new explicit opt-in.
        values["audioReact"] = JsonSerializer.SerializeToElement(false);
        Assert.IsTrue(LiveWallpaperAudioPolicy.UsesAudio("fluids", true, values));
        values["bassReact"] = JsonSerializer.SerializeToElement(false);
        Assert.IsFalse(LiveWallpaperAudioPolicy.UsesAudio("fluids", true, values));
    }

    [TestMethod]
    public void Other_wallpapers_keep_their_existing_audio_controls()
    {
        var values = new Dictionary<string, JsonElement>();
        Assert.IsTrue(LiveWallpaperAudioPolicy.UsesAudio("fractured", true, values));
        values["audioReact"] = JsonSerializer.SerializeToElement(false);
        Assert.IsFalse(LiveWallpaperAudioPolicy.UsesAudio("fractured", true, values));
        values.Clear();
        values["audioMode"] = JsonSerializer.SerializeToElement(0);
        Assert.IsFalse(LiveWallpaperAudioPolicy.UsesAudio("northern-lights-outpost-4k", true, values));
        values["audioMode"] = JsonSerializer.SerializeToElement(1);
        Assert.IsTrue(LiveWallpaperAudioPolicy.UsesAudio("northern-lights-outpost-4k", true, values));
        Assert.IsFalse(LiveWallpaperAudioPolicy.UsesAudio("northern-lights-outpost-4k", false, values));
    }

    [TestMethod]
    public void Malformed_fluid_opt_in_cannot_start_capture()
    {
        var values = new Dictionary<string, JsonElement> { ["bassReact"] = JsonSerializer.SerializeToElement("true") };
        Assert.IsFalse(LiveWallpaperAudioPolicy.UsesAudio("fluids", true, values));
    }
}
