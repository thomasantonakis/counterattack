using UnityEngine;
using System.Collections.Generic;
using System.Collections;
using System.Text;
using System.Linq;

public partial class FinalThirdManager : MonoBehaviour
{
    public const int StandardMovementRange = 6;

    private enum FinalThirdContext
    {
        None,
        SaveAndHoldK,
        OobGoalKick
    }

    [Header("Dependencies")]
    public Ball ball;
    public HexGrid hexGrid;
    public PlayerTokenManager playerTokenManager;
    public MovementPhaseManager movementPhaseManager;
    public HighPassManager highPassManager;
    public HeaderManager headerManager;
    [Header("Flags")]
    public bool bothSides = false;
    public bool isActivated = false;
    [SerializeField]
    private string currentTeamMoving = null; // attack, defense
    [SerializeField]
    private PlayerToken selectedToken;
    [SerializeField]
    private bool isWaitingForTokenSelection = false;
    [SerializeField]
    private bool isWaitingForTargetHex = false;
    [SerializeField]
    private bool isMovingToken = false;
    private HexCell hoveredMovementHex;
    public bool forfeitWasPressed = false;
    public bool isWaitingForWhatToDo = false;
    public bool isWaitingForSetPieceGoalKickChoice = false;
    [SerializeField]
    private bool useThomasDropBallAutoMovementRule = false;
    [SerializeField]
    private bool thisIsTheSecond = false;
    [SerializeField]
    private FinalThirdContext finalThirdContext = FinalThirdContext.None;
    [SerializeField]
    private HexCell setPieceGoalKickSpot = null;
    [SerializeField]
    private PlayerToken setPieceGoalKickGoalkeeper = null;
    [Header("Runtime Items")]
    [SerializeField]
    private List<PlayerToken> eligibleTokens;
    [SerializeField]
    private List<PlayerToken> currentMovableTokens;
    private int finalThirdEligiblePlayerCount;
    [SerializeField]
    private List<PlayerToken> movedTokens;
    [SerializeField]
    private List<PlayerToken> forfeitedTokens;

    internal IEnumerable<HexCell> GetMovementAvailabilityHexes()
    {
        if (!isActivated || isWaitingForWhatToDo || forfeitWasPressed || currentMovableTokens == null
            || !(isWaitingForTokenSelection || isWaitingForTargetHex || isMovingToken)
            || MatchManager.Instance?.difficulty_level is not (1 or 2)) yield break;

        foreach (var token in currentMovableTokens)
            if (IsActiveTokenOnPitch(token))
                yield return token.GetCurrentHex();
    }

    private void OnEnable()
    {
        GameInputManager.OnClick += OnClickReceived;
        GameInputManager.OnHover += OnHoverReceived;
        GameInputManager.OnKeyPress += OnKeyReceived;
    }

    private void OnDisable()
    {
        GameInputManager.OnClick -= OnClickReceived;
        GameInputManager.OnHover -= OnHoverReceived;
        ClearMovementHover();
        GameInputManager.OnKeyPress -= OnKeyReceived;
    }

    private void OnHoverReceived(PlayerToken token, HexCell hex)
    {
        // Keep the chosen destination intact while the token is travelling.
        if (isMovingToken) return;
        if (!isActivated || !isWaitingForTargetHex || selectedToken == null
            || MatchManager.Instance?.IsGameplayInputBlocked == true || hex == null
            || hex.GetOccupyingToken() != null || hexGrid == null || !hexGrid.highlightedHexes.Contains(hex))
        {
            ClearMovementHover();
            return;
        }
        if (hoveredMovementHex == hex) return;
        ClearMovementHover();
        hoveredMovementHex = hex;
        hex.HighlightHex("MovementDestinationHover");
    }

    private void ClearMovementHover()
    {
        if (hoveredMovementHex == null) return;
        var previous = hoveredMovementHex;
        hoveredMovementHex = null;
        previous.ResetHighlight();
        if (isActivated && isWaitingForTargetHex && hexGrid != null && hexGrid.highlightedHexes.Contains(previous))
            previous.HighlightHex("PaceAvailable");
    }

    private void OnClickReceived(PlayerToken token, HexCell hex)
    {
        if (isActivated)
        {
            GameInputManager.ConsumeCurrentClick(
                nameof(FinalThirdManager),
                GetFinalThirdClickAction(token, hex),
                GetFinalThirdClickOutcome(token, hex),
                BuildFinalThirdClickDetails(token, hex),
                consumedByHomeTeam: IsInstructionExpectingHomeTeam());
            StartCoroutine(HandleMouseInput(token, hex));
        }
    }

    private void OnKeyReceived(KeyPressData keyData)
    {
        if (keyData.isConsumed) return;
        if (isActivated)
        {
            if (!isWaitingForWhatToDo && IsForfeitKey(keyData.key))
            {
                if (isMovingToken)
                {
                    return;
                }

                keyData.Consume(nameof(FinalThirdManager), IsInstructionExpectingHomeTeam());
                ForfeitTurn();
            }
            if (isWaitingForWhatToDo && !isWaitingForSetPieceGoalKickChoice && keyData.key == KeyCode.D)
            {
                keyData.Consume(nameof(FinalThirdManager), IsInstructionExpectingHomeTeam());
                DropBall();
            }
            else if (isWaitingForWhatToDo && !isWaitingForSetPieceGoalKickChoice && keyData.key == KeyCode.K)
            {
                keyData.Consume(nameof(FinalThirdManager), IsInstructionExpectingHomeTeam());
                GKKick();
            }
            else if (isWaitingForWhatToDo && isWaitingForSetPieceGoalKickChoice && keyData.key == KeyCode.P)
            {
                keyData.Consume(nameof(FinalThirdManager), IsInstructionExpectingHomeTeam());
                StandardGoalKickPass();
            }
            else if (isWaitingForWhatToDo && isWaitingForSetPieceGoalKickChoice && keyData.key == KeyCode.K)
            {
                keyData.Consume(nameof(FinalThirdManager), IsInstructionExpectingHomeTeam());
                GKKick();
            }
        }
    }

    private static bool IsForfeitKey(KeyCode key)
    {
        return key == KeyCode.Return
            || key == KeyCode.KeypadEnter;
    }


    public void TriggerFinalThirdPhase(bool bothSides = false)
    {
        ClearSpecialFinalThirdContext();
        TriggerFinalThirdPhaseInternal(bothSides);
    }

    public void TriggerSaveAndHoldFinalThirds()
    {
        ClearSpecialFinalThirdContext();
        finalThirdContext = FinalThirdContext.SaveAndHoldK;
        TriggerFinalThirdPhaseInternal(true);
    }

    public void TriggerOobGoalKickFinalThirds(HexCell goalKickSpot, PlayerToken goalkeeper)
    {
        ClearSpecialFinalThirdContext();
        finalThirdContext = FinalThirdContext.OobGoalKick;
        setPieceGoalKickSpot = goalKickSpot;
        setPieceGoalKickGoalkeeper = goalkeeper;
        StartCoroutine(TriggerOobGoalKickFinalThirdsAfterGoalkeeperReady());
    }

