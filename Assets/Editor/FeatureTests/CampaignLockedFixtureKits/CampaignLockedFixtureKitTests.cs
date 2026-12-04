using System.Reflection;
using NUnit.Framework;

public sealed class CampaignLockedFixtureKitTests
{
    [Test]
    public void LiverpoolAndArsenalUseAContrastingAwayKit()
    {
        var setup = new CampaignSetup
        {
            Format = CampaignFormat.Season, HomeKitId = "Liverpool", GoalkeeperKitId = "gk1"
        };
        var matchKits = typeof(CampaignRoomMatch).Assembly.GetType("CampaignMatchKits", true);
        var select = matchKits.GetMethod("Select", BindingFlags.Static | BindingFlags.NonPublic);
        var kits = ((string Home, string Away, string HomeKeeper, string AwayKeeper, string Referee))
            select.Invoke(null, new object[] { setup, new[] { "My Club", "Swanley Wanderers" }, 0, 1 });
        Assert.That(kits.Home, Is.EqualTo("Liverpool"));
        Assert.That(kits.Away, Is.EqualTo("Lyon Home"));
        Assert.That(CampaignSetupRules.FindKitClash(new[]
        {
            TokenKitCatalog.GetPresetByIdOrAlias(kits.Home),
            TokenKitCatalog.GetPresetByIdOrAlias(kits.Away),
            TokenKitCatalog.GetPresetByIdOrAlias(kits.HomeKeeper),
            TokenKitCatalog.GetPresetByIdOrAlias(kits.AwayKeeper)
        }), Is.Empty);
    }
}
