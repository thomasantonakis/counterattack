using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The plan of an attack: the best chain of passes from the ball to a player who can finish, given where everybody
/// stands now. It is worked out again for every choice, so it changes when the defence closes a way. A receiver is worth
/// what can follow from there, and not only how far forward it is.
/// </summary>
public sealed partial class TacticalBoard
{
    /// <summary>The most passes a plan looks ahead.</summary>
    private const int PassesAhead = 3;
    /// <summary>What is left of a plan after each pass, because the defence moves in between.</summary>
    private const float AfterTheAnswer = .8f;
    /// <summary>A plan is only dropped for one that is clearly better.</summary>
    private const float Loyalty = 1.15f;

    // Per pair of attackers: what the defenders leave of a ground pass, without those who block it completely.
    private float[,] clear;
    private int[,] blockers, apart;
    private float[] openness, finishes, accuracy, survives;
    private float[] playsOn;
    // The position being judged.
    private float[,] through;
    private float[] keeps, ends, air, heads, worthNow, worthNext;
    private bool[] unavailable;
    private int[,] chosen;
    private PlayerToken favourite;

    /// <summary>Who should finish the attack so far. Ways to this player count a little more, so that the team does not waver.</summary>
    public void Favour(PlayerToken player) => favourite = player;

    /// <summary>
    /// What this attack can still bring if the player had the ball on this hex, beyond the shot from there and then, which
    /// is part of what the hex is worth.
    /// </summary>
    public float PlanFrom(PlayerToken player, HexCell hex)
    {
        for (int a = 0; a < attackers.Count; a++)
            if (attackers[a].token == player) return Beyond(a, hex == attackers[a].hex ? -1 : a, -1, hex);
        return 0f;
    }

    /// <summary>The players of the best plan in order, from the player on the ball to the one who finishes.</summary>
    public List<PlayerToken> Route(out float chance)
    {
        var route = new List<PlayerToken>();
        chance = 0f;
        if (holder == null) return route;
        int at = attackers.IndexOf(holder);
        chosen = new int[PassesAhead + 1, attackers.Count];
        chance = Plan(at, -1, -1, null);
        route.Add(holder.token);
        for (int pass = PassesAhead; pass > 0 && chance > 0f; pass--)
        {
            // With fewer passes left the same player may still wait, so only a pass moves the plan on.
            if (chosen[pass, at] < 0) break;
            at = chosen[pass, at];
            route.Add(attackers[at].token);
        }
        chosen = null;
        return route;
    }

    private float Beyond(int start, int movedAttacker, int movedDefender, HexCell to)
    {
        if (start < 0) return 0f;
        float all = Plan(start, movedAttacker, movedDefender, to);
        var from = start == movedAttacker ? to : attackers[start].hex;
        return Mathf.Max(0f, all - keeps[start] * tactics[Tactic.ShotThreat] * .5f * OpenShot(attackers[start].token, from));
    }

    private void ReadPlan()
    {
        int count = attackers.Count;
        clear = new float[count, count];
        through = new float[count, count];
        blockers = new int[count, count];
        apart = new int[count, count];
        openness = new float[count];
        finishes = new float[count];
        accuracy = new float[count];
        survives = new float[count];
        playsOn = new float[count];
        keeps = new float[count];
        ends = new float[count];
        air = new float[count];
        heads = new float[count];
        worthNow = new float[count];
        worthNext = new float[count];
        unavailable = new bool[count];
        for (int a = 0; a < count; a++)
        {
            var one = attackers[a];
            openness[a] = 1f;
            for (int d = 0; d < defenders.Count; d++) openness[a] *= roomLeft[d, a];
            finishes[a] = Finish(one.token, one.hex);
            accuracy[a] = HighPassArrives(one.token.highPass);
            survives[a] = 1f - Tackled(one.token, one.hex);
            for (int b = 0; b < a; b++)
            {
                var other = attackers[b];
                apart[a, b] = apart[b, a] = Distance(one.hex, other.hex);
                if (apart[a, b] > GroundRange) continue;
                float left = 1f;
                foreach (var defender in defenders)
                {
                    float lane = Lane(defender.steal, defender.px, defender.pz, one.px, one.pz, other.px, other.pz);
                    if (lane <= 0f) blockers[a, b]++;
                    else left *= lane;
                }
                clear[a, b] = left;
            }
        }
    }

    /// <summary>What a player can do alone from here: run into the box and shoot before the defence is back.</summary>
    private float Finish(PlayerToken player, HexCell hex)
    {
        const int boxDepth = 12, boxSide = 7;
        const float blocked = .7f;
        if (player.IsGoalKeeper) return 0f;
        int away = Mathf.Max(0, boxDepth - hex.coordinates.x * direction, Mathf.Abs(hex.coordinates.z) - boxSide);
        float arrives = away == 0 ? 1f : away <= player.pace ? .75f : away <= 2 * player.pace ? .3f : 0f;
        if (arrives <= 0f) return 0f;
        float shot = away == 0 ? OpenShot(player, hex, 1) : ShotAgainstTheKeeper(player, 1);
        return arrives * (blocked * shot + CornerHope);
    }

