using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public enum LooseBallSourceType
{
    GroundDeflection,
    HeaderDeflection,
    GoalkeeperHandlingSpill,
    InaccuratePass,
}

public enum LooseBallPresentationContext { Standalone, ShotResolution, GroundDuelResolution }

public partial class LooseBallManager : MonoBehaviour
{
    [Header("Dependencies")]
    public HexGrid hexGrid;
    public Ball ball;
    public OutOfBoundsManager outOfBoundsManager;
    public LongBallManager longBallManager;
    public GroundBallManager groundBallManager;
    public MovementPhaseManager movementPhaseManager;
    public HeaderManager headerManager;
    public FinalThirdManager finalThirdManager;
    public ShotManager shotManager;
    public GoalFlowManager goalFlowManager;
    public GoalKeeperManager goalKeeperManager;
    public HelperFunctions helperFunctions;
    [Header("Flags")]
    public bool isActivated = false;
    public LooseBallPresentationContext PresentationContext { get; private set; }
    private bool allowDeflectionGKBoxMove;
    private bool allowScatterGKBoxMove;
    private int looseBallOriginPenaltyBox;
    // Explicit header-deflection presentation owner, independent of gameplay/shot context.
    private HeaderChallengePanelController headerPresentationOwner;
    // Routing follows the explicit handoff, including while that presentation is suspended/disabled.
    // Visibility must never silently opt a header scatter into the shared panel.
    private bool HasHeaderPresentation => headerPresentationOwner != null;
    private void ReleaseHeaderPresentation()
    {
        headerPresentationOwner?.Cancel(this);
        headerPresentationOwner = null;
    }
    public bool isWaitingForDirectionRoll = false;
    public bool isWaitingForDistanceRoll = false;
    public bool isWaitingForInterceptionRoll = false;
    private bool recoveryUsesSaving;
    private int recoveryModifier;
    public int directionRoll = 240885;
    public int distanceRoll = 0;
    public int interceptionRoll = 0;
    [Header("Important Things")]
    public List<PlayerToken> defendersTriedToIntercept;
    public List<HexCell> path = new List<HexCell>();
    // public HexCell checkedHex = null;
    public PlayerToken causingDeflection;
    public PlayerToken ballHitThisToken;
    public PlayerToken potentialInterceptor;
    private bool nextLooseBallGoalIsPenalty;

    public struct InaccuracyTargetResult
    {
        public HexCell StartHex;
        public HexCell FinalHex;
        public int DirectionIndex;
        public int Distance;

        public bool IsValid => FinalHex != null;
        public bool IsOutOfBounds => FinalHex != null && FinalHex.isOutOfBounds;

        public InaccuracyTargetResult(HexCell startHex, HexCell finalHex, int directionIndex, int distance)
        {
            StartHex = startHex;
            FinalHex = finalHex;
            DirectionIndex = directionIndex;
            Distance = distance;
        }
    }

    private sealed class LooseBallGkCheckpointResult
    {
        public bool GkMoveOffered;
        public bool RecoveredByGoalkeeper;
    }

    private bool IsHeaderLooseBall(LooseBallSourceType sourceType)
    {
        return sourceType == LooseBallSourceType.HeaderDeflection;
    }

    private bool IsGoalkeeperHandlingSpill(LooseBallSourceType sourceType)
    {
        return sourceType == LooseBallSourceType.GoalkeeperHandlingSpill;
    }

    public void MarkNextLooseBallGoalAsPenalty()
    {
        nextLooseBallGoalIsPenalty = true;
    }

    private bool TryHandleLooseBallGoal(HexCell goalHex, PlayerToken deflectingToken)
    {
        if (goalHex == null || goalHex.isInGoal == 0)
        {
            return false;
        }

        bool scoringTeamIsHome = ResolveScoringTeamFromGoalHex(goalHex);
        PlayerToken lastPurposefulTouch = MatchManager.Instance.LastTokenToTouchTheBallOnPurpose;
        PlayerToken scoringToken = ResolveLooseBallScoringToken(scoringTeamIsHome, lastPurposefulTouch, deflectingToken);
        PlayerToken ownGoalToken = ResolveOwnGoalToken(scoringTeamIsHome, deflectingToken, lastPurposefulTouch);
        bool isOwnGoal = ownGoalToken != null && ownGoalToken.isHomeTeam != scoringTeamIsHome;

        if (scoringToken == null)
        {
            Debug.LogError($"Loose ball entered goal at {goalHex.coordinates}, but no scoring token could be identified.");
            return false;
        }

        GoalFlowManager resolvedGoalFlowManager = goalFlowManager != null ? goalFlowManager : FindAnyObjectByType<GoalFlowManager>();
        if (resolvedGoalFlowManager == null)
        {
            Debug.LogError("Loose ball entered goal, but GoalFlowManager is not linked.");
            return false;
        }

        if (isOwnGoal)
        {
            Debug.Log($"Loose ball entered the goal at {goalHex.coordinates} for {(scoringTeamIsHome ? "Home" : "Away")} after an own goal by {ownGoalToken.name}.");
        }
        else if (deflectingToken != null && deflectingToken != scoringToken)
        {
            Debug.Log($"Loose ball entered the goal at {goalHex.coordinates} after a deflection by {deflectingToken.name}. Awarding the goal to {scoringToken.name}.");
        }
        else
        {
            Debug.Log($"Loose ball entered the goal at {goalHex.coordinates}. Awarding the goal to {scoringToken.name}.");
        }

        if (nextLooseBallGoalIsPenalty)
        {
            MatchManager.Instance.MarkNextGoalAsPenalty();
            nextLooseBallGoalIsPenalty = false;
        }

        if (isOwnGoal)
        {
            MatchManager.Instance.gameData.gameLog.LogOwnGoal(ownGoalToken, scoringTeamIsHome);
        }
        else
        {
            MatchManager.Instance.gameData.gameLog.LogEvent(scoringToken, MatchManager.ActionType.GoalScored);
        }

        MatchManager.Instance.ClearHangingPass();
        MatchManager.Instance.SetLastToken(scoringToken);
        if (movementPhaseManager != null && movementPhaseManager.isActivated)
        {
            movementPhaseManager.EndMovementPhase(false);
            movementPhaseManager.EndMovementPhase(false);
        }

        resolvedGoalFlowManager.StartGoalFlow(isOwnGoal ? ownGoalToken : scoringToken, goalHex, scoringTeamIsHome, isOwnGoal);
        return true;
    }

    private bool ResolveScoringTeamFromGoalHex(HexCell goalHex)
    {
        int homeAttackingGoalSide = MatchManager.Instance.homeTeamDirection == MatchManager.TeamAttackingDirection.LeftToRight ? 1 : -1;
        return goalHex.isInGoal == homeAttackingGoalSide;
    }

    private PlayerToken ResolveLooseBallScoringToken(bool scoringTeamIsHome, PlayerToken lastPurposefulTouch, PlayerToken deflectingToken)
    {
        if (lastPurposefulTouch != null && lastPurposefulTouch.isHomeTeam == scoringTeamIsHome)
        {
            return lastPurposefulTouch;
        }

        if (deflectingToken != null && deflectingToken.isHomeTeam == scoringTeamIsHome)
        {
            return deflectingToken;
        }

        return FindAnyTokenForTeam(scoringTeamIsHome);
    }

    private PlayerToken ResolveOwnGoalToken(bool scoringTeamIsHome, PlayerToken deflectingToken, PlayerToken lastPurposefulTouch)
    {
        if (deflectingToken != null && deflectingToken.isHomeTeam != scoringTeamIsHome)
        {
            return deflectingToken;
        }

        if (lastPurposefulTouch != null && lastPurposefulTouch.isHomeTeam != scoringTeamIsHome)
        {
            return lastPurposefulTouch;
        }

        return null;
    }

    private PlayerToken FindAnyTokenForTeam(bool isHomeTeam)
    {
        return MatchManager.Instance?.playerTokenManager?.allTokens
            ?.FirstOrDefault(token => token != null && token.isHomeTeam == isHomeTeam);
    }

    private static HexCell FindFirstGoalHexInPath(List<HexCell> path)
    {
        if (path == null)
        {
            return null;
        }

        foreach (HexCell hex in path)
        {
            if (hex != null && hex.isInGoal != 0)
            {
                return hex;
            }
        }

        return null;
    }

    private string ResolveOutOfBoundsSource(PlayerToken lastTouchToken)
    {
        if (lastTouchToken == null)
        {
            return "inaccuracy";
        }

        bool attackingTeamTouched = MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home
            ? lastTouchToken.isHomeTeam
            : !lastTouchToken.isHomeTeam;

        return attackingTeamTouched ? "inaccuracy" : "defendertouch";
    }