    private IEnumerator TriggerOobGoalKickFinalThirdsAfterGoalkeeperReady()
    {
        if (!IsOobGoalKickSpotBlockedByNonGoalkeeper())
        {
            yield return StartCoroutine(MoveGoalkeeperToGoalKickSpotIfNeeded());
        }

        TriggerFinalThirdPhaseInternal(true);
    }

    private void TriggerFinalThirdPhaseInternal(bool bothSides = false)
    {
        isActivated = true;
        this.bothSides = bothSides;
        int f3Side = ball.GetCurrentHex().isInFinalThird; // 1 = Right F3, -1 = Left F3, 0 = No F3
        if (f3Side == 0)
        {
            isActivated = false;
            return; // No F3 triggered
        }

        if (bothSides) eligibleTokens = GetAllTokens(-f3Side);
        else eligibleTokens = GetAllTokens(f3Side);
        
        if (eligibleTokens.Count == 0)
        {
            if (IsFirstOobGoalKickFinalThird() && !IsOobGoalKickSpotBlockedByNonGoalkeeper())
            {
                StartCoroutine(MoveGoalkeeperAndStartOppositeFinalThird());
                return;
            }

            if (thisIsTheSecond)
            {
                if (IsSaveAndHoldKContext() || IsOobGoalKickContext())
                {
                    Debug.Log("No Tokens in the opposite Final Third. Moving to the goalkeeper post-F3 decision.");
                    EnterGoalkeeperDecisionAfterDoubleFinalThirds();
                }
                else
                {
                    Debug.Log("No Tokens in the opposite Final Third. Ending generic Final Third phase.");
                    EndF3Phase();
                }
                return;
            }

            if (bothSides && IsSaveAndHoldKContext())
            {
                Debug.Log("Nobody can move on the goalkeeper's side. Moving to the opposite Final Third.");
                thisIsTheSecond = true;
                TriggerFinalThirdPhaseInternal();
                return;
            }

            isActivated = false;
            Debug.Log("No Tokens in the Final Third! Skipping!");
            return; // No Eligible Tokens
        }
        MatchManager.Instance?.SuspendOrdinaryActionsForFinalThird();
        movedTokens = new List<PlayerToken>();
        forfeitedTokens = new List<PlayerToken>();
        currentTeamMoving = "attack";
        MatchManager.Instance?.RecordFinalThirdPhaseStarted(
            FormatFinalThirdContext(),
            bothSides,
            thisIsTheSecond,
            currentTeamMoving,
            eligibleTokens.Count);
        StartCoroutine(HandleF3Movement());
    }

    private List<PlayerToken> GetAllTokens(int f3Side)
    {
        List<PlayerToken> initList = playerTokenManager.allTokens
            .Where(IsActiveTokenOnPitch)
            .Where(token => token.GetCurrentHex().isInFinalThird == -f3Side)  // Opposite F3
            .Where(token => !movementPhaseManager.stunnedTokens.Contains(token))
            .Where(token => !headerManager.attackerWillJump.Contains(token))
            .Where(token => !headerManager.defenderWillJump.Contains(token))
            .ToList();

        if (IsFirstOobGoalKickFinalThird())
        {
            PlayerToken spotOccupant = setPieceGoalKickSpot != null ? setPieceGoalKickSpot.GetOccupyingToken() : null;
            if (spotOccupant != null
                && spotOccupant != setPieceGoalKickGoalkeeper
                && spotOccupant.GetCurrentHex() != null
                && spotOccupant.GetCurrentHex().isInFinalThird == -f3Side
                && !initList.Contains(spotOccupant))
            {
                initList.Add(spotOccupant);
            }
        }

        return initList;
    }

    private static bool IsActiveTokenOnPitch(PlayerToken token)
    {
        return token != null
            && token.isPlaying
            && !token.isSentOff
            && token.GetCurrentHex() != null;
    }
    
    private List<PlayerToken> GetCurrentTeamTokens()
    {
        // Debug.Log($"hello from GetCurrentTeamTokens, currentTeamMoving: {currentTeamMoving}");;
        if (currentTeamMoving == "attack")
            return eligibleTokens.Where(token => token.isAttacker).ToList();
        else
            return eligibleTokens.Where(token => !token.isAttacker).ToList();
    }

    public IEnumerator  HandleMouseInput(PlayerToken inputToken, HexCell inputCell)
    {
        if (isMovingToken)
        {
            yield break;
        }

        if (
            inputToken != null // Clicked on a Token
            && (
                isWaitingForTokenSelection // Waiting for a Token to select
                // OR we had selected and thus we are waiting for a Hex
                // but we clicked a token that is not the selected
                || (selectedToken != inputToken && isWaitingForTargetHex)
            )
        )
        {
            HandleTokenSelectionForF3(inputToken);
        }
        if (
            isWaitingForTargetHex // We already have clicked a token
            && selectedToken != null // and we selected it
            && inputToken == null // and we now DID NOT click on a token
            && inputCell != null // We clicked on a Hex
        )
        {
            yield return StartCoroutine(ConfirmTokenMove(inputCell));
        }
    }

    private IEnumerator HandleF3Movement()
    {
        isWaitingForTokenSelection = true;
        currentMovableTokens = GetCurrentTeamTokens();
        if (IsFirstOobGoalKickFinalThird())
        {
            currentMovableTokens.Remove(setPieceGoalKickGoalkeeper);
        }
        ApplyOobGoalKickSpotBlockerMovableTokenRule();
        ApplyOobGoalKickDefenseClearanceMovableTokenRules();

        if (currentMovableTokens.Count == 0)  // <- Add this check
        {
            if (IsOobGoalKickSpotBlockedByCurrentTeam())
            {
                PlayerToken blocker = setPieceGoalKickSpot.GetOccupyingToken();
                currentMovableTokens.Add(blocker);
                if (!eligibleTokens.Contains(blocker))
                {
                    eligibleTokens.Add(blocker);
                }
            }
        }

        finalThirdEligiblePlayerCount = currentMovableTokens.Count;
        if (currentMovableTokens.Count == 0)
        {
            if (TryAdvanceEmptyOobGoalKickStep())
            {
                yield break;
            }

            Debug.Log($"No movable tokens for {currentTeamMoving}. Skipping...");
            StartCoroutine(NextF3Phase());
            yield break;
        }
        forfeitWasPressed = false; // ✅ Allow listening for forfeit
        // // TODO: Make this more informative.
        // Debug.Log($"Final Third Moves - {currentTeamMoving} Team Moving, currentMovableTokens has {currentMovableTokens.Count} items");
        while (currentMovableTokens.Count > 0)
        {
            isWaitingForTargetHex = false;
            isWaitingForTokenSelection = true;
            yield return new WaitUntil(() => selectedToken != null || forfeitWasPressed);
            // ✅ Exit immediately if forfeit is triggered
            if (forfeitWasPressed)
            {
                Debug.Log("Forfeit detected during F3 movement. Exiting movement phase.");
                break;
            }
            onlineAcknowledgedSelection = selectedToken;
            isWaitingForTargetHex = true;
            isWaitingForTokenSelection = false;
            yield return new WaitUntil(() => (!isWaitingForTargetHex && !isMovingToken) || forfeitWasPressed);
            // ✅ Exit immediately if forfeit is triggered
            if (forfeitWasPressed)
            {
                Debug.Log("Forfeit detected while waiting for target hex. Exiting movement phase.");
                break;
            }
        }
        forfeitWasPressed = false; // ✅ Reset flag after movement phase
        Debug.Log($"{currentTeamMoving} Final Third Movement Phase Done.");
        StartCoroutine(NextF3Phase());
    }

