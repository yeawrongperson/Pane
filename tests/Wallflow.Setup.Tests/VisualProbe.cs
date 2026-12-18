using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;

internal static class PaneSetupVisualProbe
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            System.Windows.Forms.Application.EnableVisualStyles();
            using var form = new PaneSetupProgressForm(preview: true);
            form.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
            form.Location = new Point(-20000, -20000);
            form.CreateControl();
            form.Show();
            System.Windows.Forms.Application.DoEvents();
            form.SetStatus("Installing or updating WebView2...");
            typeof(PaneSetupProgressForm).GetField("frame", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(form, 24);
            using var bitmap = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
            bitmap.Save(args[0], ImageFormat.Png);
            File.WriteAllText(args[0] + ".result.txt", "PASS: runtime preparation form constructed, status updated and rendered without network access or installation.");
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(args[0] + ".result.txt", error.ToString());
            return 1;
        }
    }
}
