using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wallflow;
using Wallflow.Core;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class PaneProgramLocationTests
{
    [DataTestMethod]
    [DataRow(@"C:\Apps\Pane", @"C:\Apps\Pane\Pane.exe", true)]
    [DataRow(@"c:\apps\pane\", @"C:\Apps\Pane\Pane.exe", true)]
    [DataRow(@"C:\Apps\Pane", @"C:\Apps\Pane Portable\Pane.exe", false)]
    [DataRow(@"C:\Apps\Pane", @"D:\Portable\Pane\Pane.exe", false)]
    [DataRow(null, @"D:\Portable\Pane\Pane.exe", false)]
    public void Installation_identity_follows_actual_executable(string? registered, string executable, bool expected)
        => Assert.AreEqual(expected, PaneProgramLocation.IsInstalled(registered, executable));

    [TestMethod]
    public void Extracted_runtime_does_not_make_installed_executable_request_a_zip()
    {
        const string registered = @"C:\Users\Tester\AppData\Local\Programs\Pane";
        const string executable = registered + @"\Pane.exe";
        const string extracted = @"C:\Users\Tester\AppData\Local\Temp\.net\Pane\bundle\";
        Assert.IsFalse(string.Equals(registered.TrimEnd('\\'), extracted.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));
        var json = JsonSerializer.Serialize(new[] { new
        {
            draft = false, prerelease = true, tag_name = "v0.4.19-preview",
            assets = new[] { new
            {
                name = "Pane-0.4.19-preview-win-x64-Setup.exe", state = "uploaded", size = 5,
                digest = "sha256:" + new string('a', 64),
                browser_download_url = "https://github.com/yeawrongperson/Pane/releases/download/v0.4.19-preview/Pane-0.4.19-preview-win-x64-Setup.exe"
            } }
        } });
        var update = PaneUpdateClient.SelectUpdate(json, "0.4.18-updater-test", PaneProgramLocation.IsInstalled(registered, executable));
        Assert.IsNotNull(update);
        Assert.IsTrue(update.Installed);
        StringAssert.EndsWith(update.DownloadUrl.AbsolutePath, "-Setup.exe");
    }

    [DataTestMethod]
    [DataRow(@"C:\Apps\Pane\Pane.exe", @"C:\Apps\Pane\Pane Runtime Setup.exe")]
    [DataRow(@"D:\Portable Pane\Pane.exe", @"D:\Portable Pane\Pane Runtime Setup.exe")]
    public void Update_helper_is_resolved_next_to_running_executable(string executable, string expected)
        => Assert.AreEqual(expected, PaneProgramLocation.UpdateHelperFor(executable));

    [TestMethod]
    public void Unknown_executable_path_fails_instead_of_using_extracted_runtime()
    {
        Assert.ThrowsExactly<IOException>(() => PaneProgramLocation.UpdateHelperFor(null));
        Assert.ThrowsExactly<IOException>(() => PaneProgramLocation.UpdateHelperFor("Pane.exe"));
    }
}
