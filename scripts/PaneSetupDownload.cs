#nullable enable
using System;
using System.Net;

// Compiled into the .NET Framework setup launcher and exercised without network access.
internal static class PaneSetupDownload
{
    internal static void Download(string component, string file, string[] urls,
        Action<Uri, string> download, Action<string> record)
    {
        WebException? last = null;
        foreach (var url in urls)
        {
            var uri = new Uri(url);
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                try
                {
                    record($"Downloading {component} from {uri.Host}{uri.AbsolutePath} (attempt {attempt}).");
                    download(uri, file);
                    return;
                }
                catch (WebException error)
                {
                    last = error;
                    var response = error.Response as HttpWebResponse;
                    record($"Download failed: {error.Status}" +
                        (response is null ? "" : $"; HTTP {(int)response.StatusCode} {response.StatusDescription}; host {response.ResponseUri.Host}") +
                        $". {error.Message}");
                    for (var cause = error.InnerException; cause is not null; cause = cause.InnerException)
                        record($"Download cause: {cause.GetType().Name} (0x{cause.HResult:X8}). {cause.Message}");
                    response?.Dispose();
                    // Retrying a denied/missing endpoint won't change the HTTP status;
                    // move to the next official endpoint instead.
                    if (error.Status == WebExceptionStatus.ProtocolError) break;
                }
            }
        }
        throw new InvalidOperationException($"Pane Setup couldn't download {component} from Microsoft ({last?.Status}). " +
            "Check the setup log for the network or HTTP error, then run setup again.", last);
    }
}