    private bool ShouldAllowTokenImpactOnHex(LooseBallSourceType sourceType, int pathIndex, int pathCount)
    {
        if (sourceType == LooseBallSourceType.InaccuratePass)
        {
            return false;
        }

        if (IsHeaderLooseBall(sourceType))
        {
            return pathIndex == pathCount - 1;
        }

        return true;
    }

    private bool ShouldAllowInterceptionOnHex(LooseBallSourceType sourceType, int pathIndex, int pathCount)
    {
        if (sourceType == LooseBallSourceType.InaccuratePass)
        {
            return false;
        }

        if (IsHeaderLooseBall(sourceType))
        {
            return pathIndex == pathCount - 1;
        }

        return true;
    }

    private bool ShouldExtendPastJumpedToken(LooseBallSourceType sourceType)
    {
        return IsHeaderLooseBall(sourceType);
    }

    private bool ShouldClearPreviousChainOnCollection(LooseBallSourceType sourceType)
    {
        return sourceType != LooseBallSourceType.InaccuratePass;
    }

    private static bool ShouldOfferShortGroundBallAfterAttackerPickup(LooseBallSourceType sourceType, bool allowGKBoxMove)
    {
        return sourceType == LooseBallSourceType.GoalkeeperHandlingSpill
            || (sourceType == LooseBallSourceType.GroundDeflection && !allowGKBoxMove);
    }

    private static string ResolveOffsideLooseBallSource(LooseBallSourceType sourceType)
    {
        return sourceType switch
        {
            LooseBallSourceType.GroundDeflection => "shot_deflection",
            LooseBallSourceType.GoalkeeperHandlingSpill => "goalkeeper_spill",
            LooseBallSourceType.InaccuratePass => "inaccurate_pass_loose_ball",
            _ => "loose_ball_collection",
        };
    }

    private bool IsTokenUnavailableForLooseBall(PlayerToken token, HashSet<PlayerToken> headerShotJumpers = null)
    {
        return token == null
            || (headerShotJumpers != null && headerShotJumpers.Contains(token))
            || (MatchManager.Instance != null && !MatchManager.Instance.CanTokenCollectHangingPass(token))
            || movementPhaseManager.stunnedTokens.Contains(token)
            || movementPhaseManager.stunnedforNext.Contains(token)
            || headerManager.defenderWillJump.Contains(token)
            || headerManager.attackerWillJump.Contains(token);
    }

    private void AssignLooseBallReceiver(PlayerToken token, LooseBallSourceType sourceType)
    {
        MatchManager.Instance.ClearOffsideForLegalCollection(token, "loose_ball_collection");
        if (ShouldClearPreviousChainOnCollection(sourceType))
        {
            MatchManager.Instance.SetLastTokenFromLooseBall(token);
            return;
        }

        MatchManager.Instance.ApplyBallCollectionOwnership(token);
    }

    private IEnumerator MoveLooseBallToHex(HexCell targetHex, LooseBallSourceType sourceType, bool allowGKBoxMove)
    {
        if (allowGKBoxMove) SuspendHeaderPresentationForGoalkeeper();
        yield return StartCoroutine(groundBallManager.HandleGroundBallMovement(targetHex, allowGKBoxMove: allowGKBoxMove));
    }

    private IEnumerator MoveToSuccessfulLooseBallInterceptor(PlayerToken receiver, HexCell recoveryHex)
    {
        MatchManager.Instance.ClearHangingPass();
        MatchManager.Instance.SetLastTokenFromLooseBall(receiver);
        // This successful recovery is now a purposeful touch by the new attack.
        MatchManager.Instance.ChangePossession();
        yield return StartCoroutine(groundBallManager.HandleGroundBallMovement(recoveryHex));
        MatchManager.Instance.UpdatePossessionAfterPass(recoveryHex);
    }

    private IEnumerator MoveLooseBallUntilGKBoxMove(HexCell targetHex)
    {
        SuspendHeaderPresentationForGoalkeeper();
        if (ball == null)
        {
            Debug.LogError("LooseBallManager cannot move the ball to the defensive GK checkpoint because Ball is not linked.");
            yield break;
        }

        yield return StartCoroutine(ball.MoveToCell(targetHex, null, true, stopAfterGKBoxMove: true));
    }

    private bool IsOpponentPenaltyBoxForCurrentPurposefulTouch(HexCell hex)
    {
        if (hex == null || hex.isInPenaltyBox == 0 || MatchManager.Instance == null)
        {
            return false;
        }

        PlayerToken lastPurposefulTouch = MatchManager.Instance.LastTokenToTouchTheBallOnPurpose;
        if (lastPurposefulTouch == null || !lastPurposefulTouch.isAttacker)
        {
            return false;
        }

        MatchManager.TeamAttackingDirection attackingDirection = lastPurposefulTouch.isHomeTeam
            ? MatchManager.Instance.homeTeamDirection
            : MatchManager.Instance.awayTeamDirection;

        return (attackingDirection == MatchManager.TeamAttackingDirection.LeftToRight && hex.isInPenaltyBox == 1)
            || (attackingDirection == MatchManager.TeamAttackingDirection.RightToLeft && hex.isInPenaltyBox == -1);
    }

    private HexCell FindFirstOpponentPenaltyBoxHex(List<HexCell> movementPath)
    {
        if (movementPath == null)
        {
            return null;
        }

        return movementPath.FirstOrDefault(IsOpponentPenaltyBoxForCurrentPurposefulTouch);
    }

    private bool ShouldOfferLooseBallGKBoxMove(PlayerToken startingToken, LooseBallSourceType sourceType, List<HexCell> movementPath)
    {
        if (!allowScatterGKBoxMove || startingToken == null
            || (sourceType != LooseBallSourceType.GroundDeflection && sourceType != LooseBallSourceType.HeaderDeflection))
        {
            return false;
        }
        HexCell destination = movementPath?.LastOrDefault(hex => hex != null);
        if (ball == null || !IsOpponentPenaltyBoxForCurrentPurposefulTouch(destination))
        {
            return false;
        }
        // Initial attraction to the deflector is setup for the rolls, not the
        // loose-ball entry decision. Preserve its original box for this check.
        return looseBallOriginPenaltyBox != destination.isInPenaltyBox
            || ball.GetCurrentHex()?.isInPenaltyBox != destination.isInPenaltyBox;
    }

    private bool ShouldOfferPreRollGKBoxMove(PlayerToken startingToken, LooseBallSourceType sourceType, bool allowGKBoxMove)
    {
        if (!allowGKBoxMove || !allowDeflectionGKBoxMove)
        {
            return false;
        }

        if (sourceType != LooseBallSourceType.GroundDeflection || startingToken == null || startingToken.IsGoalKeeper)
        {
            return false;
        }

        if (hexGrid == null || ball == null || hexGrid.CheckPenaltyBox(ball.transform.position) != 0)
        {
            return false;
        }

        return IsOpponentPenaltyBoxForCurrentPurposefulTouch(startingToken.GetCurrentHex());
    }

    private List<HexCell> GetRemainingLooseBallPathFromCurrentBallHex(List<HexCell> movementPath)
    {
        if (movementPath == null)
        {
            return new List<HexCell>();
        }

        List<HexCell> validPath = movementPath.Where(hex => hex != null).ToList();
        HexCell currentBallHex = ball != null ? ball.GetCurrentHex() : null;
        int currentIndex = currentBallHex != null ? validPath.IndexOf(currentBallHex) : -1;
        return currentIndex >= 0
            ? validPath.Skip(currentIndex).ToList()
            : validPath;
    }

    private bool TryFindDefendingGkDirectPickupHex(List<HexCell> movementPath, PlayerToken defendingGk, out HexCell pickupHex)
    {
        pickupHex = null;
        HexCell gkHex = defendingGk != null ? defendingGk.GetCurrentHex() : null;
        if (gkHex == null || movementPath == null)
        {
            return false;
        }

        pickupHex = movementPath.FirstOrDefault(hex => hex == gkHex);
        return pickupHex != null;
    }

    private bool TryFindDefendingGkInterceptionHex(List<HexCell> movementPath, PlayerToken defendingGk, out HexCell interceptionHex)
    {
        interceptionHex = null;
        HexCell gkHex = defendingGk != null ? defendingGk.GetCurrentHex() : null;
        if (gkHex == null || movementPath == null)
        {
            return false;
        }

        foreach (HexCell hex in movementPath)
        {
            if (hex == null || hex.isAttackOccupied || hex.isDefenseOccupied)
            {
                continue;
            }

            if (hex.GetNeighbors(hexGrid).Contains(gkHex))
            {
                interceptionHex = hex;
                return true;
            }
        }

        return false;
    }

