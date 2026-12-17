#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using System.Windows.Forms;
using Wallflow;

internal static class PaneSetup
{
    private const string VisualCppUrl = "https://aka.ms/vc14/vc_redist.x64.exe";
    private const string WebView2Url = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";
    private const string WebView2StandaloneUrl = "https://go.microsoft.com/fwlink/?linkid=2124701";
    private static readonly string Log = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pane", "setup.log");

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--check")
            return PanePrerequisites.AreInstalled ? 0 : 1;

        if (args.Length == 1 && args[0] == "--check-running")
        {
            try { return PaneRemoval.IsRunning() ? 1 : 0; }
            catch { return 2; }
        }

        if (args.Length == 1 && args[0] == "--remove-data")
        {
            try { PaneRemoval.RemoveUserData(); return 0; }
            catch (Exception error)
            {
                MessageBox.Show(error.Message, "Pane removal", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        var prepareOnly = args.Length == 1 && args[0] == "--prepare";

        Application.EnableVisualStyles();
        var pane = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Pane.exe");
        if (!prepareOnly && !File.Exists(pane))
        {
            MessageBox.Show("Extract the full Pane ZIP and run Pane Setup.exe from the same folder as Pane.exe.", "Pane Setup");
            return 1;
        }
        if (!prepareOnly && MessageBox.Show("Check for Microsoft runtime updates and open Pane?\r\n\r\n" +
            "Setup downloads Microsoft's Visual C++ x64 installer and WebView2 updater. " +
            "Missing or outdated components are installed; newer versions are kept.\r\n\r\n" +
            "An internet connection is required. Temporary downloads are removed afterward.",
            "Pane Setup", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return 0;

        var result = 1;
        using var progress = new Form
        {
            Text = "Pane Setup", ClientSize = new System.Drawing.Size(440, 104),
            FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterScreen,
            ControlBox = false, MaximizeBox = false, MinimizeBox = false
        };
        var status = new Label { Left = 18, Top = 18, Width = 404, Height = 32, Text = "Checking Microsoft runtimes..." };
        progress.Controls.Add(status);
        progress.Controls.Add(new ProgressBar { Left = 18, Top = 62, Width = 404, Height = 18, Style = ProgressBarStyle.Marquee });
        void Report(string text) => progress.BeginInvoke(new Action(() => status.Text = text));
        progress.Shown += async (_, _) =>
        {
            try
            {
                var restart = await Task.Run(() => EnsureRuntimes(Report));
                if (restart)
                {
                    if (!prepareOnly) MessageBox.Show(progress, "Restart Windows to finish setting up the Microsoft runtimes, then run Pane Setup.exe again.", "Pane Setup");
                    result = 3010;
                }
                else
                {
                    if (!PanePrerequisites.AreInstalled)
                        throw new InvalidOperationException("Windows has not registered compatible Microsoft runtimes. Restart Windows and run Pane Setup.exe again.");
                    Record(prepareOnly ? "Prerequisites ready." : "Prerequisites ready. Launching Pane.");
                    if (!prepareOnly) Process.Start(new ProcessStartInfo(pane) { WorkingDirectory = Path.GetDirectoryName(pane), UseShellExecute = true });
                    result = 0;
                }
            }
            catch (Exception error)
            {
                Record($"Setup failed. {error.GetType().Name} (0x{error.HResult:X8}). {error.Message}");
                MessageBox.Show(progress, error.Message + "\r\n\r\nSetup log: " + Log, "Pane Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { progress.Close(); }
        };
        Application.Run(progress);
        return result;
    }

    private static bool EnsureRuntimes(Action<string> report)
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.SystemDefault;
        Record($"Prerequisites checked. Visual C++ x64 {PanePrerequisites.VisualCppVersion ?? "missing"}. WebView2 Evergreen {PanePrerequisites.WebView2Version ?? "missing"}.");
        var restart = Install("Visual C++ x64", "vc_redist.x64.exe", VisualCppUrl,
            "/install /quiet /norestart", true, () => PanePrerequisites.VisualCppVersion,
            PaneRuntimePolicy.MinimumVisualCpp, PaneRuntimePolicy.VisualCppAlreadyInstalled, report);
        // Invoke Microsoft's Evergreen updater even for a registered runtime. The
        // updater owns version selection and subsequent shared-runtime updates.
        restart |= Install("WebView2", "MicrosoftEdgeWebview2Setup.exe", WebView2Url,
            "/silent /install", false, () => PanePrerequisites.WebView2Version,
            PaneRuntimePolicy.MinimumWebView2, PaneRuntimePolicy.WebView2AlreadyInstalled, report, WebView2StandaloneUrl);
        return restart;
    }

    private static bool Install(string component, string fileName, string url, string arguments, bool elevate,
        Func<string?> installedVersion, Version minimum, int alreadyInstalledCode, Action<string> report, string? fallbackUrl = null)
    {
        var folder = Path.Combine(Path.GetTempPath(), "PaneSetup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, fileName);
        try
        {
            Record($"Downloading {component} from Microsoft.");
            report($"Checking {component} updates...");
            try
            {
                using var client = new SetupWebClient();
                client.DownloadFile(new Uri(url), file);
            }
            catch (WebException error)
            {
                throw new InvalidOperationException($"Pane Setup couldn't download {component} from Microsoft. Check your internet connection and run setup again.", error);
            }
            VerifyMicrosoftSignature(file);
            var required = minimum;
            if (elevate)
            {
                // VC redistributables expose their runtime version in this resource.
                // WebView2's bootstrapper version describes its updater, not Chromium.
                var available = PaneRuntimePolicy.ParseVersion(FileVersionInfo.GetVersionInfo(file).ProductVersion);
                if (available is null || available < minimum)
                    throw new InvalidOperationException("The Visual C++ installer does not contain a valid runtime version.");
                required = available;
                if (!PaneRuntimePolicy.NeedsUpgrade(installedVersion(), available))
                {
                    Record($"{component} is current or newer ({installedVersion()}); installation skipped.");
                    return false;
                }
            }
            report($"Installing or updating {component}...");
            using var installer = Process.Start(new ProcessStartInfo(file, arguments)
            {
                UseShellExecute = elevate,
                Verb = elevate ? "runas" : "",
                CreateNoWindow = !elevate
            });
            if (installer == null) throw new InvalidOperationException($"Windows could not start the {component} installer.");
            installer.WaitForExit();
            var code = installer.ExitCode;
            Record($"{component} installer exited with {code} (0x{code:X8}).");
            if (PaneRuntimePolicy.RequiresRestart(code)) return true;
            var installed = installedVersion();
            Record($"{component} registered version after setup: {installed ?? "missing"}.");
            if (fallbackUrl is not null && (code == 0 || code == alreadyInstalledCode) &&
                !PaneRuntimePolicy.MeetsVersion(installed, required))
            {
                // Some old registrations make the small bootstrapper report "already
                // installed". Download the full updater only for that incompatible case.
                Record("WebView2 bootstrapper left an incompatible runtime; trying Microsoft's x64 standalone installer.");
                return Install(component, "MicrosoftEdgeWebView2RuntimeInstallerX64.exe", fallbackUrl,
                    arguments, elevate, installedVersion, minimum, alreadyInstalledCode, report);
            }
            if (!PaneRuntimePolicy.CompletedSuccessfully(code, alreadyInstalledCode, installed, required))
                throw new InvalidOperationException($"{component} setup could not confirm a compatible runtime (exit 0x{code:X8}; installed {installed ?? "missing"}; required {required}). Restart Windows and run Pane Setup.exe again.");
            return false;
        }
        finally
        {
            try
            {
                File.Delete(file);
                Directory.Delete(folder);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }

    private sealed class SetupWebClient : WebClient
    {
        protected override WebRequest GetWebRequest(Uri address)
        {
            var request = base.GetWebRequest(address);
            request.Timeout = 120000;
            if (request is HttpWebRequest http) http.ReadWriteTimeout = 120000;
            return request;
        }
    }

    private static void Record(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Log));
            if (File.Exists(Log) && new FileInfo(Log).Length > 32 * 1024) File.Delete(Log);
            File.AppendAllText(Log, $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}  Setup  {message}\r\n");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }

    private static void VerifyMicrosoftSignature(string path)
    {
        var file = new TrustFile { Size = Marshal.SizeOf<TrustFile>(), Path = path };
        var pointer = Marshal.AllocCoTaskMem(file.Size);
        try
        {
            Marshal.StructureToPtr(file, pointer, false);
            var data = new TrustData { Size = Marshal.SizeOf<TrustData>(), UIChoice = 2, Choice = 1, File = pointer };
            var action = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
            if (WinVerifyTrust(new IntPtr(-1), ref action, ref data) != 0)
                throw new InvalidOperationException("Windows could not verify the downloaded installer's signature.");
            using var signature = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
            if (signature.GetNameInfo(X509NameType.SimpleName, false) != "Microsoft Corporation")
                throw new InvalidOperationException("The downloaded installer was not signed by Microsoft Corporation.");
        }
        finally
        {
            Marshal.DestroyStructure<TrustFile>(pointer);
            Marshal.FreeCoTaskMem(pointer);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct TrustFile
    {
        public int Size;
        [MarshalAs(UnmanagedType.LPWStr)] public string Path;
        public IntPtr Handle;
        public IntPtr Subject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrustData
    {
        public int Size;
        public IntPtr PolicyData, ClientData;
        public int UIChoice, RevocationChecks, Choice;
        public IntPtr File;
        public int StateAction;
        public IntPtr StateData, Url;
        public int ProviderFlags, UIContext;
        public IntPtr SignatureSettings;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);
}
