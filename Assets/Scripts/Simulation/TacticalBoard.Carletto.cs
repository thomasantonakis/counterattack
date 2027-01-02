using System.Collections.Generic;
using UnityEngine;

/// <summary>What Carletto looks at besides Ted's sums: the opponents who finish well and do not have the ball yet.</summary>
public sealed partial class TacticalBoard
{
    /// <summary>
    /// The game lets a goalkeeper in his box dive at a dribbler up to three hexes away in his own column, at the third with one point less. McNulty ran
    /// there with a 4 against a 5, although he could have shot. Never for Mike and Ted.
    /// </summary>
    private float DiveWins(Piece goalkeeper, HexCell to)
    {
        const int wall = 3;
        if (tactics.generation < ManagerTactics.Carletto || holder == null || to.coordinates.x != goalkeeper.hex.coordinates.x
            || goalkeeper.hex.isInPenaltyBox == 0 || to.isInPenaltyBox != goalkeeper.hex.isInPenaltyBox) return 0f;
        int away = Mathf.Abs(to.coordinates.z - goalkeeper.hex.coordinates.z);
        if (away is 0 or > wall) return 0f;
        var duel = ExpectedStatsCalculator.CalculateGroundDuelExpectationWithDefenderSkill(holder.token, goalkeeper.token, goalkeeper.token.saving - (away == wall ? 1 : 0));
        return duel.defenderWinProbability + .5f * duel.tieProbability;
    }

    private const int GoodFinisher = 5;
    private int shotsRead, freeKickRead;

    /// <summary>The chance to score with a free kick from where the ball is, if this defender stood there.</summary>
    public float FreeKickShot(PlayerToken shooter, Piece moved, HexCell to)
    {
        if (ballHex?.ShootingPaths == null) return 0f;
        if (shotBy != shooter || freeKickRead != shotsRead)
        {
            ReadShot(shooter, ballHex, 0);
            // A difficult position only counts in open play.
            shotPenalty = ballHex.isInPenaltyBox == 0 ? 1 : 0;
            lineLeft.Clear();
            foreach (var line in lines)
            {
                var left = new float[defenders.Count];
                for (int d = 0; d < left.Length; d++) left[d] = LineLeft(defenders[d], defenders[d].hex, line, false);
                lineLeft.Add(left);
            }
            freeKickRead = shotsRead;
        }
        return BestTarget(moved == null ? -1 : defenders.IndexOf(moved), to);
    }

    private List<(Piece piece, float shot)> finishers;

    /// <summary>
    /// How likely the good finishers get the ball, to their feet or in front of them, and reach the box with it, if one defender stood here.
    /// A chance from 0 to 1 times what their snapshot is worth, added up over all of them.
    /// </summary>
    public float FinisherThreat(Piece moved, HexCell to)
    {
        if (!possession || holder == null) return 0f;
        finishers ??= FindFinishers();
        int mover = moved == null || moved.attacks ? -1 : defenders.IndexOf(moved);
        float line = mover < 0 ? offsideLine : LineAfter(mover, Plane(to).x * direction), all = 0f;
        foreach (var (piece, shot) in finishers)
        {
            if (piece == holder) continue;
            float threat = shot * ReachesTheBox(piece) * (IsBeyond(piece.px, line) ? PutOnside(piece) : 1f);
            if (threat > 0f) all += threat * LeftBetween(piece, mover, to);
        }
        return all;
    }

    private List<(Piece, float)> FindFinishers()
    {
        var found = new List<(Piece, float)>();
        foreach (var piece in attackers)
            if (!piece.keeper && piece.token.shooting >= GoodFinisher) found.Add((piece, ShotAgainstTheKeeper(piece.token, 1)));
        return found;
    }

    /// <summary>In one run from where the ball comes to him, in two, or only later.</summary>
    private float ReachesTheBox(Piece piece)
    {
        const int box = 12;
        int away = Mathf.Max(0, box - piece.hex.coordinates.x * direction), pace = Mathf.Max(1, piece.token.pace);
        return away <= pace ? 1f : away <= 2 * pace ? .5f : .1f;
    }

    /// <summary>
    /// The offside line goes along with the ball. So a runner who carries it level with a player who waits behind the defence puts him onside
    /// for the next pass. The runner has the ball already, or is a quick one who can get it first.
    /// </summary>
    private float PutOnside(Piece waiting)
    {
        const float never = .05f, withTheBall = .7f, afterAPass = .35f;
        const int quick = 6;
        float chance = never;
        foreach (var runner in attackers)
        {
            if (runner.keeper || runner == waiting || runner.offside) continue;
            if (waiting.hex.coordinates.x * direction > runner.hex.coordinates.x * direction + runner.token.pace) continue;
            if (runner == holder) return withTheBall;
            if (runner.token.pace >= quick && Distance(ballHex, runner.hex) <= GroundRange) chance = afterAPass;
        }
        return chance;
    }

    /// <summary>What the defenders leave of the pass to this player and of his next run.</summary>
    private float LeftBetween(Piece finisher, int mover, HexCell to)
    {
        const float overTheTop = .35f, farAway = .2f;
        int distance = Distance(ballHex, finisher.hex);
        float lane = 1f, free = 1f;
        for (int d = 0; d < defenders.Count; d++)
        {
            var defender = defenders[d];
            if (defender.keeper || defender.beaten) continue;
            var hex = d == mover ? to : defender.hex;
            var (x, z) = Plane(hex);
            lane *= Lane(defender, x, z, finisher.px, finisher.pz);
            free *= Marked(defender, hex, finisher);
        }
        float arrives = distance > HighRange ? farAway : Mathf.Max(distance <= GroundRange ? lane : 0f, overTheTop);
        return arrives * free;
    }

    /// <summary>A marker next to him tackles as soon as the ball comes. From the wrong side he only gets a tackle from behind.</summary>
    private float Marked(Piece defender, HexCell hex, Piece finisher)
    {
        const float wrongSide = .5f, eachPoint = .05f;
        int distance = Distance(hex, finisher.hex);
        if (distance > 3) return 1f;
        float takes = distance <= 1 ? .6f : distance == 2 ? .4f : .15f;
        takes += eachPoint * Mathf.Clamp(defender.token.tackling - finisher.token.dribbling, -2, 4);
        if (hex.coordinates.x * direction < finisher.hex.coordinates.x * direction) takes *= wrongSide;
        return 1f - Mathf.Clamp(takes, .05f, .85f);
    }
}
