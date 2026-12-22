using System.Text.Json;

namespace Wallflow.Core;

public sealed record PaneStartupPreferences(bool StartMinimized = false)
{
    public string? LiveAudioOutputId { get; init; }
    public bool ShowMonitorNames { get; init; }
    public bool CheckForUpdatesOnLaunch { get; init; } = true;
    public bool DownloadUpdatesAutomatically { get; init; }
}

public sealed class PaneStartupPreferenceStore(string path)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _path = string.IsNullOrWhiteSpace(path)
        ? throw new ArgumentException("A startup preference path is required.", nameof(path))
        : Path.GetFullPath(path);

    public PaneStartupPreferences Load()
    {
        try
        {
            if (!File.Exists(_path)) return new();
            return JsonSerializer.Deserialize<PaneStartupPreferences>(File.ReadAllText(_path), JsonOptions) ?? new();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public bool TrySave(PaneStartupPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        string? temporaryPath = null;
        try
        {
            var directory = Path.GetDirectoryName(_path)
                ?? throw new InvalidOperationException("The startup preference path has no parent directory.");
            Directory.CreateDirectory(directory);
            temporaryPath = Path.Combine(directory, $".{Path.GetFileName(_path)}.{Guid.NewGuid():N}.tmp");
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(preferences, JsonOptions));
            File.Move(temporaryPath, _path, true);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
        finally
        {
            if (temporaryPath is not null)
            {
                try { File.Delete(temporaryPath); }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
            }
        }
    }
}
