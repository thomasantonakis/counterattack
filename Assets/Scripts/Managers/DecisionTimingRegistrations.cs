using System;
using System.Linq;
using UnityEngine;

public partial class GroundBallManager
{
    public void RegisterTiming(DecisionTimingRegistration r)
    {
        r.Scope(nameof(GroundBallManager), IsInstructionExpectingHomeTeam());
        r.Decision(isQuickThrow ? DecisionKind.GoalkeeperDistributionTarget : DecisionKind.StandardPassTarget, isActivated && isAwaitingTargetSelection);
        r.Roll(this, "interception", isActivated && isWaitingForDiceRoll, () => isActivated && isWaitingForDiceRoll, OnKeyReceived);
    }
}
public partial class FirstTimePassManager
{
    public void RegisterTiming(DecisionTimingRegistration r)
    {
        r.Scope(nameof(FirstTimePassManager), IsInstructionExpectingHomeTeam());
        r.Decision(DecisionKind.FirstTimePassTarget, isActivated && isAwaitingTargetSelection);
        r.Decision(DecisionKind.FirstTimePassAttackerMovement, isActivated && (isWaitingForAttackerSelection || isWaitingForAttackerMove), movementPhaseManager?.isPlayerMoving != true, fallback: SkipAttackerMovementPhase);
        r.Decision(DecisionKind.FirstTimePassDefenderMovement, isActivated && (isWaitingForDefenderSelection || isWaitingForDefenderMove), movementPhaseManager?.isPlayerMoving != true, fallback: SkipDefenderMovementPhase);
        if(MatchManager.Instance?.IsOnlineAuthorityControlled==true)
        {
            r.Roll(this,"interception",isActivated && isWaitingForDiceRoll,()=>isActivated && isWaitingForDiceRoll,
                ()=>{TryExecuteOnlineFtp(OnlineFtpIntent.Roll);});return;
        }
        r.Roll(this, "interception", isActivated && isWaitingForDiceRoll, () => isActivated && isWaitingForDiceRoll, OnKeyReceived);
    }
}
public partial class HighPassManager
{
    public void RegisterTiming(DecisionTimingRegistration r)
    {
        r.Scope(nameof(HighPassManager), IsInstructionExpectingHomeTeam());
        bool target = isActivated && isWaitingForConfirmation;
        r.Decision(IsDirectGoalKick ? DecisionKind.GoalKickTarget : isGoalkeeperKick ? DecisionKind.GoalkeeperDistributionTarget : DecisionKind.HighPassTarget, target);
        r.Decision(DecisionKind.HighPassAttackerMovement, isActivated && (isWaitingForAttackerSelection || isWaitingForAttackerMove), movementPhaseManager?.isPlayerMoving != true, fallback: lockedAttacker != null ? ForfeitAttackerHighPassMove : null);
        r.Decision(DecisionKind.HighPassDefenderMovement, isActivated && (isWaitingForDefenderSelection || isWaitingForDefenderMove), movementPhaseManager?.isPlayerMoving != true, fallback: ForfeitDefenderHighPassMove);
        r.Decision(DecisionKind.HighPassGoalkeeperRush, isActivated && isWaitingForDefGKChallengeDecision, fallback: r.KeyFallback(OnKeyReceived, KeyCode.X));
        if (MatchManager.Instance?.IsOnlineAuthorityControlled == true)
        {
            void OnlineRoll(string phase,bool waiting,OnlineHighPassIntent intent)=>r.Roll(this,phase,waiting,
                ()=>isActivated && OnlineDecisionStage==phase,()=>{TryExecuteOnlineHighPass(intent);});
            OnlineRoll("accuracy",isWaitingForAccuracyRoll,OnlineHighPassIntent.Accuracy);
            OnlineRoll("direction",isWaitingForDirectionRoll,OnlineHighPassIntent.Direction);
            OnlineRoll("distance",isWaitingForDistanceRoll,OnlineHighPassIntent.Distance);
            return;
        }
        r.Roll(this, "accuracy", isWaitingForAccuracyRoll, () => isActivated && isWaitingForAccuracyRoll, OnKeyReceived);
        r.Roll(this, "direction", isWaitingForDirectionRoll, () => isActivated && isWaitingForDirectionRoll, OnKeyReceived);
        r.Roll(this, "distance", isWaitingForDistanceRoll, () => isActivated && isWaitingForDistanceRoll, OnKeyReceived);
    }
}
public partial class LongBallManager
{
    public void RegisterTiming(DecisionTimingRegistration r)
    {
        r.Scope(nameof(LongBallManager), IsInstructionExpectingHomeTeam());
        r.Decision(DecisionKind.LongBallTarget, isActivated && isAwaitingTargetSelection);
        r.Decision(DecisionKind.LongBallGoalkeeperRush, isActivated && isWaitingForDefLBMove, !isResolvingGkPaceMove, fallback: r.KeyFallback(OnKeyReceived, KeyCode.X));
        if (MatchManager.Instance?.IsOnlineAuthorityControlled == true)
        {
            void OnlineRoll(string phase, bool waiting, OnlineLongBallIntent intent) => r.Roll(this, phase, waiting,
                () => isActivated && OnlineDecisionStage == phase, () => { TryExecuteOnlineLongBall(intent); });
            OnlineRoll("accuracy", isWaitingForAccuracyRoll, OnlineLongBallIntent.Accuracy);
            OnlineRoll("direction", isWaitingForDirectionRoll, OnlineLongBallIntent.Direction);
            OnlineRoll("distance", isWaitingForDistanceRoll, OnlineLongBallIntent.Distance);
            OnlineRoll("interception", isWaitingForInterceptionRoll, OnlineLongBallIntent.Interception);
            return;
        }
        r.Roll(this, "accuracy", isWaitingForAccuracyRoll, () => isActivated && isWaitingForAccuracyRoll, OnKeyReceived);
        r.Roll(this, "direction", isWaitingForDirectionRoll, () => isActivated && isWaitingForDirectionRoll, OnKeyReceived);
        r.Roll(this, "distance", isWaitingForDistanceRoll, () => isActivated && isWaitingForDistanceRoll, OnKeyReceived);
        r.Roll(this, "interception", isWaitingForInterceptionRoll, () => isActivated && isWaitingForInterceptionRoll && !isResolvingLandingInterception, OnKeyReceived);
    }
}
public partial class HeaderManager
{
    public void RegisterTiming(DecisionTimingRegistration r)
    {
        r.Scope(nameof(HeaderManager), IsInstructionExpectingHomeTeam());
        r.Decision(DecisionKind.HighPassAttackingJumpers, isActivated && isWaitingForAttackerSelection, fallback: ApplyAttackingJumpersTimeout);
        r.Decision(DecisionKind.HighPassDefensiveJumpers, isActivated && isWaitingForDefenderSelection, fallback: ApplyDefendingJumpersTimeout);
        r.Decision(DecisionKind.HeaderOrBallControl, isActivated && (isWaitingForControlOrHeaderDecision || isWaitingForControlOrHeaderDecisionDef || iswaitingForChallengeWinnerSelection),
            phase: iswaitingForChallengeWinnerSelection ? "nominate" : "choice", fallback: ApplyHeaderTimeout);
        r.Decision(DecisionKind.HeadedPassOrHeaderAtGoal, isActivated && isWaitingForHeaderAtGoal, fallback: r.KeyFallback(OnKeyReceived, KeyCode.H));
        r.Decision(DecisionKind.HeadedPassTarget, isActivated && isWaitingForHeaderTargetSelection);
        r.Decision(DecisionKind.GoalkeeperPickupOrLeave, isActivated && isWaitingForHeadedBackPassChoice, fallback: () => ChooseHeadedBackPassHands(false));
        if(MatchManager.Instance?.IsOnlineAuthorityControlled==true)
            r.Roll(this,"header",isWaitingForHeaderRoll,()=>isActivated && isWaitingForHeaderRoll && tokenRolling!=null,
                ()=>{TryExecuteOnlineHeader(OnlineHeaderIntent.Roll);});
        else r.Roll(this, "header", isWaitingForHeaderRoll, () => isActivated && isWaitingForHeaderRoll, OnKeyReceived);
        if(MatchManager.Instance?.IsOnlineAuthorityControlled==true)
            r.Roll(this,"control",isWaitingForControlRoll,()=>isActivated && isWaitingForControlRoll,
                ()=>{TryExecuteOnlineHeaderControl(OnlineHeaderControlIntent.Roll);});
        else r.Roll(this, "control", isWaitingForControlRoll, () => isActivated && isWaitingForControlRoll, OnKeyReceived);
        if(MatchManager.Instance?.IsOnlineAuthorityControlled==true)
            r.Roll(this,"interception",OnlineHeaderStage=="interception",()=>isActivated && OnlineHeaderStage=="interception",
                ()=>{TryExecuteOnlineHeader(OnlineHeaderIntent.Interception);});
        else r.Roll(this, "interception", isWaitingForInterceptionRoll, () => isActivated && isWaitingForInterceptionRoll, OnKeyReceived);
        if(MatchManager.Instance?.IsOnlineAuthorityControlled==true)
            r.Roll(this,"backpass",OnlineHeaderStage=="backpass.roll",()=>isActivated && OnlineHeaderStage=="backpass.roll",
                ()=>{TryExecuteOnlineHeader(OnlineHeaderIntent.KeeperCatch);});
        else r.Roll(this, "backpass", isWaitingForHeadedBackPassRoll, () => isActivated && isWaitingForHeadedBackPassRoll, OnKeyReceived);
    }
}
public partial class ShotManager
{
    public void RegisterTiming(DecisionTimingRegistration r)
    {
        r.Scope(nameof(ShotManager), IsInstructionExpectingHomeTeam());
        r.Decision(DecisionKind.SnapshotOrForfeitPace, (isWaitingForSnapshotDecisionFromLoose
            && movementPhaseManager?.isActivated != true) || isWaitingForShotCommitConfirmation, fallback: ApplyShotPreviewTimeout);
        r.Decision(DecisionKind.SnapshotDefenderMovement, isWaitingforBlockerSelection || isWaitingforBlockerMovement, !IsMovingSnapshotBlocker, fallback: ApplySnapshotMovementTimeout);
        r.Decision(shotType == "snapshot" ? DecisionKind.SnapshotGoalLineTarget : DecisionKind.ShotGoalLineTarget, isWaitingForTargetSelection && !IsPenaltyShootoutShot(), fallback: ApplyShotTargetTimeout);
        r.Decision(DecisionKind.QuickThrowOrDistribution, isWaitingForSaveandHoldScenario, fallback: ActivateFinalThirds);
        r.Decision(DecisionKind.GoalkeeperPickupOrLeave, isWaitingForOutsideBoxGKShotDecision, fallback: SelectOutsideBoxGKOutfieldBlock);
        if(MatchManager.Instance?.IsOnlineAuthorityControlled==true)
        {
            r.Roll(this,"block",OnlineShotStage=="block",()=>OnlineShotStage=="block",()=>{TryExecuteOnlineShot(OnlineShotIntent.Block);});
            r.Roll(this,"shot",OnlineShotStage=="roll",()=>OnlineShotStage=="roll",()=>{TryExecuteOnlineShot(OnlineShotIntent.Shoot);});
            r.Roll(this,"save",OnlineShotStage is "header.save" or "save",()=>OnlineShotStage is "header.save" or "save",
                ()=>{TryExecuteOnlineShot(isHeaderAtGoal?OnlineShotIntent.HeaderSave:OnlineShotIntent.Save);});
            r.Roll(this,"handling",OnlineShotStage=="handling",()=>OnlineShotStage=="handling",()=>{TryExecuteOnlineShot(OnlineShotIntent.Handling);});
            return;
        }
        r.Roll(this, "block", isWaitingForBlockDiceRoll, () => isWaitingForBlockDiceRoll, OnKeyReceived);
        r.Roll(this, "shot", isWaitingForShotRoll, () => isWaitingForShotRoll, OnKeyReceived);
        r.Roll(this, "save", isWaitingForGKDiceRoll, () => isWaitingForGKDiceRoll, OnKeyReceived);
        r.Roll(this, "handling", isWaitingforHandlingTest, () => isWaitingforHandlingTest, OnKeyReceived);
    }
}
public partial class LooseBallManager
{
    public void RegisterTiming(DecisionTimingRegistration r)
    {
        r.Scope(nameof(LooseBallManager), IsInstructionExpectingHomeTeam());
        if(MatchManager.Instance?.IsOnlineAuthorityControlled==true)
        {
            void OnlineRoll(string phase,OnlineLooseBallIntent intent)=>r.Roll(this,phase,OnlineDecisionStage==phase,
                ()=>isActivated && OnlineDecisionStage==phase,()=>{TryExecuteOnlineLooseBall(intent);});
            OnlineRoll("direction",OnlineLooseBallIntent.Direction);OnlineRoll("distance",OnlineLooseBallIntent.Distance);OnlineRoll("recovery",OnlineLooseBallIntent.Recovery);
            return;
        }
        r.Roll(this, "direction", isActivated && isWaitingForDirectionRoll, () => isActivated && isWaitingForDirectionRoll, OnKeyReceived);
        r.Roll(this, "distance", isActivated && isWaitingForDistanceRoll, () => isActivated && isWaitingForDistanceRoll, OnKeyReceived);
        r.Roll(this, "interception", isActivated && isWaitingForInterceptionRoll, () => isActivated && isWaitingForInterceptionRoll, OnKeyReceived);
    }
}
public partial class GoalKeeperManager
{
    public void RegisterTiming(DecisionTimingRegistration r)
    {
        r.Scope(nameof(GoalKeeperManager), IsInstructionExpectingHomeTeam());
        r.Decision(consumedBoxMovePenaltyBox != 0 ? DecisionKind.DefensiveBoxMovement : DecisionKind.GoalkeeperMovement, isActivated, !IsResolvingMove, fallback: r.KeyFallback(OnKeyReceived, KeyCode.X));
        r.Decision(DecisionKind.GoalkeeperPickupOrLeave, IsWaitingForPickupChoice, home: pickupKeeper != null ? pickupKeeper.isHomeTeam : null, fallback: r.KeyFallback(OnKeyReceived, KeyCode.F));
    }
}
public partial class ThrowInManager
{
    public void RegisterTiming(DecisionTimingRegistration r)
    {
        r.Scope(nameof(ThrowInManager), awardedTeam == MatchManager.TeamInAttack.Home);
        r.Decision(DecisionKind.ThrowInTakerSelection, isActivated && isWaitingForTakerSelection, !OnlineThrowInMoving, fallback: ApplyThrowerTimeout);
        r.Decision(DecisionKind.ThrowInMovementOrThrow, isActivated && isWaitingForOptionalMovementDecision, fallback: ApplyThrowToFeetTimeout);
        r.Decision(DecisionKind.ThrowInActionSelection, isActivated && isWaitingForThrowTypeSelection, fallback: r.KeyFallback(OnKeyReceived, KeyCode.P));
        r.Decision(DecisionKind.ThrowInTarget, isActivated && (isWaitingForGroundTarget || isWaitingForHeaderTarget));
    }
}
public partial class FreeKickManager
{
    public void RegisterTiming(DecisionTimingRegistration r)
    {
        if (!isActivated) return;
        var state = MatchManager.Instance.currentState;
        r.Scope(nameof(FreeKickManager), IsInstructionExpectingHomeTeam());
        r.Decision(isCornerKick ? DecisionKind.CornerTakerSelection : DecisionKind.FreeKickTakerSelection, isWaitingForKickerSelection, !IsResolvingSetup, fallback: ApplyInitialKickerTimeout);
        bool gk = state == MatchManager.GameState.FreeKickAttGK || state == MatchManager.GameState.FreeKickDefGK1 || state == MatchManager.GameState.FreeKickDefGK2;
        bool defense = IsDefensiveSetupState(state);
        var kind = gk ? DecisionKind.FreeKickGoalkeeperMovement : isCornerKick
            ? defense ? DecisionKind.CornerDefensiveThreeMoves : DecisionKind.CornerAttackingThreeMoves
            : defense ? DecisionKind.FreeKickDefensiveSetup : DecisionKind.FreeKickAttackingSetup;
        r.Decision(kind, isWaitingForSetupPhase || isWaitingforMovement3, !IsResolvingSetup, state.ToString(), fallback: CanForfeitCurrentInstructionPhase() ? r.KeyFallback(OnKeyReceived, KeyCode.X) : null);
        r.Decision(DecisionKind.FreeKickFinalKickerSelection, isWaitingForFinalKickerSelection, !IsResolvingSetup, fallback: ApplyFinalKickerTimeout);
        r.Decision(isCornerKick ? DecisionKind.CornerActionSelection : DecisionKind.FreeKickActionSelection, isWaitingForExecution && !IsExecutionChildManagerActive(), fallback: r.KeyFallback(OnKeyReceived, KeyCode.P));
    }
}
public partial class PenaltyKickManager
{
    public void RegisterTiming(DecisionTimingRegistration r)
    {
        if (!isActivated) return;
        var state = MatchManager.Instance.currentState;
        r.Scope(nameof(PenaltyKickManager), IsInstructionExpectingHomeTeam());
        bool ready = !isMovingToken && !isMovingRequiredSpotToken;
        r.Decision(DecisionKind.PenaltyTakerSelection, isWaitingForKickerSelection, ready, fallback: ApplyPenaltyTakerTimeout);
        r.Decision(state == MatchManager.GameState.PenaltyAtt ? DecisionKind.PenaltyAttackingSetup : DecisionKind.PenaltyDefensiveSetup, isWaitingForSetupPhase, ready, state.ToString(), fallback: OnlinePenaltyCanConfirm ? AttemptToAdvanceSetupPhase : null);
    }
}
public partial class FinalThirdManager
{
    internal bool IsTimingMoveInProgress => isMovingToken;