    /// <summary>After the last shot of the half nobody moves or chooses any more. Ending this phase brings the whistle.</summary>
    private bool LooseBallEndsTheHalf => (shotManager != null ? shotManager : MatchManager.Instance?.shotManager)?.DeferredShotEndsTheHalf == true;

    private void ResolveDefensiveLooseBallRecovery(PlayerToken recoveringToken, HexCell recoveryHex)
    {
        if (recoveringToken == null || recoveryHex == null)
        {
            Debug.LogError("Cannot resolve defensive loose-ball recovery with a null token or recovery hex.");
            return;
        }

        MatchManager.Instance.gameData.gameLog.LogEvent(
            recoveringToken,
            MatchManager.ActionType.BallRecovery,
            connectedToken: MatchManager.Instance.LastTokenToTouchTheBallOnPurpose,
            recoveryType: MatchManager.Instance.hangingPassType
        );
        MatchManager.Instance.ClearHangingPass();
        MatchManager.Instance.SetLastTokenFromLooseBall(recoveringToken);
        MatchManager.Instance.ChangePossession();
        MatchManager.Instance.UpdatePossessionAfterPass(recoveryHex);
        if (movementPhaseManager != null)
        {
            movementPhaseManager.EndMovementPhase(false);
        }
        if (!LooseBallEndsTheHalf) MatchManager.Instance.BroadcastDefensiveRecoveryOutcome(recoveringToken, recoveryHex);
    }

    private IEnumerator OfferDefendingGKMoveAndRecoveryAfterInterceptions(
        PlayerToken startingToken,
        LooseBallSourceType sourceType,
        List<HexCell> movementPath,
        bool gkMoveAlreadyOffered,
        LooseBallGkCheckpointResult result)
    {
        if (result == null)
        {
            yield break;
        }

        result.GkMoveOffered = gkMoveAlreadyOffered;
        result.RecoveredByGoalkeeper = false;

        if (gkMoveAlreadyOffered || !ShouldOfferLooseBallGKBoxMove(startingToken, sourceType, movementPath))
        {
            yield break;
        }

        HexCell firstBoxHex = FindFirstOpponentPenaltyBoxHex(movementPath);
        HexCell movementTargetHex = movementPath != null ? movementPath.LastOrDefault(hex => hex != null) : null;
        if (firstBoxHex == null || movementTargetHex == null)
        {
            yield break;
        }

        GoalKeeperManager boxMoveManager = goalKeeperManager != null
            ? goalKeeperManager : FindAnyObjectByType<GoalKeeperManager>();
        if (boxMoveManager == null || !boxMoveManager.TryStartGKMoveForPenaltyBox(
            movementTargetHex.isInPenaltyBox, movementTargetHex, out PlayerToken defendingGk)) yield break;
        SuspendHeaderPresentationForGoalkeeper();
        Debug.Log($"Loose-ball destination {movementTargetHex.coordinates} is in the defending box. Offering the GK move before the ball starts moving.");
        yield return StartCoroutine(boxMoveManager.HandleGKFreeMove());
        result.GkMoveOffered = true;
        if (defendingGk == null)
        {
            yield break;
        }

        List<HexCell> remainingPath = GetRemainingLooseBallPathFromCurrentBallHex(movementPath);
        if (TryFindDefendingGkDirectPickupHex(remainingPath, defendingGk, out HexCell pickupHex))
        {
            Debug.Log($"{defendingGk.name} moved directly onto the loose-ball path at {pickupHex.coordinates} and picks it up.");
            yield return StartCoroutine(MoveLooseBallToHex(pickupHex, sourceType, allowGKBoxMove: false));
            MatchManager.Instance.gameData.gameLog.LogExpectedRecovery(
                defendingGk, 1f,
                connectedToken: MatchManager.Instance.LastTokenToTouchTheBallOnPurpose,
                recoveryType: MatchManager.Instance.hangingPassType);
            ResolveDefensiveLooseBallRecovery(defendingGk, pickupHex);
            result.RecoveredByGoalkeeper = true;
            yield break;
        }

        GoalKeeperManager resolvedGoalKeeperManager = goalKeeperManager != null
            ? goalKeeperManager
            : FindAnyObjectByType<GoalKeeperManager>();
        if (resolvedGoalKeeperManager != null)
        {
            goalKeeperManager = resolvedGoalKeeperManager;
        }

        if (resolvedGoalKeeperManager != null
            && resolvedGoalKeeperManager.TryFindFirstGoalkeeperWallHexOnPath(
                remainingPath,
                defendingGk,
                includeGoalkeeperHex: false,
                out HexCell wallSaveHex,
                out _,
                out int wallSavingPenalty))
        {
            potentialInterceptor = defendingGk;
            Debug.Log($"{defendingGk.name} can dive from the GK Wall at {wallSaveHex.coordinates} after the GK free move. Press [R] to roll.");
            MatchManager.Instance.gameData.gameLog.LogEvent(defendingGk, MatchManager.ActionType.SaveAttempt);

            isWaitingForInterceptionRoll = true;
            BeginRecoveryPresentation(useSaving: true, modifier: wallSavingPenalty);
            while (isWaitingForInterceptionRoll)
            {
                yield return null;
            }

            int savingTotal = GameplayScore.Total(defendingGk.saving, interceptionRoll, wallSavingPenalty);
            if (interceptionRoll == 6 || savingTotal >= 10)
            {
                Debug.Log($"{defendingGk.name} successfully catches the loose ball from the GK Wall.");
                yield return StartCoroutine(MoveLooseBallToHex(wallSaveHex, sourceType, allowGKBoxMove: false));
                yield return StartCoroutine(resolvedGoalKeeperManager.ResolveGoalkeeperSaveAndHold(defendingGk, wallSaveHex, "gkWall"));
                result.RecoveredByGoalkeeper = true;
                yield break;
            }

            Debug.Log($"{defendingGk.name} failed the GK Wall loose-ball save.");
            defendersTriedToIntercept.Add(defendingGk);
        }

        if (!TryFindDefendingGkInterceptionHex(remainingPath, defendingGk, out HexCell interceptionHex))
        {
            yield break;
        }

        potentialInterceptor = defendingGk;
        Debug.Log($"{defendingGk.name} can intercept the loose ball after the GK free move near {interceptionHex.coordinates}.");
        MatchManager.Instance.gameData.gameLog.LogExpectedRecovery(
            defendingGk,
            ExpectedStatsCalculator.CalculateRecoveryProbability(defendingGk.saving),
            connectedToken: MatchManager.Instance.LastTokenToTouchTheBallOnPurpose,
            recoveryType: MatchManager.Instance.hangingPassType);
        MatchManager.Instance.gameData.gameLog.LogEvent(defendingGk, MatchManager.ActionType.InterceptionAttempt);

        isWaitingForInterceptionRoll = true;
        BeginRecoveryPresentation();
        while (isWaitingForInterceptionRoll)
        {
            yield return null;
        }

        if (CurrentRecoverySucceeds())
        {
            HexCell gkHex = defendingGk.GetCurrentHex();
            Debug.Log($"{defendingGk.name} successfully intercepted the loose ball after the GK free move.");
            yield return StartCoroutine(MoveLooseBallToHex(gkHex, sourceType, allowGKBoxMove: false));
            ResolveDefensiveLooseBallRecovery(defendingGk, gkHex);
            result.RecoveredByGoalkeeper = true;
        }
        else
        {
            Debug.Log($"{defendingGk.name} failed to intercept the loose ball after the GK free move.");
            defendersTriedToIntercept.Add(defendingGk);
        }
    }

    private void OnEnable()
    {
        GameInputManager.OnClick += OnClickReceived;
        GameInputManager.OnKeyPress += OnKeyReceived;
    }

    private void OnDisable()
    {
        ReleaseHeaderPresentation();
        DuelResolutionPanelController.Instance?.ForgetLooseBallPresentation(this);
        GameInputManager.OnClick -= OnClickReceived;
        GameInputManager.OnKeyPress -= OnKeyReceived;
    }

    private void OnClickReceived(PlayerToken token, HexCell hex)
    {
        if (!isActivated) return;
    }