    public void HandleTokenSelectionForF3(PlayerToken token)
    {
        ClearMovementHover();
        hexGrid.ClearHighlightedHexes();
        if (token == null)
        {
            Debug.Log("This is NOT a Token");
            selectedToken = null; 
            isWaitingForTargetHex = false;
            isWaitingForTokenSelection = true;
            return;
        }
        if (currentMovableTokens == null)
        {
            Debug.LogError("currentMovableTokens is null! Has HandleF3Movement() started?");
            selectedToken = null; 
            isWaitingForTargetHex = false;
            isWaitingForTokenSelection = true;
            return;
        }
        if (!eligibleTokens.Contains(token))
        {
            // TODO, check which Token was clicked and provide relevant Message
            Debug.Log("This is not an eligible Player");
            selectedToken = null; 
            isWaitingForTargetHex = false;
            isWaitingForTokenSelection = true;
            return;
        }
        if (!token.isAttacker && currentTeamMoving == "attack")
        {
            Debug.Log($"{token.name} is a defender and we are currently in the Attacking part of the F3 Move");
            selectedToken = null; 
            isWaitingForTargetHex = false;
            isWaitingForTokenSelection = true;
            return;            
        }
        if (token.isAttacker && currentTeamMoving != "attack")
        {
            Debug.Log($"{token.name} is an attacker and we are currently in the Defensive part of the F3 Move");
            selectedToken = null; 
            isWaitingForTargetHex = false;
            isWaitingForTokenSelection = true;
            return;            
        }
        if (movedTokens.Contains(token))
        {
            Debug.Log("This Token has already moved in current F3 Move");
            selectedToken = null;
            isWaitingForTargetHex = false;
            isWaitingForTokenSelection = true;
            return;
        }
        if (token == setPieceGoalKickGoalkeeper && IsFirstOobGoalKickFinalThird())
        {
            Debug.Log("The goal-kick goalkeeper does not need a Final Third move before taking the Goal Kick.");
            selectedToken = null;
            isWaitingForTargetHex = false;
            isWaitingForTokenSelection = true;
            return;
        }
        if (!currentMovableTokens.Contains(token))
        {
            Debug.Log($"{token.name} is not currently movable in this Final Third step.");
            selectedToken = null;
            isWaitingForTargetHex = false;
            isWaitingForTokenSelection = true;
            return;
        }
        selectedToken = token;
        onlineAcknowledgedSelection = null;
        int movementRange = GetF3MovementRangeForToken(selectedToken);
        movementPhaseManager.HighlightValidMovementHexes(selectedToken, movementRange);
        ApplyContextualMovementHighlights(selectedToken);
        Debug.Log($"{token.name} selected for F3 move.");
        isWaitingForTokenSelection = false;
        isWaitingForTargetHex = true;

    }

    public IEnumerator ConfirmTokenMove(HexCell targetHex)
    {
        if (!hexGrid.highlightedHexes.Contains(targetHex))
        {
            Debug.LogWarning("Invalid move! Selected hex is not in the highlighted movement options.");
            yield break;
        }
        bool isNonGoalkeeperClearingGoalKickSpot = IsNonGoalkeeperClearingGoalKickSpot(selectedToken);
        if (targetHex.isInPenaltyBox == 0
            && selectedToken == ball.GetCurrentHex().GetOccupyingToken()
            && IsFirstSaveAndHoldKFinalThird()
            && !isNonGoalkeeperClearingGoalKickSpot)
        {
            Debug.LogWarning("It would be best if the GoalKeeper does not walk out of the box with the ball in their hands to avoid a RED CARD!");
            yield break;
        }
        if (IsFirstOobGoalKickFinalThird()
            && targetHex == setPieceGoalKickSpot
            && selectedToken != setPieceGoalKickGoalkeeper)
        {
            Debug.LogWarning("The Goal Kick spot must be left free for the goalkeeper.");
            yield break;
        }
        List<HexCell> gkZoi = ball.GetCurrentHex().GetNeighbors(hexGrid).ToList();
        if (IsSaveAndHoldCurrentSideDefenseTurn() && gkZoi.Contains(targetHex))
        {
            Debug.LogWarning("Invalid move! You cannot land on the Ball's ZOI as it is held by the  attacking GK.");
            yield break;
        }
        PlayerToken movingToken = selectedToken;
        bool startedOnGoalKickSpotAsNonGoalkeeper = IsNonGoalkeeperClearingGoalKickSpot(movingToken);
        bool shouldCarryBall = movingToken == ball.GetCurrentHex()?.GetOccupyingToken()
            && !startedOnGoalKickSpotAsNonGoalkeeper;

        movedTokens.Add(movingToken);
        currentMovableTokens.Remove(movingToken);
        isWaitingForTargetHex = false;
        isMovingToken = true;
        selectedToken = null;
        yield return StartCoroutine(movementPhaseManager.MoveTokenToHex(
            targetHex,
            movingToken,
            isCalledDuringMovement: false,
            shouldCountForDistance: true,
            shouldCarryBall: shouldCarryBall));

        if (startedOnGoalKickSpotAsNonGoalkeeper && !IsOobGoalKickSpotBlockedByNonGoalkeeper())
        {
            yield return StartCoroutine(MoveGoalkeeperToGoalKickSpotIfNeeded());
        }

        isMovingToken = false;
        ClearMovementHover();
    }

    private IEnumerator NextF3Phase()
    {
        forfeitWasPressed = false;
        if (currentTeamMoving == "attack")
        {
            currentTeamMoving = "defense";
            // Debug.Log($"Starting HandleF3Movement, with currentTeamMoving: {currentTeamMoving}");
            StartCoroutine(HandleF3Movement());
        }
        else // defense just ended
        {
            if (bothSides)
            {
                if (IsFirstOobGoalKickFinalThird())
                {
                    if (HasOobGoalKickDefensiveTokensInPenaltyBox())
                    {
                        Debug.LogWarning("Goal Kick side penalty box still has non-goalkeeper defensive tokens. Continuing defensive clearance before opposite-side Final Thirds.");
                        currentTeamMoving = "defense";
                        StartCoroutine(HandleF3Movement());
                        yield break;
                    }

                    if (IsOobGoalKickSpotBlockedByNonGoalkeeper())
                    {
                        PlayerToken blocker = setPieceGoalKickSpot.GetOccupyingToken();
                        Debug.LogWarning($"{blocker.name} must leave the Goal Kick spot before opposite-side Final Thirds can begin.");
                        currentTeamMoving = blocker.isAttacker ? "attack" : "defense";
                        if (!eligibleTokens.Contains(blocker))
                        {
                            eligibleTokens.Add(blocker);
                        }
                        StartCoroutine(HandleF3Movement());
                        yield break;
                    }

                    yield return StartCoroutine(MoveGoalkeeperToGoalKickSpotIfNeeded());
                }

                Debug.Log("First F3 phase finished, waiting for second...");
                thisIsTheSecond = true;
                TriggerFinalThirdPhaseInternal(); // without both sides
            }
            else 
            {
                if (thisIsTheSecond && (IsSaveAndHoldKContext() || IsOobGoalKickContext())) EnterGoalkeeperDecisionAfterDoubleFinalThirds();
                else EndF3Phase();
            }
        }
        yield break;
    }

