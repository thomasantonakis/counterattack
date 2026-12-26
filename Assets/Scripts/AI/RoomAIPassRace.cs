using System;
using System.Collections.Generic;
using System.Linq;

[Serializable]
public sealed class RoomAIPassRacePreview
{
    public string collectorTokenKey;
    public int collectionPhases;
    public int pickupCost;
    public int remainingPace;
    public int continuationHexes;
    public int safeContinuationHexes;
    public int crossedZones;
    public bool opponentCollectsFirst;
    public float pickupSurvival = 1f;
    public float continuationSurvival = 1f;
    public float recoveryProbability;
    public float routeExpectedGoals = -1f;
    public float bestScoringRouteExpectedGoals = -1f;
    public RoomHexCoordinates bestContinuationHex;
}

/// <summary>
/// What the opponents and teammates of one collector can do on an unchanged board. Computed once
/// and reused for every landing hex. A bit in a mask is a player's position in the list.
/// </summary>
internal sealed class RoomAIPassRaceBoard
{
    private readonly HexGrid grid;
    private readonly PlayerToken collector;
    private readonly PlayerToken[] teammates;
    private readonly UnityEngine.Vector3Int[] teammateHexes;
    private readonly int[] nextTo, canTackle;
    private readonly float[] continuation, tackleLoss;
    private readonly Dictionary<int, float> recoveries = new();
    private readonly Dictionary<int, float> shots = new();
    public readonly PlayerToken[] opponents;

    public RoomAIPassRaceBoard(HexGrid grid, PlayerToken collector, List<PlayerToken> allTokens,
        ISet<HexCell> vacated, int defensivePhases)
    {
        this.grid = grid;
        this.collector = collector;
        opponents = allTokens.Where(t => t != null && t.isPlaying
            && t.isHomeTeam != collector.isHomeTeam && t.GetCurrentHex() != null).ToArray();
        teammates = allTokens.Where(t => t != null && t != collector && t.isPlaying
            && t.isHomeTeam == collector.isHomeTeam && t.GetCurrentHex() != null).ToArray();
        if (opponents.Length > 31 || teammates.Length > 31) throw new InvalidOperationException("Too many players for a mask");
        teammateHexes = teammates.Select(t => t.GetCurrentHex().coordinates).ToArray();
        nextTo = new int[grid.cells.Length];
        canTackle = new int[grid.cells.Length];
        continuation = new float[opponents.Length];
        tackleLoss = new float[opponents.Length];
        for (int i = 0; i < opponents.Length; i++)
        {
            PlayerToken opponent = opponents[i];
            HexCell hex = opponent.GetCurrentHex();
            continuation[i] = ExpectedStatsCalculator.CalculateMovementInterceptionExpectation(opponent).continuationProbability;
            tackleLoss[i] = ExpectedStatsCalculator.CalculateGroundDuelExpectationWithDefenderSkill(
                collector, opponent, opponent.tackling).xTackles;
            foreach (var direction in hex.GetDirectionVectors())
            {
                int index = Index(hex.coordinates.x + direction.x, hex.coordinates.z + direction.y);
                if (index >= 0) nextTo[index] |= 1 << i;
            }
            foreach (HexCell reached in HexGridUtils.GetReachableHexes(grid, hex, opponent.pace * defensivePhases, vacated).reachableHexes)
                if (!reached.isOutOfBounds)
                    foreach (HexCell neighbor in reached.GetNeighbors(grid)) canTackle[Index(neighbor)] |= 1 << i;
        }
    }

    public int Index(HexCell hex) => Index(hex.coordinates.x, hex.coordinates.z);

    private int Index(int x, int z)
    {
        x += grid.GridWidth / 2;
        z += grid.GridHeight / 2;
        int rows = grid.cells.GetLength(1);
        return x < 0 || z < 0 || z >= rows || x >= grid.cells.GetLength(0) ? -1 : x * rows + z;
    }

    /// <summary>Opponents next to this hex.</summary>
    public int NextTo(HexCell hex) => nextTo[Index(hex)];

    public float RouteSurvival(int opponentsPassed, out int zones)
    {
        zones = 0;
        float survival = 1f;
        for (int i = 0; opponentsPassed != 0; i++, opponentsPassed >>= 1)
        {
            if ((opponentsPassed & 1) == 0) continue;
            zones++;
            survival *= continuation[i];
        }
        return survival;
    }

