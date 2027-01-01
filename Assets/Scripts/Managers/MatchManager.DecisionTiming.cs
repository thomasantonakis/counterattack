using System;
using System.Collections.Generic;
using UnityEngine;

public partial class MatchManager
{
    private DecisionTimingService decisionTiming;
    private UnityEngine.Object timingRollManager;
    private bool executingTimingRoll;
    private bool timingFallbackAppliedThisTick;
    private int timingCompletedActions = -1;
    private HeaderManager timingHeader;
    private ThrowInManager timingThrowIn;
    public int TimingRollSequence { get; private set; }
    private int onlineAuthorityScopes;
    public bool IsOnlineAuthorityControlled => onlineAuthorityScopes > 0;
    internal void RegisterOnlineAuthorityScope() => onlineAuthorityScopes++;
    internal void UnregisterOnlineAuthorityScope() => onlineAuthorityScopes = Math.Max(0, onlineAuthorityScopes - 1);
    public DecisionTimingSnapshot CaptureOnlineDecisionTiming() => decisionTiming?.Capture();
    public float OnlineRegulationSeconds => currentHalfRegulationSeconds;
    public void AdvanceOnlineAuthorityTime(float seconds)
    {
        if (CounterAttack.Online.OnlineRoomSession.IsGuest) return;
        if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
        if (EndHalfPending)
        {
            if (isPauseMenuOpen) return;
            EndHalfSeconds = Mathf.Max(0, EndHalfSeconds - seconds);
            if (EndHalfSeconds <= 0) AnswerEndHalf(false);
            return;
        }
        AdvanceDecisionTiming(seconds);
        AdvanceMatchTime(seconds);
    }
    /// <summary>
    /// For matches between CPUs that answer at once: the match clock runs on as long as a person would have taken. It
    /// stands still whenever the rules stop the clock, and never ends a half by itself.
    /// </summary>
    public void LetClockRunWhileThinking(float seconds)
        => AdvanceMatchTime(Mathf.Min(seconds, GetHalfDurationSeconds() - currentHalfRegulationSeconds - .1f));

    public DecisionTimingService DecisionTiming
    {
        get
        {
            if (decisionTiming == null)
            {
                decisionTiming = new DecisionTimingService();
                decisionTiming.Recorded += (eventName, owner, id) =>
                    RecordGameplayOutcome("decision_timing." + eventName, "decision_timing", eventName,
                        details: new Dictionary<string, string> { ["owner"] = owner, ["decisionId"] = id });
            }
            return decisionTiming;
        }
    }
    public static bool TimingResultBlocked => HeaderChallengePanelController.IsHoldingContinuation
        || DuelResolutionPanelController.IsHoldingContinuation || StoppageActionsPanelController.IsHoldingContinuation;

