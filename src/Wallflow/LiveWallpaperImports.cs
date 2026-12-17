using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Windows.Storage.FileProperties;
using StorageFile = Windows.Storage.StorageFile;

namespace Wallflow;

internal sealed class LiveWallpaperImports(string settingsDirectory)
{
    private const string ManifestFile = "pane-wallpaper.json";
    internal const string PreviewFile = ".pane-preview.jpg";
    private const long MaxPackageBytes = 2L * 1024 * 1024 * 1024;
    private const int MaxPackageFiles = 8000;
    private const int MaxMetadataBytes = 512 * 1024;
    private const int MaxHtmlBytes = 8 * 1024 * 1024;
    private const string OfflinePolicy =
        "default-src 'self' data: blob:; script-src 'self' 'unsafe-inline' 'wasm-unsafe-eval' blob:; style-src 'self' 'unsafe-inline'; " +
        "connect-src 'self'; img-src 'self' data: blob:; media-src 'self' data: blob:; font-src 'self' data:; " +
        "object-src 'none'; frame-src 'none'; form-action 'none'; base-uri 'self'";
    private static readonly Regex Doctype = new(@"^\s*<!doctype[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly string[] MediaExtensions = [".mp4", ".webm", ".m4v", ".gif"];
    private static readonly HashSet<string> DeviceNames = new(
        ["CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$", .. Enumerable.Range(0, 10).SelectMany(index => new[] { $"COM{index}", $"LPT{index}" }),
         "COM¹", "COM²", "COM³", "LPT¹", "LPT²", "LPT³"], StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ThumbnailExtensions = new([".jpg", ".jpeg", ".png", ".webp", ".bmp"], StringComparer.OrdinalIgnoreCase);
    private readonly string _root = Path.Combine(settingsDirectory, "ImportedLiveWallpapers");

    public static IReadOnlyList<string> FileExtensions { get; } = [".zip", ".html", ".htm", .. MediaExtensions];

    public string FolderFor(string id) => Path.Combine(_root, id);

    public IReadOnlyList<LiveWallpaperPreset> Load()
    {
        if (!Directory.Exists(_root)) return [];
        var results = new List<LiveWallpaperPreset>();
        foreach (var directory in Directory.EnumerateDirectories(_root))
        {
            var id = Path.GetFileName(directory);
            if (!id.StartsWith("import-", StringComparison.Ordinal) || !Guid.TryParseExact(id[7..], "N", out _)) continue;
            try
            {
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) continue;
                using var metadata = ReadMetadata(Path.Combine(directory, ManifestFile));
                var preset = metadata.Deserialize<LiveWallpaperPreset>();
                if (preset is null || preset.Id != id || string.IsNullOrWhiteSpace(preset.Title)) continue;
                if (preset.IsWebsite)
                {
                    if (!TryParseLink(preset.Link, out _)) continue;
                }
                else if (preset.Source is not (LiveWallpaperSource.Html or LiveWallpaperSource.Media) ||
                    !File.Exists(PackagePath(directory, preset.EntryFile))) continue;

                if (preset.ThumbnailFile is { } image) PackagePath(directory, image);
                if (preset.ControlsFile is { } controls) PackagePath(directory, controls);
                if (preset.MediaFile is { } media) PackagePath(directory, media);
                results.Add(preset);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArgumentException)
            {
                // A damaged import should not prevent the other wallpapers from loading.
            }
        }
        return results.OrderBy(preset => preset.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    public LiveWallpaperPreset ImportLink(string link)
    {
        if (!TryParseLink(link, out var uri))
            throw new InvalidDataException("Enter an http:// or https:// wallpaper link.");
        var existing = Load().FirstOrDefault(preset => preset.Link == uri.AbsoluteUri);
        if (existing is not null) return existing;

        return Save((id, directory) =>
        {
            var extension = Path.GetExtension(uri.AbsolutePath);
            if (IsMedia(extension))
                return SaveMedia(id, directory, uri.AbsoluteUri, LinkTitle(uri), extension, uri.AbsoluteUri);
            return new LiveWallpaperPreset(id, uri.IdnHost, "Web wallpaper · " + uri.IdnHost)
            {
                Source = LiveWallpaperSource.Website,
                Link = uri.AbsoluteUri,
                AudioEnabled = false,
                ControlsFile = null,
                ThumbnailFile = PreviewFile
            };
        });
    }

    public LiveWallpaperPreset ImportFileOrFolder(string path)
    {
        var folder = Directory.Exists(path);
        var extension = Path.GetExtension(path);
        if (!folder && !FileExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose an HTML file, a ZIP package, a wallpaper folder, or an MP4, WebM, M4V or GIF.");
        var title = folder ? Path.GetFileName(Path.TrimEndingDirectorySeparator(path)) : Path.GetFileNameWithoutExtension(path);
        return Save((id, directory) =>
        {
            if (folder)
            {
                CopyFolder(path, directory);
                return ReadPackage(id, directory, title);
            }
            if (extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
            {
                ExpandPackage(path, directory);
                return ReadPackage(id, directory, title);
            }
            if (IsMedia(extension))
            {
                var name = "media" + extension.ToLowerInvariant();
                CopyFile(path, Path.Combine(directory, name));
                return SaveMedia(id, directory, name, title, extension);
            }

            var file = Path.GetFileName(path);
            CopyFile(path, PackagePath(directory, file));
            return SaveHtml(id, directory, file, title, "Local HTML wallpaper");
        });
    }

    private LiveWallpaperPreset Save(Func<string, string, LiveWallpaperPreset> import)
    {
        var id = "import-" + Guid.NewGuid().ToString("N");
        var staging = Path.Combine(_root, ".pending-" + id);
        Directory.CreateDirectory(staging);
        try
        {
            var preset = import(id, staging);
            using (var output = File.Create(Path.Combine(staging, ManifestFile)))
                JsonSerializer.Serialize(output, preset);
            Directory.Move(staging, FolderFor(id));
            return preset;
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        }
    }

    private static LiveWallpaperPreset ReadPackage(string id, string directory, string title)
    {
        var manifest = Path.Combine(directory, "LivelyInfo.json");
        if (!File.Exists(manifest))
        {
            var manifests = Directory.EnumerateFiles(directory, "LivelyInfo.json", SearchOption.AllDirectories).Take(2).ToArray();
            if (manifests.Length > 1) throw new InvalidDataException("The ZIP or folder contains more than one Lively wallpaper.");
            if (manifests.Length == 1) manifest = manifests[0];
        }

        if (File.Exists(manifest))
        {
            using var document = ReadMetadata(manifest);
            var info = document.RootElement;
            var baseFolder = Path.GetDirectoryName(manifest)!;
            var entry = ReadText(info, "FileName") ?? throw new InvalidDataException("The Lively package has no wallpaper file.");
            var path = PackagePath(baseFolder, entry);
            if (!File.Exists(path)) throw new InvalidDataException("The wallpaper file listed in the Lively package is missing.");
            var thumbnail = ReadText(info, "Thumbnail");
            var preview = thumbnail is not null && ThumbnailExtensions.Contains(Path.GetExtension(thumbnail))
                ? PackagePath(baseFolder, thumbnail) : null;
            var previewFile = File.Exists(preview) ? Relative(directory, preview!) : null;
            title = ReadText(info, "Title") ?? title;
            if (IsMedia(Path.GetExtension(path)))
            {
                var media = SaveMedia(id, directory, Relative(directory, path), title, Path.GetExtension(path));
                return previewFile is null ? media : media with { ThumbnailFile = previewFile };
            }
            if (!IsHtml(path)) throw new InvalidDataException("This Lively package needs a player Pane doesn't support. Choose an HTML or video wallpaper.");
            var controls = Path.Combine(baseFolder, "LivelyProperties.json");
            var args = ReadText(info, "Arguments") ?? "";
            var audio = args.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains("--audio", StringComparer.OrdinalIgnoreCase);
            return SaveHtml(id, directory, Relative(directory, path), title, ReadText(info, "Desc") ?? "Imported Lively wallpaper",
                previewFile, File.Exists(controls) ? Relative(directory, controls) : null, audio);
        }

        var html = Path.Combine(directory, "index.html");
        if (!File.Exists(html))
        {
            var pages = Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Where(IsHtml).Take(2).ToArray();
            if (pages.Length != 1) throw new InvalidDataException("Use a folder or ZIP with an index.html or a single wallpaper HTML file.");
            html = pages[0];
        }
        var properties = Path.Combine(Path.GetDirectoryName(html)!, "LivelyProperties.json");
        return SaveHtml(id, directory, Relative(directory, html), title, "Local HTML wallpaper",
            controlFile: File.Exists(properties) ? Relative(directory, properties) : null);
    }

    private static LiveWallpaperPreset SaveHtml(string id, string directory, string entry, string title, string description,
        string? thumbnail = null, string? controlFile = null, bool audio = false)
    {
        foreach (var page in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Where(IsHtml))
        {
            if (new FileInfo(page).Length > MaxHtmlBytes) throw new InvalidDataException("A wallpaper HTML page is larger than 8 MB.");
            var html = File.ReadAllText(page);
            var insertion = Doctype.Match(html).Length;
            File.WriteAllText(page, html.Insert(insertion,
                $"<meta charset=\"utf-8\"><meta http-equiv=\"Content-Security-Policy\" content=\"{OfflinePolicy}\">"));
        }
        return new(id, ShortText(title, 96), ShortText(description, 140))
        {
            Source = LiveWallpaperSource.Html,
            EntryFile = entry,
            ThumbnailFile = thumbnail ?? PreviewFile,
            ControlsFile = controlFile,
            AudioEnabled = audio
        };
    }

    private static LiveWallpaperPreset SaveMedia(string id, string directory, string source, string title, string extension, string? link = null)
    {
        var gif = extension.Equals(".gif", StringComparison.OrdinalIgnoreCase);
        var entry = ".pane-media-player.html";
        var policy = link is null ? OfflinePolicy : OfflinePolicy.Replace("img-src 'self' data: blob:; media-src 'self' data: blob:;",
            "img-src 'self' data: blob: http: https:; media-src 'self' data: blob: http: https:;", StringComparison.Ordinal);
        var address = WebUtility.HtmlEncode(link ?? string.Join("/", source.Split('/').Select(Uri.EscapeDataString)));
        var media = gif ? $"<img src=\"{address}\" alt=\"\">"
            : $"<video src=\"{address}\" autoplay muted loop playsinline></video>";
        File.WriteAllText(PackagePath(directory, entry), $$"""
            <!doctype html><html><head><meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="{{policy}}">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <style>html,body{margin:0;width:100%;height:100%;overflow:hidden;background:#000} video,img{width:100%;height:100%;object-fit:cover;display:block}</style>
            </head><body>{{media}}</body></html>
            """);
        return new(id, ShortText(title, 96), link is null ? "Local media · muted loop" : "Linked media · muted loop")
        {
            Source = LiveWallpaperSource.Media,
            EntryFile = entry,
            Link = link,
            MediaFile = link is null ? source : null,
            AudioEnabled = false,
            ControlsFile = null,
            ThumbnailFile = PreviewFile
        };
    }

    public async Task TryCreateMediaThumbnailAsync(LiveWallpaperPreset preset)
    {
        if (preset.MediaFile is not { } media || preset.ThumbnailFile != PreviewFile) return;
        try
        {
            var directory = FolderFor(preset.Id);
            var file = await StorageFile.GetFileFromPathAsync(PackagePath(directory, media));
            using var thumbnail = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, 480).AsTask().WaitAsync(TimeSpan.FromSeconds(4));
            if (thumbnail?.Type != ThumbnailType.Image) return;
            await using var input = thumbnail.AsStreamForRead();
            await SavePreviewAsync(preset, input);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or COMException or TimeoutException)
        {
            // Some file types have no thumbnail provider. The gallery can show the media type instead.
        }
    }

    internal async Task SavePreviewAsync(LiveWallpaperPreset preset, Stream source)
    {
        var target = Path.Combine(FolderFor(preset.Id), PreviewFile);
        var staging = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var output = File.Create(staging)) await source.CopyToAsync(output);
            if (!File.Exists(target)) File.Move(staging, target, overwrite: true);
        }
        finally { File.Delete(staging); }
    }

    internal static bool TryParseLink(string? text, out Uri uri)
    {
        if (text is { Length: <= 4096 } && Uri.TryCreate(text.Trim(), UriKind.Absolute, out var parsed) &&
            parsed.Scheme is "http" or "https" && !string.IsNullOrEmpty(parsed.Host) &&
            parsed.UserInfo.Length == 0 && !parsed.IdnHost.TrimEnd('.').EndsWith(".pane-wallpaper.invalid", StringComparison.OrdinalIgnoreCase))
        {
            uri = parsed;
            return true;
        }
        uri = null!;
        return false;
    }

    internal static string PackagePath(string root, string relative)
    {
        var parts = relative.Replace('\\', '/').Split('/');
        foreach (var part in parts)
        {
            if (part.Length == 0 || part.EndsWith('.') || part.EndsWith(' ') || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                DeviceNames.Contains(part.Split('.')[0].TrimEnd()))
                throw new InvalidDataException("The wallpaper contains an invalid file path.");
        }
        return Path.Combine(root, Path.Combine(parts));
    }

    internal static JsonDocument ReadMetadata(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > MaxMetadataBytes) throw new InvalidDataException("Wallpaper metadata is larger than 512 KB.");
        return JsonDocument.Parse(stream, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
    }

    private static void ExpandPackage(string source, string directory)
    {
        using var archive = ZipFile.OpenRead(source);
        long total = 0;
        if (archive.Entries.Count > MaxPackageFiles) throw new InvalidDataException("The ZIP contains too many files.");
        var buffer = new byte[81920];
        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName.TrimEnd('/', '\\');
            var target = PackagePath(directory, name);
            if (entry.Name.Length == 0) continue;
            if ((entry.ExternalAttributes >> 16 & 0xF000) == 0xA000)
                throw new InvalidDataException("The ZIP contains a symbolic link.");
            if (entry.Length > MaxPackageBytes - total) throw new InvalidDataException("A wallpaper package can contain up to 2 GB of data.");
            total += entry.Length;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var input = entry.Open();
            using var output = File.Open(target, FileMode.CreateNew);
            var remaining = entry.Length;
            while (remaining > 0)
            {
                var read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                if (read == 0) throw new InvalidDataException("The ZIP contains an incomplete file.");
                output.Write(buffer, 0, read);
                remaining -= read;
            }
            if (input.ReadByte() != -1) throw new InvalidDataException("A ZIP file is larger than its declared size.");
        }
    }

    private static void CopyFolder(string source, string directory)
    {
        var sourceRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source)) + Path.DirectorySeparatorChar;
        if (Path.GetFullPath(directory).StartsWith(sourceRoot, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose the wallpaper's own folder rather than a folder that contains Pane's wallpaper catalog.");
        if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Choose the wallpaper folder directly instead of a linked folder.");
        var enumeration = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        long total = 0;
        var count = 0;
        foreach (var file in Directory.EnumerateFiles(source, "*", enumeration))
        {
            var size = new FileInfo(file).Length;
            if (++count > MaxPackageFiles || size > MaxPackageBytes - total)
                throw new InvalidDataException("A wallpaper folder can contain up to 8,000 files and 2 GB of data.");
            total += size;
            var target = PackagePath(directory, Relative(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            CopyFile(file, target);
        }
    }

    private static void CopyFile(string source, string destination)
    {
        var file = new FileInfo(source);
        if ((file.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Choose the wallpaper file directly instead of a linked file.");
        if (file.Length > MaxPackageBytes) throw new InvalidDataException("A wallpaper file can be up to 2 GB.");
        using var input = file.OpenRead();
        using var output = File.Open(destination, FileMode.CreateNew);
        input.CopyTo(output);
    }

    private static string Relative(string root, string file) => Path.GetRelativePath(root, file).Replace('\\', '/');
    private static bool IsMedia(string extension) => MediaExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
    private static bool IsHtml(string file) => Path.GetExtension(file).ToLowerInvariant() is ".html" or ".htm";
    private static string? ReadText(JsonElement item, string key)
        => item.ValueKind == JsonValueKind.Object && item.TryGetProperty(key, out var value) &&
            value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString()) ? value.GetString() : null;
    private static string LinkTitle(Uri uri)
    {
        var name = Path.GetFileNameWithoutExtension(Uri.UnescapeDataString(uri.AbsolutePath));
        return string.IsNullOrWhiteSpace(name) ? uri.IdnHost : name;
    }
    private static string ShortText(string text, int maxLength)
    {
        var normalized = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return normalized.Length <= maxLength ? normalized : normalized[..maxLength];
    }
}
