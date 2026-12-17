using System.Text.Json;

namespace Wallflow;

internal enum LiveWallpaperSource { BuiltIn, Html, Media, Website }

internal sealed record LiveWallpaperPreset(string Id, string Title, string Description)
{
    public LiveWallpaperSource Source { get; init; }
    public string EntryFile { get; init; } = "index.html";
    public string? ThumbnailFile { get; init; } = "thumbnail.jpg";
    public string? ControlsFile { get; init; } = "LivelyProperties.json";
    public string? Link { get; init; }
    public string? MediaFile { get; init; }
    public bool AudioEnabled { get; init; } = true;
    public string Host => $"{Id}.pane-wallpaper.invalid";
    public string Url => Source == LiveWallpaperSource.Website ? Link!
        : $"https://{Host}/{string.Join("/", EntryFile.Split('/').Select(Uri.EscapeDataString))}";
    public bool IsWebsite => Source == LiveWallpaperSource.Website;
}

internal sealed record LiveWallpaperControl(
    string Key, string Type, string Label, JsonElement Value, string? Help,
    double Minimum, double Maximum, double Step, string[] Choices);

internal sealed class LiveWallpaperCatalog(string settingsDirectory)
{
    private const string ResourcePrefix = "Pane.Live/";
    private string? _directory;
    private IReadOnlyList<LiveWallpaperPreset> _imported = [];
    public LiveWallpaperImports Imports { get; } = new(settingsDirectory);

    public static IReadOnlyList<LiveWallpaperPreset> Presets { get; } =
    [
        new("neon-heights", "Neon Heights", "Rain on the glass and apartment lights that follow the bass."),
        new("fluids", "Fluids Bass Plus", "Colorful ribbons of ink move and spread with your music."),
        new("fractured", "Fractured", "Drifting lights and audio-reactive facets from Triangles & Light Plus 2.")
    ];

    public IReadOnlyList<LiveWallpaperPreset> All => [.. Presets, .. _imported];

    public void ReloadImports() => _imported = Imports.Load();

    public LiveWallpaperPreset? Find(string? id) => Presets.FirstOrDefault(preset => preset.Id == id)
        ?? _imported.FirstOrDefault(preset => preset.Id == id);

    public string PathFor(LiveWallpaperPreset preset, string file = "")
        => Path.Combine(preset.Source == LiveWallpaperSource.BuiltIn
            ? Path.Combine(_directory ??= Extract(), preset.Id)
            : Imports.FolderFor(preset.Id), file);

    public IReadOnlyList<LiveWallpaperControl> GetControls(LiveWallpaperPreset preset)
    {
        if (preset.ControlsFile is null) return [];
        var properties = PathFor(preset, preset.ControlsFile);
        using var document = LiveWallpaperImports.ReadMetadata(properties);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Wallpaper controls must be a JSON object.");
        var propertyFolder = Path.GetDirectoryName(properties)!;
        var controls = new List<LiveWallpaperControl>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (!keys.Add(property.Name)) continue;
            var definition = property.Value;
            if (definition.ValueKind != JsonValueKind.Object || !definition.TryGetProperty("value", out var option)) continue;
            var type = GetString(definition, "type") ?? "";
            var value = option.Clone();
            var minimum = GetNumber(definition, "min", 0);
            var maximum = GetNumber(definition, "max", 100);
            var step = GetNumber(definition, "step", 1);
            var choices = definition.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array
                ? items.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!).ToArray()
                : [];
            if (type == "folderDropdown")
            {
                var folder = LiveWallpaperImports.PackagePath(propertyFolder, GetString(definition, "folder") ?? "wallpapers");
                if (!Directory.Exists(folder)) continue;
                var filter = (GetString(definition, "filter") ?? "*").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                choices = Directory.EnumerateFiles(folder).Select(path => Path.GetFileName(path))
                    .Where(name => filter.Any(pattern => System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(pattern, name)))
                    .Order(StringComparer.OrdinalIgnoreCase).ToArray();
                if (choices.Length == 0 || value.ValueKind != JsonValueKind.String) continue;
            }
            if (type == "slider")
            {
                if (value.ValueKind != JsonValueKind.Number || minimum > maximum || step <= 0) continue;
            }
            else if (type == "dropdown")
            {
                if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var index) || index < 0 || index >= choices.Length) continue;
            }
            else if (type == "color")
            {
                var hex = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
                if (hex is not { Length: 7 } || hex[0] != '#' || !hex.Skip(1).All(Uri.IsHexDigit)) continue;
            }
            else if (type is not ("label" or "checkbox" or "button" or "folderDropdown")) continue;
            if (type == "label" && value.ValueKind != JsonValueKind.String) continue;
            controls.Add(new LiveWallpaperControl(property.Name, type,
                GetString(definition, "text") ?? (type == "label" ? value.GetString() : null) ?? property.Name,
                value, GetString(definition, "help"), minimum, maximum, step, choices));
        }
        return controls;
    }

    private string Extract()
    {
        var assembly = typeof(LiveWallpaperCatalog).Assembly;
        var directory = Path.Combine(settingsDirectory, "LiveWallpapers", assembly.ManifestModule.ModuleVersionId.ToString("N"));
        if (Directory.Exists(directory)) return directory;

        var staging = directory + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            foreach (var resource in assembly.GetManifestResourceNames().Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal)))
            {
                var path = Path.Combine(staging, resource[ResourcePrefix.Length..]);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var source = assembly.GetManifestResourceStream(resource)!;
                using var target = File.Create(path);
                source.CopyTo(target);
            }
            Directory.Move(staging, directory);
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        }
        return directory;
    }

    private static string? GetString(JsonElement element, string key)
        => element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static double GetNumber(JsonElement element, string key, double fallback)
        => element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number &&
            value.TryGetDouble(out var number) && double.IsFinite(number) ? number : fallback;
}
