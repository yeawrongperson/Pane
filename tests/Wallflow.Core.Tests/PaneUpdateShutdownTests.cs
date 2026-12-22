using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wallflow;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class PaneUpdateShutdownTests
{
    [TestMethod]
    public void Setup_requests_an_exit_and_waits_for_the_application_to_finish()
    {
        var name = @"Local\Pane.UpdateShutdown.Tests." + Guid.NewGuid().ToString("N");
        var running = 1;
        using var listener = new PaneUpdateShutdown(() => Interlocked.Exchange(ref running, 0), name);
        Assert.AreEqual(0, PaneUpdateShutdown.RequestAndWait(() => Volatile.Read(ref running) != 0, name, TimeSpan.FromSeconds(2)));
        Assert.AreEqual(0, running);
    }

    [TestMethod]
    public void A_failed_save_leaves_the_application_running_and_stops_setup()
    {
        var name = @"Local\Pane.UpdateShutdown.Tests." + Guid.NewGuid().ToString("N");
        var requested = 0;
        using var listener = new PaneUpdateShutdown(() => Interlocked.Exchange(ref requested, 1), name);
        Assert.AreEqual(1, PaneUpdateShutdown.RequestAndWait(() => true, name, TimeSpan.FromMilliseconds(300)));
        Assert.AreEqual(1, requested);
    }

    [TestMethod]
    public void Missing_legacy_listener_requires_manual_exit_and_an_exited_app_needs_no_request()
    {
        var name = @"Local\Pane.UpdateShutdown.Tests." + Guid.NewGuid().ToString("N");
        Assert.AreEqual(2, PaneUpdateShutdown.RequestAndWait(() => true, name));
        Assert.AreEqual(0, PaneUpdateShutdown.RequestAndWait(() => false, name));
    }
}
