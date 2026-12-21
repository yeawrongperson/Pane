using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wallflow.Core;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class PaneUpdateTests
{
    private static readonly string Hash = new('a', 64);

    private static object Release(string version, bool preview = true, bool draft = false, bool installed = true, string? digest = null)
    {
        var name = $"Pane-{version}-win-x64" + (installed ? "-Setup.exe" : ".zip");
        return new
        {
            tag_name = "v" + version, prerelease = preview, draft,
            assets = new[] { new { name, state = "uploaded", size = 5,
                digest = digest ?? "sha256:" + Hash,
                browser_download_url = $"https://github.com/yeawrongperson/Pane/releases/download/v{version}/{name}" } }
        };
    }

    [TestMethod]
    public void Updates_compare_numeric_versions_and_preview_identifiers()
    {
        Assert.IsTrue(PaneReleaseVersion.Parse("0.4.10-preview")!.CompareTo(PaneReleaseVersion.Parse("0.4.9-preview")) > 0);
        Assert.IsTrue(PaneReleaseVersion.Parse("1.0.0-preview.10")!.CompareTo(PaneReleaseVersion.Parse("1.0.0-preview.9")) > 0);
        Assert.IsTrue(PaneReleaseVersion.Parse("1.0.0")!.CompareTo(PaneReleaseVersion.Parse("1.0.0-preview")) > 0);
        Assert.IsTrue(PaneReleaseVersion.Parse("1.0.0-preview.alpha")!.CompareTo(PaneReleaseVersion.Parse("1.0.0-preview.10")) > 0);
        Assert.IsNull(PaneReleaseVersion.Parse("1.0.0-preview.01"));
        Assert.IsNull(PaneReleaseVersion.Parse("1.0.0-../file"));
    }

    [TestMethod]
    public void Preview_users_receive_newest_release_without_downgrading_or_using_drafts()
    {
        var json = JsonSerializer.Serialize(new[] { Release("0.4.9-preview"), Release("0.4.17-preview"), Release("0.4.16-preview"), Release("0.4.99-preview", draft: true) });
        Assert.AreEqual("0.4.17-preview", PaneUpdateClient.SelectUpdate(json, "0.4.15-preview", true)!.Version);
        Assert.IsNull(PaneUpdateClient.SelectUpdate(json, "0.4.17-preview", true));
        var unordered = JsonSerializer.Serialize(new[] { Release("0.4.16-preview", digest: "invalid"), Release("0.4.17-preview") });
        Assert.AreEqual("0.4.17-preview", PaneUpdateClient.SelectUpdate(unordered, "0.4.15-preview", true)!.Version);
    }

    [TestMethod]
    public void Stable_users_skip_preview_builds_and_portable_uses_zip()
    {
        var json = JsonSerializer.Serialize(new[] { Release("0.5.0-preview", installed: false), Release("0.4.16", preview: false, installed: false) });
        var update = PaneUpdateClient.SelectUpdate(json, "0.4.15", false)!;
        Assert.AreEqual("0.4.16", update.Version);
        Assert.IsFalse(update.Installed);
        Assert.IsTrue(update.DownloadUrl.AbsolutePath.EndsWith(".zip", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Incomplete_or_unverified_releases_cannot_update()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => PaneUpdateClient.SelectUpdate(
            JsonSerializer.Serialize(new[] { Release("0.4.16-preview", digest: "sha256:invalid") }), "0.4.15-preview", true));
        Assert.ThrowsExactly<InvalidDataException>(() => PaneUpdateClient.SelectUpdate(
            JsonSerializer.Serialize(new[] { Release("0.4.16-preview", installed: false) }), "0.4.15-preview", true));
        var external = JsonSerializer.Serialize(new[] { Release("0.4.16-preview") }).Replace("https://github.com/", "https://example.com/", StringComparison.Ordinal);
        Assert.ThrowsExactly<InvalidDataException>(() => PaneUpdateClient.SelectUpdate(external, "0.4.15-preview", true));
    }

    [TestMethod]
    public async Task Only_complete_verified_downloads_are_kept()
    {
        using var area = new Area();
        var bytes = Encoding.UTF8.GetBytes("verified update");
        using var http = new HttpClient(new Handler(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }));
        var update = new PaneUpdate("1.0.0", new Uri("https://github.com/test"), bytes.Length, Convert.ToHexString(SHA256.HashData(bytes)), true);
        var path = Path.Combine(area.Root, "package.exe");
        await new PaneUpdateClient(http).DownloadAsync(update, path, null, default);
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path));
        File.Delete(path);
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => new PaneUpdateClient(http).DownloadAsync(update with { Sha256 = Hash }, path, null, default));
        Assert.IsFalse(File.Exists(path));
        File.WriteAllText(path, "existing file");
        await Assert.ThrowsExactlyAsync<IOException>(() => new PaneUpdateClient(http).DownloadAsync(update, path, null, default));
        Assert.AreEqual("existing file", File.ReadAllText(path));
        File.Delete(path);
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => new PaneUpdateClient(http).DownloadAsync(update with { Size = bytes.Length + 1 }, path, null, default));
        Assert.IsFalse(File.Exists(path));
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => new PaneUpdateClient(http).DownloadAsync(update, path, null, cancelled.Token));
        Assert.IsFalse(File.Exists(path));
    }

    [TestMethod]
    public async Task Offline_update_check_reports_failure_without_modifying_preferences()
    {
        using var area = new Area();
        var store = new PaneStartupPreferenceStore(Path.Combine(area.Root, "preferences.json"));
        Assert.IsTrue(store.TrySave(new(true) { DownloadUpdatesAutomatically = true, LiveAudioOutputId = "speakers" }));
        var before = File.ReadAllText(Path.Combine(area.Root, "preferences.json"));
        using var http = new HttpClient(new Handler(() => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => new PaneUpdateClient(http).CheckAsync("0.4.15-preview", true, default));
        Assert.AreEqual(before, File.ReadAllText(Path.Combine(area.Root, "preferences.json")));
        Assert.IsTrue(store.Load().CheckForUpdatesOnLaunch);
    }

    [TestMethod]
    public void Portable_update_rejects_path_traversal_and_incomplete_archives()
    {
        using var area = new Area();
        var package = Path.Combine(area.Root, "bad.zip");
        using (var zip = ZipFile.Open(package, ZipArchiveMode.Create))
        {
            using var text = new StreamWriter(zip.CreateEntry("../preferences.json").Open()); text.Write("bad");
        }
        Assert.ThrowsExactly<InvalidDataException>(() => Wallflow.PaneUpdateWorker.ExtractPortable(package, Path.Combine(area.Root, "staging")));
        Assert.IsFalse(File.Exists(Path.Combine(area.Root, "preferences.json")));
        File.Delete(package);
        using (var zip = ZipFile.Open(package, ZipArchiveMode.Create))
        {
            using var text = new StreamWriter(zip.CreateEntry("Pane.exe").Open()); text.Write("incomplete");
        }
        Assert.ThrowsExactly<InvalidDataException>(() => Wallflow.PaneUpdateWorker.ExtractPortable(package, Path.Combine(area.Root, "staging")));
    }

    [TestMethod]
    public void Complete_portable_archive_extracts_only_owned_files()
    {
        using var area = new Area();
        var package = Path.Combine(area.Root, "update.zip");
        using (var zip = ZipFile.Open(package, ZipArchiveMode.Create))
            foreach (var name in Wallflow.PaneUpdateWorker.PortableFiles)
            {
                using var text = new StreamWriter(zip.CreateEntry(name).Open()); text.Write("new");
            }
        var staging = Path.Combine(area.Root, "staging");
        Wallflow.PaneUpdateWorker.ExtractPortable(package, staging);
        Assert.AreEqual(Wallflow.PaneUpdateWorker.PortableFiles.Length, Directory.GetFiles(staging).Length);
        foreach (var name in Wallflow.PaneUpdateWorker.PortableFiles) Assert.AreEqual("new", File.ReadAllText(Path.Combine(staging, name)));
    }

    [TestMethod]
    public void Portable_replacement_preserves_user_files_and_rolls_back_a_locked_file()
    {
        using var area = new Area();
        var target = Path.Combine(area.Root, "portable"); var stage = Path.Combine(area.Root, "stage");
        Directory.CreateDirectory(target); Directory.CreateDirectory(stage);
        foreach (var name in Wallflow.PaneUpdateWorker.PortableFiles)
        { File.WriteAllText(Path.Combine(target, name), "old"); File.WriteAllText(Path.Combine(stage, name), "new"); }
        var userFile = Path.Combine(target, "my-wallpaper.jpg"); File.WriteAllText(userFile, "keep");
        using (new FileStream(Path.Combine(target, "Pane Runtime Setup.exe"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.ThrowsExactly<IOException>(() => Wallflow.PaneUpdateWorker.ReplacePortable(stage, target, Path.Combine(area.Root, "backup")));
        Assert.AreEqual("old", File.ReadAllText(Path.Combine(target, "Pane.exe")));
        Assert.AreEqual("keep", File.ReadAllText(userFile));
        Wallflow.PaneUpdateWorker.ReplacePortable(stage, target, Path.Combine(area.Root, "backup2"));
        foreach (var name in Wallflow.PaneUpdateWorker.PortableFiles) Assert.AreEqual("new", File.ReadAllText(Path.Combine(target, name)));
        Assert.AreEqual("keep", File.ReadAllText(userFile));
    }

    [TestMethod]
    public void Cleanup_refuses_directories_outside_update_jobs()
    {
        using var area = new Area();
        var profile = Path.Combine(area.Root, "preferences.json"); File.WriteAllText(profile, "keep");
        Wallflow.PaneUpdateWorker.DeleteJob(area.Root);
        Assert.IsTrue(File.Exists(profile));
        Assert.IsFalse(Wallflow.PaneUpdateWorker.IsJobDirectory(Path.Combine(Wallflow.PaneUpdateWorker.UpdatesRoot, "..", "wallpapers")));
    }

    private sealed class Handler(Func<HttpResponseMessage> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        { token.ThrowIfCancellationRequested(); return Task.FromResult(response()); }
    }

    private sealed class Area : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "PaneUpdateTests", Guid.NewGuid().ToString("N"));
        public Area() => Directory.CreateDirectory(Root);
        public void Dispose() => Directory.Delete(Root, true);
    }
}
