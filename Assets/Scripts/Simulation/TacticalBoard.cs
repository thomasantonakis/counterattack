using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The pitch as plain numbers, read once per choice. It answers one question quickly: how promising is this
/// position for the team in attack? Attackers move to raise that number and defenders move to lower it, so
/// every move is judged by what it does for the whole team.
/// </summary>
public sealed partial class TacticalBoard
{
    public const int GroundRange = 11, FirstTimeRange = 6, HighRange = 15;
    private const float BlockedWidth = .55f, StealWidth = 1.5f;

    /// <summary>How much a defender lowers a player's worth, by distance. The long tail draws defenders towards attackers.</summary>
    private static readonly float[] Pressure = { .3f, .28f, .17f, .1f, .06f, .035f, .02f, .01f };

    public sealed class Piece
    {
        public PlayerToken token;
        public HexCell hex;
        public bool attacks, keeper;
        public float px, pz;
        /// <summary>Chance to cut out a ball that passes next to this player.</summary>
        public float steal;
        public float worth;
        public bool offside;
        /// <summary>Lost a duel and is stunned: still in the way of a pass, but no threat to anyone.</summary>
        public bool beaten;
    }

    public readonly List<Piece> attackers = new(), defenders = new();
    public readonly ManagerTactics tactics;
    public readonly int direction;
    public bool possession { get; private set; }
    /// <summary>Who waits next to the ball to take a set piece.</summary>
    public Piece taker { get; private set; }
    public readonly HexCell ballHex;
    public Piece holder { get; private set; }
    public readonly Piece attackingKeeper, defendingKeeper;
    private readonly float ballX, ballZ, offsideLine;
    private int holderAt;
    // Per defender and attacker: what that defender leaves of the pass to, and of the room around, that attacker.
    private readonly float[,] laneLeft, roomLeft;
    private readonly float[] options;
    private int behindBall, goalSide;
    // What the defenders between the ball and the goal are worth together.
    private float guarded;

    public TacticalBoard(MatchManager match, ManagerTactics tactics)
        : this(tactics, Direction(match), match.ball.GetCurrentHex(), Read(match), match.attackHasPossession) { }

    private TacticalBoard(ManagerTactics tactics, int direction, HexCell ballHex, List<Piece> pieces, bool attackHasPossession)
    {
        this.tactics = tactics;
        this.direction = direction;
        this.ballHex = ballHex;
        (ballX, ballZ) = Plane(ballHex);
        foreach (var piece in pieces)
        {
            Put(piece, piece.hex);
            (piece.attacks ? attackers : defenders).Add(piece);
            if (piece.keeper && piece.attacks) attackingKeeper = piece;
            if (piece.keeper && !piece.attacks) defendingKeeper = piece;
            if (piece.attacks && piece.hex == ballHex) holder = piece;
        }
        possession = holder != null && attackHasPossession;
        holderAt = attackers.IndexOf(holder);

        ReadLine();
        offsideLine = LineAt(secondLast);

        laneLeft = new float[defenders.Count, attackers.Count];
        roomLeft = new float[defenders.Count, attackers.Count];
        options = new float[attackers.Count];
        for (int a = 0; a < attackers.Count; a++)
        {
            Judge(attackers[a]);
            for (int d = 0; d < defenders.Count; d++)
            {
                laneLeft[d, a] = Lane(defenders[d], defenders[d].px, defenders[d].pz, attackers[a].px, attackers[a].pz);
                roomLeft[d, a] = Room(defenders[d], attackers[a].hex);
            }
        }
        foreach (var piece in attackers) if (!piece.keeper && piece.px * direction < ballX * direction) behindBall++;
        foreach (var piece in defenders)
        {
            if (!piece.keeper && piece.px * direction > ballX * direction) goalSide++;
            guarded += Guards(piece, piece.px, piece.pz);
        }
    }

    private static int Direction(MatchManager match)
        => (match.teamInAttack == MatchManager.TeamInAttack.Home ? match.homeTeamDirection : match.awayTeamDirection)
            == MatchManager.TeamAttackingDirection.LeftToRight ? 1 : -1;

    private static List<Piece> Read(MatchManager match)
    {
        bool homeAttacks = match.teamInAttack == MatchManager.TeamInAttack.Home;
        var pieces = new List<Piece>();
        foreach (var token in match.playerTokenManager.allTokens)
        {
            if (token == null || !token.isPlaying || token.isSentOff || token.GetCurrentHex() == null) continue;
            pieces.Add(new Piece { token = token, hex = token.GetCurrentHex(), attacks = token.isHomeTeam == homeAttacks, keeper = token.IsGoalKeeper,
                steal = ExpectedStatsCalculator.CalculateRecoveryProbability(token.IsGoalKeeper ? token.saving : token.tackling) });
        }
        return pieces;
    }

