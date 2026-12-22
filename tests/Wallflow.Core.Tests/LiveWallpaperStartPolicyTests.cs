using System.Runtime.InteropServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wallflow;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class LiveWallpaperStartPolicyTests
{
    [DataTestMethod]
    [DataRow(unchecked((int)0x80070490))]
    [DataRow(unchecked((int)0x8007139F))]
    public void Known_transition_errors_allow_bounded_recovery_including_wrapped_com_errors(int code)
    {
        var error = new InvalidOperationException("Controller unavailable", new COMException("Transition", code));
        Assert.IsTrue(LiveWallpaperStartPolicy.ShouldRetry(error, 0));
        Assert.IsTrue(LiveWallpaperStartPolicy.ShouldRetry(error, 1));
        Assert.IsFalse(LiveWallpaperStartPolicy.ShouldRetry(error, 2));
    }

    [TestMethod]
    public void Page_failures_and_unrelated_com_errors_are_not_retried()
    {
        Assert.IsFalse(LiveWallpaperStartPolicy.ShouldRetry(new InvalidOperationException("WebGL failed"), 0));
        Assert.IsFalse(LiveWallpaperStartPolicy.ShouldRetry(new COMException("Access denied", unchecked((int)0x80070005)), 0));
        Assert.IsFalse(LiveWallpaperStartPolicy.ShouldRetry(new OperationCanceledException(), 0));
    }

    [TestMethod]
    public async Task Saved_scene_retries_late_state_failures_until_the_renderer_is_ready()
    {
        var attempts = 0;
        var delays = new List<TimeSpan>();
        await LiveWallpaperStartPolicy.RetrySavedAsync(() =>
        {
            attempts++;
            if (attempts < 3) throw new COMException("Not ready", unchecked((int)0x8007139F));
            return Task.CompletedTask;
        }, () => true, default, (duration, _) => { delays.Add(duration); return Task.CompletedTask; });
        Assert.AreEqual(3, attempts);
        CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10) }, delays);
    }

    [TestMethod]
    public async Task Changing_the_saved_assignment_while_waiting_prevents_an_outdated_restart()
    {
        var current = true;
        var attempts = 0;
        await LiveWallpaperStartPolicy.RetrySavedAsync(() => { attempts++; return Task.CompletedTask; },
            () => current, default, (_, _) => { current = false; return Task.CompletedTask; });
        Assert.AreEqual(0, attempts);
    }

    [TestMethod]
    public async Task Saved_scene_reports_permanent_or_exhausted_failures_and_honors_shutdown()
    {
        var attempts = 0;
        await Assert.ThrowsExactlyAsync<COMException>(() => LiveWallpaperStartPolicy.RetrySavedAsync(() =>
        {
            attempts++; throw new COMException("Not ready", unchecked((int)0x8007139F));
        }, () => true, default, (_, _) => Task.CompletedTask));
        Assert.AreEqual(3, attempts);
        attempts = 0;
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => LiveWallpaperStartPolicy.RetrySavedAsync(() =>
        {
            attempts++; throw new InvalidOperationException("WebGL unavailable");
        }, () => true, default, (_, _) => Task.CompletedTask));
        Assert.AreEqual(1, attempts);
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => LiveWallpaperStartPolicy.RetrySavedAsync(
            () => Task.CompletedTask, () => true, cancellation.Token));
    }
}
