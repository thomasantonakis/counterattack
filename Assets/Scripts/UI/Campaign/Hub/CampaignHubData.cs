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

    public Dictionary<int, string> Roster(int team) =>
        RosterCards(team).ToDictionary(entry => entry.Key, entry => entry.Value.name);

    internal Dictionary<int, CampaignRosterPlayer> RosterCards(int team)
    {
        if (team < 0 || team >= Teams.Count) return new Dictionary<int, CampaignRosterPlayer>();
        if (save.Setup.Format == CampaignFormat.WorldCup)
        {
            nationalCards ??= OnlineDraftCatalog.Load();
            var roster = OnlineDraftAuthority.BuildInternationalRoster(nationalCards, Teams[team], CampaignDraft.SquadSize);
            return roster.Select((card, index) => (card, Jersey: index + 1)).ToDictionary(entry => entry.Jersey,
                entry => new CampaignRosterPlayer
                {
                    name = entry.card.name, isGoalkeeper = entry.card.goalkeeper, pace = entry.card.pace, dribbling = entry.card.dribbling,
                    heading = entry.card.heading, highPass = entry.card.highPass, resilience = entry.card.resilience,
                    shooting = entry.card.shooting, tackling = entry.card.tackling, aerial = entry.card.aerial,
                    saving = entry.card.saving, handling = entry.card.handling
                });
        }

        return save.Rosters[team].Players;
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

    public string FixtureName(CampaignFixture fixture) => $"{FixtureTeamName(fixture, true)} vs {FixtureTeamName(fixture, false)}";

    internal string FixtureTeamName(CampaignFixture fixture, bool home)
    {
        int? team = home ? fixture.HomeTeam : fixture.AwayTeam;
        return team.HasValue ? Teams[team.Value] : EntrantName(home ? fixture.Home : fixture.Away);
    }

    internal string EntrantName(CampaignEntrant entrant) => entrant.Kind switch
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
        CampaignStage.ThirdPlace or CampaignStage.Final => RoundName(day.Stage),
        _ => $"{RoundName(day.Stage)} · Leg {day.Leg}"
    };

    internal static string ShortDayName(CampaignCalendar calendar, int currentMatchDay)
    {
        var days = calendar?.MatchDays;
        if (days == null || currentMatchDay < 0 || currentMatchDay >= days.Length
            || days[currentMatchDay] is not { } day)
            return "—";

        string round = day.Stage switch
        {
            CampaignStage.League or CampaignStage.GroupStage => $"MD{day.Number}",
            CampaignStage.QualifyingRound => "Qual",
            CampaignStage.RoundOf32 => "R32",
            CampaignStage.RoundOf16 => "R16",
            CampaignStage.QuarterFinal => "QF",
            CampaignStage.Semifinal => "SF",
            CampaignStage.ThirdPlace => "3rd Place",
            CampaignStage.Final => "Final",
            _ => "—"
        };
        return day.Leg > 0 && days.Any(other => other?.Stage == day.Stage && other.Leg == 2)
            ? $"{round} - Leg {day.Leg}"
            : round;
    }

    internal static string RoundName(CampaignStage stage) => stage switch
    {
        CampaignStage.QualifyingRound => "Qualifying Round",
        CampaignStage.RoundOf32 => "Round of 32",
        CampaignStage.RoundOf16 => "Round of 16",
        CampaignStage.QuarterFinal => "Quarter Final",
        CampaignStage.Semifinal => "Semifinal",
        CampaignStage.ThirdPlace => "Third Place",
        _ => "Final"
    };
}