    /// <summary>
    /// The board after a tackle from this hex. If it is won, the tackler has the ball and the other team attacks.
    /// If it is lost, the tackler is stunned and the attack goes on.
    /// </summary>
    public TacticalBoard AfterTackle(Piece tackler, HexCell from, bool won)
    {
        var pieces = new List<Piece>(attackers.Count + defenders.Count);
        void Copy(Piece piece)
        {
            bool tackles = piece == tackler;
            pieces.Add(new Piece { token = piece.token, hex = tackles ? from : piece.hex, attacks = piece.attacks != won, keeper = piece.keeper,
                beaten = tackles && !won, steal = tackles && !won ? 0f : piece.steal });
        }
        foreach (var piece in attackers) Copy(piece);
        foreach (var piece in defenders) Copy(piece);
        return new TacticalBoard(tactics, won ? -direction : direction, won ? from : ballHex, pieces, true);
    }

    /// <summary>The board once the player on the ball has taken a free step with it.</summary>
    public TacticalBoard AfterFreeStep(HexCell to)
    {
        var pieces = new List<Piece>(attackers.Count + defenders.Count);
        void Copy(Piece piece) => pieces.Add(new Piece { token = piece.token, hex = piece == holder ? to : piece.hex, attacks = piece.attacks,
            keeper = piece.keeper, beaten = piece.beaten, steal = piece.steal });
        foreach (var piece in attackers) Copy(piece);
        foreach (var piece in defenders) Copy(piece);
        return new TacticalBoard(tactics, direction, to, pieces, true);
    }

    /// <summary>The value of this position once the winner of a duel has taken the free step around the loser.</summary>
    public float ValueAfterFreeStep(HexCell loser, HexGrid grid)
    {
        float best = Value(null, null);
        foreach (var hex in loser.GetNeighbors(grid))
        {
            if (hex == null || hex.isOutOfBounds || hex.isInGoal != 0) continue;
            bool taken = false;
            foreach (var piece in attackers) taken |= piece.hex == hex;
            foreach (var piece in defenders) taken |= piece.hex == hex;
            if (!taken) best = Mathf.Max(best, Value(holder, hex));
        }
        return best;
    }

    /// <summary>Hex centres on a plane where neighbours are one apart.</summary>
    public static (float x, float z) Plane(HexCell hex)
        => (hex.coordinates.x * .8660254f, hex.coordinates.z + (hex.coordinates.x & 1) * .5f);

    public static int Distance(HexCell a, HexCell b) => HexGridUtils.GetHexStepDistance(a.coordinates, b.coordinates);

    private void Put(Piece piece, HexCell hex)
    {
        piece.hex = hex;
        (piece.px, piece.pz) = Plane(hex);
    }

    private void Judge(Piece attacker)
    {
        attacker.worth = Worth(attacker.token, attacker.hex);
        attacker.offside = attacker.hex != ballHex && IsBeyond(attacker.px, offsideLine);
    }

    /// <summary>How much the ball is worth at this hex: progress plus the chance of scoring from there.</summary>
    public float Worth(PlayerToken player, HexCell hex)
    {
        int distance = HexGridUtils.GetHexStepDistance(hex.coordinates, new Vector3Int(19 * direction, 0, 0));
        // Rising all the way, so that every step forward counts, and faster close to goal.
        float near = Mathf.Clamp01(1f - distance / 40f);
        float worth = .02f + tactics[Tactic.Progress] * (.08f * near + .1f * near * near * near);
        return worth + tactics[Tactic.ShotThreat] * .5f * OpenShot(player, hex);
    }

    /// <summary>Scoring chance against the goalkeeper alone. Defenders in the way are counted where it matters.</summary>
    public float OpenShot(PlayerToken shooter, HexCell hex, int handicap = 0)
    {
        if (!hex.CanShootFrom || hex.coordinates.x * direction <= 0 || shooter.IsGoalKeeper) return 0f;
        int penalty = Mathf.Min(3, handicap + (hex.isInPenaltyBox == 0 ? 1 : 0) + (hex.isDifficultShotPosition ? 1 : 0));
        return ShotAgainstTheKeeper(shooter, penalty);
    }

    private float ShotAgainstTheKeeper(PlayerToken shooter, int penalty)
    {
        int saving = defendingKeeper?.token.saving ?? 0;
        int key = Mathf.Clamp(shooter.shooting, 0, 15) * 100 + Mathf.Clamp(saving, 0, 15) * 4 + penalty;
        if (Shots.TryGetValue(key, out float chance)) return chance;
        return Shots[key] = ExpectedStatsCalculator.CalculateShotGoalProbability(shooter, penalty, null,
            defendingKeeper?.token);
    }

    private static readonly Dictionary<int, float> Shots = new();

    /// <summary>What a defender standing at this point leaves of a ground pass from the ball. Zero means blocked.</summary>
    private float Lane(Piece defender, float x, float z, float toX, float toZ)
        => Lane(defender.steal, x, z, ballX, ballZ, toX, toZ);

