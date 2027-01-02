using Newtonsoft.Json;
using NUnit.Framework;

public sealed class CampaignManagerTests
{
    [TestCase("Mike Bassett", "Mike Bassett")]
    [TestCase("Ted Lasso", "Ted Lasso")]
    [TestCase("Carletto", "Carletto")]
    [TestCase("Ultra Hard", "Mike Bassett")]
    public void SavedCampaignKeepsTheOpponentAcrossHomeAndAwayGames(string selection, string expected)
    {
        var save = new CampaignSave { Setup = new CampaignSetup { AIDifficulty = selection } };
        var restored = JsonConvert.DeserializeObject<CampaignSave>(JsonConvert.SerializeObject(save));
        AssertManagers(restored.Setup.AIDifficulty, false, true, null, expected);
        AssertManagers(restored.Setup.AIDifficulty, true, false, expected, null);
    }

    [TestCase("Mike Bassett")]
    [TestCase("Ted Lasso")]
    public void TwoCpuTeamsUseTheSelectedManager(string selection)
        => AssertManagers(selection, true, true, selection, selection);

    private static void AssertManagers(string selection, bool homeCpu, bool awayCpu, string home, string away)
    {
        var managers = CreateNewGameManager.ResolveMatchManagers(selection, homeCpu, awayCpu);
        var settings = new MatchManager.GameSettings
        {
            gameMode = ApplicationManager.SinglePlayerGameMode,
            homeRoomPersona = managers.home, awayRoomPersona = managers.away
        };
        Assert.That(AIManager.GafferOf(settings, "Home"), Is.EqualTo(home));
        Assert.That(AIManager.GafferOf(settings, "Away"), Is.EqualTo(away));
    }
}
