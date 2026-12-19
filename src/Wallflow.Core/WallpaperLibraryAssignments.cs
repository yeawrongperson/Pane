using System.Text.Json;

namespace Wallflow.Core;

public sealed record WallpaperAssignmentSnapshot(MonitorWallpaperProfile Profile, WallpaperMode Mode, string? Id,
    Dictionary<string, Dictionary<string, JsonElement>> Settings)
{
    public void Restore()
    {
        Profile.Mode = Mode;
        Profile.LiveWallpaperId = Id;
        Profile.LiveWallpaperSettings = Settings;
    }
}

public static class WallpaperLibraryAssignments
{
    public static IReadOnlyList<WallpaperAssignmentSnapshot> UpgradeLegacyFluid(PaneSetupState state)
    {
        string[] legacy = ["audioReact", "autoFlow", "autoSpeed", "beatStyle", "kickForce", "kickSize", "ribbonLayout"];
        string[] resetMotion = [.. legacy, "densityDiffusion", "velocityDiffusion", "vorticity", "pressure", "audioSmoothing"];
        var snapshots = new List<WallpaperAssignmentSnapshot>();
        foreach (var profile in state.Setups.SelectMany(setup => setup.MonitorProfiles))
        {
            if (profile.LiveWallpaperSettings is not { } settings || !settings.TryGetValue("fluids", out var values) ||
                !legacy.Any(values.ContainsKey)) continue;
            snapshots.Add(new(profile, profile.Mode, profile.LiveWallpaperId, settings));
            var upgraded = new Dictionary<string, JsonElement>(values);
            foreach (var key in resetMotion) upgraded.Remove(key);
            // Use the approved new motion defaults while retaining palette,
            // custom colors, performance settings, and explicit new opt-in.
            profile.LiveWallpaperSettings = new(settings) { ["fluids"] = upgraded };
        }
        return snapshots;
    }

    public static IReadOnlyList<WallpaperAssignmentSnapshot> MigrateLegacyNeonHeights(PaneSetupState state)
        => Change(state, "neon-heights", "neon-heights-4k");

    public static IReadOnlyList<WallpaperAssignmentSnapshot> Change(PaneSetupState state, string removedId, string? replacementId = null)
    {
        var snapshots = new List<WallpaperAssignmentSnapshot>();
        foreach (var profile in state.Setups.SelectMany(setup => setup.MonitorProfiles))
        {
            var settings = profile.LiveWallpaperSettings ?? [];
            if (profile.LiveWallpaperId != removedId && !settings.ContainsKey(removedId)) continue;
            snapshots.Add(new(profile, profile.Mode, profile.LiveWallpaperId, settings));
            var updated = settings.Where(pair => pair.Key != removedId).ToDictionary(pair => pair.Key, pair => pair.Value);
            if (replacementId is not null && settings.TryGetValue(removedId, out var previous))
            {
                var merged = new Dictionary<string, JsonElement>(previous);
                if (updated.TryGetValue(replacementId, out var current))
                    foreach (var pair in current) merged[pair.Key] = pair.Value;
                updated[replacementId] = merged;
            }
            profile.LiveWallpaperSettings = updated;
            if (profile.LiveWallpaperId != removedId) continue;
            profile.LiveWallpaperId = replacementId;
            if (replacementId is null && profile.Mode == WallpaperMode.Live) profile.Mode = WallpaperMode.Static;
        }
        return snapshots;
    }
}
