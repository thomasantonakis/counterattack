using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;

[Category("CampaignRotation")]
public sealed class CampaignRotationTests
{
    [Test]
    public void RotatesBothTeamsBeforeStreaksReachFourAndPreservesKeepers()
    {
        var save = Save(Enumerable.Range(1, 8).Select(number => Day(number, CampaignStage.League)).ToArray());
        var progress = new CampaignMatchDayProgress(save, _ => 0);
        var used = Enumerable.Range(0, 2).Select(_ => new System.Collections.Generic.HashSet<int>()).ToArray();

        foreach (var day in save.Calendar.MatchDays)
        {
            Assert.That(progress.Advance(), Is.True);
            var fixture = progress.PendingPlayerMatch;
            Assert.That(fixture, Is.SameAs(day.Fixtures[0]));
            Assert.That(progress.SimulatePlayer(), Is.True);

            foreach (var (team, plan) in new[] { (0, fixture.HomeStartingLineup), (1, fixture.AwayStartingLineup) })
            {
                Assert.That(plan.Jerseys, Has.Length.EqualTo(11));
                Assert.That(plan.Jerseys.Distinct().Count(), Is.EqualTo(11));
                Assert.That(plan.Jerseys[0], Is.EqualTo(1));
                Assert.That(plan.Jerseys.Skip(1), Has.None.EqualTo(12));
                Assert.That(plan.ChangesFromStrongest, Is.InRange(2, 4));
                Assert.That(new[] { "4-2-3-1", "3-5-2", "3-4-3", "4-4-2" }, Does.Contain(plan.Formation));
                Assert.That(save.PlayerStats[team].Where(pair => pair.Key != 1 && pair.Key != 12)
                    .Max(pair => pair.Value.Consecutive), Is.LessThanOrEqualTo(3));
                used[team].UnionWith(plan.Jerseys);
            }
        }

        Assert.That(save.PlayerStats[0][1].Consecutive, Is.EqualTo(8));
        Assert.That(progress.Lineup(0)[0], Is.EqualTo(1));
        Assert.That(used.All(team => team.Count > 11), Is.True);
        var restored = JsonConvert.DeserializeObject<CampaignSave>(JsonConvert.SerializeObject(save));
        Assert.That(restored.Calendar.MatchDays.Last().Fixtures[0].HomeStartingLineup.Jerseys,
            Is.EqualTo(save.Calendar.MatchDays.Last().Fixtures[0].HomeStartingLineup.Jerseys));
    }

    [Test]
    public void CupAndCloseLeagueFixturesKeepMoreFirstChoicePlayers()
    {
        Assert.That(PreviewChanges(CampaignStage.QuarterFinal, 0), Is.EqualTo(2));
        Assert.That(PreviewChanges(CampaignStage.League, 2), Is.EqualTo(3));
        Assert.That(PreviewChanges(CampaignStage.League, 3), Is.EqualTo(4));
    }

    [Test]
    public void SelectionExcludesSuspendedInjuredAndExhaustedPlayersIncludingAnInjuredKeeper()
    {
        var save = Save(Day(1, CampaignStage.League));
        save.PlayerStats[0] = new()
        {
            [1] = new CampaignPlayerStatistics { Consecutive = 9, InjuryMatchesRemaining = 1 },
            [12] = new CampaignPlayerStatistics { Consecutive = 9 },
            [3] = new CampaignPlayerStatistics { SuspensionMatchesRemaining = 1 },
            [4] = new CampaignPlayerStatistics { InjuryMatchesRemaining = 1 },
            [5] = new CampaignPlayerStatistics { Consecutive = 4 }
        };
        var progress = new CampaignMatchDayProgress(save, _ => 0);
        Assert.That(progress.Advance(), Is.True);
        var preview = progress.PlanSimulatedLineup(progress.PendingPlayerMatch, 0);
        Assert.That(preview.Jerseys[0], Is.EqualTo(12));
        Assert.That(preview.Jerseys.Intersect(new[] { 1, 3, 4, 5 }), Is.Empty);
        var fixture = progress.PendingPlayerMatch;
        Assert.That(progress.SimulatePlayer(), Is.True);
        Assert.That(fixture.HomeStartingLineup.Jerseys, Is.EqualTo(preview.Jerseys));
        Assert.That(save.PlayerStats[0][12].Consecutive, Is.EqualTo(10));
        Assert.That(save.PlayerStats[0][1].Appearances, Is.Zero);
        Assert.That(save.PlayerStats[0][3].Appearances, Is.Zero);
    }

