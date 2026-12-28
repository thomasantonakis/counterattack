using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The two things a defensive line has to know: who it leaves offside, and which free places in the penalty box an onside
/// opponent can run to for a snapshot when the ball is played there.
/// </summary>
public sealed partial class TacticalBoard
{
    // ---- The offside line ----

    // The three defenders closest to their own goal, the goalkeeper included, as depths in the direction of the attack.
    private float last = float.MinValue, secondLast = float.MinValue, thirdLast = float.MinValue;
    private int lastAt = -1, secondLastAt = -1;
    // Per attacker: 1 if the ball can be played to this player in the position being judged, 0 if offside.
    private float[] onside;

    private void ReadLine()
    {
        for (int d = 0; d < defenders.Count; d++)
        {
            float depth = defenders[d].px * direction;
            if (depth > last) { thirdLast = secondLast; secondLast = last; secondLastAt = lastAt; last = depth; lastAt = d; }
            else if (depth > secondLast) { thirdLast = secondLast; secondLast = depth; secondLastAt = d; }
            else if (depth > thirdLast) thirdLast = depth;
        }
    }

    private float LineAt(float depth) => Mathf.Max(0f, Mathf.Max(ballX * direction, depth));

    /// <summary>The offside line if this defender stood at this depth.</summary>
    private float LineAfter(int defender, float depth)
    {
        float deepest = defender == lastAt ? secondLast : last;
        float next = defender == lastAt || defender == secondLastAt ? thirdLast : secondLast;
        return LineAt(depth >= deepest ? deepest : Mathf.Max(next, depth));
    }

    private bool IsBeyond(float x, float line) => x * direction > line + .1f;

    /// <summary>A step up can leave a forward offside, and a player who stays behind keeps everybody onside.</summary>
    private void ReadOnside(int movedAttacker, int movedDefender, float toX)
    {
        onside ??= new float[attackers.Count];
        float line = movedDefender < 0 ? offsideLine : LineAfter(movedDefender, toX * direction);
        float trap = Mathf.Clamp01(tactics[Tactic.OffsideTrap]);
        for (int a = 0; a < attackers.Count; a++)
        {
            if (a == holderAt) { onside[a] = 1f; continue; }
            if (a == movedAttacker) { onside[a] = IsBeyond(toX, offsideLine) ? 0f : 1f; continue; }
            onside[a] = attackers[a].offside ? 0f : 1f;
            if (movedDefender < 0) continue;
            bool beyond = attackers[a].hex != ballHex && IsBeyond(attackers[a].px, line);
            onside[a] = Mathf.Lerp(onside[a], beyond ? 0f : 1f, trap);
        }
    }

    // ---- Runs into the box ----

    /// <summary>A long ball has to be accurate, and then the forward still has to win the race to it.</summary>
    private const float RaceWon = .6f;
    /// <summary>A long ball may not be played close to a team-mate, so the forward often needs a little more than one run.</summary>
    private const int BeyondOneRun = 2;
    private float longBall;
    private int keeperAt;
    /// <summary>A player on the ball can go round a defender who stands in the way, past the tackle.</summary>
    private const float GoneRound = .5f;

    private List<HexCell> spots;
    private float[] spotX, spotZ;
    private bool[] onTheGround, claimed;
    private int[,] away;
    // Per spot and attacker: the snapshot this player would have there.
    private float[,] shotAt;
    // Per spot: what all defenders leave of the way there and of the shot, and the same without one of them.
    private float[] wayLeft, coverLeft;
    private float[,] wayWithout, coverWithout;

    private static HexGrid boxesOf;
    private static readonly List<HexCell>[] Boxes = { new(), new() };

    private static List<HexCell> Box(int direction)
    {
        var grid = MatchManager.Instance.hexGrid;
        if (boxesOf != grid)
        {
            boxesOf = grid;
            foreach (var box in Boxes) box.Clear();
            foreach (var hex in grid.cells)
                if (hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.isInPenaltyBox != 0)
                    Boxes[hex.coordinates.x > 0 ? 1 : 0].Add(hex);
        }
        return Boxes[direction > 0 ? 1 : 0];
    }

