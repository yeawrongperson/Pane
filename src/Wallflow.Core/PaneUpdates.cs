using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Wallflow.Core;

public sealed record PaneReleaseVersion(int Major, int Minor, int Patch, string? Preview) : IComparable<PaneReleaseVersion>
{
    public static PaneReleaseVersion? Parse(string value)
    {
        var match = Regex.Match(value, @"^v?(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-([0-9A-Za-z.-]+))?(?:\+[0-9A-Za-z.-]+)?$");
        if (!match.Success || !int.TryParse(match.Groups[1].Value, out var major) ||
            !int.TryParse(match.Groups[2].Value, out var minor) || !int.TryParse(match.Groups[3].Value, out var patch)) return null;
        var preview = match.Groups[4].Success ? match.Groups[4].Value : null;
        if (preview?.Split('.').Any(part => part.Length == 0 ||
            (part.All(char.IsAsciiDigit) && part.Length > 1 && part[0] == '0')) == true) return null;
        return new(major, minor, patch, preview);
    }

    public int CompareTo(PaneReleaseVersion? other)
    {
        if (other is null) return 1;
        var result = Major.CompareTo(other.Major);
        if (result == 0) result = Minor.CompareTo(other.Minor);
        if (result == 0) result = Patch.CompareTo(other.Patch);
        if (result != 0) return result;
        if (Preview is null) return other.Preview is null ? 0 : 1;
        if (other.Preview is null) return -1;
        var left = Preview.Split('.'); var right = other.Preview.Split('.');
        for (var index = 0; index < Math.Min(left.Length, right.Length); index++)
        {
            var ln = left[index].All(char.IsAsciiDigit); var rn = right[index].All(char.IsAsciiDigit);
            result = ln && rn ? left[index].Length.CompareTo(right[index].Length) : ln != rn ? (ln ? -1 : 1) : 0;
            if (result == 0) result = string.CompareOrdinal(left[index], right[index]);
            if (result != 0) return result;
        }
        return left.Length.CompareTo(right.Length);
    }
}

public sealed record PaneUpdate(string Version, Uri DownloadUrl, long Size, string Sha256, bool Installed);

public sealed class PaneUpdateClient(HttpClient http)
{
    public const string ReleasesUrl = "https://api.github.com/repos/yeawrongperson/Pane/releases?per_page=100";
    public const long MaximumPackageSize = 2L * 1024 * 1024 * 1024;

    public async Task<PaneUpdate?> CheckAsync(string currentVersion, bool installed, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ReleasesUrl);
        request.Headers.UserAgent.ParseAdd("Pane-Updater/1.0");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await http.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(token);
        return SelectUpdate(json, currentVersion, installed);
    }

    public static PaneUpdate? SelectUpdate(string json, string currentVersion, bool installed)
    {
        var current = PaneReleaseVersion.Parse(currentVersion) ?? throw new InvalidDataException("Pane's version could not be read.");
        using var document = JsonDocument.Parse(json);
        var candidate = document.RootElement.EnumerateArray()
            .Where(release => !release.GetProperty("draft").GetBoolean())
            .Select(release => (Release: release, Version: PaneReleaseVersion.Parse(release.GetProperty("tag_name").GetString() ?? "")))
            .Where(item => item.Version is not null && item.Version.CompareTo(current) > 0 &&
                (current.Preview is not null || (item.Version.Preview is null && !item.Release.GetProperty("prerelease").GetBoolean())))
            .OrderByDescending(item => item.Version).FirstOrDefault();
        if (candidate.Version is null) return null;
        // Do not silently fall back to an older release if the newest package is incomplete.
        var tag = candidate.Release.GetProperty("tag_name").GetString()!;
        var text = tag.TrimStart('v');
        var name = $"Pane-{text}-win-x64" + (installed ? "-Setup.exe" : ".zip");
        foreach (var asset in candidate.Release.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != name || asset.GetProperty("state").GetString() != "uploaded") continue;
            var url = asset.GetProperty("browser_download_url").GetString();
            var expected = $"https://github.com/yeawrongperson/Pane/releases/download/{Uri.EscapeDataString(tag)}/{name}";
            var digest = asset.TryGetProperty("digest", out var value) ? value.GetString() : null;
            var size = asset.GetProperty("size").GetInt64();
            if (url != expected || size <= 0 || size > MaximumPackageSize ||
                digest is null || !Regex.IsMatch(digest, "^sha256:[0-9a-fA-F]{64}$"))
                throw new InvalidDataException("The update package has no valid download or checksum. Try again after the release finishes uploading.");
            return new(text, new Uri(url), size, digest[7..].ToLowerInvariant(), installed);
        }
        throw new InvalidDataException("The new release is still missing its update package. Try again later.");
    }

    public async Task DownloadAsync(PaneUpdate update, string path, IProgress<double>? progress, CancellationToken token)
    {
        var created = false;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, update.DownloadUrl);
            request.Headers.UserAgent.ParseAdd("Pane-Updater/1.0");
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            response.EnsureSuccessStatusCode();
            if (response.RequestMessage?.RequestUri is { Scheme: not "https" })
                throw new InvalidDataException("The update download requires a secure connection.");
            if (response.Content.Headers.ContentLength is long size && size != update.Size)
                throw new InvalidDataException("The update download size does not match the release.");
            await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            {
                created = true;
                await using var input = await response.Content.ReadAsStreamAsync(token);
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[81920]; long total = 0;
                int count;
                while ((count = await input.ReadAsync(buffer, token)) != 0)
                {
                    total += count;
                    if (total > update.Size) throw new InvalidDataException("The update download is larger than expected.");
                    hash.AppendData(buffer, 0, count);
                    await output.WriteAsync(buffer.AsMemory(0, count), token);
                    progress?.Report((double)total / update.Size * 100);
                }
                if (total != update.Size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(update.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The update download failed verification. Check your connection and try again.");
            }
        }
        catch
        {
            if (created)
                try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }
}
