using UnityEngine;

/// <summary>
/// What Carletto does that Ted Lasso does not. It comes from the interview of 1 January 2027 and is only used when
/// <see cref="ManagerTactics.generation"/> says so, so that Mike and Ted play on as they are.
/// </summary>
public sealed partial class QuickManager
{
    private bool IsCarletto => tactics.generation >= ManagerTactics.Carletto;

    // ---- Ending the half in stoppage time ----

    /// <summary>
    /// With the ball: "calculate if in an ideal world he could score covering the maximum distance before reaching a goalscoring opportunity.
    /// If it is not mathematically possible, he offers." Mike and Ted never do.
    /// </summary>
    public bool OffersToEndTheHalf(MatchManager match, bool home)
        => own.generation >= ManagerTactics.Carletto
            && (WinsWithTheWhistle(match, home) || !CouldStillScore(match, home, match.extraActionsRemaining, true));

    /// <summary>
    /// Asked without the ball: "if there is a chance to win the ball and reach to a goal, they should reject it, otherwise, accept". The
    /// opponents use one action before he can have it. Mike and Ted always refuse.
    /// </summary>
    public bool AcceptsTheEnd(MatchManager match, bool home)
        => own.generation >= ManagerTactics.Carletto
            && (WinsWithTheWhistle(match, home) || !CouldStillScore(match, home, match.extraActionsRemaining - 1, false));

    /// <summary>Ahead, and there is no half after this one.</summary>
    private static bool WinsWithTheWhistle(MatchManager match, bool home)
    {
        var stats = match.gameData?.stats;
        int lead = (stats?.homeTeamStats?.totalGoals ?? 0) - (stats?.awayTeamStats?.totalGoals ?? 0);
        int halves = match.GetConfiguredHalfCountForAI();
        const int secondHalfOfExtraTime = 4;
        return (home ? lead : -lead) > 0 && (match.CurrentHalf == halves || match.CurrentHalf >= secondHalfOfExtraTime);
    }

    /// <summary>
    /// The longest way the ball can go when everything works: every action but the last one brings it a whole high pass further, and the last
    /// one is a shot from there, or a high pass that is headed at goal.
    /// </summary>
    private static bool CouldStillScore(MatchManager match, bool home, int actions, bool hasTheBall)
    {
        const int pass = TacticalBoard.HighRange;
        var from = match.ball != null ? match.ball.GetCurrentHex() : null;
        if (actions <= 0 || from == null) return false;
        int direction = (home ? match.homeTeamDirection : match.awayTeamDirection) == MatchManager.TeamAttackingDirection.LeftToRight ? 1 : -1;
        int before = (actions - 1) * pass;
        foreach (var hex in match.hexGrid.cells)
        {
            if (hex == null || hex.isOutOfBounds || hex.coordinates.x * direction <= 0) continue;
            int away = TacticalBoard.Distance(from, hex);
            if (hex.CanShootFrom && away <= before) return true;
            // With more than one action left somebody has the time to get there.
            if (hex.CanHeadFrom && away <= before + pass && (actions > 1 || SomebodyHeads(match, home, hex, hasTheBall))) return true;
        }
        return false;
    }

    /// <summary>In the last action a team-mate has to be close enough to run under the ball, and onside.</summary>
    private static bool SomebodyHeads(MatchManager match, bool home, HexCell landing, bool hasTheBall)
    {
        var offside = match.offsideManager;
        foreach (var token in match.playerTokenManager.allTokens)
        {
            var hex = token != null && token.isHomeTeam == home && !token.IsGoalKeeper ? token.GetCurrentHex() : null;
            if (hex == null || TacticalBoard.Distance(hex, landing) > HighPassManager.AttackerMoveRange) continue;
            if (!hasTheBall || offside == null || !offside.IsTokenOffside(token)) return true;
        }
        return false;
    }

    // ---- The opponents' best finisher ----

    /// <summary>
    /// "Mbenga should not get the ball (on him or in front of him) and reach the penalty box." What a defender's move takes away from the
    /// good finishers who do not have the ball yet.
    /// </summary>
    private static float KeepsFromTheFinishers(TacticalBoard board, TacticalBoard.Piece piece, HexCell to)
    {
        const float weight = .5f;
        return weight * (board.FinisherThreat(piece, piece.hex) - board.FinisherThreat(piece, to));
    }
}