    private void EnterGoalkeeperDecisionAfterDoubleFinalThirds()
    {
        bool isOobGoalKickChoice = IsOobGoalKickContext();
        if (isOobGoalKickChoice)
        {
            if (!EnsureSetPieceGoalKickGoalkeeperReady())
            {
                return;
            }

            PlayerToken goalkeeper = setPieceGoalKickGoalkeeper;
            EndF3Phase(preserveGoalKickContext: true);
            isWaitingForWhatToDo = false;
            isWaitingForSetPieceGoalKickChoice = false;
            isActivated = false;
            thisIsTheSecond = false;
            bothSides = false;
                ShotManager shotManager = MatchManager.Instance != null
                    ? MatchManager.Instance.shotManager
                    : FindAnyObjectByType<ShotManager>();
                if (shotManager != null && shotManager.HasDeferredShotActionResolution)
                {
                    shotManager.CompleteDeferredShotActionResolution(() =>
                    {
                        MatchManager.Instance.BroadcastGoalKickRestartOptions(goalkeeper);
                        ClearSetPieceGoalKickContext();
                        Debug.Log("Goal Kick restart ready after stoppage roll: MatchManager is offering [P] Standard Pass or [K] Goalkeeper Kick.");
                    });
                    return;
                }

                MatchManager.Instance.BroadcastGoalKickRestartOptions(goalkeeper);
                ClearSetPieceGoalKickContext();
                Debug.Log("Goal Kick restart ready: MatchManager is offering [P] Standard Pass or [K] Goalkeeper Kick.");
                return;
            }

        EndF3Phase(preserveGoalKickContext: isOobGoalKickChoice);
        isWaitingForWhatToDo = true;
        isWaitingForSetPieceGoalKickChoice = isOobGoalKickChoice;
        isActivated = true;
        Debug.Log($"GK has to decide what to do: [D]rop the ball and play on? OR Play the GK [Kick] as a High pass enywhere except the opposite Final Third?");
    }

    private void EndF3Phase(bool preserveGoalKickContext = false)
    {
        ClearMovementHover();
        string context = FormatFinalThirdContext();
        bool completedBothSides = bothSides;
        bool completedSecondPhase = thisIsTheSecond;
        string movedTokenKeys = FormatTokenKeys(movedTokens);
        string forfeitedTokenKeys = FormatTokenKeys(forfeitedTokens);
        bool stopPlayRestartPending = MatchManager.Instance != null
            && MatchManager.Instance.IsStopPlayRestartPending;
        bool shouldRefreshAvailableActions = !preserveGoalKickContext
            && !IsSaveAndHoldKContext()
            && !IsOobGoalKickContext()
            && !stopPlayRestartPending;

        MatchManager.Instance?.RecordFinalThirdPhaseEnded(
            context,
            completedBothSides,
            completedSecondPhase,
            movedTokenKeys,
            forfeitedTokenKeys);

        forfeitWasPressed = false;
        eligibleTokens?.Clear();
        currentMovableTokens?.Clear();
        movedTokens?.Clear();
        if (forfeitedTokens != null)
        {
            forfeitedTokens.Clear();
        }
        currentTeamMoving = null;
        Debug.Log("Final Third Phase Completed. Resuming gameplay.");
        isWaitingForTokenSelection = false;
        isWaitingForTargetHex = false;
        isMovingToken = false;
        isActivated = false;
        if (!preserveGoalKickContext && !bothSides && thisIsTheSecond)
        {
            ClearSpecialFinalThirdContext();
            isWaitingForSetPieceGoalKickChoice = false;
        }
        if (!preserveGoalKickContext)
        {
            thisIsTheSecond = false;
            this.bothSides = false;
        }

        if (shouldRefreshAvailableActions)
        {
            MatchManager.Instance?.RefreshAvailableActionsForCurrentState();
        }
    }

    private string GetFinalThirdClickAction(PlayerToken token, HexCell hex)
    {
        if (isWaitingForTokenSelection || token != null)
        {
            return "final_third_token_selection";
        }

        if (isWaitingForTargetHex)
        {
            return "final_third_target_selection";
        }

        return "final_third_click";
    }

    private string GetFinalThirdClickOutcome(PlayerToken token, HexCell hex)
    {
        if (isWaitingForTokenSelection || token != null)
        {
            return token != null ? "selected" : "invalid_token";
        }

        if (isWaitingForTargetHex)
        {
            return hex != null && hexGrid != null && hexGrid.highlightedHexes.Contains(hex)
                ? "target_selected"
                : "invalid_target";
        }

        return "consumed";
    }

    private Dictionary<string, string> BuildFinalThirdClickDetails(PlayerToken token, HexCell hex)
    {
        return new Dictionary<string, string>
        {
            ["clickedTokenKey"] = MatchManager.GetStableTokenKey(token) ?? string.Empty,
            ["clickedHex"] = FormatHex(hex),
            ["selectedTokenKey"] = MatchManager.GetStableTokenKey(selectedToken) ?? string.Empty,
            ["currentTeamMoving"] = currentTeamMoving ?? string.Empty,
            ["isWaitingForTokenSelection"] = isWaitingForTokenSelection.ToString(),
            ["isWaitingForTargetHex"] = isWaitingForTargetHex.ToString(),
            ["context"] = FormatFinalThirdContext()
        };
    }

    private string FormatFinalThirdContext()
    {
        return finalThirdContext.ToString();
    }

    private static string FormatTokenKeys(IEnumerable<PlayerToken> tokens)
    {
        if (tokens == null)
        {
            return string.Empty;
        }

        return string.Join(
            ",",
            tokens
                .Select(MatchManager.GetStableTokenKey)
                .Where(tokenKey => !string.IsNullOrWhiteSpace(tokenKey)));
    }

    private static string FormatHex(HexCell hex)
    {
        return hex == null
            ? string.Empty
            : $"{hex.coordinates.x},{hex.coordinates.z}";
    }

