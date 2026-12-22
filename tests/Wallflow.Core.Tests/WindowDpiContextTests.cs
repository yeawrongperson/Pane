using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wallflow;

namespace Wallflow.Core.Tests;

[STATestClass]
public sealed class WindowDpiContextTests
{
    [DataTestMethod]
    [DataRow(-1, -4)]
    [DataRow(-4, -1)]
    public void Request_matches_host_and_restores_caller_before_async_completion(int callerContext, int hostContext)
    {
        using var host = new TestWindow(new nint(hostContext));
        var original = SetThreadDpiAwarenessContext(new nint(callerContext));
        Assert.AreNotEqual(nint.Zero, original);
        try
        {
            var completion = new TaskCompletionSource<int>();
            var request = WindowDpiContext.Invoke(host.Handle, () =>
            {
                AssertContext(GetWindowDpiAwarenessContext(host.Handle));
                return completion.Task;
            });
            Assert.AreSame(completion.Task, request);
            Assert.IsFalse(request.IsCompleted);
            AssertContext(new nint(callerContext));
            completion.SetResult(42);
            Assert.AreEqual(42, request.GetAwaiter().GetResult());
            AssertContext(new nint(callerContext));
        }
        finally { SetThreadDpiAwarenessContext(original); }
    }

    [TestMethod]
    public void Synchronous_request_failure_restores_callers_context()
    {
        using var host = new TestWindow(new nint(-4));
        var original = SetThreadDpiAwarenessContext(new nint(-1));
        Assert.AreNotEqual(nint.Zero, original);
        try
        {
            var expected = new InvalidOperationException("Controller request failed");
            var actual = Assert.ThrowsExactly<InvalidOperationException>(() =>
                WindowDpiContext.Invoke<Task<int>>(host.Handle, () =>
                {
                    AssertContext(GetWindowDpiAwarenessContext(host.Handle));
                    throw expected;
                }));
            Assert.AreSame(expected, actual);
            AssertContext(new nint(-1));
        }
        finally { SetThreadDpiAwarenessContext(original); }
    }

    [TestMethod]
    public void Invalid_host_does_not_start_a_request_or_change_thread_context()
    {
        var before = GetThreadDpiAwarenessContext();
        var called = false;
        var error = Assert.ThrowsExactly<Win32Exception>(() => WindowDpiContext.Invoke(nint.Zero, () => called = true));
        Assert.AreEqual(1400, error.NativeErrorCode);
        Assert.IsFalse(called);
        AssertContext(before);
    }

    private static void AssertContext(nint expected)
        => Assert.IsTrue(AreDpiAwarenessContextsEqual(expected, GetThreadDpiAwarenessContext()));

    private sealed class TestWindow : IDisposable
    {
        internal nint Handle { get; }

        internal TestWindow(nint context)
        {
            var previous = SetThreadDpiAwarenessContext(context);
            Assert.AreNotEqual(nint.Zero, previous);
            try { Handle = CreateWindowEx(0, "STATIC", "Pane DPI test", 0, 0, 0, 1, 1, 0, 0, 0, 0); }
            finally { SetThreadDpiAwarenessContext(previous); }
            Assert.AreNotEqual(nint.Zero, Handle);
            Assert.IsTrue(AreDpiAwarenessContextsEqual(context, GetWindowDpiAwarenessContext(Handle)));
        }

        public void Dispose() => DestroyWindow(Handle);
    }

    [DllImport("user32")] private static extern nint GetThreadDpiAwarenessContext();
    [DllImport("user32")] private static extern nint GetWindowDpiAwarenessContext(nint window);
    [DllImport("user32")] private static extern nint SetThreadDpiAwarenessContext(nint context);
    [DllImport("user32")] private static extern bool AreDpiAwarenessContextsEqual(nint first, nint second);
    [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "CreateWindowExW")]
    private static extern nint CreateWindowEx(uint extendedStyle, string className, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);
    [DllImport("user32")] private static extern bool DestroyWindow(nint window);
}
