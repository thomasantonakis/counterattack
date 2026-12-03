using System.Linq;
using NUnit.Framework;

[Category("CampaignPlayerAvailability")]
public sealed class CampaignPlayerAvailabilityTests
{
    [TestCase(false)]
    [TestCase(true)]
    public void EarlySubstituteContributesToStreakAndLeagueByeResetsExhaustion(bool leagueBye)
    {
        var days = new[] { Day(1), Day(2), Day(3, CampaignStage.QualifyingRound), Day(4),
            leagueBye ? new CampaignMatchDay { Stage = CampaignStage.League, Number = 5, Fixtures = new CampaignFixture[0],
                ByeTeams = new[] { 0 } } : Day(5),
            Day(6) };
        var save = Save(days);
        var progress = new CampaignMatchDayProgress(save, _ => 0);
        for (int i = 0; i < 4; i++)
        {
            Assert.That(progress.Advance(), Is.True);
            Finish(progress, i == 2 ? new CampaignMatchPlayerResult(0, 2, null, false, true)
                : new CampaignMatchPlayerResult(0, 2, null));
            Assert.That(save.PlayerStats[0][2].Consecutive, Is.EqualTo(i + 1));
        }

        Assert.That(save.PlayerStats[0][2].AppearanceLabel, Is.EqualTo("3(1)"));
        Assert.That(progress.Advance(), Is.True);
        Assert.That(progress.Lineup(0)[1], Is.EqualTo(leagueBye ? 2 : 13));
        if (!leagueBye) Finish(progress, new CampaignMatchPlayerResult(0, 13, null));
        Assert.That(save.PlayerStats[0][2].Consecutive, Is.Zero);
        Assert.That(progress.Advance(), Is.True);
        Assert.That(progress.Lineup(0)[1], Is.EqualTo(2));
    }

    [Test]
    public void LateSubstituteCountsOnlyAsAnAppearanceAndDifferentAbsencesAgeByTeamFixture()
    {
        var save = Save(Day(1), Day(2), new CampaignMatchDay { Stage = CampaignStage.League, Number = 3,
            ByeTeams = new[] { 0 }, Fixtures = new CampaignFixture[0] }, Day(4), Day(5), Day(6), Day(7));
        var dice = new System.Collections.Generic.Queue<int>(new[] { 10, 11 });
        var progress = new CampaignMatchDayProgress(save, limit =>
        {
            Assert.That(limit, Is.EqualTo(12));
            return dice.Dequeue();
        });
        Assert.That(progress.Advance(), Is.True);
        Finish(progress, new CampaignMatchPlayerResult(0, 2, null));
        Assert.That(progress.Advance(), Is.True);
        Finish(progress, new CampaignMatchPlayerResult(0, 2,
            new MatchManager.PlayerStats { injuries = 1, redCards = 1 }, started: false));
        var stats = save.PlayerStats[0][2];
        Assert.That(stats.AppearanceLabel, Is.EqualTo("1(1)"));
        Assert.That(stats.Consecutive, Is.Zero);
        Assert.That(stats.InjuryMatchesRemaining, Is.EqualTo(3));
        Assert.That(stats.SuspensionMatchesRemaining, Is.Zero);
        Assert.That(progress.NextAvailableMatchDay(0, stats.InjuryMatchesRemaining), Is.EqualTo("League · MD7"));
        Assert.That(progress.Advance(), Is.True);
        Assert.That(stats.InjuryMatchesRemaining, Is.EqualTo(3));
        Assert.That(progress.Advance(), Is.True);
        Assert.That(progress.Lineup(0)[1], Is.EqualTo(13));
        Finish(progress, new CampaignMatchPlayerResult(0, 13, null));
        Assert.That(stats.InjuryMatchesRemaining, Is.EqualTo(2));
        Assert.That(progress.NextAvailableMatchDay(0, stats.InjuryMatchesRemaining), Is.EqualTo("League · MD7"));
    }

    [Test]
    public void AppearanceSortingUsesTotalFirstAndThenStarts()
    {
        int[] starts = { 0, 2, 1, 3, 0, 0, 2, 1, 1 };
        int[] subs = { 0, 1, 2, 0, 3, 1, 0, 1, 0 };
        var rows = starts.Select((start, i) => new CampaignPlayerStatRow(i, i.ToString(), "Home",
            new CampaignPlayerStatistics { Appearances = start + subs[i], SubstituteAppearances = subs[i] }));
        var sort = new CampaignStatsSort();
        sort.Click(CampaignStatsColumn.Appearances);
        Assert.That(sort.Order(rows).Select(row => row.Stats.AppearanceLabel),
            Is.EqualTo(new[] { "3", "2(1)", "1(2)", "0(3)", "2", "1(1)", "1", "0(1)", "0" }));
    }

    private static void Finish(CampaignMatchDayProgress progress, CampaignMatchPlayerResult player) =>
        progress.CompletePlayedMatch(progress.PendingPlayerMatch, 0, 0, false, null, null, new[] { player });

    private static CampaignMatchDay Day(int number, CampaignStage stage = CampaignStage.League) => new()
    {
        Number = number, Stage = stage,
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
                jersey => new CampaignRosterPlayer { name = $"{team}:{jersey}" })
        }).ToArray()
    };
}
