using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;

[Category("CampaignMatchDay")]
public sealed class CampaignMatchDayEditorTests
{
    [Test]
    public void AdvanceStopsAtHumanFixtureAndSimulatingItFinishesTheDay()
    {
        var before = Fixture(1, 2);
        var human = Fixture(0, 3);
        var after = Fixture(4, 5);
        var next = Fixture(0, 1);
        var save = Save(Day(CampaignStage.League, 0, before, human, after), Day(CampaignStage.League, 0, next));
        save.DefaultLineup = Enumerable.Range(1, 18).ToArray();
        (save.DefaultLineup[1], save.DefaultLineup[17]) = (save.DefaultLineup[17], save.DefaultLineup[1]);
        var progress = new CampaignMatchDayProgress(save, _ => 0);

        Assert.That(save.CurrentMatchDay, Is.EqualTo(-1));
        Assert.That(progress.Advance(), Is.True);
        Assert.That(save.CurrentMatchDay, Is.Zero);
        Assert.That(progress.PendingPlayerMatch, Is.SameAs(human));
        Assert.That(before.HomeGoals, Is.EqualTo(1));
        Assert.That(after.Played, Is.False);
        Assert.That(progress.Advance(), Is.False);

        Assert.That(progress.SimulatePlayer(), Is.True);
        Assert.That((human.HomeGoals.Value, human.AwayGoals.Value), Is.EqualTo((1, 1)));
        Assert.That((after.HomeGoals.Value, after.AwayGoals.Value), Is.EqualTo((1, 1)));
        int shooter = human.HomeStartingLineup.Jerseys[1];
        Assert.That(save.PlayerStats[0][shooter].Goals, Is.EqualTo(1));
        Assert.That(save.PlayerStats[0][shooter].Appearances, Is.EqualTo(1));
        Assert.That(save.PlayerStats[0].Keys, Is.EquivalentTo(human.HomeStartingLineup.Jerseys));
        Assert.That(progress.Lineup(0)[1], Is.EqualTo(18));
        Assert.That(save.PlayerStats.Values.SelectMany(players => players.Values)
            .All(player => player.YellowCards == 0 && player.RedCards == 0), Is.True);
        Assert.That(save.PlayerStats[0].Values.Sum(player => player.Assists), Is.EqualTo(1));
        Assert.That(progress.SimulatePlayer(), Is.False);
        Assert.That(progress.CanAdvance, Is.True);
        Assert.That(next.Played, Is.False);
        var restored = JsonConvert.DeserializeObject<CampaignSave>(JsonConvert.SerializeObject(save));
        Assert.That(restored.CurrentMatchDay, Is.Zero);
        Assert.That(restored.Calendar.MatchDays[0].Fixtures.Last().AwayGoals, Is.EqualTo(1));
    }

    [Test]
    public void EachAdvanceStopsOnOneCalendarDayEvenWithoutAHumanFixture()
    {
        var league = Fixture(1, 2);
        var cup = Fixture(3, 4, 1);
        var human = Fixture(0, 5);
        var save = Save(Day(CampaignStage.League, 0, league), Day(CampaignStage.QuarterFinal, 1, cup),
            Day(CampaignStage.League, 0, human));
        GiveHomeSideClearAdvantage(save, 0, 1, 2, 3);
        var progress = new CampaignMatchDayProgress(save, _ => 0);

        Assert.That(progress.Advance(), Is.True);
        Assert.That(save.CurrentMatchDay, Is.Zero);
        Assert.That(league.Played, Is.True);
        Assert.That(cup.Played, Is.False);
        Assert.That(progress.PendingPlayerMatch, Is.Null);

        Assert.That(progress.Advance(), Is.True);
        Assert.That(progress.CurrentDay.Stage, Is.EqualTo(CampaignStage.QuarterFinal));
        Assert.That(cup.Played, Is.True);
        Assert.That(human.HomeTeam, Is.Null);
        Assert.That(progress.PendingPlayerMatch, Is.Null);

        Assert.That(progress.Advance(), Is.True);
        Assert.That(save.CurrentMatchDay, Is.EqualTo(2));
        Assert.That(progress.PendingPlayerMatch, Is.SameAs(human));
        Assert.That(human.Played, Is.False);
    }

    [Test]
    public void PlayedHumanResultRecordsRealStatsExactlyOnce()
    {
        var human = Fixture(2, 0);
        var after = Fixture(1, 3);
        var save = Save(Day(CampaignStage.League, 0, human, after));
        var progress = new CampaignMatchDayProgress(save, _ => 0);
        Assert.That(progress.Advance(), Is.True);
        var players = new[] { new CampaignMatchPlayerResult(0, 8,
            new MatchManager.PlayerStats { goals = 2, assists = 1, yellowCards = 1 }) };
        progress.CompletePlayedMatch(human, 0, 2, false, null, null, players);
        progress.CompletePlayedMatch(human, 0, 2, false, null, null, players);
        Assert.That(after.Played, Is.True);
        Assert.That(save.PlayerStats[0][8].Appearances, Is.EqualTo(1));
        Assert.That(save.PlayerStats[0][8].Goals, Is.EqualTo(2));
        Assert.That(save.PlayerStats[0][8].Assists, Is.EqualTo(1));
        Assert.That(save.PlayerStats[0][8].YellowCards, Is.EqualTo(1));
        Assert.That(progress.CanAdvance, Is.False);
    }