    public void ForfeitTurn()
    {
        if (!CanForfeitCurrentF3Move(logWarnings: true))
        {
            return;
        }

        // yield return null;
        ClearMovementHover();
        forfeitWasPressed = true;
        hexGrid.ClearHighlightedHexes();
        Debug.Log("Forfeiting Current F3 Moves.");
        isWaitingForTargetHex = false; // Avoid soft-locks
        isMovingToken = false;
        isWaitingForTokenSelection = false; // Avoid soft-locks
        selectedToken = null;  // Clear selected token
        if (forfeitedTokens == null)
        {
            forfeitedTokens = new List<PlayerToken>();
        }

        if (currentMovableTokens == null)
        {
            return;
        }

        foreach (PlayerToken token in currentMovableTokens)
        {
            if (token != null && !forfeitedTokens.Contains(token))
            {
                forfeitedTokens.Add(token);
            }
        }
        currentMovableTokens.Clear();
    }

    private bool CanForfeitCurrentF3Move(bool logWarnings)
    {
        if (IsOobGoalKickSpotBlockedByCurrentTeam())
        {
            if (logWarnings)
            {
                PlayerToken blocker = setPieceGoalKickSpot.GetOccupyingToken();
                Debug.LogWarning($"{blocker.name} must move off the Goal Kick spot before this Final Third move can be forfeited.");
            }
            return false;
        }

        if (IsOobGoalKickDefenseClearanceTurn() && HasOobGoalKickDefensiveTokensInPenaltyBox())
        {
            if (logWarnings)
            {
                Debug.LogWarning("All non-goalkeeper defensive tokens must leave the Goal Kick side penalty box before this Final Third move can be forfeited.");
            }
            return false;
        }

        if (IsSaveAndHoldCurrentSideDefenseTurn() && HasDefenderInBallHoldingGoalkeeperZoi())
        {
            if (logWarnings)
            {
                Debug.LogWarning("Defenders must clear the goalkeeper's zone of influence before this Final Third move can be forfeited.");
            }
            return false;
        }

        return true;
    }

    private bool TryAdvanceEmptyOobGoalKickStep()
    {
        if (!IsFirstOobGoalKickFinalThird())
        {
            return false;
        }

        if (currentTeamMoving == "attack")
        {
            Debug.Log("No attacking outfield Goal Kick-side Final Third moves are required. Checking defensive clearance.");
            StartCoroutine(NextF3Phase());
            return true;
        }

        if (currentTeamMoving == "defense"
            && !HasOobGoalKickDefensiveTokensInPenaltyBox()
            && !IsOobGoalKickSpotBlockedByCurrentTeam())
        {
            Debug.Log("No defensive Goal Kick-side clearance is required. Continuing Goal Kick Final Third flow.");
            StartCoroutine(NextF3Phase());
            return true;
        }

        return false;
    }

    private bool IsSaveAndHoldKContext()
    {
        return finalThirdContext == FinalThirdContext.SaveAndHoldK;
    }

    private bool IsOobGoalKickContext()
    {
        return finalThirdContext == FinalThirdContext.OobGoalKick;
    }

    private bool IsFirstSaveAndHoldKFinalThird()
    {
        return IsSaveAndHoldKContext()
            && bothSides
            && !thisIsTheSecond;
    }

    private bool IsFirstOobGoalKickFinalThird()
    {
        return IsOobGoalKickContext()
            && bothSides
            && !thisIsTheSecond
            && setPieceGoalKickSpot != null;
    }

    private bool IsSaveAndHoldCurrentSideDefenseTurn()
    {
        return IsFirstSaveAndHoldKFinalThird() && currentTeamMoving == "defense";
    }

    private bool IsOobGoalKickSpotBlockedByNonGoalkeeper()
    {
        if (!IsOobGoalKickContext() || setPieceGoalKickSpot == null)
        {
            return false;
        }

        PlayerToken occupant = setPieceGoalKickSpot.GetOccupyingToken();
        return occupant != null && occupant != setPieceGoalKickGoalkeeper;
    }

    private bool IsOobGoalKickSpotBlockedByCurrentTeam()
    {
        if (!IsOobGoalKickSpotBlockedByNonGoalkeeper())
        {
            return false;
        }

        PlayerToken occupant = setPieceGoalKickSpot.GetOccupyingToken();
        return currentTeamMoving == "attack"
            ? occupant.isAttacker
            : currentTeamMoving == "defense" && !occupant.isAttacker;
    }

    private bool IsNonGoalkeeperClearingGoalKickSpot(PlayerToken token)
    {
        return IsFirstOobGoalKickFinalThird()
            && token != null
            && token != setPieceGoalKickGoalkeeper
            && token.GetCurrentHex() == setPieceGoalKickSpot;
    }

    private bool IsOobGoalKickDefenseClearanceTurn()
    {
        return IsFirstOobGoalKickFinalThird() && currentTeamMoving == "defense";
    }

    private bool IsOobGoalKickCurrentSideDefenderToken(PlayerToken token)
    {
        if (!IsOobGoalKickDefenseClearanceTurn()
            || token == null
            || token == setPieceGoalKickGoalkeeper
            || token.isAttacker
            || setPieceGoalKickSpot == null)
        {
            return false;
        }

        HexCell tokenHex = token.GetCurrentHex();
        return tokenHex != null;
    }

    private bool IsOobGoalKickDefenseClearanceToken(PlayerToken token)
    {
        if (!IsOobGoalKickCurrentSideDefenderToken(token))
        {
            return false;
        }

        HexCell tokenHex = token.GetCurrentHex();
        return tokenHex != null
            && tokenHex.isInPenaltyBox == setPieceGoalKickSpot.isInPenaltyBox;
    }

    private bool HasOobGoalKickDefensiveTokensInPenaltyBox()
    {
        return GetOobGoalKickDefensiveTokensInPenaltyBox().Count > 0;
    }

    private List<PlayerToken> GetOobGoalKickDefensiveTokensInPenaltyBox()
    {
        if (!IsOobGoalKickDefenseClearanceTurn())
        {
            return new List<PlayerToken>();
        }

        return playerTokenManager.allTokens
            .Where(IsOobGoalKickDefenseClearanceToken)
            .ToList();
    }

    private bool HasDefenderInBallHoldingGoalkeeperZoi()
    {
        HexCell ballHex = ball.GetCurrentHex();
        if (ballHex == null)
        {
            return false;
        }

        HashSet<HexCell> goalkeeperZoi = new(ballHex.GetNeighbors(hexGrid));
        return playerTokenManager.allTokens
            .Where(token => token != null && !token.isAttacker)
            .Select(token => token.GetCurrentHex())
            .Any(hex => hex != null && goalkeeperZoi.Contains(hex));
    }

    private void ApplyOobGoalKickDefenseClearanceMovableTokenRules()
    {
        if (!IsOobGoalKickDefenseClearanceTurn())
        {
            return;
        }

        List<PlayerToken> clearanceTokens = GetOobGoalKickDefensiveTokensInPenaltyBox();

        if (clearanceTokens.Count == 0)
        {
            return;
        }

        foreach (PlayerToken clearanceToken in clearanceTokens)
        {
            if (!eligibleTokens.Contains(clearanceToken))
            {
                eligibleTokens.Add(clearanceToken);
            }

            movedTokens.Remove(clearanceToken);
            if (!currentMovableTokens.Contains(clearanceToken))
            {
                currentMovableTokens.Add(clearanceToken);
            }
        }
    }