    private void OnKeyReceived(KeyPressData keyData)
    {
        if (MatchManager.Instance?.TryDispatchTimedRoll(this, keyData, OnKeyReceived) == true) return;
        if (keyData.isConsumed) return;
        if (!isActivated) return;
        bool hasRollOverride = RollInputOverride.TryParse(keyData, out RollInputOverride rollOverride);
        if (isWaitingForDirectionRoll && (keyData.key == KeyCode.R || hasRollOverride))
        {
            PerformDirectionRoll(hasRollOverride ? rollOverride : null);
            keyData.Consume(nameof(LooseBallManager));
            return;
        }
        if (isWaitingForDistanceRoll && (keyData.key == KeyCode.R || hasRollOverride))
        {
            PerformDistanceRoll(hasRollOverride ? rollOverride : null);
            keyData.Consume(nameof(LooseBallManager));
            return;
        }
        if (isWaitingForInterceptionRoll && (keyData.key == KeyCode.R || hasRollOverride))
        {
            PerformInterceptionRoll(hasRollOverride ? rollOverride : null);
            keyData.Consume(nameof(LooseBallManager));
            return;
        }
    }

    public string TranslateRollToDirection(int direction)
    {
        switch (direction)
        {
          case 0:
            return "South";
          case 1:
            return "SouthWest";
          case 2:
            return "NorthWest";
          case 3:
            return "North";
          case 4:
            return "NorthEast";
          case 5:
            return "SouthEast";
          default:
            return "Invalid direction";  // This should never Happen
        }
    }

    public InaccuracyTargetResult CalculateFinalInaccuracyTarget(HexCell startHex, int directionIndex, int distance)
    {
        HexCell finalHex = CalculateDirectionalTarget(startHex, directionIndex, distance);
        return new InaccuracyTargetResult(startHex, finalHex, directionIndex, distance);
    }

    public HexCell CalculateDirectionalTarget(HexCell startHex, int directionIndex, int distance)
    {
        if (startHex == null)
        {
            Debug.LogWarning("Cannot calculate inaccuracy target from a null start hex.");
            return null;
        }

        if (hexGrid == null)
        {
            Debug.LogError("LooseBallManager has no HexGrid linked.");
            return null;
        }

        if (directionIndex < 0 || directionIndex > 5)
        {
            Debug.LogWarning($"Invalid inaccuracy direction index: {directionIndex}");
            return null;
        }

        if (distance < 0)
        {
            Debug.LogWarning($"Invalid inaccuracy distance: {distance}");
            return null;
        }

        Vector3Int currentPosition = startHex.coordinates;
        for (int i = 0; i < distance; i++)
        {
            HexCell currentHex = hexGrid.GetHexCellAt(currentPosition);
            if (currentHex == null)
            {
                Debug.LogWarning($"Inaccuracy path left the known grid at {currentPosition}.");
                return null;
            }

            Vector2Int[] directionVectors = currentHex.GetDirectionVectors();
            Vector2Int direction2D = directionVectors[directionIndex];
            currentPosition = new Vector3Int(currentPosition.x + direction2D.x, 0, currentPosition.z + direction2D.y);
        }

        HexCell finalHex = hexGrid.GetHexCellAt(currentPosition);
        if (finalHex == null)
        {
            Debug.LogWarning($"Final inaccuracy target is outside the known grid at {currentPosition}.");
        }

        return finalHex;
    }

    public void PerformDirectionRoll(int? rigroll = null)
    {
        RollInputOverride? rollOverride = rigroll.HasValue
            ? new RollInputOverride
            {
                hasOverride = true,
                roll = rigroll.Value,
                isJackpot = false
            }
            : null;
        PerformDirectionRoll(rollOverride);
    }

    public void PerformDirectionRoll(RollInputOverride? rollOverride)
    {
        StartCoroutine(PresentDirectionRoll(rollOverride));
    }

    private IEnumerator PresentDirectionRoll(RollInputOverride? rollOverride)
    {
        int version=onlineLoosePhaseVersion;
        // directionRoll = 0; // S  : PerformDirectionRoll(1)
        // directionRoll = 1; // SW : PerformDirectionRoll(2)
        // directionRoll = 2; // NW : PerformDirectionRoll(3)
        // directionRoll = 3; // N  : PerformDirectionRoll(4)
        // directionRoll = 4; // NE : PerformDirectionRoll(5)
        // directionRoll = 5; // SE : PerformDirectionRoll(6)
        GameplayDiceRollResult diceResult = MatchManager.Instance.ResolveGameplayDiceRoll(
            "loose_ball_direction",
            rollOverride,
            jackpotEnabled: false,
            actor: causingDeflection,
            sourceHex: ball.GetCurrentHex());
        int roll = diceResult.roll;
        directionRoll = roll - 1;
        if (HasHeaderPresentation)
            yield return headerPresentationOwner.ResolveScatter(this, diceResult, TranslateRollToDirection(directionRoll), true);
        else if (!HasHeaderPresentation)
            yield return SingleRollResolutionPresentation.ResolveLooseBall(this, diceResult, TranslateRollToDirection(directionRoll), true);
        if(!IsLoosePhaseCurrent(version))yield break;
        isWaitingForDirectionRoll = false;
    }

    public void PerformDistanceRoll(int? rigroll = null)
    {
        RollInputOverride? rollOverride = rigroll.HasValue
            ? new RollInputOverride
            {
                hasOverride = true,
                roll = rigroll.Value,
                isJackpot = false
            }
            : null;
        PerformDistanceRoll(rollOverride);
    }

    public void PerformDistanceRoll(RollInputOverride? rollOverride)
    {
        StartCoroutine(PresentDistanceRoll(rollOverride));
    }

    private IEnumerator PresentDistanceRoll(RollInputOverride? rollOverride)
    {
        int version=onlineLoosePhaseVersion;
        GameplayDiceRollResult diceResult = MatchManager.Instance.ResolveGameplayDiceRoll(
            "loose_ball_distance",
            rollOverride,
            jackpotEnabled: false,
            actor: causingDeflection,
            sourceHex: ball.GetCurrentHex(),
            details: new Dictionary<string, string>
            {
                ["directionIndex"] = directionRoll.ToString()
            });
        distanceRoll = diceResult.roll;
        if (HasHeaderPresentation)
            yield return headerPresentationOwner.ResolveScatter(this, diceResult, $"{distanceRoll} hexes", false);
        else if (!HasHeaderPresentation)
            yield return SingleRollResolutionPresentation.ResolveLooseBall(this, diceResult, $"{distanceRoll} hexes", false,
                continueWithMovement: PresentationContext is LooseBallPresentationContext.ShotResolution
                    or LooseBallPresentationContext.GroundDuelResolution);
        // Shot scatters continue immediately and retain the panel for recovery.
        // External GK movement temporarily suspends the shared modal when needed.
        if(!IsLoosePhaseCurrent(version))yield break;
        isWaitingForDistanceRoll = false;
    }
    
    public void PerformInterceptionRoll(int? rigroll = null)
    {
        RollInputOverride? rollOverride = rigroll.HasValue
            ? new RollInputOverride
            {
                hasOverride = true,
                roll = rigroll.Value,
                isJackpot = false
            }
            : null;
        PerformInterceptionRoll(rollOverride);
    }

    public void PerformInterceptionRoll(RollInputOverride? rollOverride)
    {
        StartCoroutine(PresentInterceptionRoll(rollOverride));
    }

    private void BeginRecoveryPresentation(bool useSaving = false, int modifier = 0)
    {
        useSaving |= potentialInterceptor != null && potentialInterceptor.IsGoalKeeper;
        recoveryUsesSaving = useSaving;
        recoveryModifier = modifier;
        if (HasHeaderPresentation)
            headerPresentationOwner.BeginRecovery(this, potentialInterceptor, useSaving, modifier);
        else
            DuelResolutionPanelController.Instance?.BeginLooseBallRecovery(this,
                () => isWaitingForInterceptionRoll, potentialInterceptor, useSaving, modifier);
    }

    private bool CurrentRecoverySucceeds()
        => potentialInterceptor != null && (interceptionRoll == 6
            || interceptionRoll + (recoveryUsesSaving ? potentialInterceptor.saving : potentialInterceptor.tackling)
                + recoveryModifier >= 10);

