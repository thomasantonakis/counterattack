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

        var results = players.ToArray();
        AgeAvailability(fixture);
        SetScore(fixture, homeGoals, awayGoals, extraTime, winner, homePenalties, awayPenalties);
        foreach (var player in results)
        {
            var stats = RecordPlayer(player.Team, player.Jersey, player.Goals, player.Assists,
                player.YellowCards, player.RedCards, player.Injuries);
            for (int injury = 0; injury < player.Injuries; injury++)
                stats.InjuryMatchesRemaining = Math.Max(stats.InjuryMatchesRemaining,
                    CampaignMatchSimulation.InjuryDuration(1 + roll(6)));
            if (player.RedCards > 0) stats.SuspensionMatchesRemaining = 1;
        }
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

    public int[] Lineup(int team)
    {
        int[] lineup = team == CampaignDraft.HumanTeamIndex
            ? data.EditDefaultLineup() : Enumerable.Range(1, CampaignDraft.SquadSize).ToArray();
        if (save.PlayerStats?.TryGetValue(team, out var stats) != true) return lineup;

        var roster = Roster(team);
        var bench = lineup.Skip(11).Where(Available).ToList();
        for (int position = 0; position < 11; position++)
        {
            if (Available(lineup[position])) continue;
            int replacement = CampaignMatchSimulation.ClosestReplacement(roster, lineup[position], bench);
            lineup[position] = replacement;
            bench.Remove(replacement);
        }

        for (int position = 11; position < lineup.Length; position++)
            if (!bench.Contains(lineup[position])) lineup[position] = 0;
        return lineup;

        bool Available(int jersey) => !stats.TryGetValue(jersey, out var player) || player.IsAvailable;
    }

    private void AgeAvailability(CampaignFixture fixture)
    {
        foreach (int team in new[] { fixture.HomeTeam.Value, fixture.AwayTeam.Value })
        {
            if (save.PlayerStats?.TryGetValue(team, out var roster) != true) continue;
            foreach (var stats in roster.Values)
            {
                if (stats.InjuryMatchesRemaining > 0) stats.InjuryMatchesRemaining--;
                if (stats.SuspensionMatchesRemaining > 0) stats.SuspensionMatchesRemaining--;
            }
        }
    }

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
        var home = new CampaignMatchSimulation.Side(homeTeam, Roster(homeTeam), Lineup(homeTeam));
        var away = new CampaignMatchSimulation.Side(awayTeam, Roster(awayTeam), Lineup(awayTeam));
        var simulation = new CampaignMatchSimulation(roll);
        simulation.Regulation(home, away);
        int homeGoals = Goals(homeTeam), awayGoals = Goals(awayTeam);
        int? winner = Winner(day, fixture, homeGoals, awayGoals);
        bool extraTime = IsDecidingLeg(day, fixture) && !winner.HasValue &&
            save.Setup.MatchTieBreaker == CampaignMatchTieBreaker.ExtraTimeAndPenalties;
        if (extraTime)
        {
            simulation.ExtraTime(home, away);
            homeGoals = Goals(homeTeam);
            awayGoals = Goals(awayTeam);
            winner = Winner(day, fixture, homeGoals, awayGoals);
        }

        int? homePenalties = null, awayPenalties = null;
        if (IsDecidingLeg(day, fixture) && !winner.HasValue)
        {
            var shootout = Shootout(Shooters(home), home.Saving, Shooters(away), away.Saving);
            homePenalties = shootout.Home;
            awayPenalties = shootout.Away;
            winner = homePenalties > awayPenalties ? homeTeam : awayTeam;
        }

        AgeAvailability(fixture);
        fixture.Events = simulation.Events;
        RecordSide(home);
        RecordSide(away);
        SetScore(fixture, homeGoals, awayGoals, extraTime, winner, homePenalties, awayPenalties);

        int Goals(int team) => simulation.Events.Count(entry => entry.Team == team && entry.Kind == CampaignMatchEventKind.Goal);

        void RecordSide(CampaignMatchSimulation.Side side)
        {
            var entries = simulation.Events.Where(entry => entry.Team == side.Team).ToArray();
            foreach (int jersey in side.Appearances)
            {
                var player = entries.Where(entry => entry.Jersey == jersey).ToArray();
                var stats = RecordPlayer(side.Team, jersey,
                    player.Count(entry => entry.Kind == CampaignMatchEventKind.Goal),
                    entries.Count(entry => entry.AssistJersey == jersey),
                    player.Count(entry => entry.Kind == CampaignMatchEventKind.YellowCard),
                    player.Count(entry => entry.Kind == CampaignMatchEventKind.RedCard),
                    player.Count(entry => entry.Kind == CampaignMatchEventKind.Injury));
                foreach (var entry in player)
                {
                    if (entry.Kind == CampaignMatchEventKind.Injury) stats.InjuryMatchesRemaining = entry.MatchesOut;
                    if (entry.Kind == CampaignMatchEventKind.RedCard) stats.SuspensionMatchesRemaining = entry.MatchesOut;
                }
            }
        }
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

    private static int[] Shooters(CampaignMatchSimulation.Side side)
    {
        var ratings = side.Outfield.Select(jersey => side.Roster[jersey].shooting)
            .OrderByDescending(rating => rating).Take(5).ToArray();
        if (ratings.Length == 0 && side.Starters[0] != 0)
            return new[] { side.Roster[side.Starters[0]].shooting };
        return ratings;
    }

    private (int Home, int Away) Shootout(int[] home, int homeSaving, int[] away, int awaySaving)
    {
        int homeScore = 0, awayScore = 0, homeKicks = 0, awayKicks = 0;
        bool homeTurn = roll(2) == 0;
        while (true)
        {
            if (homeTurn)
            {
                if (home.Length > 0 && ScoresPenalty(home[homeKicks % home.Length], awaySaving)) homeScore++;
                homeKicks++;
            }
            else
            {
                if (away.Length > 0 && ScoresPenalty(away[awayKicks % away.Length], homeSaving)) awayScore++;
                awayKicks++;
            }
            if (PenaltyShootoutManager.TryResolveScore(homeScore, awayScore, homeKicks, awayKicks, out _))
                return (homeScore, awayScore);
            // Bound sudden death even when neither side can convert.
            if (homeKicks == 30 && awayKicks == 30)
                return roll(2) == 0 ? (homeScore + 1, awayScore) : (homeScore, awayScore + 1);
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

    private CampaignPlayerStatistics RecordPlayer(int team, int jersey, int goals, int assists, int yellow, int red, int injuries)
    {
        save.PlayerStats ??= new();
        if (!save.PlayerStats.TryGetValue(team, out var roster)) save.PlayerStats[team] = roster = new();
        if (!roster.TryGetValue(jersey, out var stats)) roster[jersey] = stats = new();
        stats.Appearances++;
        stats.Goals += goals;
        stats.Assists += assists;
        stats.YellowCards += yellow;
        stats.RedCards += red;
        stats.Injuries += injuries;
        return stats;
    }
}

public readonly struct CampaignMatchPlayerResult
{
    public readonly int Team, Jersey, Goals, Assists, YellowCards, RedCards, Injuries;

    public CampaignMatchPlayerResult(int team, int jersey, MatchManager.PlayerStats stats)
    {
        Team = team;
        Jersey = jersey;
        Goals = stats?.goals ?? 0;
        Assists = stats?.assists ?? 0;
        YellowCards = stats?.yellowCards ?? 0;
        RedCards = stats?.redCards ?? 0;
        Injuries = stats?.injuries ?? 0;
    }
}