    [Test]
    public void RotationAssignsSpecialistsToDefensiveAndAttackingRoles()
    {
        var save = Save(Day(1, CampaignStage.QuarterFinal));
        var defenders = save.Rosters[0].Players;
        defenders[2] = new CampaignRosterPlayer { tackling = 6, heading = 6, resilience = 6 };
        defenders[9] = new CampaignRosterPlayer { shooting = 6, heading = 6, pace = 6, resilience = 6 };
        var progress = new CampaignMatchDayProgress(save, _ => 0);
        Assert.That(progress.Advance(), Is.True);
        var plan = progress.PlanSimulatedLineup(progress.PendingPlayerMatch, 0);
        int backSlots = plan.Formation.StartsWith("4") ? 4 : 3;
        Assert.That(plan.Jerseys.Skip(1).Take(backSlots), Does.Contain(2));
        int[] strikerSlots = plan.Formation switch
        {
            "3-5-2" => new[] { 8, 10 },
            "4-4-2" => new[] { 8, 9 },
            _ => new[] { 8 }
        };
        Assert.That(strikerSlots.Select(index => plan.Jerseys[index]), Does.Contain(9));
        Assert.That(plan.RotatedIn, Has.Length.EqualTo(plan.ChangesFromStrongest));
    }

    private static int PreviewChanges(CampaignStage stage, int priorWins)
    {
        var existing = Enumerable.Range(1, priorWins).Select(number => Day(number, CampaignStage.League)).ToArray();
        foreach (var day in existing)
        {
            var fixture = day.Fixtures[0];
            fixture.HomeGoals = 1;
            fixture.AwayGoals = 0;
        }
        var upcoming = Day(priorWins + 1, stage);
        var save = Save(existing.Append(upcoming).ToArray());
        save.CurrentMatchDay = priorWins - 1;
        var progress = new CampaignMatchDayProgress(save, _ => 0);
        Assert.That(progress.Advance(), Is.True);
        return progress.PlanSimulatedLineup(progress.PendingPlayerMatch, 0).ChangesFromStrongest;
    }

    private static CampaignMatchDay Day(int number, CampaignStage stage) => new()
    {
        Number = number,
        Stage = stage,
        Fixtures = new[] { new CampaignFixture
        {
            Home = new CampaignEntrant { Index = 0 }, Away = new CampaignEntrant { Index = 1 }
        } }
    };

    private static CampaignSave Save(params CampaignMatchDay[] days) => new()
    {
        Setup = new CampaignSetup { Format = CampaignFormat.Season, TeamCount = 2 },
        Calendar = new CampaignCalendar { MatchDays = days, Teams = new[] { "Home", "Away" } },
        Rosters = Enumerable.Range(0, 2).Select(team => new CampaignRoster
        {
            Players = Enumerable.Range(1, CampaignDraft.SquadSize).ToDictionary(jersey => jersey,
                jersey => new CampaignRosterPlayer { name = $"{team}:{jersey}", pace = 1 + jersey % 6,
                    dribbling = 1 + jersey % 4, tackling = 1 + jersey % 5, heading = 1 + jersey % 4,
                    highPass = 1 + jersey % 6, shooting = 1 + jersey % 4, resilience = 6,
                    saving = jersey == 1 ? 6 : 3 })
        }).ToArray()
    };
}
