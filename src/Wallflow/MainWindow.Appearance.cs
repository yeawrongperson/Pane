using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using WinRT.Interop;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Wallflow;

public sealed partial class MainWindow
{
    private WindowTopEdgePainter? _topEdgePainter;

    private void InitializeWindowFrameAppearance()
    {
        var handle = WindowNative.GetWindowHandle(this);
        var background = ((SolidColorBrush)Application.Current.Resources["BackgroundBrush"]).Color;
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            // Windows 11 exposes the native frame color directly as a COLORREF.
            var borderColor = (uint)(background.R | background.G << 8 | background.B << 16);
            _ = DwmSetWindowAttribute(handle, 34 /* DWMWA_BORDER_COLOR */, ref borderColor, sizeof(uint));
            return;
        }

        // WinUI leaves one physical client pixel above its content island on Windows 10.
        // Paint only that gap; leave the native resize frame and hit testing intact.
        _topEdgePainter = new WindowTopEdgePainter(handle,
            Drawing.Color.FromArgb(background.R, background.G, background.B), () => _appWindow.ClientSize.Width);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, uint attribute, ref uint value, int size);

    private sealed class WindowTopEdgePainter : Forms.NativeWindow, IDisposable
    {
        private const int WmPaint = 0x000F;
        private const int WmSize = 0x0005;
        private const int WmActivate = 0x0006;
        private const int WmNcPaint = 0x0085;
        private readonly Drawing.SolidBrush _background;
        private readonly Func<int> _clientWidth;

        public WindowTopEdgePainter(nint handle, Drawing.Color background, Func<int> clientWidth)
        {
            _background = new Drawing.SolidBrush(background);
            _clientWidth = clientWidth;
            AssignHandle(handle);
        }

        protected override void WndProc(ref Forms.Message message)
        {
            base.WndProc(ref message);
            if (message.Msg is not (WmPaint or WmSize or WmActivate or WmNcPaint) || Handle == 0) return;
            var width = _clientWidth();
            if (width <= 0) return;
            using var graphics = Drawing.Graphics.FromHwnd(Handle);
            graphics.PageUnit = Drawing.GraphicsUnit.Pixel;
            graphics.FillRectangle(_background, 0, 0, width, 1);
        }

        public void Dispose()
        {
            ReleaseHandle();
            _background.Dispose();
        }
    }
}