    private bool IsTimedOutFinalThirdMovement()
    {
        bool goalKick = finalThirdContext == FinalThirdContext.OobGoalKick;
        bool defense = currentTeamMoving == "defense";
        var kind = goalKick ? defense ? DecisionKind.GoalKickDefensiveSetup : DecisionKind.GoalKickAttackingSetup
            : defense ? DecisionKind.FinalThirdDefensiveMovement : DecisionKind.FinalThirdAttackingMovement;
        return MatchManager.Instance?.DecisionTiming.IsExpiredPhaseWithFallback(kind) == true;
    }
    public void RegisterTiming(DecisionTimingRegistration r)
    {
        if (!isActivated) return;
        r.Scope(nameof(FinalThirdManager), IsInstructionExpectingHomeTeam());
        bool goalKick = finalThirdContext == FinalThirdContext.OobGoalKick;
        bool defense = currentTeamMoving == "defense";
        bool takingMoves = isWaitingForTokenSelection || isWaitingForTargetHex || isMovingToken;
        bool betweenMoves = !forfeitWasPressed && !isWaitingForWhatToDo && currentMovableTokens?.Count > 0;
        r.Decision(goalKick ? defense ? DecisionKind.GoalKickDefensiveSetup : DecisionKind.GoalKickAttackingSetup
            : defense ? DecisionKind.FinalThirdDefensiveMovement : DecisionKind.FinalThirdAttackingMovement,
            takingMoves || betweenMoves, takingMoves, phase: thisIsTheSecond.ToString(),
            fallback: CanForfeitCurrentF3Move(false) ? ForfeitTurn : null);
        r.Decision(DecisionKind.QuickThrowOrDistribution, isWaitingForWhatToDo && !isWaitingForSetPieceGoalKickChoice, fallback: GKKick);
        r.Decision(DecisionKind.GoalKickActionSelection, isWaitingForSetPieceGoalKickChoice, fallback: StandardGoalKickPass);
    }
}
public partial class MovementPhaseManager
{
    private bool? timingPhaseAttackIsHome;

