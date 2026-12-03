using System.Linq;
using System.Reflection;
using NUnit.Framework;

public sealed class CampaignPrematchEditorTests
{
    private static readonly System.Type KitSelection = typeof(CampaignRoomMatch).Assembly.GetType("CampaignMatchKits", true);

    [TestCase("029", false)]
    [TestCase("eng", false)]
    [TestCase("059", true)]
    [TestCase("ger", true)]
    public void ExcludesPlainWhiteButKeepsWhiteWithAContrastingAccentOrPattern(string kit, bool allowed)
    {
        var method = KitSelection.GetMethod("AllowedOutfield", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That(method.Invoke(null, new object[] { TokenKitCatalog.GetPresetByIdOrAlias(kit) }), Is.EqualTo(allowed));
    }

    [Test]
    public void AClashingFirstChoiceChangesTheAwayShirtBeforeTheHomeShirt()
    {
        var first = TokenKitCatalog.GetSimilarityBreakdown("por", "bel");
        Assert.That(first.IsClash, Is.True, "Both primary shirts are red.");
        var kits = Select("Portugal", "Belgium", "gk3");
        Assert.That(kits.Home, Is.EqualTo("por"));
        Assert.That(kits.Away, Is.EqualTo("belaway"));
        AssertCompatible(kits);
    }

    [Test]
    public void MissingOrProhibitedKitChoicesStillLeaveAnUnusedRefereeKit()
    {
        var kits = Select("England", "Italy", null);
        Assert.That(kits.Home, Is.EqualTo("engaway"));
        Assert.That(kits.Away, Is.EqualTo("ita"));
        AssertCompatible(kits);
    }

    private static (string Home, string Away, string HomeKeeper, string AwayKeeper, string Referee) Select(
        string home, string away, string preferredKeeper)
    {
        var setup = new CampaignSetup { Format = CampaignFormat.WorldCup, GoalkeeperKitId = preferredKeeper };
        var method = KitSelection.GetMethod("Select", BindingFlags.Static | BindingFlags.NonPublic);
        return ((string, string, string, string, string))method.Invoke(null, new object[] { setup, new[] { home, away }, 0, 1 });
    }

    private static void AssertCompatible((string Home, string Away, string HomeKeeper, string AwayKeeper, string Referee) kits)
    {
        var players = new[] { kits.Home, kits.Away, kits.HomeKeeper, kits.AwayKeeper };
        Assert.That(players.Distinct().Count(), Is.EqualTo(4));
        Assert.That(CampaignSetupRules.FindKitClash(players.Select(TokenKitCatalog.GetPresetByIdOrAlias).ToArray()), Is.Empty);
        Assert.That(TokenKitCatalog.GetPresetByIdOrAlias(kits.Referee), Is.Not.Null);
        Assert.That(players, Has.No.Member(kits.Referee));
    }
}
