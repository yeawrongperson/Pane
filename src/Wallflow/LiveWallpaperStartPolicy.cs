using System.Runtime.InteropServices;

namespace Wallflow;

internal static class LiveWallpaperStartPolicy
{
    internal static bool ShouldRetry(Exception error, int attempt)
    {
        if (attempt >= 2) return false;
        return IsTransientFailure(error);
    }

    internal static bool IsTransientFailure(Exception error)
    {
        // These can occur while WebView2 finishes tearing down its last controller.
        // Unrelated COM, page, WebGL, permission and package failures still propagate.
        for (Exception? cause = error; cause is not null; cause = cause.InnerException)
            if (cause is COMException && (uint)cause.HResult is 0x80070490 or 0x8007139F) return true;
        return false;
    }

    internal static async Task RetrySavedAsync(Func<Task> start, Func<bool> stillCurrent,
        CancellationToken token, Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        delay ??= Task.Delay;
        var delays = new[] { 2, 5, 10 };
        for (var attempt = 0; attempt < delays.Length; attempt++)
        {
            if (!stillCurrent()) return;
            await delay(TimeSpan.FromSeconds(delays[attempt]), token);
            token.ThrowIfCancellationRequested();
            if (!stillCurrent()) return;
            try { await start(); return; }
            catch (Exception error) when (IsTransientFailure(error) && attempt + 1 < delays.Length) { }
        }
    }
}
