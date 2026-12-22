#nullable enable
using System;
using System.Diagnostics;
using System.Threading;

namespace Wallflow;

// Shared with the setup helper. This asks Pane to save and exit; it never kills it.
internal sealed class PaneUpdateShutdown : IDisposable
{
    private static string EventName => PaneRemoval.InstanceMutexName + ".ExitForUpdate";
    private readonly EventWaitHandle _request;
    private readonly RegisteredWaitHandle _registration;

    internal PaneUpdateShutdown(Action requestExit, string? eventName = null)
    {
        _request = new EventWaitHandle(false, EventResetMode.AutoReset, eventName ?? EventName);
        _registration = ThreadPool.RegisterWaitForSingleObject(_request, (_, timedOut) =>
        {
            if (!timedOut) requestExit();
        }, null, Timeout.Infinite, false);
    }

    // 2 means the running version predates automatic setup shutdown.
    internal static int RequestAndWait(Func<bool>? isRunning = null, string? eventName = null, TimeSpan? timeout = null)
    {
        isRunning ??= PaneRemoval.IsRunning;
        if (!isRunning()) return 0;
        EventWaitHandle request;
        try { request = EventWaitHandle.OpenExisting(eventName ?? EventName); }
        catch (WaitHandleCannotBeOpenedException) { return 2; }
        using (request) request.Set();
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < (timeout ?? TimeSpan.FromSeconds(30)))
        {
            if (!isRunning()) return 0;
            Thread.Sleep(100);
        }
        return 1;
    }

    public void Dispose()
    {
        _registration.Unregister(null);
        _request.Dispose();
    }
}
