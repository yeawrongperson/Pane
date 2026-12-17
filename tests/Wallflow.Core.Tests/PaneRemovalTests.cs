using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wallflow;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class PaneRemovalTests
{
    [TestMethod]
    public void Complete_removal_deletes_owned_data_and_preserves_originals_and_shared_runtimes()
    {
        using var area = new RemovalArea();
        area.Write("Pane/setups.json");
        area.Write("Pane/ImportedLiveWallpapers/scene/index.html");
        area.Write("Pane/LiveWallpaperWebView2/cache.bin");
        area.Write("Pictures/original.jpg");
        area.Write("Microsoft/EdgeWebView/runtime.exe");

        PaneDataRemoval.Remove(area.Root);

        Assert.IsFalse(Directory.Exists(area.PathOf("Pane")));
        Assert.IsTrue(File.Exists(area.PathOf("Pictures/original.jpg")));
        Assert.IsTrue(File.Exists(area.PathOf("Microsoft/EdgeWebView/runtime.exe")));
    }

    [TestMethod]
    public void Missing_data_is_a_no_op()
    {
        using var area = new RemovalArea();
        PaneDataRemoval.Remove(area.Root);
        Assert.IsFalse(Directory.Exists(area.PathOf("Pane")));
    }

    [TestMethod]
    public void Read_only_owned_files_can_be_removed()
    {
        using var area = new RemovalArea();
        var file = area.Write("Pane/ImportedLiveWallpapers/read-only.html");
        File.SetAttributes(file, FileAttributes.ReadOnly);
        PaneDataRemoval.Remove(area.Root);
        Assert.IsFalse(Directory.Exists(area.PathOf("Pane")));
    }

    [TestMethod]
    public void Wallpaper_reset_scope_excludes_siblings_relative_paths_and_traversal()
    {
        using var area = new RemovalArea();
        var root = area.PathOf("Pane");
        Assert.IsTrue(PaneDataRemoval.IsInside(root, area.PathOf("Pane/Cache/wallpaper.png")));
        Assert.IsFalse(PaneDataRemoval.IsInside(root, area.PathOf("Pane-backup/photo.jpg")));
        Assert.IsFalse(PaneDataRemoval.IsInside(root, Path.Combine(root, "..", "Pictures", "photo.jpg")));
        Assert.IsFalse(PaneDataRemoval.IsInside(root, "relative.jpg"));
        Assert.IsFalse(PaneDataRemoval.IsInside(root, null));
    }

    [TestMethod]
    public void Junction_is_refused_before_any_saved_data_is_deleted()
    {
        using var area = new RemovalArea();
        var settings = area.Write("Pane/setups.json");
        var original = area.Write("Pictures/original.jpg");
        var link = area.PathOf("Pane/linked-pictures");
        using var process = Process.Start(new ProcessStartInfo("cmd.exe",
            $"/c mklink /J \"{link}\" \"{area.PathOf("Pictures")}\"")
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        })!;
        process.WaitForExit();
        if (process.ExitCode != 0) Assert.Inconclusive("Windows could not create the test junction.");
        try
        {
            Assert.ThrowsExactly<IOException>(() => PaneDataRemoval.Remove(area.Root));
            Assert.IsTrue(File.Exists(settings));
            Assert.IsTrue(File.Exists(original));
        }
        finally { Directory.Delete(link); }
    }

    [TestMethod]
    public void A_file_at_the_expected_directory_is_left_untouched()
    {
        using var area = new RemovalArea();
        var collision = area.Write("Pane");
        Assert.ThrowsExactly<IOException>(() => PaneDataRemoval.Remove(area.Root));
        Assert.IsTrue(File.Exists(collision));
    }

    [TestMethod]
    public void A_dangling_root_junction_cannot_be_reported_as_successful_removal()
    {
        using var area = new RemovalArea();
        Directory.CreateDirectory(area.Root);
        var link = area.PathOf("Pane");
        using var process = Process.Start(new ProcessStartInfo("cmd.exe",
            $"/c mklink /J \"{link}\" \"{area.PathOf("missing-target")}\"")
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        })!;
        process.WaitForExit();
        if (process.ExitCode != 0) Assert.Inconclusive("Windows could not create the test junction.");
        try { Assert.ThrowsExactly<IOException>(() => PaneDataRemoval.Remove(area.Root)); }
        finally { Directory.Delete(link); }
    }

    private sealed class RemovalArea : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "PaneRemovalTests", Guid.NewGuid().ToString("N"));
        public string PathOf(string relative) => Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar));
        public string Write(string relative)
        {
            var path = PathOf(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "test data");
            return path;
        }
        public void Dispose()
        {
            var parent = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "PaneRemovalTests")) + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(Root);
            if (!full.StartsWith(parent, StringComparison.OrdinalIgnoreCase)) throw new IOException("Unsafe test cleanup path.");
            if (Directory.Exists(full)) Directory.Delete(full, true);
        }
    }
}