    private IEnumerator PresentInterceptionRoll(RollInputOverride? rollOverride)
    {
        int version=onlineLoosePhaseVersion;
        GameplayDiceRollResult diceResult = MatchManager.Instance.ResolveGameplayDiceRoll(
            "loose_ball_interception",
            rollOverride,
            actor: potentialInterceptor,
            sourceHex: ball.GetCurrentHex(),
            details: new Dictionary<string, string>
            {
                ["directionIndex"] = directionRoll.ToString(),
                ["distanceRoll"] = distanceRoll.ToString(),
                ["recoveryAttribute"] = (recoveryUsesSaving ? potentialInterceptor.saving : potentialInterceptor.tackling).ToString(),
                ["recoveryModifier"] = recoveryModifier.ToString()
            });
        interceptionRoll = diceResult.roll;
        // The presentation uses the attribute selected by the actual recovery branch.
        if (HasHeaderPresentation && potentialInterceptor != null)
            yield return headerPresentationOwner.ResolveRecovery(this, diceResult, CurrentRecoverySucceeds());
        else if (!HasHeaderPresentation && potentialInterceptor != null)
        {
            var panel = DuelResolutionPanelController.Instance;
            if (panel != null) yield return panel.ResolveLooseBallRecovery(this, diceResult, CurrentRecoverySucceeds());
        }
        if(!IsLoosePhaseCurrent(version))yield break;
        isWaitingForInterceptionRoll = false;
    }

    private int GetRollValueWithoutJackpot(RollInputOverride? rollOverride, int returnedRoll)
    {
        if (!rollOverride.HasValue || !rollOverride.Value.hasOverride)
        {
            return returnedRoll;
        }

        return rollOverride.Value.isJackpot ? 6 : rollOverride.Value.roll;
    }

