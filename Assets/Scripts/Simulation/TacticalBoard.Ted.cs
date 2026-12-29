using System.Collections.Generic;
using UnityEngine;

/// <summary>Other positions that follow from this one. Ted Lasso looks at them before a choice.</summary>
public sealed partial class TacticalBoard
{
    /// <summary>The ball is still loose, and this is the board as it will be once an opponent has collected it.</summary>
    public bool expected { get; private set; }

    /// <summary>The board once this player has collected the loose ball. The other team attacks if that is a defender.</summary>
    public TacticalBoard CollectedBy(Piece collector)
    {
        var pieces = Copies(piece => piece == collector ? ballHex : piece.hex, !collector.attacks);
        return new TacticalBoard(tactics, collector.attacks ? direction : -direction, ballHex, pieces, true) { expected = true };
    }

    /// <summary>The board after several moves at once.</summary>
    public TacticalBoard After(IReadOnlyDictionary<PlayerToken, HexCell> moves)
        => new(tactics, direction, ballHex, Copies(piece => moves.TryGetValue(piece.token, out var to) ? to : piece.hex, false), possession) { expected = expected };

    /// <summary>How many opponents of the defence the ball cannot be played to, because they stand offside.</summary>
    public int Offside
    {
        get
        {
            int count = 0;
            foreach (var piece in attackers) if (piece.offside) count++;
            return count;
        }
    }

    /// <summary>
    /// The same chance along the path that the game itself draws: an opponent on it blocks the pass, and one next to it rolls. The goalkeeper
    /// also reaches three hexes to each side in the own box. The mover and the receiver cover the hex they stand on.
    /// </summary>
    private float PassChanceByTheRules(HexCell target)
    {
        const int wall = 3;
        var match = MatchManager.Instance;
        var path = GroundPassCommon.CalculateThickPath(match.hexGrid, ballHex, target, match.ball.PhysicalRadius);
        var open = new List<HexCell>(path.Count);
        foreach (var hex in path) if (hex != null && !attackers.Exists(mate => mate.hex == hex)) open.Add(hex);
        float left = 1f;
        foreach (var defender in defenders)
        {
            if (path.Contains(defender.hex)) return 0f;
            bool rolls = false;
            foreach (var hex in open)
                rolls |= Distance(hex, defender.hex) == 1 || defender.keeper && hex.isInPenaltyBox == direction && hex.coordinates.x == defender.hex.coordinates.x
                    && Mathf.Abs(hex.coordinates.z - defender.hex.coordinates.z) <= wall;
            if (rolls) left *= 1f - defender.steal;
        }
        return left;
    }

    /// <summary>Scoring chance of a full shot from here while everybody stays where they are.</summary>
    public float FullShot(PlayerToken shooter, HexCell hex)
    {
        if (OpenShot(shooter, hex) <= 0f || hex.ShootingPaths == null) return 0f;
        ReadShot(shooter, hex, 0);
        return BestTarget(-1, null);
    }

    // ---- Where this attack ends ----

    /// <summary>One way in which the attack can go on: this opponent runs to a hex, and shoots there or has to keep the ball for one more run.</summary>
    private struct WayToGoal
    {
        public Piece runner;
        public HexCell half, end;
        public float worth;
        public bool shoots;
    }

    private List<WayToGoal> waysToGoal;
    private readonly Dictionary<(int way, int defender, HexCell stands), float> closed = new();
    private const int WaysThatCount = 6;

    /// <summary>
    /// What this attack leads to if the defence stands like this, with one defender somewhere else: who has the ball or can get it on the
    /// ground runs into a snapshot, at once or with one more run, and before that second run the defenders tackle.
    /// </summary>
    public float GoalThreat(Piece moved, HexCell to)
    {
        waysToGoal ??= FindWaysToGoal();
        if (waysToGoal.Count == 0) return 0f;
        int mover = moved == null ? -1 : defenders.IndexOf(moved);
        System.Array.Clear(mostThreats, 0, WaysThatCount);
        for (int i = 0; i < waysToGoal.Count; i++)
        {
            var way = waysToGoal[i];
            if (way.worth <= mostThreats[WaysThatCount - 1]) continue;
            float left = way.worth;
            for (int d = 0; d < defenders.Count && left > 0f; d++)
            {
                if (defenders[d].keeper) continue;
                var at = d == mover ? to : defenders[d].hex;
                if (at == way.end) left = 0f;
                else if (Distance(at, way.end) == 1 || Distance(at, way.half) == 1) left *= 1f - defenders[d].steal - .05f;
            }
            if (left <= 0f) continue;
            left *= way.shoots ? mover < 0 ? 1f : LeftOfTheShot(i, mover, to) : 1f - TackleRisk(way.runner.token, way.end, 1f, 1f, mover, to);
            for (int place = 0; place < WaysThatCount; place++)
                if (left > mostThreats[place]) (left, mostThreats[place]) = (mostThreats[place], left);
        }
        // One defender rarely closes every way. The others count too, so that the first of two who have to go sees a reason.
        const float best = .6f;
        float all = 0f;
        foreach (float threat in mostThreats) all += threat;
        return best * mostThreats[0] + (1f - best) * all / WaysThatCount;
    }

