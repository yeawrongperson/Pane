#nullable enable
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class PaneSetupProgressForm : Form
{
    private readonly Timer animation;
    private readonly Label stage;
    private int frame;
    private readonly bool animate = SystemInformation.UIEffectsEnabled;

    internal PaneSetupProgressForm(bool preview = false)
    {
        Text = preview ? "Pane Runtime Setup | Design preview" : "Pane Runtime Setup";
        ClientSize = new Size(620, 246);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10);
        BackColor = Color.FromArgb(32, 36, 45);
        ForeColor = Color.FromArgb(243, 245, 250);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false; MinimizeBox = false; ControlBox = preview;
        ShowIcon = false; DoubleBuffered = true;
        AddText("PANE", 32, 22, 500, 22, 10, Color.FromArgb(157, 170, 255));
        AddText("Getting things ready.", 28, 55, 560, 46, 23, ForeColor);
        stage = AddText("Checking Microsoft runtimes...", 32, 115, 550, 34, 11, Color.FromArgb(202, 213, 230));
        AddText(preview ? "Design preview. No components are being installed." :
            "Microsoft may request administrator permission.", 32, 204, 550, 25, 9, Color.FromArgb(156, 170, 193));
        AccessibleName = "Pane runtime preparation";
        animation = new Timer { Interval = 63 };
        animation.Tick += (_, _) => { frame = (frame + 1) % PaneProgressRenderer.FrameCount; Invalidate(); };
        if (animate) animation.Start();
    }

    private Label AddText(string value, int x, int y, int width, int height, float size, Color color)
    {
        var label = new Label { Text = value, Left = x, Top = y, Width = width, Height = height,
            Font = new Font("Segoe UI", size), ForeColor = color, BackColor = Color.Transparent, AutoSize = false };
        Controls.Add(label); return label;
    }

    internal void SetStatus(string text)
    {
        stage.Text = text; stage.AccessibleName = text;
    }

    protected override void OnHandleCreated(EventArgs args)
    {
        base.OnHandleCreated(args);
        var dark = 1;
        DwmSetWindowAttribute(Handle, 20, ref dark, 4);
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    protected override void OnPaint(PaintEventArgs args)
    {
        base.OnPaint(args);
        var g = args.Graphics;
        var state = g.Save();
        g.ScaleTransform(ClientSize.Width / 620f, ClientSize.Height / 246f);
        g.TranslateTransform(32, 152);
        g.ScaleTransform(556f / PaneProgressRenderer.Width, 1);
        // Runtime preparation has flowing light, without a fabricated percentage.
        var phase = animate ? (float)(frame * Math.PI * 2 / PaneProgressRenderer.FrameCount) : 0;
        PaneProgressRenderer.Draw(g, phase, 1, true);
        g.Restore(state);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) animation.Dispose();
        base.Dispose(disposing);
    }
}