    public IEnumerator ResolveLooseBall(PlayerToken startingToken, LooseBallSourceType sourceType, bool allowGKBoxMove = true,
        LooseBallPresentationContext presentationContext = LooseBallPresentationContext.Standalone,
        HeaderChallengePanelController presentationOwner = null, bool isHeaderShotContinuation = false,
        bool isTiedGoalkeeperSave = false)
    {
        int version=++onlineLoosePhaseVersion;
        // Keep the aerial participants unavailable throughout this save/spill continuation,
        // even if another phase clears the HeaderManager's nomination lists.
        HashSet<PlayerToken> headerShotJumpers = isHeaderShotContinuation
            ? new HashSet<PlayerToken>(headerManager.attackerWillJump.Concat(headerManager.defenderWillJump))
            : null;
        PresentationContext = presentationContext;
        looseBallOriginPenaltyBox = ball.GetCurrentHex()?.isInPenaltyBox ?? 0;
        allowScatterGKBoxMove = allowGKBoxMove && !IsGoalkeeperHandlingSpill(sourceType);
        headerPresentationOwner = sourceType == LooseBallSourceType.HeaderDeflection ? presentationOwner : null;
        isActivated = true;
        causingDeflection = startingToken; // TODO: I think this is redundant
        MatchManager.Instance.ClearPendingLooseBallCollectionReset();
        Debug.Log($"Loose Ball Resolution triggered by {startingToken.name} with resolution type: {sourceType}");
        path.Clear();
        PlayerToken lastPurposefulTouchBeforeLooseBall = MatchManager.Instance.LastTokenToTouchTheBallOnPurpose;
        if (IsGoalkeeperHandlingSpill(sourceType) && startingToken.IsGoalKeeper)
        {
            MatchManager.Instance.SetLastToken(startingToken);
        }

        // Only blocked shots can offer the move during initial attraction.
        // Tackle/header loose balls are assessed after direction and distance.
        bool allowGKBoxMoveForLooseBallMovement = allowGKBoxMove
            && sourceType == LooseBallSourceType.GroundDeflection
            && presentationContext == LooseBallPresentationContext.ShotResolution;
        allowDeflectionGKBoxMove = allowGKBoxMoveForLooseBallMovement;
        void LogTiedSave()
        {
            if (isTiedGoalkeeperSave)
                MatchManager.Instance.gameData.gameLog.LogEvent(startingToken, MatchManager.ActionType.SaveMade, saveType: "loose");
        }

        // Step 1: Move the ball to the starting token's hex
        HexCell defenderHex = startingToken.GetCurrentHex();
        bool gkBoxMoveOfferedForThisLooseBall = false;
        if (ShouldOfferPreRollGKBoxMove(startingToken, sourceType, allowGKBoxMove))
        {
            // An explicitly pending scatter handoff must not block the intervening GK
            // movement clicks/keys. Direction/distance open afresh after that decision.
            DuelResolutionPanelController.Instance?.CancelSingle(this);
            SuspendHeaderPresentationForGoalkeeper();
            Debug.Log($"Loose ball source {startingToken.name} is on the opponent box line. Offering the defending GK free move before loose-ball direction and distance rolls.");
            yield return StartCoroutine(MoveLooseBallUntilGKBoxMove(defenderHex));
            if(!IsLoosePhaseCurrent(version))yield break;
            gkBoxMoveOfferedForThisLooseBall = true;
            yield return StartCoroutine(MoveLooseBallToHex(defenderHex, sourceType, allowGKBoxMove: false));
        }
        else
        {
            yield return StartCoroutine(MoveLooseBallToHex(defenderHex, sourceType, allowGKBoxMoveForLooseBallMovement));
        }
        if(!IsLoosePhaseCurrent(version))yield break;
        // ball.SetCurrentHex(defenderHex);
        List<int> spillDirections = new List<int>();
        if (IsGoalkeeperHandlingSpill(sourceType) && startingToken.IsGoalKeeper)
        {
            if (startingToken.currentHex.isInPenaltyBox == 0) Debug.LogError($"Something is wrong, {startingToken.name} does not seem to be in Penalty Area");
            else if( startingToken.currentHex.isInPenaltyBox == 1 )
            {
                // Right side of the pitch
                spillDirections = new List<int>{1,2};
            }
            else if( startingToken.currentHex.isInPenaltyBox == -1 )
            {
                // Left side of the pitch
                spillDirections = new List<int>{4,5};
            }
        }

        // Step 2: Roll for direction and distance
        // Wait for input to confirm the direction
        isWaitingForDirectionRoll = true;
        ResumeHeaderPresentationAfterGoalkeeper();
        if (HasHeaderPresentation) headerPresentationOwner.BeginScatter(this, true);
        else if (!HasHeaderPresentation)
            SingleRollResolutionPresentation.LooseBall(this, () => isWaitingForDirectionRoll,
                causingDeflection, true);
        while (isWaitingForDirectionRoll && IsLoosePhaseCurrent(version))
        {
            yield return null;
        }

        if(!IsLoosePhaseCurrent(version))yield break;
        if (IsGoalkeeperHandlingSpill(sourceType) && startingToken.IsGoalKeeper)
        {
            if (!spillDirections.Contains(directionRoll))
            {
                // This spill goes straight out: direction is the final die, with no distance roll.
                var spillPanel = DuelResolutionPanelController.Instance;
                if (!HasHeaderPresentation && spillPanel != null && spillPanel.IsOpen)
                    yield return spillPanel.ResolveLooseBallCorner(this);
                MatchManager.Instance.gameData.gameLog.LogEvent(
                    startingToken
                    , MatchManager.ActionType.SaveMade
                    , saveType: "corner"
                    , connectedToken: lastPurposefulTouchBeforeLooseBall
                );
                // HexCell lastInbound;
                // This should be a CornerKick, and we should break
                if (directionRoll == 2 || directionRoll == 3 || directionRoll == 4)
                {
                    // North Direction
                    if (startingToken.currentHex.isInPenaltyBox == 1)
                    {
                        // Right Side
                        Debug.Log($"Ball went out of bounds on the Right Side, starting a Corner Kick form the North corner");
                        yield return StartCoroutine(longBallManager.HandleLongBallMovement(hexGrid.GetHexCellAt(new Vector3Int(22, 0, 6)), true));
                        StartCoroutine(outOfBoundsManager.HandleGoalKickOrCorner(hexGrid.GetHexCellAt(new Vector3Int(18, 0, 6)), "RightGoalLine", "defendertouch", startingToken, lastPurposefulTouchBeforeLooseBall));
                    }
                    else
                    {
                        // Left Side
                        Debug.Log($"Ball went out of bounds on the Left Side, starting a Corner Kick form the North corner");
                        yield return StartCoroutine(longBallManager.HandleLongBallMovement(hexGrid.GetHexCellAt(new Vector3Int(-22, 0, 6)), true));
                        StartCoroutine(outOfBoundsManager.HandleGoalKickOrCorner(hexGrid.GetHexCellAt(new Vector3Int(-18, 0, 6)), "LeftGoalLine", "defendertouch", startingToken, lastPurposefulTouchBeforeLooseBall));
                    }
                }
                else
                {
                    // South Direction
                    if (startingToken.currentHex.isInPenaltyBox == 1)
                    {
                        // Right Side
                        Debug.Log($"Ball went out of bounds on the Right Side, starting a Corner Kick form the South corner");
                        yield return StartCoroutine(longBallManager.HandleLongBallMovement(hexGrid.GetHexCellAt(new Vector3Int(22, 0, -6)), true));
                        StartCoroutine(outOfBoundsManager.HandleGoalKickOrCorner(hexGrid.GetHexCellAt(new Vector3Int(18, 0, -6)), "RightGoalLine", "defendertouch", startingToken, lastPurposefulTouchBeforeLooseBall));
                    }
                    else
                    {
                        // Left Side
                        Debug.Log($"Ball went out of bounds on the Left Side, starting a Corner Kick form the South corner");
                        yield return StartCoroutine(longBallManager.HandleLongBallMovement(hexGrid.GetHexCellAt(new Vector3Int(-22, 0, -6)), true));
                        StartCoroutine(outOfBoundsManager.HandleGoalKickOrCorner(hexGrid.GetHexCellAt(new Vector3Int(-18, 0, -6)), "LeftGoalLine", "defendertouch", startingToken, lastPurposefulTouchBeforeLooseBall));
                    }
                }
                // Just decide where to put the ball and how to trigger the OutOfboundsManager to call the 
                EndLooseBallPhase(completeDeferredShotResolution: false);
                yield break;
            }
            else
            {
                MatchManager.Instance.gameData.gameLog.LogEvent(
                startingToken
                , MatchManager.ActionType.SaveMade
                , saveType: "loose"
            );
                MatchManager.Instance.SetHangingPass("shot");
            }
        }
        string direction = TranslateRollToDirection(directionRoll);
        Debug.Log($"Rolled Direction: {direction}");
        isWaitingForDistanceRoll = true;
        if (HasHeaderPresentation) headerPresentationOwner.BeginScatter(this, false);
        else if (!HasHeaderPresentation)
            SingleRollResolutionPresentation.LooseBall(this, () => isWaitingForDistanceRoll,
                causingDeflection, false);
        while (isWaitingForDistanceRoll && IsLoosePhaseCurrent(version))
        {
            yield return null;
        }

        if(!IsLoosePhaseCurrent(version))yield break;
        Debug.Log($"Loose Ball Direction: {direction}, Distance: {distanceRoll}");

        // Step 3: Calculate the final target hex
        HexCell finalHex = CalculateFinalInaccuracyTarget(defenderHex, directionRoll, distanceRoll).FinalHex;

        if (finalHex == null)
        {
            Debug.LogWarning("Loose Ball target hex calculation failed.");
            EndLooseBallPhase();
            yield break;
        }

        Debug.Log($"Loose Ball target hex: {finalHex.coordinates}");

        // Step 4: Get all hexes in the path from the defender's hex to the final hex
        // HexCell currentHex = defenderHex;
        for (int i = 0; i < distanceRoll; i++)
        {
            HexCell nextHex = CalculateDirectionalTarget(defenderHex, directionRoll, i+1);
            if (nextHex == null)
            {
                Debug.LogWarning("Loose Ball path calculation failed before reaching the rolled distance.");
                EndLooseBallPhase();
                yield break;
            }
            // Debug.Log($"nextHex: {nextHex.coordinates}");
            path.Add(nextHex);
        }
        Debug.Log($"Path: {string.Join(" -> ", path.Select((hex, index) => $"({index}): {hex.coordinates}"))}");

        // Step 5: Check for pickups along the path
        PlayerToken closestToken = null;  // Track the closest token for fallback pickup
        for (int i = 0; i < path.Count; i++)
        {
            // Noone can stop a header, so if we are resolving a header and we are not at the last one,
            if (!ShouldAllowTokenImpactOnHex(sourceType, i, path.Count)) continue;
            // move to the next one until we reach the last one

            HexCell hex = path[i];
            Debug.Log($"Checking hex {hex.coordinates} for tokens...");

            // Step 5.1: Check if there is a token directly on this hex
            PlayerToken tokenOnHex = hex.GetOccupyingToken();
            if (tokenOnHex != null)
            {
                // A jumper cannot collect this rebound, including for offside purposes.
                bool isHeaderShotJumper = headerShotJumpers != null && headerShotJumpers.Contains(tokenOnHex);
                if (!isHeaderShotJumper && tokenOnHex.isAttacker
                    && MatchManager.Instance.TryHandleOffsideCollection(tokenOnHex, ResolveOffsideLooseBallSource(sourceType), hex))
                {
                    LogTiedSave();
                    EndLooseBallPhase(completeDeferredShotResolution: false);
                    yield break;
                }

                if (IsTokenUnavailableForLooseBall(tokenOnHex, headerShotJumpers))
                {
                    bool extendLanding = ShouldExtendPastJumpedToken(sourceType) || isHeaderShotJumper;
                    if (extendLanding && i == path.Count - 1)
                    {
                        Debug.Log("Extending loose ball path because the landing token is unavailable after a header.");
                        HexCell additionalHex = CalculateDirectionalTarget(hex, directionRoll, 1);
                        if (additionalHex == null)
                        {
                            Debug.LogWarning("Could not extend loose ball path past jumped token.");
                            continue;
                        }
                        path.Add(additionalHex);
                    }
                    continue;
                }
                else
                {
                    // Store the closest token for fallback pickup
                    closestToken = tokenOnHex;
                    Debug.Log($"{tokenOnHex.name} encountered on hex {hex.coordinates}. Tracking as fallback for ball pickup.");
                    int indexOfClosestHex = path.IndexOf(hex);
                    // Debug.Log($"{indexOfClosestHex}");
                    if (indexOfClosestHex >= 0) // Ensure the hex exists in the path
                    {
                        path.RemoveRange(indexOfClosestHex, path.Count - indexOfClosestHex);
                    }
                    Debug.Log($"Path: {string.Join(" -> ", path.Select((hex, index) => $"({index}): {hex.coordinates}"))}");
                    break; // Stop processing further hexes, as the ball can't go further
                }
            }
        }

        // If the path is occupied by a jumped token, we need to expand it until we find a free Hex.
        // Up to here closestToken may or may not be null
        
        foreach (HexCell hexround2 in path)
        {
            int pathIndex = path.IndexOf(hexround2);
            if (!ShouldAllowInterceptionOnHex(sourceType, pathIndex, path.Count)) continue;
            // check for interceptions only on the last Hex of the path
            if (hexround2.isAttackOccupied || hexround2.isDefenseOccupied) continue;
            // Step 5.2: Check if there are defenders in ZOI of this hex
            foreach (HexCell neighbor in hexround2.GetNeighbors(hexGrid))
            {
                potentialInterceptor = neighbor?.GetOccupyingToken();
                if (potentialInterceptor != null && // a token is there
                    (potentialInterceptor != startingToken || distanceRoll == 1) && // the deflector can react only on a one-hex loose ball
                    potentialInterceptor != closestToken && // not the one who is the fallback hit
                    !potentialInterceptor.isAttacker && // exclude all attackers
                    !IsTokenUnavailableForLooseBall(potentialInterceptor, headerShotJumpers) &&
                    !defendersTriedToIntercept.Contains(potentialInterceptor)) // Ensure the defender hasn't already tried
                {
                    Debug.Log($"{potentialInterceptor.name} is attempting to intercept the ball near {hexround2.coordinates}...");
                    MatchManager.Instance.gameData.gameLog.LogExpectedRecovery(
                        potentialInterceptor,
                        ExpectedStatsCalculator.CalculateRecoveryProbability(potentialInterceptor.IsGoalKeeper
                            ? potentialInterceptor.saving : potentialInterceptor.tackling),
                        connectedToken: MatchManager.Instance.LastTokenToTouchTheBallOnPurpose,
                        recoveryType: MatchManager.Instance.hangingPassType);
                    MatchManager.Instance.gameData.gameLog.LogEvent(potentialInterceptor, MatchManager.ActionType.InterceptionAttempt);

                    isWaitingForInterceptionRoll = true;
                    BeginRecoveryPresentation();
                    while (isWaitingForInterceptionRoll && IsLoosePhaseCurrent(version))
                    {
                        yield return null;
                    }

                    if(!IsLoosePhaseCurrent(version))yield break;
                    // int interceptionRoll = 1; // Simulate dice roll
                    if (CurrentRecoverySucceeds())
                    {
                        MatchManager.Instance.gameData.gameLog.LogEvent(
                            potentialInterceptor
                            , MatchManager.ActionType.BallRecovery
                            , connectedToken: MatchManager.Instance.LastTokenToTouchTheBallOnPurpose
                            , recoveryType: MatchManager.Instance.hangingPassType
                        );
                        Debug.Log($"{potentialInterceptor.name} successfully intercepted the ball!");
                        // Move the ball to the interceptor's hex
                        List<HexCell> interceptionMovementPath = path.Take(pathIndex + 1).Where(hex => hex != null).ToList();
                        if (!interceptionMovementPath.Contains(neighbor))
                        {
                            interceptionMovementPath.Add(neighbor);
                        }

                        LooseBallGkCheckpointResult gkCheckpointResult = new();
                        yield return StartCoroutine(OfferDefendingGKMoveAndRecoveryAfterInterceptions(
                            startingToken,
                            sourceType,
                            interceptionMovementPath,
                            gkBoxMoveOfferedForThisLooseBall,
                            gkCheckpointResult));
                        if(!IsLoosePhaseCurrent(version))yield break;

                        gkBoxMoveOfferedForThisLooseBall = gkCheckpointResult.GkMoveOffered;
                        if (gkCheckpointResult.RecoveredByGoalkeeper)
                        {
                            EndLooseBallPhase();
                            yield break;
                        }

                        // Reassess at the successful recovery: this is now a
                        // purposeful touch by the new attack, not uncontrolled scatter.
                        yield return StartCoroutine(MoveToSuccessfulLooseBallInterceptor(potentialInterceptor, neighbor));
                        if(!IsLoosePhaseCurrent(version))yield break;
                        movementPhaseManager.EndMovementPhase(false);
                        if (!LooseBallEndsTheHalf) MatchManager.Instance.BroadcastDefensiveRecoveryOutcome(potentialInterceptor, neighbor);
                        LogTiedSave();
                        EndLooseBallPhase();
                        yield break; // End ball movement
                    }
                    else
                    {
                        Debug.Log($"{potentialInterceptor.name} failed to intercept the ball.");
                        defendersTriedToIntercept.Add(potentialInterceptor); // Mark defender as having tried interception
                    }
                }
            }
        }
        Debug.Log($"No more interception chances, Moving Ball to the last Hex of the Path");
        if (closestToken != null) {path.Add(closestToken.GetCurrentHex());}

        LooseBallGkCheckpointResult finalGkCheckpointResult = new();
        yield return StartCoroutine(OfferDefendingGKMoveAndRecoveryAfterInterceptions(
            startingToken,
            sourceType,
            path,
            gkBoxMoveOfferedForThisLooseBall,
            finalGkCheckpointResult));
        if(!IsLoosePhaseCurrent(version))yield break;

        gkBoxMoveOfferedForThisLooseBall = finalGkCheckpointResult.GkMoveOffered;
        if (finalGkCheckpointResult.RecoveredByGoalkeeper)
        {
            LogTiedSave();
            EndLooseBallPhase();
            yield break;
        }

        bool allowRemainingGKBoxMove = allowGKBoxMoveForLooseBallMovement && !gkBoxMoveOfferedForThisLooseBall;

        HexCell looseBallGoalHex = FindFirstGoalHexInPath(path);
        if (looseBallGoalHex != null)
        {
            Debug.Log($"Loose ball crossed the goal at {looseBallGoalHex.coordinates} after all interception attempts failed.");
            yield return StartCoroutine(MoveLooseBallToHex(looseBallGoalHex, sourceType, allowRemainingGKBoxMove));
            if(!IsLoosePhaseCurrent(version))yield break;
            if (TryHandleLooseBallGoal(looseBallGoalHex, startingToken))
            {
                EndLooseBallPhase(completeDeferredShotResolution: false);
                yield break;
            }
        }

        // Step 5.3: If no interception succeeded move the ball to the last Hex of the Path
        yield return StartCoroutine(MoveLooseBallToHex(path.Last(), sourceType, allowRemainingGKBoxMove));
        if(!IsLoosePhaseCurrent(version))yield break;
        HexCell looseBallRestingHex = path.Last();
        // Check what is going on with where the ball went.
        // Ball ended up on a Token
        if (closestToken != null)
        {
            ballHitThisToken = closestToken;
            // TODO: resolve based on what created the Loose Ball.
            // Token with Ball is an Attacker
            if (closestToken.isAttacker)
            {
                if (MatchManager.Instance.TryHandleOffsideCollection(closestToken, ResolveOffsideLooseBallSource(sourceType), closestToken.GetCurrentHex()))
                {
                    LogTiedSave();
                    EndLooseBallPhase(completeDeferredShotResolution: false);
                    yield break;
                }

                if (IsHeaderLooseBall(sourceType) && MatchManager.Instance.hangingPassType == "aerial")
                {
                    MatchManager.Instance.gameData.gameLog.LogEvent(
                        MatchManager.Instance.LastTokenToTouchTheBallOnPurpose,
                        MatchManager.ActionType.AerialPassCompleted
                    );
                }
                AssignLooseBallReceiver(closestToken, sourceType);
                if (LooseBallEndsTheHalf) Debug.Log("The last shot of the half is over.");
                else if (IsHeaderLooseBall(sourceType))
                {
                    // TODO: ignore offside
                    finalThirdManager.TriggerFinalThirdPhase();
                    MatchManager.Instance.BroadcastHeaderCompleted();
                    Debug.Log("Available Options are: [M]ovement Phase, Short [P]ass, [L]ong Ball, [S]napshot");
                }
                // TODO: Check if the the Loose Ball is from HP OR LB or they handle themselves
                // TODO: Check if the Loose ball is from Shot or snapshot
                else if (!movementPhaseManager.isActivated) // TODO: check if there is no Movement Phase going on, Allow Attacker Selection
                {
                    Debug.LogWarning("There is no movement Phase going on, Attacker must choose what to do!");
                    finalThirdManager.TriggerFinalThirdPhase();
                    // Pass-distance restrictions belong to the source action,
                    // independently of whether uncontrolled scatter can move a GK.
                    MatchManager.Instance.BroadcastAnyOtherScenario(ShouldOfferShortGroundBallAfterAttackerPickup(
                        sourceType, allowGKBoxMove && presentationContext != LooseBallPresentationContext.ShotResolution));
                    Debug.Log("Available Options are: [M]ovement Phase, Standard [P]ass, [L]ong Ball, [S]napshot");
                }
                else if (movementPhaseManager.isActivated)
                {
                    // There is a movement Phase going ON.
                    Debug.Log($"Ball hit {closestToken.name}, who is an attacker");
                    if (movementPhaseManager.isMovementPhaseDef)
                    {
                        // Attacker hit during Def MP
                        movementPhaseManager.AdvanceMovementPhase();
                    }
                    else
                    {
                        // In the last added action no snapshot may be taken, so there is nothing to ask.
                        bool isSnapshotAvailable = movementPhaseManager.IsDribblerinOpponentPenaltyBox(closestToken)
                            && !MatchManager.Instance.IsFinalExtraMovementPhaseSnapshotSuppressed();
                        if (ShouldContinueMovementAfterLooseBallReturnsToDribbler(closestToken, lastPurposefulTouchBeforeLooseBall))
                        {
                            Debug.Log($"{closestToken.name} recovered their own nutmeg tie loose ball. Continuing as if their dribbler pace was exhausted.");
                            movementPhaseManager.ContinueAfterNutmegTieLooseBallReturnsToDribbler(closestToken);
                        }
                        else if (isSnapshotAvailable)
                        {
                            Debug.Log($"{closestToken.name} found themselves with the ball in during MP the opposition penalty Box. Press [S] to take a snapshot!");
                            MatchManager.Instance.EnsureOffsideManager()?.EvaluateAndStore("snapshot_available_loose_ball");
                            shotManager.isAvailable = true;
                            shotManager.isWaitingForSnapshotDecisionFromLoose = true;
                            // Shot Manager takes responsibility from here on
                        }
                        else
                        {
                            // A team-mate has the ball where no snapshot is offered, so the side goes on with its next player.
                            movementPhaseManager.AdvanceMovementPhase();
                        }
                    }
                }
                else
                {
                    Debug.LogError("Unknown Scenario");
                }
            }
            else // Ball Hit a defender
            {
                // TODO: Should we check what is going on first?
                Debug.Log($"Ball hit {closestToken.name}, who is a defender");
                MatchManager.Instance.gameData.gameLog.LogExpectedRecovery(
                    closestToken, 1f,
                    connectedToken: MatchManager.Instance.LastTokenToTouchTheBallOnPurpose,
                    recoveryType: MatchManager.Instance.hangingPassType);
                MatchManager.Instance.gameData.gameLog.LogEvent(
                    closestToken
                    , MatchManager.ActionType.BallRecovery
                    , connectedToken: MatchManager.Instance.LastTokenToTouchTheBallOnPurpose
                    , recoveryType: MatchManager.Instance.hangingPassType
                ); // TODO: check what is being picked up
                AssignLooseBallReceiver(closestToken, sourceType);
                // Change possession to the defending team
                MatchManager.Instance.ChangePossession();  
                MatchManager.Instance.UpdatePossessionAfterPass(looseBallRestingHex);
                movementPhaseManager.EndMovementPhase(false);
                if (!LooseBallEndsTheHalf) MatchManager.Instance.BroadcastDefensiveRecoveryOutcome(closestToken, looseBallRestingHex);
             }
        }
        else // ball hit no token and reached an empty Hex
        {
            if (TryHandleLooseBallGoal(looseBallRestingHex, startingToken))
            {
                EndLooseBallPhase(completeDeferredShotResolution: false);
                yield break;
            }

            if (!looseBallRestingHex.isOutOfBounds) // in bounds, still in play
            {
                Debug.Log($"Ball did not hit anyone");
                MatchManager.Instance.UpdatePossessionAfterPass(looseBallRestingHex);
                if (ShouldClearPreviousChainOnCollection(sourceType))
                {
                    MatchManager.Instance.MarkNextBallCollectionToClearPrevious();
                }
                else
                {
                    MatchManager.Instance.ClearPendingLooseBallCollectionReset();
                }

                if (LooseBallEndsTheHalf) Debug.Log("The last shot of the half is over.");
                else if (IsHeaderLooseBall(sourceType))
                {
                    MatchManager.Instance.currentState = MatchManager.GameState.HeaderCompleted;
                    finalThirdManager.TriggerFinalThirdPhase();
                    Debug.Log($"Header Resolved to a Loose Ball, Ball is not in Possesssion. {MatchManager.Instance.teamInAttack} Starting a movement Phase");
                    movementPhaseManager.ActivateMovementPhase();
                    movementPhaseManager.CommitToAction();
                }
                else if (!movementPhaseManager.isActivated)
                {
                    finalThirdManager.TriggerFinalThirdPhase();
                    Debug.LogWarning($"Loose ball is not picked up by anyone.{MatchManager.Instance.teamInAttack} Starts a movement Phase");
                    movementPhaseManager.ActivateMovementPhase();
                    movementPhaseManager.CommitToAction();
                }
                else if (movementPhaseManager.isActivated)
                {
                    Debug.LogWarning($"Loose ball is not picked up by anyone. Current movement Phase continues.");
                    movementPhaseManager.AdvanceMovementPhase();
                }
                else
                {
                    Debug.LogError("Unknown Scenario");
                }
            }
            else
            {
                Debug.Log($"Ball Went out of Bounds");
                MatchManager.Instance.ClearLastTokenChain();
                MatchManager.Instance.ClearPendingLooseBallCollectionReset();
                if (movementPhaseManager.isActivated)
                {
                    movementPhaseManager.EndMovementPhase(false);
                }
                outOfBoundsManager.HandleOutOfBounds(startingToken.GetCurrentHex(), directionRoll, ResolveOutOfBoundsSource(startingToken), startingToken);
            }
        }
        LogTiedSave();
        EndLooseBallPhase(completeDeferredShotResolution: !looseBallRestingHex.isOutOfBounds);
    }

