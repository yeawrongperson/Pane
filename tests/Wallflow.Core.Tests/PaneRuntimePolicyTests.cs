using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wallflow;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class PaneRuntimePolicyTests
{
    [DataTestMethod]
    [DataRow(null, true)]
    [DataRow("", true)]
    [DataRow("not-a-version", true)]
    [DataRow("0.0.0.0", true)]
    [DataRow("v14.29.30139.0", true)]
    [DataRow("v14.44.35112.0", false)]
    [DataRow("14.52.37025.0", false)]
    public void Missing_or_older_vc_runtime_is_upgraded_without_downgrading_newer_versions(string? installed, bool upgrade)
        => Assert.AreEqual(upgrade, PaneRuntimePolicy.NeedsUpgrade(installed, new Version(14, 44, 35112, 0)));

    [TestMethod]
    public void A_stale_machine_registration_cannot_hide_a_newer_user_runtime()
        => Assert.AreEqual("150.0.1.2", PaneRuntimePolicy.NewestVersion("130.0.0.0", null, "150.0.1.2", "0.0.0.0"));

    [TestMethod]
    public void Invalid_registrations_cannot_count_as_installed()
        => Assert.IsNull(PaneRuntimePolicy.NewestVersion(null, "", "garbage", "0.0.0.0"));

    [TestMethod]
    public void Webview_registration_alone_does_not_establish_sdk_compatibility()
    {
        Assert.IsFalse(PaneRuntimePolicy.MeetsVersion("90.0.818.66", PaneRuntimePolicy.MinimumWebView2));
        Assert.IsTrue(PaneRuntimePolicy.MeetsVersion("131.0.2903.40", PaneRuntimePolicy.MinimumWebView2));
        Assert.IsTrue(PaneRuntimePolicy.MeetsVersion("150.0.1.2", PaneRuntimePolicy.MinimumWebView2));
    }

    [DataTestMethod]
    [DataRow(0, "14.44.35112.0", true)]
    [DataRow(0, "14.29.30139.0", false)]
    [DataRow(0, null, false)]
    [DataRow(unchecked((int)0x80070666), "14.52.37025.0", true)]
    [DataRow(unchecked((int)0x80070666), "14.29.30139.0", false)]
    [DataRow(1603, "14.52.37025.0", false)]
    [DataRow(1223, "14.52.37025.0", false)]
    public void An_existing_runtime_cannot_mask_a_failed_vc_upgrade(int exitCode, string? registered, bool success)
        => Assert.AreEqual(success, PaneRuntimePolicy.CompletedSuccessfully(exitCode,
            PaneRuntimePolicy.VisualCppAlreadyInstalled, registered, new Version(14, 44, 35112, 0)));

    [TestMethod]
    public void Webview_already_installed_is_accepted_only_with_a_compatible_registered_runtime()
    {
        Assert.IsTrue(PaneRuntimePolicy.CompletedSuccessfully(PaneRuntimePolicy.WebView2AlreadyInstalled,
            PaneRuntimePolicy.WebView2AlreadyInstalled, "150.0.1.2", PaneRuntimePolicy.MinimumWebView2));
        Assert.IsFalse(PaneRuntimePolicy.CompletedSuccessfully(PaneRuntimePolicy.WebView2AlreadyInstalled,
            PaneRuntimePolicy.WebView2AlreadyInstalled, "90.0.818.66", PaneRuntimePolicy.MinimumWebView2));
    }

    [DataTestMethod]
    [DataRow("159.0.4402.55", true)]
    [DataRow("131.0.2903.40", true)]
    [DataRow("131.0.2903.39", false)]
    [DataRow("90.0.818.66", false)]
    [DataRow(null, false)]
    [DataRow("not-a-version", false)]
    public void Webview_already_installed_for_system_requires_a_compatible_registered_runtime(string? installed, bool success)
        => Assert.AreEqual(success, PaneRuntimePolicy.CompletedSuccessfully(
            PaneRuntimePolicy.WebView2AlreadyInstalledForSystem, PaneRuntimePolicy.WebView2AlreadyInstalled,
            installed, PaneRuntimePolicy.MinimumWebView2));

    [TestMethod]
    public void System_installed_webview_result_triggers_fallback_detection_but_is_not_a_vc_success_code()
    {
        Assert.IsTrue(PaneRuntimePolicy.IsAlreadyInstalledResult(
            PaneRuntimePolicy.WebView2AlreadyInstalledForSystem, PaneRuntimePolicy.WebView2AlreadyInstalled));
        Assert.IsFalse(PaneRuntimePolicy.CompletedSuccessfully(PaneRuntimePolicy.WebView2AlreadyInstalledForSystem,
            PaneRuntimePolicy.VisualCppAlreadyInstalled, "14.52.37025.0", PaneRuntimePolicy.MinimumVisualCpp));
        Assert.IsFalse(PaneRuntimePolicy.CompletedSuccessfully(unchecked((int)0x80070005),
            PaneRuntimePolicy.WebView2AlreadyInstalled, "159.0.4402.55", PaneRuntimePolicy.MinimumWebView2));
        Assert.IsFalse(PaneRuntimePolicy.CompletedSuccessfully(1603,
            PaneRuntimePolicy.WebView2AlreadyInstalled, "159.0.4402.55", PaneRuntimePolicy.MinimumWebView2));
        Assert.IsFalse(PaneRuntimePolicy.RequiresRestart(PaneRuntimePolicy.WebView2AlreadyInstalledForSystem));
    }

    [DataTestMethod]
    [DataRow(3010, true)]
    [DataRow(1641, true)]
    [DataRow(0, false)]
    [DataRow(1603, false)]
    public void Restart_results_are_distinct_from_ready_to_launch_and_failure(int exitCode, bool restart)
        => Assert.AreEqual(restart, PaneRuntimePolicy.RequiresRestart(exitCode));
}
