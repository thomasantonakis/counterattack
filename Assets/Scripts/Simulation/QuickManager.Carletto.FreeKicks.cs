using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Free kicks near the box, from the owner's answer of 1 January 2027: "First: assess if you can shoot from there. Place two different threats on taker
/// positions, a good shooter and a good high passer. Attack must pose multiple types of threats. Defense should react to the attacking positioning."
/// </summary>
public sealed partial class QuickManager
{
    private const int PenaltySpot = 14;
    private readonly Dictionary<PlayerToken, FreeKickJob> freeKickJobs = new();
    private TacticalBoard freeKickJobsOn;

    private enum FreeKickJob { None, OverTheBall, Heads, Shoots, StaysBehind }

    /// <summary>A free kick from where a high pass reaches the penalty spot. Corners have their own plan.</summary>
    private bool DangerousFreeKick(MatchManager match, TacticalBoard board)
    {
        var kick = match.freeKickManager;
        if (!IsCarletto || kick == null || !kick.isActivated || kick.isCornerKick || board.ballHex == null) return false;
        var spot = match.hexGrid.GetHexCellAt(new Vector3Int(PenaltySpot * board.direction, 0, 0));
        return spot != null && TacticalBoard.Distance(board.ballHex, spot) <= TacticalBoard.HighRange;
    }

    private static bool CanGoAtGoal(MatchManager match, TacticalBoard board)
        => board.ballHex.CanShootFrom && board.ballHex.coordinates.x * board.direction > 0 && !match.freeKickManager.IsIndirectFreeKick;

    // ---- Who takes it ----

    /// <summary>The first one on the ball is the best shooter if it can go at goal, and otherwise the best high passer.</summary>
    private static float StandsOverTheBall(MatchManager match, TacticalBoard board, PlayerToken player)
    {
        const float first = 10f;
        return CanGoAtGoal(match, board) ? first * player.shooting + player.highPass : first * player.highPass + player.shooting;
    }

    /// <summary>At the end, whoever has the better kick as both teams stand now: at goal, or onto the head of a team-mate.</summary>
    private float BestKick(MatchManager match, TacticalBoard board, PlayerToken player)
    {
        const int needed = 8;
        const float tie = .0001f;
        float shot = CanGoAtGoal(match, board) ? board.FreeKickShot(player, null, null) : 0f, header = 0f;
        foreach (var (_, goal) in HeadersOnTheRun(match, board, player)) header = Mathf.Max(header, goal);
        return Mathf.Max(shot, header * ExpectedStatsCalculator.CalculateAttributeCheckSuccessProbability(player.highPass, 0, needed))
            + tie * StandsOverTheBall(match, board, player);
    }

    /// <summary>
    /// Where a high pass can be headed at goal, and the chance to score. The header waits onside and runs up to three hexes onto the ball, so the
    /// landing hex is mostly a free one behind the line.
    /// </summary>
    private static IEnumerable<(HexCell landing, float goal)> HeadersOnTheRun(MatchManager match, TacticalBoard board, PlayerToken passer)
    {
        foreach (var hex in match.hexGrid.cells)
        {
            if (hex == null || !hex.CanHeadFrom || hex.coordinates.x * board.direction <= 0 || hex.isDefenseOccupied
                || TacticalBoard.Distance(hex, board.ballHex) > TacticalBoard.HighRange) continue;
            bool runs = false;
            foreach (var mate in board.attackers)
                runs |= !mate.keeper && !mate.offside && mate.token != passer && TacticalBoard.Distance(mate.hex, hex) <= HighPassManager.AttackerMoveRange;
            if (runs) yield return (hex, HeaderChance(board, hex, null, null, null).goal);
        }
    }

    // ---- Where everybody stands ----

    private float ForTheFreeKick(MatchManager match, TacticalBoard board, TacticalBoard.Piece piece, HexCell hex)
    {
        if (piece.keeper || !DangerousFreeKick(match, board)) return 0f;
        return piece.attacks ? DoesTheJob(match, board, piece, hex) : -LeftToThem(match, board, piece, hex);
    }

