using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public sealed class CampaignMatchDayProgress
{
    private readonly CampaignSave save;
    private readonly CampaignHubData data;
    private readonly Func<int, int> roll;

    public CampaignMatchDayProgress(CampaignSave save, Func<int, int> roll)
    {
        this.save = save;
        this.roll = roll;
        data = new CampaignHubData(save);
        foreach (var fixture in data.MatchDays.SelectMany(day => day.Fixtures))
            PublishTieResult(fixture);
    }

    public CampaignMatchDay CurrentDay => save.CurrentMatchDay >= 0 && save.CurrentMatchDay < data.MatchDays.Length
        ? data.MatchDays[save.CurrentMatchDay] : null;

    public bool CanAdvance => save.CurrentMatchDay < data.MatchDays.Length - 1
        && (CurrentDay == null || CurrentDay.Fixtures.All(fixture => fixture.Played));

    public CampaignFixture PendingPlayerMatch => CurrentDay?.Fixtures
        .FirstOrDefault(fixture => !fixture.Played && IsPlayerFixture(fixture));

    public bool Advance()
    {
        if (!CanAdvance) return false;
        var next = data.MatchDays[save.CurrentMatchDay + 1];
        foreach (var fixture in next.Fixtures) Resolve(fixture);
        save.CurrentMatchDay++;
        FillUntilPlayer();
        return true;
    }

    public bool SimulatePlayer()
    {
        var fixture = PendingPlayerMatch;
        if (fixture == null) return false;
        Simulate(CurrentDay, fixture);
        FillUntilPlayer();
        return true;
    }

    public void CompletePlayedMatch(CampaignFixture fixture, int homeGoals, int awayGoals, bool extraTime,
        int? homePenalties, int? awayPenalties, IEnumerable<CampaignMatchPlayerResult> players)
    {
        if (fixture.Played) return;
        if (fixture != PendingPlayerMatch) throw new InvalidDataException("This is not the active campaign fixture.");
        int? winner = Winner(CurrentDay, fixture, homeGoals, awayGoals);
        if (IsDecidingLeg(CurrentDay, fixture) && !winner.HasValue)
        {
            if (!homePenalties.HasValue || !awayPenalties.HasValue || homePenalties == awayPenalties)
                throw new InvalidDataException("The cup tie has no winner.");
            winner = homePenalties > awayPenalties ? fixture.HomeTeam : fixture.AwayTeam;
        }

        SetScore(fixture, homeGoals, awayGoals, extraTime, winner, homePenalties, awayPenalties);
        foreach (var player in players)
            RecordPlayer(player.Team, player.Jersey, player.Goals, player.Assists, player.YellowCards, player.RedCards);
        FillUntilPlayer();
    }

    private void FillUntilPlayer()
    {
        foreach (var fixture in CurrentDay.Fixtures)
        {
            if (fixture.Played) continue;
            Resolve(fixture);
            if (IsPlayerFixture(fixture)) return;
            Simulate(CurrentDay, fixture);
        }
    }

    private bool IsPlayerFixture(CampaignFixture fixture) =>
        (fixture.HomeTeam ?? ResolveEntrant(fixture.Home)) == CampaignDraft.HumanTeamIndex
        || (fixture.AwayTeam ?? ResolveEntrant(fixture.Away)) == CampaignDraft.HumanTeamIndex;

    private void Resolve(CampaignFixture fixture)
    {
        fixture.HomeTeam ??= ResolveEntrant(fixture.Home);
        fixture.AwayTeam ??= ResolveEntrant(fixture.Away);
        if (!fixture.HomeTeam.HasValue || !fixture.AwayTeam.HasValue || fixture.HomeTeam == fixture.AwayTeam)
            throw new InvalidDataException("The next matchday has an unresolved fixture.");
    }

    private int? ResolveEntrant(CampaignEntrant entrant)
    {
        switch (entrant.Kind)
        {
            case CampaignEntrantKind.Team: return entrant.Index;
            case CampaignEntrantKind.GroupPlace:
                if (entrant.Index >= data.Groups.Length || entrant.Place < 1) return null;
                return new CampaignTeamTable(data).Standings(data.Groups[entrant.Index],
                        save.Setup.StandingsTieBreaker == CampaignStandingsTieBreaker.AmongTyingTeamsFirst)
                    .Skip(entrant.Place - 1).FirstOrDefault()?.Team;
            default:
                var tie = data.MatchDays.SelectMany(day => day.Fixtures)
                    .LastOrDefault(fixture => fixture.TieId == entrant.Index && fixture.WinnerTeam.HasValue);
                if (tie == null) return null;
                if (entrant.Kind == CampaignEntrantKind.Winner) return tie.WinnerTeam;
                return tie.HomeTeam == tie.WinnerTeam ? tie.AwayTeam : tie.HomeTeam;
        }
    }

    public int[] Lineup(int team) => team == CampaignDraft.HumanTeamIndex
        ? data.EditDefaultLineup() : Enumerable.Range(1, CampaignDraft.SquadSize).ToArray();

    internal Dictionary<int, CampaignRosterPlayer> Roster(int team) => data.RosterCards(team);

    private bool PlaysReturnLeg(CampaignFixture fixture) => fixture.TieId.HasValue && data.MatchDays
        .Where(day => day.Leg == 2).SelectMany(day => day.Fixtures).Any(match => match.TieId == fixture.TieId);

    public bool IsDecidingLeg(CampaignMatchDay day, CampaignFixture fixture) =>
        fixture.TieId.HasValue && (day.Leg == 2 || !PlaysReturnLeg(fixture));

    public int? Winner(CampaignMatchDay day, CampaignFixture fixture, int homeGoals, int awayGoals)
    {
        if (!IsDecidingLeg(day, fixture)) return null;
        int aggregateHome = homeGoals;
        int aggregateAway = awayGoals;
        if (day.Leg == 2)
        {
            var first = data.MatchDays.Where(matchday => matchday.Leg == 1)
                .SelectMany(matchday => matchday.Fixtures).Single(match => match.TieId == fixture.TieId);
            aggregateHome += first.AwayGoals ?? 0;
            aggregateAway += first.HomeGoals ?? 0;
            if (aggregateHome == aggregateAway && save.Setup.AwayGoals && first.AwayGoals != awayGoals)
                return first.AwayGoals > awayGoals ? fixture.HomeTeam : fixture.AwayTeam;
        }
        if (aggregateHome == aggregateAway) return null;
        return aggregateHome > aggregateAway ? fixture.HomeTeam : fixture.AwayTeam;
    }

    private void Simulate(CampaignMatchDay day, CampaignFixture fixture)
    {
        int homeTeam = fixture.HomeTeam.Value, awayTeam = fixture.AwayTeam.Value;
        int[] home = Lineup(homeTeam).Take(11).ToArray(), away = Lineup(awayTeam).Take(11).ToArray();
        int homeGoals = roll(6), awayGoals = roll(6);
        int? winner = Winner(day, fixture, homeGoals, awayGoals);
        bool extraTime = IsDecidingLeg(day, fixture) && !winner.HasValue &&
            save.Setup.MatchTieBreaker == CampaignMatchTieBreaker.ExtraTimeAndPenalties;
        if (extraTime)
        {
            homeGoals += roll(3);
            awayGoals += roll(3);
            winner = Winner(day, fixture, homeGoals, awayGoals);
        }

        int? homePenalties = null, awayPenalties = null;
        if (IsDecidingLeg(day, fixture) && !winner.HasValue)
        {
            var homeRoster = Roster(homeTeam);
            var awayRoster = Roster(awayTeam);
            var shootout = Shootout(Shooters(home, homeRoster), homeRoster[home[0]].saving,
                Shooters(away, awayRoster), awayRoster[away[0]].saving);
            homePenalties = shootout.Home;
            awayPenalties = shootout.Away;
            winner = homePenalties > awayPenalties ? homeTeam : awayTeam;
        }

        SetScore(fixture, homeGoals, awayGoals, extraTime, winner, homePenalties, awayPenalties);
        CreditGoals(homeTeam, home, homeGoals);
        CreditGoals(awayTeam, away, awayGoals);
    }

    private void SetScore(CampaignFixture fixture, int home, int away, bool extra,
        int? winner, int? homePenalties, int? awayPenalties)
    {
        fixture.HomeGoals = home;
        fixture.AwayGoals = away;
        fixture.ExtraTime = extra;
        fixture.WinnerTeam = winner;
        fixture.HomePenalties = homePenalties;
        fixture.AwayPenalties = awayPenalties;
        PublishTieResult(fixture);
    }

    private void PublishTieResult(CampaignFixture result)
    {
        if (!result.Played || result.TieId is not int tieId || result.WinnerTeam is not int winner) return;
        int? loser = result.HomeTeam == winner ? result.AwayTeam : result.HomeTeam;
        foreach (var fixture in data.MatchDays.SelectMany(day => day.Fixtures))
        {
            if (fixture.Played || !fixture.TieId.HasValue) continue;
            fixture.HomeTeam ??= Qualifier(fixture.Home);
            fixture.AwayTeam ??= Qualifier(fixture.Away);
        }

        int? Qualifier(CampaignEntrant entrant) => entrant.Index != tieId ? null : entrant.Kind switch
        {
            CampaignEntrantKind.Winner => winner,
            CampaignEntrantKind.Loser => loser,
            _ => null
        };
    }

    private static int[] Shooters(int[] lineup, Dictionary<int, CampaignRosterPlayer> roster) => lineup.Skip(1)
        .OrderByDescending(jersey => roster[jersey].shooting).ThenByDescending(jersey => jersey)
        .Take(5).Select(jersey => roster[jersey].shooting).ToArray();

    private (int Home, int Away) Shootout(int[] home, int homeSaving, int[] away, int awaySaving)
    {
        int homeScore = 0, awayScore = 0, homeKicks = 0, awayKicks = 0;
        bool homeTurn = roll(2) == 0;
        while (true)
        {
            if (homeTurn)
            {
                if (ScoresPenalty(home[homeKicks % home.Length], awaySaving)) homeScore++;
                homeKicks++;
            }
            else
            {
                if (ScoresPenalty(away[awayKicks % away.Length], homeSaving)) awayScore++;
                awayKicks++;
            }
            if (PenaltyShootoutManager.TryResolveScore(homeScore, awayScore, homeKicks, awayKicks, out _))
                return (homeScore, awayScore);
            homeTurn = !homeTurn;
        }
    }

    private bool ScoresPenalty(int shooting, int saving)
    {
        int attack = 1 + roll(6);
        if (attack == 1) return false;
        int defending = 1 + roll(6);
        int difference = shooting + attack - saving - defending;
        // Room scatters a tied save from the goal line. Two of the six directions go behind the keeper.
        return difference > 0 || (difference == 0 && roll(6) < 2);
    }

    private void CreditGoals(int team, int[] starters, int goals)
    {
        var credits = new int[starters.Length];
        for (int number = 0; number < goals; number++) credits[roll(starters.Length)]++;
        for (int index = 0; index < starters.Length; index++) RecordPlayer(team, starters[index], credits[index], 0, 0, 0);
    }

    private void RecordPlayer(int team, int jersey, int goals, int assists, int yellow, int red)
    {
        save.PlayerStats ??= new();
        if (!save.PlayerStats.TryGetValue(team, out var roster)) save.PlayerStats[team] = roster = new();
        if (!roster.TryGetValue(jersey, out var stats)) roster[jersey] = stats = new();
        stats.Appearances++;
        stats.Goals += goals;
        stats.Assists += assists;
        stats.YellowCards += yellow;
        stats.RedCards += red;
    }
}

public readonly struct CampaignMatchPlayerResult
{
    public readonly int Team, Jersey, Goals, Assists, YellowCards, RedCards;

    public CampaignMatchPlayerResult(int team, int jersey, MatchManager.PlayerStats stats)
    {
        Team = team;
        Jersey = jersey;
        Goals = stats?.goals ?? 0;
        Assists = stats?.assists ?? 0;
        YellowCards = stats?.yellowCards ?? 0;
        RedCards = stats?.redCards ?? 0;
    }
}
