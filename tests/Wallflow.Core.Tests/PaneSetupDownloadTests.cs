using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class PaneSetupDownloadTests
{
    private static readonly string[] Urls = ["https://aka.ms/primary", "https://aka.ms/fallback"];

    [TestMethod]
    public void A_successful_download_does_not_repeat_or_use_fallback()
    {
        var calls = new List<string>();
        PaneSetupDownload.Download("VC", "output", Urls, (uri, path) => calls.Add(uri.AbsolutePath), _ => { });
        CollectionAssert.AreEqual(new[] { "/primary" }, calls);
    }

    [TestMethod]
    public void A_transient_connection_failure_can_recover_on_retry()
    {
        var calls = 0;
        PaneSetupDownload.Download("VC", "output", Urls, (_, _) =>
        {
            if (++calls == 1) throw new WebException("connection interrupted", WebExceptionStatus.ConnectionClosed);
        }, _ => { });
        Assert.AreEqual(2, calls);
    }

    [TestMethod]
    public void A_failed_primary_endpoint_uses_the_official_fallback()
    {
        var calls = new List<string>();
        PaneSetupDownload.Download("VC", "output", Urls, (uri, _) =>
        {
            calls.Add(uri.AbsolutePath);
            if (uri.AbsolutePath == "/primary") throw new WebException("endpoint unavailable", WebExceptionStatus.ProtocolError);
        }, _ => { });
        CollectionAssert.AreEqual(new[] { "/primary", "/fallback" }, calls);
    }

    [TestMethod]
    public void Exhausted_downloads_fail_and_preserve_the_network_cause_in_the_log()
    {
        var calls = 0;
        var log = new List<string>();
        var cause = new WebException("TLS handshake failed", new IOException("certificate failure"), WebExceptionStatus.TrustFailure, null);
        var error = Assert.ThrowsException<InvalidOperationException>(() =>
            PaneSetupDownload.Download("Visual C++ x64", "output", Urls, (_, _) => { calls++; throw cause; }, log.Add));
        Assert.AreEqual(4, calls);
        Assert.AreSame(cause, error.InnerException);
        StringAssert.Contains(error.Message, "TrustFailure");
        Assert.IsTrue(log.Any(line => line.Contains("certificate failure")));
    }

    [TestMethod]
    public void A_local_write_failure_is_not_misreported_as_a_network_error()
        => Assert.ThrowsException<UnauthorizedAccessException>(() => PaneSetupDownload.Download(
            "VC", "output", Urls, (_, _) => throw new UnauthorizedAccessException(), _ => { }));
}