    private bool ShouldContinueMovementAfterLooseBallReturnsToDribbler(PlayerToken receiver, PlayerToken lastPurposefulTouchBeforeLooseBall)
    {
        return receiver != null
            && receiver == lastPurposefulTouchBeforeLooseBall
            && movementPhaseManager != null
            && movementPhaseManager.isActivated
            && (movementPhaseManager.isMovementPhaseAttack || movementPhaseManager.isMovementPhase2f2)
            && movementPhaseManager.movedTokens.Contains(receiver);
    }

    private void SuspendHeaderPresentationForGoalkeeper()
    {
        if (HasHeaderPresentation) headerPresentationOwner.SuspendForExternalInput(this);
        else DuelResolutionPanelController.Instance?.SuspendLooseBallForExternalInput(this);
    }

    private void ResumeHeaderPresentationAfterGoalkeeper()
    {
        headerPresentationOwner?.ResumeAfterExternalInput(this);
    }

    public void EndLooseBallPhase(bool completeDeferredShotResolution = true)
    {
        onlineLoosePhaseVersion++;
        ReleaseHeaderPresentation();
        DuelResolutionPanelController.Instance?.ForgetLooseBallPresentation(this);
        if (completeDeferredShotResolution)
        {
            ShotManager resolvedShotManager = shotManager != null
                ? shotManager
                : FindAnyObjectByType<ShotManager>();
            if (resolvedShotManager != null && resolvedShotManager.HasDeferredShotActionResolution)
            {
                resolvedShotManager.CompleteDeferredShotActionResolution(() => MatchManager.Instance?.RefreshAvailableActionsForCurrentState());
            }
        }

        isActivated = false;
        allowDeflectionGKBoxMove = false;
        allowScatterGKBoxMove = false;
        looseBallOriginPenaltyBox = 0;
        isWaitingForDirectionRoll = false;
        isWaitingForDistanceRoll = false;
        isWaitingForInterceptionRoll = false;
        recoveryUsesSaving = false;
        recoveryModifier = 0;
        directionRoll = 240885;
        distanceRoll = 0;
        interceptionRoll = 0;
        defendersTriedToIntercept.Clear();
        potentialInterceptor = null;
        causingDeflection = null;
        ballHitThisToken = null;
        nextLooseBallGoalIsPenalty = false;
        path.Clear();
    }

