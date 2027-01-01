using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

public partial class ThrowInManager : MonoBehaviour
{
    [Header("Dependencies")]
    public Ball ball;
    public HexGrid hexGrid;
    public MovementPhaseManager movementPhaseManager;
    public GroundBallManager groundBallManager;
    public HeaderManager headerManager;
    public FinalThirdManager finalThirdManager;
    public OutOfBoundsPushManager outOfBoundsPushManager;

    [Header("Runtime Flags")]
    public bool isActivated = false;
    public bool isWaitingForTakerSelection = false;
    public bool isRunningMandatoryMovement = false;
    public bool isWaitingForOptionalMovementDecision = false;
    public bool isRunningOptionalMovement = false;
    public bool isWaitingForThrowTypeSelection = false;
    public bool isWaitingForGroundTarget = false;
    public bool isWaitingForHeaderTarget = false;

    [Header("Runtime Data")]
    public HexCell throwInHex;
    public PlayerToken selectedThrower;
    public HexCell currentHeaderThrowTarget;
    public MatchManager.TeamInAttack awardedTeam;
    public int maxThrowDistance = 6;

    // True from the accepted click until the taker stands on the throw-in hex.
    private bool isHandlingTakerSelection;
    public bool IsResolvingTaker => isHandlingTakerSelection;

    private const int DefaultGroundBallDistance = 11;
    private const int ThrowInProtectedRadius = 2;

    private void OnEnable()
    {
        GameInputManager.OnClick += OnClickReceived;
        GameInputManager.OnKeyPress += OnKeyReceived;
    }

    private void OnDisable()
    {
        GameInputManager.OnClick -= OnClickReceived;
        GameInputManager.OnKeyPress -= OnKeyReceived;
    }

    public void StartThrowInPreparation(HexCell inboundsHex, MatchManager.TeamInAttack throwInAwardedTeam, bool moveBallToHex = true)
    {
        if (inboundsHex == null)
        {
            Debug.LogError("ThrowInManager cannot start because inbounds throw-in hex is null.");
            return;
        }

        if (ball == null)
        {
            Debug.LogError("ThrowInManager cannot start because Ball is not linked.");
            return;
        }

        ResetThrowInState();
        isActivated = true;
        MatchEventAnnouncements.Publish(MatchBannerEvent.ThrowIn, throwInAwardedTeam.ToString());
        throwInHex = inboundsHex;
        awardedTeam = throwInAwardedTeam;
        EnsureAwardedTeamInAttack();
        if (moveBallToHex)
        {
            StartCoroutine(ball.MoveToCell(throwInHex));
        }
        MatchManager.Instance.currentState = MatchManager.GameState.WaitingForThrowInTaker;
        isWaitingForTakerSelection = true;
        MatchManager.Instance.RecordGameplayOutcome(
            "restart.started",
            "throw_in",
            "preparation_started",
            sourceHex: ball.GetCurrentHex(),
            targetHex: throwInHex,
            details: new Dictionary<string, string>
            {
                ["awardedTeam"] = awardedTeam.ToString(),
                ["moveBallToHex"] = moveBallToHex.ToString()
            });
        Debug.Log($"Throw-in preparation started at {throwInHex.coordinates} for {awardedTeam}. Select the taker.");
    }

    private void OnClickReceived(PlayerToken token, HexCell hex)
    {
        if (!isActivated)
        {
            return;
        }

        if (isWaitingForTakerSelection)
        {
            if (isHandlingTakerSelection)
            {
                Debug.Log("The throw-in taker is already on the way. Ignoring additional selection input.");
                return;
            }

            if (token == null)
            {
                Debug.Log($"No token at {hex?.coordinates}. Select a player to take the throw-in.");
                return;
            }

            if (!IsTokenEligibleThrower(token))
            {
                Debug.Log($"{token.name} is not eligible to take this throw-in.");
                return;
            }

            isHandlingTakerSelection = true;
            GameInputManager.ConsumeCurrentClick(nameof(ThrowInManager), "select_throw_in_taker", "selected",
                consumedByHomeTeam: token.isHomeTeam);
            StartCoroutine(HandleThrowerSelection(token));
            return;
        }

        if (isWaitingForHeaderTarget && hex != null)
        {
            if (!IsValidHeaderThrowTarget(hex))
            {
                Debug.Log($"Invalid throw-to-head target {hex.coordinates}. Choose an attacker within 6 hexes of the throw-in taker.");
                return;
            }

            if (MatchManager.Instance.difficulty_level == 3 || currentHeaderThrowTarget == hex)
            {
                StartCoroutine(CommitThrowToHead(hex));
                return;
            }

            currentHeaderThrowTarget = hex;
            hexGrid.ClearHighlightedHexes();
            currentHeaderThrowTarget.HighlightHex("passTargetCommitted");
            if (!hexGrid.highlightedHexes.Contains(currentHeaderThrowTarget))
            {
                hexGrid.highlightedHexes.Add(currentHeaderThrowTarget);
            }
            Debug.Log($"Throw-to-head target selected: {hex.GetOccupyingToken()?.name ?? hex.name}. Click again to confirm, or choose another eligible attacker.");
            return;
        }
    }