    /// <summary>The same with the defenders between this player and the goal, once the box is within one run.</summary>
    private float Finish(int attacker, int movedAttacker, int movedDefender, HexCell to, float toX, float toZ)
    {
        const float inTime = .9f;
        bool moved = attacker == movedAttacker;
        var player = attackers[attacker].token;
        var hex = moved ? to : attackers[attacker].hex;
        float alone = moved ? Finish(player, to) : finishes[attacker];
        if (alone <= 0f || hex.coordinates.x * direction + player.pace < 12) return alone;
        float past = inTime * (Carry(attacker, movedAttacker, movedDefender, to, toX, toZ) + CornerHope);
        return Mathf.Lerp(alone, past, tactics[Tactic.BoxRuns]);
    }

    private static float HighPassArrives(int highPass)
    {
        if (HighPasses.TryGetValue(highPass, out float chance)) return chance;
        return HighPasses[highPass] = ExpectedStatsCalculator.CalculateAttributeCheckSuccessProbability(highPass, 0, 8);
    }

    private static readonly Dictionary<int, float> HighPasses = new();

    private float Plan(int start, int movedAttacker, int movedDefender, HexCell to)
    {
        if (clear == null) ReadPlan();
        int count = attackers.Count;
        float toX = 0f, toZ = 0f;
        if (to != null) (toX, toZ) = Plane(to);
        ReadOnside(movedAttacker, movedDefender, toX);
        for (int a = 0; a < count; a++)
        {
            var attacker = attackers[a];
            var player = attacker.token;
            var hex = attacker.hex;
            float room = openness[a];
            unavailable[a] = attacker.keeper || onside[a] < .5f;
            if (a == movedAttacker)
            {
                hex = to;
                room = 1f;
                foreach (var defender in defenders) room *= Room(defender, to);
            }
            else if (movedDefender >= 0) room = room / roomLeft[movedDefender, a] * Room(to, hex);
            ends[a] = Finish(a, movedAttacker, movedDefender, to, toX, toZ);
            if (player == favourite) ends[a] *= Loyalty;
            // A good dribbler does more with little room.
            keeps[a] = attacker.keeper ? 1f : 1f - (1f - room) * Mathf.Clamp(1.1f - .1f * player.dribbling, .3f, 1f);
            // Whoever gets the ball can run and shoot at once. For another pass the defence has moved and tackled in between.
            playsOn[a] = a == start ? 1f : a == movedAttacker ? 1f - Tackled(player, to)
                : movedDefender >= 0 ? 1f - Tackled(player, hex, movedDefender, to) : survives[a];
            air[a] = Mathf.Clamp01(.35f + .07f * player.heading) * room;
            heads[a] = hex.CanHeadFrom && hex.coordinates.x * direction > 0 ? .024f * player.heading : 0f;
        }
        for (int a = 1; a < count; a++)
            for (int b = 0; b < a; b++) through[a, b] = through[b, a] = Through(a, b, movedAttacker, movedDefender, to, toX, toZ);

        for (int a = 0; a < count; a++) worthNow[a] = keeps[a] * ends[a];
        for (int pass = 1; pass <= PassesAhead; pass++)
        {
            for (int a = 0; a < count; a++)
            {
                if (pass == PassesAhead && a != start) continue;
                float best = ends[a];
                int next = -1;
                for (int b = 0; b < count; b++)
                {
                    if (b == a || unavailable[b]) continue;
                    float value = through[a, b] * worthNow[b];
                    int distance = a == movedAttacker || b == movedAttacker ? Distance(a == movedAttacker ? to : attackers[a].hex,
                        b == movedAttacker ? to : attackers[b].hex) : apart[a, b];
                    if (distance is >= 4 and <= HighRange)
                        value = Mathf.Max(value, accuracy[a] * air[b] * Mathf.Max(AfterTheAnswer * worthNow[b], heads[b]));
                    value *= AfterTheAnswer * playsOn[a];
                    if (value <= best) continue;
                    best = value;
                    next = b;
                }
                worthNext[a] = keeps[a] * best;
                if (chosen != null) chosen[pass, a] = next;
            }
            (worthNow, worthNext) = (worthNext, worthNow);
        }
        return worthNow[start];
    }

    /// <summary>The part of a ground pass between two attackers that the defenders leave, after one player's move.</summary>
    private float Through(int a, int b, int movedAttacker, int movedDefender, HexCell to, float toX, float toZ)
    {
        Piece one = attackers[a], other = attackers[b];
        if (a == movedAttacker || b == movedAttacker)
        {
            var still = a == movedAttacker ? other : one;
            if (Distance(to, still.hex) > GroundRange) return 0f;
            float open = 1f;
            foreach (var defender in defenders)
            {
                open *= Lane(defender.steal, defender.px, defender.pz, toX, toZ, still.px, still.pz);
                if (open <= 0f) return 0f;
            }
            return open;
        }
        if (apart[a, b] > GroundRange) return 0f;
        int blocks = blockers[a, b];
        float left = clear[a, b];
        if (movedDefender >= 0)
        {
            var mover = defenders[movedDefender];
            float before = Lane(mover.steal, mover.px, mover.pz, one.px, one.pz, other.px, other.pz);
            if (before <= 0f) blocks--;
            else left /= before;
            if (blocks == 0) left *= Lane(mover.steal, toX, toZ, one.px, one.pz, other.px, other.pz);
        }
        return blocks > 0 ? 0f : left;
    }
}
