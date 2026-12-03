using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;

[Category("CampaignChanceSimulation")]
public sealed class CampaignChanceSimulationTests
{
    [Test]
    public void EveryChanceCanScoreAndCreditsTheRightPlayersInItsTimeBin()
    {
        var fixture = Fixture(0, 1);
        var save = Save(fixture);
        var rolls = new Queue<int>(Enumerable.Range(1, 9).Reverse());
        // Each group starts with its minute roll. Shuffle leaves the two sides alternating.
        foreach (var chance in new[]
        {
            new[] { 8, 2, 5, 0, 0 },          // Direct, third-best shooter.
            new[] { 8, 0, 5, 0, 0 },
            new[] { 8, 0, 5, 0, 0, 0, 0 },    // Beat blocker, then keeper.
            new[] { 8, 0, 5, 0, 0, 0, 0 },
            new[] { 8, 0, 0, 1, 5, 0, 5, 0 }, // Dribbler passes to another shooter.
            new[] { 8, 0, 0, 1, 5, 0, 5, 0 },
            new[] { 8, 0, 0, 1, 5, 0, 5, 0, 0, 0 },
            new[] { 8, 0, 0, 1, 5, 0, 5, 0, 0, 0 },
            new[] { 8, 0, 5, 0, 0, 5, 0, 0 }, // Accurate cross, beat header and keeper.
            new[] { 8, 0, 5, 0, 0, 5, 0, 0 }
        })
            foreach (int value in chance) rolls.Enqueue(value);

        var progress = new CampaignMatchDayProgress(save, limit =>
        {
            int value = rolls.Dequeue();
            Assert.That(value, Is.InRange(0, limit - 1));
            return value;
        });

        Assert.That(progress.Advance(), Is.True);
        Assert.That(progress.SimulatePlayer(), Is.True);
        Assert.That(rolls, Is.Empty);
        Assert.That((fixture.HomeGoals, fixture.AwayGoals), Is.EqualTo(((int?)5, (int?)5)));
        Assert.That(fixture.Events.Select(entry => entry.Minute), Is.EqualTo(Enumerable.Range(1, 10).Select(bin => bin * 9)));
        Assert.That(fixture.Events.All(entry => entry.Kind == CampaignMatchEventKind.Goal), Is.True);
        Assert.That(fixture.Events.Where(entry => entry.Team == 0).Select(entry => entry.Jersey), Is.EqualTo(new[] { 4, 2, 3, 3, 3 }));
        Assert.That(fixture.Events.Where(entry => entry.Team == 1).Select(entry => entry.AssistJersey), Is.EqualTo(new[] { 3, 3, 2, 2, 2 }));
        Assert.That(save.PlayerStats[0][3].Goals, Is.EqualTo(3));
        Assert.That(save.PlayerStats[1][2].Assists, Is.EqualTo(3));
        Assert.That(progress.SimulatePlayer(), Is.False);
    }

    [Test]
    public void TiesAndNaturalOnesFailAtTheRelevantContest()
    {
        var fixture = Fixture(0, 1);
        var save = Save(fixture);
        foreach (var roster in save.Rosters)
        {
            roster.Players[1].saving = 6;
            roster.Players[1].aerial = 5;
        }

        var rolls = new Queue<int>(Enumerable.Range(1, 9).Reverse());
        foreach (var chance in new[]
        {
            new[] { 0, 0, 1, 1 },              // Direct ties keeper.
            new[] { 0, 0, 1, 1 },
            new[] { 0, 0, 1, 0, 3 },           // Snapshot ties blocker.
            new[] { 0, 0, 0 },                 // Snapshot rolls 1.
            new[] { 0, 0, 0, 4, 1 },           // Dribbler ties tackler.
            new[] { 0, 0, 0, 4, 1 },
            new[] { 0, 0, 0, 1, 5, 0, 0 },     // Successful dribble, snapshot rolls 1.
            new[] { 0, 0, 0, 1, 5, 0, 1, 0, 0, 0 }, // Beats block, ties keeper.
            new[] { 0, 0, 5, 0, 0, 1, 0, 1 }, // Beats defender, ties keeper in the air.
            new[] { 0, 0, 0 }                  // Inaccurate high pass.
        })
            foreach (int value in chance) rolls.Enqueue(value);

        var progress = new CampaignMatchDayProgress(save, _ => rolls.Dequeue());
        Assert.That(progress.Advance(), Is.True);
        Assert.That(progress.SimulatePlayer(), Is.True);
        Assert.That(rolls, Is.Empty);
        Assert.That(fixture.Events, Is.Empty);
        Assert.That((fixture.HomeGoals, fixture.AwayGoals), Is.EqualTo(((int?)0, (int?)0)));
    }