    private void OnKeyReceived(KeyPressData keyData)
    {
        if (!isActivated || keyData.isConsumed)
        {
            return;
        }

        if (isWaitingForOptionalMovementDecision)
        {
            if (keyData.key == KeyCode.M)
            {
                keyData.Consume(nameof(ThrowInManager));
                isWaitingForOptionalMovementDecision = false;
                RecordThrowInSelection("optional_movement_selected", "M");
                StartCoroutine(RunOptionalMovementPhaseThenThrow());
                return;
            }

            if (keyData.key == KeyCode.T)
            {
                keyData.Consume(nameof(ThrowInManager));
                isWaitingForOptionalMovementDecision = false;
                RecordThrowInSelection("throw_now_selected", "T");
                EnterThrowExecutionSelection();
                return;
            }
        }

        if (isWaitingForThrowTypeSelection)
        {
            if (keyData.key == KeyCode.P)
            {
                keyData.Consume(nameof(ThrowInManager));
                RecordThrowInSelection("throw_to_feet_selected", "P");
                HandleThrowToFeet();
                return;
            }

            if (keyData.key == KeyCode.C)
            {
                keyData.Consume(nameof(ThrowInManager));
                ChooseHeaderThrow();
                return;
            }
        }
    }

    private bool ChooseHeaderThrow()
    {
        List<HexCell> availableHeaderTargets = GetAvailableHeaderThrowTargets();
        if (availableHeaderTargets.Count == 0)
        {
            MatchManager.Instance.RecordGameplayOutcome(
                "restart.option_unavailable",
                "throw_in",
                "throw_to_head_unavailable",
                actor: selectedThrower,
                sourceHex: throwInHex,
                details: new Dictionary<string, string> { ["key"] = "C" });
            Debug.LogWarning("Throw-to-head is not available: no attacker is within 6 hexes of the throw-in taker.");
            return false;
        }

        isWaitingForThrowTypeSelection = false;
        RecordThrowInSelection("throw_to_head_selected", "C");
        if (availableHeaderTargets.Count == 1)
        {
            Debug.Log($"Throw-to-head auto-targeted: {availableHeaderTargets[0].GetOccupyingToken()?.name ?? availableHeaderTargets[0].name}.");
            StartCoroutine(CommitThrowToHead(availableHeaderTargets[0]));
            return true;
        }

        isWaitingForHeaderTarget = true;
        currentHeaderThrowTarget = null;
        HighlightHeaderThrowTargets(availableHeaderTargets);
        Debug.Log(MatchManager.Instance.difficulty_level == 3
            ? "Throw-in option selected: [C] to head. Click an eligible attacker to commit."
            : "Throw-in option selected: [C] to head. Click an eligible attacker, then click again to confirm.");
        return true;
    }


    private IEnumerator HandleThrowerSelection(PlayerToken token)
    {
        isHandlingTakerSelection = true;
        selectedThrower = token;
        yield return StartCoroutine(ResolveThrowInSpotOccupancy(selectedThrower));
        yield return StartCoroutine(MoveTokenToHex(selectedThrower, throwInHex));
        ball.PlaceAtCell(throwInHex);
        MatchManager.Instance.ClearLastTokenChain();
        MatchManager.Instance.SetLastToken(selectedThrower);
        MatchManager.Instance.MarkSetPieceTakerForNextTouchExclusion(selectedThrower);
        isWaitingForTakerSelection = false;
        isHandlingTakerSelection = false;
        MatchManager.Instance.RecordActionSelection(
            "throw_in",
            selectedThrower,
            throwInHex,
            new Dictionary<string, string>
            {
                ["selection"] = "taker",
                ["awardedTeam"] = awardedTeam.ToString()
            });
        MatchManager.Instance.RecordGameplayOutcome(
            "restart.taker_selected",
            "throw_in",
            "taker_selected",
            actor: selectedThrower,
            sourceHex: selectedThrower.GetCurrentHex(),
            targetHex: throwInHex);
        Debug.Log($"{selectedThrower.name} moved to throw-in hex at {throwInHex.coordinates}.");
        finalThirdManager.TriggerFinalThirdPhase();
        while (finalThirdManager.isActivated)
        {
            yield return null;
        }
        StartCoroutine(RunMandatoryMovementPhaseThenPromptOptional());
    }

