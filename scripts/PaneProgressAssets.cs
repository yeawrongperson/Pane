using System;
using System.Drawing;
using System.Drawing.Imaging;

internal static class PaneProgressAssets
{
    private static int Main(string[] args)
    {
        var width = PaneProgressRenderer.Width * PaneProgressRenderer.ExportScale;
        var height = PaneProgressRenderer.Height * PaneProgressRenderer.ExportScale;
        using (var sheet = new Bitmap(width, height * (PaneProgressRenderer.FrameCount + 1), PixelFormat.Format24bppRgb))
        using (var graphics = Graphics.FromImage(sheet))
        {
            graphics.Clear(Color.FromArgb(32, 36, 45));
            for (var frame = 0; frame <= PaneProgressRenderer.FrameCount; frame++)
            {
                var state = graphics.Save();
                graphics.TranslateTransform(0, frame * height);
                graphics.ScaleTransform(PaneProgressRenderer.ExportScale, PaneProgressRenderer.ExportScale);
                PaneProgressRenderer.Draw(graphics, (float)(frame * Math.PI * 2 / PaneProgressRenderer.FrameCount),
                    frame == PaneProgressRenderer.FrameCount ? 0 : 1, false);
                graphics.Restore(state);
            }
            sheet.Save(args[0], ImageFormat.Bmp);
        }
        return 0;
    }
}
