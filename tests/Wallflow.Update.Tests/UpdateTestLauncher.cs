using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class UpdateTestLauncher
{
    [STAThread]
    private static int Main()
    {
        Application.EnableVisualStyles();
        try
        {
            var folder = AppDomain.CurrentDomain.BaseDirectory;
            if (!File.Exists(Path.Combine(folder, "Pane-local-update-test.json")) ||
                !File.Exists(Path.Combine(folder, "Pane-0.4.19-preview-win-x64-Setup.exe")))
                throw new IOException("Extract the complete update test kit before starting this test.");
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{8D06FCBA-5ACB-46B1-B76E-B84C2911559A}_is1");
            var location = key == null ? null : key.GetValue("InstallLocation") as string;
            if (string.IsNullOrWhiteSpace(location))
                throw new IOException("Install Pane-0.4.18-updater-test-win-x64-Setup.exe from this kit first. It can update the earlier 0.4.16 test build while keeping saved data.");
            var pane = Path.Combine(location, "Pane.exe");
            if (!File.Exists(pane) || FileVersionInfo.GetVersionInfo(pane).ProductVersion != "0.4.18-updater-test")
                throw new IOException("The installed copy is not the corrected 0.4.18 updater test build. Install it from this kit over the earlier 0.4.16 test build. If it already shows 0.4.19-preview, the update has completed.");
            using var current = Process.GetCurrentProcess();
            foreach (var process in Process.GetProcessesByName("Pane"))
                using (process)
                    if (process.SessionId == current.SessionId)
                        throw new IOException("Exit Pane from its notification-area menu, then open Start Pane Update Test.exe again.");
            Process.Start(new ProcessStartInfo(pane, "--update-test-folder \"" + folder.TrimEnd('\\') + "\\.\"")
                { UseShellExecute = true, WorkingDirectory = location });
            return 0;
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, "Pane local update test", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 1;
        }
    }
}
