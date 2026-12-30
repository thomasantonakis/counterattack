using System.Text;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public partial class FreeKickManager : MonoBehaviour
{
    [Header("Dependencies")]
    public HexGrid hexGrid;
    public Ball ball;
    public MatchManager matchManager;
    public MovementPhaseManager movementPhaseManager;
    public HighPassManager highPassManager;
    public GroundBallManager groundBallManager;
    public FinalThirdManager finalThirdManager;
    [Header("Important Items")]
    public bool isActivated = false;
    public bool isWaitingForKickerSelection = false;
    public bool isWaitingForSetupPhase = false;
    public bool isWaitingforMovement3 = false;
    public bool isWaitingForFinalKickerSelection = false;
    public bool isWaitingForExecution = false;
    public bool isCornerKick = false;
    [SerializeField] private bool isIndirectFreeKick = false;
    [SerializeField] private PlayerToken mandatoryDefenderToMove = null;
    [SerializeField]
    private List<PlayerToken> shouldDefMoveTokens = new List<PlayerToken>();
    [SerializeField]
    private List<PlayerToken> potentialKickers = new List<PlayerToken>();
    [SerializeField]
    private int movesUsed;
    public int remainingDefenderMoves;
    public int attackerMovesUsed;
    public int defenderMovesUsed;
    public PlayerToken selectedKicker;
    public PlayerToken selectedToken;
    public HexCell targetHex;
    public HexCell spotkick;
    private HexCell restartSpot;
    private HexCell hoveredSetupMoveHex;
    private bool isMovingSetupToken;
    private bool isHandlingKickerSelection;
    public readonly HashSet<PlayerToken> SetupMovedTokens = new();
    public bool IsResolvingSetup => isMovingSetupToken || isHandlingKickerSelection;
    public bool IsIndirectFreeKick => isActivated && isIndirectFreeKick;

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
        GameInputManager.OnKeyPress -= OnKeyReceived;
    }

    private void Update()
    {
        if (isWaitingForExecution
            && MatchManager.Instance != null
            && MatchManager.Instance.currentState != MatchManager.GameState.FreeKickExecution)
        {
            FinishExecutionSelection();
        }
    }

    private void OnHoverReceived(PlayerToken token, HexCell hex)
    {
        if (!CanShowSetupMoveHover(hex))
        {
            ClearSetupMoveHover();
            return;
        }

        if (hoveredSetupMoveHex == hex)
        {
            return;
        }

        ClearSetupMoveHover();
        hoveredSetupMoveHex = hex;
        hoveredSetupMoveHex.HighlightHex("FreeKickSelectedMoveHover");
    }

    private void ClearSetupMoveHover()
    {
        if (hoveredSetupMoveHex == null)
        {
            return;
        }

        HexCell previousHover = hoveredSetupMoveHex;
        hoveredSetupMoveHex = null;
        previousHover.ResetHighlight();

        if (hexGrid != null && hexGrid.highlightedHexes.Contains(previousHover))
        {
            previousHover.HighlightHex("PaceAvailable");
        }
    }

    private void OnClickReceived(PlayerToken token, HexCell hex)
    {
        if (!isActivated || IsResolvingSetup || MatchManager.Instance?.IsGameplayInputBlocked == true) return;
        if (finalThirdManager.isActivated) return;
        if (isWaitingForKickerSelection)
        {
            if (isHandlingKickerSelection)
            {
                Debug.Log("Kicker selection is already being handled. Ignoring additional selection input.");
                return;
            }

            if (token != null)
            {
                if (!IsEligibleSetPieceTaker(token))
                {
                    Debug.Log("Select an attacking outfield player to take the set piece.");
                    return;
                }

                isHandlingKickerSelection = true;
                StartCoroutine(HandleKickerSelection(token));
            }
            else Debug.Log(hex != null
                ? $"There is no Token on {hex.name}. Doing nothing!"
                : "No token or valid hex clicked during kicker selection. Doing nothing!");
            return;
        }
        if (isWaitingForSetupPhase)
        {
            if (selectedToken != null)
            {
                if (token != null && token != selectedToken)
                {
                  Debug.Log($"New Clicked token during free kick setup: {token.name}");
                  HandleSetupTokenSelection(token);
                  return;
                }
                if (hex != null)
                {
                    if (!hex.isDefenseOccupied && !hex.isAttackOccupied)
                    {
                        Debug.Log($"Token {selectedToken.name} moving to Hex {hex.coordinates}");
                        StartCoroutine(HandleSetupHexSelection(hex));
                    }
                    else
                    {
                        Debug.LogWarning($"Hex {hex.coordinates} is occupied. Select an unoccupied Hex.");
                    }
                }
                else
                {
                    Debug.LogWarning("Please click on a valid Hex to move the selected token.");
                }
                return;
            }
            else if (token != null)
            {
                {
                    Debug.Log($"Clicked token during free kick setup: {token.name}");
                    HandleSetupTokenSelection(token);
                    return;
                }
            }
            else
            {
                if (isWaitingforMovement3)
                {
                    if (hex != null && selectedToken != null && hexGrid.highlightedHexes.Contains(hex))
                    {
                        Debug.Log($"Moving selected token {selectedToken.name} during free kick movement 3.");
                        StartCoroutine(movementPhaseManager.MoveTokenToHex(hex, selectedToken, false));
                    }
                    else
                    {
                        Debug.LogWarning("Please select a valid token, then click a highlighted Hex for free kick movement 3.");
                    }
                    return;
                }
                Debug.LogWarning(hex != null
                    ? $"Hex {hex.name} is unoccupied. Please select a valid token."
                    : "No token or valid hex clicked during free kick setup. Please select a valid token.");
                return;
            } 
        }
        if (isWaitingForFinalKickerSelection)
        {
            if (token != null && potentialKickers.Contains(token))
            {
                SelectKickerAndAdvance(token);
                return;
            }
        }
    }

    private void OnKeyReceived(KeyPressData keyData)
    {
        if (!isActivated || IsResolvingSetup || MatchManager.Instance?.IsGameplayInputBlocked == true) return;
        if (finalThirdManager.isActivated) return;
        if (isWaitingForKickerSelection)
        {
            if (keyData.key == KeyCode.X)
            {
                if (isHandlingKickerSelection)
                {
                    Debug.Log("Kicker selection is already being handled. Ignoring additional skip input.");
                    keyData.Consume(nameof(FreeKickManager));
                    return;
                }

                if (!CanSkipInitialTakerPlacement())
                {
                    Debug.LogWarning("Select an attacking outfield player to move near the ball before continuing.");
                    keyData.Consume(nameof(FreeKickManager));
                    return;
                }

                Debug.Log("Player pressed X to skip kicker selection.");
                keyData.Consume(nameof(FreeKickManager));
                isHandlingKickerSelection = true;
                StartCoroutine(HandleKickerSelection());  // Pass no token to skip
                return;
            }
        }
        if (isWaitingForSetupPhase)
        {
            if (keyData.key == KeyCode.G && TrySendGoalkeeperBackToGoal())
            {
                keyData.Consume(nameof(FreeKickManager));
                return;
            }
            if (keyData.key == KeyCode.X)
            {
                Debug.Log("Player attempts to forfeit the remaining moves for this phase.");
                ClearSetupMoveHover();
                selectedToken = null;  // Reset the selected token
                hexGrid.ClearHighlightedHexes();
                AttemptToAdvanceToNextPhase();
                keyData.Consume(nameof(FreeKickManager));
                return;
            }
        }
        if (keyData.isConsumed) return;
        if (isWaitingForExecution)
        {
            bool keyWasHandled = isCornerKick
                ? HandleCornerKickExecutionKey(keyData.key)
                : HandleFreeKickExecutionKey(keyData.key);

            if (keyWasHandled)
            {
                keyData.Consume(nameof(FreeKickManager));
            }
        }
    }

    private bool HandleCornerKickExecutionKey(KeyCode key)=>HandleCornerKickExecutionChoice(SetPieceChoice(key));

    private bool HandleCornerKickExecutionChoice(OnlineSetPieceIntent choice)
    {
        if (choice == OnlineSetPieceIntent.High)
        {
            RecordSetPieceSelection("cross_selected", KeyCode.C);
            CancelShotPreview();
            hexGrid.ClearHighlightedHexes();
            MatchManager.Instance.TriggerHighPass(isCornerKick: true);
            FinishExecutionSelectionIfAutoCommitted();
            return true;
        }

        if (choice == OnlineSetPieceIntent.Ground)
        {
            RecordSetPieceSelection("short_pass_selected", KeyCode.P);
            CancelShotPreview();
            hexGrid.ClearHighlightedHexes();
            MatchManager.Instance.OfferShortGroundBallPass();
            MatchManager.Instance.TriggerStandardPass();
            FinishExecutionSelectionIfAutoCommitted();
            return true;
        }

        return false;
    }

    private bool HandleFreeKickExecutionKey(KeyCode key)=>HandleFreeKickExecutionChoice(SetPieceChoice(key));

    private bool HandleFreeKickExecutionChoice(OnlineSetPieceIntent choice)
    {
        if (choice == OnlineSetPieceIntent.Long)
        {
            RecordSetPieceSelection("long_ball_selected", KeyCode.L);
            CancelShotPreview();
            hexGrid.ClearHighlightedHexes();
            MatchManager.Instance.TriggerLongPass();
            if (ShouldAutoCommitExecutionChoice())
            {
                MatchManager.Instance.longBallManager.CommitToThisAction();
                FinishExecutionSelection();
            }
            return true;
        }

        if (choice == OnlineSetPieceIntent.High)
        {
            RecordSetPieceSelection("cross_selected", KeyCode.C);
            CancelShotPreview();
            hexGrid.ClearHighlightedHexes();
            MatchManager.Instance.TriggerHighPass();
            FinishExecutionSelectionIfAutoCommitted();
            return true;
        }

        if (choice == OnlineSetPieceIntent.Ground)
        {
            RecordSetPieceSelection("standard_pass_selected", KeyCode.P);
            CancelShotPreview();
            hexGrid.ClearHighlightedHexes();
            MatchManager.Instance.TriggerStandardPass();
            FinishExecutionSelectionIfAutoCommitted();
            return true;
        }

        if (choice == OnlineSetPieceIntent.Shot)
        {
            return HandleFreeKickShotSelection();
        }

        return false;
    }

    private bool HandleFreeKickShotSelection()
    {
        if (!IsFreeKickShotAvailable())
        {
            Debug.LogWarning("Shot is not available from this Free Kick.");
            return false;
        }

        if (ShouldAutoCommitExecutionChoice() || MatchManager.Instance.shotManager.isWaitingForShotCommitConfirmation)
        {
            PlayerToken freeKickShooter = selectedKicker != null
                ? selectedKicker
                : MatchManager.Instance.LastTokenToTouchTheBallOnPurpose;
            if (!CanStartFreeKickShot(freeKickShooter))
            {
                return true;
            }

            ClearNonShotExecutionPreviews();
            RecordSetPieceOutcome(
                "restart.committed",
                "shot_committed",
                freeKickShooter,
                MatchManager.Instance.ball?.GetCurrentHex(),
                new Dictionary<string, string> { ["key"] = KeyCode.S.ToString() });
            MatchManager.Instance.shotManager.StartFreeKickShotProcess(freeKickShooter);
            FinishExecutionSelection();
            return true;
        }

        RecordSetPieceSelection("shot_previewed", KeyCode.S);
        ClearNonShotExecutionPreviews();
        hexGrid.ClearHighlightedHexes();
        MatchManager.Instance.shotManager.PreviewFreeKickShotCommit();
        Debug.Log("Free Kick Shot selected. Press [S] again to commit, or press [P], [C], [L] to choose another option.");
        return true;
    }

    private bool IsFreeKickShotAvailable()
    {
        return !isIndirectFreeKick
            && MatchManager.Instance != null
            && MatchManager.Instance.shotManager != null
            && MatchManager.Instance.shotManager.IsFreeKickShotAvailableFromBall();
    }

    private bool CanStartFreeKickShot(PlayerToken shooter)
    {
        if (shooter == null)
        {
            Debug.LogError("Cannot start Free Kick Shot without a selected taker.");
            return false;
        }

        HexCell shooterHex = shooter.GetCurrentHex();
        if (shooterHex == null)
        {
            Debug.LogError($"Cannot start Free Kick Shot because {shooter.name} is not on a hex.");
            return false;
        }

        if (!IsFreeKickShotAvailable())
        {
            HexCell ballHex = ball != null ? ball.GetCurrentHex() : null;
            string ballHexName = ballHex != null ? ballHex.coordinates.ToString() : "unknown";
            Debug.LogWarning($"Shot is no longer available from the Free Kick ball hex {ballHexName}.");
            return false;
        }

        return true;
    }

    private bool ShouldAutoCommitExecutionChoice()
    {
        return MatchManager.Instance != null
            && MatchManager.Instance.difficulty_level == 3;
    }

    private void FinishExecutionSelectionIfAutoCommitted()
    {
        if (ShouldAutoCommitExecutionChoice())
        {
            FinishExecutionSelection();
        }
    }

    private void FinishExecutionSelection()
    {
        isActivated = false;
        isWaitingForExecution = false;
        isCornerKick = false;
        isIndirectFreeKick = false;
        mandatoryDefenderToMove = null;
        restartSpot = null;
        CancelShotPreview();
    }

    private void CancelShotPreview()
    {
        if (MatchManager.Instance != null && MatchManager.Instance.shotManager != null)
        {
            MatchManager.Instance.shotManager.CancelShotCommitPreview();
        }
    }

    private void ClearNonShotExecutionPreviews()
    {
        if (MatchManager.Instance == null)
        {
            return;
        }

        MatchManager.Instance.groundBallManager?.CleanUpPass();
        MatchManager.Instance.highPassManager?.CleanUpHighPass();
        MatchManager.Instance.longBallManager?.CleanUpLongBall();
    }

    public void StartFreeKickPreparation(HexCell cornerKickSpot = null, bool indirectFreeKick = false, HexCell restartSpot = null)
    {
        matchManager.ClearLiveActionAvailabilityForStopPlay();
        matchManager.movementPhaseManager?.ClearSetPieceTransientState();
        SetupMovedTokens.Clear();
        isActivated = true;
        isIndirectFreeKick = indirectFreeKick;
        mandatoryDefenderToMove = null;
        matchManager.PauseMatchClockForSetPiecePrep();
        isCornerKick = cornerKickSpot != null;
        spotkick = cornerKickSpot;
        this.restartSpot = isCornerKick ? cornerKickSpot : restartSpot ?? ball?.GetCurrentHex();
        PlaceBallOnRestartSpotIfNeeded();
        if (cornerKickSpot == null) Debug.Log(indirectFreeKick ? "Starting indirect Free Kick Preparation..." : "Starting Free Kick Preparation...");
        else
        {
            Debug.Log("Starting Corner Kick Preparation...");
        }
        matchManager.currentState = MatchManager.GameState.FreeKickKickerSelect;
        matchManager.CompletePendingStopPlayRestart();
        isWaitingForKickerSelection = true;
        remainingDefenderMoves = 6;
        attackerMovesUsed = 0;
        defenderMovesUsed = 0;
        CalculateDefendersThatNeedToMove();
        RecordSetPieceOutcome(
            "restart.started",
            "preparation_started",
            targetHex: CurrentSetPieceHex(),
            details: new Dictionary<string, string> { ["isCornerKick"] = isCornerKick.ToString() });
    }

    public void StartOffsideIndirectFreeKick(PlayerToken offsideToken, HexCell restartSpot = null)
    {
        Debug.Log($"Starting indirect free kick for offside offence by {offsideToken?.name ?? "unknown token"}.");
        StartFreeKickPreparation(indirectFreeKick: true, restartSpot: restartSpot);
        mandatoryDefenderToMove = offsideToken;
        CalculateDefendersThatNeedToMove();
    }

    private void PlaceBallOnRestartSpotIfNeeded()
    {
        if (ball == null || restartSpot == null || ball.GetCurrentHex() == restartSpot)
        {
            return;
        }

        ball.PlaceAtCell(restartSpot);
    }

    private void CalculatePotentialKickers()
    {
        potentialKickers.Clear();
        Debug.Log("HandleKicker Selection: Calculating potential kickers...");
        potentialKickers.AddRange(GetPotentialKickersAroundBall());
    }

    private static bool IsEligibleSetPieceTaker(PlayerToken token)
    {
        return token != null && token.isAttacker && !token.IsGoalKeeper;
    }

    private bool CanSkipInitialTakerPlacement()
        => !isCornerKick && matchManager.currentState != MatchManager.GameState.FreeKickDefineKicker;

    private void CalculateDefendersThatNeedToMove()
    {
        shouldDefMoveTokens.Clear();
        shouldDefMoveTokens.AddRange(GetDefendersTooCloseToBall());
        if (mandatoryDefenderToMove != null && !shouldDefMoveTokens.Contains(mandatoryDefenderToMove))
        {
            shouldDefMoveTokens.Add(mandatoryDefenderToMove);
        }
    }

    private List<PlayerToken> GetPotentialKickersAroundBall()
    {
        List<PlayerToken> kickers = new();
        if (ball == null || hexGrid == null || hexGrid.cells == null)
        {
            return kickers;
        }

        HexCell ballHex = ball.GetCurrentHex();
        if (ballHex == null)
        {
            return kickers;
        }

        List<HexCell> nearbyHexes = HexGrid.GetHexesInRange(hexGrid, ballHex, 1);
        foreach (HexCell hex in nearbyHexes)
        {
            PlayerToken token = hex != null ? hex.GetOccupyingToken() : null;
            if (IsEligibleSetPieceTaker(token) && !kickers.Contains(token))
            {
                kickers.Add(token);
            }
        }

        return kickers;
    }

    private List<PlayerToken> GetDefendersTooCloseToBall()
    {
        List<PlayerToken> defenders = new();
        if (ball == null || hexGrid == null || hexGrid.cells == null)
        {
            return defenders;
        }

        HexCell ballHex = ball.GetCurrentHex();
        if (ballHex == null)
        {
            return defenders;
        }

        List<HexCell> nearbyHexes = HexGrid.GetHexesInRange(hexGrid, ballHex, 2);
        foreach (HexCell hex in nearbyHexes)
        {
            PlayerToken token = hex != null ? hex.GetOccupyingToken() : null;
            if (token != null && !token.isAttacker && !defenders.Contains(token))
            {
                defenders.Add(token);
            }
        }

        PlayerToken restartSpotOccupant = ballHex.GetOccupyingToken();
        if (restartSpotOccupant != null
            && !restartSpotOccupant.isAttacker
            && !defenders.Contains(restartSpotOccupant))
        {
            defenders.Add(restartSpotOccupant);
        }

        return defenders;
    }

    private List<PlayerToken> GetRequiredDefendersToMove()
    {
        List<PlayerToken> defenders = GetDefendersTooCloseToBall();
        if (mandatoryDefenderToMove != null
            && shouldDefMoveTokens.Contains(mandatoryDefenderToMove)
            && !defenders.Contains(mandatoryDefenderToMove))
        {
            defenders.Add(mandatoryDefenderToMove);
        }

        return defenders;
    }
    
    private IEnumerator HandleKickerSelection(PlayerToken clickedToken = null)
    {
        yield return null; // to separate the X from Kicker Selection
        if (clickedToken == null && !CanSkipInitialTakerPlacement())
        {
            Debug.LogWarning("Select an attacking outfield player to move near the ball before continuing.");
            isHandlingKickerSelection = false;
            yield break;
        }
        // If a token was pre-selected (e.g., passed from GIM), handle it immediately
        Debug.Log($"Handling kicker selection for {clickedToken?.name}...");
        if (clickedToken != null)
        {
            if (!IsEligibleSetPieceTaker(clickedToken))
            {
                isHandlingKickerSelection = false;
                yield break;
            }
            Debug.Log($"Selected {clickedToken.name} as the kicker.");
            if (isCornerKick)
            {
                bool placementSucceeded = false;
                yield return StartCoroutine(PlaceCornerKickTaker(clickedToken, success => placementSucceeded = success));
                if (!placementSucceeded)
                {
                    isHandlingKickerSelection = false;
                    yield break;
                }
            }
            else
            {
                HexCell targetHex = GetClosestAvailableHexToBall();
                if (targetHex != null)
                {
                    yield return StartCoroutine(MoveTokenToHex(clickedToken, targetHex));
                }
                else
                {
                    // TODO: Decide how to resolve the rare set-piece case where every hex touching the fouled dribbler is occupied.
                    Debug.LogError("Target Hex is null!");
                    isHandlingKickerSelection = false;
                    yield break;
                }
            }
        }
        Debug.Log($"isWaitingForKickerSelection is now set to false");
        isWaitingForKickerSelection = false;
        hexGrid.ClearHighlightedHexes(); 
        CalculatePotentialKickers();
        CalculateDefendersThatNeedToMove();
        RecordSetPieceOutcome(
            "restart.taker_selected",
            clickedToken == null ? "taker_skipped" : "initial_taker_selected",
            clickedToken,
            clickedToken != null ? clickedToken.GetCurrentHex() : CurrentSetPieceHex(),
            new Dictionary<string, string> { ["phase"] = "initial_kicker_selection" });
        isHandlingKickerSelection = false;
        if (matchManager.currentState == MatchManager.GameState.FreeKickDefineKicker)
        {
            BeginFinalKickerSelection();
            yield break;
        }

        // Transition to the first phase
        StartCoroutine(HandleSetupPhase(MatchManager.GameState.FreeKickAttGK, 1));
        yield break;  // Exit early since we already handled the token            
    }

    private IEnumerator PlaceCornerKickTaker(PlayerToken selectedTaker, System.Action<bool> onComplete)
    {
        if (selectedTaker == null || spotkick == null)
        {
            Debug.LogWarning("Corner Kick taker placement failed because the selected taker or corner spot is missing.");
            onComplete?.Invoke(false);
            yield break;
        }

        PlayerToken spotOccupant = spotkick.GetOccupyingToken();
        if (spotOccupant == null || spotOccupant == selectedTaker)
        {
            if (selectedTaker.GetCurrentHex() != spotkick)
            {
                yield return StartCoroutine(MoveTokenToHex(selectedTaker, spotkick));
            }

            onComplete?.Invoke(true);
            yield break;
        }

        if (spotOccupant.isAttacker)
        {
            HexCell takerZoiHex = GetBestCornerSpotZoiHex(selectedTaker);
            if (takerZoiHex == null)
            {
                Debug.LogWarning($"Corner Kick taker placement failed: {spotkick.coordinates} is occupied by {spotOccupant.name} and no free ZOI hex is available for {selectedTaker.name}.");
                onComplete?.Invoke(false);
                yield break;
            }

            if (selectedTaker.GetCurrentHex() != takerZoiHex)
            {
                yield return StartCoroutine(MoveTokenToHex(selectedTaker, takerZoiHex));
            }

            Debug.Log($"{selectedTaker.name} moves to {takerZoiHex.coordinates} in the corner spot ZOI because {spotOccupant.name} already occupies the corner spot.");
            onComplete?.Invoke(true);
            yield break;
        }

        HexCell defenderZoiHex = GetBestCornerSpotZoiHex(spotOccupant);
        if (defenderZoiHex == null)
        {
            Debug.LogWarning($"Corner Kick taker placement failed: defender {spotOccupant.name} occupies {spotkick.coordinates}, but no free ZOI hex is available to clear the corner spot.");
            onComplete?.Invoke(false);
            yield break;
        }

        yield return StartCoroutine(MoveTokenToHex(spotOccupant, defenderZoiHex));
        Debug.Log($"{spotOccupant.name} clears the corner spot to {defenderZoiHex.coordinates}.");

        if (selectedTaker.GetCurrentHex() != spotkick)
        {
            yield return StartCoroutine(MoveTokenToHex(selectedTaker, spotkick));
        }

        onComplete?.Invoke(true);
    }

    private HexCell GetBestCornerSpotZoiHex(PlayerToken movingToken)
    {
        if (spotkick == null || hexGrid == null || movingToken == null)
        {
            return null;
        }

        HexCell currentHex = movingToken.GetCurrentHex();
        return spotkick.GetNeighbors(hexGrid)
            .Where(hex => hex != null && !hex.isOutOfBounds)
            .Where(hex =>
            {
                PlayerToken occupant = hex.GetOccupyingToken();
                bool occupiedByMovingToken = occupant == movingToken;
                return occupiedByMovingToken
                    || (occupant == null && !hex.isAttackOccupied && !hex.isDefenseOccupied);
            })
            .OrderBy(hex => currentHex != null ? HexGridUtils.GetHexStepDistance(currentHex.coordinates, hex.coordinates) : 0)
            .ThenBy(hex => HexGridUtils.GetHexStepDistance(hex.coordinates, new Vector3Int(0, 0, 0)))
            .ThenBy(hex => hex.coordinates.x)
            .ThenBy(hex => hex.coordinates.z)
            .FirstOrDefault();
    }

    private HexCell GetClosestAvailableHexToBall()
    {
        HexCell ballHex = ball.GetCurrentHex();
        HexCell[] neighbors = ballHex.GetNeighbors(hexGrid);

        return neighbors
            .Where(hex => !hex.isDefenseOccupied && !hex.isAttackOccupied && !hex.isOutOfBounds)
            .OrderBy(hex => HexGridUtils.GetHexStepDistance(hex.coordinates, new Vector3Int(0, 0, 0)))
            .FirstOrDefault();
    }

    private IEnumerator HandleSetupPhase(MatchManager.GameState phaseState, int maxMoves)
    {
        Debug.Log($"Starting {phaseState} phase with {maxMoves} moves allowed.");
        matchManager.currentState = phaseState;
        isWaitingForSetupPhase = true;
        movesUsed = 0;

        while (isWaitingForSetupPhase && movesUsed < maxMoves)
        {
            yield return null;
        }
        KeepCornerKickBallOnSpot();
        Debug.Log($"Setup phase {phaseState} completed with {movesUsed} moves.");
        AdvanceToNextPhase(phaseState);
    }

    private void HandleSetupTokenSelection(PlayerToken token)
    {
        if (MatchManager.Instance.currentState == MatchManager.GameState.FreeKickDefineKicker)
        {
            if (!IsEligibleSetPieceTaker(token))
            {
                Debug.LogWarning("Select an attacking outfield player to take the set piece.");
                return;
            }
            else if (!potentialKickers.Contains(token))
            {
                Debug.LogWarning($"Token {token.name} is not close to the ball. Invalid Selection for a Kicker!");
                return;
            }
            else
            {
                Debug.LogWarning($"Token {token.name} Selected to take the Set Piece!");
                SelectKickerAndAdvance(token);
                return;
            }
        }
        // Debug.Log($"Selected token: {token.name} for current phase {MatchManager.Instance.currentState}");
        if (MatchManager.Instance.currentState.ToString().StartsWith("FreeKickAtt") && !token.isAttacker)
        {
            Debug.LogWarning($"Token {token.name} is not an attacker. Invalid selection for this phase.");
            return;
        }

        if (MatchManager.Instance.currentState.ToString().StartsWith("FreeKickDef") && token.isAttacker)
        {
            Debug.LogWarning($"Token {token.name} is not a defender. Invalid selection for this phase.");
            return;
        }
        if (
            (
                MatchManager.Instance.currentState.ToString().StartsWith("FreeKickAttG")
                || MatchManager.Instance.currentState.ToString().StartsWith("FreeKickDefG")
            )
            && !token.IsGoalKeeper
        )
        {
            if (MatchManager.Instance.currentState.ToString().StartsWith("FreeKickAttG"))
            {
                Debug.LogWarning($"Token {token.name} is not the Goalkeeper of the attacking team.");
            }
            else 
            {
                Debug.LogWarning($"Token {token.name} is not the Goalkeeper of the defending team.");
            }
            return;
        }
        if
        (
            matchManager.currentState.ToString().StartsWith("FreeKickDef") // During DefX state
            && !matchManager.currentState.ToString().StartsWith("FreeKickDefM")
            && !matchManager.currentState.ToString().StartsWith("FreeKickDefG")
            && !token.isAttacker // Clicked token is a defender
            && !shouldDefMoveTokens.Contains(token) // Clicked token is not in the list of defenders that need to move
            && shouldDefMoveTokens.Count >= remainingDefenderMoves // Defenders that need to move are as many as the remaining moves.
        )
        {
            Debug.LogWarning($"There are as many defenders that need to move ({shouldDefMoveTokens.Count}) as remaining defender moves ({remainingDefenderMoves}). Please select defender close to the ball");
            return;
        }
        if
        (
            matchManager.currentState.ToString().StartsWith("FreeKickAtt") // During AttX state
            && token.isAttacker // Clicked token is an attacker
            && potentialKickers.Contains(token) // Clicked token is in the list potential kickers.
            && !CanMovePotentialKickerDuringSetup(token)
        )
        {
            Debug.LogWarning("Keep an attacking outfield player on or near the ball. Select another attacker to move.");
            return;
        }
        if (matchManager.currentState == MatchManager.GameState.FreeKickAttMovement3 && token.isAttacker)
        {
            Debug.Log($"Attacker {token.name} selected for movement 3 hexes.");
            movementPhaseManager.HighlightValidMovementHexes(token, 3);
        }
        else if (matchManager.currentState == MatchManager.GameState.FreeKickDefMovement3 && !token.isAttacker)
        {
            Debug.Log($"Defender {token.name} selected for movement 3 hexes.");
            movementPhaseManager.HighlightValidMovementHexes(token, 3);
        }
        // Clear targetHex if switching tokens mid-selection
        targetHex = null;
        selectedToken = token;
        GameInputManager.ConsumeCurrentClick(nameof(FreeKickManager), "select_setup_token", "selected", consumedByHomeTeam: IsInstructionExpectingHomeTeam());
        ClearSetupMoveHover();
        Debug.Log($"Token {token.name} selected for current phase {MatchManager.Instance.currentState}. Awaiting destination hex.");
    }

    private bool CanMovePotentialKickerDuringSetup(PlayerToken token)
    {
        if (token == null || !potentialKickers.Contains(token))
        {
            return true;
        }

        return potentialKickers.Count > 1;
    }

    private IEnumerator HandleSetupHexSelection(HexCell hex)
    {
        if (isMovingSetupToken) yield break;
        var phaseAtStart = MatchManager.Instance.currentState;
        PlayerToken movingToken = selectedToken;
        // Reject if no token is currently selected
        if (movingToken == null)
        {
            Debug.LogWarning("No token selected. Please select a valid token first.");
            yield break;
        }
        // Check if the hex is valid
        if (hex.isDefenseOccupied || hex.isAttackOccupied)
        {
            Debug.LogWarning($"Hex {hex.coordinates} is occupied. Select a valid destination hex.");
            yield break;
        }

        // Validate hex for defenders in Def phases
        if (phaseAtStart.ToString().StartsWith("FreeKickDef") &&
            // TODO: Check if cube coordinates are needed as defender was not allowed to move to (-17,10) when corner is at (-18, -12)
            HexGridUtils.GetHexStepDistance(hex.coordinates, ball.GetCurrentHex().coordinates) <= 2)
        {
            Debug.LogWarning($"Hex {hex.coordinates} is too close to the ball. Choose another destination.");
            yield break;
        }
        // Validate Reachable Hexes in FreeKick***Movement3 phases
        if (
            (
                phaseAtStart == MatchManager.GameState.FreeKickAttMovement3
                || phaseAtStart == MatchManager.GameState.FreeKickDefMovement3
            )
            && (
                !hexGrid.highlightedHexes.Contains(hex)
                || hex.isDefenseOccupied
                || hex.isAttackOccupied
            )
        )
        {
            Debug.LogWarning($"{movingToken.name} cannot reach {hex.name}");
            yield break;
        }
        GameInputManager.ConsumeCurrentClick(nameof(FreeKickManager), "move_setup_token", "accepted", consumedByHomeTeam: IsInstructionExpectingHomeTeam());
        isMovingSetupToken = true;
        ClearSetupMoveHover();
        targetHex = hex;
        Debug.Log($"Token {movingToken.name} moving to hex {hex.coordinates}.");
        if 
        (
            phaseAtStart == MatchManager.GameState.FreeKickAttMovement3
            || phaseAtStart == MatchManager.GameState.FreeKickDefMovement3
        )
        {
            // Move like in MovementPhase
            yield return StartCoroutine(movementPhaseManager.MoveTokenToHex(
                hex,
                movingToken,
                false,
                shouldCarryBall: false));
        }
        else
        {
            // Jump to selected Hex!
            yield return StartCoroutine(MoveTokenToHex(movingToken, hex));
        }
        KeepCornerKickBallOnSpot();
        isMovingSetupToken = false;
        if (!isActivated || MatchManager.Instance.currentState != phaseAtStart)
        {
            selectedToken = null;
            targetHex = null;
            yield break;
        }
        if (IsDefensiveSetupState(phaseAtStart))
        {
            Debug.Log("We are in Defensive move, checking if we need to remove the token from the list of defenders that need to move.");
            if (movingToken == null)
            {
                Debug.LogWarning("No token selected. Please select a valid token first.");
                yield break;
            }
            if (shouldDefMoveTokens.Contains(movingToken))
            {
                Debug.Log($"Token {movingToken.name} moved to hex {hex.coordinates}. Removing from list of defenders that need to move.");
                shouldDefMoveTokens.Remove(movingToken);
            }
            else
            {
                Debug.LogWarning($"Token {movingToken.name} moved to hex {hex.coordinates}. Not in the list of defenders that need to move.");
            }
            if (IsRegularDefensiveMoveState(phaseAtStart))
            {
                defenderMovesUsed++;
                remainingDefenderMoves--;
            }
        }
        else if (phaseAtStart.ToString().StartsWith("FreeKickAtt"))
        {
            Debug.Log("HandleSetupHexSelection: Calculating potential kickers...");
            CalculatePotentialKickers();
            if (!phaseAtStart.ToString().StartsWith("FreeKickAttG")) attackerMovesUsed++;
        }
        SetupMovedTokens.Add(movingToken);
        selectedToken = null;
        targetHex = null;
        movesUsed++;
        Debug.Log($"Move {movesUsed} just performed");
    }

    /// <summary>The middle of the goal line, while the defending goalkeeper can be sent back there: only if nobody is on it.</summary>
    private HexCell GetGoalkeeperBackToGoalHex(out PlayerToken goalkeeper)
    {
        goalkeeper = null;
        MatchManager match = MatchManager.Instance;
        if (!isActivated || !isWaitingForSetupPhase || IsResolvingSetup || match == null || hexGrid == null
            || match.currentState is not (MatchManager.GameState.FreeKickDefGK1 or MatchManager.GameState.FreeKickDefGK2))
        {
            return null;
        }

        goalkeeper = GetEligibleSetupTokensForDecision().FirstOrDefault(OnlineSetPiecePlayer);
        if (goalkeeper == null) return null;

        var direction = goalkeeper.isHomeTeam ? match.homeTeamDirection : match.awayTeamDirection;
        int goalLine = direction == MatchManager.TeamAttackingDirection.LeftToRight ? -18 : 18;
        HexCell middle = hexGrid.GetHexCellAt(new Vector3Int(goalLine, 0, 0));
        HexCell ballHex = ball != null ? ball.GetCurrentHex() : null;
        bool available = middle != null && !middle.isAttackOccupied && !middle.isDefenseOccupied && middle.GetOccupyingToken() == null
            && ballHex != null && HexGridUtils.GetHexStepDistance(middle.coordinates, ballHex.coordinates) > 2;
        return available ? middle : null;
    }

    private bool TrySendGoalkeeperBackToGoal()
    {
        HexCell middle = GetGoalkeeperBackToGoalHex(out PlayerToken goalkeeper);
        if (middle == null) return false;

        // The same move as clicking the goalkeeper and then the hex.
        selectedToken = goalkeeper;
        StartCoroutine(HandleSetupHexSelection(middle));
        return true;
    }

    private bool CanShowSetupMoveHover(HexCell hex)
    {
        if (!isActivated
            || !isWaitingForSetupPhase
            || selectedToken == null
            || hex == null
            || finalThirdManager.isActivated
            || isMovingSetupToken
            || MatchManager.Instance == null
            || MatchManager.Instance.difficulty_level != 1)
        {
            return false;
        }

        if (hex.isDefenseOccupied || hex.isAttackOccupied)
        {
            return false;
        }

        MatchManager.GameState state = MatchManager.Instance.currentState;
        if (!IsSelectedTokenValidForSetupState(state))
        {
            return false;
        }

        if (state.ToString().StartsWith("FreeKickDef"))
        {
            HexCell ballHex = ball != null ? ball.GetCurrentHex() : null;
            if (ballHex == null || HexGridUtils.GetHexStepDistance(hex.coordinates, ballHex.coordinates) <= 2)
            {
                return false;
            }
        }

        if ((state == MatchManager.GameState.FreeKickAttMovement3
                || state == MatchManager.GameState.FreeKickDefMovement3)
            && !hexGrid.highlightedHexes.Contains(hex))
        {
            return false;
        }

        return true;
    }

    private bool IsSelectedTokenValidForSetupState(MatchManager.GameState state)
    {
        if (state.ToString().StartsWith("FreeKickAtt") && !selectedToken.isAttacker)
        {
            return false;
        }

        if (state.ToString().StartsWith("FreeKickDef") && selectedToken.isAttacker)
        {
            return false;
        }

        if ((state == MatchManager.GameState.FreeKickAttGK
                || state == MatchManager.GameState.FreeKickDefGK1
                || state == MatchManager.GameState.FreeKickDefGK2)
            && !selectedToken.IsGoalKeeper)
        {
            return false;
        }

        return true;
    }

    private void AttemptToAdvanceToNextPhase()
    {
        if (IsResolvingSetup) return;
        if (ShouldBlockDefensiveForfeit())
        {
            return;
        }
        else if (
            IsRegularDefensiveMoveState(MatchManager.Instance.currentState)
        )
        {
            Debug.Log("Forfeiting current Defensive move.");
            remainingDefenderMoves -= 2 - movesUsed;
            defenderMovesUsed += 2 - movesUsed;
            movesUsed = 2;
        }
        else if (
            MatchManager.Instance.currentState.ToString().StartsWith("FreeKickDefG")
            || MatchManager.Instance.currentState.ToString().StartsWith("FreeKickAttG")
        )
        {
            Debug.Log("Forfeiting current GK move.");
            movesUsed = 1;
        }
        else if (
            MatchManager.Instance.currentState.ToString().StartsWith("FreeKickAttM")
            || MatchManager.Instance.currentState.ToString().StartsWith("FreeKickDefM")
        )
        {
            Debug.Log("Forfeiting current Movement of 3 Hexes.");
            movesUsed = 1;
        }
        else if (MatchManager.Instance.currentState.ToString().StartsWith("FreeKickAtt3"))
        {
            Debug.Log("Forfeiting current Attacking move.");
            if (isCornerKick)
            {
                attackerMovesUsed += 2 - movesUsed;
                movesUsed = 2;
            }
            else
            {
                attackerMovesUsed += 3 - movesUsed;
                movesUsed = 3;
            }
        }
        else if (
            MatchManager.Instance.currentState.ToString().StartsWith("FreeKickAtt")
        )
        {
            Debug.Log("Forfeiting current Attacking move.");
            attackerMovesUsed += 2 - movesUsed;
            movesUsed = 2;
        }
        else Debug.LogError($"I do not know what to do from {MatchManager.Instance.currentState}");
        // AdvanceToNextPhase(MatchManager.Instance.currentState);
    }

    private bool IsDefensiveSetupState(MatchManager.GameState state)
    {
        return state == MatchManager.GameState.FreeKickDefGK1
            || state == MatchManager.GameState.FreeKickDefGK2
            || state == MatchManager.GameState.FreeKickDef1
            || state == MatchManager.GameState.FreeKickDef2
            || state == MatchManager.GameState.FreeKickDef3
            || state == MatchManager.GameState.FreeKickDefMovement3;
    }

    private bool IsRegularDefensiveMoveState(MatchManager.GameState state)
    {
        return state == MatchManager.GameState.FreeKickDef1
            || state == MatchManager.GameState.FreeKickDef2
            || state == MatchManager.GameState.FreeKickDef3;
    }

    private bool ShouldBlockDefensiveForfeit()
    {
        if (!WouldBlockDefensiveForfeit(out int remainingDefenderMovesIfForfeited, out List<PlayerToken> defendersTooClose))
        {
            return false;
        }

        Debug.LogWarning($"You cannot forfeit this defensive move. Remaining defender moves would be {remainingDefenderMovesIfForfeited}, but defenders within 2 hexes still need to move: {FormatTokenNames(defendersTooClose)}.");
        return true;
    }

    private bool WouldBlockDefensiveForfeit(out int remainingDefenderMovesIfForfeited, out List<PlayerToken> defendersTooClose)
    {
        remainingDefenderMovesIfForfeited = remainingDefenderMoves;
        defendersTooClose = new List<PlayerToken>();
        if (MatchManager.Instance == null)
        {
            return false;
        }

        MatchManager.GameState state = MatchManager.Instance.currentState;
        if (!IsDefensiveSetupState(state))
        {
            return false;
        }

        defendersTooClose = GetRequiredDefendersToMove();
        if (defendersTooClose.Count == 0)
        {
            return false;
        }

        remainingDefenderMovesIfForfeited = GetRemainingDefenderMovesIfForfeitAccepted(state);
        return remainingDefenderMovesIfForfeited < defendersTooClose.Count;
    }

    private int GetRemainingDefenderMovesIfForfeitAccepted(MatchManager.GameState state)
    {
        if (IsRegularDefensiveMoveState(state))
        {
            return remainingDefenderMoves - (2 - movesUsed);
        }

        return remainingDefenderMoves;
    }

    private void BeginFinalKickerSelection()
    {
        matchManager.SetSubstitutionsAvailable(false, isCornerKick
            ? "Corner Kick final kicker selection"
            : "Free Kick final kicker selection");
        matchManager.currentState = MatchManager.GameState.FreeKickDefineKicker;
        isWaitingforMovement3 = false;
        isWaitingForSetupPhase = false;
        ResetMoves();
        KeepCornerKickBallOnSpot();
        CalculatePotentialKickers();
        matchManager.ResumeMatchClockForLivePlay();

        if (potentialKickers.Count > 1)
        {
            Debug.Log($"Multiple potential kickers available. Select one from the {potentialKickers.Count} near the ball!");
            isWaitingForFinalKickerSelection = true;
            return;
        }

        if (potentialKickers.Count == 1)
        {
            SelectKickerAndAdvance(potentialKickers[0]);
            return;
        }

        // A free kick can skip initial placement and finish setup without an outfield player nearby.
        // Offer placement here without replaying the setup moves.
        isWaitingForFinalKickerSelection = false;
        isWaitingForKickerSelection = true;
        Debug.Log("Select an attacking outfield player to move near the ball and take the set piece.");
    }

    private void SelectKickerAndAdvance(PlayerToken kicker)
    {
        if (!IsEligibleSetPieceTaker(kicker))
        {
            Debug.LogWarning("Select an attacking outfield player to take the set piece.");
            return;
        }

        selectedKicker = kicker;
        isWaitingForSetupPhase = false;
        isWaitingforMovement3 = false;
        isWaitingForFinalKickerSelection = false;
        MatchManager.Instance.ClearLastTokenChain();
        MatchManager.Instance.SetLastToken(selectedKicker);
        MatchManager.Instance.MarkSetPieceTakerForNextTouchExclusion(selectedKicker);
        Debug.Log($"{selectedKicker.name} selected as the kicker!");
        MatchManager.Instance.RecordActionSelection(
            CurrentSetPieceActionName(),
            selectedKicker,
            CurrentSetPieceHex(),
            new Dictionary<string, string> { ["selection"] = "final_kicker" });
        RecordSetPieceOutcome(
            "restart.taker_selected",
            "final_kicker_selected",
            selectedKicker,
            selectedKicker.GetCurrentHex(),
            new Dictionary<string, string> { ["phase"] = "final_kicker_selection" });
        AdvanceToNextPhase(MatchManager.GameState.FreeKickDefineKicker);
    }

    public void AdvanceToNextPhase(MatchManager.GameState currentPhase)
    {
        Debug.Log($"Advancing from {currentPhase} phase.");

        switch (currentPhase)
        {
            case MatchManager.GameState.FreeKickAttGK:
                MatchManager.Instance.currentState = MatchManager.GameState.FreeKickDefGK1;
                StartCoroutine(HandleSetupPhase(MatchManager.GameState.FreeKickDefGK1, 1));
                break;
            case MatchManager.GameState.FreeKickDefGK1:
                MatchManager.Instance.currentState = MatchManager.GameState.FreeKickAtt1;
                StartCoroutine(HandleSetupPhase(MatchManager.GameState.FreeKickAtt1, 2));
                break;
            case MatchManager.GameState.FreeKickAtt1:
                MatchManager.Instance.currentState = MatchManager.GameState.FreeKickDef1;
                StartCoroutine(HandleSetupPhase(MatchManager.GameState.FreeKickDef1, 2));
                break;
            case MatchManager.GameState.FreeKickDef1:
                MatchManager.Instance.currentState = MatchManager.GameState.FreeKickAtt2;
                StartCoroutine(HandleSetupPhase(MatchManager.GameState.FreeKickAtt2, 2));
                break;
            case MatchManager.GameState.FreeKickAtt2:
                MatchManager.Instance.currentState = MatchManager.GameState.FreeKickDef2;
                StartCoroutine(HandleSetupPhase(MatchManager.GameState.FreeKickDef2, 2));
                break;
            case MatchManager.GameState.FreeKickDef2:
                MatchManager.Instance.currentState = MatchManager.GameState.FreeKickAtt3;
                if (isCornerKick) StartCoroutine(HandleSetupPhase(MatchManager.GameState.FreeKickAtt3, 2));
                else StartCoroutine(HandleSetupPhase(MatchManager.GameState.FreeKickAtt3, 3));
                break;
            case MatchManager.GameState.FreeKickAtt3:
                MatchManager.Instance.currentState = MatchManager.GameState.FreeKickDef3;
                StartCoroutine(HandleSetupPhase(MatchManager.GameState.FreeKickDef3, 2));
                break;
            case MatchManager.GameState.FreeKickDef3:
                MatchManager.Instance.currentState = MatchManager.GameState.FreeKickDefGK2;
                StartCoroutine(HandleSetupPhase(MatchManager.GameState.FreeKickDefGK2, 1));
                break;
            case MatchManager.GameState.FreeKickDefGK2:
                if (isCornerKick)
                {
                    isWaitingforMovement3 = true;
                    matchManager.currentState = MatchManager.GameState.FreeKickAttMovement3;
                    matchManager.ResumeMatchClockForLivePlay();
                    StartCoroutine(HandleSetupPhase(MatchManager.GameState.FreeKickAttMovement3, 1));
                }
                else
                {
                    BeginFinalKickerSelection();
                }
                break;
            case MatchManager.GameState.FreeKickAttMovement3:
                matchManager.currentState = MatchManager.GameState.FreeKickDefMovement3;
                StartCoroutine(HandleSetupPhase(MatchManager.GameState.FreeKickDefMovement3, 1));
                break;
            case MatchManager.GameState.FreeKickDefMovement3:
                BeginFinalKickerSelection();
                break;
            case MatchManager.GameState.FreeKickDefineKicker:
                matchManager.currentState = MatchManager.GameState.FreeKickExecution;
                isWaitingForFinalKickerSelection = false;
                isWaitingForExecution = true;
                RecordSetPieceOutcome(
                    "restart.execution_ready",
                    "ready",
                    selectedKicker,
                    CurrentSetPieceHex());
                // FreeKickCleanup();
                if (isCornerKick)
                {
                    MatchManager.Instance.EnableCornerKickOptions();
                    Debug.Log("Corner Kick Preparation completed. Ready for execution.");
                    Debug.Log("Available Options are: Short Standard [P]ass (6 Hexes), [C]ross (High Pass) up to 15 Hexes away or in the box on an attacker, no More movements.)");
                }
                else
                {
                    MatchManager.Instance.EnableFreeKickOptions();
                    Debug.Log("Free Kick Preparation completed. Ready for execution.");
                    Debug.Log(isIndirectFreeKick
                        ? "Available Options are: Standard [P]ass, [L]ong Ball, [C]ross (High Pass). Shot is not available from an indirect offside free kick."
                        : "Available Options are: Standard [P]ass, [L]ong Ball, [C]ross (High Pass), [S]hot!");
                }
                break;
        }
    }

    public bool ShouldPauseMatchClockForState(MatchManager.GameState state)
    {
        if (isCornerKick
            && (state == MatchManager.GameState.FreeKickAttMovement3
                || state == MatchManager.GameState.FreeKickDefMovement3))
        {
            return false;
        }

        return true;
    }

    private void FreeKickCleanup()
    {
        ResetMoves();
        isCornerKick = false;
        isIndirectFreeKick = false;
        mandatoryDefenderToMove = null;
        // selectedKicker = null; 
        spotkick = null;
        restartSpot = null;
        potentialKickers.Clear();
        remainingDefenderMoves = 0;
    }

    private void ResetMoves()
    {
        remainingDefenderMoves = 6;
        attackerMovesUsed = 0;
        defenderMovesUsed = 0;
        movesUsed = 0;
        selectedToken = null;
        targetHex = null;
        shouldDefMoveTokens.Clear();
    }

    private string CurrentSetPieceActionName()
    {
        return isCornerKick ? "corner" : "free_kick";
    }

    private HexCell CurrentSetPieceHex()
    {
        return isCornerKick && spotkick != null ? spotkick : restartSpot ?? ball?.GetCurrentHex();
    }

    private PlayerToken CurrentSetPieceActor()
    {
        return selectedKicker != null ? selectedKicker : MatchManager.Instance?.LastTokenToTouchTheBallOnPurpose;
    }

    private void RecordSetPieceSelection(string outcome, KeyCode key)
    {
        MatchManager.Instance.RecordActionSelection(
            CurrentSetPieceActionName(),
            CurrentSetPieceActor(),
            CurrentSetPieceHex(),
            new Dictionary<string, string>
            {
                ["selection"] = outcome,
                ["key"] = key.ToString()
            });
        RecordSetPieceOutcome(
            "restart.option_selected",
            outcome,
            CurrentSetPieceActor(),
            CurrentSetPieceHex(),
            new Dictionary<string, string> { ["key"] = key.ToString() });
    }

    private void RecordSetPieceOutcome(
        string kind,
        string outcome,
        PlayerToken actor = null,
        HexCell targetHex = null,
        Dictionary<string, string> details = null)
    {
        if (MatchManager.Instance == null)
        {
            return;
        }

        Dictionary<string, string> eventDetails = details != null
            ? new Dictionary<string, string>(details)
            : new Dictionary<string, string>();
        eventDetails["restartType"] = CurrentSetPieceActionName();
        MatchManager.Instance.RecordGameplayOutcome(
            kind,
            CurrentSetPieceActionName(),
            outcome,
            actor: actor ?? CurrentSetPieceActor(),
            sourceHex: CurrentSetPieceHex(),
            targetHex: targetHex,
            details: eventDetails);
    }

    public IEnumerator MoveTokenToHex(PlayerToken token, HexCell targetHex)
    {
        hexGrid.ClearHighlightedHexes();
        HexCell tokenHex = token.GetCurrentHex();
        if (token.isAttacker)
        {
            tokenHex.isAttackOccupied = false;
            tokenHex.ResetHighlight();
            targetHex.isAttackOccupied = true;  // Mark the target hex as occupied by an attacker
        }
        else
        {
            tokenHex.isDefenseOccupied = false;
            tokenHex.ResetHighlight();
            targetHex.isDefenseOccupied = true;  // Mark the target hex as occupied by an attacker
        }
        yield return StartCoroutine(token.JumpToHex(targetHex));
        if (token.isAttacker)
        {
            targetHex.HighlightHex("isAttackOccupied");
        }
        else
        {
            targetHex.HighlightHex("isDefenseOccupied");
        }
        ball.AdjustBallHeightBasedOnOccupancy();
        yield return null;
    }

    private void KeepCornerKickBallOnSpot()
    {
        if (!isCornerKick || ball == null || spotkick == null)
        {
            return;
        }

        if (ball.GetCurrentHex() != spotkick)
        {
            Debug.Log($"Corner Kick setup moved the ball away from {spotkick.coordinates}. Returning it to the corner spot.");
            ball.PlaceAtCell(spotkick);
            return;
        }

        ball.AdjustBallHeightBasedOnOccupancy();
    }

    public string GetDebugStatus()
    {
        StringBuilder sb = new();
        sb.Append("FK: ");

        if (isActivated) sb.Append("isActivated, ");
        if (isWaitingForKickerSelection) sb.Append("isWaitingForKickerSelection, ");
        if (isWaitingForSetupPhase) sb.Append("isWaitingForSetupPhase, ");
        if (isWaitingforMovement3) sb.Append("isWaitingforMovement3, ");
        if (isWaitingForFinalKickerSelection) sb.Append("isWaitingForFinalKickerSelection, ");
        if (isWaitingForExecution) sb.Append("isWaitingForExecution, ");
        if (isCornerKick) sb.Append("isCornerKick, ");
        if (targetHex != null) sb.Append($"targetHex: {targetHex.name}, ");

        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2; // Trim trailing comma
        return sb.ToString();
    }

    private static string FormatTokenNames(IEnumerable<PlayerToken> tokens)
    {
        List<string> names = tokens
            .Where(token => token != null)
            .Select(token => !string.IsNullOrWhiteSpace(token.playerName) ? token.playerName : token.name)
            .ToList();

        return names.Count > 0 ? string.Join(", ", names) : "none";
    }

    private bool IsRegularAttackingMoveState(MatchManager.GameState state)
    {
        return state == MatchManager.GameState.FreeKickAtt1
            || state == MatchManager.GameState.FreeKickAtt2
            || state == MatchManager.GameState.FreeKickAtt3;
    }

    private void AppendMoveStage(StringBuilder sb, MatchManager.GameState state)
    {
        if (IsRegularAttackingMoveState(state))
        {
            int maxAttackMoves = isCornerKick ? 6 : 7;
            int currentAttackMove = Mathf.Clamp(attackerMovesUsed + 1, 1, maxAttackMoves);
            sb.Append($"Attack Move {currentAttackMove} of {maxAttackMoves}. ");
        }
        else if (IsRegularDefensiveMoveState(state))
        {
            int currentDefenseMove = Mathf.Clamp(defenderMovesUsed + 1, 1, 6);
            sb.Append($"Defense Move {currentDefenseMove} of 6. ");
        }
    }

    private bool CanForfeitCurrentInstructionPhase()
    {
        return !WouldBlockDefensiveForfeit(out _, out _);
    }

    private string FormatSetupSkipInstruction(string fallbackInstruction)
    {
        return CanForfeitCurrentInstructionPhase()
            ? fallbackInstruction
            : "This phase cannot be skipped until the required defender is moved. ";
    }

    private string FormatBackToGoalOption()
        => GetGoalkeeperBackToGoalHex(out _) != null ? "Press [G] to put them back in the middle of the goal line, " : "";

    private void AppendSetPieceObligations(StringBuilder sb, MatchManager.GameState state)
    {
        List<PlayerToken> currentKickers = GetPotentialKickersAroundBall();
        List<PlayerToken> defendersTooClose = GetRequiredDefendersToMove();

        if (IsRegularAttackingMoveState(state))
        {
            sb.Append(currentKickers.Count == 0
                ? "\nSet Piece Checks: Potential Kickers: None. If none becomes eligible by the end of repositioning, you'll be asked to select one. "
                : $"\nSet Piece Checks: Potential Kickers: {FormatTokenNames(currentKickers)}. ");
            return;
        }

        if (!IsDefensiveSetupState(state))
        {
            return;
        }

        if (defendersTooClose.Count == 0)
        {
            return;
        }

        sb.Append($"\nSet Piece Checks: {FormatTokenNames(defendersTooClose)} MUST be moved away from the ball. ");
    }

    private bool AppendExecutionPreviewInstruction(StringBuilder sb)
    {
        MatchManager activeMatchManager = MatchManager.Instance;

        if (groundBallManager != null && groundBallManager.isActivated && groundBallManager.isAwaitingTargetSelection)
        {
            if (isCornerKick)
            {
                if (groundBallManager.currentTargetHex == null)
                {
                    sb.Append("Short Standard Pass selected; click a target Hex within 6 hexes, or press [C] to switch to Cross, ");
                }
                else
                {
                    sb.Append("Short Standard Pass target selected; click the same selected Hex again to confirm, click another target to change, or press [C] to switch to Cross, ");
                }
            }
            else
            {
                string alternateOptions = FormatFreeKickExecutionOptions(KeyCode.P);
                if (groundBallManager.currentTargetHex == null)
                {
                    sb.Append($"Standard Pass selected; click a target Hex, or press {alternateOptions} to change option, ");
                }
                else
                {
                    sb.Append($"Standard Pass target selected; click the same selected Hex again to confirm, click another target to change, or press {alternateOptions} to change option, ");
                }
            }
            return true;
        }

        if (highPassManager != null && highPassManager.isActivated && highPassManager.isWaitingForConfirmation)
        {
            if (isCornerKick)
            {
                if (highPassManager.currentTargetHex == null)
                {
                    sb.Append("Cross selected; click a valid attacker target Hex, or press [P] to switch to Short Standard Pass, ");
                }
                else
                {
                    sb.Append("Cross target selected; click the same selected Hex again to confirm, click another valid attacker target to change, or press [P] to switch to Short Standard Pass, ");
                }
                return true;
            }

            string alternateOptions = FormatFreeKickExecutionOptions(KeyCode.C);
            if (highPassManager.currentTargetHex == null)
            {
                sb.Append($"High Pass selected; click a valid target Hex, or press {alternateOptions} to change option, ");
            }
            else
            {
                sb.Append($"High Pass target selected; click the same selected Hex again to confirm, click another valid target to change, or press {alternateOptions} to change option, ");
            }
            return true;
        }

        if (!isCornerKick
            && activeMatchManager != null
            && activeMatchManager.longBallManager != null
            && activeMatchManager.longBallManager.isActivated
            && activeMatchManager.longBallManager.isAwaitingTargetSelection)
        {
            string alternateOptions = FormatFreeKickExecutionOptions(KeyCode.L);
            if (activeMatchManager.longBallManager.currentTargetHex == null)
            {
                sb.Append($"Long Ball selected; click a target Hex, or press {alternateOptions} to change option, ");
            }
            else
            {
                sb.Append($"Long Ball target selected; click the same selected Hex again to confirm, click another target to change, or press {alternateOptions} to change option, ");
            }
            return true;
        }

        if (!isCornerKick
            && activeMatchManager != null
            && activeMatchManager.shotManager != null
            && activeMatchManager.shotManager.isWaitingForShotCommitConfirmation)
        {
            sb.Append($"Free Kick Shot selected; press [S] again to commit, or press {FormatFreeKickExecutionOptions(KeyCode.S)} to change option, ");
            return true;
        }

        return false;
    }

    private string FormatFreeKickExecutionOptions(KeyCode selectedOption)
    {
        List<string> options = new();
        if (selectedOption != KeyCode.P) options.Add("[P]");
        if (selectedOption != KeyCode.C) options.Add("[C]");
        if (selectedOption != KeyCode.L) options.Add("[L]");
        if (selectedOption != KeyCode.S && IsFreeKickShotAvailable()) options.Add("[S]");
        return string.Join(", ", options);
    }

    public void PopulateRoomDecisionContext(RoomDecisionContext context)
    {
        if (context == null || !isActivated || finalThirdManager.isActivated)
        {
            return;
        }

        if (isMovingSetupToken)
        {
            context.AddActionSummary("No Free Kick setup decision while a token is moving");
            return;
        }

        if (isHandlingKickerSelection)
        {
            context.AddActionSummary("No Free Kick setup decision while kicker selection is resolving");
            return;
        }

        if (isWaitingForKickerSelection)
        {
            if (CanSkipInitialTakerPlacement())
            {
                context.AddKeyActionCandidate(
                    nameof(FreeKickManager),
                    RoomActionType.FreeKick,
                    RoomDecisionStep.ChooseActionType,
                    "X",
                    "Press [X] to skip initial placement. A taker is required before the kick",
                    executionCommand: "initial_taker_skip",
                    isForfeit: true);
            }

            context.AddActionSummary(isCornerKick
                ? "Click an attacking outfield player to move to the Corner Kick spot"
                : "Click an attacking outfield player to move to the Free Kick spot");
            foreach (PlayerToken token in GetEligibleInitialKickersForDecision())
            {
                AddFreeKickActorCandidate(context, token, "Select initial set-piece taker");
            }
        }

        if (isWaitingForSetupPhase)
        {
            if (CanForfeitCurrentInstructionPhase())
            {
                MatchManager.GameState state = MatchManager.Instance != null ? MatchManager.Instance.currentState : matchManager.currentState;
                bool isGoalkeeperReposition = IsGoalkeeperRepositionSetupState(state);
                context.AddKeyActionCandidate(
                    nameof(FreeKickManager),
                    RoomActionType.FreeKick,
                    RoomDecisionStep.InterruptionChoice,
                    "X",
                    "Press [X] to skip this Free Kick setup phase",
                    executionCommand: isGoalkeeperReposition
                        ? "goalkeeper_reposition_skip"
                        : "setup_phase_skip",
                    isForfeit: !isGoalkeeperReposition);
                if (isGoalkeeperReposition)
                    context.actions.Last().actor = selectedToken ?? MatchManager.Instance.playerTokenManager.allTokens
                        .FirstOrDefault(token => token != null && token.isPlaying && token.IsGoalKeeper
                            && token.isHomeTeam == (IsInstructionExpectingHomeTeam() == true));
            }

            if (selectedToken != null)
            {
                string tokenName = !string.IsNullOrWhiteSpace(selectedToken.playerName)
                    ? selectedToken.playerName
                    : selectedToken.name;
                context.AddActionSummary($"Click a legal setup hex to move {tokenName}");
                foreach (HexCell hex in GetLegalSetupDestinationsForDecision())
                {
                    context.AddAction(new RoomActionCandidate { manager = nameof(FreeKickManager),
                        actionType = RoomActionType.SetupMove, step = RoomDecisionStep.ChooseTarget,
                        actor = selectedToken, targetHex = hex,
                        label = $"Move {tokenName} to hex {hex.coordinates}", isExecutableNow = true });
                }

                context.AddActionSummary("Click another eligible setup token to switch selection");
            }
            else
            {
                context.AddActionSummary(BuildSetupTokenSelectionSummary());
            }

            foreach (PlayerToken token in GetEligibleSetupTokensForDecision())
            {
                AddFreeKickActorCandidate(context, token, "Select setup mover");
            }
        }

        if (isWaitingForFinalKickerSelection)
        {
            context.AddActionSummary("Click an attacking outfield player on or touching the ball to take the set piece");
            foreach (PlayerToken token in potentialKickers)
            {
                AddFreeKickActorCandidate(context, token, "Select final set-piece taker");
            }
        }

        if (isWaitingForExecution)
        {
            MatchManager currentMatch = MatchManager.Instance ?? matchManager;
            if (currentMatch?.shotManager?.isWaitingForShotCommitConfirmation == true)
            {
                // The first press only previewed the shot. This manager still owns the press that takes it.
                context.AddKeyActionCandidate(
                    nameof(FreeKickManager),
                    RoomActionType.Shot,
                    RoomDecisionStep.Confirm,
                    "S",
                    "Press [S] again to commit the Free Kick Shot");
                return;
            }

            // Once an execution manager has accepted P/C/L/S it owns the next
            // input sequence.  Keeping the FreeKick root keys alive here lets an
            // automated player press the same action key again while target maps
            // are still being calculated (most visibly for High Pass), creating
            // a legal-input soft loop.  Wait for the child manager to finish.
            if (IsExecutionChildManagerActive())
            {
                context.AddActionSummary("Waiting for the selected Free Kick action to resolve");
                return;
            }

            if (isCornerKick)
            {
                context.AddKeyActionCandidate(
                    nameof(FreeKickManager),
                    RoomActionType.GroundPass,
                    RoomDecisionStep.ChooseActionType,
                    "P",
                    "Press [P] for a short Corner Kick Standard Pass");
                context.AddKeyActionCandidate(
                    nameof(FreeKickManager),
                    RoomActionType.HighPass,
                    RoomDecisionStep.ChooseActionType,
                    "C",
                    "Press [C] to Cross");
                return;
            }

            context.AddKeyActionCandidate(
                nameof(FreeKickManager),
                RoomActionType.GroundPass,
                RoomDecisionStep.ChooseActionType,
                "P",
                "Press [P] for a Free Kick Standard Pass");
            context.AddKeyActionCandidate(
                nameof(FreeKickManager),
                RoomActionType.HighPass,
                RoomDecisionStep.ChooseActionType,
                "C",
                "Press [C] for a Free Kick High Pass");
            context.AddKeyActionCandidate(
                nameof(FreeKickManager),
                RoomActionType.LongBall,
                RoomDecisionStep.ChooseActionType,
                "L",
                "Press [L] for a Free Kick Long Ball");
            if (IsFreeKickShotAvailable())
            {
                context.AddKeyActionCandidate(
                    nameof(FreeKickManager),
                    RoomActionType.Shot,
                    RoomDecisionStep.ChooseActionType,
                    "S",
                    "Press [S] for a Free Kick Shot");
            }
        }
    }

    private bool IsExecutionChildManagerActive()
    {
        MatchManager activeMatchManager = MatchManager.Instance ?? matchManager;
        return groundBallManager?.isActivated == true
            || highPassManager?.isActivated == true
            || activeMatchManager?.longBallManager?.isActivated == true
            || activeMatchManager?.shotManager?.isActivated == true
            || activeMatchManager?.shotManager?.isWaitingForShotCommitConfirmation == true;
    }

    private static void AddFreeKickActorCandidate(RoomDecisionContext context, PlayerToken token, string labelPrefix)
    {
        if (context == null || token == null)
        {
            return;
        }

        string tokenName = !string.IsNullOrWhiteSpace(token.playerName) ? token.playerName : token.name;
        context.AddTokenActionCandidate(
            nameof(FreeKickManager),
            RoomActionType.FreeKick,
            RoomDecisionStep.ChooseActor,
            token,
            $"{labelPrefix}: {tokenName}");
    }

    private IEnumerable<PlayerToken> GetEligibleInitialKickersForDecision()
    {
        IEnumerable<PlayerToken> tokens = MatchManager.Instance?.playerTokenManager?.allTokens;
        if (tokens == null)
        {
            tokens = FindObjectsByType<PlayerToken>();
        }

        return tokens.Where(IsEligibleSetPieceTaker);
    }

    private string BuildSetupTokenSelectionSummary()
    {
        MatchManager.GameState state = MatchManager.Instance != null ? MatchManager.Instance.currentState : matchManager.currentState;
        if (state == MatchManager.GameState.FreeKickDefineKicker)
        {
            return "Click a potential set-piece taker";
        }

        if (state == MatchManager.GameState.FreeKickAttGK)
        {
            return "Click the attacking goalkeeper";
        }

        if (state == MatchManager.GameState.FreeKickDefGK1 || state == MatchManager.GameState.FreeKickDefGK2)
        {
            return "Click the defending goalkeeper";
        }

        if (state == MatchManager.GameState.FreeKickAttMovement3 || IsRegularAttackingMoveState(state))
        {
            return "Click an attacking token to move";
        }

        if (state == MatchManager.GameState.FreeKickDefMovement3 || IsDefensiveSetupState(state))
        {
            List<PlayerToken> requiredDefenders = GetRequiredDefendersToMove();
            return requiredDefenders.Count > 0
                ? $"Click a defending token to move; required: {FormatTokenNames(requiredDefenders)}"
                : "Click a defending token to move";
        }

        return "Click an eligible setup token";
    }

    private IEnumerable<PlayerToken> GetEligibleSetupTokensForDecision()
    {
        IEnumerable<PlayerToken> tokens = MatchManager.Instance?.playerTokenManager?.allTokens;
        if (tokens == null)
        {
            tokens = FindObjectsByType<PlayerToken>();
        }

        foreach (PlayerToken token in tokens)
        {
            if (IsSetupTokenSelectableForDecision(token))
            {
                yield return token;
            }
        }
    }

    private bool IsSetupTokenSelectableForDecision(PlayerToken token)
    {
        if (token == null || token.GetCurrentHex() == null || MatchManager.Instance == null)
        {
            return false;
        }

        MatchManager.GameState state = MatchManager.Instance.currentState;
        if (state == MatchManager.GameState.FreeKickDefineKicker)
        {
            return IsEligibleSetPieceTaker(token) && potentialKickers.Contains(token);
        }

        string stateName = state.ToString();
        if (stateName.StartsWith("FreeKickAtt") && !token.isAttacker)
        {
            return false;
        }

        if (stateName.StartsWith("FreeKickDef") && token.isAttacker)
        {
            return false;
        }

        if ((state == MatchManager.GameState.FreeKickAttGK
                || state == MatchManager.GameState.FreeKickDefGK1
                || state == MatchManager.GameState.FreeKickDefGK2)
            && !token.IsGoalKeeper)
        {
            return false;
        }

        if (stateName.StartsWith("FreeKickDef")
            && !stateName.StartsWith("FreeKickDefM")
            && !stateName.StartsWith("FreeKickDefG")
            && !shouldDefMoveTokens.Contains(token)
            && shouldDefMoveTokens.Count >= remainingDefenderMoves)
        {
            return false;
        }

        if (stateName.StartsWith("FreeKickAtt")
            && token.isAttacker
            && potentialKickers.Contains(token)
            && !CanMovePotentialKickerDuringSetup(token))
        {
            return false;
        }

        return true;
    }

    private static bool IsGoalkeeperRepositionSetupState(MatchManager.GameState state)
    {
        return state == MatchManager.GameState.FreeKickAttGK
            || state == MatchManager.GameState.FreeKickDefGK1
            || state == MatchManager.GameState.FreeKickDefGK2;
    }

    private IEnumerable<HexCell> GetLegalSetupDestinationsForDecision()
    {
        if (hexGrid == null || hexGrid.cells == null || selectedToken == null || MatchManager.Instance == null)
        {
            yield break;
        }

        MatchManager.GameState state = MatchManager.Instance.currentState;
        if (state == MatchManager.GameState.FreeKickAttMovement3
            || state == MatchManager.GameState.FreeKickDefMovement3)
        {
            foreach (HexCell hex in hexGrid.highlightedHexes)
            {
                if (hex != null && !hex.isOutOfBounds && !hex.isAttackOccupied && !hex.isDefenseOccupied)
                {
                    yield return hex;
                }
            }

            yield break;
        }

        foreach (HexCell hex in hexGrid.cells)
        {
            if (IsLegalSetupDestinationForDecision(hex, state))
            {
                yield return hex;
            }
        }
    }

    private bool IsLegalSetupDestinationForDecision(HexCell hex, MatchManager.GameState state)
    {
        if (hex == null || hex.isOutOfBounds || hex.isAttackOccupied || hex.isDefenseOccupied)
        {
            return false;
        }

        if (!IsSelectedTokenValidForSetupState(state))
        {
            return false;
        }

        if (state.ToString().StartsWith("FreeKickDef"))
        {
            HexCell ballHex = ball != null ? ball.GetCurrentHex() : null;
            if (ballHex == null || HexGridUtils.GetHexStepDistance(hex.coordinates, ballHex.coordinates) <= 2)
            {
                return false;
            }
        }

        return true;
    }

    public string GetInstructions()
    {
        StringBuilder sb = new();
        sb.Append(isCornerKick ? "CK: " : "FK: ");

        if (!isActivated) return "";
        MatchManager activeMatchManager = MatchManager.Instance != null ? MatchManager.Instance : matchManager;
        if (activeMatchManager == null) return "";

        if (isWaitingForKickerSelection)
        {
            if (!CanSkipInitialTakerPlacement())
            {
                sb.Append(activeMatchManager.currentState == MatchManager.GameState.FreeKickDefineKicker
                    ? "Select an attacking outfield player to place next to the ball and take the kick. "
                    : "Click an attacking outfield player to move to the set-piece spot. ");
            }
            else
            {
                sb.Append("Click an attacking outfield player to move to the set-piece spot, or press [X] to skip initial placement. A taker is required before the kick. ");
            }
        }
        if (isWaitingForSetupPhase)
        {
            AppendMoveStage(sb, activeMatchManager.currentState);
            switch (activeMatchManager.currentState)
            {
                case MatchManager.GameState.FreeKickAttGK:
                    if (selectedToken != null)
                    {
                        sb.Append($"Click on a Hex to move {selectedToken.name} to, or Press [X] to leave them there, ");
                    }
                    else
                    {
                        sb.Append("Click on the Attacking GK to adjust their position before the moving sequence or Press [X] to leave them there, ");
                    }
                    break;
                case MatchManager.GameState.FreeKickDefGK1:
                    if (selectedToken != null)
                    {
                        sb.Append(FormatSetupSkipInstruction($"Click on a Hex to move {selectedToken.name} to, {FormatBackToGoalOption()}or Press [X] to leave them there, "));
                    }
                    else
                    {
                        string backToGoal = FormatBackToGoalOption();
                        sb.Append(FormatSetupSkipInstruction($"Click on the Defending GK to move before the moving sequence{(backToGoal.Length > 0 ? ", " : " ")}{backToGoal}or Press [X] to leave them there, "));
                    }
                    break;
                case MatchManager.GameState.FreeKickDefGK2:
                    if (selectedToken != null)
                    {
                        sb.Append(FormatSetupSkipInstruction($"Click on a Hex to move {selectedToken.name} to, {FormatBackToGoalOption()}or Press [X] to leave them there, "));
                    }
                    else
                    {
                        string backToGoal = FormatBackToGoalOption();
                        sb.Append(FormatSetupSkipInstruction($"Click on the Defending GK to move just before the Kick{(backToGoal.Length > 0 ? ", " : " ")}{backToGoal}or Press [X] to leave them there, "));
                    }
                    break;
                case MatchManager.GameState.FreeKickAtt1:
                case MatchManager.GameState.FreeKickAtt2:
                case MatchManager.GameState.FreeKickAtt3:
                    if (selectedToken != null)
                    {
                        sb.Append($"Click another Attacking Player to move, or Click on a Hex to move {selectedToken.name} to, or Press [X] to skip this sequence part. ");
                    }
                    else
                    {
                        sb.Append("Click on an Attacking Player to move or Press [X] to skip this sequence part. ");
                    }
                    break;
                case MatchManager.GameState.FreeKickDef1:
                case MatchManager.GameState.FreeKickDef2:
                case MatchManager.GameState.FreeKickDef3:
                    if (selectedToken != null)
                    {
                        sb.Append(FormatSetupSkipInstruction($"Click another Defending Player to move, or Click on a Hex to move {selectedToken.name} to, or Press [X] to skip this sequence part. "));
                    }
                    else
                    {
                        sb.Append(FormatSetupSkipInstruction("Click on a Defending Player to move or Press [X] to skip this sequence part. "));
                    }
                    break;
                case MatchManager.GameState.FreeKickAttMovement3:
                    if (isCornerKick)
                    {
                        sb.Append("Click an Attacking Player to move up to 3 Hexes for FREE, or Press [X] to skip. ");
                    }
                    else if (selectedToken != null)
                    {
                        sb.Append($"Click a highlighted Hex to move {selectedToken.name} up to 3 hexes, click another attacker to switch, or Press [X] to skip this movement, ");
                    }
                    else
                    {
                        sb.Append("Click an Attacking Player to move up to 3 hexes, or Press [X] to skip this movement, ");
                    }
                    break;
                case MatchManager.GameState.FreeKickDefMovement3:
                    if (isCornerKick)
                    {
                        sb.Append(FormatSetupSkipInstruction("Click a Defending Player to move up to 3 Hexes for FREE, or Press [X] to skip. "));
                    }
                    else if (selectedToken != null)
                    {
                        sb.Append(FormatSetupSkipInstruction($"Click a highlighted Hex to move {selectedToken.name} up to 3 hexes, click another defender to switch, or Press [X] to skip this movement, "));
                    }
                    else
                    {
                        sb.Append(FormatSetupSkipInstruction("Click a Defending Player to move up to 3 hexes, or Press [X] to skip this movement, "));
                    }
                    break;
            }
        }
        AppendSetPieceObligations(sb, activeMatchManager.currentState);
        if (isWaitingForFinalKickerSelection) sb.Append($"Select the set-piece taker from attackers on/touching the ball: {FormatTokenNames(potentialKickers)}, ");
        if (isWaitingForExecution)
        {
            bool previewInstructionAppended = AppendExecutionPreviewInstruction(sb);
            if (!previewInstructionAppended && isCornerKick)
            {
                sb.Append("Short Standard [P]ass (6 Hexes), [C]ross (High Pass) up to 15 Hexes away or in the box on an attacker, no more movements, ");
            }
            else if (!previewInstructionAppended)
            {
                bool shotIsAvailable = IsFreeKickShotAvailable();
                if (shotIsAvailable)
                {
                    sb.Append("Standard [P]ass, High Pass [C], [L]ong Ball or [S]hot, ");
                }
                else
                {
                    sb.Append("Standard [P]ass, High Pass [C] or [L]ong Ball, ");
                }
            }
        }


        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2; // Trim trailing comma
        return sb.ToString();
    }

    public bool? IsInstructionExpectingHomeTeam()
    {
        if (!isActivated || MatchManager.Instance == null)
        {
            return null;
        }

        bool attackingTeamIsHome = MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home;

        if (isWaitingForKickerSelection || isWaitingForFinalKickerSelection || isWaitingForExecution)
        {
            return attackingTeamIsHome;
        }

        if (isWaitingForSetupPhase)
        {
            switch (MatchManager.Instance.currentState)
            {
                case MatchManager.GameState.FreeKickDefGK1:
                case MatchManager.GameState.FreeKickDefGK2:
                case MatchManager.GameState.FreeKickDef1:
                case MatchManager.GameState.FreeKickDef2:
                case MatchManager.GameState.FreeKickDef3:
                case MatchManager.GameState.FreeKickDefMovement3:
                    return !attackingTeamIsHome;
                default:
                    return attackingTeamIsHome;
            }
        }

        return attackingTeamIsHome;
    }

}
