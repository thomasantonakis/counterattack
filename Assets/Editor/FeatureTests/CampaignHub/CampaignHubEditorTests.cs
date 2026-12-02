using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

[Category("CampaignHub")]
public sealed class CampaignHubEditorTests
{
    [Test]
    public void DefaultLineupKeepsRosterShirtNumbersAndTheExactCalendar()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var store = new CampaignSaveStore(folder);
        try
        {
            var setup = new CampaignSetup
            {
                Format = CampaignFormat.WorldCup, TeamCount = 16, TeamName = "Greece", InternationalTeam = "Greece"
            };
            var slot = store.Create(setup, null, out var saved);
            var hub = new CampaignHubData(saved);
            var jerseys = hub.EditDefaultLineup();
            var roster = hub.Roster(0);
            Assert.That(roster.Keys, Is.EquivalentTo(Enumerable.Range(1, CampaignDraft.SquadSize)));
            Assert.That(roster[1], Is.Not.EqualTo(roster[12]));
            (jerseys[0], jerseys[11]) = (jerseys[11], jerseys[0]);
            (jerseys[1], jerseys[17]) = (jerseys[17], jerseys[1]);

            store.SaveDefaultLineup(slot, jerseys);
            var loaded = store.Load(slot);
            Assert.That(loaded.DefaultLineup, Is.EqualTo(jerseys));
            Assert.That(new CampaignHubData(loaded).Roster(0), Is.EquivalentTo(roster));
            Assert.That(JToken.DeepEquals(JObject.FromObject(loaded.Calendar), JObject.FromObject(saved.Calendar)), Is.True);

            (jerseys[0], jerseys[1]) = (jerseys[1], jerseys[0]);
            Assert.Throws<InvalidDataException>(() => store.SaveDefaultLineup(slot, jerseys));
            Assert.That(store.Load(slot).DefaultLineup[0], Is.EqualTo(12));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public void NextMatchSkipsByesAndDisplaysNamesFromSavedTeams()
    {
        var setup = new CampaignSetup
        {
            Format = CampaignFormat.League, TeamCount = 5, TeamName = "My Team",
            LeagueSchedule = CampaignLeagueSchedule.SingleRoundRobin
        };
        var calendar = CampaignScheduleBuilder.Build(setup, new[] { "My Team", "Bravo", "Charlie", "Delta", "Echo" }, new Random(7));
        var hub = new CampaignHubData(new CampaignSave { Setup = setup, Calendar = calendar });
        var next = hub.NextPlayerFixture().Value;
        Assert.That(hub.FixtureName(next.Fixture), Does.Contain("My Team"));
        Assert.That(calendar.MatchDays.TakeWhile(day => day != next.Day).All(day => day.ByeTeams.Contains(0)), Is.True);
        Assert.That(CampaignHubData.DayName(next.Day), Is.EqualTo($"League · MD{next.Day.Number}"));
    }

    [Test]
    public void WorldCupTeamFilterCanReadAllSixteenNationalRosters()
    {
        var setup = new CampaignSetup
        {
            Format = CampaignFormat.WorldCup, TeamName = "Greece", InternationalTeam = "Greece", TeamCount = 16
        };
        var names = CreateNewGameManager.LoadWorldCupNationalities().Distinct().ToArray();
        var calendar = CampaignScheduleBuilder.Build(setup, names, new Random(11));
        var hub = new CampaignHubData(new CampaignSave { Setup = setup, Calendar = calendar });
        Assert.That(hub.Teams.Count, Is.EqualTo(16));
        for (int index = 0; index < hub.Teams.Count; index++)
            Assert.That(hub.Roster(index).Values, Has.Count.EqualTo(CampaignDraft.SquadSize), hub.Teams[index]);
    }
}
