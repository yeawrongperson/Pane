using System;
using System.Drawing;
using System.Drawing.Drawing2D;

// Shared by the runtime window and the installer's pre-rendered animation.
// All geometry is in logical pixels; the installer exports at twice this size.
internal static class PaneProgressRenderer
{
    internal const int Width = 564, Height = 54, FrameCount = 64, ExportScale = 2;

    internal static void Draw(Graphics g, float phase, float progress, bool busy)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var track = new RectangleF(1, 8, Width - 2, 36);
        using (var shape = Rounded(track, 8))
        {
            using (var empty = new SolidBrush(Color.FromArgb(35, 43, 55))) g.FillPath(empty, shape);
            var state = g.Save();
            g.SetClip(shape, CombineMode.Intersect);
            if (!busy) g.SetClip(new RectangleF(0, 0, Width * Math.Max(0, Math.Min(1, progress)), Height), CombineMode.Intersect);
            using (var gradient = new LinearGradientBrush(track, Color.FromArgb(84, 54, 144), Color.FromArgb(57, 169, 184), 0f))
            {
                gradient.InterpolationColors = new ColorBlend {
                    Colors = new[] { Color.FromArgb(84, 54, 144), Color.FromArgb(43, 111, 165), Color.FromArgb(57, 169, 184) },
                    Positions = new[] { 0f, .5f, 1f }
                };
                g.FillRectangle(gradient, track);
            }
            // Wide translucent ribbons create continuous motion underneath the glows.
            for (var ribbon = 0; ribbon < 3; ribbon++)
            {
                var angle = phase + ribbon * 2.094f;
                using (var wave = new GraphicsPath())
                {
                    wave.AddBezier(-30, 26 + (float)Math.Sin(angle) * 11,
                        150, 26 + (float)Math.Sin(angle + 1.6) * 22,
                        380, 26 + (float)Math.Sin(angle + 3.2) * 22,
                        Width + 30, 26 + (float)Math.Sin(angle + 4.8) * 11);
                    for (var layer = 4; layer >= 1; layer--)
                        using (var glow = new Pen(Color.FromArgb(9, 163, 223, 244), layer * 5))
                            g.DrawPath(glow, wave);
                }
            }
            // Round, feathered glows follow closed orbits, making the loop seamless.
            for (var i = 0; i < 38; i++)
            {
                var seed = i * 2.399963f;
                var x = 10 + (i * 137 % 541) + (float)Math.Sin(phase + seed) * 19;
                var y = 12 + (i * 11 % 28) + (float)Math.Sin(phase * 2 + seed) * 5;
                var radius = 2.3f + (i % 5) * .65f;
                var alpha = 65 + (int)(28 * Math.Sin(phase + seed));
                // A faint broad trail follows the same continuous flow.
                SoftGlow(g, x - 5, y, radius * 1.7f, alpha / 4);
                SoftGlow(g, x, y, radius, alpha);
            }
            using (var shade = new LinearGradientBrush(track, Color.FromArgb(0, 12, 20, 38), Color.FromArgb(60, 12, 20, 38), 90f))
                g.FillRectangle(shade, track);
            g.Restore(state);
            using (var border = new Pen(Color.FromArgb(108, 127, 151), .8f)) g.DrawPath(border, shape);
        }
    }

    private static void SoftGlow(Graphics g, float x, float y, float radius, int alpha)
    {
        using (var circle = new GraphicsPath())
        {
            circle.AddEllipse(x - radius, y - radius, radius * 2, radius * 2);
            using (var glow = new PathGradientBrush(circle))
            {
                glow.CenterColor = Color.FromArgb(alpha, 208, 240, 255);
                glow.SurroundColors = new[] { Color.FromArgb(0, 208, 240, 255) };
                glow.Blend = new Blend {
                    Factors = new[] { 0f, .04f, .3f, 1f },
                    Positions = new[] { 0f, .35f, .7f, 1f }
                };
                g.FillPath(glow, circle);
            }
        }
    }

    private static GraphicsPath Rounded(RectangleF rect, float radius)
    {
        var path = new GraphicsPath(); var d = radius * 2;
        path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure(); return path;
    }
}
