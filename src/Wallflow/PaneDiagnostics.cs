using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace Wallflow;

internal static class PaneDiagnostics
{
    private const int LogLimit = 96 * 1024;
    private static readonly object Gate = new();
    private static string? _logPath;

    internal static void Start(string settingsDirectory)
    {
        _logPath = Path.Combine(settingsDirectory, "diagnostics.log");
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception exception) Failure("Unhandled startup or background error", exception);
        };
        Record($"Pane {AppVersion} started on Windows {Environment.OSVersion.Version} ({RuntimeInformation.OSArchitecture}).");
        Record($"Launch process {Environment.ProcessId}; executable {Environment.ProcessPath}.");
    }

    private static string AppVersion => typeof(PaneDiagnostics).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    internal static void Failure(string operation, Exception exception)
    {
        var codes = new List<string>();
        for (Exception? cause = exception; cause is not null && codes.Count < 4; cause = cause.InnerException)
            codes.Add($"{cause.GetType().Name} (0x{cause.HResult:X8})");
        Record($"{operation} failed. {string.Join(" / ", codes)}");
    }

    internal static void Record(string message)
    {
        if (_logPath is not { } log) return;
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(log)!);
                if (File.Exists(log) && new FileInfo(log).Length > LogLimit) File.Move(log, log + ".old", overwrite: true);
                File.AppendAllText(log, $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}  {message}{Environment.NewLine}");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        }
    }

    internal static string BuildReport()
    {
        var report = new StringBuilder()
            .AppendLine($"Pane {AppVersion}")
            .AppendLine($"Windows {Environment.OSVersion.Version} ({RuntimeInformation.OSArchitecture})")
            .AppendLine(RuntimeInformation.FrameworkDescription)
            .AppendLine($"WebView2 Evergreen registration  {PanePrerequisites.WebView2Version ?? "Missing"}")
            .AppendLine($"Visual C++ x64 registration  {PanePrerequisites.VisualCppVersion ?? "Missing"}")
            .AppendLine()
            .AppendLine("Recent activity");
        lock (Gate)
        {
            try
            {
                if (_logPath is { } log)
                {
                    var setupLog = Path.Combine(Path.GetDirectoryName(log)!, "setup.log");
                    if (File.Exists(setupLog))
                    {
                        foreach (var line in File.ReadLines(setupLog).TakeLast(20)) report.AppendLine(line);
                    }
                    if (File.Exists(log))
                    {
                        foreach (var line in File.ReadLines(log).TakeLast(80)) report.AppendLine(line);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                report.AppendLine("Some recent activity could not be read.");
            }
        }
        return report.ToString();
    }
}
