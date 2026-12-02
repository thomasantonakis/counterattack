using System;
using System.Collections.Generic;
using System.Linq;
using CounterAttack.Online;

public sealed class CampaignHubData
{
    private readonly CampaignSave save;
    private OnlineDraftCard[] nationalCards;

    public CampaignHubData(CampaignSave save) => this.save = save;

    public IReadOnlyList<string> Teams => save.Calendar?.Teams ?? save.Rosters.Select(roster => roster.TeamName).ToArray();

    public static bool IsValidLineup(IReadOnlyList<int> jerseys) =>
        jerseys != null && jerseys.Count == CampaignDraft.SquadSize
        && jerseys.Distinct().Count() == CampaignDraft.SquadSize
        && jerseys.Select((jersey, slot) => jersey >= 1 && jersey <= CampaignDraft.SquadSize &&
            CampaignDraft.IsGoalkeeperJersey(jersey) == CampaignDraft.IsGoalkeeperJersey(slot + 1)).All(valid => valid);

    public int[] EditDefaultLineup() => IsValidLineup(save.DefaultLineup)
        ? (int[])save.DefaultLineup.Clone()
        : Enumerable.Range(1, CampaignDraft.SquadSize).ToArray();

    public Dictionary<int, string> Roster(int team)
    {
        if (team < 0 || team >= Teams.Count) return new Dictionary<int, string>();
        if (save.Setup.Format == CampaignFormat.WorldCup)
        {
            nationalCards ??= OnlineDraftCatalog.Load();
            var roster = OnlineDraftAuthority.BuildInternationalRoster(nationalCards, Teams[team], CampaignDraft.SquadSize);
            return roster.Select((card, index) => (card.name, Jersey: index + 1))
                .ToDictionary(entry => entry.Jersey, entry => entry.name);
        }

        return save.Rosters[team].Players.ToDictionary(entry => entry.Key, entry => entry.Value.name);
    }

    public IEnumerable<CampaignPlayerStatRow> PlayerStats(int? selectedTeam)
    {
        for (int team = 0; team < Teams.Count; team++)
        {
            if (selectedTeam.HasValue && selectedTeam.Value != team) continue;
            Dictionary<int, CampaignPlayerStatistics> stats = null;
            save.PlayerStats?.TryGetValue(team, out stats);
            foreach (var (jersey, player) in Roster(team))
            {
                CampaignPlayerStatistics playerStats = null;
                stats?.TryGetValue(jersey, out playerStats);
                yield return new CampaignPlayerStatRow(jersey, player, Teams[team],
                    playerStats ?? new CampaignPlayerStatistics());
            }
        }
    }

    public CampaignMatchDay[] MatchDays => save.Calendar?.MatchDays ?? Array.Empty<CampaignMatchDay>();
    public int[][] Groups => save.Calendar?.Groups ?? Array.Empty<int[]>();

    public (CampaignMatchDay Day, CampaignFixture Fixture)? NextPlayerFixture()
    {
        foreach (var day in MatchDays)
            foreach (var fixture in day.Fixtures)
                if (IsPlayer(fixture.Home) || IsPlayer(fixture.Away))
                    return (day, fixture);
        return null;
    }

    private static bool IsPlayer(CampaignEntrant entrant) =>
        entrant.Kind == CampaignEntrantKind.Team && entrant.Index == CampaignDraft.HumanTeamIndex;

    public string FixtureName(CampaignFixture fixture) => $"{EntrantName(fixture.Home)} vs {EntrantName(fixture.Away)}";

    private string EntrantName(CampaignEntrant entrant) => entrant.Kind switch
    {
        CampaignEntrantKind.Team => Teams[entrant.Index],
        CampaignEntrantKind.GroupPlace => $"Group {(char)('A' + entrant.Index)} · {entrant.Place}",
        CampaignEntrantKind.Winner => $"Winner of tie {entrant.Index}",
        CampaignEntrantKind.Loser => $"Loser of tie {entrant.Index}",
        _ => "To be decided"
    };

    public static string DayName(CampaignMatchDay day) => day.Stage switch
    {
        CampaignStage.League => $"League · MD{day.Number}",
        CampaignStage.GroupStage => $"Group Stage · MD{day.Number}",
        CampaignStage.QualifyingRound => KnockoutName("Qualifying Round", day),
        CampaignStage.RoundOf32 => KnockoutName("Round of 32", day),
        CampaignStage.RoundOf16 => KnockoutName("Round of 16", day),
        CampaignStage.QuarterFinal => KnockoutName("Quarter Final", day),
        CampaignStage.Semifinal => KnockoutName("Semifinal", day),
        CampaignStage.ThirdPlace => "Third Place",
        _ => "Final"
    };

    private static string KnockoutName(string name, CampaignMatchDay day) => $"{name} · Leg {day.Leg}";
}
