using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

public sealed class CampaignOpponentKitsTests
{
    private static readonly Type MatchKits = typeof(CampaignRoomMatch).Assembly.GetType("CampaignMatchKits", true);
    private const BindingFlags InternalStatic = BindingFlags.Static | BindingFlags.NonPublic;

    [Test]
    public void EveryNamedOpponentHasThreeDistinctCatalogChoices()
    {
        var draft = CampaignDraft.FromCatalog(new CampaignSetup
        {
            TeamName = "My Club", TeamCount = 26, Format = CampaignFormat.Season
        }, new Random(17));

        var opponents = draft.Teams.Skip(1).Select(team => team.Name).Append("Squidward Tentacles");
        var preferred = (IReadOnlyDictionary<string, string[]>)MatchKits.GetField("OpponentKitIds", InternalStatic)?.GetValue(null);
        Assert.That(preferred, Is.Not.Null);
        Assert.That(preferred.Keys, Is.EquivalentTo(opponents));
        foreach (var entry in preferred)
        {
            Assert.That(entry.Value, Has.Length.EqualTo(3).And.Unique, entry.Key);
            Assert.That(entry.Value.All(id => TokenKitCatalog.GetAllPresets().Any(kit => kit.Id == id && !CampaignSetupRules.IsGoalkeeperKit(kit))),
                Is.True, entry.Key);
        }
    }

    [TestCase(0, 1)]
    [TestCase(1, 0)]
    public void SquidUsesFirstChoiceWhenCompatibleAndGetsVariedKeeperKits(int home, int away)
    {
        var setup = new CampaignSetup { Format = CampaignFormat.Season, HomeKitId = "Liverpool", GoalkeeperKitId = "gk1" };
        var names = new[] { "My Club", "Squidward Tentacles" };
        var cpuKeepers = new HashSet<string>();
        var method = MatchKits.GetMethod("SelectWithRandom", InternalStatic);
        Assert.That(method, Is.Not.Null);
        for (int seed = 0; seed < 12; seed++)
        {
            var kits = ((string Home, string Away, string HomeKeeper, string AwayKeeper, string Referee))
                method.Invoke(null, new object[] { setup, names, home, away, new Random(seed) });
            bool cpuHome = home != 0;
            Assert.That(cpuHome ? kits.Home : kits.Away, Is.EqualTo("Squid"));
            Assert.That(cpuHome ? kits.Away : kits.Home, Is.EqualTo("Liverpool"));
            var players = new[] { kits.Home, kits.Away, kits.HomeKeeper, kits.AwayKeeper };
            Assert.That(CampaignSetupRules.FindKitClash(players.Select(TokenKitCatalog.GetPresetByIdOrAlias).ToArray()), Is.Empty);
            Assert.That(cpuHome ? kits.AwayKeeper : kits.HomeKeeper, Is.EqualTo("gk1"));
            cpuKeepers.Add(cpuHome ? kits.HomeKeeper : kits.AwayKeeper);
        }
        Assert.That(cpuKeepers.Count, Is.GreaterThan(1));
    }

    [Test]
    public void ClashingFirstChoiceUsesAnOpponentsNextPreference()
    {
        var setup = new CampaignSetup { Format = CampaignFormat.Season, HomeKitId = "Squid", GoalkeeperKitId = "gk1" };
        var kits = ((string Home, string Away, string HomeKeeper, string AwayKeeper, string Referee))
            MatchKits.GetMethod("Select", InternalStatic).Invoke(null, new object[] { setup, new[] { "My Club", "Squidward Tentacles" }, 0, 1 });
        Assert.That(kits.Home, Is.EqualTo("Squid"));
        Assert.That(kits.Away, Is.EqualTo("Valencia Away"));
    }

    [TestCase("021", "Liverpool")]
    [TestCase("028", "Olympiacos")]
    [TestCase("220", "Roma away")]
    [TestCase("221", "Roma")]
    [TestCase("Roma", "Roma")]
    [TestCase("Roma away", "Roma away")]
    [TestCase("169", "169")]
    public void SavedKitReferencesResolve(string savedId, string activeId)
    {
        Assert.That(TokenKitCatalog.GetPresetByIdOrAlias(savedId)?.Id, Is.EqualTo(activeId));
    }
}