    [Test]
    public void CupUsesExtraTimeThenShootoutAndAdvancesTheWinningSlot()
    {
        var semi = Fixture(0, 1, 1);
        var otherSemi = Fixture(2, 3, 2);
        var final = new CampaignFixture
        {
            TieId = 3,
            Home = new CampaignEntrant { Kind = CampaignEntrantKind.Winner, Index = 1 },
            Away = new CampaignEntrant { Kind = CampaignEntrantKind.Winner, Index = 2 }
        };
        var save = Save(Day(CampaignStage.Semifinal, 1, semi, otherSemi), Day(CampaignStage.Final, 1, final));
        save.Setup.MatchTieBreaker = CampaignMatchTieBreaker.ExtraTimeAndPenalties;
        // Both teams score a direct shot in regulation and extra time.
        // After the second extra-time chance minute, finish its four rolls and enter the shootout.
        var shootout = new Queue<int>(new[] { 0, 5, 0, 0, 5, 0, 0, 5, 0, 0 });
        int extraTimeMinutes = 0;
        int remainingChanceRolls = 4;
        var progress = new CampaignMatchDayProgress(save, limit =>
        {
            if (limit == 15) extraTimeMinutes++;
            else if (extraTimeMinutes == 2 && remainingChanceRolls-- <= 0) return shootout.Dequeue();
            return 0;
        });
        // Give the other semifinal a known pre-existing result so this test isolates the player's tie.
        otherSemi.HomeTeam = 2;
        otherSemi.AwayTeam = 3;
        otherSemi.HomeGoals = 1;
        otherSemi.AwayGoals = 0;
        otherSemi.WinnerTeam = 2;
        Assert.That(progress.Advance(), Is.True);
        Assert.That(progress.SimulatePlayer(), Is.True);
        Assert.That((semi.HomeGoals.Value, semi.AwayGoals.Value), Is.EqualTo((2, 2)));
        Assert.That(semi.ExtraTime, Is.True);
        Assert.That((semi.HomePenalties.Value, semi.AwayPenalties.Value), Is.EqualTo((3, 0)));
        var restored = JsonConvert.DeserializeObject<CampaignFixture>(JsonConvert.SerializeObject(semi));
        Assert.That(restored.ShootoutKicks.Select(kick => kick.Home), Is.EqualTo(new[] { true, false, true, false, true, false }));
        Assert.That(restored.ShootoutKicks.Select(kick => kick.Scored), Is.EqualTo(new[] { true, false, true, false, true, false }));
        Assert.That(restored.ShootoutKicks.Where(kick => kick.Home).Select(kick => kick.Jersey),
            Is.EqualTo(semi.HomeStartingLineup.Jerseys.Skip(1).Take(3)));
        Assert.That(restored.ShootoutKicks.Where(kick => !kick.Home).Select(kick => kick.Jersey),
            Is.EqualTo(semi.AwayStartingLineup.Jerseys.Skip(1).Take(3)));
        Assert.That(save.PlayerStats[0].Values.Sum(player => player.Goals), Is.EqualTo(2));
        Assert.That(save.PlayerStats[1].Values.Sum(player => player.Goals), Is.EqualTo(2));
        Assert.That(semi.Events.Count(entry => entry.Kind == CampaignMatchEventKind.Goal), Is.EqualTo(4));
        var totals = new CampaignTeamTable(new CampaignHubData(save)).AllTeams();
        Assert.That((totals[0].GoalsFor, totals[0].GoalsAgainst), Is.EqualTo((2, 2)));
        Assert.That((totals[1].GoalsFor, totals[1].GoalsAgainst), Is.EqualTo((2, 2)));
        Assert.That(progress.Advance(), Is.True);
        Assert.That(final.HomeTeam, Is.Zero);
        Assert.That(final.AwayTeam, Is.EqualTo(2));
        Assert.That(progress.PendingPlayerMatch, Is.SameAs(final));
    }

