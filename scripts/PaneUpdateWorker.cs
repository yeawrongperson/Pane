#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

namespace Wallflow;

// Shared with the .NET Framework runtime helper so Pane can exit before replacement.
internal static class PaneUpdateWorker
{
    internal static readonly string[] PortableFiles =
        { "Pane.exe", "Pane Runtime Setup.exe", "LICENSE.txt", "README.txt", "THIRD_PARTY_NOTICES.md" };

    internal static string UpdatesRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pane", "updates");

    internal static void RejectLinks(string path)
    {
        for (var item = Path.GetFullPath(path); !string.IsNullOrEmpty(item); item = Path.GetDirectoryName(item))
            if ((Directory.Exists(item) || File.Exists(item)) && (File.GetAttributes(item) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Updates cannot use a folder or file that redirects to another location.");
    }

    internal static bool IsJobDirectory(string directory)
    {
        var full = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar);
        return string.Equals(Path.GetDirectoryName(full), Path.GetFullPath(UpdatesRoot), StringComparison.OrdinalIgnoreCase) &&
            Guid.TryParseExact(Path.GetFileName(full), "N", out _);
    }

    internal static void DeleteJob(string directory)
    {
        if (!IsJobDirectory(directory) || !Directory.Exists(directory)) return;
        RejectLinks(directory);
        DeleteTree(directory);
    }

    private static void DeleteTree(string directory)
    {
        // Validate the entire tree before deleting anything; never traverse junctions.
        foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
        {
            RejectLinks(entry);
            if (Directory.Exists(entry)) ValidateTree(entry);
        }
        Directory.Delete(directory, true);
    }

    private static void ValidateTree(string directory)
    {
        foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
        {
            RejectLinks(entry);
            if (Directory.Exists(entry)) ValidateTree(entry);
        }
    }

    internal static void CleanAbandonedJobs()
    {
        if (!Directory.Exists(UpdatesRoot)) return;
        RejectLinks(UpdatesRoot);
        foreach (var job in Directory.EnumerateDirectories(UpdatesRoot))
        {
            if (!IsJobDirectory(job)) continue;
            try
            {
                RejectLinks(job);
                // A worker holds this lease through installation. Never remove its files.
                using (new FileStream(Path.Combine(job, "active.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)) { }
                if (File.Exists(Path.Combine(job, "recovery-required"))) continue;
                DeleteJob(job);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    internal static void ExtractPortable(string package, string staging)
    {
        using var archive = ZipFile.OpenRead(package);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long size = 0;
        foreach (var entry in archive.Entries)
        {
            if (!PortableFiles.Contains(entry.FullName, StringComparer.Ordinal) || !names.Add(entry.FullName))
                throw new InvalidDataException("This portable update contains unsupported or duplicate files.");
            size += entry.Length;
            if (entry.Length <= 0 || size > 3L * 1024 * 1024 * 1024)
                throw new InvalidDataException("This portable update has an invalid size.");
        }
        if (names.Count != PortableFiles.Length) throw new InvalidDataException("This portable update is incomplete.");
        Directory.CreateDirectory(staging);
        RejectLinks(staging);
        foreach (var entry in archive.Entries) entry.ExtractToFile(Path.Combine(staging, entry.FullName));
    }

    internal static void ReplacePortable(string staging, string target, string backup)
    {
        RejectLinks(staging); RejectLinks(target); RejectLinks(backup);
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pane");
        var fullTarget = Path.GetFullPath(target).TrimEnd('\\');
        if (fullTarget.Equals(data, StringComparison.OrdinalIgnoreCase) || fullTarget.StartsWith(data + "\\", StringComparison.OrdinalIgnoreCase))
            throw new IOException("The program folder must be outside Pane's saved-data folder.");
        foreach (var name in PortableFiles)
        {
            RejectLinks(Path.Combine(target, name));
            if (!File.Exists(Path.Combine(staging, name))) throw new InvalidDataException("The staged update is incomplete.");
        }
        Directory.CreateDirectory(backup);
        // Back up every owned file before modifying the program. Other files stay untouched.
        foreach (var name in PortableFiles)
            if (File.Exists(Path.Combine(target, name))) File.Copy(Path.Combine(target, name), Path.Combine(backup, name));
        var recovery = Path.Combine(Path.GetDirectoryName(backup)!, "recovery-required");
        // Leave this guard in place if Windows or Pane is interrupted during replacement.
        File.WriteAllText(recovery, "Restore the program files from backup to: " + target);
        var touched = new List<string>();
        try
        {
            foreach (var name in PortableFiles)
            {
                touched.Add(name);
                File.Copy(Path.Combine(staging, name), Path.Combine(target, name), true);
            }
            File.Delete(recovery);
        }
        catch
        {
            var restorationFailed = false;
            foreach (var name in touched)
            {
                var original = Path.Combine(backup, name); var destination = Path.Combine(target, name);
                try
                {
                    if (File.Exists(original))
                    {
                        // A failed write can leave the previous file intact and still locked.
                        if (!FilesEqual(original, destination)) File.Copy(original, destination, true);
                    }
                    else File.Delete(destination);
                }
                catch
                {
                    restorationFailed = true;
                }
            }
            if (restorationFailed)
            {
                throw new IOException("The update could not restore all previous program files. Recovery files are saved in " + backup);
            }
            File.Delete(recovery);
            throw;
        }
    }

    private static bool FilesEqual(string left, string right)
    {
        if (!File.Exists(right) || new FileInfo(left).Length != new FileInfo(right).Length) return false;
        using var sha = SHA256.Create();
        using var first = File.OpenRead(left);
        using var second = File.OpenRead(right);
        return sha.ComputeHash(first).SequenceEqual(sha.ComputeHash(second));
    }

    internal static int Run(string[] args)
    {
        string? job = null;
        string? target = null;
        var exited = false;
        var completed = false;
        try
        {
            if (args.Length != 8) throw new ArgumentException("Invalid update arguments.");
            var pid = int.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture);
            var started = long.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture);
            target = Path.GetFullPath(args[3]);
            var package = Path.GetFullPath(args[4]);
            var digest = args[5]; var version = args[6]; var installed = args[7] == "installed";
            if (args[7] != "portable" && !installed) throw new ArgumentException("Invalid update type.");
            job = Path.GetDirectoryName(package)!;
            if (!IsJobDirectory(job) || Path.GetFileName(target) != "Pane.exe" ||
                Path.GetFileName(package) != (installed ? "package.exe" : "package.zip") ||
                !System.Text.RegularExpressions.Regex.IsMatch(digest, "^[a-fA-F0-9]{64}$") ||
                !System.Text.RegularExpressions.Regex.IsMatch(version, @"^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$"))
                throw new ArgumentException("Invalid update paths or metadata.");
            RejectLinks(job); RejectLinks(target); RejectLinks(package);
            using (var lease = new FileStream(Path.Combine(job, "active.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                Process? parent = null;
                try { parent = Process.GetProcessById(pid); }
                catch (ArgumentException) { exited = true; }
                using (parent)
                {
                    if (parent != null)
                    {
                        if (parent.StartTime.ToUniversalTime().Ticks != started ||
                            !string.Equals(parent.MainModule?.FileName, target, StringComparison.OrdinalIgnoreCase))
                            throw new IOException("The running Pane process does not match this update.");
                        // Signal only after taking the lease and validating the parent process.
                        File.WriteAllText(Path.Combine(job, "ready"), "ready");
                        if (!parent.WaitForExit(120000)) throw new IOException("Pane is still running. The update was cancelled.");
                        exited = true;
                    }
                }
                using var input = File.OpenRead(package);
                using (var sha = SHA256.Create())
                    if (!BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").Equals(digest, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("The update package failed verification.");
                if (PaneRemoval.IsRunning()) throw new IOException("Another copy of Pane is running. Close it before updating.");
                var folder = Path.GetDirectoryName(target)!;
                if (installed)
                {
                    using var setup = Process.Start(new ProcessStartInfo(package,
                        "/SP- /SILENT /NORESTART /NOCLOSEAPPLICATIONS /RESTARTEXITCODE=3010 /PANEUPDATE=1 /DIR=\"" + folder + "\"")
                        { UseShellExecute = true, WorkingDirectory = job });
                    if (setup is null) throw new IOException("Windows could not start the update installer.");
                    setup.WaitForExit();
                    if (setup.ExitCode != 0) throw new IOException(setup.ExitCode == 3010
                        ? "Restart Windows to finish the update. Your saved data has been kept."
                        : "The update installer did not finish. Your saved data has been kept.");
                }
                else
                {
                    using var gate = new Mutex(false, PaneRemoval.InstanceMutexName);
                    var acquired = false;
                    try
                    {
                        try { acquired = gate.WaitOne(0); }
                        catch (AbandonedMutexException) { acquired = true; }
                        if (!acquired) throw new IOException("Pane was opened again. Close it before updating.");
                        var staging = Path.Combine(job, "staging");
                        ExtractPortable(package, staging);
                        if (FileVersionInfo.GetVersionInfo(Path.Combine(staging, "Pane.exe")).ProductVersion != version)
                            throw new InvalidDataException("The portable package version does not match the release.");
                        ReplacePortable(staging, folder, Path.Combine(job, "backup"));
                    }
                    finally { if (acquired) gate.ReleaseMutex(); }
                }
                completed = true;
            }
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, "Pane update", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            // The running worker is removed by Pane after relaunch. Keep recovery backups only if restoration failed.
            if (job != null && IsJobDirectory(job) && !File.Exists(Path.Combine(job, "recovery-required")))
            {
                try
                {
                    RejectLinks(job);
                    foreach (var name in new[] { "package.exe", "package.zip", "ready" }) File.Delete(Path.Combine(job, name));
                    foreach (var name in new[] { "staging", "backup" })
                        if (Directory.Exists(Path.Combine(job, name))) DeleteTree(Path.Combine(job, name));
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            if (exited && target != null && File.Exists(target) && (job == null || !File.Exists(Path.Combine(job, "recovery-required"))))
                try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(target) }); }
                catch (Exception error) { MessageBox.Show(error.Message, "Open Pane"); }
        }
        return completed ? 0 : 1;
    }
}
