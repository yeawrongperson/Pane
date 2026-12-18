#nullable enable
using System;

namespace Wallflow;

// Also compiled into the .NET Framework setup launcher.
internal static class PaneRuntimePolicy
{
    // Full API compatibility for our WebView2 SDK 1.0.2903.40 (Windows App SDK 1.7).
    // https://learn.microsoft.com/microsoft-edge/webview2/release-notes/sdk/1-0-2903-40
    internal static readonly Version MinimumWebView2 = new Version(131, 0, 2903, 40);
    internal static readonly Version MinimumVisualCpp = new Version(14, 0, 0, 0);
    internal const int VisualCppAlreadyInstalled = unchecked((int)0x80070666);
    internal const int WebView2AlreadyInstalled = unchecked((int)0x80040C01);
    internal const int WebView2AlreadyInstalledForSystem = unchecked((int)0x80040828);

    internal static Version? ParseVersion(string? value)
        => Version.TryParse(value?.Trim().TrimStart('v', 'V'), out var version) && version > new Version(0, 0, 0, 0)
            ? version : null;

    internal static string? NewestVersion(params string?[] values)
    {
        Version? newest = null;
        foreach (var value in values)
        {
            var version = ParseVersion(value);
            if (version is not null && (newest is null || version > newest)) newest = version;
        }
        return newest?.ToString();
    }

    internal static bool MeetsVersion(string? installed, Version required)
        => ParseVersion(installed) is Version version && version >= required;

    internal static bool NeedsUpgrade(string? installed, Version available) => !MeetsVersion(installed, available);
    internal static bool RequiresRestart(int exitCode) => exitCode is 1641 or 3010;

    internal static bool IsAlreadyInstalledResult(int exitCode, int alreadyInstalledCode)
        => exitCode == alreadyInstalledCode ||
            alreadyInstalledCode == WebView2AlreadyInstalled && exitCode == WebView2AlreadyInstalledForSystem;

    internal static bool CompletedSuccessfully(int exitCode, int alreadyInstalledCode, string? installed, Version required)
        => (exitCode == 0 || IsAlreadyInstalledResult(exitCode, alreadyInstalledCode)) && MeetsVersion(installed, required);
}
