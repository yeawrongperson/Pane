using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Wallflow;

internal static class WindowDpiContext
{
    internal static T Invoke<T>(nint window, Func<T> start)
    {
        var context = GetWindowDpiAwarenessContext(window);
        if (context == 0) throw new Win32Exception(1400, "The wallpaper host window is no longer available.");
        var previous = SetThreadDpiAwarenessContext(context);
        if (previous == 0) throw new Win32Exception(Marshal.GetLastWin32Error(), "Pane couldn't match the wallpaper window's DPI context.");
        try { return start(); }
        // Async operations must be started here and awaited by the caller. Never
        // leave a thread-local DPI override active across an await or UI dispatch.
        finally { SetThreadDpiAwarenessContext(previous); }
    }

    [DllImport("user32")]
    private static extern nint GetWindowDpiAwarenessContext(nint window);

    [DllImport("user32", SetLastError = true)]
    private static extern nint SetThreadDpiAwarenessContext(nint context);
}
