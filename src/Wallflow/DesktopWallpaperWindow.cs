using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace Wallflow;

internal sealed class DesktopWallpaperWindow : Forms.NativeWindow, IDisposable
{
    private const int Child = 0x40000000;
    private const int ClipSiblings = 0x04000000;
    private const int ClipChildren = 0x02000000;
    private const int Layered = 0x00080000;
    private const int NoActivate = 0x08000000;
    private const int Transparent = 0x20;
    private const uint ShellCreateWallpaperLayer = 0x052C;
    private readonly DesktopLayer _layer;

    public DesktopWallpaperWindow(DesktopLayer layer)
    {
        _layer = layer;
        CreateHandle(new Forms.CreateParams
        {
            Caption = "Pane live wallpaper",
            Parent = layer.Parent,
            Width = 1,
            Height = 1,
            Style = Child | ClipSiblings | ClipChildren,
            ExStyle = NoActivate | Transparent | (layer.Raised ? Layered : 0)
        });
        if (layer.Raised && !SetLayeredWindowAttributes(Handle, 0, 255, 2))
        {
            var error = Marshal.GetLastWin32Error();
            Dispose();
            throw new Win32Exception(error, "Pane couldn't create a window below the desktop icons.");
        }
    }

    public bool IsAttached => Handle != 0 && IsWindow(_layer.Parent) && GetParent(Handle) == _layer.Parent;

    public void Place(Rectangle bounds)
    {
        var origin = new Point(bounds.Left, bounds.Top);
        if (!ScreenToClient(_layer.Parent, ref origin) ||
            !SetWindowPos(Handle, _layer.Icons, origin.X, origin.Y, bounds.Width, bounds.Height, 0x0010))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Pane couldn't position the live wallpaper.");
    }

    public void Show() => ShowWindow(Handle, 4); // SW_SHOWNOACTIVATE

    public void Dispose()
    {
        if (Handle != 0) DestroyHandle();
    }

    protected override void WndProc(ref Forms.Message message)
    {
        if (message.Msg == 0x0084) { message.Result = -1; return; } // WM_NCHITTEST / HTTRANSPARENT
        if (message.Msg == 0x0021) { message.Result = 3; return; } // WM_MOUSEACTIVATE / MA_NOACTIVATE
        base.WndProc(ref message);
    }

    internal readonly record struct DesktopLayer(nint Parent, nint Icons)
    {
        public bool Raised => Icons != 0;
    }

    public static DesktopLayer FindLayer()
    {
        var progman = FindWindow("Progman", null);
        if (progman == 0) throw new InvalidOperationException("Windows Explorer's desktop is unavailable.");
        if (TryFindLayer(progman) is { } existing) return existing;

        // Ask Explorer to finish creating its background window on the raised desktop.
        SendMessageTimeout(progman, ShellCreateWallpaperLayer, 0xD, 1, 2, 1000, out _);
        if (TryFindLayer(progman) is { } initialized) return initialized;

        SendMessageTimeout(progman, ShellCreateWallpaperLayer, 0xD, 0, 2, 500, out _);
        return TryFindLayer(progman) ??
            throw new InvalidOperationException("Pane couldn't find the Windows wallpaper layer. Try again after Explorer starts.");
    }

    private static DesktopLayer? TryFindLayer(nint progman)
    {
        var icons = FindWindowEx(progman, 0, "SHELLDLL_DefView", null);
        if ((GetWindowLongPtr(progman, -20).ToInt64() & 0x00200000) != 0)
            return icons != 0 && FindWindowEx(progman, 0, "WorkerW", null) != 0 ? new(progman, icons) : null;

        nint worker = 0;
        EnumWindows((window, _) =>
        {
            if (FindWindowEx(window, 0, "SHELLDLL_DefView", null) == 0) return true;
            worker = FindWindowEx(0, window, "WorkerW", null);
            return false;
        }, 0);
        return worker != 0 && FindWindowEx(worker, 0, "SHELLDLL_DefView", null) == 0 ? new(worker, 0) : null;
    }

    public static bool IsDesktopForeground(nint foreground)
        => foreground == 0 || foreground == GetShellWindow()
            || FindWindowEx(foreground, 0, "SHELLDLL_DefView", null) != 0;

    public static Rectangle? FullScreenCandidate(nint foreground)
    {
        if (IsDesktopForeground(foreground) || IsIconic(foreground)) return null;
        if (DwmGetWindowAttribute(foreground, 9, out var frame, Marshal.SizeOf<NativeRect>()) != 0 &&
            !GetWindowRect(foreground, out frame)) return null;
        return Rectangle.FromLTRB(frame.Left, frame.Top, frame.Right, frame.Bottom);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }
    private delegate bool EnumWindowCallback(nint window, nint data);

    [DllImport("user32", CharSet = CharSet.Unicode)]
    private static extern nint FindWindow(string className, string? name);
    [DllImport("user32", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowEx(nint parent, nint after, string className, string? name);
    [DllImport("user32")]
    private static extern bool EnumWindows(EnumWindowCallback callback, nint data);
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint window, int index);
    [DllImport("user32")]
    private static extern nint SendMessageTimeout(nint window, uint message, nuint wParam, nint lParam, uint flags, uint timeout, out nuint result);
    [DllImport("user32", SetLastError = true)]
    private static extern bool SetLayeredWindowAttributes(nint window, uint color, byte alpha, uint flags);
    [DllImport("user32", SetLastError = true)]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32", SetLastError = true)]
    private static extern bool ScreenToClient(nint window, ref Point point);
    [DllImport("user32")]
    private static extern bool IsWindow(nint window);
    [DllImport("user32")]
    private static extern nint GetParent(nint window);
    [DllImport("user32")]
    private static extern bool IsIconic(nint window);
    [DllImport("user32")]
    private static extern nint GetShellWindow();
    [DllImport("user32")]
    private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32")]
    internal static extern nint GetForegroundWindow();
    [DllImport("user32")]
    private static extern bool GetWindowRect(nint window, out NativeRect rectangle);
    [DllImport("dwmapi")]
    private static extern int DwmGetWindowAttribute(nint window, uint attribute, out NativeRect value, int size);
}