    public void RegisterTiming(DecisionTimingRegistration r)
    {
        if (!isActivated) return;
        // A recovery changes teamInAttack before repositioning finishes. The
        // unfinished phase still belongs to its original team until reset.
        bool phaseAttackHome = timingPhaseAttackIsHome ??= r.AttackHome;
        bool? owner = IsInstructionExpectingHomeTeam();
        r.Scope(nameof(MovementPhaseManager), owner);
        bool challenge = isWaitingForTackleDecision || isWaitingForTackleDecisionWithoutMoving || isWaitingForNutmegDecision || isWaitingForNutmegDecisionWithoutMoving || lookingForNutmegVictim;
        bool child = isWaitingForReposition || isWaitingForFoulDecision || isWaitingForGKWallDiveDecision;
        bool ready = !child && !IsResolvingReposition;
        // Every live dribble step offers move/forfeit, even outside snapshot range.
        bool paceChoice = (isWaitingForSnapshotDecision || isDribblerRunning && isAwaitingHexDestination)
            && !isPlayerMoving && !challenge && !child && !IsResolvingReposition
            && goalKeeperManager?.isActivated != true && looseBallManager?.isActivated != true
            && shotManager?.isActivated != true && !isWaitingForInterceptionDiceRoll
            && !isWaitingForTackleRoll && !isWaitingForYellowCardRoll && !isWaitingForInjuryRoll;
        // Keep the team's entire phase registered through token moves, dice and nested decisions.
        r.Decision(DecisionKind.AttackingMovement, isMovementPhaseAttack, ready && (!challenge || owner == phaseAttackHome), home: phaseAttackHome, concurrentWithCurrent: challenge || paceChoice, fallback: !isMovementPhaseDef || GetThrowInDefendersInsideProtectedZone().Count == 0 ? ApplyMovementTimeout : null);
        r.Decision(DecisionKind.DefensiveMovement, isMovementPhaseDef, ready && (!challenge || owner != phaseAttackHome), home: !phaseAttackHome, concurrentWithCurrent: challenge || paceChoice, fallback: !isMovementPhaseDef || GetThrowInDefendersInsideProtectedZone().Count == 0 ? ApplyMovementTimeout : null);
        r.Decision(DecisionKind.AttackingTwoForTwo, isMovementPhase2f2, ready && (!challenge || owner == phaseAttackHome), home: phaseAttackHome, concurrentWithCurrent: challenge || paceChoice, fallback: !isMovementPhaseDef || GetThrowInDefendersInsideProtectedZone().Count == 0 ? ApplyMovementTimeout : null);
        r.Decision(isWaitingForNutmegDecision || isWaitingForNutmegDecisionWithoutMoving || lookingForNutmegVictim ? DecisionKind.StandaloneNutmegDecision : DecisionKind.StandaloneTackleOrStand, challenge, fallback: ApplyGroundChallengeTimeout);
        r.Decision(isNutmegInProgress ? DecisionKind.NutmegReposition : DecisionKind.TackleReposition, isWaitingForReposition, !IsResolvingReposition, fallback: ApplyRepositionTimeout);
        r.Decision(DecisionKind.SnapshotOrForfeitPace, paceChoice, fallback: r.KeyFallback(OnKeyReceived, KeyCode.X));
        r.Decision(DecisionKind.AdvantageOrFreeKick, isWaitingForFoulDecision, fallback: TakeAwardedFoul);
        r.Decision(DecisionKind.GoalkeeperPickupOrLeave, isWaitingForGKWallDiveDecision, fallback: r.KeyFallback(OnKeyReceived, KeyCode.N));
        if(MatchManager.Instance?.IsOnlineAuthorityControlled==true)
            r.Roll(this,"interception",isWaitingForInterceptionDiceRoll,()=>isActivated && isWaitingForInterceptionDiceRoll,
                ()=>{TryExecuteOnlineDribble(OnlineDribbleIntent.Steal);});
        else r.Roll(this, "interception", isWaitingForInterceptionDiceRoll, () => isActivated && isWaitingForInterceptionDiceRoll, OnKeyReceived);
        if(MatchManager.Instance?.IsOnlineAuthorityControlled==true)
            r.Roll(this,"tackle",isWaitingForTackleRoll,()=>isActivated && OnlineGroundDuelStage=="roll",
                ()=>{TryExecuteOnlineGroundDuel(OnlineGroundDuelIntent.Roll);});
        else r.Roll(this, "tackle", isWaitingForTackleRoll, () => isActivated && isWaitingForTackleRoll, OnKeyReceived);
        if(MatchManager.Instance?.IsOnlineAuthorityControlled==true)
        {
            r.Roll(this,"card",isWaitingForYellowCardRoll,()=>OnlineFoulStage=="leniency",()=>{TryExecuteOnlineFoul(OnlineFoulIntent.Leniency);});
            r.Roll(this,"injury",isWaitingForInjuryRoll,()=>OnlineFoulStage=="injury",()=>{TryExecuteOnlineFoul(OnlineFoulIntent.Injury);});
        }
        else
        {
        r.Roll(this, "card", isWaitingForYellowCardRoll, () => isActivated && isWaitingForYellowCardRoll, OnKeyReceived);
        r.Roll(this, "injury", isWaitingForInjuryRoll, () => isActivated && isWaitingForInjuryRoll, OnKeyReceived);
        }
    }
}