    public string GetDebugStatus()
    {
        StringBuilder sb = new();
        sb.Append("Loose: ");

        if (isActivated) sb.Append("isActivated, ");
        if (isWaitingForDirectionRoll) sb.Append("isWaitingForDirectionRoll, ");
        if (isWaitingForDistanceRoll) sb.Append("isWaitingForDistanceRoll, ");
        if (isWaitingForInterceptionRoll) sb.Append("isWaitingForInterceptionRoll, ");
        
        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2; // Trim trailing comma
        return sb.ToString();
    }

    public string GetInstructions()
    {
        StringBuilder sb = new();
        if (isActivated) sb.Append("Loose: ");
        if (isWaitingForDirectionRoll) sb.Append($"Press [R] to roll the Direction roll from {causingDeflection.playerName}, ");
        if (isWaitingForDistanceRoll) sb.Append($"Press [R] to roll the Distance roll from {causingDeflection.playerName}, ");
        if (isWaitingForInterceptionRoll) sb.Append($"Press [R] to roll an Interception roll from {potentialInterceptor.playerName}, ");

        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2; // Safely trim trailing comma + space
        return sb.ToString();
    }

    public void PopulateRoomDecisionContext(RoomDecisionContext context)
    {
        if (context == null || !isActivated)
        {
            return;
        }

        if (isWaitingForDirectionRoll)
        {
            context.AddKeyActionCandidate(nameof(LooseBallManager), RoomActionType.Roll, RoomDecisionStep.Roll,
                "R", $"Press [R] to roll the Loose Ball direction from {FormatTokenName(causingDeflection)}");
        }

        if (isWaitingForDistanceRoll)
        {
            context.AddKeyActionCandidate(nameof(LooseBallManager), RoomActionType.Roll, RoomDecisionStep.Roll,
                "R", $"Press [R] to roll the Loose Ball distance from {FormatTokenName(causingDeflection)}");
        }

        if (isWaitingForInterceptionRoll)
        {
            context.AddKeyActionCandidate(nameof(LooseBallManager), RoomActionType.Roll, RoomDecisionStep.Roll,
                "R", $"Press [R] to roll the Loose Ball interception from {FormatTokenName(potentialInterceptor)}");
        }
    }

    private static string FormatTokenName(PlayerToken token)
    {
        if (token == null)
        {
            return "the active player";
        }

        if (!string.IsNullOrWhiteSpace(token.playerName))
        {
            return token.playerName;
        }

        return token.name;
    }

    public bool? IsInstructionExpectingHomeTeam()
    {
        if (!isActivated)
        {
            return null;
        }

        if (isWaitingForInterceptionRoll && potentialInterceptor != null)
        {
            return potentialInterceptor.isHomeTeam;
        }

        if ((isWaitingForDirectionRoll || isWaitingForDistanceRoll) && causingDeflection != null)
        {
            return causingDeflection.isHomeTeam;
        }

        return null;
    }

}
