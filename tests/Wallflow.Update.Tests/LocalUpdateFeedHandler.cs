using System.Net;
using System.Net.Http;
using System.Text.Json;
using Wallflow.Core;

namespace Wallflow;

// Compiled only into the explicitly requested older updater test build.
// This serves real release files through the normal download/checksum code.
internal sealed class LocalUpdateFeedHandler(string folder) : HttpMessageHandler
{
    internal static HttpClient CreateClient()
    {
        var arguments = Environment.GetCommandLineArgs();
        var index = Array.IndexOf(arguments, "--update-test-folder");
        return new HttpClient(index >= 0 && index + 1 < arguments.Length
            ? new LocalUpdateFeedHandler(arguments[index + 1]) : new HttpClientHandler())
        { Timeout = Timeout.InfiniteTimeSpan };
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var root = Path.GetFullPath(folder);
        string name;
        if (request.RequestUri?.AbsoluteUri == PaneUpdateClient.ReleasesUrl)
            name = "Pane-local-update-test.json";
        else if (request.RequestUri is { Scheme: "https", Host: "github.com" } uri &&
                 uri.AbsolutePath.StartsWith("/yeawrongperson/Pane/releases/download/", StringComparison.Ordinal))
        {
            name = Path.GetFileName(uri.LocalPath);
            using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "Pane-local-update-test.json")));
            var allowed = manifest.RootElement.EnumerateArray().SelectMany(release => release.GetProperty("assets").EnumerateArray())
                .Any(asset => asset.GetProperty("name").GetString() == name &&
                    asset.GetProperty("browser_download_url").GetString() == uri.AbsoluteUri);
            if (!allowed)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
        else return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            RequestMessage = request,
            Content = new StreamContent(File.OpenRead(Path.Combine(root, name)))
        };
        return Task.FromResult(response);
    }
}