public partial class HeaderManager
{
    private IOrderedEnumerable<PlayerToken> OrderTimeoutJumpers(System.Collections.Generic.IEnumerable<PlayerToken> players)
        => players.Where(player => player != null && player.GetCurrentHex() != null)
            .OrderBy(player => HexGridUtils.GetHexStepDistance(ball.GetCurrentHex(), player.GetCurrentHex()))
            .ThenByDescending(player => player.heading)
            .ThenBy(player => player.playerName, StringComparer.Ordinal)
            .ThenBy(player => player.jerseyNumber);

    private void ApplyAttackingJumpersTimeout()
    {
        attackerWillJump.Clear();
        foreach (var player in OrderTimeoutJumpers(attEligibleToHead).Take(2).ToArray())
        {
            AddAttackerToHeaderSelection(player);
            if (!isWaitingForAttackerSelection) return;
        }
        if (attackerWillJump.Count > 0) _ = ConfirmAttackerHeaderSelection();
    }

    private void ApplyDefendingJumpersTimeout()
    {
        defenderWillJump.Clear();
        ConfirmDefenderHeaderSelection();
    }

    private void ApplyHeaderTimeout()
    {
        if (iswaitingForChallengeWinnerSelection)
        {
            var player = OrderTimeoutJumpers(GetChallengeWinnerCandidates()).FirstOrDefault();
            if (player != null) DetermineChallengeWinner(player);
        }
        else if (isWaitingForControlOrHeaderDecisionDef)
        {
            DefenseFreeHeader();
        }
        else
        {
            attackFreeHeader = true;
            _ = StartAttackHeaderSelection();
        }
    }
}