    private void ApplyOobGoalKickSpotBlockerMovableTokenRule()
    {
        if (!IsOobGoalKickSpotBlockedByCurrentTeam())
        {
            return;
        }

        PlayerToken blocker = setPieceGoalKickSpot.GetOccupyingToken();
        if (blocker == null)
        {
            return;
        }

        if (!eligibleTokens.Contains(blocker))
        {
            eligibleTokens.Add(blocker);
        }

        if (!currentMovableTokens.Contains(blocker))
        {
            currentMovableTokens.Add(blocker);
        }

        movedTokens.Remove(blocker);
    }

    private int GetF3MovementRangeForToken(PlayerToken token)
    {
        if (IsOobGoalKickCurrentSideDefenderToken(token))
        {
            return GetMinimumOobGoalKickDefenderExitRange(token);
        }

        return StandardMovementRange;
    }

    // Read-only planning uses the same range and contextual restrictions as
    // selection, without selecting a token or changing highlighted hexes.
    public IEnumerable<HexCell> GetMovementDestinationsForDecisionPreview(PlayerToken token)
    {
        if (!isActivated || token?.GetCurrentHex() == null || hexGrid == null
            || currentMovableTokens?.Contains(token) != true)
            return System.Array.Empty<HexCell>();

        return HexGridUtils.GetReachableHexes(hexGrid, token.GetCurrentHex(), GetF3MovementRangeForToken(token))
            .reachableHexes.Where(hex => hex != null && !hex.isAttackOccupied && !hex.isDefenseOccupied
                && IsContextualMovementDestination(token, hex));
    }

    private int GetMinimumOobGoalKickDefenderExitRange(PlayerToken token)
    {
        HexCell startHex = token != null ? token.GetCurrentHex() : null;
        if (startHex == null)
        {
            return 6;
        }

        for (int range = 6; range <= 30; range++)
        {
            var (reachableHexes, _) = HexGridUtils.GetReachableHexes(hexGrid, startHex, range);
            if (reachableHexes.Any(IsOobGoalKickDefenderExitDestination))
            {
                return range;
            }
        }

        Debug.LogWarning($"{token.name} has no reachable exit hex from the Goal Kick side penalty box. Keeping the normal F3 range.");
        return 6;
    }

    private void ApplyContextualMovementHighlights(PlayerToken token)
    {
        FilterHighlightedHexes(hex => IsContextualMovementDestination(token, hex));
        if (IsOobGoalKickCurrentSideDefenderToken(token) && hexGrid.highlightedHexes.Count == 0)
            Debug.LogWarning($"{token.name} has no legal Goal Kick clearance destination from {token.GetCurrentHex()?.coordinates.ToString() ?? "unknown hex"}.");
    }

    private bool IsContextualMovementDestination(PlayerToken token, HexCell hex)
    {
        if (hex == null || hex.isOutOfBounds) return false;
        if (IsOobGoalKickCurrentSideDefenderToken(token))
            return IsOobGoalKickDefenderExitDestination(hex);

        if (IsFirstSaveAndHoldKFinalThird() && currentTeamMoving == "attack" && token == ball.GetCurrentHex()?.GetOccupyingToken())
            return hex.isInPenaltyBox != 0;

        if (IsSaveAndHoldCurrentSideDefenseTurn())
            return !ball.GetCurrentHex().GetNeighbors(hexGrid).Contains(hex);

        return true;
    }

    private void FilterHighlightedHexes(System.Func<HexCell, bool> predicate)
    {
        List<HexCell> filteredHexes = hexGrid.highlightedHexes
            .Where(predicate)
            .ToList();
        hexGrid.ClearHighlightedHexes();
        foreach (HexCell hex in filteredHexes)
        {
            if (!hexGrid.highlightedHexes.Contains(hex))
            {
                hexGrid.highlightedHexes.Add(hex);
                hex.HighlightHex("PaceAvailable");
            }
        }
    }

    private bool IsOobGoalKickDefenderExitDestination(HexCell hex)
    {
        return hex != null
            && !hex.isOutOfBounds
            && (setPieceGoalKickSpot == null || hex.isInPenaltyBox != setPieceGoalKickSpot.isInPenaltyBox)
            && hex != setPieceGoalKickSpot
            && !hex.isAttackOccupied
            && !hex.isDefenseOccupied;
    }

    private IEnumerator MoveGoalkeeperAndStartOppositeFinalThird()
    {
        yield return StartCoroutine(MoveGoalkeeperToGoalKickSpotIfNeeded());
        Debug.Log("No Tokens in the Goal Kick side Final Third. Moving to opposite-side Final Thirds.");
        thisIsTheSecond = true;
        TriggerFinalThirdPhaseInternal();
    }

    private IEnumerator MoveGoalkeeperToGoalKickSpotIfNeeded()
    {
        if (setPieceGoalKickGoalkeeper == null || setPieceGoalKickSpot == null)
        {
            yield break;
        }

        if (setPieceGoalKickGoalkeeper.GetCurrentHex() == setPieceGoalKickSpot)
        {
            ball.PlaceAtCell(setPieceGoalKickSpot);
            MatchManager.Instance.SetLastToken(setPieceGoalKickGoalkeeper);
            yield break;
        }

        HexCell oldHex = setPieceGoalKickGoalkeeper.GetCurrentHex();
        if (oldHex != null && (oldHex.GetOccupyingToken() == null || oldHex.GetOccupyingToken() == setPieceGoalKickGoalkeeper))
        {
            oldHex.occupyingToken = null;
            oldHex.isAttackOccupied = false;
            oldHex.isDefenseOccupied = false;
            oldHex.ResetHighlight();
        }

        setPieceGoalKickSpot.occupyingToken = null;
        setPieceGoalKickSpot.isAttackOccupied = true;
        setPieceGoalKickSpot.isDefenseOccupied = false;
        setPieceGoalKickGoalkeeper.isAttacker = true;
        yield return StartCoroutine(setPieceGoalKickGoalkeeper.JumpToHex(setPieceGoalKickSpot));
        ball.PlaceAtCell(setPieceGoalKickSpot);
        setPieceGoalKickSpot.HighlightHex("isAttackOccupied");
        MatchManager.Instance.SetLastToken(setPieceGoalKickGoalkeeper);
        Debug.Log($"{setPieceGoalKickGoalkeeper.name} moves onto the cleared Goal Kick spot to take the Goal Kick.");
    }

    public void DropBall()
    {
        MatchManager.Instance.MarkGoalkeeperDeliberateDrop(ball.GetCurrentHex()?.GetOccupyingToken());
        isWaitingForWhatToDo = false;
        isWaitingForSetPieceGoalKickChoice = false;
        isActivated = false;
        thisIsTheSecond = false;
        bothSides = false;
        string gkWithBall = ball.GetCurrentHex()?.GetOccupyingToken()?.name ?? "The goalkeeper";
        ClearSpecialFinalThirdContext();

        if (useThomasDropBallAutoMovementRule)
        {
            movementPhaseManager.ResetMovementPhase();
            movementPhaseManager.ActivateMovementPhase();
            movementPhaseManager.CommitToAction();
            Debug.Log($"{gkWithBall} drops the ball at feet and commits to Movement Phase.");
            return;
        }

        MatchManager.Instance.BroadcastSafeEndofMovementPhase(countMovementAction: false, triggerFinalThird: false);
        Debug.Log($"{gkWithBall} drops the ball at feet. Normal end-of-movement options are available.");
    }