    private IEnumerator RunMandatoryMovementPhaseThenPromptOptional()
    {
        MatchManager.Instance?.SetSubstitutionsAvailable(false, "Throw-in mandatory movement");
        MatchManager.Instance.RecordGameplayOutcome(
            "restart.phase",
            "throw_in",
            "mandatory_movement_started",
            actor: selectedThrower,
            sourceHex: throwInHex);
        isRunningMandatoryMovement = true;
        movementPhaseManager.ResetMovementPhase();
        movementPhaseManager.ApplyThrowInRestrictions(selectedThrower, throwInHex, ThrowInProtectedRadius, blockTackleWithoutMoving: true);
        movementPhaseManager.ActivateMovementPhase();
        movementPhaseManager.CommitToAction(consumesExtraAction: false);
        while (movementPhaseManager.isActivated)
        {
            yield return null;
        }
        movementPhaseManager.ClearThrowInRestrictions();
        isRunningMandatoryMovement = false;
        isWaitingForOptionalMovementDecision = true;
        MatchManager.Instance.RecordGameplayOutcome(
            "restart.phase",
            "throw_in",
            "mandatory_movement_completed",
            actor: selectedThrower,
            sourceHex: throwInHex);
        Debug.Log("Throw-in mandatory movement completed. Press [M] for one extra movement phase or [T] to throw now.");
    }

    private IEnumerator RunOptionalMovementPhaseThenThrow()
    {
        MatchManager.Instance.RecordGameplayOutcome(
            "restart.phase",
            "throw_in",
            "optional_movement_started",
            actor: selectedThrower,
            sourceHex: throwInHex);
        isRunningOptionalMovement = true;
        movementPhaseManager.ResetMovementPhase();
        movementPhaseManager.ApplyThrowInRestrictions(selectedThrower, throwInHex, ThrowInProtectedRadius);
        movementPhaseManager.ActivateMovementPhase();
        movementPhaseManager.CommitToAction(consumesExtraAction: true);
        while (movementPhaseManager.isActivated)
        {
            yield return null;
        }
        movementPhaseManager.ClearThrowInRestrictions();
        isRunningOptionalMovement = false;
        MatchManager.Instance.RecordGameplayOutcome(
            "restart.phase",
            "throw_in",
            "optional_movement_completed",
            actor: selectedThrower,
            sourceHex: throwInHex);
        MatchManager.Instance.ResolveActionBeforeFinalThird(
            MatchManager.MatchActionKind.MovementPhase,
            EnterThrowExecutionSelection,
            consumesExtraAction: true);
    }

    internal void EnterThrowExecutionSelection()
    {
        int headerTargetCount = GetAvailableHeaderThrowTargets().Count;
        if (headerTargetCount == 0)
        {
            Debug.Log("Throw-in ready. No throw-to-head target is available, auto-selecting throw to feet.");
            HandleThrowToFeet();
            return;
        }

        isWaitingForThrowTypeSelection = true;
        MatchManager.Instance.currentState = MatchManager.GameState.WaitingForThrowInTaker;
        MatchManager.Instance.RecordGameplayOutcome(
            "restart.execution_ready",
            "throw_in",
            "ready",
            actor: selectedThrower,
            sourceHex: throwInHex,
            details: new Dictionary<string, string> { ["headerTargetCount"] = headerTargetCount.ToString() });
        Debug.Log("Throw-in ready. Press [P] to throw short to feet or [C] to throw to head.");
    }

    private void HandleThrowToFeet()
    {
        isWaitingForThrowTypeSelection = false;
        isWaitingForGroundTarget = false;
        MatchManager.Instance.RecordGameplayOutcome(
            "restart.committed",
            "throw_in",
            "throw_to_feet_committed",
            actor: selectedThrower,
            sourceHex: throwInHex,
            details: new Dictionary<string, string> { ["maxThrowDistance"] = maxThrowDistance.ToString() });
        MatchManager.Instance.CommitToAction(MatchManager.MatchActionKind.StandardPass);
        groundBallManager.imposedDistance = maxThrowDistance;
        groundBallManager.ActivateGroundBall();
        StartCoroutine(RestoreGroundBallDefaultDistanceWhenDone());
        Debug.Log("Throw-in option selected: [P] short to feet. Select target hex (up to 6).");
        ResetThrowInState();
    }

