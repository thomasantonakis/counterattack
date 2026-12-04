using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public sealed class CampaignMatchDayProgress
{
    private readonly CampaignSave save;
    private readonly CampaignHubData data;
    private readonly Func<int, int> roll;
    private readonly Dictionary<int, (int[] Preference, CampaignRotationPlanner Planner)> rotationPlanners = new();
    private static readonly Dictionary<int, CampaignPlayerStatistics> NoStatistics = new();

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

    public bool CanRestartSeason => CampaignDraft.NeedsDraft(save.Setup.Format)
        && !CanAdvance && CurrentDay is { } day && day.Fixtures.All(fixture => fixture.Played);

    public CampaignFixture PendingPlayerMatch => CurrentDay?.Fixtures
        .FirstOrDefault(fixture => !fixture.Played && IsPlayerFixture(fixture));

    public bool Advance()
    {
        if (!CanAdvance) return false;
        var next = data.MatchDays[save.CurrentMatchDay + 1];
        foreach (var fixture in next.Fixtures) Resolve(fixture);
        if (next.Stage == CampaignStage.League)
            foreach (int team in next.ByeTeams)
                ResetStreaks(team, Array.Empty<int>());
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
        foreach (int team in new[] { fixture.HomeTeam.Value, fixture.AwayTeam.Value })
            ResetStreaks(team, results.Where(player => player.Team == team && player.CountsTowardStreak)
                .Select(player => player.Jersey));
        SetScore(fixture, homeGoals, awayGoals, extraTime, winner, homePenalties, awayPenalties);
        foreach (var player in results)
        {
            var stats = RecordPlayer(player.Team, player.Jersey, player.Goals, player.Assists,
                player.YellowCards, player.RedCards, player.Injuries, player.Started, player.CountsTowardStreak);
            var incidents = (fixture.Events ?? new()).Where(entry => entry.Team == player.Team && entry.Jersey == player.Jersey);
            ApplyAbsences(CampaignMatchEventKind.Injury, player.Injuries);
            ApplyAbsences(CampaignMatchEventKind.RedCard, player.RedCards);
            ApplyYellowCardSuspension(stats, player.YellowCards);

            void ApplyAbsences(CampaignMatchEventKind kind, int count)
            {
                var entries = incidents.Where(entry => entry.Kind == kind).ToArray();
                for (int index = 0; index < count; index++)
                {
                    int duration = AbsenceDuration(1 + roll(12));
                    if (index < entries.Length) entries[index].MatchesOut = duration;
                    if (kind == CampaignMatchEventKind.Injury)
                        stats.InjuryMatchesRemaining = Math.Max(stats.InjuryMatchesRemaining, duration);
                    else
                        stats.SuspensionMatchesRemaining = Math.Max(stats.SuspensionMatchesRemaining, duration);
                }
            }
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
        int[] lineup = PreferredLineup(team);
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

        bool Available(int jersey) => !stats.TryGetValue(jersey, out var player) || player.CanPlay(jersey);
    }

    internal int[] PreferredLineup(int team) => team == CampaignDraft.HumanTeamIndex
        ? data.EditDefaultLineup() : Enumerable.Range(1, CampaignDraft.SquadSize).ToArray();

    public CampaignStartingLineup PlanSimulatedLineup(CampaignFixture fixture, int team) =>
        PlanLineup(CurrentDay, fixture, team, RotationTarget(CurrentDay, fixture)).Selection;

    internal int[] PlanMatchSquad(CampaignFixture fixture, int team)
    {
        var squad = PlanLineup(CurrentDay, fixture, team, RotationTarget(CurrentDay, fixture)).MatchSquad;
        Array.Resize(ref squad, CampaignDraft.SquadSize);
        return squad;
    }

    private (CampaignStartingLineup Selection, int[] MatchSquad) PlanLineup(
        CampaignMatchDay day, CampaignFixture fixture, int team, int targetChanges)
    {
        if (team != fixture.HomeTeam && team != fixture.AwayTeam)
            throw new ArgumentException("The team is not in this fixture.", nameof(team));
        var preference = PreferredLineup(team);
        if (!rotationPlanners.TryGetValue(team, out var cached) || !cached.Preference.SequenceEqual(preference))
        {
            cached = (preference, new CampaignRotationPlanner(Roster(team), preference));
            rotationPlanners[team] = cached;
        }

        Dictionary<int, CampaignPlayerStatistics> stats = null;
        save.PlayerStats?.TryGetValue(team, out stats);
        bool protectForCup = day.Stage == CampaignStage.League && NextKnownFixtureIsCup(team);
        return cached.Planner.Plan(stats ?? NoStatistics, targetChanges, protectForCup);
    }

    private int RotationTarget(CampaignMatchDay day, CampaignFixture fixture)
    {
        if (day.Stage != CampaignStage.League) return 2;
        var standings = new CampaignTeamTable(data).Standings(Enumerable.Range(0, data.Teams.Count), false);
        var points = standings.ToDictionary(row => row.Team, row => row.Points);
        return Math.Abs(points[fixture.HomeTeam.Value] - points[fixture.AwayTeam.Value]) <= 6 ? 3 : 4;
    }

    private bool NextKnownFixtureIsCup(int team)
    {
        foreach (var day in data.MatchDays.Skip(save.CurrentMatchDay + 1))
        {
            if (day.Stage == CampaignStage.League && day.ByeTeams.Contains(team)) return false;
            if (day.Fixtures.Any(fixture => !fixture.Played &&
                (MatchesTeam(fixture.HomeTeam, fixture.Home) || MatchesTeam(fixture.AwayTeam, fixture.Away))))
                return day.Stage != CampaignStage.League;
        }

        return false;

        bool MatchesTeam(int? resolved, CampaignEntrant entrant) =>
            resolved.HasValue ? resolved == team : entrant?.Kind == CampaignEntrantKind.Team && entrant.Index == team;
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

    private static int AbsenceDuration(int die) => die <= 7 ? 1 : die <= 10 ? 2 : die == 11 ? 3 : 0;

    private void ResetStreaks(int team, IEnumerable<int> qualifying)
    {
        if (save.PlayerStats?.TryGetValue(team, out var roster) != true) return;
        var keep = qualifying.ToHashSet();
        foreach (var (jersey, player) in roster)
            if (!keep.Contains(jersey)) player.Consecutive = 0;
    }

    public string NextAvailableMatchDay(int team, int matchesOut)
    {
        if (matchesOut <= 0) return "–";
        foreach (var day in data.MatchDays.Skip(Math.Max(0, save.CurrentMatchDay)))
        {
            if (!day.Fixtures.Any(fixture => !fixture.Played &&
                (BelongsToTeam(fixture.HomeTeam, fixture.Home) || BelongsToTeam(fixture.AwayTeam, fixture.Away)))) continue;
            if (matchesOut-- == 0) return CampaignHubData.DayName(day);
        }
        return "TBD";

        bool BelongsToTeam(int? resolved, CampaignEntrant entrant) =>
            resolved.HasValue ? resolved == team : entrant?.Kind == CampaignEntrantKind.Team && entrant.Index == team;
    }

    internal Dictionary<int, CampaignRosterPlayer> Roster(int team) => data.RosterCards(team);

    internal IReadOnlyDictionary<int, CampaignPlayerStatistics> PlayerStatistics(int team) =>
        save.PlayerStats != null && save.PlayerStats.TryGetValue(team, out var stats) ? stats : NoStatistics;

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
        int targetChanges = RotationTarget(day, fixture);
        var homePlan = PlanLineup(day, fixture, homeTeam, targetChanges);
        var awayPlan = PlanLineup(day, fixture, awayTeam, targetChanges);
        var home = new CampaignMatchSimulation.Side(homeTeam, Roster(homeTeam), homePlan.MatchSquad);
        var away = new CampaignMatchSimulation.Side(awayTeam, Roster(awayTeam), awayPlan.MatchSquad);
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
        List<CampaignPenaltyKick> shootoutKicks = null;
        if (IsDecidingLeg(day, fixture) && !winner.HasValue)
        {
            shootoutKicks = new List<CampaignPenaltyKick>();
            var shootout = Shootout(home, away, shootoutKicks);
            homePenalties = shootout.Home;
            awayPenalties = shootout.Away;
            winner = homePenalties > awayPenalties ? homeTeam : awayTeam;
        }

        AgeAvailability(fixture);
        fixture.HomeStartingLineup = homePlan.Selection;
        fixture.AwayStartingLineup = awayPlan.Selection;
        fixture.HomeBench = homePlan.MatchSquad.Skip(11).Where(jersey => jersey > 0).ToArray();
        fixture.AwayBench = awayPlan.MatchSquad.Skip(11).Where(jersey => jersey > 0).ToArray();
        fixture.ShootoutKicks = shootoutKicks;
        fixture.Events = simulation.Events;
        foreach (var entry in fixture.Events)
            if (entry.Kind is CampaignMatchEventKind.Injury or CampaignMatchEventKind.RedCard)
                entry.MatchesOut = AbsenceDuration(1 + roll(12));
        RecordSide(home);
        RecordSide(away);
        SetScore(fixture, homeGoals, awayGoals, extraTime, winner, homePenalties, awayPenalties);

        int Goals(int team) => simulation.Events.Count(entry => entry.Team == team && entry.Kind == CampaignMatchEventKind.Goal);

        void RecordSide(CampaignMatchSimulation.Side side)
        {
            var entries = simulation.Events.Where(entry => entry.Team == side.Team).ToArray();
            var qualifying = new HashSet<int>(side.InitialStarters);
            qualifying.UnionWith(entries.Where(entry => entry.Minute <= 45 && entry.SubstituteJersey.HasValue)
                .Select(entry => entry.SubstituteJersey.Value));
            ResetStreaks(side.Team, qualifying);
            foreach (int jersey in side.Appearances)
            {
                var player = entries.Where(entry => entry.Jersey == jersey).ToArray();
                int yellow = player.Count(entry => entry.Kind == CampaignMatchEventKind.YellowCard);
                var stats = RecordPlayer(side.Team, jersey,
                    player.Count(entry => entry.Kind == CampaignMatchEventKind.Goal),
                    entries.Count(entry => entry.AssistJersey == jersey),
                    yellow,
                    player.Count(entry => entry.Kind == CampaignMatchEventKind.RedCard),
                    player.Count(entry => entry.Kind == CampaignMatchEventKind.Injury),
                    side.InitialStarters.Contains(jersey), qualifying.Contains(jersey));
                foreach (var entry in player)
                {
                    if (entry.Kind == CampaignMatchEventKind.Injury) stats.InjuryMatchesRemaining = entry.MatchesOut;
                    if (entry.Kind == CampaignMatchEventKind.RedCard) stats.SuspensionMatchesRemaining = entry.MatchesOut;
                }
                ApplyYellowCardSuspension(stats, yellow);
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
        var jerseys = side.Outfield.OrderByDescending(jersey => side.Roster[jersey].shooting).Take(5).ToArray();
        if (jerseys.Length == 0 && side.Starters[0] != 0) return new[] { side.Starters[0] };
        return jerseys;
    }

    private (int Home, int Away) Shootout(CampaignMatchSimulation.Side home, CampaignMatchSimulation.Side away,
        List<CampaignPenaltyKick> kicks)
    {
        int[] homeOrder = Shooters(home), awayOrder = Shooters(away);
        int homeScore = 0, awayScore = 0, homeKicks = 0, awayKicks = 0;
        bool homeTurn = roll(2) == 0;
        while (true)
        {
            if (homeTurn)
            {
                if (Kick(home, homeOrder, homeKicks++, away.Saving)) homeScore++;
            }
            else
            {
                if (Kick(away, awayOrder, awayKicks++, home.Saving)) awayScore++;
            }
            if (PenaltyShootoutManager.TryResolveScore(homeScore, awayScore, homeKicks, awayKicks, out _))
                return (homeScore, awayScore);
            // Bound sudden death even when neither side can convert.
            if (homeKicks == 30 && awayKicks == 30)
            {
                bool homeDecider = roll(2) == 0;
                kicks.Add(new CampaignPenaltyKick { Home = homeDecider, Scored = true, Decider = true });
                return homeDecider ? (homeScore + 1, awayScore) : (homeScore, awayScore + 1);
            }
            homeTurn = !homeTurn;
        }

        bool Kick(CampaignMatchSimulation.Side side, int[] order, int index, int opponentSaving)
        {
            int jersey = order.Length == 0 ? 0 : order[index % order.Length];
            bool scored = jersey > 0 && ScoresPenalty(side.Roster[jersey].shooting, opponentSaving);
            kicks.Add(new CampaignPenaltyKick { Home = homeTurn, Jersey = jersey, Scored = scored });
            return scored;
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

    private static void ApplyYellowCardSuspension(CampaignPlayerStatistics player, int newYellows)
    {
        player.SuspensionMatchesRemaining += player.YellowCards / 3 - (player.YellowCards - newYellows) / 3;
    }

    private CampaignPlayerStatistics RecordPlayer(int team, int jersey, int goals, int assists, int yellow, int red, int injuries,
        bool started, bool countsTowardStreak)
    {
        save.PlayerStats ??= new();
        if (!save.PlayerStats.TryGetValue(team, out var roster)) save.PlayerStats[team] = roster = new();
        if (!roster.TryGetValue(jersey, out var stats)) roster[jersey] = stats = new();
        stats.Appearances++;
        if (!started) stats.SubstituteAppearances++;
        if (countsTowardStreak) stats.Consecutive++;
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

    public readonly bool Started, CountsTowardStreak;

    public CampaignMatchPlayerResult(int team, int jersey, MatchManager.PlayerStats stats,
        bool started = true, bool firstHalfSubstitute = false)
    {
        Team = team;
        Jersey = jersey;
        Started = started;
        CountsTowardStreak = started || firstHalfSubstitute;
        Goals = stats?.goals ?? 0;
        Assists = stats?.assists ?? 0;
        YellowCards = stats?.yellowCards ?? 0;
        RedCards = stats?.redCards ?? 0;
        Injuries = stats?.injuries ?? 0;
    }
}