    [TestCase(true, true)]
    [TestCase(false, false)]
    public void CupResultsImmediatelyPublishFutureOpponents(bool cpuFirst, bool simulatePlayer)
    {
        var human = Fixture(0, 1, 1);
        var cpu = Fixture(2, 3, 2);
        var final = new CampaignFixture
        {
            TieId = 3,
            Home = new CampaignEntrant { Kind = CampaignEntrantKind.Winner, Index = 1 },
            Away = new CampaignEntrant { Kind = CampaignEntrantKind.Winner, Index = 2 }
        };
        var thirdPlace = new CampaignFixture
        {
            TieId = 4,
            Home = new CampaignEntrant { Kind = CampaignEntrantKind.Loser, Index = 1 },
            Away = new CampaignEntrant { Kind = CampaignEntrantKind.Loser, Index = 2 }
        };
        var save = Save(Day(CampaignStage.Semifinal, 1, cpuFirst ? new[] { cpu, human } : new[] { human, cpu }),
            Day(CampaignStage.ThirdPlace, 1, thirdPlace), Day(CampaignStage.Final, 1, final));
        GiveHomeSideClearAdvantage(save, 0, 1, 2, 3);
        var progress = new CampaignMatchDayProgress(save, _ => 0);

        Assert.That(progress.Advance(), Is.True);
        Assert.That(final.HomeTeam, Is.Null);
        Assert.That(final.AwayTeam, Is.EqualTo(cpuFirst ? (int?)2 : null));
        Assert.That(thirdPlace.AwayTeam, Is.EqualTo(cpuFirst ? (int?)3 : null));

        if (simulatePlayer) Assert.That(progress.SimulatePlayer(), Is.True);
        else progress.CompletePlayedMatch(human, 1, 0, false, null, null, Enumerable.Empty<CampaignMatchPlayerResult>());
        Assert.That(save.CurrentMatchDay, Is.Zero);
        Assert.That(new CampaignHubData(save).FixtureName(final), Is.EqualTo("Team 0 vs Team 2"));
        Assert.That(new CampaignHubData(save).FixtureName(thirdPlace), Is.EqualTo("Team 1 vs Team 3"));
        Assert.That(final.Played, Is.False);
        Assert.That(thirdPlace.Played, Is.False);

        var restored = JsonConvert.DeserializeObject<CampaignSave>(JsonConvert.SerializeObject(save));
        Assert.That(restored.Calendar.MatchDays[2].Fixtures[0].AwayTeam, Is.EqualTo(2));
        restored.Calendar.MatchDays[2].Fixtures[0].AwayTeam = null;
        _ = new CampaignMatchDayProgress(restored, _ => 0);
        Assert.That(restored.Calendar.MatchDays[2].Fixtures[0].AwayTeam, Is.EqualTo(2));
    }

    [Test]
    public void ReturnLegUsesAggregateAndOptionalAwayGoals()
    {
        var first = Fixture(0, 1, 1);
        var second = Fixture(1, 0, 1);
        var final = Fixture(0, 2, 2);
        final.Home = new CampaignEntrant { Kind = CampaignEntrantKind.Winner, Index = 1 };
        var save = Save(Day(CampaignStage.Semifinal, 1, first), Day(CampaignStage.Semifinal, 2, second),
            Day(CampaignStage.Final, 1, final));
        save.Setup.AwayGoals = true;
        var progress = new CampaignMatchDayProgress(save, _ => 0);
        Assert.That(progress.Advance(), Is.True);
        progress.CompletePlayedMatch(first, 1, 0, false, null, null, Enumerable.Empty<CampaignMatchPlayerResult>());
        Assert.That(first.WinnerTeam, Is.Null);
        Assert.That(final.HomeTeam, Is.Null);
        Assert.That(progress.Advance(), Is.True);
        Assert.That(progress.Winner(progress.CurrentDay, second, 2, 1), Is.Zero);
        save.Setup.AwayGoals = false;
        Assert.That(progress.Winner(progress.CurrentDay, second, 2, 1), Is.Null);
        Assert.Throws<InvalidDataException>(() => progress.CompletePlayedMatch(second, 2, 1, false,
            null, null, Enumerable.Empty<CampaignMatchPlayerResult>()));
    }

    private static void GiveHomeSideClearAdvantage(CampaignSave save, int home, int away, int otherHome, int otherAway)
    {
        foreach (int team in new[] { home, otherHome }) save.Rosters[team].Players[1].saving = 6;
        foreach (int team in new[] { away, otherAway }) save.Rosters[team].Players[1].saving = 2;
    }

    private static CampaignFixture Fixture(int home, int away, int? tie = null) => new()
    {
        Home = new CampaignEntrant { Kind = CampaignEntrantKind.Team, Index = home },
        Away = new CampaignEntrant { Kind = CampaignEntrantKind.Team, Index = away },
        TieId = tie
    };

    private static CampaignMatchDay Day(CampaignStage stage, int leg, params CampaignFixture[] fixtures) =>
        new() { Stage = stage, Leg = leg, Fixtures = fixtures };

    private static CampaignSave Save(params CampaignMatchDay[] days)
    {
        string[] names = Enumerable.Range(0, 6).Select(index => "Team " + index).ToArray();
        return new CampaignSave
        {
            Setup = new CampaignSetup { Format = CampaignFormat.Season, TeamCount = names.Length },
            Calendar = new CampaignCalendar { MatchDays = days, Teams = names },
            Rosters = names.Select(name => new CampaignRoster
            {
                TeamName = name,
                Players = Enumerable.Range(1, 18).ToDictionary(jersey => jersey,
                    jersey => new CampaignRosterPlayer { name = $"{name} #{jersey}", shooting = 4, saving = 1, resilience = 6 })
            }).ToArray()
        };
    }
}
