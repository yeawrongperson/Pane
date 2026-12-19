namespace Wallflow.Core;

public static class LegacyOutpostPolicy
{
    public static bool HasLegacyTitle(string title) => new[]
    {
        "Northern Lights Outpost v1.5", "Northern Lights Outpost v1.6",
        "Northern Lights Outpost v2.0", "Northern Lights Outpost v3.0"
    }.Any(prefix => title.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    public static bool IsSuperseded(string title, string sceneSha256) => HasLegacyTitle(title) &&
        new[]
        {
            "fa2f5e3df03a429ae80d21976a4e0b62530c5ca76d10efc32c525ea2f8251dde",
            "171248d51c8ebb5bfd4ff1be404838b012b0dd9e0cc574e46af55b67c6a8f9a0",
            "ce3141466e27eeed978c17ed7d05ac3f795f62d242c5fb3cfc8e9e39663acc36",
            "39d0c70bdc8178f9e57e29d98e7f4b39ce07bed6a742fa29f51ff6b90d4656bf"
        }.Contains(sceneSha256, StringComparer.OrdinalIgnoreCase);
}