    public void RefreshDecisionTiming()
    {
        var timing = DecisionTiming;
        if (timingCompletedActions != totalCompletedActions)
        {
            timing.ClearUnresolvedChoices();
            timingCompletedActions = totalCompletedActions;
        }
        timing.HasCommandAuthority = !CounterAttack.Online.OnlineRoomSession.IsGuest;
        bool coinToss = CoinTossPanelController.IsRoomVisible;
        timing.Paused = isPauseMenuOpen || RoomInputOwnership.IntroActive && !coinToss
            || CounterAttack.Online.OnlineRoomSession.Current?.ResumePending == true
            || coinToss && difficulty_level != 3;
        timing.BlockingResult = HeaderChallengePanelController.IsMatchClockHeld
            || DuelResolutionPanelController.IsMatchClockHeld || StoppageActionsPanelController.IsMatchClockHeld;
        timing.AutomaticResult = TimingResultBlocked && !timing.BlockingResult;
        timing.ContinuationInProgress = movementPhaseManager?.isPlayerMoving == true
            || movementPhaseManager?.IsResolvingReposition == true
            || finalThirdManager?.IsTimingMoveInProgress == true;
        // Experienced restart decisions can have a budget while regulation time is stopped.
        // An interrupted live allowance keeps its existing balance.
        timing.GameClockStopped = !isClockRunning || isHalfExpired || isMatchComplete
            || isHalfTimeFlowRunning || isPauseMenuOpen || RoomInputOwnership.IntroActive
            || CoinTossPanelController.IsRoomVisible || IsClockPausedForCurrentState();
        timing.BeginRegistration();
        var r = new DecisionTimingRegistration(this, timing);
        if (coinToss)
        {
            CoinTossPanelController.RegisterRoomTiming(r);
            r.ApplyRoll();
            timing.EndRegistration();
            return;
        }
        r.Scope(nameof(MatchManager), teamInAttack == TeamInAttack.Home);
        bool available = groundBallManager?.isAvailable == true || movementPhaseManager?.isAvailable == true
            || highPassManager?.isAvailable == true || longBallManager?.isAvailable == true || firstTimePassManager?.isAvailable == true;
        bool activated = groundBallManager?.isActivated == true || movementPhaseManager?.isActivated == true
            || highPassManager?.isActivated == true || longBallManager?.isActivated == true || firstTimePassManager?.isActivated == true
            || shotManager?.isActivated == true;
        bool preview = movementPhaseManager?.isActivated == true && !movementPhaseManager.isCommitted
            || groundBallManager?.isActivated == true && groundBallManager.isAwaitingTargetSelection
            || highPassManager?.isActivated == true && highPassManager.isWaitingForConfirmation
            || longBallManager?.isActivated == true && longBallManager.isAwaitingTargetSelection
            || firstTimePassManager?.isActivated == true && firstTimePassManager.isAwaitingTargetSelection
            || shotManager?.isWaitingForShotCommitConfirmation == true;
        bool sharedSelection = difficulty_level < 3 && currentCommittedActionKind == MatchActionKind.None
            && IsStableSaveState(currentState) && (preview || available && !activated)
            && shotManager?.headerManager?.isActivated != true
            && finalThirdManager?.isActivated != true && freeKickManager?.isActivated != true
            && movementPhaseManager?.goalKeeperManager?.IsWaitingForPickupChoice != true;
        r.SharedActionSelection = sharedSelection;
        bool goalKick = currentState == GameState.GoalKick;
        Action fallback = goalKick
            ? groundBallManager?.isAvailable == true ? () => TriggerStandardPass() : null
            : movementPhaseManager?.isAvailable == true ? TriggerMovement : null;
        r.Decision(goalKick ? DecisionKind.GoalKickActionSelection : DecisionKind.SelectNextAction,
            (sharedSelection || available && !activated) && !isMatchComplete && !isHalfTimeFlowRunning,
            fallback: fallback);
        freeKickManager?.RegisterTiming(r);
        penaltyKickManager?.RegisterTiming(r);
        movementPhaseManager?.RegisterTiming(r);
        groundBallManager?.RegisterTiming(r);
        firstTimePassManager?.RegisterTiming(r);
        highPassManager?.RegisterTiming(r);
        longBallManager?.RegisterTiming(r);
        if (timingHeader == null) timingHeader = FindAnyObjectByType<HeaderManager>();
        timingHeader?.RegisterTiming(r);
        shotManager?.RegisterTiming(r);
        looseBallManager?.RegisterTiming(r);
        if (timingThrowIn == null) timingThrowIn = FindAnyObjectByType<ThrowInManager>();
        timingThrowIn?.RegisterTiming(r);
        finalThirdManager?.RegisterTiming(r);
        movementPhaseManager?.goalKeeperManager?.RegisterTiming(r);
        r.Scope(nameof(MatchManager), null);
        r.Roll(this, "stoppage", isWaitingForExtraActionsRoll,
            () => isWaitingForExtraActionsRoll && (IsOnlineAuthorityControlled || stoppageActionsPanel == null || !stoppageActionsPanel.HasSceneBindings || stoppageActionsPanel.IsAwaitingRoll), OnKeyReceived);
        timingRollManager = r.RollManager;
        r.ApplyRoll();
        timing.EndRegistration();
        timing.CurrentLabel = timing.Current?.kind == DecisionKind.SnapshotOrForfeitPace
            && movementPhaseManager?.isActivated == true
            ? movementPhaseManager.isWaitingForSnapshotDecision ? "Snapshot, move or forfeit pace" : "Move or forfeit pace"
            : null;
        if (Application.isEditor || Debug.isDebugBuild) ValidateTimingCoverage();
    }