    private float DoesTheJob(MatchManager match, TacticalBoard board, TacticalBoard.Piece piece, HexCell hex)
    {
        const float over = .9f, job = .35f, behind = .2f, nobodyBehind = 1.5f;
        const int stays = 4, atLeast = 2, near = 1, far = 9;
        int Forward(HexCell at) => at.coordinates.x * board.direction;
        float worth = 0f;
        if (Forward(hex) > stays)
        {
            int back = 0;
            foreach (var mate in board.attackers) if (!mate.keeper && mate != piece && mate != board.taker && Forward(mate.hex) <= stays) back++;
            if (back < atLeast) worth -= nobodyBehind;
        }
        var does = FreeKickJobOf(match, board, piece);
        if (does == FreeKickJob.OverTheBall) return TacticalBoard.Distance(hex, board.ballHex) == 1 ? over : 0f;
        if (does == FreeKickJob.StaysBehind) return worth + (Forward(hex) <= stays ? behind + MarksTheOneUpfield(board, piece, hex) : 0f);
        // The kick comes before anybody can run back onside.
        if (does == FreeKickJob.None || board.IsOffside(hex)) return worth;
        float Close(int z)
        {
            var place = match.hexGrid.GetHexCellAt(new Vector3Int(PenaltySpot * board.direction, 0, z));
            return place == null ? 0f : Mathf.InverseLerp(far, near, TacticalBoard.Distance(hex, place));
        }
        if (does == FreeKickJob.Heads) return worth + job * Close(0) + (hex.CanHeadFrom ? .1f : 0f);
        // The standard pass: to his feet, and from there a snapshot at once or after one run.
        const int box = 12, side = 5;
        bool runs = box - Forward(hex) <= piece.token.pace && TacticalBoard.Distance(hex, board.ballHex) <= TacticalBoard.GroundRange;
        if (!runs) return worth;
        // On the side where the ball is not, so that the wall does not stand in the way of every threat.
        int open = board.ballHex.coordinates.z > 0 ? -side : side;
        return worth + job * (.4f + .6f * board.PassChanceByTheRules(hex)) * Mathf.Lerp(.6f, 1f, Close(open));
    }

    /// <summary>Everybody gets a job before anybody moves, because one by one the best header or the second taker never went.</summary>
    private FreeKickJob FreeKickJobOf(MatchManager match, TacticalBoard board, TacticalBoard.Piece piece)
    {
        if (freeKickJobsOn != board)
        {
            const int headers = 2, shooters = 2, shoots = 4;
            freeKickJobsOn = board;
            freeKickJobs.Clear();
            var team = board.attackers.FindAll(mate => !mate.keeper && mate != board.taker);
            void Give(FreeKickJob job, int upTo, System.Func<TacticalBoard.Piece, float> suits)
            {
                team.Sort((a, b) => suits(b).CompareTo(suits(a)));
                for (int k = 0; k < upTo && team.Count > 0 && suits(team[0]) > 0f; k++)
                {
                    freeKickJobs[team[0].token] = job;
                    team.RemoveAt(0);
                }
            }
            // A 6 in the air is worth more in the box than over the ball.
            if (CanGoAtGoal(match, board)) Give(FreeKickJob.OverTheBall, 1, mate => mate.token.highPass - .4f * mate.token.heading - .2f * mate.token.shooting + 5f);
            Give(FreeKickJob.Heads, headers, mate => mate.token.heading);
            Give(FreeKickJob.Shoots, shooters, mate => mate.token.shooting < shoots ? 0f : mate.token.shooting + .3f * mate.token.pace);
            foreach (var mate in team) freeKickJobs[mate.token] = FreeKickJob.StaysBehind;
        }
        return freeKickJobs.TryGetValue(piece.token, out var does) ? does : FreeKickJob.None;
    }

    /// <summary>
    /// "If a shot can be taken, defense must create a wall. With 6 defensive repositions, not everything is possible to be covered." What the kick is still
    /// worth to them when this defender stands there: the shot through the wall, the headers, and the pass to somebody who shoots.
    /// </summary>
    private float LeftToThem(MatchManager match, TacticalBoard board, TacticalBoard.Piece piece, HexCell hex)
    {
        const float shotWeight = 1.5f, finishers = .5f;
        float shot = 0f;
        if (CanGoAtGoal(match, board))
            foreach (var mate in board.attackers)
                if (!mate.keeper && TacticalBoard.Distance(mate.hex, board.ballHex) <= 1) shot = Mathf.Max(shot, board.FreeKickShot(mate.token, piece, hex));
        return shotWeight * shot + HeadersAgainst(board, piece, hex) + finishers * board.FinisherThreat(piece, hex);
    }

    // ---- The goalkeeper ----

    /// <summary>"GK should go to [G] hex": the middle of the goal line, or the nearest free hex to it.</summary>
    private RoomActionCandidate BackToTheGoalLine(MatchManager match, TacticalBoard board, TacticalBoard.Piece keeper, List<RoomActionCandidate> open)
    {
        if (keeper.attacks || match.currentState is not (MatchManager.GameState.FreeKickDefGK1 or MatchManager.GameState.FreeKickDefGK2)
            || !DangerousFreeKick(match, board)) return null;
        var middle = match.hexGrid.GetHexCellAt(new Vector3Int(18 * board.direction, 0, 0));
        if (middle == null || keeper.hex == middle) return null;
        if (open.Exists(action => action.targetHex != null))
            return Best(open, action => action.targetHex == null ? null : -TacticalBoard.Distance(action.targetHex, middle));
        return open.Find(action => action.step == RoomDecisionStep.ChooseActor && Player(action) == keeper.token);
    }
}
