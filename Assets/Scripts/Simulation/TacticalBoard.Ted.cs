using System.Collections.Generic;
using UnityEngine;

/// <summary>Other positions that follow from this one. Ted Lasso looks at them before a choice.</summary>
public sealed partial class TacticalBoard
{
    /// <summary>The ball is still loose, and this is the board as it will be once an opponent has collected it.</summary>
    public bool expected { get; private set; }

    /// <summary>How far the next pass along the ground may go. After a loose ball that is less.</summary>
    private int nextPass = GroundRange;

    /// <summary>The board once this player has collected the loose ball. The other team attacks if that is a defender.</summary>
    public TacticalBoard CollectedBy(Piece collector, int nextPass = GroundRange)
    {
        var pieces = Copies(piece => piece == collector ? ballHex : piece.hex, !collector.attacks);
        return new TacticalBoard(tactics, collector.attacks ? direction : -direction, ballHex, pieces, true) { expected = true, nextPass = nextPass };
    }

    /// <summary>The board once the pass has arrived here and this player of the attack has it.</summary>
    public TacticalBoard PassedTo(HexCell target, Piece receiver)
        => new(tactics, direction, target, Copies(piece => piece == receiver ? target : piece.hex, false), true);

    /// <summary>The board once a headed ball has come to this player here. Whoever jumped for the header is out of the next movement phase.</summary>
    public TacticalBoard HeadedTo(HexCell target, Piece receiver, ICollection<Piece> jumped)
    {
        var jumpers = new HashSet<PlayerToken>();
        foreach (var piece in jumped) jumpers.Add(piece.token);
        var pieces = Copies(piece => piece == receiver ? target : piece.hex, false);
        foreach (var piece in pieces) if (jumpers.Contains(piece.token)) (piece.beaten, piece.steal) = (true, 0f);
        return new(tactics, direction, target, pieces, true);
    }

    /// <summary>Who gets a pass to this hex: whoever stands there, or else the nearest team-mate who can run to it, because the attack moves first.</summary>
    public Piece WhoGets(HexCell target)
    {
        Piece nearest = null;
        int run = int.MaxValue;
        foreach (var piece in attackers)
        {
            if (piece.offside || piece.hex == ballHex) continue;
            if (piece.hex == target) return piece;
            int distance = Distance(piece.hex, target);
            if ((!piece.keeper || GoalkeeperMayFetch(target)) && distance <= piece.token.pace && distance < run) (run, nearest) = (distance, piece);
        }
        return nearest;
    }

    /// <summary>The own goalkeeper runs on to a back pass, but only in the own third.</summary>
    public bool GoalkeeperMayFetch(HexCell hex) => hex.coordinates.x * direction <= -8;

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
    /// The opponents who are free for a counter-attack when the ball is lost here: onside, not behind the ball, and after one
    /// run each at most one man of this team can still be in front of them. Whoever is too far away for one pass counts half.
    /// </summary>
    public float FreeRunners(HexCell where)
    {
        if (freeRunners.TryGetValue(where, out float free)) return free;
        // Depth counts towards the own goal of the team that loses the ball.
        int Depth(HexCell hex) => -hex.coordinates.x * direction;
        int ball = Depth(where), deepest = int.MinValue, second = int.MinValue;
        foreach (var mate in attackers)
        {
            int depth = Depth(mate.hex);
            if (depth > deepest) (deepest, second) = (depth, deepest);
            else if (depth > second) second = depth;
        }
        int line = Mathf.Max(0, ball, second);
        foreach (var runner in defenders)
        {
            int depth = Depth(runner.hex), pace = runner.token.pace;
            if (runner.keeper || depth > line || depth < ball - 2) continue;
            int cover = 0;
            foreach (var mate in attackers)
                if (!mate.keeper && Depth(mate.hex) + mate.token.pace > depth + pace
                    && Mathf.Abs(mate.hex.coordinates.z - runner.hex.coordinates.z) <= pace + mate.token.pace) cover++;
            if (cover <= 1) free += Distance(runner.hex, where) <= HighRange ? 1f : .5f;
        }
        return freeRunners[where] = free;
    }

    private readonly Dictionary<HexCell, float> freeRunners = new();

    /// <summary>
    /// Asked of the team that has the ball: a player here is onside, a ground pass reaches him, and after one run each none of the opponents except
    /// the goalkeeper is in front of him. The number is the chance of that pass.
    /// </summary>
    public float Outlet(HexCell hex, int pace)
    {
        int Depth(HexCell at) => at.coordinates.x * direction;
        if (Distance(hex, ballHex) > GroundRange || Depth(hex) < Depth(ballHex) || Depth(hex) > 0 && IsOffside(hex)) return 0f;
        foreach (var opponent in defenders)
            if (!opponent.keeper && (Distance(opponent.hex, hex) <= 1 || Depth(opponent.hex) + opponent.token.pace > Depth(hex) + pace
                && Mathf.Abs(opponent.hex.coordinates.z - hex.coordinates.z) <= pace + opponent.token.pace)) return 0f;
        return PassChanceByTheRules(hex);
    }