    public void StandardGoalKickPass()
    {
        if (!EnsureSetPieceGoalKickGoalkeeperReady())
        {
            return;
        }

        isWaitingForWhatToDo = false;
        isWaitingForSetPieceGoalKickChoice = false;
        isActivated = false;
        thisIsTheSecond = false;
        bothSides = false;
        MatchManager.Instance.currentState = MatchManager.GameState.GoalKick;
        MatchManager.Instance.OfferStandardGroundBallPass();
        MatchManager.Instance.ClearLastTokenChain();
        MatchManager.Instance.SetLastToken(setPieceGoalKickGoalkeeper);
        string gkName = setPieceGoalKickGoalkeeper.name;
        Vector3Int kickCoordinates = ball.GetCurrentHex().coordinates;
        MatchManager.Instance.TriggerStandardPass(setPieceGoalKickGoalkeeper);
        ClearSetPieceGoalKickContext();
        Debug.Log($"{gkName} will take a Goal Kick Standard Pass from {kickCoordinates}.");
    }
    
    public void GKKick()
    {
        if (isWaitingForSetPieceGoalKickChoice && !EnsureSetPieceGoalKickGoalkeeperReady())
        {
            return;
        }

        isWaitingForWhatToDo = false;
        isWaitingForSetPieceGoalKickChoice = false;
        isActivated = false;
        thisIsTheSecond = false;
        bothSides = false;
        MatchManager.Instance.currentState = MatchManager.GameState.GoalKick;
        PlayerToken gkToken = ball.GetCurrentHex()?.GetOccupyingToken();
        if (gkToken == null)
        {
            Debug.LogError("Cannot take a Goal Kick because there is no goalkeeper on the ball hex.");
            return;
        }
        string gkWithBall = gkToken.name;
        MatchManager.Instance.currentState = MatchManager.GameState.GoalKick;
        MatchManager.Instance.TriggerGoalkeeperKick(gkToken, commitImmediately: true);
        ClearSetPieceGoalKickContext();
        Debug.Log($"{gkWithBall} will take a GK High Pass. Please click a valid target at least {highPassManager.minPassDistance} hexes away and outside the opposite Final Third.");
    }

    private bool EnsureSetPieceGoalKickGoalkeeperReady()
    {
        if (!IsOobGoalKickContext())
        {
            return true;
        }

        if (setPieceGoalKickGoalkeeper == null || setPieceGoalKickSpot == null)
        {
            Debug.LogError("Cannot take the Goal Kick because the set-piece goalkeeper or spot is missing.");
            return false;
        }

        if (setPieceGoalKickGoalkeeper.GetCurrentHex() != setPieceGoalKickSpot)
        {
            Debug.LogError("Cannot take the Goal Kick because the goalkeeper is not on the Goal Kick spot.");
            return false;
        }

        ball.PlaceAtCell(setPieceGoalKickSpot);
        MatchManager.Instance.ClearLastTokenChain();
        MatchManager.Instance.SetLastToken(setPieceGoalKickGoalkeeper);
        return true;
    }

    private void ClearSetPieceGoalKickContext()
    {
        ClearSpecialFinalThirdContext();
    }

    private void ClearSpecialFinalThirdContext()
    {
        finalThirdContext = FinalThirdContext.None;
        setPieceGoalKickSpot = null;
        setPieceGoalKickGoalkeeper = null;
    }

    private string GetTeamNameByCurrentTeamMoving()
    {
        if (MatchManager.Instance == null)
        {
            return "Unknown Team";
        }

        if (currentTeamMoving == "attack")
        {
            // If we are in "attack" mode, get the attacking team's name
            if (MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home)
            {
                return MatchManager.Instance.gameData.gameSettings.homeTeamName;
            }
            else if (MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Away)
            {
                return MatchManager.Instance.gameData.gameSettings.awayTeamName;
            }
        }
        else if (currentTeamMoving == "defense")
        {
            // If we are in "defense" mode, get the defending team's name
            if (MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home)
            {
                return MatchManager.Instance.gameData.gameSettings.awayTeamName;
            }
            else if (MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Away)
            {
                return MatchManager.Instance.gameData.gameSettings.homeTeamName;
            }
        }
        
        Debug.LogWarning($"Unknown currentTeamMoving value: {currentTeamMoving}");
        return "Unknown Team";
    }

    public string GetDebugStatus()
    {
        StringBuilder sb = new();
        sb.Append("F3: ");

        if (isActivated) sb.Append("isActivated, ");
        if (bothSides) sb.Append("bothSides, ");
        if (isWaitingForTokenSelection) sb.Append("isWaitingForTokenSelection, ");
        if (isWaitingForTargetHex) sb.Append("isWaitingForTargetHex, ");
        if (isMovingToken) sb.Append("isMovingToken, ");
        if (isWaitingForWhatToDo) sb.Append("isWaitingForWhatToDo, ");
        if (isWaitingForSetPieceGoalKickChoice) sb.Append("isWaitingForSetPieceGoalKickChoice, ");
        if (thisIsTheSecond) sb.Append("thisIsTheSecond, ");
        if (!string.IsNullOrEmpty(currentTeamMoving) && (currentTeamMoving == "attack" || currentTeamMoving == "defense")) sb.Append($"currentTeamMoving: {GetTeamNameByCurrentTeamMoving()}, ");
        if (selectedToken != null) sb.Append($"selectedToken: {selectedToken.name}, ");
        
        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2; // Trim trailing comma
        return sb.ToString();
    }

    public string GetInstructions()
    {
        if (MatchManager.Instance == null)
        {
            return string.Empty;
        }

        StringBuilder sb = new();
        if (isActivated && !isWaitingForWhatToDo)
        {
            MatchManager match = MatchManager.Instance;
            if (match.difficulty_level == 1 && !bothSides && !thisIsTheSecond)
            {
                int ballSide = ball != null ? ball.GetCurrentHex()?.isInFinalThird ?? 0 : 0;
                if (ballSide != 0 && match.gameData?.gameSettings != null)
                {
                    int homeDefensiveSide = match.homeTeamDirection == MatchManager.TeamAttackingDirection.LeftToRight ? -1 : 1;
                    string teamName = ballSide == homeDefensiveSide
                        ? match.gameData.gameSettings.homeTeamName
                        : match.gameData.gameSettings.awayTeamName;
                    sb.AppendLine($"The action ended with the ball in {teamName}'s defensive third. Eligible players in the opposite Final Third can each move up to {StandardMovementRange} hexes for free. The attacking team moves first.");
                }
            }
            sb.Append("F3: ");
            if (bothSides)
            {
                sb.Append("Both Sides will be played, ");
                if (!thisIsTheSecond)
                {
                    sb.Append("current side first: ");
                }
                else
                {
                    sb.Append("opposite side now: ");
                }
            }
        }
        AppendOobGoalKickInstructionDetails(sb);
        if (isWaitingForTokenSelection) sb.Append($"Click on a Player from {GetTeamNameByCurrentTeamMoving()}, to select for movement, ");
        if (isWaitingForTargetHex && selectedToken != null) sb.Append($" or Click on a Hex to move {selectedToken.name} there, ");
        if (isMovingToken) sb.Append("moving selected F3 player, ");
        if (isActivated && !isWaitingForWhatToDo && !isMovingToken && CanForfeitCurrentF3Move(logWarnings: false)) sb.Append($"Press [Enter] to Forfeit {GetTeamNameByCurrentTeamMoving()}'s current F3 Move, ");
        if (isWaitingForSetPieceGoalKickChoice) sb.Append($"Press [P] to take a Goal Kick Standard Pass, or [K] to take a Goalkeeper Kick, ");
        else if (isWaitingForWhatToDo) sb.Append($"Press [D] to Drop the ball and commit to Movement Phase, or [K] to take a Goal Kick, ");
        
        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2; // Safely trim trailing comma + space
        return sb.ToString();
    }