public partial class MovementPhaseManager
{
    private void ApplyRepositionTimeout()
    {
        if (OnlineCanStayAfterDuel)
        {
            TryForfeitWaitingReposition(new KeyPressData(KeyCode.X, false, false, false));
            return;
        }

        var target = repositionHexes.Where(hex => hex != null)
            .OrderBy(hex => hex.coordinates.x).ThenBy(hex => hex.coordinates.z).FirstOrDefault();
        if (target != null) _ = AsyncRepositionTokenToHex(target);
    }

    private bool IsTimedOutTeamMovement()
    {
        var kind = isMovementPhaseDef ? DecisionKind.DefensiveMovement
            : isMovementPhase2f2 ? DecisionKind.AttackingTwoForTwo : DecisionKind.AttackingMovement;
        return MatchManager.Instance?.DecisionTiming.IsExpiredPhaseWithFallback(kind) == true;
    }

    private void ApplyMovementTimeout()
    {
        if (isPlayerMoving) return;
        CommitToAction();
        if (isDribblerRunning)
        {
            bool twoForTwo = isMovementPhase2f2;
            isWaitingForSnapshotDecision = false;
            FinishRunningDribble();
            if (!(twoForTwo ? isMovementPhase2f2 : isMovementPhaseAttack)) return;
        }
        ForfeitTeamMovementPhase();
    }

