using System.Text.Json;

namespace Wallflow.Core;

/// <summary>Recoverable library removal, scoped to Pane's own imported copies.</summary>
public sealed class WallpaperLibraryStore(string settingsDirectory)
{
    private readonly string _settings = Path.GetFullPath(settingsDirectory);
    private string Imports => Path.Combine(_settings, "ImportedLiveWallpapers");
    private string Removed => Path.Combine(_settings, "RemovedLiveWallpapers");
    private string StateFile => Path.Combine(_settings, "wallpaper-library.json");

    public IReadOnlyList<string> HiddenBuiltIns()
    {
        CheckDirectory(_settings);
        if (!File.Exists(StateFile)) return [];
        if ((File.GetAttributes(StateFile) & FileAttributes.ReparsePoint) != 0) throw new IOException("The wallpaper library settings are linked.");
        try { return (JsonSerializer.Deserialize<string[]>(File.ReadAllText(StateFile)) ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).ToArray(); }
        catch (JsonException) { return []; }
    }

    public bool HasRemoved => HiddenBuiltIns().Count > 0 || ImportIds(Removed).Any();

    public void HideBuiltIn(string id) => SaveHidden([.. HiddenBuiltIns().Append(id).Distinct(StringComparer.Ordinal)]);

    public void ArchiveImport(string id) => MoveImport(id, Imports, Removed);
    public void RetireImport(string id) => MoveImport(id, Imports, Path.Combine(_settings, "RetiredLiveWallpapers"));
    public void RestoreImport(string id) => MoveImport(id, Removed, Imports);

    public void RestoreAll()
    {
        foreach (var id in ImportIds(Removed).ToArray()) RestoreImport(id);
        SaveHidden([]);
    }

    private void SaveHidden(string[] ids)
    {
        // Read first so a damaged or linked settings file is never silently replaced.
        _ = HiddenBuiltIns();
        Directory.CreateDirectory(_settings);
        var temporary = StateFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(ids));
            File.Move(temporary, StateFile, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    private void MoveImport(string id, string sourceRoot, string destinationRoot)
    {
        if (!IsImportId(id)) throw new ArgumentException("Invalid imported wallpaper ID.", nameof(id));
        CheckDirectory(_settings);
        CheckDirectory(sourceRoot);
        CheckDirectory(destinationRoot);
        var source = Path.GetFullPath(Path.Combine(sourceRoot, id));
        var destination = Path.GetFullPath(Path.Combine(destinationRoot, id));
        if (!source.StartsWith(sourceRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            !destination.StartsWith(destinationRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException("The wallpaper is outside Pane's library.");
        CheckDirectory(source);
        if (!Directory.Exists(source)) throw new DirectoryNotFoundException("The imported wallpaper is no longer in this library.");
        var manifest = Path.Combine(source, "pane-wallpaper.json");
        if ((File.GetAttributes(manifest) & FileAttributes.ReparsePoint) != 0) throw new IOException("The wallpaper manifest is linked.");
        using var metadata = JsonDocument.Parse(File.ReadAllText(manifest));
        if (!metadata.RootElement.TryGetProperty("Id", out var savedId) || savedId.GetString() != id)
            throw new IOException("The wallpaper does not match its library folder.");
        // Directory.Move renames the owned folder; it never follows or deletes its contents.
        Directory.CreateDirectory(destinationRoot);
        Directory.Move(source, destination);
    }

    private static IEnumerable<string> ImportIds(string root)
    {
        CheckDirectory(root);
        return Directory.Exists(root) ? Directory.EnumerateDirectories(root).Select(Path.GetFileName).OfType<string>().Where(IsImportId) : [];
    }

    private static bool IsImportId(string id) => id.StartsWith("import-", StringComparison.Ordinal) && Guid.TryParseExact(id[7..], "N", out _);
    private static void CheckDirectory(string path)
    {
        if (Directory.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Pane cannot move wallpapers through a linked library folder.");
    }
}
