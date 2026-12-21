namespace Wallflow;

internal static class PaneProgramLocation
{
    internal static string DirectoryFor(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath) || !Path.IsPathFullyQualified(executablePath))
            throw new IOException("Pane couldn't locate its running program file.");
        return Path.GetDirectoryName(Path.GetFullPath(executablePath))
            ?? throw new IOException("Pane couldn't locate its program folder.");
    }

    internal static bool IsInstalled(string? registeredLocation, string? executablePath)
        => !string.IsNullOrWhiteSpace(registeredLocation) && string.Equals(
            Path.GetFullPath(registeredLocation).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            DirectoryFor(executablePath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);

    internal static string UpdateHelperFor(string? executablePath)
        => Path.Combine(DirectoryFor(executablePath), "Pane Runtime Setup.exe");
}