    private void ApplyGroundChallengeTimeout()
    {
        if (isWaitingForNutmegDecision)
        {
            RecordNutmegChoiceSelected("timeout", "allow_interceptions", IsInstructionExpectingHomeTeam());
            DeclineRunningNutmeg();
        }
        else if (isWaitingForNutmegDecisionWithoutMoving || lookingForNutmegVictim)
        {
            RecordNutmegChoiceSelected("timeout", "allow_interceptions", IsInstructionExpectingHomeTeam());
            CommitToAction();
            isWaitingForNutmegDecisionWithoutMoving = false;
            lookingForNutmegVictim = false;
            isDribblerRunning = true;
            ContinueFromRejectedNutmeg();
        }
        else if (isWaitingForTackleDecisionWithoutMoving && !IsCurrentOutsideBoxGoalkeeperChallengeCandidate())
        {
            isWaitingForTackleDecisionWithoutMoving = false;
        }
        else
        {
            OnKeyReceived(new KeyPressData(KeyCode.N, false, false, false));
        }
    }

}

public partial class ThrowInManager
{
    private void ApplyThrowToFeetTimeout()
    {
        OnKeyReceived(new KeyPressData(KeyCode.T, false, false, false));
        if (isWaitingForThrowTypeSelection) OnKeyReceived(new KeyPressData(KeyCode.P, false, false, false));
    }

