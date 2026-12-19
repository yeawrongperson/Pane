using System.Text.Json;
using Wallflow;

// Read-only render-endpoint probe. Computes levels in memory; stores no audio
// and never changes playback routes, volume, or the user's selected endpoint.
var outputs = LoopbackAudio.ListOutputs();
var results = await Task.WhenAll(outputs.Select(async (output, index) =>
{
    var audio = new LoopbackAudio(output.Id);
    double peak = 0, bass = 0;
    var frames = 0;
    try
    {
        for (int sample = 0; sample < 125; sample++)
        {
            await Task.Delay(40);
            if (audio.Spectrum is not { } spectrum) continue;
            using var values = JsonDocument.Parse(spectrum);
            var bands = values.RootElement.EnumerateArray().Select(v => v.GetDouble()).ToArray();
            peak = Math.Max(peak, bands.Max());
            bass = Math.Max(bass, Math.Sqrt(bands.Skip(2).Take(8).Select(v => v*v).Average()));
            frames++;
        }
        return new { index, output.Name, output.Id, peak, bass, frames, error = audio.Error };
    }
    finally { audio.Stop(); }
}));
Console.WriteLine(JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
