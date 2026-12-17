using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Forms = System.Windows.Forms;

namespace Wallflow;

internal sealed class PaneInstanceGuard(Mutex mutex) : IDisposable
{
    private static string Scope
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return $@"Local\ZeiglerStudios.Pane.{identity.User!.Value}";
        }
    }

    public static PaneInstanceGuard? TryAcquire() => TryAcquire(Scope);

    private static PaneInstanceGuard? TryAcquire(string name)
    {
        var mutex = new Mutex(false, name);
        try
        {
            if (mutex.WaitOne(0)) return new(mutex);
        }
        catch (AbandonedMutexException)
        {
            return new(mutex);
        }
        mutex.Dispose();
        return null;
    }

    public static void ShowAlreadyRunning()
    {
        using var notice = TryAcquire(Scope + ".Notice");
        if (notice is null) return;
        Forms.MessageBox.Show(
            "Pane is already running. To switch versions, right-click the Pane icon in the notification area and choose Exit Pane.",
            "Pane is already running", Forms.MessageBoxButtons.OK, Forms.MessageBoxIcon.Information);
    }

    public static bool HasExistingPaneWindow()
    {
        // Older builds don't hold the mutex. EnumWindows also sees a Pane window hidden to the tray.
        var found = false;
        var title = new StringBuilder(16);
        EnumWindows((window, _) =>
        {
            if (GetWindowText(window, title, title.Capacity) != 4 || title.ToString() != "Pane") return true;
            GetWindowThreadProcessId(window, out var processId);
            if (processId == 0 || processId == Environment.ProcessId) return true;
            try
            {
                using var process = Process.GetProcessById((int)processId);
                var version = process.MainModule?.FileVersionInfo;
                if (version?.ProductName != "Pane" || version.FileDescription != "Pane") return true;
                found = true;
                return false;
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
            {
                return true;
            }
        }, 0);
        return found;
    }

    public void Dispose()
    {
        mutex.ReleaseMutex();
        mutex.Dispose();
    }

    private delegate bool EnumWindowCallback(nint window, nint data);

    [DllImport("user32")]
    private static extern bool EnumWindows(EnumWindowCallback callback, nint data);
    [DllImport("user32", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint window, StringBuilder title, int maxCount);
    [DllImport("user32")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
}