    private void ReadRuns()
    {
        spots = Box(direction);
        int count = spots.Count, team = defenders.Count;
        keeperAt = defenders.IndexOf(defendingKeeper);
        longBall = holder == null ? 0f : RaceWon * LongBallArrives(holder.token.highPass);
        spotX = new float[count];
        spotZ = new float[count];
        onTheGround = new bool[count];
        claimed = new bool[count];
        away = new int[count, attackers.Count];
        shotAt = new float[count, attackers.Count];
        wayLeft = new float[count];
        coverLeft = new float[count];
        wayWithout = new float[count, team];
        coverWithout = new float[count, team];
        for (int s = 0; s < count; s++)
        {
            (spotX[s], spotZ[s]) = Plane(spots[s]);
            onTheGround[s] = Distance(ballHex, spots[s]) <= GroundRange;
            claimed[s] = KeeperReaches(null, spots[s]);
            for (int a = 0; a < attackers.Count; a++)
            {
                shotAt[s, a] = OpenShot(attackers[a].token, spots[s], 1);
                away[s, a] = Distance(attackers[a].hex, spots[s]);
            }
            wayLeft[s] = coverLeft[s] = 1f;
            for (int d = 0; d < team; d++) wayWithout[s, d] = coverWithout[s, d] = 1f;
            for (int d = 0; d < team; d++)
            {
                float way = Lane(defenders[d], defenders[d].px, defenders[d].pz, spotX[s], spotZ[s]);
                float cover = Cover(defenders[d], defenders[d].px, defenders[d].pz, s);
                wayLeft[s] *= way;
                coverLeft[s] *= cover;
                for (int other = 0; other < team; other++)
                {
                    if (other == d) continue;
                    wayWithout[s, other] *= way;
                    coverWithout[s, other] *= cover;
                }
            }
        }
    }

    /// <summary>
    /// What a defender leaves of a snapshot from there. Only one defender may answer it, by two hexes, so who stands
    /// further from the line of the shot does not help.
    /// </summary>
    private float Cover(Piece defender, float x, float z, int spot)
    {
        const float inTheWay = .6f, near = 1f, far = 4.5f;
        if (defender.keeper || defender.beaten) return 1f;
        float dx = 18.5f * .8660254f * direction - spotX[spot], dz = -spotZ[spot];
        float along = Mathf.Clamp01(((x - spotX[spot]) * dx + (z - spotZ[spot]) * dz) / Mathf.Max(.01f, dx * dx + dz * dz));
        float ax = x - spotX[spot] - along * dx, az = z - spotZ[spot] - along * dz;
        return Mathf.Lerp(inTheWay, 1f, (Mathf.Sqrt(ax * ax + az * az) - near) / (far - near));
    }

    /// <summary>The goalkeeper may answer a long ball with one run, and claims every ball in reach.</summary>
    public bool KeeperReaches(HexCell stands, HexCell landing)
        => defendingKeeper != null && Distance(stands != null ? stands : defendingKeeper.hex, landing) <= defendingKeeper.token.pace;

    /// <summary>Nine or more is needed, and ten from one final third into the other.</summary>
    public static float LongBallArrives(int highPass, HexCell from = null, HexCell to = null)
    {
        int needed = LongBallManager.AccuracyThresholdFor(from, to), key = highPass * 100 + needed;
        if (LongBalls.TryGetValue(key, out float chance)) return chance;
        return LongBalls[key] = ExpectedStatsCalculator.CalculateAttributeCheckSuccessProbability(highPass, 0, needed);
    }

    private static readonly Dictionary<int, float> LongBalls = new();