    private void ApplyThrowerTimeout()
    {
        var player = GetEligibleThrowersForDecision().Where(token => token != null)
            .OrderBy(token => token.jerseyNumber).FirstOrDefault();
        if (player == null) return;
        if (MatchManager.Instance.IsOnlineAuthorityControlled) TryExecuteOnlineThrowIn(OnlineThrowInIntent.Taker, player);
        else OnClickReceived(player, player.GetCurrentHex());
    }
}

public partial class FreeKickManager
{
    private void ApplyInitialKickerTimeout()
    {
        if (OnlineSetPieceCanSkip)
        {
            OnKeyReceived(new KeyPressData(KeyCode.X, false, false, false));
            return;
        }

        var player = GetEligibleInitialKickersForDecision().Where(OnlineSetPiecePlayer)
            .OrderBy(token => token.jerseyNumber).FirstOrDefault();
        if (player != null) OnClickReceived(player, player.GetCurrentHex());
    }

    private void ApplyFinalKickerTimeout()
    {
        var player = potentialKickers.Where(token => token != null)
            .OrderBy(token => token.jerseyNumber).FirstOrDefault();
        if (player != null) SelectKickerAndAdvance(player);
    }
}

public partial class PenaltyKickManager
{
    private void ApplyPenaltyTakerTimeout()
    {
        var player = GetEligiblePenaltyKickersForDecision().Where(token => token != null)
            .OrderBy(token => token.jerseyNumber).FirstOrDefault();
        if (player != null) OnClickReceived(player, player.GetCurrentHex());
    }
}

