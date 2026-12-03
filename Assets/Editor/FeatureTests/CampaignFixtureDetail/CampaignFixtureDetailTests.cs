using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;

[Category("CampaignFixtureDetail")]
public sealed class CampaignFixtureDetailTests
{
    [Test]
    public void SavedSquadsRenderOnlyRegisteredPlayersWithTimedEventsAndSubstitutionMarkers()
    {
        var fixture = new CampaignFixture
        {
            HomeTeam = 0, AwayTeam = 1,
            HomeStartingLineup = new CampaignStartingLineup { Formation = "4-4-2", Jerseys = new[] { 1, 7, 0 } },
            HomeBench = new[] { 14 }
        };
        fixture.Events.Add(new CampaignMatchEvent { Team = 0, Jersey = 7, Kind = CampaignMatchEventKind.Goal,
            Minute = 28, AssistJersey = 1 });
        fixture.Events.Add(new CampaignMatchEvent { Team = 0, Jersey = 7, Kind = CampaignMatchEventKind.YellowCard, Minute = 33 });
        fixture.Events.Add(new CampaignMatchEvent { Team = 0, Jersey = 7, Kind = CampaignMatchEventKind.Injury, Minute = 39 });
        fixture.Events.Add(new CampaignMatchEvent { Team = 0, Jersey = 7, Kind = CampaignMatchEventKind.Substitution,
            Minute = 39, SubstituteJersey = 14 });
        fixture.Events.Add(new CampaignMatchEvent { Team = 0, Jersey = 14, Kind = CampaignMatchEventKind.Goal,
            Minute = 71, Penalty = true });
        var restored = JsonConvert.DeserializeObject<CampaignFixture>(JsonConvert.SerializeObject(fixture));
        var home = new System.Collections.Generic.Dictionary<int, string> { [1] = "Keeper", [7] = "Starter",
            [14] = "Substitute", [15] = "Unavailable" };
        var detail = CampaignFixtureReport.Build(restored, "Home", "Away", "2 – 0", home, home);

        Assert.That(detail.HomeSquad, Does.Contain("14</b>  Substitute").And.Contain("↑")
            .And.Contain("↓").And.Contain("■").And.Contain("+"));
        Assert.That(detail.HomeSquad, Does.Not.Contain("Unavailable").And.Not.Contain("4-4-2"));
        Assert.That(detail.Events, Does.Contain("28′ (Keeper)").And.Contain("71′ (p)").And.Contain("39′"));
        Assert.That(detail.AwaySquad, Does.Contain("Squad data unavailable"));
    }

    [TestCase(1, 1, 0)]
    [TestCase(2, 1, 1)]
    [TestCase(3, 1, 0)]
    [TestCase(5, 1, 1)]
    [TestCase(5, 2, 1)]
    public void EveryThirdNewYellowAddsOneMatchAndIsAppliedOnce(int prior, int yellows, int expected)
    {
        var days = Enumerable.Range(1, 3).Select(number => new CampaignMatchDay
        {
            Number = number,
            Fixtures = new[] { new CampaignFixture
            {
                Home = new CampaignEntrant { Index = 0 }, Away = new CampaignEntrant { Index = 1 }
            } }
        }).ToArray();
        var save = new CampaignSave
        {
            Setup = new CampaignSetup { Format = CampaignFormat.League, TeamCount = 2 },
            Calendar = new CampaignCalendar { MatchDays = days, Teams = new[] { "Home", "Away" } },
            Rosters = Enumerable.Range(0, 2).Select(_ => new CampaignRoster
            {
                Players = Enumerable.Range(1, CampaignDraft.SquadSize).ToDictionary(jersey => jersey,
                    jersey => new CampaignRosterPlayer { name = $"Player {jersey}" })
            }).ToArray()
        };
        save.PlayerStats[0] = new() { [7] = new CampaignPlayerStatistics { YellowCards = prior } };
        var progress = new CampaignMatchDayProgress(save, _ => throw new System.InvalidOperationException("No roll for accumulated yellows."));
        Assert.That(progress.Advance(), Is.True);
        var fixture = progress.PendingPlayerMatch;
        var booked = new[] { new CampaignMatchPlayerResult(0, 7, new MatchManager.PlayerStats { yellowCards = yellows }) };
        progress.CompletePlayedMatch(fixture, 0, 0, false, null, null, booked);
        progress.CompletePlayedMatch(fixture, 0, 0, false, null, null, booked);
        Assert.That(save.PlayerStats[0][7].YellowCards, Is.EqualTo(prior + yellows));
        Assert.That(save.PlayerStats[0][7].SuspensionMatchesRemaining, Is.EqualTo(expected));

        Assert.That(progress.Advance(), Is.True);
        Assert.That(progress.Lineup(0).Contains(7), Is.EqualTo(expected == 0));
        progress.CompletePlayedMatch(progress.PendingPlayerMatch, 0, 0, false, null, null,
            System.Array.Empty<CampaignMatchPlayerResult>());
        Assert.That(progress.Lineup(0), Has.Member(7));
    }
}
