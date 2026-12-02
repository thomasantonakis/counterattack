using System.Linq;
using NUnit.Framework;

[Category("CampaignHub")]
public sealed class CampaignTeamTableEditorTests
{
    [Test]
    public void StandingsCanUseHeadToHeadBeforeOverallGoalDifference()
    {
        CampaignFixture Fixture(int home, int away, int? homeGoals, int? awayGoals) => new()
        {
            Home = new CampaignEntrant { Kind = CampaignEntrantKind.Team, Index = home },
            Away = new CampaignEntrant { Kind = CampaignEntrantKind.Team, Index = away },
            HomeGoals = homeGoals,
            AwayGoals = awayGoals
        };

        var calendar = new CampaignCalendar
        {
            Teams = new[] { "A", "B", "C", "D" },
            MatchDays = new[]
            {
                new CampaignMatchDay { Stage = CampaignStage.League, Fixtures = new[] { Fixture(0, 1, 1, 0), Fixture(2, 3, 1, 0) } },
                new CampaignMatchDay { Stage = CampaignStage.League, Fixtures = new[] { Fixture(2, 0, 5, 0), Fixture(1, 3, 4, 0) } },
                new CampaignMatchDay { Stage = CampaignStage.League, Fixtures = new[] { Fixture(0, 3, null, null) } },
                new CampaignMatchDay { Stage = CampaignStage.Final, Fixtures = new[] { Fixture(0, 1, 3, 0) } }
            }
        };

        var table = new CampaignTeamTable(new CampaignHubData(new CampaignSave { Calendar = calendar }));
        var teams = Enumerable.Range(0, 4);
        var overall = table.Standings(teams, headToHead: false).ToArray();
        Assert.That(overall.Select(row => row.Team), Is.EqualTo(new[] { 2, 1, 0, 3 }));
        Assert.That(table.Standings(teams, headToHead: true).Select(row => row.Team), Is.EqualTo(new[] { 2, 0, 1, 3 }));
        Assert.That(overall[2].Played, Is.EqualTo(2));
        Assert.That(overall[2].Wins, Is.EqualTo(1));
        Assert.That(overall[2].Losses, Is.EqualTo(1));
        Assert.That(overall[2].GoalDifference, Is.EqualTo(-4));
        Assert.That(table.AllTeams().Single(row => row.Team == 0).GoalsFor, Is.EqualTo(4));
    }
}