    private static float Lane(float steal, float x, float z, float fromX, float fromZ, float toX, float toZ)
    {
        float dx = toX - fromX, dz = toZ - fromZ, length = dx * dx + dz * dz;
        if (length < .01f) return 1f;
        float along = ((x - fromX) * dx + (z - fromZ) * dz) / length;
        along = along < 0f ? 0f : along > 1f ? 1f : along;
        float awayX = x - fromX - along * dx, awayZ = z - fromZ - along * dz;
        float away = awayX * awayX + awayZ * awayZ;
        return away <= BlockedWidth * BlockedWidth ? 0f : away <= StealWidth * StealWidth ? 1f - steal : 1f;
    }

    private float Room(Piece defender, HexCell attacker) => defender.beaten ? 1f : Room(defender.hex, attacker);

    private float Room(HexCell defender, HexCell attacker)
    {
        int distance = Distance(defender, attacker);
        return distance >= Pressure.Length ? 1f : 1f - Mathf.Min(.9f, tactics[Tactic.Openness] * Pressure[distance]);
    }

    /// <summary>
    /// Before a set piece the ball lies there and nobody may go for it. For everybody else its taker already has it: the
    /// others are who it can go to, and the defence holds its line.
    /// </summary>
    public void WaitsToTakeIt(Piece piece)
    {
        if (piece == null) return;
        taker = holder = piece;
        holderAt = attackers.IndexOf(piece);
        possession = true;
    }

    /// <summary>Whether an attacker on this hex would stand offside for a pass from the ball.</summary>
    public bool IsOffside(HexCell hex) => hex != ballHex && IsBeyond(Plane(hex).x, offsideLine);

    /// <summary>What the two best ground passes from this hex are worth: a player who is shut in has none.</summary>
    public float Openings(HexCell from)
    {
        var (fromX, fromZ) = Plane(from);
        float first = 0f, second = 0f;
        foreach (var mate in attackers)
        {
            if (mate.keeper || mate.offside || mate == holder || Distance(from, mate.hex) > GroundRange) continue;
            float worth = mate.worth * RoomAround(mate.hex);
            foreach (var defender in defenders) worth *= Lane(defender.steal, defender.px, defender.pz, fromX, fromZ, mate.px, mate.pz);
            if (worth > first) { second = first; first = worth; }
            else if (worth > second) second = worth;
        }
        return first + .5f * second;
    }

    /// <summary>Chance that a ground pass from the ball gets through to this hex.</summary>
    public float PassChance(HexCell target)
    {
        if (tactics.generation >= ManagerTactics.TedLasso) return PassChanceByTheRules(target);
        var (x, z) = Plane(target);
        float left = 1f;
        foreach (var defender in defenders) left *= Lane(defender, defender.px, defender.pz, x, z);
        return left;
    }

    /// <summary>Where a pass to this hex is most likely cut out: at the opponent who leaves the least of it.</summary>
    public HexCell CutOutAt(HexCell target)
    {
        var (x, z) = Plane(target);
        float least = 1f;
        var at = target;
        foreach (var defender in defenders)
        {
            float left = Lane(defender, defender.px, defender.pz, x, z);
            if (left < least) (least, at) = (left, defender.hex);
        }
        return at;
    }

    public float RoomAround(HexCell target)
    {
        float left = 1f;
        foreach (var defender in defenders) left *= Room(defender.hex, target);
        return left;
    }

    /// <summary>Lowers a shot's worth by the players standing in its way.</summary>
    public float ShotLane(HexCell from)
    {
        var (x, z) = Plane(from);
        float goalX = 18.5f * .8660254f * direction, left = 1f;
        foreach (var defender in defenders)
            if (!defender.keeper) left *= Mathf.Max(.55f, Lane(.2f, defender.px, defender.pz, x, z, goalX, 0f));
        return left;
    }

    /// <summary>The whole position for the attacking team, if one player stood somewhere else.</summary>
    public float Value(Piece moved, HexCell to)
    {
        int movedAttacker = -1, movedDefender = -1;
        if (moved != null)
        {
            if (moved.attacks) movedAttacker = attackers.IndexOf(moved);
            else movedDefender = defenders.IndexOf(moved);
        }
        return Value(movedAttacker, movedDefender, to);
    }

