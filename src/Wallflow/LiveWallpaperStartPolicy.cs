using System.Runtime.InteropServices;

namespace Wallflow;

internal static class LiveWallpaperStartPolicy
{
    internal static bool ShouldRetry(Exception error, int attempt)
    {
        if (attempt >= 2) return false;
        // These can occur while WebView2 finishes tearing down its last controller.
        // Unrelated COM, page, WebGL, permission and package failures still propagate.
        for (Exception? cause = error; cause is not null; cause = cause.InnerException)
            if (cause is COMException && (uint)cause.HResult is 0x80070490 or 0x8007139F) return true;
        return false;
    }
}
