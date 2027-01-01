using UnityEngine;
using CounterAttack.Online;

public partial class MatchManager
{
    private bool offeredThisAction;
    public bool EndHalfPending { get; private set; }
    public float EndHalfSeconds { get; private set; }
    public const string OfferHint = "Press [O] to ask to end the half";
    public bool EndHalfHomeAttacks => (timingThrowIn?.isActivated == true
        ? timingThrowIn.awardedTeam : teamInAttack) == TeamInAttack.Home;
    public string EndHalfQuestion => $"{(EndHalfHomeAttacks ? gameData?.gameSettings?.homeTeamName : gameData?.gameSettings?.awayTeamName)} asks to end the half. Accept or refuse?";

    private bool CpuManager(bool home) => !IsOnlineAuthorityControlled
        && AIManager.ResolveRoomPersona(gameData?.gameSettings, home ? "Home" : "Away") == AIManager.RoomPersona.CodexTactician;

    /// <summary>The CPU who plays for this team. In an unattended match both teams have one.</summary>
    private QuickManager CpuManagerOf(bool home)
    {
        string team = home ? "Home" : "Away";
        var decisions = FindAnyObjectByType<RoomDecisionManager>();
        if (decisions != null && decisions.quickManagers.TryGetValue(team, out var manager)) return manager;
        int generation = AIManager.GafferGeneration(AIManager.GafferOf(gameData?.gameSettings, team));
        return new QuickManager(new ManagerTactics { generation = Mathf.Max(ManagerTactics.MikeBassett, generation) }, 1);
    }

    /// <param name="byCpu">Asked for the CPU that attacks. A person cannot offer in its place.</param>
    public bool CanOfferEndHalf(bool byCpu = false)
    {
        if (!isHalfExpired || !extraActionsDetermined || extraActionsRemaining <= 0 || offeredThisAction
            || IsResolvingExtraActionsRoll || isMatchComplete || isHalfTimeFlowRunning || isHalfEndPendingAfterGoalFlow
            || IsGameplayInputBlocked || HasGoalkeeperActionPending || hasUnresolvedCommittedExtraAction
            || StoppageActionsPanelController.IsHoldingContinuation || HeaderChallengePanelController.IsHoldingContinuation
            || DuelResolutionPanelController.IsHoldingContinuation || CoinTossPanelController.IsRoomVisible
            || ball?.isMoving == true || goalFlowManager?.isActivated == true || penaltyKickManager?.isActivated == true
            || movementPhaseManager?.isActivated == true || finalThirdManager?.isActivated == true
            || groundBallManager?.isActivated == true || longBallManager?.isActivated == true
            || highPassManager?.isActivated == true || firstTimePassManager?.isActivated == true
            || shotManager?.isActivated == true || shotManager?.isWaitingForShotCommitConfirmation == true
            || looseBallManager?.isActivated == true || movementPhaseManager?.headerManager?.isActivated == true
            || timingHeader?.isActivated == true || movementPhaseManager?.goalKeeperManager?.OnlineStage != null
            || movementPhaseManager?.isWaitingForFoulDecision == true || movementPhaseManager?.isWaitingForYellowCardRoll == true
            || movementPhaseManager?.isWaitingForInjuryRoll == true || kickoffManager?.OnlineActive == true)
            return false;

        if (timingThrowIn == null) timingThrowIn = FindAnyObjectByType<ThrowInManager>();
        if (CpuManager(EndHalfHomeAttacks) != byCpu)
            return false;

        if (freeKickManager?.isActivated == true)
            return freeKickManager.OnlineSetPieceStage is "initial" or "kicker" or "execution";
        if (timingThrowIn?.isActivated == true)
            return !timingThrowIn.IsResolvingTaker && timingThrowIn.OnlineThrowInStage is "taker" or "optional" or "execution";
        if (currentCommittedActionKind != MatchActionKind.None || !IsStableSaveState(currentState)
            || currentState is GameState.KickOffSetup or GameState.HalfTime or GameState.MatchEnded) return false;
        return groundBallManager?.isAvailable == true || movementPhaseManager?.isAvailable == true
            || longBallManager?.isAvailable == true || highPassManager?.isAvailable == true
            || firstTimePassManager?.isAvailable == true || shotManager?.isAvailable == true
            || currentState == GameState.GoalKick && pendingGoalKickRestartTaker != null;
    }

    public bool OfferEndHalf(bool byCpu = false)
    {
        if (!CanOfferEndHalf(byCpu)) return false;
        offeredThisAction = true;
        EndHalfPending = true;
        EndHalfSeconds = IsOnlineAuthorityControlled ? 10f : 0f;
        if (CpuManager(!EndHalfHomeAttacks)) AnswerEndHalf(CpuManagerOf(!EndHalfHomeAttacks).AcceptsTheEnd(this, !EndHalfHomeAttacks));
        else if (!IsOnlineAuthorityControlled)
            EndHalfPanel.Show(EndHalfQuestion, gameData.stats.homeTeamStats.totalGoals, gameData.stats.awayTeamStats.totalGoals, extraActionsRemaining,
                true, 0, accept => AnswerEndHalf(accept));
        return true;
    }

    public bool AnswerEndHalf(bool accept)
    {
        if (!EndHalfPending) return false;
        EndHalfPending = false;
        EndHalfSeconds = 0;
        EndHalfPanel.Hide();
        if (accept)
        {
            if (freeKickManager?.isActivated == true) freeKickManager.CancelForHalfEnd();
            if (timingThrowIn?.isActivated == true) timingThrowIn.ResetThrowInState();
            BeginHalfEndFlow();
        }
        return true;
    }
}