    private float Value(int movedAttacker, int movedDefender, HexCell to)
    {
        float toX = 0f, toZ = 0f;
        if (to != null) (toX, toZ) = Plane(to);
        ReadOnside(movedAttacker, movedDefender, toX);
        float first = 0f, second = 0f, third = 0f, every = 0f, held = 0f;
        for (int a = 0; a < attackers.Count; a++)
        {
            var attacker = attackers[a];
            if (attacker.keeper) continue;
            bool isHolder = attacker == holder;
            float worth = attacker.worth, ax = attacker.px, az = attacker.pz;
            var hex = attacker.hex;
            if (a == movedAttacker)
            {
                hex = to; ax = toX; az = toZ;
                worth = Worth(attacker.token, to);
            }
            if (onside[a] <= 0f) continue;
            int distance = isHolder ? 0 : Distance(ballHex, hex);
            if (distance > HighRange) continue;
            float lane = 1f, room = 1f;
            for (int d = 0; d < defenders.Count; d++)
            {
                if (d == movedDefender)
                {
                    if (!isHolder) lane *= Lane(defenders[d], toX, toZ, ax, az);
                    room *= Room(to, hex);
                }
                else if (a == movedAttacker)
                {
                    if (!isHolder) lane *= Lane(defenders[d], defenders[d].px, defenders[d].pz, ax, az);
                    room *= Room(defenders[d], hex);
                }
                else
                {
                    if (!isHolder) lane *= laneLeft[d, a];
                    room *= roomLeft[d, a];
                }
            }
            if (isHolder) { held = worth * room; continue; }
            // A blocked or distant player can still be reached through the air, at a price.
            float reach = Mathf.Max(distance <= nextPass ? lane : 0f, .3f);
            float option = worth * room * reach * onside[a];
            every += option;
            if (option > first) { third = second; second = first; first = option; }
            else if (option > second) { third = second; second = option; }
            else if (option > third) third = option;
        }
        int behind = behindBall, covering = goalSide;
        // From 64 matches: with the ball at column 4 to 12 and nobody behind it, half of the movement phases ended in a shot, and
        // with one or more behind it a fifth. So the first one counts most. In midfield it made no difference.
        const float allGuards = .11f;
        float nearTheBox = Mathf.InverseLerp(1f, 5f, ballX * direction / .8660254f);
        if (movedAttacker >= 0 && attackers[movedAttacker] != holder)
            behind += Side(toX, -1) - Side(attackers[movedAttacker].px, -1);
        if (movedDefender >= 0 && !defenders[movedDefender].keeper)
            covering += Side(toX, 1) - Side(defenders[movedDefender].px, 1);
        float guards = guarded;
        if (movedDefender >= 0) guards += Guards(defenders[movedDefender], toX, toZ) - Guards(defenders[movedDefender], defenders[movedDefender].px, defenders[movedDefender].pz);
        return held * 1.2f + first + tactics[Tactic.Support] * (.4f * second + .2f * third + .1f * every)
            + tactics[Tactic.RestDefence] * .004f * Mathf.Min(4, behind)
            - tactics[Tactic.GoalSide] * (.006f * Mathf.Min(7, covering) + allGuards * nearTheBox * (1f - Mathf.Exp(-guards)))
            + tactics[Tactic.Planning] * Beyond(holderAt, movedAttacker, movedDefender, to)
            + tactics[Tactic.BoxRuns] * Runs(movedAttacker, movedDefender, to, toX, toZ);
    }

    /// <summary>
    /// How much this defender is in the way of a run at the goal: 1 between the ball and the goal, less to the side of that way,
    /// and nothing level with the ball or behind it. Each one counts, because the best single way past them only gets worse once
    /// all of them are closed, and then no first step would look useful.
    /// </summary>
    private float Guards(Piece defender, float x, float z)
    {
        const float clearlyBehind = 1.5f, inTheWay = 1.5f, tooFar = 6f;
        if (defender.keeper || defender.beaten) return 0f;
        float ahead = Mathf.Clamp01((x - ballX) * direction / clearlyBehind);
        if (ahead <= 0f) return 0f;
        float dx = 18.5f * .8660254f * direction - ballX, dz = -ballZ;
        float along = Mathf.Clamp01(((x - ballX) * dx + (z - ballZ) * dz) / Mathf.Max(.01f, dx * dx + dz * dz));
        float ax = x - ballX - along * dx, az = z - ballZ - along * dz;
        return ahead * (1f - Mathf.InverseLerp(inTheWay, tooFar, Mathf.Sqrt(ax * ax + az * az)));
    }

    // ---- The team as a whole ----

    /// <summary>
    /// What standing there costs the mover's own team: far from the player's place in the formation, or on top of a
    /// team-mate. The value of a position only looks at the ball, so without this everybody runs to the same good hex.
    /// </summary>
    public float ShapeCost(Piece piece, HexCell hex)
    {
        if (piece.keeper || piece == holder) return 0f;
        var (x, z) = Plane(hex);
        float cost = 0f;
        if (SlotOf(piece) is { } slot)
        {
            if (piece.attacks && possession)
            {
                // Nobody can be played to offside, and the defence does not follow. So the place ends at the line.
                const float eachBeyond = .012f;
                if (slot.x * direction > offsideLine) slot.x = offsideLine * direction;
                if (IsBeyond(x, offsideLine)) cost += eachBeyond * Mathf.Min(4f, (x * direction - offsideLine) / .8660254f);
            }
            const float free = 2.5f, steep = .0005f, far = 6f;
            float away = Mathf.Max(0f, Mathf.Sqrt((x - slot.x) * (x - slot.x) + (z - slot.y) * (z - slot.y)) - free);
            cost += tactics[Tactic.Shape] * steep * (away <= far ? away * away : far * (2f * away - far));
            if (!piece.attacks && possession && Number(piece) is >= 2 and <= 5)
            {
                // Holding the line is a duty of each of the four. One of them who stays behind plays everybody onside, so
                // stepping up alone never looks worth it. It ends when the ball comes close to the line.
                const float loose = .5f, eachColumn = .015f;
                float held = Mathf.Clamp01((ballX * -direction / .8660254f - HeldLine - 1f) / 2.5f);
                cost += tactics[Tactic.HoldLine] * held * eachColumn * Mathf.Max(0f, (x - slot.x) * direction / .8660254f - loose);
                // The line may stand higher than planned. It is still only as high as the last of the four, so they end level.
                float deepest = float.MinValue;
                foreach (var other in defenders)
                    if (other != piece && Number(other) is >= 2 and <= 5) deepest = Mathf.Max(deepest, other.px * direction);
                if (deepest > float.MinValue)
                    cost += tactics[Tactic.HoldLine] * held * eachColumn * Mathf.Clamp((x * direction - deepest) / .8660254f - .1f, 0f, 2f);
            }
        }
        int apart = piece.attacks ? 4 : 3, toBall = Distance(hex, ballHex);
        float each = piece.attacks ? .006f : .003f;
        foreach (var other in piece.attacks ? attackers : defenders)
        {
            if (other == piece || other.keeper) continue;
            int distance = Distance(other.hex, hex);
            // Two defenders may close in on the ball together.
            if (distance >= apart || !piece.attacks && toBall <= 2 && Distance(other.hex, ballHex) <= 2) continue;
            cost += tactics[Tactic.Spacing] * each * (apart - distance);
        }
        return cost;
    }