    private readonly float[] mostThreats = new float[WaysThatCount];

    /// <summary>The part of this shot that is left when the defender stands here and may still take two steps into its way.</summary>
    private float LeftOfTheShot(int way, int defender, HexCell stands)
    {
        if (closed.TryGetValue((way, defender, stands), out float left)) return left;
        var end = waysToGoal[way].end;
        ReadShot(waysToGoal[way].runner.token, end, 1);
        float open = BestTarget(-1, null), least = open;
        if (open > 0f)
            foreach (var hex in HexGrid.GetHexesInRange(MatchManager.Instance.hexGrid, stands, 2))
                if (hex != null && hex != end && !hex.isOutOfBounds) least = Mathf.Min(least, BestTarget(defender, hex, least));
        // The best answer that was there before stays, as far as it was somebody else's.
        return closed[(way, defender, stands)] = open <= 0f ? 1f : least / open;
    }

    private List<WayToGoal> FindWaysToGoal()
    {
        // Somebody in the lane does not close it: before the pass the player on the ball can still take two steps, or lift it over.
        const float laterRun = .8f, anotherAngle = .5f;
        const int shotsThatCount = 10, stepsBefore = 2;
        var ways = new List<WayToGoal>();
        if (!possession || holder == null || holder.keeper) return ways;
        var grid = MatchManager.Instance.hexGrid;
        foreach (var piece in attackers)
        {
            int pace = piece.token.pace;
            if (piece.keeper || piece.offside || piece.hex.coordinates.x * direction + 2 * pace < 12) continue;
            int away = Distance(ballHex, piece.hex);
            if (piece != holder && away > GroundRange + stepsBefore) continue;
            float arrives = piece == holder ? 1f : Mathf.Max(anotherAngle, away > GroundRange ? 0f : PassChanceByTheRules(piece.hex));
            var shots = new List<(HexCell hex, float worth)>();
            foreach (var hex in HexGrid.GetHexesInRange(grid, piece.hex, 2 * pace))
                if (hex != null && !hex.isOutOfBounds && hex.isInPenaltyBox == direction && (hex == piece.hex || hex.GetOccupyingToken() == null)
                    && ShotAfterAnswer(piece.token, hex, 1) is var worth && worth > 0f) shots.Add((hex, worth));
            if (shots.Count == 0) continue;
            shots.Sort((x, y) => y.worth.CompareTo(x.worth));
            int found = 0;
            foreach (var hex in HexGridUtils.GetReachableHexes(grid, piece.hex, pace).reachableHexes)
            {
                if (hex == null || hex.isInGoal != 0 || hex.coordinates.x * direction < piece.hex.coordinates.x * direction) continue;
                foreach (var (shot, worth) in shots)
                {
                    int left = Distance(hex, shot);
                    if (left > pace) continue;
                    ways.Add(new WayToGoal { runner = piece, half = HalfWay(piece.hex, hex), end = hex, worth = arrives * worth * (left == 0 ? 1f : laterRun), shoots = left == 0 });
                    found++;
                    break;
                }
            }
            if (found == 0) continue;
            foreach (var (shot, worth) in shots.GetRange(0, Mathf.Min(shotsThatCount, shots.Count)))
                if (Distance(piece.hex, shot) <= pace && !ways.Exists(way => way.runner == piece && way.end == shot && way.shoots))
                    ways.Add(new WayToGoal { runner = piece, half = HalfWay(piece.hex, shot), end = shot, worth = arrives * worth, shoots = true });
        }
        ways.Sort((x, y) => y.worth.CompareTo(x.worth));
        return ways;
    }

    private static HexCell HalfWay(HexCell from, HexCell to)
    {
        HexCell half = to;
        int least = int.MaxValue, whole = Distance(from, to);
        foreach (var hex in HexGrid.GetHexesInRange(MatchManager.Instance.hexGrid, from, (whole + 1) / 2))
        {
            if (hex == null || hex.isOutOfBounds) continue;
            int off = Mathf.Abs(Distance(from, hex) + Distance(hex, to) - whole) * 10 + Mathf.Abs(Distance(from, hex) - Distance(hex, to));
            if (off < least) (least, half) = (off, hex);
        }
        return half;
    }

    private List<Piece> Copies(System.Func<Piece, HexCell> place, bool turned)
    {
        var pieces = new List<Piece>(attackers.Count + defenders.Count);
        void Copy(Piece piece) => pieces.Add(new Piece { token = piece.token, hex = place(piece), attacks = piece.attacks != turned, keeper = piece.keeper,
            beaten = piece.beaten, steal = piece.steal });
        foreach (var piece in attackers) Copy(piece);
        foreach (var piece in defenders) Copy(piece);
        return pieces;
    }
}