    /// <summary>
    /// How dangerous the free places in the box are: a ball played there that an onside player reaches in
    /// one run and shoots at once. The best place counts, and also how many good ones there are.
    /// </summary>
    private float Runs(int movedAttacker, int movedDefender, HexCell to, float toX, float toZ)
    {
        if (!possession) return 0f;
        if (spots == null) ReadRuns();
        float best = 0f, squares = 0f;
        for (int s = 0; s < spots.Count; s++)
        {
            float way = wayLeft[s], cover = coverLeft[s];
            if (movedDefender >= 0)
            {
                way = wayWithout[s, movedDefender] * Lane(defenders[movedDefender], toX, toZ, spotX[s], spotZ[s]);
                cover = coverWithout[s, movedDefender] * Cover(defenders[movedDefender], toX, toZ, s);
            }
            int further = 0;
            float played = way, chance = 0f;
            if (!onTheGround[s])
            {
                further = BeyondOneRun;
                bool claims = movedDefender >= 0 && movedDefender == keeperAt ? KeeperReaches(to, spots[s]) : claimed[s];
                played = claims ? 0f : longBall;
            }
            for (int a = 0; a < attackers.Count; a++)
            {
                // What the player on the ball can do alone is part of the plan.
                float value = a == holderAt ? 0f : shotAt[s, a] * onside[a] * played;
                if (value <= chance) continue;
                int distance = a == movedAttacker ? Distance(to, spots[s]) : away[s, a];
                if (distance > attackers[a].token.pace + further) continue;
                chance = value;
            }
            chance *= cover;
            if (chance > best) best = chance;
            squares += chance * chance;
        }
        return spots.Count == 0 ? 0f : .3f * best + .5f * Mathf.Sqrt(squares / spots.Count);
    }

    // ---- Runs with the ball ----

    // Per attacker: the spots within one run, what all defenders leave of the way there, and the same without one of them.
    private int[][] runSpots;
    private float[][] runLeft;
    private float[][,] runWithout;

    private float Carried(Piece defender, float x, float z, float fromX, float fromZ, int spot)
        => defender.keeper || defender.beaten ? 1f : Mathf.Max(GoneRound, Lane(defender.steal, x, z, fromX, fromZ, spotX[spot], spotZ[spot]));

    private void ReadCarries()
    {
        if (spots == null) ReadRuns();
        int count = attackers.Count, team = defenders.Count;
        runSpots = new int[count][];
        runLeft = new float[count][];
        runWithout = new float[count][,];
        var near = new List<int>();
        for (int a = 0; a < count; a++)
        {
            near.Clear();
            var runner = attackers[a];
            for (int s = 0; s < spots.Count; s++) if (away[s, a] <= runner.token.pace && shotAt[s, a] > 0f) near.Add(s);
            runSpots[a] = near.ToArray();
            var left = runLeft[a] = new float[near.Count];
            var without = runWithout[a] = new float[near.Count, team];
            for (int i = 0; i < left.Length; i++)
            {
                left[i] = 1f;
                for (int d = 0; d < team; d++) without[i, d] = 1f;
                for (int d = 0; d < team; d++)
                {
                    float way = Carried(defenders[d], defenders[d].px, defenders[d].pz, runner.px, runner.pz, near[i]);
                    if (way >= 1f) continue;
                    left[i] *= way;
                    for (int other = 0; other < team; other++) if (other != d) without[i, other] *= way;
                }
            }
        }
    }

    /// <summary>
    /// The best snapshot this player reaches with the ball in one run. A defender who stands between the player and the
    /// goal lowers it twice: on the way, and in the way of the shot. One who only runs along behind does not.
    /// </summary>
    private float Carry(int attacker, int movedAttacker, int movedDefender, HexCell to, float toX, float toZ)
    {
        if (runSpots == null) ReadCarries();
        float best = 0f;
        if (attacker == movedAttacker)
        {
            int pace = attackers[attacker].token.pace;
            if (to.coordinates.x * direction + pace < 12) return 0f; // The box starts at 12 or further.
            for (int s = 0; s < spots.Count; s++)
            {
                float chance = shotAt[s, attacker] * coverLeft[s];
                if (chance <= best || Distance(to, spots[s]) > pace) continue;
                for (int d = 0; d < defenders.Count && chance > best; d++)
                    chance *= Carried(defenders[d], defenders[d].px, defenders[d].pz, toX, toZ, s);
                if (chance > best) best = chance;
            }
            return best;
        }
        var near = runSpots[attacker];
        for (int i = 0; i < near.Length; i++)
        {
            int s = near[i];
            float chance = shotAt[s, attacker] * (movedDefender < 0 ? runLeft[attacker][i] * coverLeft[s]
                : runWithout[attacker][i, movedDefender] * coverWithout[s, movedDefender]);
            if (chance <= best) continue;
            if (movedDefender >= 0) chance *= Cover(defenders[movedDefender], toX, toZ, s)
                * Carried(defenders[movedDefender], toX, toZ, attackers[attacker].px, attackers[attacker].pz, s);
            if (chance > best) best = chance;
        }
        return best;
    }
}
