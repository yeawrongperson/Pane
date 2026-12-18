using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class WallpaperLibraryTests
{
    [TestMethod]
    public void Imported_copy_is_removed_and_restored_without_touching_originals()
    {
        using var area = new Area();
        var original = Path.Combine(area.Root, "original.html");
        Directory.CreateDirectory(area.Root);
        File.WriteAllText(original, "original source");
        var id = area.Import();
        var store = new WallpaperLibraryStore(area.Root);
        store.ArchiveImport(id);
        Assert.IsFalse(Directory.Exists(Path.Combine(area.Root, "ImportedLiveWallpapers", id)));
        Assert.IsTrue(store.HasRemoved);
        Assert.AreEqual("original source", File.ReadAllText(original));
        store.RestoreAll();
        Assert.IsTrue(File.Exists(Path.Combine(area.Root, "ImportedLiveWallpapers", id, "index.html")));
        Assert.IsFalse(store.HasRemoved);
    }

    [TestMethod]
    public void Built_in_removal_persists_and_can_be_restored()
    {
        using var area = new Area();
        var store = new WallpaperLibraryStore(area.Root);
        store.HideBuiltIn("fluids");
        store.HideBuiltIn("fluids");
        CollectionAssert.AreEqual(new[] { "fluids" }, new WallpaperLibraryStore(area.Root).HiddenBuiltIns().ToArray());
        store.RestoreAll();
        Assert.AreEqual(0, store.HiddenBuiltIns().Count);
    }

    [TestMethod]
    public void Damaged_library_preferences_do_not_prevent_startup()
    {
        using var area = new Area();
        Directory.CreateDirectory(area.Root);
        File.WriteAllText(Path.Combine(area.Root, "wallpaper-library.json"), "{ invalid }");
        var store = new WallpaperLibraryStore(area.Root);
        Assert.AreEqual(0, store.HiddenBuiltIns().Count);
        store.HideBuiltIn("fluids");
        CollectionAssert.AreEqual(new[] { "fluids" }, store.HiddenBuiltIns().ToArray());
    }

    [DataTestMethod]
    [DataRow("../outside")]
    [DataRow("import-../../outside")]
    [DataRow("C:\\outside")]
    [DataRow("neon-heights")]
    public void Removal_rejects_paths_and_non_import_ids(string id)
    {
        using var area = new Area();
        Assert.ThrowsException<ArgumentException>(() => new WallpaperLibraryStore(area.Root).ArchiveImport(id));
    }

    [TestMethod]
    public void A_conflicting_restore_never_overwrites_another_copy()
    {
        using var area = new Area();
        var id = area.Import();
        var store = new WallpaperLibraryStore(area.Root);
        store.ArchiveImport(id);
        var directory = Path.Combine(area.Root, "ImportedLiveWallpapers", id);
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "keep.txt"), "keep");
        Assert.ThrowsException<IOException>(() => store.RestoreImport(id));
        Assert.AreEqual("keep", File.ReadAllText(Path.Combine(directory, "keep.txt")));
        Assert.IsTrue(File.Exists(Path.Combine(area.Root, "RemovedLiveWallpapers", id, "index.html")));
    }

    [TestMethod]
    public void A_mismatched_manifest_cannot_move_a_folder()
    {
        using var area = new Area();
        var id = area.Import();
        var directory = Path.Combine(area.Root, "ImportedLiveWallpapers", id);
        File.WriteAllText(Path.Combine(directory, "pane-wallpaper.json"), "{\"Id\":\"wrong\"}");
        Assert.ThrowsException<IOException>(() => new WallpaperLibraryStore(area.Root).ArchiveImport(id));
        Assert.IsTrue(Directory.Exists(directory));
    }

    [TestMethod]
    public void Retired_broken_versions_are_kept_separate_from_restore_removed()
    {
        using var area = new Area();
        var id = area.Import();
        var store = new WallpaperLibraryStore(area.Root);
        store.RetireImport(id);
        Assert.IsFalse(store.HasRemoved);
        store.RestoreAll();
        Assert.IsFalse(Directory.Exists(Path.Combine(area.Root, "ImportedLiveWallpapers", id)));
        Assert.IsTrue(File.Exists(Path.Combine(area.Root, "RetiredLiveWallpapers", id, "index.html")));
    }

    [TestMethod]
    public void Removing_a_wallpaper_cleans_all_setups_and_can_roll_back()
    {
        var first = Profile("first", "removed");
        var disconnected = Profile("disconnected", "removed");
        var other = Profile("other", "keep");
        var state = State(first, disconnected, other);
        var snapshots = WallpaperLibraryAssignments.Change(state, "removed");
        Assert.AreEqual(WallpaperMode.Static, first.Mode);
        Assert.IsNull(disconnected.LiveWallpaperId);
        Assert.IsFalse(first.LiveWallpaperSettings.ContainsKey("removed"));
        Assert.AreEqual(WallpaperMode.Live, other.Mode);
        Assert.AreEqual("keep", other.LiveWallpaperId);
        foreach (var snapshot in snapshots) snapshot.Restore();
        Assert.AreEqual("removed", first.LiveWallpaperId);
        Assert.AreEqual(WallpaperMode.Live, disconnected.Mode);
        Assert.AreEqual(77, first.LiveWallpaperSettings["removed"]["sensitivity"].GetInt32());
    }

    [TestMethod]
    public void Legacy_replacement_preserves_settings_and_prior_corrected_preferences()
    {
        var profile = Profile("display", "legacy");
        profile.LiveWallpaperSettings["corrected"] = new() { ["sensitivity"] = JsonSerializer.SerializeToElement(42) };
        var staticProfile = Profile("static display", "legacy");
        staticProfile.Mode = WallpaperMode.Static;
        WallpaperLibraryAssignments.Change(State(profile, staticProfile), "legacy", "corrected");
        Assert.AreEqual("corrected", profile.LiveWallpaperId);
        Assert.AreEqual(42, profile.LiveWallpaperSettings["corrected"]["sensitivity"].GetInt32());
        Assert.AreEqual(77, staticProfile.LiveWallpaperSettings["corrected"]["sensitivity"].GetInt32());
        Assert.AreEqual(WallpaperMode.Static, staticProfile.Mode);
        Assert.IsFalse(profile.LiveWallpaperSettings.ContainsKey("legacy"));
    }

    [TestMethod]
    public void Original_neon_heights_migrates_across_setups_without_overwriting_existing_4k_choices()
    {
        var connected = Profile("connected", "neon-heights");
        connected.LiveWallpaperStopped = true;
        var disconnected = Profile("disconnected", "neon-heights");
        disconnected.Mode = WallpaperMode.Static;
        disconnected.LiveWallpaperSettings["neon-heights-4k"] = new() { ["sensitivity"] = JsonSerializer.SerializeToElement(42) };
        var other = Profile("other", "fluids");
        var state = State(connected, disconnected, other);

        var snapshots = WallpaperLibraryAssignments.MigrateLegacyNeonHeights(state);

        Assert.AreEqual(2, snapshots.Count);
        Assert.AreEqual("neon-heights-4k", connected.LiveWallpaperId);
        Assert.AreEqual(77, connected.LiveWallpaperSettings["neon-heights-4k"]["sensitivity"].GetInt32());
        Assert.IsTrue(connected.LiveWallpaperStopped);
        Assert.AreEqual(WallpaperMode.Static, disconnected.Mode);
        Assert.AreEqual("neon-heights-4k", disconnected.LiveWallpaperId);
        Assert.AreEqual(42, disconnected.LiveWallpaperSettings["neon-heights-4k"]["sensitivity"].GetInt32());
        Assert.IsFalse(connected.LiveWallpaperSettings.ContainsKey("neon-heights"));
        Assert.AreEqual("fluids", other.LiveWallpaperId);
        Assert.AreEqual(0, WallpaperLibraryAssignments.MigrateLegacyNeonHeights(state).Count);
        foreach (var snapshot in snapshots) snapshot.Restore();
        Assert.AreEqual("neon-heights", connected.LiveWallpaperId);
        Assert.AreEqual(77, connected.LiveWallpaperSettings["neon-heights"]["sensitivity"].GetInt32());
    }

    private static MonitorWallpaperProfile Profile(string monitor, string wallpaper) => new()
    {
        MonitorId = monitor, Mode = WallpaperMode.Live, LiveWallpaperId = wallpaper,
        LiveWallpaperSettings = new() { [wallpaper] = new() { ["sensitivity"] = JsonSerializer.SerializeToElement(77) } }
    };
    private static PaneSetupState State(params MonitorWallpaperProfile[] profiles) => new()
    {
        ActiveSetupId = "active",
        Setups = profiles.Select((profile, index) => new WallpaperSetup { Id = index == 0 ? "active" : index.ToString(), Name = index.ToString(), MonitorProfiles = [profile] }).ToList()
    };
    private sealed class Area : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "Pane-library-" + Guid.NewGuid().ToString("N"));
        public string Import()
        {
            var id = "import-" + Guid.NewGuid().ToString("N");
            var directory = Path.Combine(Root, "ImportedLiveWallpapers", id);
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "pane-wallpaper.json"), JsonSerializer.Serialize(new { Id = id }));
            File.WriteAllText(Path.Combine(directory, "index.html"), "<html>wallpaper</html>");
            return id;
        }
        public void Dispose() { if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true); }
    }
}
