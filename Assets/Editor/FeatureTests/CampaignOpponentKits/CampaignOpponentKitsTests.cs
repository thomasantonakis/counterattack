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

    [Category("CpuOnlyKit")]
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
    [Category("CpuOnlyKit")]
    public void ReservedKitIsIgnoredForThePlayerAndForOtherCpuClubs()
    {
        var setup = new CampaignSetup { Format = CampaignFormat.Season, HomeKitId = "Squid", GoalkeeperKitId = "gk1" };
        Assert.That(CampaignSetupRules.Validate(setup, 26), Does.Contain("available campaign kit"));
        var select = MatchKits.GetMethod("Select", InternalStatic);
        var reserve = ((string Home, string Away, string HomeKeeper, string AwayKeeper, string Referee))
            select.Invoke(null, new object[] { setup, new[] { "My Club", "Squidward Tentacles" }, 0, 1 });
        Assert.That(reserve.Home, Is.Not.EqualTo("Squid"));
        Assert.That(reserve.Away, Is.EqualTo("Squid"));

        var regular = ((string Home, string Away, string HomeKeeper, string AwayKeeper, string Referee))
            select.Invoke(null, new object[] { setup, new[] { "My Club", "Team 8" }, 0, 1 });
        Assert.That(new[] { regular.Home, regular.Away }, Does.Not.Contain("Squid"));
    }

    [TestCase("021", "Liverpool")]
    [TestCase("028", "Olympiacos")]
    [TestCase("220", "Roma away")]
    [TestCase("221", "Roma")]
    [TestCase("059", "Torino")]
    [TestCase(" Groningen Horiz ", "Groningen H")]
    [TestCase("Roma", "Roma")]
    [TestCase("Roma away", "Roma away")]
    [TestCase("169", "169")]
    public void SavedKitReferencesResolve(string savedId, string activeId)
    {
        Assert.That(TokenKitCatalog.GetPresetByIdOrAlias(savedId)?.Id, Is.EqualTo(activeId));
    }
}
