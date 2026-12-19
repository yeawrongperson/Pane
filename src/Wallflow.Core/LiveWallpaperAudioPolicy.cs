using System.Text.Json;

namespace Wallflow.Core;

public static class LiveWallpaperAudioPolicy
{
    public static bool UsesAudio(string presetId, bool audioEnabled, IReadOnlyDictionary<string, JsonElement> values)
    {
        if (!audioEnabled) return false;
        // Fluid's new bass response is opt-in. Legacy audioReact=true came
        // from the retired visualizer defaults and must not enable it.
        if (presetId == "fluids" || values.ContainsKey("bassReact"))
            return values.TryGetValue("bassReact", out var bass) && bass.ValueKind == JsonValueKind.True;
        return (!values.TryGetValue("audioMode", out var mode) || mode.ValueKind != JsonValueKind.Number ||
                !mode.TryGetInt32(out var number) || number != 0) &&
            (!values.TryGetValue("audioReact", out var enabled) || enabled.ValueKind != JsonValueKind.False);
    }
}