    public void AdvanceDecisionTiming(float seconds)
    {
        if (EndHalfPending) return;
        RefreshDecisionTiming();
        DecisionTiming.Advance(seconds);
        timingFallbackAppliedThisTick = DecisionTiming.AdvanceFallback(seconds);
        if (timingFallbackAppliedThisTick) RefreshDecisionTiming();
    }

    // Both physical/AI roll handlers and elapsed-time authority enter here. The claimed
    // callback calls the existing manager handler, preserving overrides and continuations.
    public bool TryDispatchTimedRoll(UnityEngine.Object manager, KeyPressData input, Action<KeyPressData> command)
    {
        if (executingTimingRoll || input.isConsumed || (input.key != KeyCode.R && !RollInputOverride.TryParse(input, out _))) return false;
        RefreshDecisionTiming();
        if (!DecisionTiming.HasRollWait || timingRollManager != manager) return false;
        DecisionTiming.SubmitRoll(DecisionTiming.RollId, DecisionTiming.RollOwner,
            () => ExecuteTimingRoll(() => command(input)));
        return true;
    }
    public void ExecuteTimingRoll(Action command)
    {
        executingTimingRoll = true;
        try { command(); }
        finally
        {
            executingTimingRoll = false;
            // The roll may synchronously open a blocking result or the next roll.
            // Refresh before this frame's match-clock tick can credit possession.
            RefreshDecisionTiming();
        }
    }
    private string lastUnclassifiedTimingWait;
    private static readonly Dictionary<Type, System.Reflection.FieldInfo[]> TimingWaitFields = new();
    private void ValidateTimingCoverage()
    {
        if (DecisionTiming.GameClockStopped || DecisionTiming.Current != null || DecisionTiming.HasPendingRoll || TimingResultBlocked || DecisionTiming.Paused
            || movementPhaseManager?.isPlayerMoving == true || movementPhaseManager?.IsResolvingReposition == true
            || freeKickManager?.IsResolvingSetup == true || shotManager?.IsMovingSnapshotBlocker == true
            || movementPhaseManager?.goalKeeperManager?.IsResolvingMove == true)
        { lastUnclassifiedTimingWait = null; return; }
        MonoBehaviour[] managers = {groundBallManager, firstTimePassManager, highPassManager, longBallManager,
            movementPhaseManager, timingHeader, shotManager, looseBallManager, timingThrowIn, freeKickManager, penaltyKickManager};
        foreach (var manager in managers)
        {
            if (manager == null) continue;
            var type = manager.GetType();
            if (!TimingWaitFields.TryGetValue(type, out var fields))
            {
                fields = System.Array.FindAll(type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance),
                    f => f.FieldType == typeof(bool) && (f.Name.StartsWith("isWaiting", StringComparison.OrdinalIgnoreCase) || f.Name.StartsWith("isAwaiting", StringComparison.OrdinalIgnoreCase)));
                TimingWaitFields[type] = fields;
            }
            foreach (var field in fields)
            {
                if (!(bool)field.GetValue(manager)) continue;
                string wait = type.Name + "." + field.Name;
                if (lastUnclassifiedTimingWait != wait) Debug.LogWarning("[DecisionTiming] Awaiting-input state without a ready timing classification: " + wait);
                lastUnclassifiedTimingWait = wait;
                return;
            }
        }
        lastUnclassifiedTimingWait = null;
    }
}
