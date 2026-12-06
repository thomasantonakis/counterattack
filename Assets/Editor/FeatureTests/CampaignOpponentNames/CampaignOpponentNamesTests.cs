using System.Linq;
using NUnit.Framework;

public sealed class CampaignOpponentNamesTests
{
    private static readonly string[] RegularNames =
    {
        "Spreadsheet Spartans", "SC Ontario", "Midwest Bruins FC", "AS Romans", "Aurora FC",
        "Wasatch Woodpeckers FC", "FCD Vignareal", "AFC Sheffield", "Dynamo Giffen IF", "Priory Thistle",
        "Jedi Knights FC", "FC Grün-Weiß Galoppa", "FC Paços de Ferreira", "Willen Hatters",
        "Pingu Family FC", "ES Val Baugeois", "Winfield Wanderers", "Bielsismo", "Swanley Wanderers",
        "Zenit Belgica", "Uzice United", "Athens Hounds", "Football Fortunes", "FC Caley", "Warsaw Snapshooters"
    };

    [Category("CpuOnlyKit")]
    [TestCase("My Club", null)]
    [TestCase("Aurora FC", "Aurora FC")]
    [TestCase("AS ROma", "AS Romans")]
    [TestCase("AS Rom", null)]
    [TestCase("  aurroa f.c. ", "Aurora FC")]
    [TestCase("Grun-Weiss Galoppa", "FC Grün-Weiß Galoppa")]
    [TestCase("Pacos de Ferreira", "FC Paços de Ferreira")]
    [TestCase("Aurora City", null)]
    public void FullLeagueUsesReserveOnlyToReplaceAConflictingName(string playerName, string excludedName)
    {
        var names = DraftNames(playerName, 26, 17);
        var expected = excludedName == null
            ? RegularNames
            : RegularNames.Where(name => name != excludedName).Append("Squidward Tentacles").ToArray();

        Assert.That(names[0], Is.EqualTo(playerName));
        Assert.That(names.Skip(1), Is.EquivalentTo(expected));
    }

    [TestCase("AURORA", "Aurora FC")]
    [TestCase("AS ROma", "AS Romans")]
    public void SmallerLeagueOmitsBothTheConflictingNameAndReserve(string playerName, string excludedName)
    {
        var names = DraftNames(playerName, 25, 17);
        Assert.That(names.Skip(1), Is.EquivalentTo(RegularNames.Where(name => name != excludedName)));
    }

    [Test]
    public void SmallerLeagueDrawVariesWithSeed()
    {
        var first = DraftNames("My Club", 4, 17).Skip(1).ToArray();
        var second = DraftNames("My Club", 4, 71).Skip(1).ToArray();

        Assert.That(first, Is.Unique);
        Assert.That(first, Is.SubsetOf(RegularNames));
        Assert.That(second, Is.Not.EquivalentTo(first));
    }

    private static string[] DraftNames(string playerName, int teamCount, int seed)
    {
        bool previousEnforcement = OfflineContentAccess.Enabled;
        try
        {
            OfflineContentAccess.Enabled = false;
            var setup = new CampaignSetup { TeamName = playerName, TeamCount = teamCount, Format = CampaignFormat.Season };
            return CampaignDraft.FromCatalog(setup, new System.Random(seed)).Teams.Select(team => team.Name).ToArray();
        }
        finally
        {
            OfflineContentAccess.Enabled = previousEnforcement;
        }
    }
}