    [Test]
    public void FoulRecordsUnassistedPenaltyInjuryReplacementAndSuspension()
    {
        var fixture = Fixture(0, 1);
        var bye = Fixture(2, 3);
        var next = Fixture(0, 1);
        var save = Save(fixture, bye, next);
        save.Rosters[0].Players[2].resilience = 1;
        save.Rosters[0].Players[2].pace = 5;
        save.Rosters[0].Players[15].resilience = 1;
        save.Rosters[0].Players[15].pace = 4;
        save.Rosters[1].Players[4].tackling = 6;
        save.Rosters[1].Players[1].saving = 4;

        var rolls = new Queue<int>(Enumerable.Range(1, 9).Reverse());
        foreach (var chance in new[]
        {
            new[] { 0, 0, 0, 0, 0 },
            new[] { 0, 0, 0, 0, 0 },
            new[] { 0, 0, 0 },
            new[] { 0, 0, 0 },
            new[] { 0, 0, 0, 0, 0, 2, 0, 1, 5 }, // Injury for 3, first yellow, penalty ties.
            new[] { 0, 0, 0, 1, 5, 0, 0 },
            new[] { 0, 0, 0, 0, 0, 2, 0, 5, 0 }, // Substitute injured, second yellow, penalty scores.
            new[] { 0, 0, 0, 1, 5, 0, 0 },
            new[] { 0, 0, 0 },
            new[] { 0, 0, 0 }
        })
            foreach (int value in chance) rolls.Enqueue(value);
        foreach (int durationRoll in new[] { 10, 0, 0 }) rolls.Enqueue(durationRoll);
        var progress = new CampaignMatchDayProgress(save, _ => rolls.Count > 0 ? rolls.Dequeue() : 0);

        Assert.That(progress.Advance(), Is.True);
        Assert.That(progress.SimulatePlayer(), Is.True);
        Assert.That(rolls, Is.Empty);
        var injuries = fixture.Events.Where(entry => entry.Kind == CampaignMatchEventKind.Injury).ToArray();
        Assert.That(injuries.Select(entry => entry.Jersey), Is.EqualTo(new[] { 2, 15 }));
        Assert.That(injuries[0].SubstituteJersey, Is.EqualTo(15));
        Assert.That(injuries[0].MatchesOut, Is.EqualTo(3));
        Assert.That(injuries[1].MatchesOut, Is.EqualTo(1));
        var penalty = fixture.Events.Single(entry => entry.Kind == CampaignMatchEventKind.Goal && entry.Minute == 55);
        Assert.That(injuries[1].SubstituteJersey, Is.EqualTo(13));
        Assert.That(penalty.Jersey, Is.EqualTo(13));
        Assert.That(penalty.AssistJersey, Is.Null);
        Assert.That(save.PlayerStats[0][15].Appearances, Is.EqualTo(1));
        Assert.That(save.PlayerStats[1][4].YellowCards, Is.EqualTo(2));
        Assert.That(save.PlayerStats[1][4].RedCards, Is.EqualTo(1));

        var restored = JsonConvert.DeserializeObject<CampaignSave>(JsonConvert.SerializeObject(save));
        var resumed = new CampaignMatchDayProgress(restored, _ => 0);
        Assert.That(restored.Calendar.MatchDays[0].Fixtures[0].Events.Count, Is.EqualTo(fixture.Events.Count));
        Assert.That(resumed.Lineup(0), Has.None.EqualTo(2));
        Assert.That(resumed.Lineup(0), Has.None.EqualTo(15));
        Assert.That(resumed.Lineup(1), Has.None.EqualTo(4));
        Assert.That(resumed.Advance(), Is.True);
        Assert.That(restored.PlayerStats[0][2].InjuryMatchesRemaining, Is.EqualTo(3), "Bye does not serve time out.");
        Assert.That(resumed.Advance(), Is.True);
        Assert.That(resumed.SimulatePlayer(), Is.True);
        Assert.That(restored.PlayerStats[0][2].InjuryMatchesRemaining, Is.EqualTo(2));
        Assert.That(restored.PlayerStats[0][15].IsAvailable, Is.True);
        Assert.That(restored.PlayerStats[1][4].IsAvailable, Is.True);
        Assert.That(restored.PlayerStats[0][2].Appearances, Is.EqualTo(1));
    }

    [TestCase(1, 1)]
    [TestCase(7, 1)]
    [TestCase(8, 2)]
    [TestCase(10, 2)]
    [TestCase(11, 3)]
    [TestCase(12, 0)]
    public void InjuryFromPlayedFixtureUsesCampaignRecoveryAndIsRecordedOnce(int die, int matchesOut)
    {
        var fixture = Fixture(0, 1);
        var save = Save(fixture);
        var progress = new CampaignMatchDayProgress(save, _ => die - 1);
        var players = new[] { new CampaignMatchPlayerResult(0, 2, new MatchManager.PlayerStats { injuries = 1 }) };

        Assert.That(progress.Advance(), Is.True);
        progress.CompletePlayedMatch(fixture, 0, 0, false, null, null, players);
        progress.CompletePlayedMatch(fixture, 0, 0, false, null, null, players);

        Assert.That(save.PlayerStats[0][2].InjuryMatchesRemaining, Is.EqualTo(matchesOut));
        Assert.That(save.PlayerStats[0][2].Injuries, Is.EqualTo(1));
        Assert.That(progress.Lineup(0)[1], Is.EqualTo(matchesOut == 0 ? 2 : 13));
    }

    private static CampaignFixture Fixture(int home, int away) => new()
    {
        Home = new CampaignEntrant { Index = home },
        Away = new CampaignEntrant { Index = away }
    };

    private static CampaignSave Save(params CampaignFixture[] fixtures)
    {
        string[] names = { "Home", "Away", "Other Home", "Other Away" };
        return new CampaignSave
        {
            Setup = new CampaignSetup { Format = CampaignFormat.League, TeamCount = names.Length },
            Calendar = new CampaignCalendar
            {
                Teams = names,
                MatchDays = fixtures.Select(fixture => new CampaignMatchDay { Fixtures = new[] { fixture } }).ToArray()
            },
            Rosters = names.Select(name => new CampaignRoster
            {
                TeamName = name,
                Players = Enumerable.Range(1, CampaignDraft.SquadSize).ToDictionary(jersey => jersey, jersey =>
                    new CampaignRosterPlayer { name = $"{name} #{jersey}", shooting = 6, dribbling = 6, highPass = 3,
                        heading = 5, tackling = 3, resilience = 6, saving = 3, aerial = 3 })
            }).ToArray()
        };
    }
}