    private IEnumerator RestoreGroundBallDefaultDistanceWhenDone()
    {
        while (groundBallManager.isActivated || groundBallManager.isAwaitingTargetSelection || groundBallManager.isWaitingForDiceRoll)
        {
            yield return null;
        }
        groundBallManager.imposedDistance = DefaultGroundBallDistance;
    }

    private IEnumerator CommitThrowToHead(HexCell targetHex)
    {
        isWaitingForHeaderTarget = false;
        currentHeaderThrowTarget = targetHex;
        MatchManager.Instance.RecordGameplayOutcome(
            "restart.committed",
            "throw_in",
            "throw_to_head_committed",
            actor: selectedThrower,
            sourceHex: throwInHex,
            targetHex: targetHex,
            details: new Dictionary<string, string> { ["maxThrowDistance"] = maxThrowDistance.ToString() });
        MatchManager.Instance.CommitToAction(MatchManager.MatchActionKind.Header);
        MatchManager.Instance.hangingPassType = "aerial";
        yield return StartCoroutine(ball.MoveToCell(targetHex));
        finalThirdManager.TriggerFinalThirdPhase();
        StartCoroutine(headerManager.FindEligibleHeaderTokens(targetHex));
        ResetThrowInState();
    }

    private void RecordThrowInSelection(string outcome, string key)
    {
        MatchManager.Instance.RecordActionSelection(
            "throw_in",
            selectedThrower,
            throwInHex,
            new Dictionary<string, string>
            {
                ["selection"] = outcome,
                ["key"] = key
            });
        MatchManager.Instance.RecordGameplayOutcome(
            "restart.option_selected",
            "throw_in",
            outcome,
            actor: selectedThrower,
            sourceHex: throwInHex,
            details: new Dictionary<string, string> { ["key"] = key });
    }

    private IEnumerator ResolveThrowInSpotOccupancy(PlayerToken incomingThrower)
    {
        PlayerToken occupyingToken = throwInHex != null ? throwInHex.GetOccupyingToken() : null;
        if (occupyingToken == null || occupyingToken == incomingThrower)
        {
            yield break;
        }

        EnsureOutOfBoundsPushManager();
        if (outOfBoundsPushManager == null)
        {
            Debug.LogError("ThrowInManager cannot resolve occupied throw-in spot because OutOfBoundsPushManager is not linked.");
            yield break;
        }

        if (occupyingToken.isAttacker)
        {
            yield return StartCoroutine(outOfBoundsPushManager.ResolveAttackerOnRestartSpotPush(throwInHex));
        }
        else
        {
            yield return StartCoroutine(outOfBoundsPushManager.ResolveOutOfBoundsPush(throwInHex));
        }
    }

    private bool IsTokenEligibleThrower(PlayerToken token)
    {
        return IsOnAwardedTeam(token) && !token.IsGoalKeeper;
    }

    private bool IsOnAwardedTeam(PlayerToken token)
    {
        return token != null && token.isHomeTeam == (awardedTeam == MatchManager.TeamInAttack.Home);
    }

    private bool IsValidHeaderThrowTarget(HexCell targetHex)
    {
        if (targetHex == null || selectedThrower == null)
        {
            return false;
        }

        HexCell throwerHex = selectedThrower.GetCurrentHex();
        if (throwerHex == null)
        {
            return false;
        }

        int distanceFromThrower = HexGridUtils.GetHexStepDistance(throwerHex, targetHex);
        if (distanceFromThrower > maxThrowDistance)
        {
            return false;
        }

        PlayerToken targetToken = targetHex.GetOccupyingToken();
        return targetToken != null
            && targetToken != selectedThrower
            && targetToken.isAttacker
            && IsOnAwardedTeam(targetToken);
    }

    private List<HexCell> GetAvailableHeaderThrowTargets()
    {
        if (selectedThrower == null || hexGrid == null || throwInHex == null)
        {
            return new List<HexCell>();
        }

        return HexGrid.GetHexesInRange(hexGrid, throwInHex, maxThrowDistance)
            .Where(IsValidHeaderThrowTarget)
            .OrderBy(hex => HexGridUtils.GetHexStepDistance(throwInHex, hex))
            .ThenBy(hex => hex.coordinates.x)
            .ThenBy(hex => hex.coordinates.z)
            .ToList();
    }

