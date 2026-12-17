using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wallflow.Core;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class PaneStartupPreferenceStoreTests
{
    [TestMethod]
    public void Missing_file_uses_visible_startup_default()
    {
        using var area = new TemporaryArea();
        var store = new PaneStartupPreferenceStore(area.PreferencePath);

        Assert.IsFalse(store.Load().StartMinimized);
        Assert.IsFalse(store.Load().ShowMonitorNames);
    }

    [TestMethod]
    public void Saved_start_minimized_preference_round_trips()
    {
        using var area = new TemporaryArea();
        var store = new PaneStartupPreferenceStore(area.PreferencePath);

        Assert.IsTrue(store.TrySave(new(StartMinimized: true)));
        Assert.IsTrue(store.Load().StartMinimized);
        Assert.IsTrue(store.TrySave(new(StartMinimized: false)));
        Assert.IsFalse(store.Load().StartMinimized);
    }

    [TestMethod]
    public void Invalid_json_falls_back_to_visible_startup()
    {
        using var area = new TemporaryArea();
        Directory.CreateDirectory(area.Root);
        File.WriteAllText(area.PreferencePath, "{ this is not valid json }");

        Assert.IsFalse(new PaneStartupPreferenceStore(area.PreferencePath).Load().StartMinimized);
    }

    [TestMethod]
    public void Existing_preferences_without_a_monitor_name_choice_hide_names()
    {
        using var area = new TemporaryArea();
        Directory.CreateDirectory(area.Root);
        File.WriteAllText(area.PreferencePath, "{\"StartMinimized\":true,\"LiveAudioOutputId\":\"speakers\"}");

        var preferences = new PaneStartupPreferenceStore(area.PreferencePath).Load();

        Assert.IsFalse(preferences.ShowMonitorNames);
        Assert.IsTrue(preferences.StartMinimized);
        Assert.AreEqual("speakers", preferences.LiveAudioOutputId);
    }

    [TestMethod]
    public void Hidden_monitor_names_survive_reload_and_updates_to_other_preferences()
    {
        using var area = new TemporaryArea();
        var store = new PaneStartupPreferenceStore(area.PreferencePath);
        Assert.IsTrue(store.TrySave(new(StartMinimized: true)
            { ShowMonitorNames = false, LiveAudioOutputId = "speakers" }));

        Assert.IsFalse(store.Load().ShowMonitorNames);
        Assert.IsTrue(store.TrySave(store.Load() with { StartMinimized = false }));
        var preferences = store.Load();
        Assert.IsFalse(preferences.ShowMonitorNames);
        Assert.IsFalse(preferences.StartMinimized);
        Assert.AreEqual("speakers", preferences.LiveAudioOutputId);
    }

    [TestMethod]
    public void Explicitly_enabled_monitor_names_survive_reload()
    {
        using var area = new TemporaryArea();
        var store = new PaneStartupPreferenceStore(area.PreferencePath);

        Assert.IsTrue(store.TrySave(new() { ShowMonitorNames = true }));
        Assert.IsTrue(store.Load().ShowMonitorNames);
    }

    private sealed class TemporaryArea : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "WallflowTests", Guid.NewGuid().ToString("N"));
        public string PreferencePath => Path.Combine(Root, "preferences.json");

        public void Dispose()
        {
            try { Directory.Delete(Root, true); }
            catch (DirectoryNotFoundException) { }
        }
    }
}
