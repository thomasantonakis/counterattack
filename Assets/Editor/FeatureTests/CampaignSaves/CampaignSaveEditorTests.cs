using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

[Category("CampaignSaves")]
public sealed class CampaignSaveEditorTests
{
    private CampaignSaveStore store;

    [SetUp]
    public void SetUp() => store = new CampaignSaveStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(store.FolderPath)) Directory.Delete(store.FolderPath, recursive: true);
    }

    [Test]
    public void ConfirmedSeasonRoundTripsSettingsCupDrawAndEveryNumberedRoster()
    {
        var setup = new CampaignSetup
        {
            Format = CampaignFormat.Season, TeamName = "Named Club", TeamCount = 5,
            LeagueSchedule = CampaignLeagueSchedule.DoubleRoundRobin,
            KnockoutSchedule = CampaignKnockoutSchedule.HomeAndAway, AwayGoals = true,
            MatchTieBreaker = CampaignMatchTieBreaker.Penalties,
            StandingsTieBreaker = CampaignStandingsTieBreaker.OverallSeasonFirst,
            PlayerAssistance = 3, HomeKitId = "home", AwayKitId = "away",
            ThirdKitId = "third", GoalkeeperKitId = "keeper"
        };
        typeof(CampaignSetup).GetProperty(nameof(CampaignSetup.CupDraw))
            .SetValue(setup, SeasonCupQualification.ForTeams(5).Draw(new Random(5)));
        var draft = CampaignDraft.FromCatalog(setup, new Random(7));
        Assert.Throws<InvalidDataException>(() => store.Create(setup, draft, out _));

        while (!draft.IsComplete)
        {
            int teamIndex = draft.CurrentTeamIndex;
            var card = draft.Available[0];
            Assert.That(teamIndex == CampaignDraft.HumanTeamIndex
                ? draft.TryHumanPick(card) : draft.TryCpuPick(teamIndex, card), Is.True);
        }
        Assert.That(draft.SwapHumanJerseys(1, 12), Is.True);
        Assert.That(draft.SwapHumanJerseys(2, 18), Is.True);
        Assert.That(draft.Confirm(), Is.True);

        Guid slot = store.Create(setup, draft, out var saved);
        var loaded = store.Load(slot);
        Assert.That(loaded.CreatedUtc, Is.EqualTo(saved.CreatedUtc));
        Assert.That(JToken.DeepEquals(JObject.FromObject(loaded.Calendar), JObject.FromObject(saved.Calendar)), Is.True);
        Assert.That(loaded.Calendar.MatchDays[loaded.Calendar.MatchDays.Length - 2].Stage, Is.EqualTo(CampaignStage.Final));
        Assert.That(JToken.DeepEquals(JObject.FromObject(loaded.Setup), JObject.FromObject(setup)), Is.True);
        Assert.That(loaded.Setup.CupDraw.QualifyingMatches, Is.EqualTo(setup.CupDraw.QualifyingMatches));
        Assert.That(loaded.Setup.CupDraw.DirectEntries, Is.EqualTo(setup.CupDraw.DirectEntries));
        Assert.That(loaded.Rosters.Select(roster => roster.TeamName), Is.EqualTo(draft.Teams.Select(team => team.Name)));

        for (int teamIndex = 0; teamIndex < draft.Teams.Count; teamIndex++)
        {
            var team = draft.Teams[teamIndex];
            var players = loaded.Rosters[teamIndex].Players;
            Assert.That(players.Keys, Is.EquivalentTo(Enumerable.Range(1, CampaignDraft.SquadSize)));
            foreach (var (jersey, savedPlayer) in players)
            {
                if (CampaignDraft.IsGoalkeeperJersey(jersey))
                {
                    var keeper = team.GoalkeeperAt(jersey);
                    Assert.That((savedPlayer.name, savedPlayer.Country, savedPlayer.saving),
                        Is.EqualTo((keeper.Name, keeper.Country, keeper.Saving)));
                }
                else
                {
                    var player = team.OutfielderAt(jersey);
                    Assert.That((savedPlayer.name, savedPlayer.Country, savedPlayer.shooting),
                        Is.EqualTo((player.Name, player.Country, player.Shooting)));
                }
            }
        }
    }

    [Test]
    public void WorldCupBrowsesAndDeletesBySlotWithDamagedSavesPresent()
    {
        Assert.That(store.Browse(out int unreadable), Is.Empty);
        Assert.That(unreadable, Is.Zero);
        var setup = new CampaignSetup
        {
            Format = CampaignFormat.WorldCup, TeamCount = 16, TeamName = "Greece", InternationalTeam = "Greece"
        };
        var first = store.Create(setup, null, out _);
        var second = store.Create(setup, null, out _);
        File.WriteAllText(Path.Combine(store.FolderPath, Guid.NewGuid().ToString("N") + ".json"), "{");
        File.WriteAllText(Path.Combine(store.FolderPath, Guid.NewGuid().ToString("N") + ".json"), "{\"version\":99}");
        File.WriteAllText(Path.Combine(store.FolderPath, Guid.NewGuid().ToString("N") + ".tmp"), "{");

        Assert.That(store.Browse(out unreadable).Select(row => row.Slot), Is.EquivalentTo(new[] { first, second }));
        Assert.That(unreadable, Is.EqualTo(2));
        Assert.That(store.Load(second).Setup.InternationalTeam, Is.EqualTo("Greece"));
        Assert.That(store.Load(second).Rosters, Is.Empty);

        store.Delete(first);
        Assert.Throws<FileNotFoundException>(() => store.Load(first));
        Assert.That(store.Browse(out _).Select(row => row.Slot), Is.EqualTo(new[] { second }));
    }
}