    private void HighlightHeaderThrowTargets(List<HexCell> targets)
    {
        hexGrid.ClearHighlightedHexes();
        foreach (HexCell target in targets)
        {
            target.HighlightHex(target == currentHeaderThrowTarget ? "passTargetCommitted" : "passTarget");
            if (!hexGrid.highlightedHexes.Contains(target))
            {
                hexGrid.highlightedHexes.Add(target);
            }
        }
    }

    private IEnumerator MoveTokenToHex(PlayerToken token, HexCell targetHex)
    {
        if (token == null || targetHex == null)
        {
            yield break;
        }

        HexCell tokenHex = token.GetCurrentHex();
        if (tokenHex != null)
        {
            tokenHex.isAttackOccupied = false;
            tokenHex.isDefenseOccupied = false;
            tokenHex.ResetHighlight();
        }

        if (token.isAttacker)
        {
            targetHex.isAttackOccupied = true;
        }
        else
        {
            targetHex.isDefenseOccupied = true;
        }

        yield return StartCoroutine(token.JumpToHex(targetHex));
        ball.AdjustBallHeightBasedOnOccupancy();
    }

    private void EnsureAwardedTeamInAttack()
    {
        if (MatchManager.Instance.teamInAttack != awardedTeam)
        {
            MatchManager.Instance.ChangePossession();
        }
    }

    private void EnsureOutOfBoundsPushManager()
    {
        if (outOfBoundsPushManager == null)
        {
            outOfBoundsPushManager = FindAnyObjectByType<OutOfBoundsPushManager>();
        }

        outOfBoundsPushManager?.Configure(hexGrid, ball);
    }

    internal void ResetThrowInState()
    {
        isActivated = false;
        isHandlingTakerSelection = false;
        isWaitingForTakerSelection = false;
        isRunningMandatoryMovement = false;
        isWaitingForOptionalMovementDecision = false;
        isRunningOptionalMovement = false;
        isWaitingForThrowTypeSelection = false;
        isWaitingForGroundTarget = false;
        isWaitingForHeaderTarget = false;
        currentHeaderThrowTarget = null;
    }

    public string GetDebugStatus()
    {
        StringBuilder sb = new();
        sb.Append("TI: ");

        if (isActivated) sb.Append("isActivated, ");
        if (isWaitingForTakerSelection) sb.Append("isWaitingForTakerSelection, ");
        if (isRunningMandatoryMovement) sb.Append("isRunningMandatoryMovement, ");
        if (isWaitingForOptionalMovementDecision) sb.Append("isWaitingForOptionalMovementDecision, ");
        if (isRunningOptionalMovement) sb.Append("isRunningOptionalMovement, ");
        if (isWaitingForThrowTypeSelection) sb.Append("isWaitingForThrowTypeSelection, ");
        if (isWaitingForGroundTarget) sb.Append("isWaitingForGroundTarget, ");
        if (isWaitingForHeaderTarget) sb.Append("isWaitingForHeaderTarget, ");
        if (throwInHex != null) sb.Append($"throwInHex: {throwInHex.name}, ");
        if (selectedThrower != null) sb.Append($"selectedThrower: {selectedThrower.name}, ");
        if (currentHeaderThrowTarget != null) sb.Append($"currentHeaderThrowTarget: {currentHeaderThrowTarget.name}, ");

        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2;
        return sb.ToString();
    }

    public string GetInstructions()
    {
        if (!isActivated) return string.Empty;
        StringBuilder sb = new();
        sb.Append("TI: ");

        if (isWaitingForTakerSelection && !isHandlingTakerSelection) sb.Append("Select an outfield player from the awarded team to take the throw-in, ");
        if (isWaitingForOptionalMovementDecision) sb.Append("Press [M] for optional movement phase or [T] to throw now, ");
        if (isWaitingForThrowTypeSelection)
        {
            int headerTargetCount = GetAvailableHeaderThrowTargets().Count;
            sb.Append(headerTargetCount > 0
                ? "Press [P] for short throw to feet or [C] for throw to head, "
                : "Press [P] for short throw to feet, ");
        }
        if (isWaitingForGroundTarget) sb.Append("Select short throw-to-feet target (up to 6 hexes), ");
        if (isWaitingForHeaderTarget)
        {
            sb.Append(MatchManager.Instance != null && MatchManager.Instance.difficulty_level == 3
                ? "Select an eligible attacker within 6 for throw-to-head, "
                : "Select an eligible attacker within 6, then click again to confirm throw-to-head, ");
        }

        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2;
        return sb.ToString();
    }