    /// <summary>The strongest tackle an opponent can make after moving next to this hex.</summary>
    public bool CanBeTackled(HexCell hex, out float strongestLoss)
    {
        strongestLoss = 0f;
        int tacklers = canTackle[Index(hex)];
        for (int i = 0, left = tacklers; left != 0; i++, left >>= 1)
            if ((left & 1) != 0) strongestLoss = Math.Max(strongestLoss, tackleLoss[i]);
        return tacklers != 0;
    }

    /// <summary>The chance that a teammate within two hexes recovers a lost ball.</summary>
    public float Recovery(HexCell hex)
    {
        int near = 0;
        for (int i = 0; i < teammateHexes.Length; i++)
            if (HexGridUtils.GetHexStepDistance(teammateHexes[i], hex.coordinates) <= 2) near |= 1 << i;
        if (near == 0) return 0f;
        if (!recoveries.TryGetValue(near, out float recovery))
        {
            recovery = ExpectedStatsCalculator.CalculateAtLeastOneRecoveryProbability(
                teammates.Where((_, i) => (near & 1 << i) != 0).ToArray());
            recoveries[near] = recovery;
        }
        return recovery;
    }

    /// <summary>Expected goals of a snapshot from this hex at the given goal, or -1 without a shot.</summary>
    public float Shot(RoomAIDecisionSnapshot snapshot, ShotManager shotManager, HexCell hex, int goalSide)
    {
        if (!hex.CanShootFrom || hex.ShootingPaths == null || shotManager == null) return -1f;
        int index = Index(hex);
        if (shots.TryGetValue(index, out float expectedGoals)) return expectedGoals;
        expectedGoals = -1f;
        if (hex.ShootingPaths.Keys.Any(goal => goal != null && goal.isInGoal == goalSide))
        {
            string shotKey = $"pass-race|{collector.GetEntityId()}|{hex.GetEntityId()}";
            if (!snapshot.expectedGoalsCache.TryGetValue(shotKey, out var shot))
            {
                shot = new RoomAIExpectedGoalsPreview();
                shot.calculated = shotManager.TryCalculateBestExpectedGoalsPreview(collector, hex, "snapshot",
                    out shot.expectedGoals, out shot.shootingPenalty, out shot.blockerCount, out shot.goalkeeperPenalty);
                snapshot.expectedGoalsCache[shotKey] = shot;
            }
            if (shot.calculated) expectedGoals = shot.expectedGoals;
        }
        shots[index] = expectedGoals;
        return expectedGoals;
    }
}

/// <summary>Collection cost, route interactions and defender reach share one phase horizon.</summary>
public static class RoomAIPassRace
{
    // Routes of the current evaluation, in breadth-first order.
    private static HexCell[] routeEnds = Array.Empty<HexCell>();
    private static int[] routeLengths = Array.Empty<int>(), routeOpponents = Array.Empty<int>(), visited = Array.Empty<int>();
    private static int evaluation;