    /// <summary>
    /// A player's place on the plane, from the shirt number of the game's 4-4-2. The lines follow the ball up and down
    /// the pitch and lean towards its side. The team spreads out with the ball and closes up without it.
    /// </summary>
    public Vector2? SlotOf(Piece piece)
    {
        int number = Number(piece);
        if (number < 2) return null;
        int forward = piece.attacks ? direction : -direction;
        float ball = ballHex.coordinates.x * forward, ballSide = ballHex.coordinates.z * forward;
        float side = number switch { 2 => -8f, 3 => 8f, 4 => 3f, 5 => -3f, 6 => -3f, 7 => -9f, 8 => 3f, 9 => 3f, 10 => -3f, _ => 9f };
        // A high line leaves room for a ball over the top, and nobody gets back in front of the forward in time.
        float depth, deeper = 9.5f * tactics[Tactic.LineDepth];
        if (piece.attacks)
        {
            depth = number switch
            {
                // Behind the ball the goalkeeper is the way out. A full back stays up, so that somebody has to follow.
                2 or 3 => Mathf.Clamp(ball - 6f, -7f, 5f),
                4 or 5 => Mathf.Clamp(ball - 9f, -13f, Mathf.Max(-13f, 6f - deeper)),
                6 or 8 => Mathf.Clamp(ball - 2f, -7f, 10f),
                7 or 11 => Mathf.Clamp(ball + 3f, -4f, 13f),
                _ => Mathf.Clamp(ball + 7f, 0f, 14f)
            };
            side += .2f * ballSide;
        }
        else
        {
            depth = number switch
            {
                2 or 3 or 4 or 5 => Mathf.Lerp(Mathf.Clamp(ball - 6f, -15f, Mathf.Max(-15f, -deeper)), Mathf.Clamp(ball - 2.5f, -15f, HeldLine),
                    Mathf.Clamp01(tactics[Tactic.HoldLine])),
                6 or 8 => Mathf.Clamp(ball - 1f, -12f, 3f),
                7 or 11 => Mathf.Clamp(ball + 1f, -10f, 5f),
                _ => Mathf.Clamp(ball + 5f, -5f, 9f)
            };
            side = .75f * side + .3f * ballSide;
        }
        return new Vector2(depth * forward * .8660254f, Mathf.Clamp(side, -11f, 11f) * forward);
    }

    /// <summary>
    /// How high the back four holds the offside line: so far in front of the box that the opponents' main shooter does not
    /// get there in one run, even from the line itself.
    /// </summary>
    private float HeldLine
    {
        get
        {
            if (heldLine < 0f) return heldLine;
            PlayerToken main = null;
            foreach (var piece in attackers)
                if (!piece.keeper && (main == null || piece.token.shooting > main.shooting
                    || piece.token.shooting == main.shooting && piece.token.pace > main.pace)) main = piece.token;
            return heldLine = -(12f - ((main == null ? 5 : main.pace) + 1f));
        }
    }
    private float heldLine;

    /// <summary>A substitute takes over the place of a player who left.</summary>
    public int Number(Piece piece)
    {
        int number = piece.token.jerseyNumber;
        if (number <= 11) return number;
        int before = 0, taken = 0;
        foreach (var other in piece.attacks ? attackers : defenders)
        {
            if (other.keeper) continue;
            int shirt = other.token.jerseyNumber;
            if (shirt <= 11) taken |= 1 << shirt;
            else if (shirt < number) before++;
        }
        for (int place = 2; place <= 11; place++)
            if ((taken & 1 << place) == 0 && before-- == 0) return place;
        return 0;
    }

    private int Side(float x, int ahead) => (x - ballX) * direction * ahead > 0f ? 1 : 0;

