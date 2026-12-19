using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class LegacyOutpostPolicyTests
{
    [DataTestMethod]
    [DataRow("Northern Lights Outpost v2.0 - Fresh FLUX - 4K", "CE3141466E27EEED978C17ED7D05AC3F795F62D242C5FB3CFC8E9E39663ACC36")]
    [DataRow("Northern Lights Outpost v3.0 - Single Scene - 4K", "39d0c70bdc8178f9e57e29d98e7f4b39ce07bed6a742fa29f51ff6b90d4656bf")]
    [DataRow("Northern Lights Outpost v1.6 - 4K", "171248d51c8ebb5bfd4ff1be404838b012b0dd9e0cc574e46af55b67c6a8f9a0")]
    public void Confirmed_superseded_imports_are_identified(string title, string hash)
        => Assert.IsTrue(LegacyOutpostPolicy.IsSuperseded(title, hash));

    [DataTestMethod]
    [DataRow("Northern Lights Outpost v3.0 - My edit", "different-scene")]
    [DataRow("Northern Lights Outpost v4.0 - Open Lake - 4K", "39d0c70bdc8178f9e57e29d98e7f4b39ce07bed6a742fa29f51ff6b90d4656bf")]
    [DataRow("Unrelated wallpaper", "39d0c70bdc8178f9e57e29d98e7f4b39ce07bed6a742fa29f51ff6b90d4656bf")]
    public void Current_and_unrecognized_artwork_is_preserved(string title, string hash)
        => Assert.IsFalse(LegacyOutpostPolicy.IsSuperseded(title, hash));
}