public partial class ShotManager
{
    private void ApplySnapshotMovementTimeout()
    {
        if (tokenMoveforDeflection != null) ClearSnapshotBlockerSelection();
        isWaitingforBlockerSelection = false;
        CompleteDefenderMovement();
    }

    private void ApplyShotPreviewTimeout()
    {
        if (isWaitingForSnapshotDecisionFromLoose)
        {
            DeclineCollectedSnapshot();
            return;
        }
        OnKeyReceived(new KeyPressData(KeyCode.X, false, false, false));
        if (!isWaitingForSnapshotDecisionFromLoose && !isActivated && isAvailable
            && MatchManager.Instance.movementPhaseManager?.isAvailable == true)
            MatchManager.Instance.TriggerMovement();
    }

    private void ApplyShotTargetTimeout()
    {
        var paths = GetShotOriginHex()?.ShootingPaths;
        if (paths == null) return;
        var keeper = hexGrid.GetDefendingGK();
        var keeperHex = keeper?.GetCurrentHex();
        var keeperZone = keeperHex?.GetNeighbors(hexGrid);
        var target = OnlineShotTargets.Where(hex => paths[hex] != null).Select(hex =>
        {
            var path = paths[hex];
            var interactions = BuildShotTargetPreviewInteractions(path);
            var save = interactions.FirstOrDefault(i => i.IsGK);
            bool unpenalizedSave = save != null && CalculateGKSavePenalty(keeper,
                HexGridUtils.GetHexStepDistance(keeperHex, save.interactionHex)) == 0;
            int rank = keeperHex != null && path.Contains(keeperHex) ? 0
                : keeperZone != null && path.Any(keeperZone.Contains) ? 1
                : unpenalizedSave ? 2 : save != null ? 3 : 4;
            return (hex, rank, blocks: interactions.Count(i => !i.IsGK), length: path.Count);
        }).OrderBy(choice => choice.rank).ThenByDescending(choice => choice.blocks)
            .ThenByDescending(choice => choice.length).ThenBy(choice => choice.hex.coordinates.x)
            .ThenBy(choice => choice.hex.coordinates.z).Select(choice => choice.hex).FirstOrDefault();
        if (target != null) HandleTargetClick(target);
    }
}
