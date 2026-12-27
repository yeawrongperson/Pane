using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wallflow.Core;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class ImageMemoryBudgetTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    [TestMethod]
    public async Task Renders_share_one_limit_and_the_desktop_goes_first()
    {
        var budget = new ImageMemoryBudget(100);
        var first = budget.Reserve(80, preview: true, default);
        var desktop = Task.Run(() => budget.Reserve(60, preview: false, default));
        await Task.Delay(100);
        // This preview would fit now, but it would push the waiting desktop render further back.
        var preview = Task.Run(() => budget.Reserve(20, preview: true, default));
        await Task.Delay(150);
        Assert.IsFalse(desktop.IsCompleted);
        Assert.IsFalse(preview.IsCompleted);
        Assert.AreEqual(80, budget.Used);

        first.Dispose();
        first.Dispose();
        using var a = await desktop.WaitAsync(Limit);
        using var b = await preview.WaitAsync(Limit);
        Assert.AreEqual(80, budget.Used);
    }

    [TestMethod]
    public async Task A_cancelled_wait_ends_and_leaves_nothing_reserved()
    {
        var budget = new ImageMemoryBudget(100);
        using var cancellation = new CancellationTokenSource();
        var first = budget.Reserve(100, preview: true, default);
        var waiting = Task.Run(() => budget.Reserve(10, preview: false, cancellation.Token));
        cancellation.CancelAfter(50);
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => waiting.WaitAsync(Limit));
        first.Dispose();
        Assert.AreEqual(0, budget.Used);
        using var preview = await Task.Run(() => budget.Reserve(10, preview: true, default)).WaitAsync(Limit);
    }
}
