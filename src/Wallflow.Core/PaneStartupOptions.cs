namespace Wallflow.Core;

public enum PaneStartupMode
{
    Normal,
    SmokeTest
}

public sealed record PaneStartupOptions(PaneStartupMode Mode, bool StartsMinimized)
{
    public const string SmokeTestArgument = "--smoke-test";
    public const string MinimizedArgument = "--minimized";
    public const string SmokeTestInstanceKeyPrefix = "Pane.SmokeTest.";

    public static PaneStartupOptions Parse(IEnumerable<string>? arguments, bool startMinimizedPreference = false)
    {
        var values = arguments?.ToArray() ?? [];
        var isSmokeTest = values.Any(argument =>
            string.Equals(argument, SmokeTestArgument, StringComparison.Ordinal));
        var startsMinimized = !isSmokeTest && (startMinimizedPreference || values.Any(argument =>
            string.Equals(argument, MinimizedArgument, StringComparison.Ordinal)));
        return new(isSmokeTest ? PaneStartupMode.SmokeTest : PaneStartupMode.Normal, startsMinimized);
    }

    public bool IsSmokeTest => Mode == PaneStartupMode.SmokeTest;
    public bool ActivatesWindowOnLaunch => IsSmokeTest || !StartsMinimized;
    public string InstanceKey => IsSmokeTest
        ? SmokeTestInstanceKeyPrefix + Environment.ProcessId
        : SingleInstanceActivationCoordinator.InstanceKey;
    public bool UsesPersistentProfileState => !IsSmokeTest;
    public bool RunsLegacyProfileMigration => !IsSmokeTest;
    public bool StartsPersistedSlideshows => !IsSmokeTest;
    public bool AllowsWallpaperChanges => !IsSmokeTest;
    public bool CreatesTrayIcon => !IsSmokeTest;
}
