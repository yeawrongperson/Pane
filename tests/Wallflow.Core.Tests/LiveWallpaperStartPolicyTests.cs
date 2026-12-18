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
}