    /// <summary>Chance that these opponents steal the ball from a player who dribbles onto this hex.</summary>
    public float DribbleDanger(HexCell to)
    {
        float safe = 1f;
        foreach (var defender in defenders)
            if (defender.keeper && DiveWins(defender, to) is var dive && dive > 0f) safe *= 1f - dive;
            else if (Distance(defender.hex, to) == 1) safe *= 1f - defender.steal - .05f;
        return 1f - safe;
    }

    /// <summary>
    /// Chance that a player who has the ball on this hex loses it before the own team acts again: the two best tacklers
    /// who can run up to it each get their duel.
    /// </summary>
    public float TackleRisk(PlayerToken player, HexCell hex) => TackleRisk(player, hex, 1f, 1f, -1, null);

    /// <summary>The same without the defenders who are out of it for now.</summary>
    public float TackleRisk(PlayerToken player, HexCell hex, System.Predicate<PlayerToken> outOfIt) => TackleRisk(player, hex, 1f, 1f, -1, null, outOfIt);

    private float TackleRisk(PlayerToken player, HexCell hex, float close, float further, int movedDefender, HexCell to, System.Predicate<PlayerToken> outOfIt = null)
    {
        const int near = 2;
        float first = 0f, second = 0f;
        for (int d = 0; d < defenders.Count; d++)
        {
            var defender = defenders[d];
            if (defender.beaten || defender.keeper || outOfIt != null && outOfIt(defender.token)) continue;
            int distance = Distance(d == movedDefender ? to : defender.hex, hex);
            if (distance - 1 > defender.token.pace) continue;
            float wins = DuelLost(player, defender.token) * (distance <= near ? close : further);
            if (wins > first) { second = first; first = wins; }
            else if (wins > second) second = wins;
        }
        return 1f - (1f - first) * (1f - second);
    }

    /// <summary>
    /// How often the ball is really lost to those tackles. In 112 matches the duels were right in the own half, where everybody in
    /// reach goes for the ball. In the opposing half the defence holds its places and the player on the ball has somewhere to run:
    /// there a tackler within two hexes took the ball four to seven times in ten of what the duel says, depending on who had it,
    /// and one further away a quarter as often. A person tackles more than these teams did, so the close one is not taken lightly.
    /// </summary>
    public float Tackled(PlayerToken player, HexCell hex) => Tackled(player, hex, -1, null);

    /// <summary>The same for a player who has run as far as possible: then a tackler who can still get there counts as a close one.</summary>
    public float TackledWhereTheyStand(PlayerToken player, HexCell hex, System.Predicate<PlayerToken> outOfIt = null)
    {
        float duels = Mathf.Lerp(1f, .6f, Mathf.InverseLerp(-3f, 4f, hex.coordinates.x * direction));
        return TackleRisk(player, hex, duels, duels, -1, null, outOfIt);
    }

    private float Tackled(PlayerToken player, HexCell hex, int movedDefender, HexCell to)
    {
        float opposing = Mathf.InverseLerp(-3f, 4f, hex.coordinates.x * direction);
        return TackleRisk(player, hex, Mathf.Lerp(1f, .6f, opposing), Mathf.Lerp(1f, .25f, opposing), movedDefender, to);
    }

    public static float DuelLost(PlayerToken player, PlayerToken tackler)
    {
        int key = player.dribbling * 100 + tackler.tackling;
        if (Duels.TryGetValue(key, out float lost)) return lost;
        var duel = ExpectedStatsCalculator.CalculateGroundDuelExpectationWithDefenderSkill(player, tackler, tackler.tackling);
        return Duels[key] = duel.defenderWinProbability + .5f * duel.tieProbability;
    }

    private static readonly Dictionary<int, float> Duels = new();

    // ---- Snapshots ----

    /// <summary>
    /// Scoring chance of a snapshot from this hex, which costs one point of shooting and is only offered in the box.
    /// </summary>
    public float Snapshot(PlayerToken shooter, HexCell hex)
    {
        float chance = hex.isInPenaltyBox == 0 ? 0f : ShotAfterAnswer(shooter, hex, 1);
        return chance <= 0f ? 0f : chance + CornerHope;
    }

    /// <summary>
    /// What a shot is worth beyond the goal itself: a goalkeeper with poor handling spills most saves, and then a corner is
    /// likely. That only helps a team with good headers. A held save needs a roll below the handling.
    /// </summary>
    public float CornerHope
    {
        get
        {
            if (cornerHope >= 0f) return cornerHope;
            const float saved = .75f, spillToCorner = .66f, perHeader = .025f;
            return cornerHope = defendingKeeper == null ? 0f
                : saved * Spills * spillToCorner * perHeader * Mathf.Min(4, GoodHeaders);
        }
    }

    /// <summary>Three good headers against poor hands: every snapshot is welcome.</summary>
    public bool CornersAreWelcome => defendingKeeper != null && defendingKeeper.token.handling <= 3 && GoodHeaders >= 3;

    private float Spills => 1f - Mathf.Clamp01((defendingKeeper.token.handling - 1) / 6f);