    public void PopulateRoomDecisionContext(RoomDecisionContext context)
    {
        if (context == null || !isActivated)
        {
            return;
        }

        if (isWaitingForSetPieceGoalKickChoice)
        {
            context.AddKeyAction("P", "Press [P] to take a Goal Kick Standard Pass");
            context.AddKeyAction("K", "Press [K] to take a Goalkeeper Kick");
            return;
        }

        if (isWaitingForWhatToDo)
        {
            context.AddKeyAction("D", "Press [D] to drop the ball and commit to Movement Phase");
            context.AddKeyAction("K", "Press [K] to take a Goalkeeper Kick");
            return;
        }

        if (!isMovingToken && CanForfeitCurrentF3Move(logWarnings: false))
        {
            context.AddKeyActionCandidate(
                nameof(FinalThirdManager),
                RoomActionType.Decline,
                RoomDecisionStep.InterruptionChoice,
                "Enter",
                $"Press [Enter] to forfeit {GetTeamNameByCurrentTeamMoving()}'s current F3 move",
                isForfeit: true);
        }

        if (isMovingToken)
        {
            context.AddActionSummary("No Final Third input while the selected token is moving");
            return;
        }

        if (isWaitingForTokenSelection)
        {
            context.AddActionSummary($"Click a token from {GetTeamNameByCurrentTeamMoving()} to select for Final Third movement");
            if (currentMovableTokens == null)
            {
                return;
            }

            foreach (PlayerToken token in currentMovableTokens)
            {
                context.AddTokenActionCandidate(
                    nameof(FinalThirdManager),
                    RoomActionType.FinalThird,
                    RoomDecisionStep.ChooseActor,
                    token,
                    $"Select {token.playerName} for Final Third movement");
            }
        }

        if (isWaitingForTargetHex && selectedToken != null)
        {
            string tokenName = !string.IsNullOrWhiteSpace(selectedToken.playerName)
                ? selectedToken.playerName
                : selectedToken.name;
            context.AddActionSummary($"Click a highlighted hex to move {tokenName}");

            if (hexGrid == null)
            {
                return;
            }

            foreach (HexCell hex in hexGrid.highlightedHexes)
            {
                context.AddAction(new RoomActionCandidate
                {
                    manager = nameof(FinalThirdManager),
                    actionType = RoomActionType.FinalThird,
                    step = RoomDecisionStep.ChooseTarget,
                    actor = selectedToken,
                    targetHex = hex,
                    label = $"Move {tokenName} to {hex.coordinates}",
                    isExecutableNow = true
                });
            }
        }
    }

    private void AppendOobGoalKickInstructionDetails(StringBuilder sb)
    {
        if (!IsFirstOobGoalKickFinalThird())
        {
            return;
        }

        if (IsOobGoalKickSpotBlockedByNonGoalkeeper())
        {
            PlayerToken blocker = setPieceGoalKickSpot.GetOccupyingToken();
            if (blocker != null)
            {
                sb.Append($"Goal Kick spot is occupied by {FormatTokenNames(new[] { blocker })}; clear the spot for the goalkeeper, ");
            }
        }

        if (!IsOobGoalKickDefenseClearanceTurn())
        {
            return;
        }

        List<PlayerToken> requiredDefenders = GetOobGoalKickDefensiveTokensInPenaltyBox();
        if (requiredDefenders.Count > 0)
        {
            sb.Append($"Goal Kick clearance: {FormatTokenNames(requiredDefenders)} must leave the penalty box, ");
        }
    }

    private static string FormatTokenNames(IEnumerable<PlayerToken> tokens)
    {
        List<string> names = tokens
            .Where(token => token != null)
            .Select(token => !string.IsNullOrWhiteSpace(token.playerName) ? token.playerName : token.name)
            .ToList();

        return names.Count > 0 ? string.Join(", ", names) : "none";
    }

    public bool? IsInstructionExpectingHomeTeam()
    {
        if (!isActivated || MatchManager.Instance == null)
        {
            return null;
        }

        bool attackingTeamIsHome = MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home;
        return currentTeamMoving switch
        {
            "attack" => attackingTeamIsHome,
            "defense" => !attackingTeamIsHome,
            _ => isWaitingForWhatToDo ? attackingTeamIsHome : null,
        };
    }

    public bool TryGetPitchActionLabelState(out int finalThirdSide, out bool expectingHomeTeam)
    {
        finalThirdSide = GetActiveFinalThirdSideForPitchLabels();
        expectingHomeTeam = false;
        // Both sides are done here: the goalkeeper chooses what to do with the ball and nobody can move.
        if (isWaitingForWhatToDo) return false;

        bool? instructionExpectingHomeTeam = IsInstructionExpectingHomeTeam();
        if (!instructionExpectingHomeTeam.HasValue || finalThirdSide == 0)
        {
            return false;
        }

        expectingHomeTeam = instructionExpectingHomeTeam.Value;
        return true;
    }

    private int GetActiveFinalThirdSideForPitchLabels()
    {
        int side = GetFinalThirdSideFromTokens(currentMovableTokens);
        if (side != 0)
        {
            return side;
        }

        side = selectedToken != null ? selectedToken.GetCurrentHex()?.isInFinalThird ?? 0 : 0;
        if (side != 0)
        {
            return side;
        }

        side = GetFinalThirdSideFromTokens(eligibleTokens);
        if (side != 0)
        {
            return side;
        }

        return ball != null ? ball.GetCurrentHex()?.isInFinalThird ?? 0 : 0;
    }

    private static int GetFinalThirdSideFromTokens(IEnumerable<PlayerToken> tokens)
    {
        if (tokens == null)
        {
            return 0;
        }

        foreach (PlayerToken token in tokens)
        {
            int side = token != null ? token.GetCurrentHex()?.isInFinalThird ?? 0 : 0;
            if (side != 0)
            {
                return side;
            }
        }

        return 0;
    }

}