    public static bool IsWithinDefenderReach(RoomAITokenSnapshot defender, RoomHexCoordinates hex, int phases)
    {
        return defender?.currentHex != null && RoomAITacticalSafety.Distance(defender.currentHex, hex)
            <= Math.Max(0, defender.pace) * Math.Max(0, phases) + 1;
    }
    public static RoomAIPassRacePreview Evaluate(RoomAIDecisionSnapshot snapshot, PlayerToken collector,
        HexCell landing, bool alreadyOnLanding = false)
    {
        MatchManager match = MatchManager.Instance;
        HexGrid grid = match?.hexGrid;
        if (snapshot == null || collector == null || landing == null || grid == null) return null;
        HexCell start = collector.GetCurrentHex();
        if (start == null) return null;
        var vacated = new HashSet<HexCell> { start };
        int cost = 0;
        if (!alreadyOnLanding && start != landing)
        {
            cost = HexGridUtils.FindPath(start, landing, grid, vacated).Count;
            if (cost == 0) return null;
        }
        int pace = Math.Max(1, collector.pace);
        int phases = Math.Max(1, (cost + pace - 1) / pace);
        var result = new RoomAIPassRacePreview
        {
            collectorTokenKey = (collector.isHomeTeam ? "Home:" : "Away:") + collector.jerseyNumber,
            pickupCost = cost, collectionPhases = phases, remainingPace = phases * pace - cost
        };
        // If pickup used two attacking phases, opponents had one movement
        // before it and get another before the following attacking action.
        string boardKey = $"{start.GetEntityId()}|{phases}|{collector.isHomeTeam}";
        if (!snapshot.passRaceBoards.TryGetValue(boardKey, out var board))
        {
            board = new RoomAIPassRaceBoard(grid, collector, match.playerTokenManager.allTokens, vacated, phases);
            snapshot.passRaceBoards[boardKey] = board;
        }
        int defensesBeforeCollection = phases - 1;
        foreach (var opponent in board.opponents)
        {
            if (!alreadyOnLanding && opponent.GetCurrentHex() == landing)
            {
                result.opponentCollectsFirst = true;
                break;
            }
            // A route is never shorter than the straight distance, so most need no search.
            int reach = opponent.pace * defensesBeforeCollection;
            if (reach <= 0 || HexGridUtils.GetHexStepDistance(opponent.GetCurrentHex(), landing) > reach) continue;
            int steps = HexGridUtils.FindPath(opponent.GetCurrentHex(), landing, grid, vacated).Count;
            if (steps > 0 && steps <= reach)
            {
                result.opponentCollectsFirst = true;
                break;
            }
        }
        // Before pickup this is an off-ball runner, not a dribbler. Crossing a
        // ZOI cannot trigger movement interceptions until the runner has the ball.
        result.pickupSurvival = result.opponentCollectsFirst ? 0f : 1f;
        int bestZones = 0;
        float bestValue = float.NegativeInfinity;
        int goalSide = (collector.isHomeTeam ? match.homeTeamDirection : match.awayTeamDirection)
            == MatchManager.TeamAttackingDirection.LeftToRight ? 1 : -1;
        int routes = FindContinuationRoutes(grid, board, landing, result.remainingPace, start);
        for (int route = 0; route < routes; route++)
        {
            HexCell endpoint = routeEnds[route];
            if (endpoint.isOutOfBounds && endpoint.isInGoal == 0) continue;
            result.continuationHexes++;
            float survival = board.RouteSurvival(routeOpponents[route], out int zones);
            bool safe = !board.CanBeTackled(endpoint, out float strongestLoss) && zones == 0;
            if (safe && !result.opponentCollectsFirst) result.safeContinuationHexes++;
            float recovery = board.Recovery(endpoint);
            float effectiveSurvival = survival * (1f - strongestLoss * (1f - recovery));
            // A first-phase run into the box may Snapshot before DefMP. Do not
            // let a defender spend a future full Pace to erase that opportunity.
            // Current route interceptions still apply through `survival`.
            if (phases == 1 && endpoint.isInPenaltyBox == goalSide)
            {
                strongestLoss = 0f;
                effectiveSurvival = survival;
            }
            float xg = board.Shot(snapshot, match.shotManager, endpoint, goalSide);
            // Recovery is possession value, not permission for the original
            // collector to take the advertised shot after losing the ball.
            float routeXg = xg < 0f ? -1f : result.pickupSurvival * survival * (1f - strongestLoss) * xg;
            result.bestScoringRouteExpectedGoals = Math.Max(result.bestScoringRouteExpectedGoals, routeXg);
            float value = (safe ? .15f : 0f) + effectiveSurvival + Math.Max(0f, routeXg) * 4f;
            if (value <= bestValue) continue;
            bestValue = value;
            result.continuationSurvival = effectiveSurvival;
            result.recoveryProbability = recovery;
            result.routeExpectedGoals = routeXg;
            result.bestContinuationHex = RoomHexCoordinates.FromHex(endpoint);
            bestZones = zones;
        }
        result.crossedZones = bestZones;
        if (result.continuationHexes == 0) result.continuationSurvival = 0f;
        return result;
    }

    private static int FindContinuationRoutes(HexGrid grid, RoomAIPassRaceBoard board, HexCell start, int budget,
        HexCell vacated)
    {
        int size = grid.cells.Length;
        if (visited.Length < size)
        {
            routeEnds = new HexCell[size];
            routeLengths = new int[size];
            routeOpponents = new int[size];
            visited = new int[size];
            evaluation = 0;
        }
        evaluation++;
        int count = 0;
        routeEnds[count] = start;
        routeLengths[count] = routeOpponents[count] = 0;
        count++;
        visited[board.Index(start)] = evaluation;
        for (int route = 0; route < count; route++)
        {
            HexCell current = routeEnds[route];
            if (routeLengths[route] >= budget || current.isInGoal != 0) continue;
            foreach (HexCell neighbor in current.GetNeighbors(grid))
            {
                int index = board.Index(neighbor);
                if (visited[index] == evaluation
                    || (neighbor.isAttackOccupied || neighbor.isDefenseOccupied) && !ReferenceEquals(neighbor, vacated)) continue;
                visited[index] = evaluation;
                routeEnds[count] = neighbor;
                routeLengths[count] = routeLengths[route] + 1;
                routeOpponents[count] = routeOpponents[route] | board.NextTo(neighbor);
                count++;
            }
        }
        return count;
    }
}