    private int GoodHeaders
    {
        get
        {
            int good = 0;
            foreach (var piece in attackers) if (!piece.keeper && piece.token.heading >= 5) good++;
            return good;
        }
    }

    private float cornerHope = -1f;

    /// <summary>
    /// Scoring chance once the defence has answered: one defender or the goalkeeper may move two hexes into the way, and
    /// only then does the shooter pick the target. These are the rules of <see cref="ShotManager"/>, without its lists.
    /// </summary>
    public float ShotAfterAnswer(PlayerToken shooter, HexCell hex, int handicap)
    {
        float open = OpenShot(shooter, hex, handicap);
        if (open <= 0f) return 0f;
        if (hex.ShootingPaths == null || hex.ShootingPaths.Count == 0) return open * ShotLane(hex);
        if (answered.TryGetValue((shooter, hex, handicap), out float least)) return least;
        ReadShot(shooter, hex, handicap);
        least = BestTarget(-1, null);
        for (int d = 0; d < defenders.Count; d++)
        {
            if (IsStunned(defenders[d]) || !defenders[d].keeper && !CanReachALine(defenders[d].hex)) continue;
            foreach (var to in Answers(defenders[d]))
                if (to != hex) least = Mathf.Min(least, BestTarget(d, to, least));
        }
        return answered[(shooter, hex, handicap)] = least;
    }

    /// <summary>What a snapshot from the ball is worth after this defender's move.</summary>
    public float SnapshotAfter(PlayerToken shooter, Piece defender, HexCell to)
    {
        if (ballHex.ShootingPaths == null) return 0f;
        ReadShot(shooter, ballHex, 1);
        return BestTarget(defenders.IndexOf(defender), to);
    }

    private readonly Dictionary<(PlayerToken, HexCell, int), float> answered = new();
    private readonly Dictionary<Piece, List<HexCell>> answers = new();
    // The shot being judged: its lines, and what every defender leaves of each of them.
    private readonly List<List<HexCell>> lines = new();
    private readonly List<float[]> lineLeft = new();
    private readonly HashSet<HexCell> ownHexes = new();
    private PlayerToken shotBy;
    private int shotPenalty;

    private void ReadShot(PlayerToken shooter, HexCell from, int handicap)
    {
        shotBy = shooter;
        shotsRead++;
        shotPenalty = SnapshotPenalty(from, handicap);
        ownHexes.Clear();
        ownHexes.Add(from);
        foreach (var piece in attackers) if (piece.token != shooter) ownHexes.Add(piece.hex);
        lines.Clear();
        lineLeft.Clear();
        foreach (var line in from.ShootingPaths)
        {
            if (line.Key == null || line.Value == null || line.Key.isInGoal != direction) continue;
            lines.Add(line.Value);
            var left = new float[defenders.Count];
            for (int d = 0; d < left.Length; d++) left[d] = LineLeft(defenders[d], defenders[d].hex, line.Value, false);
            lineLeft.Add(left);
        }
    }

    private static int SnapshotPenalty(HexCell from, int handicap)
        => Mathf.Min(2, handicap + (from.isInPenaltyBox == 0 ? 1 : 0) + (from.isDifficultShotPosition ? 1 : 0));

    /// <summary>The best target if this defender stood there. Stops as soon as the answer is no better than a known one.</summary>
    private float BestTarget(int moved, HexCell to, float enough = float.MaxValue)
    {
        float best = 0f;
        for (int i = 0; i < lines.Count; i++)
        {
            float chance = defendingKeeper == null ? Goal(-1, 0) : 1f;
            for (int d = 0; d < defenders.Count; d++) if (d != moved) chance *= lineLeft[i][d];
            if (chance <= best) continue;
            if (moved >= 0) chance *= LineLeft(defenders[moved], to, lines[i], true);
            if (chance > best) best = chance;
            if (best >= enough) return best;
        }
        return best;
    }

    /// <summary>What an outfield player leaves of a shot along this line. For the goalkeeper: the chance to score.</summary>
    private float LineLeft(Piece defender, HexCell at, List<HexCell> line, bool moved)
    {
        if (!defender.keeper) return 1f - Block(defender.token.tackling, Contact(at, line));
        int wall = int.MaxValue;
        foreach (var hex in line)
            if (hex != null && !hex.isOutOfBounds && hex.isInPenaltyBox == direction && hex.coordinates.x == at.coordinates.x)
                wall = Mathf.Min(wall, Mathf.Abs(hex.coordinates.z - at.coordinates.z));
        int saving = defender.token.saving;
        if (wall <= 3) return Goal(saving, moved ? Mathf.Min(0, 1 - wall) : wall == 3 ? -1 : 0);
        // Beside the line the goalkeeper blocks like the others, and has no hands outside the box.
        bool hands = at.isInPenaltyBox == direction;
        return Goal(-1, 0) * (1f - (Contact(at, line) == 0 ? 0f : Block(hands ? saving : 0, hands ? 6 : 7)));
    }

