#nullable enable
using System;
using Microsoft.Win32;

namespace Wallflow;

internal static class PanePrerequisites
{
    private const string WebView2Client = @"Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
    private const string VisualCppRuntime = @"Software\Microsoft\VisualStudio\14.0\VC\Runtimes\x64";

    public static string? WebView2Version => PaneRuntimePolicy.NewestVersion(
        ReadVersion(RegistryHive.LocalMachine, RegistryView.Registry32, WebView2Client, "pv"),
        ReadVersion(RegistryHive.LocalMachine, RegistryView.Registry64, WebView2Client, "pv"),
        ReadVersion(RegistryHive.CurrentUser, RegistryView.Registry64, WebView2Client, "pv"),
        ReadVersion(RegistryHive.CurrentUser, RegistryView.Registry32, WebView2Client, "pv"));

    public static bool AreInstalled =>
        PaneRuntimePolicy.MeetsVersion(VisualCppVersion, PaneRuntimePolicy.MinimumVisualCpp) &&
        PaneRuntimePolicy.MeetsVersion(WebView2Version, PaneRuntimePolicy.MinimumWebView2);

    public static string? VisualCppVersion
    {
        get => PaneRuntimePolicy.NewestVersion(
            ReadVisualCppVersion(RegistryView.Registry64), ReadVisualCppVersion(RegistryView.Registry32));
    }

    private static string? ReadVisualCppVersion(RegistryView view)
    {
        using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
        using var runtime = root.OpenSubKey(VisualCppRuntime);
        return runtime?.GetValue("Installed") is int installed && installed == 1
            ? runtime.GetValue("Version") as string : null;
    }

    private static string? ReadVersion(RegistryHive hive, RegistryView view, string path, string name)
    {
        using var root = RegistryKey.OpenBaseKey(hive, view);
        using var key = root.OpenSubKey(path);
        return key?.GetValue(name) as string;
    }
}
