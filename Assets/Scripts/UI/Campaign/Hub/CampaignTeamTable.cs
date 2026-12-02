using System;
using System.Collections.Generic;
using System.Linq;

public sealed class CampaignTeamTable
{
    public sealed class Totals
    {
        public int Team { get; }
        public int Played { get; private set; }
        public int Wins { get; private set; }
        public int Draws { get; private set; }
        public int Losses => Played - Wins - Draws;
        public int GoalsFor { get; private set; }
        public int GoalsAgainst { get; private set; }
        public int GoalDifference => GoalsFor - GoalsAgainst;
        public int Points => 3 * Wins + Draws;

        internal Totals(int team) => Team = team;

        internal void Add(int scored, int conceded)
        {
            Played++;
            GoalsFor += scored;
            GoalsAgainst += conceded;
            if (scored > conceded) Wins++;
            else if (scored == conceded) Draws++;
        }
    }

    private readonly CampaignHubData data;

    public CampaignTeamTable(CampaignHubData data) => this.data = data;

    public Totals[] AllTeams() => Count(Enumerable.Range(0, data.Teams.Count), data.MatchDays).Values.ToArray();

    public IEnumerable<Totals> Standings(IEnumerable<int> teams, bool headToHead)
    {
        var days = data.MatchDays.Where(day => day.Stage is CampaignStage.League or CampaignStage.GroupStage).ToArray();
        var overall = Count(teams, days);
        foreach (var group in overall.Values.GroupBy(row => row.Points).OrderByDescending(group => group.Key))
        {
            if (!headToHead || group.Count() == 1)
            {
                foreach (var row in OverallOrder(group)) yield return row;
                continue;
            }

            var tied = Count(group.Select(row => row.Team), days);
            var baseline = OverallOrder(group);
            foreach (var row in baseline.OrderByDescending(row => tied[row.Team].Points)
                         .ThenByDescending(row => tied[row.Team].GoalDifference)
                         .ThenByDescending(row => tied[row.Team].GoalsFor)
                         .ThenByDescending(row => tied[row.Team].Wins))
                yield return row;
        }
    }

    private IOrderedEnumerable<Totals> OverallOrder(IEnumerable<Totals> rows) =>
        rows.OrderByDescending(row => row.GoalDifference)
            .ThenByDescending(row => row.GoalsFor)
            .ThenByDescending(row => row.Wins)
            .ThenBy(row => data.Teams[row.Team], StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Team);

    private static Dictionary<int, Totals> Count(IEnumerable<int> teams, IEnumerable<CampaignMatchDay> days)
    {
        var totals = teams.ToDictionary(team => team, team => new Totals(team));
        foreach (var fixture in days.SelectMany(day => day.Fixtures))
        {
            int? homeTeam = fixture.HomeTeam ?? (fixture.Home.Kind == CampaignEntrantKind.Team ? fixture.Home.Index : null);
            int? awayTeam = fixture.AwayTeam ?? (fixture.Away.Kind == CampaignEntrantKind.Team ? fixture.Away.Index : null);
            if (!homeTeam.HasValue || !awayTeam.HasValue
                || fixture.HomeGoals is not int homeGoals || fixture.AwayGoals is not int awayGoals
                || !totals.TryGetValue(homeTeam.Value, out var home)
                || !totals.TryGetValue(awayTeam.Value, out var away)) continue;
            home.Add(homeGoals, awayGoals);
            away.Add(awayGoals, homeGoals);
        }
        return totals;
    }
}