    /// <summary>The roll that blocks a shot along this line: 5 on it, 6 next to it, 0 if it is out of reach.</summary>
    private int Contact(HexCell at, List<HexCell> line)
    {
        bool near = false;
        foreach (var hex in line)
        {
            if (hex == null) continue;
            if (hex == at) return 5;
            near = near || Distance(hex, at) == 1 && !ownHexes.Contains(hex);
        }
        return near ? 6 : 0;
    }

    /// <summary>Who lost a tackle still stands in the way, but may not move to answer a snapshot.</summary>
    private static bool IsStunned(Piece defender)
    {
        if (defender.beaten) return true;
        var movement = MatchManager.Instance.movementPhaseManager;
        return movement != null && (movement.stunnedTokens.Contains(defender.token) || movement.stunnedforNext.Contains(defender.token));
    }

    private bool CanReachALine(HexCell from)
    {
        foreach (var line in lines)
            foreach (var hex in line)
                if (hex != null && Distance(from, hex) <= ShotManager.SnapshotDefenderMovementRange + 1) return true;
        return false;
    }

    private List<HexCell> Answers(Piece defender)
    {
        if (answers.TryGetValue(defender, out var known)) return known;
        var free = HexGridUtils.GetReachableHexes(MatchManager.Instance.hexGrid, defender.hex, ShotManager.SnapshotDefenderMovementRange).reachableHexes;
        free.RemoveAll(hex => hex == null || hex.isOutOfBounds || hex.isAttackOccupied || hex.isDefenseOccupied);
        return answers[defender] = free;
    }

    private float Block(int tackling, int roll)
    {
        if (roll == 0) return 0f;
        int key = tackling * 10 + roll;
        // The calculator asks for a player, but only reads the tackling that is passed along.
        return Blocks.TryGetValue(key, out float chance) ? chance
            : Blocks[key] = ExpectedStatsCalculator.CalculateShotBlockProbability(defenders[0].token, roll, tackling);
    }

    /// <summary>Chance that this shot beats a goalkeeper with this saving, or goes in past nobody when it is negative.</summary>
    private float Goal(int saving, int savingPenalty)
    {
        int key = ((shotBy.shooting * 4 + shotPenalty) * 32 + saving + 1) * 4 - savingPenalty;
        if (Goals.TryGetValue(key, out float chance)) return chance;
        return Goals[key] = ExpectedStatsCalculator.CalculateShotGoalProbability(shotBy, shotPenalty, null,
            saving < 0 ? null : defendingKeeper.token, savingPenalty);
    }

    private static readonly Dictionary<int, float> Blocks = new(), Goals = new();

    /// <summary>
    /// The best snapshot a dribbler can still run to from this hex, over every hex within the pace left. Each step next to
    /// a defender can lose the ball, so a good place behind two defenders counts for less.
    /// </summary>
    public float SnapshotInRun(PlayerToken player, HexCell from, int pace, HexGrid grid)
    {
        safest.Clear();
        edge.Clear();
        safest[from] = 1f;
        edge.Add((from, 1f));
        for (int step = 0; step < pace && edge.Count > 0; step++)
        {
            nextEdge.Clear();
            foreach (var (hex, soFar) in edge)
                foreach (var next in hex.GetNeighbors(grid))
                {
                    if (next.isOutOfBounds || next.isInGoal != 0 || next.isAttackOccupied || next.isDefenseOccupied) continue;
                    if (!dangers.TryGetValue(next, out float danger)) danger = dangers[next] = DribbleDanger(next);
                    float safe = soFar * (1f - danger);
                    if (safest.TryGetValue(next, out float known) && known >= safe) continue;
                    safest[next] = safe;
                    nextEdge.Add((next, safe));
                }
            (edge, nextEdge) = (nextEdge, edge);
        }
        // No shot is worth more than one past nobody, so the search ends once that is not enough either. The chance against
        // the goalkeeper is no such limit: from beside the goal the ball may not come near the goalkeeper at all.
        places.Clear();
        foreach (var place in safest)
        {
            if (place.Key.isInPenaltyBox == 0 || OpenShot(player, place.Key, 1) <= 0f) continue;
            shotBy = player;
            shotPenalty = SnapshotPenalty(place.Key, 1);
            float open = Goal(-1, 0);
            if (open > 0f) places.Add(((open + CornerHope) * place.Value, place.Value, place.Key));
        }
        places.Sort((a, b) => b.most.CompareTo(a.most));
        float best = 0f;
        foreach (var (most, safe, hex) in places)
        {
            if (most <= best) break;
            best = Mathf.Max(best, safe * Snapshot(player, hex));
        }
        return best;
    }

    private readonly Dictionary<HexCell, float> safest = new(), dangers = new();
    private readonly List<(float most, float safe, HexCell hex)> places = new();
    private List<(HexCell hex, float safe)> edge = new(), nextEdge = new();

    public Piece Find(PlayerToken token)
    {
        foreach (var piece in attackers) if (piece.token == token) return piece;
        foreach (var piece in defenders) if (piece.token == token) return piece;
        return null;
    }
}
