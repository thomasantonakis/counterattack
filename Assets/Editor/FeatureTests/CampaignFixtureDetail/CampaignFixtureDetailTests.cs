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
            HomeTeam = 0, AwayTeam = 1, HomeGoals = 2, AwayGoals = 2,
            ExtraTime = true, HomePenalties = 5, AwayPenalties = 4,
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
        var detail = CampaignFixtureReport.Build(restored, "Home", "Away", home, home);

        Assert.That(detail.Score, Is.EqualTo("2 – 2 (a.e.t.) · 5 – 4 on penalties"));
        Assert.That(detail.Home.Bench, Does.Contain("14  Substitute").And.Contain("↑").And.Not.Contain("<b>"));
        Assert.That(detail.Home.Starters, Does.Contain("↓").And.Contain("■").And.Contain("+")
            .And.Not.Contain("Unavailable").And.Not.Contain("4-4-2"));
        Assert.That(detail.Home.Goals, Does.Contain("28′ (Keeper)").And.Contain("71′ (p)").And.Not.Contain("Home"));
        Assert.That(detail.Home.Incidents, Does.Contain("39′").And.Contain("■").And.Contain("+")
            .And.Not.Contain("Yellow").And.Not.Contain("Injury").And.Not.Contain("<b>"));
        Assert.That(detail.Away.Goals, Is.Empty);
        Assert.That(detail.Away.Starters, Does.Contain("Squad data unavailable"));
    }

    [Test]
    public void ShootoutUsesRecordedOrderAndOnlyShowsAttemptsThatWereTaken()
    {
        var fixture = new CampaignFixture
        {
            HomeGoals = 1, AwayGoals = 1, HomePenalties = 2, AwayPenalties = 1,
            ShootoutKicks = new()
            {
                new CampaignPenaltyKick { Jersey = 8, Scored = true },
                new CampaignPenaltyKick { Home = true, Jersey = 7, Scored = true },
                new CampaignPenaltyKick { Jersey = 9 },
                new CampaignPenaltyKick { Home = true, Jersey = 11, Scored = true }
            }
        };
        var players = new System.Collections.Generic.Dictionary<int, string> { [7] = "Home first", [8] = "Away first",
            [9] = "Away second", [11] = "Home second" };
        var report = CampaignFixtureReport.Build(fixture, "Home", "Away", players, players);

        Assert.That(report.HasShootout, Is.True);
        Assert.That(report.Home.Kicks, Is.EqualTo(new[]
        {
            "Home first <mspace=0.85em><sprite name=\"Scored\" tint=1 color=#82E6AA></mspace>", "Home second <mspace=0.85em><sprite name=\"Scored\" tint=1 color=#82E6AA></mspace>"
        }));
        Assert.That(report.Away.Kicks, Is.EqualTo(new[]
        {
            "<mspace=0.85em><sprite name=\"Scored\" tint=1 color=#82E6AA></mspace> Away first", "<mspace=0.85em><size=135%><color=#FF797D>×</color></size></mspace> Away second"
        }));
        fixture.ShootoutKicks.RemoveAt(2);
        Assert.That(CampaignFixtureReport.Build(fixture, "Home", "Away", players, players).Away.Kicks, Has.Length.EqualTo(1));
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
