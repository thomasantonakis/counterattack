using UnityEngine;

/// <summary>What the owner asked of Carletto on 2 January 2027, after watching five moments of his first night league.</summary>
public sealed partial class QuickManager
{
    // ---- The goalkeeper at a throw-in ----

    /// <summary>
    /// "Kuzmic should have been brought close to offer options. You should not trap yourself and use the usually unmarked gk if needed." Only near the
    /// own goal: further up he would leave it empty for a throw that has enough other receivers.
    /// </summary>
    private bool KeeperHelpsWithTheThrow(TacticalBoard board)
    {
        const int ownThird = 8;
        return IsCarletto && ThrowIn is { } throws && throws.selectedThrower != null && board.ballHex.coordinates.x * board.direction <= -ownThird;
    }

    /// <summary>Within reach he is somebody to throw to. Further away every hex closer counts, because there are two phases before the throw.</summary>
    private float KeeperComesForTheThrow(TacticalBoard board, TacticalBoard.Piece keeper, HexCell to)
    {
        const float receives = .12f, eachHex = .015f;
        int Away(HexCell hex) => Mathf.Max(0, TacticalBoard.Distance(hex, board.ballHex) - ThrowRange);
        return receives * (ThrowTo(board, to) - ThrowTo(board, keeper.hex)) + eachHex * (Away(keeper.hex) - Away(to));
    }

    // ---- Who runs back ----

    /// <summary>
    /// "Pavlovic is moved back instead of faster and better tackler Murphy." A long run back costs more for somebody who is slow and cannot tackle.
    /// </summary>
    private static float SuitsTheRunBack(TacticalBoard board, TacticalBoard.Piece piece, HexCell to)
    {
        const int goodTackler = 4, goodPace = 5, aRun = 3;
        const float eachPoint = .012f;
        int back = (to.coordinates.x - piece.hex.coordinates.x) * board.direction;
        if (back < aRun) return 0f;
        return -eachPoint * (Mathf.Max(0, goodTackler - piece.token.tackling) + Mathf.Max(0, goodPace - piece.token.pace));
    }

    // ---- Alone with the goalkeeper ----

    /// <summary>
    /// "He should have taken a shot (on a 5) instead of going into the diving goalkeeper (as he dribbles on a 4)." A shot at once also leaves him his run
    /// for the rebound, so the best snapshot a run can end with has to be clearly better. The dive is counted on the way.
    /// </summary>
    private static bool ShootsRatherThanRuns(TacticalBoard board, float shot)
    {
        const float runForTheRebound = .015f;
        var player = board.holder.token;
        float best = 0f;
        foreach (var (hex, (_, safe)) in Ends(Ways(board, player, player.pace))) best = Mathf.Max(best, safe * board.Snapshot(player, hex));
        return shot + board.CornerHope + runForTheRebound >= best;
    }

    // ---- The high pass at a free kick ----

    /// <summary>"A HP to Pavlovic and he heads it to a space where Marell and Stewart cannot reach": what a team-mate makes of it who gets there first.</summary>
    private float HeadedIntoSpace(TacticalBoard board, TacticalBoard.Piece header, HexCell from)
    {
        const int headed = 6;
        const float fetched = .85f;
        float best = 0f;
        foreach (var hex in HexGrid.GetHexesInRange(MatchManager.Instance.hexGrid, from, headed))
        {
            if (hex == null || hex == from || hex.isOutOfBounds || hex.isInGoal != 0 || hex.isAttackOccupied || hex.isDefenseOccupied
                || board.defenders.Exists(other => TacticalBoard.Distance(other.hex, hex) <= 1)) continue;
            foreach (var mate in board.attackers)
            {
                int run = TacticalBoard.Distance(mate.hex, hex);
                if (mate.keeper || mate == header || mate.offside || run > mate.token.pace) continue;
                float worth = (board.Worth(mate.token, hex) + Next(board, mate.token, hex)) * board.RoomAround(hex) * fetched;
                if (worth > best) best = Mathf.Max(best, worth * (1f - TackledAfterARun(board, mate.token, hex, mate.token.pace - run)));
            }
        }
        return best;
    }

    // ---- Whoever stays behind at a free kick ----

    /// <summary>"Toothnail is wrongly left behind to cover McNulty." One of those who stay goes to the goal side of the finisher they left upfield.</summary>
    private static float MarksTheOneUpfield(TacticalBoard board, TacticalBoard.Piece piece, HexCell hex)
    {
        const int finishes = 4, near = 2, far = 7;
        const float worth = .4f;
        TacticalBoard.Piece upfield = null;
        foreach (var other in board.defenders)
            if (!other.keeper && other.token.shooting >= finishes && (upfield == null || other.hex.coordinates.x * board.direction < upfield.hex.coordinates.x * board.direction)) upfield = other;
        if (upfield == null || upfield.hex.coordinates.x * board.direction > 0) return 0f;
        foreach (var mate in board.attackers)
            if (mate != piece && !mate.keeper && GoalSide(mate.hex) && TacticalBoard.Distance(mate.hex, upfield.hex) <= near) return 0f;
        bool GoalSide(HexCell at) => at.coordinates.x * board.direction <= upfield.hex.coordinates.x * board.direction;
        return GoalSide(hex) ? worth * Mathf.InverseLerp(far, near - 1, TacticalBoard.Distance(hex, upfield.hex)) : 0f;
    }
}