    public void PopulateRoomDecisionContext(RoomDecisionContext context)
    {
        if (context == null || !isActivated)
        {
            return;
        }

        if (isRunningMandatoryMovement || isRunningOptionalMovement)
        {
            context.AddActionSummary("No Throw-In decision while Movement Phase is running");
            return;
        }

        if (isHandlingTakerSelection)
        {
            context.AddActionSummary("The Throw-In taker is on the way");
            return;
        }

        if (isWaitingForTakerSelection)
        {
            context.AddActionSummary("Click an outfield player from the awarded team to take the Throw-In");
            foreach (PlayerToken token in GetEligibleThrowersForDecision())
            {
                if (token == null)
                {
                    continue;
                }

                string tokenName = !string.IsNullOrWhiteSpace(token.playerName) ? token.playerName : token.name;
                context.AddTokenActionCandidate(
                    nameof(ThrowInManager),
                    RoomActionType.ThrowIn,
                    RoomDecisionStep.ChooseActor,
                    token,
                    $"Select {tokenName} for the Throw-In");
            }
        }

        if (isWaitingForOptionalMovementDecision)
        {
            context.AddKeyActionCandidate(
                nameof(ThrowInManager),
                RoomActionType.StartMovement,
                RoomDecisionStep.ChooseActionType,
                "M",
                "Press [M] for optional movement before the Throw-In");
            context.AddKeyActionCandidate(
                nameof(ThrowInManager),
                RoomActionType.ThrowIn,
                RoomDecisionStep.ChooseActionType,
                "T",
                "Press [T] to throw now");
        }

        if (isWaitingForThrowTypeSelection)
        {
            context.AddKeyActionCandidate(
                nameof(ThrowInManager),
                RoomActionType.GroundPass,
                RoomDecisionStep.ChooseActionType,
                "P",
                "Press [P] for short throw to feet");
            if (GetAvailableHeaderThrowTargets().Count > 0)
            {
                context.AddKeyActionCandidate(
                    nameof(ThrowInManager),
                    RoomActionType.HighPass,
                    RoomDecisionStep.ChooseActionType,
                    "C",
                    "Press [C] for throw to head");
            }
        }

        if (isWaitingForHeaderTarget)
        {
            context.AddActionSummary(currentHeaderThrowTarget != null
                ? "Click the selected throw-to-head target again to confirm"
                : "Click an eligible attacker within 6 for throw-to-head");

            foreach (HexCell hex in GetAvailableHeaderThrowTargets())
            {
                if (hex == null)
                {
                    continue;
                }

                AddThrowTargetCandidate(
                    context,
                    hex,
                    currentHeaderThrowTarget == hex
                        ? RoomDecisionStep.Confirm
                        : RoomDecisionStep.ChooseTarget);
            }
        }
    }

    private static void AddThrowTargetCandidate(RoomDecisionContext context, HexCell hex, RoomDecisionStep step)
    {
        if (context == null || hex == null)
        {
            return;
        }

        PlayerToken targetToken = hex.GetOccupyingToken();
        if (targetToken != null)
        {
            string tokenName = !string.IsNullOrWhiteSpace(targetToken.playerName)
                ? targetToken.playerName
                : targetToken.name;
            context.AddTargetTokenActionCandidate(
                nameof(ThrowInManager),
                RoomActionType.ThrowIn,
                step,
                targetToken,
                $"Throw to {tokenName}");
            return;
        }

        context.AddHexActionCandidate(
            nameof(ThrowInManager),
            RoomActionType.ThrowIn,
            step,
            hex,
            $"Throw to hex {hex.coordinates}");
    }

    private IEnumerable<PlayerToken> GetEligibleThrowersForDecision()
    {
        IEnumerable<PlayerToken> tokens = MatchManager.Instance?.playerTokenManager?.allTokens;
        if (tokens == null)
        {
            tokens = FindObjectsByType<PlayerToken>();
        }

        return tokens.Where(token => token != null && IsTokenEligibleThrower(token));
    }

    public bool? IsInstructionExpectingHomeTeam()
    {
        if (!isActivated)
        {
            return null;
        }

        return awardedTeam == MatchManager.TeamInAttack.Home;
    }
}