    /// <summary>
    /// The same chance along the path that the game itself draws: an opponent on it blocks the pass, and one next to it rolls. The goalkeeper
    /// also reaches three hexes to each side in the own box. The mover and the receiver cover the hex they stand on.
    /// </summary>
    public float PassChanceByTheRules(HexCell target)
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
        public List<HexCell> halves;
        public HexCell end;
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
            float left = way.worth * GetsPast(way.halves, way.end, mover, to);
            if (left <= 0f) continue;
            left *= way.shoots ? mover < 0 ? 1f : LeftOfTheShot(i, mover, to) : 1f - TackleRisk(way.runner.token, way.end, 1f, 1f, mover, to);
            AddThreat(left);
        }
        return AllThreats();
    }

    /// <summary>
    /// What comes before any defender moves again: whoever has the ball runs and shoots at once. The defence answers that shot from where it
    /// stands on this board, and the goalkeeper gets a free hex first when the run brings the ball into the box. Zero without such a shot.
    /// </summary>
    public float RunAndShot()
    {
        System.Array.Clear(mostThreats, 0, WaysThatCount);
        if (!possession || holder == null || holder.keeper) return 0f;
        var grid = MatchManager.Instance.hexGrid;
        var answering = new List<TacticalBoard> { this };
        if (holder.hex.isInPenaltyBox != direction && defendingKeeper != null)
            foreach (var hex in HexGrid.GetHexesInRange(grid, defendingKeeper.hex, 1))
                if (hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && !Occupied(hex))
                    answering.Add(After(new Dictionary<PlayerToken, HexCell> { [defendingKeeper.token] = hex }));
        foreach (var hex in HexGrid.GetHexesInRange(grid, holder.hex, holder.token.pace))
        {
            if (hex == null || hex.isOutOfBounds || hex.isInPenaltyBox != direction || hex != holder.hex && Occupied(hex)) continue;
            float comes = GetsPast(HalfWays(holder.hex, hex), hex, -1, null), left = comes;
            foreach (var board in answering)
            {
                if (left <= mostThreats[WaysThatCount - 1]) break;
                if (hex != board.defendingKeeper?.hex) left = Mathf.Min(left, comes * board.ShotAfterAnswer(holder.token, hex, 1));
            }
            AddThreat(left);
        }
        return AllThreats();
    }

    /// <summary>The chance to come through a run to this hex. The runner picks the best of the equally short ways.</summary>
    private float GetsPast(List<HexCell> halves, HexCell end, int mover, HexCell to)
    {
        float best = 0f;
        foreach (var half in halves)
        {
            float past = 1f;
            for (int d = 0; d < defenders.Count; d++)
            {
                if (defenders[d].keeper) continue;
                var at = d == mover ? to : defenders[d].hex;
                if (at == end) return 0f;
                if (Distance(at, end) == 1 || Distance(at, half) == 1) past *= 1f - defenders[d].steal - .05f;
            }
            best = Mathf.Max(best, past);
        }
        return best;
    }

    private bool Occupied(HexCell hex) => attackers.Exists(piece => piece.hex == hex) || defenders.Exists(piece => piece.hex == hex);

    private void AddThreat(float left)
    {
        for (int place = 0; place < WaysThatCount; place++)
            if (left > mostThreats[place]) (left, mostThreats[place]) = (mostThreats[place], left);
    }

    private float AllThreats()
    {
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
                    ways.Add(new WayToGoal { runner = piece, halves = HalfWays(piece.hex, hex), end = hex, worth = arrives * worth * (left == 0 ? 1f : laterRun), shoots = left == 0 });
                    found++;
                    break;
                }
            }
            if (found == 0) continue;
            // The best shots of the first run have their own list. From outside the box they are at its edge, and better ones are a run further on.
            var firstRun = shots.FindAll(shot => Distance(piece.hex, shot.hex) <= pace);
            foreach (var (shot, worth) in firstRun.GetRange(0, Mathf.Min(shotsThatCount, firstRun.Count)))
                if (!ways.Exists(way => way.runner == piece && way.end == shot && way.shoots))
                    ways.Add(new WayToGoal { runner = piece, halves = HalfWays(piece.hex, shot), end = shot, worth = arrives * worth, shoots = true });
        }
        ways.Sort((x, y) => y.worth.CompareTo(x.worth));
        return ways;
    }

    /// <summary>The hexes in the middle of the shortest ways. There can be several, and the runner chooses.</summary>
    private static List<HexCell> HalfWays(HexCell from, HexCell to)
    {
        var halves = new List<HexCell> { to };
        int least = int.MaxValue, whole = Distance(from, to);
        foreach (var hex in HexGrid.GetHexesInRange(MatchManager.Instance.hexGrid, from, (whole + 1) / 2))
        {
            if (hex == null || hex.isOutOfBounds) continue;
            int off = Mathf.Abs(Distance(from, hex) + Distance(hex, to) - whole) * 10 + Mathf.Abs(Distance(from, hex) - Distance(hex, to));
            if (off < least) halves.Clear();
            if (off <= least) halves.Add(hex);
            least = Mathf.Min(least, off);
        }
        return halves;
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
