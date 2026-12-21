#nullable enable
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;

namespace Wallflow;

internal static class PaneRemoval
{
    internal static string InstanceMutexName
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return @"Local\ZeiglerStudios.Pane." + identity.User!.Value;
        }
    }

    internal static bool IsRunning()
    {
        try { using var mutex = Mutex.OpenExisting(InstanceMutexName); return true; }
        catch (WaitHandleCannotBeOpenedException) { }
        // Older portable builds did not own the single-instance mutex.
        return HasLegacyProcess();
    }

    private static bool HasLegacyProcess()
    {
        using var current = Process.GetCurrentProcess();
        foreach (var process in Process.GetProcessesByName("Pane"))
        {
            using (process)
            {
                try
                {
                    if (process.SessionId != current.SessionId) continue;
                    var version = process.MainModule?.FileVersionInfo;
                    if (version?.ProductName == "Pane" && version.FileDescription == "Pane") return true;
                }
                catch (InvalidOperationException) { }
                catch (Win32Exception) { return true; }
            }
        }
        return false;
    }

    internal static void RemoveUserData()
    {
        using var mutex = new Mutex(false, InstanceMutexName);
        var acquired = false;
        try
        {
            try { acquired = mutex.WaitOne(0); }
            catch (AbandonedMutexException) { acquired = true; }
            if (!acquired || HasLegacyProcess())
                throw new InvalidOperationException("Exit Pane from its notification-area menu before removing its saved data.");
            var parent = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var root = PaneDataRemoval.Validate(parent);
            ResetOwnedWallpapers(root);
            PaneDataRemoval.Remove(parent);
        }
        finally { if (acquired) mutex.ReleaseMutex(); }
    }

    private static void ResetOwnedWallpapers(string root)
    {
        var desktop = (IRemovalDesktopWallpaper)new RemovalDesktopWallpaper();
        try
        {
            desktop.GetMonitorDevicePathCount(out var count);
            for (uint index = 0; index < count; index++)
            {
                desktop.GetMonitorDevicePathAt(index, out var pointer);
                string monitor;
                try { monitor = Marshal.PtrToStringUni(pointer)!; }
                finally { Marshal.FreeCoTaskMem(pointer); }
                if (!PaneDataRemoval.IsInside(root, desktop.GetWallpaper(monitor))) continue;
                var defaultImage = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    "Web", "Wallpaper", "Windows", "img0.jpg");
                if (!File.Exists(defaultImage))
                    throw new InvalidOperationException("Choose a background in Windows Settings before removing Pane's saved data.");
                // Position is global, so leave it alone and reset only displays whose
                // wallpaper would otherwise point to an image we are about to remove.
                desktop.SetWallpaper(monitor, defaultImage);
            }
        }
        finally { Marshal.FinalReleaseComObject(desktop); }
    }

    [ComImport, Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")]
    private class RemovalDesktopWallpaper { }

    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IRemovalDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string path);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor);
        void GetMonitorDevicePathAt(uint index, out IntPtr monitor);
        void GetMonitorDevicePathCount(out uint count);
    }
}

internal static class PaneDataRemoval
{
    internal static string Validate(string localAppData)
    {
        if (string.IsNullOrWhiteSpace(localAppData) || !Path.IsPathRooted(localAppData))
            throw new ArgumentException("A full local application-data path is required.", nameof(localAppData));
        var parent = Path.GetFullPath(localAppData);
        var root = Path.Combine(parent, "Pane");
        if (Directory.Exists(parent)) RejectLink(parent);
        FileAttributes? attributes = null;
        try { attributes = File.GetAttributes(root); }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
        if (attributes.HasValue)
        {
            RejectLink(root);
            if ((attributes.Value & FileAttributes.Directory) == 0)
                throw new IOException("Pane's data path is not a directory.");
            ValidateTree(root);
        }
        return root;
    }

    internal static bool IsInside(string root, string? candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate) || !Path.IsPathRooted(candidate)) return false;
        try
        {
            return Path.GetFullPath(candidate!).StartsWith(
                Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException) { return false; }
        catch (NotSupportedException) { return false; }
        catch (PathTooLongException) { return false; }
    }

    internal static void Remove(string localAppData)
    {
        var root = Validate(localAppData);
        if (Directory.Exists(root)) DeleteTree(root);
    }

    private static void RejectLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Pane's saved data contains a linked path. Remove the link before retrying complete removal.");
    }

    private static void ValidateTree(string directory)
    {
        RejectLink(directory);
        foreach (var path in Directory.EnumerateFileSystemEntries(directory))
        {
            RejectLink(path);
            if (Directory.Exists(path)) ValidateTree(path);
        }
    }

    private static void DeleteTree(string directory)
    {
        RejectLink(directory);
        foreach (var path in Directory.EnumerateFileSystemEntries(directory))
        {
            RejectLink(path);
            if (Directory.Exists(path)) DeleteTree(path);
            else
            {
                var attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
                File.Delete(path);
            }
        }
        Directory.Delete(directory);
    }
}
