using UnityEngine;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using System.Text;

public partial class HighPassManager : MonoBehaviour
{
    [Header("Dependencies")]
    public Ball ball;
    public HexGrid hexGrid;
    public GroundBallManager groundBallManager;
    public GameInputManager gameInputManager;
    public MovementPhaseManager movementPhaseManager;
    public OutOfBoundsManager outOfBoundsManager;
    public HeaderManager headerManager;
    public FinalThirdManager finalThirdManager;
    public GoalKeeperManager goalKeeperManager;
    public LooseBallManager looseBallManager;
    public FreeKickManager freeKickManager;
    public HelperFunctions helperFunctions;
    [Header("Runtime")]
    public bool isAvailable = false;
    public bool isActivated = false;
    public bool isWaitingForConfirmation = false; // Prevents token selection during confirmation stage
    public bool isWaitingForAttackerSelection = false; // Flag to check for Distance roll
    public bool isWaitingForAttackerMove = false; // Flag to check for Distance roll
    public bool isWaitingForDefenderSelection = false; // Flag to check for Distance roll
    public bool isWaitingForDefenderMove = false; // Flag to check for Distance roll
    public bool isWaitingForAccuracyRoll = false; // Flag to check for accuracy roll
    public bool isWaitingForDirectionRoll = false; // Flag to check for Direction roll
    public bool isWaitingForDistanceRoll = false; // Flag to check for Distance roll
    public bool isAvailableTargetsReady = false;
    public bool isGoalkeeperKick = false;
    [Header("Basic Selections")]
    public PlayerToken lockedAttacker;  // The attacker who is locked on the target hex
    public HexCell currentTargetHex;
    public HexCell intendedTargetHex; // New variable to store the intended target hex
    public HexCell finalTargetHex; // Final targethex
    public PlayerToken selectedToken;  // To store the selected attacker or defender token
    public List<HexCell> gkReachableHexes = new List<HexCell>();
    public List<PlayerToken> eligibleAttackers = new List<PlayerToken>();
    public int directionIndex;
    [Header("Flags")]
    public bool didGKMoveInDefPhase = false;
    public bool gkRushedOut = false;
    public bool IsDirectGoalKick { get; private set; }
    public PlayerToken defGK = null;
    public bool isWaitingForDefGKChallengeDecision = false;
    private bool canDefGKRushWithoutMoving = false;
    public bool isCornerKick = false;
    [Header("Tuning")]
    [Min(0)]
    public int minPassDistance = 3;
    public bool useSlowerTargetPrecompute = false;
    private const int REGULAR_HIGH_PASS_MIN_DISTANCE = 3;
    private const int MAX_PASS_DISTANCE = 15;
    public const int AttackerMoveRange = 3;
    private const int ATTACKER_MOVE_RANGE = AttackerMoveRange;
    public const int DefenderMoveRange = 3;
    private const int ACCURACY_THRESHOLD = 8;

    internal static bool IsAccurate(int skill, int die, bool jackpot = false) =>
        GameplayScore.Total(skill, die, jackpot: jackpot) >= ACCURACY_THRESHOLD;

    // Goal-kick offers are evaluated before [K] activates the manager as well as
    // during aiming. Both maps must use the goalkeeper's extended range.
    private bool UsesGoalkeeperTargetRules => isGoalkeeperKick
        || (!isActivated && MatchManager.Instance?.currentState == MatchManager.GameState.GoalKick);

    public static float AccuracyProbabilityForDecisionPreview(int highPassAttribute)
    {
        float probability = 1f / 12f; // STAR always succeeds, independently of the attribute.
        for (int roll = 1; roll <= 6; roll++)
            if (roll + highPassAttribute >= ACCURACY_THRESHOLD)
                probability += roll == 6 ? 1f / 12f : 1f / 6f;
        return Mathf.Min(1f, probability);
    }
    // Spread over frames to keep a player's screen smooth. An unattended match calculates all targets at once.
    private const int TARGET_PRECOMPUTE_BATCH_SIZE = 16;
    private readonly List<HexCell> availableHighPassTargetHexes = new();
    private HexCell hoveredHighPassTargetHex;
    private Coroutine availableTargetPrecomputeRoutine;
    private int availableTargetPrecomputeVersion = 0;
    private float availableTargetPrecomputeStartedAt = 0f;
    private int availableTargetPrecomputeStartedFrame = 0;
    private bool pendingDifficultyOneTargetHighlightRefresh = false;
    private bool committedTargetMissed;
    private bool committedTargetHighlightCleared;
    private HexCell hoveredSetupMoveHex;
    private PlayerToken pendingSetPieceTakerForCommit = null;
    private PlayerToken activeHighPassKickerForTargetExclusion = null;
    private HexCell highPassKickHexForInterceptionSuppression = null;
    private string latestOffsideInstruction = string.Empty;

    public bool IsAvailableTargetEvaluationComplete =>
        isAvailableTargetsReady && availableTargetPrecomputeRoutine == null;

    public int AvailableTargetEvaluationVersion => availableTargetPrecomputeVersion;

    public IReadOnlyList<HexCell> GetEvaluatedDecisionTargets()
    {
        return IsAvailableTargetEvaluationComplete
            ? availableHighPassTargetHexes
            : System.Array.Empty<HexCell>();
    }

    private void OnEnable()
    {
        GameInputManager.OnClick += OnClickReceived;
        GameInputManager.OnKeyPress += OnKeyReceived;
        GameInputManager.OnHover += OnHoverReceived;
    }

    private void OnDisable()
    {
        GameInputManager.OnClick -= OnClickReceived;
        GameInputManager.OnKeyPress -= OnKeyReceived;
        GameInputManager.OnHover -= OnHoverReceived;
    }

    private void LateUpdate()
    {
        if (isWaitingForAccuracyRoll && !DuelResolutionPanelController.IsVisible)
            ShowAccuracyPanel();
        if (ShouldShowCommittedTargetOverlay())
        {
            // Reapply only the visual overlay. Adding the target back to the
            // highlighted interaction list could make it an unintended move.
            currentTargetHex.HighlightHex("passTargetCommitted");
        }
    }

    private bool ShouldShowCommittedTargetOverlay()
    {
        return currentTargetHex != null
            && !committedTargetHighlightCleared
            && isActivated
            && (isWaitingForAttackerSelection
                || isWaitingForAttackerMove
                || isWaitingForDefenderSelection
                || isWaitingForDefenderMove
                || isWaitingForAccuracyRoll
                || isWaitingForDefGKChallengeDecision
                || committedTargetMissed);
    }

    private void ClearHighlightsPreservingCommittedTarget()
    {
        hexGrid.ClearHighlightedHexes();
        if (ShouldShowCommittedTargetOverlay())
        {
            currentTargetHex.HighlightHex("passTargetCommitted");
        }
    }


    private void OnClickReceived(PlayerToken token, HexCell hex)
    {
        if (goalKeeperManager.isActivated) return;
        if (isActivated)
        {
            RecordHighPassClick(token, hex);
            if (isWaitingForConfirmation)
            {
                HandleHighPassProcess(hex, isGoalkeeperKick);
                return;
            }
            if (isWaitingForAttackerSelection)
            {
                if (!isWaitingForAttackerMove)
                {
                    if (token == null)
                    {
                        Debug.LogWarning($"No token was clicked.");
                        return;  // Skip if the clicked token is a defender
                    }
                    if (!token.isAttacker)
                    {
                        Debug.LogWarning($"{token.name} is not an attacker.");
                        return;  // Skip if the clicked token is a defender
                    }
                    if (lockedAttacker == null) // not on an attacker, someone close needs to be selected and moved.
                    {
                        if (!eligibleAttackers.Contains(token))
                        {
                            Debug.LogWarning($"Cannot select {token.name}, as they cannot reach the HP target.");
                            return;  // Skip if the clicked token is the locked attacker
                        }
                        else
                        {
                            selectedToken = token;
                            hexGrid.ClearHighlightedHexes();
                            StartCoroutine(MoveSelectedAttackerToHex(currentTargetHex));
                            return;
                        }
                    }
                    else // on an attacker, the lockedAttacker is not null
                    {
                        if (token == lockedAttacker)
                        {
                            Debug.LogWarning($"Cannot move the locked attacker {token.name}.");
                            return;  // Skip if the clicked token is the locked attacker
                        }   
                        if (selectedToken == null || selectedToken != token) // No previous selection of attacker
                        {
                            // First attacker click or switching attacker
                            Debug.Log($"Attacker {token.name} selected.");
                            selectedToken = token;
                            hexGrid.ClearHighlightedHexes();
                            HighlightHighPassSetupDestinations(ATTACKER_MOVE_RANGE);
                            isWaitingForAttackerMove = true;
                        }
                        else if (selectedToken == token)
                        {
                            Debug.Log($"Attacker {token.name} already selected. Please click on a Higlighted Hex to move them there!");
                        }
                    }
                }
                else // if (isWaitingForAttackerMove)
                {
                    if (token == null && IsValidAttackerHighPassMoveHex(hex))
                    {
                        Debug.Log($"Valid Hex to move the Attacker.");
                        StartCoroutine(MoveSelectedAttackerToHex(hex));
                        return;
                    }
                    if (MatchManager.Instance != null && MatchManager.Instance.difficulty_level == 3)
                    {
                        Debug.LogWarning($"Click a reachable hex to move {selectedToken?.name ?? "the selected attacker"}, or press [X] to forfeit Attacker HP movement.");
                        return;
                    }
                    if (
                        token == null // empty hex Clicked
                        || !token.isAttacker // Hex of a non attacker was clicked
                    )
                    {
                        // Rejection case — either nothing was clicked, or it was a defender or invalid hex
                        Debug.LogWarning("Invalid token or Not an attacker clicked. Please click on an attacker.");
                        hexGrid.ClearHighlightedHexes();
                        selectedToken = null;
                        isWaitingForAttackerMove = false;  // Stop waiting for attacker move
                        return;
                    }
                    if (token != null && lockedAttacker != null && token == lockedAttacker)
                    {
                        Debug.LogWarning("You cannot click the Locked Attacker, resetting selection");
                        hexGrid.ClearHighlightedHexes();
                        selectedToken = null;
                        isWaitingForAttackerMove = false;  // Stop waiting for attacker move
                        return;
                    }
                    if (selectedToken == null || selectedToken != token) // No previous selection of attacker
                    {
                        // First attacker click or switching attacker
                        Debug.Log($"Attacker {token.name} selected.");
                        selectedToken = token;
                        hexGrid.ClearHighlightedHexes();
                        HighlightHighPassSetupDestinations(ATTACKER_MOVE_RANGE);
                        isWaitingForAttackerMove = true;
                    }
                    else if (selectedToken == token)
                    {
                        Debug.Log($"Attacker {token.name} already selected. Please click on a Higlighted Hex to move them there!");
                    }
                }
            }
            else if (isWaitingForDefenderSelection)
            {
                if (isWaitingForDefenderMove && IsValidDefenderHighPassMoveHex(hex))
                {
                    Debug.Log($"Valid Hex to move the Defender.");
                    StartCoroutine(MoveSelectedDefenderToHex(hex));
                    return;
                }
                if (isWaitingForDefenderMove && MatchManager.Instance != null && MatchManager.Instance.difficulty_level == 3)
                {
                    Debug.LogWarning($"Click a reachable hex to move {selectedToken?.name ?? "the selected defender"}, or press [X] to forfeit Defender HP movement.");
                    return;
                }
                if (
                    token == null // empty hex Clicked
                    || token.isAttacker // Hex of a non attacker was clicked
                )
                {
                    // Rejection case — either nothing was clicked, or it was a defender or invalid hex
                    Debug.LogWarning("Invalid token or Not a Defender clicked. Please click on a Defender.");
                    hexGrid.ClearHighlightedHexes();
                    selectedToken = null;
                    isWaitingForDefenderMove = false;  // Stop waiting for attacker move
                    return;
                }
                // Clicked on an attacker token
                if (selectedToken == null || selectedToken != token) // No previous selection of attacker
                {
                    // First attacker click or switching attacker
                    Debug.Log($"Defender {token.name} selected.");
                    selectedToken = token;
                    hexGrid.ClearHighlightedHexes();
                    HighlightHighPassSetupDestinations(DefenderMoveRange);
                    isWaitingForDefenderMove = true;
                }
                else if (selectedToken == token)
                {
                    Debug.Log($"Defender {token.name} already selected. Please click on a Higlighted Hex to move them there!");
                }
            }
            else if (isWaitingForDefGKChallengeDecision)
            {
                if (hex != null && gkReachableHexes.Contains(hex))
                {
                    hexGrid.ClearHighlightedHexes();
                    _ = MoveGKForHP(hex);
                }
                else
                {
                    Debug.LogWarning($"Cannot move GK there");
                }
            }
        }
    }

    private void RecordHighPassClick(PlayerToken token, HexCell hex)
    {
        GameplayActionPreview preview = null;
        Dictionary<string, string> details = BuildHighPassClickDetails(token, hex, out string action, out string outcome, out preview);
        GameInputManager.ConsumeCurrentClick(
            nameof(HighPassManager),
            action,
            outcome,
            details,
            preview,
            IsInstructionExpectingHomeTeam());
    }

    private Dictionary<string, string> BuildHighPassClickDetails(
        PlayerToken token,
        HexCell hex,
        out string action,
        out string outcome,
        out GameplayActionPreview preview)
    {
        action = GetHighPassClickAction();
        outcome = "consumed";
        preview = null;

        Dictionary<string, string> details = new Dictionary<string, string>
        {
            ["selectedAction"] = isGoalkeeperKick ? "goalkeeper_kick" : "high_pass",
            ["phase"] = GetHighPassClickPhase(),
            ["difficulty"] = MatchManager.Instance != null ? MatchManager.Instance.difficulty_level.ToString() : string.Empty,
            ["isGoalkeeperKick"] = FormatBool(isGoalkeeperKick),
            ["isCornerKick"] = FormatBool(isCornerKick),
            ["clickedTokenKey"] = MatchManager.GetStableTokenKey(token) ?? string.Empty,
            ["clickedHex"] = FormatHex(hex),
            ["selectedTokenKey"] = MatchManager.GetStableTokenKey(selectedToken) ?? string.Empty,
            ["lockedAttackerTokenKey"] = MatchManager.GetStableTokenKey(lockedAttacker) ?? string.Empty,
            ["currentTargetHexBeforeClick"] = FormatHex(currentTargetHex)
        };

        if (isWaitingForConfirmation)
        {
            int difficulty = MatchManager.Instance != null ? MatchManager.Instance.difficulty_level : 0;
            bool isValid = IsHighPassTargetAvailableForPreview(hex);
            bool willConfirm = isValid && WillHighPassTargetClickConfirm(hex, difficulty);
            HexCell currentTargetAfterClick = PredictCurrentTargetHexAfterClick(hex, isValid);
            string failureReason = isValid ? "None" : ResolveHighPassTargetFailureReason(hex, isGoalkeeperKick);
            preview = BuildHighPassTargetPreview(hex, isValid, failureReason, willConfirm);

            details["isValid"] = FormatBool(isValid);
            details["failureReason"] = failureReason;
            details["willCommit"] = FormatBool(willConfirm);
            details["targetHex"] = FormatHex(hex);
            details["currentTargetHexAfterClick"] = FormatHex(currentTargetAfterClick);
            details["clickedMatchesCurrentTargetBefore"] = FormatBool(currentTargetHex != null && hex == currentTargetHex);
            details["targetSelectionTransition"] = ResolveTargetSelectionTransition(
                currentTargetHex,
                currentTargetAfterClick,
                hex,
                isValid,
                willConfirm);
            details["targetTokenKey"] = preview.targetTokenKey ?? string.Empty;
            details["imposedMinDistance"] = (UsesGoalkeeperTargetRules ? minPassDistance : REGULAR_HIGH_PASS_MIN_DISTANCE).ToString();
            details["imposedMaxDistance"] = UsesGoalkeeperTargetRules ? "none" : MAX_PASS_DISTANCE.ToString();
            details["targetHexStepDistance"] = preview.targetHexStepDistance.ToString();
            outcome = isValid
                ? willConfirm ? "target_confirmed" : "target_selected"
                : "invalid_target";
        }

        return details;
    }

    private string GetHighPassClickAction()
    {
        if (isWaitingForConfirmation)
        {
            return "high_pass_target_selection";
        }

        if (isWaitingForAttackerSelection)
        {
            return isWaitingForAttackerMove
                ? "high_pass_attacker_move"
                : "high_pass_attacker_selection";
        }

        if (isWaitingForDefenderSelection)
        {
            return isWaitingForDefenderMove
                ? "high_pass_defender_move"
                : "high_pass_defender_selection";
        }

        if (isWaitingForDefGKChallengeDecision)
        {
            return "high_pass_goalkeeper_rush_selection";
        }

        return "high_pass_click";
    }

    private string GetHighPassClickPhase()
    {
        if (isWaitingForConfirmation)
        {
            return "target_selection";
        }

        if (isWaitingForAttackerSelection)
        {
            return isWaitingForAttackerMove
                ? "attacker_move"
                : "attacker_selection";
        }

        if (isWaitingForDefenderSelection)
        {
            return isWaitingForDefenderMove
                ? "defender_move"
                : "defender_selection";
        }

        if (isWaitingForDefGKChallengeDecision)
        {
            return "goalkeeper_rush";
        }

        return "unknown";
    }

    private void OnHoverReceived(PlayerToken token, HexCell hex)
    {
        bool keeperRush = isWaitingForDefGKChallengeDecision && !onlineKeeperMoving;
        bool setupMove = MatchManager.Instance?.difficulty_level >= 2 && selectedToken != null
            && (isWaitingForAttackerMove || isWaitingForDefenderMove);
        if ((keeperRush || setupMove) && !movementPhaseManager.isPlayerMoving)
        {
            string baseHighlight = keeperRush ? "ballPath" : "PaceAvailable";
            var next = hex != null && hexGrid.highlightedHexes.Contains(hex)
                && (hex == hoveredSetupMoveHex || hex.HighlightReason == baseHighlight) ? hex : null;
            if (next == hoveredSetupMoveHex) return;
            if (hoveredSetupMoveHex != null && hoveredSetupMoveHex.HighlightReason == "MovementDestinationHover")
                hoveredSetupMoveHex.HighlightHex(baseHighlight);
            hoveredSetupMoveHex = next;
            hoveredSetupMoveHex?.HighlightHex("MovementDestinationHover");
            return;
        }

        hoveredSetupMoveHex = null;
        if (!ShouldShowDifficultyOneTargetHighlights() || !isAvailableTargetsReady)
        {
            hoveredHighPassTargetHex = null;
            return;
        }

        HexCell nextHoveredHex = availableHighPassTargetHexes.Contains(hex) ? hex : null;
        if (hoveredHighPassTargetHex == nextHoveredHex)
        {
            return;
        }

        hoveredHighPassTargetHex = nextHoveredHex;
        RefreshDifficultyOneHighPassTargetHighlights();
    }

    private void OnKeyReceived(KeyPressData keyData)
    {
        if (MatchManager.Instance?.TryDispatchTimedRoll(this, keyData, OnKeyReceived) == true) return;
        if (keyData.isConsumed) return;
        if (isAvailable
            && !isActivated
            && !freeKickManager.isWaitingForExecution
            && MatchManager.Instance.currentState != MatchManager.GameState.GoalKick
            && keyData.key == KeyCode.C)
        {
            MatchManager.Instance.TriggerHighPass();
            keyData.Consume(nameof(HighPassManager));
            return;
        }
        if (isActivated)
        {
            bool hasRollOverride = RollInputOverride.TryParse(keyData, out RollInputOverride rollOverride);
            if (isWaitingForAttackerSelection && lockedAttacker != null && keyData.key == KeyCode.X)
            {
                ForfeitAttackerHighPassMove();
                keyData.Consume(nameof(HighPassManager));
                return;
            }
            else if (isWaitingForDefenderSelection && keyData.key == KeyCode.X)
            {
                ForfeitDefenderHighPassMove();
                keyData.Consume(nameof(HighPassManager));
                return;
            }
            else if (isWaitingForAccuracyRoll && (keyData.key == KeyCode.R || hasRollOverride))
            {
                PerformAccuracyRoll(hasRollOverride ? rollOverride : null); // Handle accuracy roll
                keyData.Consume(nameof(HighPassManager));
                return;
            }
            else if (isWaitingForDirectionRoll && (keyData.key == KeyCode.R || hasRollOverride))
            {
                PerformDirectionRoll(hasRollOverride ? rollOverride : null); // Handle direction roll
                keyData.Consume(nameof(HighPassManager));
                return;
            }
            else if (isWaitingForDistanceRoll && (keyData.key == KeyCode.R || hasRollOverride))
            {
                PerformDistanceRoll(hasRollOverride ? rollOverride : null); // Handle distance roll
                keyData.Consume(nameof(HighPassManager));
                return;
            }
            else if (isWaitingForDefGKChallengeDecision && keyData.key == KeyCode.X)
            {
                hexGrid.ClearHighlightedHexes();
                Debug.Log($"GK chooses to not rush out for the High Pass, moving on!");
                isWaitingForDefGKChallengeDecision = false;
                keyData.Consume(nameof(HighPassManager));
                return;
            }
            else if (isWaitingForDefGKChallengeDecision && keyData.key == KeyCode.G)
            {
                if (canDefGKRushWithoutMoving)
                {
                    ConfirmGKHighPassRushWithoutMove();
                    keyData.Consume(nameof(HighPassManager));
                }
                else
                {
                    Debug.LogWarning($"{defGK?.name ?? "Defending GK"} cannot rush without moving because their current hex cannot challenge this header.");
                }
                return;
            }
        }
    }

    public void ActivateHighPass()
    {
        onlineResolutionVersion++;
        onlineTargetFingerprint=null;
        gkRushedOut = false;
        IsDirectGoalKick = false;
        CaptureHighPassKickContextForInterceptionSuppression();
        isActivated = true;
        isAvailable = false;  // Make it non available to avoid restarting this action again.
        isWaitingForConfirmation = true;
        isGoalkeeperKick = false;
        if (MatchManager.Instance.difficulty_level == 3)
        {
            // TODO: Before offering [C], preflight that at least one valid High Pass target exists after a successful tackle or safe Movement Phase.
            CommitToThisAction();
            Debug.Log("High Pass committed on [C]. Select a valid target to continue.");
        }
        else if (MatchManager.Instance.difficulty_level < 3)
        {
            HighlightAllValidHighPassTargets();
        }
        Debug.Log("HighPassManager activated. Waiting for target selection...");
    }

    public void ActivateGoalkeeperKick(bool commitImmediately = false)
    {
        onlineResolutionVersion++;
        onlineTargetFingerprint=null;
        gkRushedOut = false;
        IsDirectGoalKick = MatchManager.Instance.currentState == MatchManager.GameState.GoalKick;
        CaptureHighPassKickContextForInterceptionSuppression();
        ball.SelectBall();
        isActivated = true;
        isAvailable = false;
        isWaitingForConfirmation = true;
        isGoalkeeperKick = true;
        ResetAvailableTargetPrecompute();
        if (commitImmediately || MatchManager.Instance.difficulty_level == 3)
        {
            MatchManager.Instance.CommitToAction(MatchManager.MatchActionKind.HighPass);
        }
        if (MatchManager.Instance.difficulty_level < 3)
        {
            HighlightAllValidHighPassTargets();
        }
        Debug.Log("Goalkeeper Kick activated. Waiting for target selection...");
    }

    public void BeginAvailableTargetPrecompute()
    {
        if (!CanPrecomputeAvailableTargets())
        {
            ResetAvailableTargetPrecompute();
            return;
        }

        if (isAvailableTargetsReady || availableTargetPrecomputeRoutine != null)
        {
            return;
        }

        int version = ++availableTargetPrecomputeVersion;
        availableTargetPrecomputeStartedAt = Time.realtimeSinceStartup;
        availableTargetPrecomputeStartedFrame = Time.frameCount;
        Debug.Log($"HP target precompute started. version={version}, frame={availableTargetPrecomputeStartedFrame}, ballHex={FormatHex(ball.GetCurrentHex())}, candidateCount={hexGrid.cells?.Length ?? 0}");
        availableTargetPrecomputeRoutine = StartCoroutine(useSlowerTargetPrecompute
            ? PrecomputeAvailableHighPassTargets_slower_attempt(version)
            : PrecomputeAvailableHighPassTargets(version));
        // An unattended match finishes before the routine is stored.
        if (isAvailableTargetsReady) availableTargetPrecomputeRoutine = null;
    }

    public void ResetAvailableTargetPrecompute()
    {
        availableTargetPrecomputeVersion++;
        if (availableTargetPrecomputeRoutine != null)
        {
            LogAvailableTargetPrecomputeEnded("cancelled", availableTargetPrecomputeVersion - 1, availableHighPassTargetHexes.Count, 0);
            StopCoroutine(availableTargetPrecomputeRoutine);
            availableTargetPrecomputeRoutine = null;
        }

        isAvailableTargetsReady = false;
        availableHighPassTargetHexes.Clear();
        hoveredHighPassTargetHex = null;
        latestOffsideInstruction = string.Empty;
        pendingDifficultyOneTargetHighlightRefresh = false;
    }

    private IEnumerator PrecomputeAvailableHighPassTargets_slower_attempt(int version)
    {
        isAvailableTargetsReady = false;
        availableHighPassTargetHexes.Clear();
        hoveredHighPassTargetHex = null;

        int processed = 0;
        foreach (HexCell hex in hexGrid.cells)
        {
            if (version != availableTargetPrecomputeVersion)
            {
                LogAvailableTargetPrecomputeEnded("superseded_slower_attempt", version, availableHighPassTargetHexes.Count, processed);
                availableTargetPrecomputeRoutine = null;
                yield break;
            }

            if (hex != null && !hex.isOutOfBounds && IsHighPassTargetAvailableForPreview(hex))
            {
                availableHighPassTargetHexes.Add(hex);
            }

            processed++;
            if (processed % TARGET_PRECOMPUTE_BATCH_SIZE == 0 && !GameClock.IsStepped)
            {
                yield return null;
            }
        }

        if (version == availableTargetPrecomputeVersion)
        {
            isAvailableTargetsReady = true;
            LogAvailableTargetPrecomputeEnded("completed_slower_attempt", version, availableHighPassTargetHexes.Count, processed);
            if (pendingDifficultyOneTargetHighlightRefresh || ShouldShowDifficultyOneTargetHighlights())
            {
                pendingDifficultyOneTargetHighlightRefresh = false;
                RefreshDifficultyOneHighPassTargetHighlights();
                Debug.Log($"Successfully highlighted {availableHighPassTargetHexes.Count} precomputed valid hexes for High Pass.");
            }
        }

        availableTargetPrecomputeRoutine = null;
    }

    private IEnumerator PrecomputeAvailableHighPassTargets(int version)
    {
        isAvailableTargetsReady = false;
        availableHighPassTargetHexes.Clear();
        hoveredHighPassTargetHex = null;

        HexCell ballHex = ball != null ? ball.GetCurrentHex() : null;
        if (ballHex == null)
        {
            LogAvailableTargetPrecomputeEnded("completed_fast_no_ball", version, 0, 0);
            availableTargetPrecomputeRoutine = null;
            isAvailableTargetsReady = true;
            yield break;
        }

        Dictionary<HexCell, List<PlayerToken>> reachableAttackersByHex = BuildReachableHighPassAttackersByHex();
        HashSet<HexCell> adjacentDefenderBlockers = BuildAdjacentDefenderBlockers(ballHex);
        List<HexCell> candidates = reachableAttackersByHex.Keys.ToList();

        int processed = 0;
        foreach (HexCell hex in candidates)
        {
            if (version != availableTargetPrecomputeVersion)
            {
                LogAvailableTargetPrecomputeEnded("superseded_fast", version, availableHighPassTargetHexes.Count, processed);
                availableTargetPrecomputeRoutine = null;
                yield break;
            }

            if (IsHighPassTargetAvailableForPrecompute(hex, ballHex, reachableAttackersByHex, adjacentDefenderBlockers))
            {
                availableHighPassTargetHexes.Add(hex);
            }

            processed++;
            if (processed % TARGET_PRECOMPUTE_BATCH_SIZE == 0 && !GameClock.IsStepped)
            {
                yield return null;
            }
        }

        if (version == availableTargetPrecomputeVersion)
        {
            isAvailableTargetsReady = true;
            LogAvailableTargetPrecomputeEnded("completed_fast", version, availableHighPassTargetHexes.Count, processed);
            if (pendingDifficultyOneTargetHighlightRefresh || ShouldShowDifficultyOneTargetHighlights())
            {
                pendingDifficultyOneTargetHighlightRefresh = false;
                RefreshDifficultyOneHighPassTargetHighlights();
                Debug.Log($"Successfully highlighted {availableHighPassTargetHexes.Count} precomputed valid hexes for High Pass.");
            }
        }

        availableTargetPrecomputeRoutine = null;
    }

    private Dictionary<HexCell, List<PlayerToken>> BuildReachableHighPassAttackersByHex()
    {
        Dictionary<HexCell, List<PlayerToken>> reachableAttackersByHex = new();
        if (hexGrid == null)
        {
            return reachableAttackersByHex;
        }

        foreach (HexCell attackerHex in hexGrid.GetAttackerHexes())
        {
            PlayerToken attackerToken = attackerHex != null ? attackerHex.GetOccupyingToken() : null;
            if (attackerToken == null
                || IsSetPieceTakerExcludedFromHighPassTarget(attackerToken)
                || (MatchManager.Instance != null && !MatchManager.Instance.CanTokenCollectHangingPass(attackerToken)))
            {
                continue;
            }

            AddReachableHighPassHex(reachableAttackersByHex, attackerHex, attackerToken);
            List<HexCell> reachableHexes = HexGridUtils.GetReachableHexes(hexGrid, attackerHex, ATTACKER_MOVE_RANGE).Item1;
            foreach (HexCell reachableHex in reachableHexes)
            {
                AddReachableHighPassHex(reachableAttackersByHex, reachableHex, attackerToken);
            }
        }

        return reachableAttackersByHex;
    }

    private static void AddReachableHighPassHex(Dictionary<HexCell, List<PlayerToken>> reachableAttackersByHex, HexCell hex, PlayerToken attackerToken)
    {
        if (hex == null || hex.isOutOfBounds || attackerToken == null)
        {
            return;
        }

        if (!reachableAttackersByHex.TryGetValue(hex, out List<PlayerToken> attackers))
        {
            attackers = new List<PlayerToken>();
            reachableAttackersByHex[hex] = attackers;
        }

        if (!attackers.Contains(attackerToken))
        {
            attackers.Add(attackerToken);
        }
    }

    private HashSet<HexCell> BuildAdjacentDefenderBlockers(HexCell ballHex)
    {
        HashSet<HexCell> adjacentDefenderBlockers = new();
        if (ballHex == null || hexGrid == null)
        {
            return adjacentDefenderBlockers;
        }

        foreach (HexCell neighbor in ballHex.GetNeighbors(hexGrid))
        {
            if (neighbor != null && neighbor.isDefenseOccupied)
            {
                adjacentDefenderBlockers.Add(neighbor);
            }
        }

        return adjacentDefenderBlockers;
    }

    private bool IsHighPassTargetAvailableForPrecompute(
        HexCell targetHex,
        HexCell ballHex,
        Dictionary<HexCell, List<PlayerToken>> reachableAttackersByHex,
        HashSet<HexCell> adjacentDefenderBlockers)
    {
        if (ballHex == null || targetHex == null || targetHex.isOutOfBounds || targetHex.isDefenseOccupied)
        {
            return false;
        }

        int distance = HexGridUtils.GetHexStepDistance(ballHex, targetHex);
        if (UsesGoalkeeperTargetRules
            ? distance < minPassDistance || ballHex.isInFinalThird * targetHex.isInFinalThird == -1
            : distance > MAX_PASS_DISTANCE || distance < REGULAR_HIGH_PASS_MIN_DISTANCE)
        {
            return false;
        }

        if (IsHighPassPathBlockedByAdjacentDefender(ballHex, targetHex, adjacentDefenderBlockers))
        {
            return false;
        }

        if (!reachableAttackersByHex.TryGetValue(targetHex, out List<PlayerToken> attackersWithinRange)
            || attackersWithinRange.Count == 0)
        {
            return false;
        }

        if (!targetHex.isAttackOccupied)
        {
            return true;
        }

        PlayerToken targetToken = targetHex.GetOccupyingToken();
        return targetToken != null
            && attackersWithinRange.Contains(targetToken)
            && !IsDifficultyOneOffsideToken(targetToken)
            && (MatchManager.Instance == null || MatchManager.Instance.CanTokenCollectHangingPass(targetToken))
            && !IsSetPieceTakerExcludedFromHighPassTarget(targetToken);
    }

    private bool IsHighPassPathBlockedByAdjacentDefender(HexCell ballHex, HexCell targetHex, HashSet<HexCell> adjacentDefenderBlockers)
    {
        if (adjacentDefenderBlockers == null || adjacentDefenderBlockers.Count == 0)
        {
            return false;
        }

        // Asks only about these defenders instead of listing the whole path.
        return !GroundPassCommon.IsLegalTarget(ballHex, targetHex, ball.PhysicalRadius, 0, adjacentDefenderBlockers, ignoreMaxDistance: true);
    }

    private void LogAvailableTargetPrecomputeEnded(string outcome, int version, int validTargets, int processedCandidates)
    {
        float elapsedMs = Mathf.Max(0f, (Time.realtimeSinceStartup - availableTargetPrecomputeStartedAt) * 1000f);
        int elapsedFrames = Mathf.Max(0, Time.frameCount - availableTargetPrecomputeStartedFrame);
        Debug.Log($"HP target precompute {outcome}. version={version}, elapsedMs={elapsedMs:F1}, elapsedFrames={elapsedFrames}, processed={processedCandidates}, validTargets={validTargets}");
    }

    private void PrecomputeAvailableHighPassTargetsNow(bool refreshHighlights)
    {
        if (!CanPrecomputeAvailableTargets())
        {
            ResetAvailableTargetPrecompute();
            return;
        }

        if (availableTargetPrecomputeRoutine != null)
        {
            StopCoroutine(availableTargetPrecomputeRoutine);
            availableTargetPrecomputeRoutine = null;
        }

        availableTargetPrecomputeVersion++;
        isAvailableTargetsReady = false;
        availableHighPassTargetHexes.Clear();
        hoveredHighPassTargetHex = null;

        foreach (HexCell hex in hexGrid.cells)
        {
            if (hex != null && !hex.isOutOfBounds && IsHighPassTargetAvailableForPreview(hex))
            {
                availableHighPassTargetHexes.Add(hex);
            }
        }

        isAvailableTargetsReady = true;

        if (refreshHighlights && ShouldShowDifficultyOneTargetHighlights())
        {
            pendingDifficultyOneTargetHighlightRefresh = false;
            RefreshDifficultyOneHighPassTargetHighlights();
            Debug.Log($"Successfully highlighted {availableHighPassTargetHexes.Count} immediately computed valid hexes for High Pass.");
        }
    }

    private bool EnsureAvailableTargetPrecomputeReady()
    {
        if (isAvailableTargetsReady)
        {
            return true;
        }

        pendingDifficultyOneTargetHighlightRefresh = ShouldShowDifficultyOneTargetHighlights();

        if (availableTargetPrecomputeRoutine == null && CanPrecomputeAvailableTargets())
        {
            int version = ++availableTargetPrecomputeVersion;
            availableTargetPrecomputeRoutine = StartCoroutine(PrecomputeAvailableHighPassTargets(version));
            // An unattended match finishes before the routine is stored.
            if (isAvailableTargetsReady) availableTargetPrecomputeRoutine = null;
        }

        return false;
    }

    private bool CanPrecomputeAvailableTargets()
    {
        return MatchManager.Instance != null
            && MatchManager.Instance.difficulty_level < 3
            && (isAvailable || (isActivated && isWaitingForConfirmation))
            && ball != null
            && hexGrid != null;
    }

    private void CommitToThisAction()
    {
        if (pendingSetPieceTakerForCommit != null)
        {
            MatchManager.Instance.MarkSetPieceTakerForNextTouchExclusion(pendingSetPieceTakerForCommit);
            pendingSetPieceTakerForCommit = null;
        }

        MatchManager.Instance.currentState = MatchManager.GameState.HighPass;  // Update game state
        MatchManager.Instance.CommitToAction(MatchManager.MatchActionKind.HighPass);
    }

    public void HandleHighPassProcess(HexCell clickedHex, bool isGK = false)
    {
        bool effectiveIsGK = isGK || isGoalkeeperKick;
        if (clickedHex != null)
        { 
            Debug.Log($"Clicked hex: {clickedHex.coordinates}");
            HexCell ballHex = ball.GetCurrentHex();
            if (ballHex == null)
            {
                Debug.LogError("Ball's current hex is null! Ensure the ball has been placed on the grid.");
                return;
            }
            else
            {
                // Now handle the pass based on difficulty
                HandleHighPassBasedOnDifficulty(clickedHex, effectiveIsGK);
            }   
        }
    }

    private void HandleHighPassBasedOnDifficulty(HexCell clickedHex, bool isGK = false)
    {
        bool effectiveIsGK = isGK || isGoalkeeperKick;
        int difficulty = MatchManager.Instance.difficulty_level;  // Get current difficulty
        // Centralized target validation
        bool isValid = ValidateHighPassTarget(clickedHex, effectiveIsGK);
        // If the clicked hex is not valid, reset everything and reject the click
        if (!isValid)
        {
            // Debug.LogWarning("High Pass target is invalid.");
            // Reset the previous target and clicked hex
            currentTargetHex = null;
            // Clear the selected token and highlights
            selectedToken = null;
            lockedAttacker = null;  // Make sure no attacker is locked
            hoveredHighPassTargetHex = null;
            if (ShouldShowDifficultyOneTargetHighlights())
            {
                HighlightAllValidHighPassTargets();
            }
            else
            {
                hexGrid.ClearHighlightedHexes();
            }
            return;  // Reject invalid targets
        }
        string offsideWarning = GetHighPassOffsideWarning(clickedHex);
        // Difficulty-based handling
        if (difficulty == 3) // Hard Mode: Immediate action
        {
            Debug.Log(effectiveIsGK
                ? "Goalkeeper Kick target confirmed."
                : "High Pass target confirmed. Difficulty 3 was already committed on [C].");
            ConfirmHighPassTargetSelection(clickedHex, effectiveIsGK);
        }
        else if (difficulty == 2 || difficulty == 1)  // Medium/Easy Mode: Require confirmation with a second click
        {
            if (clickedHex == currentTargetHex)
            {
                Debug.Log("High Pass confirmed by second click.");
                ConfirmHighPassTargetSelection(clickedHex, true);
            }
            else
            {
                currentTargetHex = clickedHex;
                selectedToken = null;
                lockedAttacker = null;
                latestOffsideInstruction = string.IsNullOrWhiteSpace(offsideWarning)
                    ? string.Empty
                    : $"{offsideWarning} Click the orange hex again to confirm target.";
                hexGrid.ClearHighlightedHexes();

                if (isCornerKick)
                {
                    HighlightAllValidHighPassTargets();
                }
                else
                {
                    if (effectiveIsGK)
                    {
                        HighlightAllValidHighPassTargets();
                    }
                    else if (difficulty < 3)
                    {
                        HighlightAllValidHighPassTargets();
                        if (difficulty == 1)
                        {
                            eligibleAttackers = GetAttackersWithinRangeOfHex(currentTargetHex, ATTACKER_MOVE_RANGE);
                        }
                    }
                }

                HighlightCommittedHighPassTarget();
                Debug.Log("First click registered. Click again to confirm the High Pass.");
            }
        }
    }

    private HexCell PredictCurrentTargetHexAfterClick(HexCell targetHex, bool isValid)
    {
        return isValid ? targetHex : null;
    }

    private bool WillHighPassTargetClickConfirm(HexCell targetHex, int difficulty)
    {
        if (targetHex == null)
        {
            return false;
        }

        return difficulty == 3 || (currentTargetHex != null && targetHex == currentTargetHex);
    }

    private string ResolveTargetSelectionTransition(
        HexCell currentTargetBeforeClick,
        HexCell currentTargetAfterClick,
        HexCell clickedTargetHex,
        bool isValid,
        bool willConfirm)
    {
        if (!isValid)
        {
            return currentTargetBeforeClick != null
                ? "selected_to_cleared"
                : "invalid_no_selection";
        }

        if (willConfirm)
        {
            return currentTargetBeforeClick == clickedTargetHex
                ? "selected_to_confirmed"
                : "valid_target_confirmed";
        }

        if (currentTargetBeforeClick == null && currentTargetAfterClick != null)
        {
            return "none_to_selected";
        }

        if (currentTargetBeforeClick != null && currentTargetBeforeClick != currentTargetAfterClick)
        {
            return "selected_to_switched";
        }

        return "selected_to_selected";
    }

    private GameplayActionPreview BuildHighPassTargetPreview(
        HexCell targetHex,
        bool isValid,
        string failureReason,
        bool willConfirm)
    {
        PlayerToken targetToken = targetHex != null ? targetHex.GetOccupyingToken() : null;
        HexCell ballHex = ball != null ? ball.GetCurrentHex() : null;
        int targetDistance = ballHex != null && targetHex != null
            ? HexGridUtils.GetHexStepDistance(ballHex, targetHex)
            : 0;
        int pathHexCount = 0;
        if (isValid && ballHex != null && targetHex != null && groundBallManager != null)
        {
            pathHexCount = groundBallManager.CalculateThickPath(ballHex, targetHex, ball.PhysicalRadius)?.Count ?? 0;
        }

        return new GameplayActionPreview
        {
            action = isGoalkeeperKick ? "goalkeeper_kick" : "high_pass",
            phase = "target_selection",
            isValid = isValid,
            failureReason = failureReason,
            willCommit = willConfirm,
            targetHex = RoomHexCoordinates.FromHex(targetHex),
            targetTokenKey = MatchManager.GetStableTokenKey(targetToken),
            imposedMaxDistance = UsesGoalkeeperTargetRules ? 0 : MAX_PASS_DISTANCE, // No numeric cap for goalkeeper kicks.
            targetHexStepDistance = targetDistance,
            pathHexCount = pathHexCount
        };
    }

    private string ResolveHighPassTargetFailureReason(HexCell targetHex, bool isGK)
    {
        HexCell ballHex = ball != null ? ball.GetCurrentHex() : null;
        if (ballHex == null || targetHex == null)
        {
            return "NullBallOrTarget";
        }

        if (targetHex.isOutOfBounds)
        {
            return "OutOfBounds";
        }

        if (targetHex.isDefenseOccupied)
        {
            return "TargetOccupiedByDefender";
        }

        int distance = HexGridUtils.GetHexStepDistance(ballHex, targetHex);
        if (isGK)
        {
            if (distance < minPassDistance)
            {
                return "TooClose";
            }

            if (ballHex.isInFinalThird * targetHex.isInFinalThird == -1)
            {
                return "GoalkeeperKickOppositeFinalThird";
            }
        }
        else if (isCornerKick)
        {
            if (!targetHex.isAttackOccupied)
            {
                return "CornerKickTargetNotAttacker";
            }

            if (ballHex.isInFinalThird * targetHex.isInPenaltyBox != 1
                && distance > MAX_PASS_DISTANCE)
            {
                return "CornerKickOutOfRangeOrNotInBox";
            }
        }
        else
        {
            if (distance > MAX_PASS_DISTANCE)
            {
                return "OutOfRange";
            }

            if (distance < REGULAR_HIGH_PASS_MIN_DISTANCE)
            {
                return "TooClose";
            }
        }

        List<HexCell> pathHexes = groundBallManager != null
            ? groundBallManager.CalculateThickPath(ballHex, targetHex, ball.PhysicalRadius)
            : null;
        if (pathHexes != null)
        {
            foreach (HexCell hex in pathHexes)
            {
                if (hex != null && hex.isDefenseOccupied && ballHex.GetNeighbors(hexGrid).Contains(hex))
                {
                    return "BlockedByAdjacentDefender";
                }
            }
        }

        if (targetHex.isAttackOccupied)
        {
            PlayerToken targetToken = targetHex.GetOccupyingToken();
            if (targetToken != null
                && MatchManager.Instance != null
                && (!MatchManager.Instance.CanTokenCollectHangingPass(targetToken)
                    || IsSetPieceTakerExcludedFromHighPassTarget(targetToken)))
            {
                return "TargetExcludedFromNextTouch";
            }

            return "None";
        }

        return GetAttackersWithinRangeOfHex(targetHex, ATTACKER_MOVE_RANGE).Count > 0
            ? "None"
            : "NoReachableAttacker";
    }

    private void ConfirmHighPassTargetSelection(HexCell clickedHex, bool commitNow)
    {
        if (!isCornerKick && !isGoalkeeperKick)
        {
            MatchManager.Instance.EnsureOffsideManager()?.EvaluateAndStore("high_pass_target_confirmed");
        }

        if (IsDifficultyOneOffsideTarget(clickedHex))
        {
            latestOffsideInstruction = $"{clickedHex.GetOccupyingToken().name} is in an offside position and cannot be selected as a High Pass target on difficulty 1.";
            Debug.LogWarning(latestOffsideInstruction);
            isWaitingForConfirmation = true;
            currentTargetHex = null;
            return;
        }
        if (MatchManager.Instance.difficulty_level == 1
            && !clickedHex.isAttackOccupied
            && GetAttackersWithinRangeOfHex(clickedHex, ATTACKER_MOVE_RANGE).Count == 0)
        {
            latestOffsideInstruction = "High Pass invalid: no onside attacker can reach the target on difficulty 1.";
            Debug.LogWarning(latestOffsideInstruction);
            isWaitingForConfirmation = true;
            currentTargetHex = null;
            return;
        }

        currentTargetHex = clickedHex;
        intendedTargetHex = clickedHex;
        isWaitingForConfirmation = false;
        latestOffsideInstruction = string.Empty;
        selectedToken = null;
        ResetAvailableTargetPrecompute();
        hexGrid.ClearHighlightedHexes();
        HighlightCommittedHighPassTarget();

        if (commitNow)
        {
            CommitToThisAction();
        }

        if (isCornerKick)
        {
            lockedAttacker = null;
            BeginAccuracyRoll();
            Debug.Log("Waiting for accuracy roll... Please Press R key.");
            return;
        }

        if (clickedHex.isAttackOccupied)
        {
            lockedAttacker = clickedHex.GetOccupyingToken();
            Debug.Log($"Attacker {lockedAttacker.name} is locked on the target hex and cannot move.");
        }
        else
        {
            lockedAttacker = null;
        }

        StartCoroutine(StartAttackerMovementPhase());
    }

    private bool ValidateHighPassTarget(HexCell targetHex, bool isGK = false)
    {
        return TryValidateHighPassTarget(targetHex, isGK, updateEligibleAttackers: true, logWarnings: true);
    }

    private bool IsDifficultyOneOffsideTarget(HexCell targetHex)
    {
        return IsDifficultyOneOffsideToken(targetHex != null ? targetHex.GetOccupyingToken() : null);
    }

    private bool IsDifficultyOneOffsideToken(PlayerToken token)
    {
        MatchManager matchManager = MatchManager.Instance;
        return token != null
            && matchManager != null
            && matchManager.difficulty_level == 1
            && !isCornerKick
            && !isGoalkeeperKick
            && matchManager.offsideManager != null
            && matchManager.offsideManager.IsTokenOffside(token);
    }

    private string GetHighPassOffsideWarning(HexCell targetHex)
    {
        MatchManager matchManager = MatchManager.Instance;
        if (matchManager == null || matchManager.difficulty_level != 2 || matchManager.offsideManager == null)
        {
            return string.Empty;
        }

        PlayerToken targetToken = targetHex != null ? targetHex.GetOccupyingToken() : null;
        if (matchManager.offsideManager.IsTokenOffside(targetToken))
        {
            return $"{targetToken.name} is in an offside position. Do not send the High Pass to or near them unless you want to risk offside.";
        }

        PlayerToken nearbyOffsideToken = matchManager.offsideManager.OffsideTokens
            .FirstOrDefault(token => token != null
                && token.GetCurrentHex() != null
                && targetHex != null
                && HexGridUtils.GetHexStepDistance(token.GetCurrentHex().coordinates, targetHex.coordinates) <= 2);
        if (nearbyOffsideToken != null)
        {
            return $"{nearbyOffsideToken.name} is in an offside position and can challenge a High Pass landing there.";
        }

        return string.Empty;
    }

    internal bool IsHighPassTargetAvailableForPreview(HexCell targetHex)
    {
        return TryValidateHighPassTarget(targetHex, isGK: UsesGoalkeeperTargetRules, updateEligibleAttackers: false, logWarnings: false);
    }

    private bool TryValidateHighPassTarget(HexCell targetHex, bool isGK, bool updateEligibleAttackers, bool logWarnings)
    {
        HexCell ballHex = ball.GetCurrentHex();
        // Step 1: Ensure the ballHex and targetHex are valid
        if (ballHex == null || targetHex == null)
        {
            if (logWarnings) Debug.LogError("Ball or target hex is null!");
            ClearValidatedHighPassAttackers(updateEligibleAttackers);
            return false;
        }
        if (targetHex.isOutOfBounds)
        {
            if (logWarnings) Debug.LogWarning("High Pass target must be inbounds.");
            ClearValidatedHighPassAttackers(updateEligibleAttackers);
            return false;
        }
        if (targetHex.isDefenseOccupied)
        {
            if (logWarnings) Debug.LogWarning("High Pass cannot target a defender-occupied hex.");
            ClearValidatedHighPassAttackers(updateEligibleAttackers);
            return false;
        }
        int distance = HexGridUtils.GetHexStepDistance(ballHex, targetHex);
        if (isGK)
        {
            if (distance < minPassDistance)
            {
                if (logWarnings) Debug.LogWarning($"Goalkeeper Kick is too close. Minimum steps allowed: {minPassDistance}. Current steps: {distance}");
                ClearValidatedHighPassAttackers(updateEligibleAttackers);
                return false;
            }

            if (ballHex.isInFinalThird * targetHex.isInFinalThird == -1)
            {
                if (logWarnings) Debug.LogWarning($"GK High Pass cannot be targeted in the opposite Final Third");
                ClearValidatedHighPassAttackers(updateEligibleAttackers);
                return false;
            }
        }
        else if (isCornerKick)
        {
            // Check the distance limit
            if (
                !targetHex.isAttackOccupied // Target is not attack occupied
                || (
                    ballHex.isInFinalThird * targetHex.isInPenaltyBox != 1 // the target is in the same final third with the ball and in the box
                    && distance > MAX_PASS_DISTANCE // Or it is below the allowed distance.
                )
            )
            {
                if (logWarnings)
                {
                    if (!targetHex.isAttackOccupied) Debug.LogWarning("CornerKick High Pass should target an attacker, please click one within 15 or in the box!");
                    else Debug.LogWarning($"Corner Kick High Pass is out of range or not in the box. Maximum steps allowed: {MAX_PASS_DISTANCE}. Current steps: {distance}");
                }
                ClearValidatedHighPassAttackers(updateEligibleAttackers);
                return false;
            }
        }
        else
        {
            // Regular HP
            // Alternative Step 4
            // Check the distance limit
            if (distance > MAX_PASS_DISTANCE)
            {
                if (logWarnings) Debug.LogWarning($"High Pass is out of range. Maximum steps allowed: {MAX_PASS_DISTANCE}. Current steps: {distance}");
                ClearValidatedHighPassAttackers(updateEligibleAttackers);
                return false;
            }
            if (distance < REGULAR_HIGH_PASS_MIN_DISTANCE)
            {
                if (logWarnings) Debug.LogWarning($"High Pass is too close. Minimum steps allowed: {REGULAR_HIGH_PASS_MIN_DISTANCE}. Current steps: {distance}");
                ClearValidatedHighPassAttackers(updateEligibleAttackers);
                return false;
            }
        }
        // Step 2: Calculate the path between the ball and the target hex
        List<HexCell> pathHexes = groundBallManager.CalculateThickPath(ballHex, targetHex, ball.PhysicalRadius);
        // Step 3: Check if the path is valid by ensuring no defense-occupied hexes touching the kicker block the path
        foreach (HexCell hex in pathHexes)
        {
            if (hex.isDefenseOccupied && ballHex.GetNeighbors(hexGrid).Contains(hex))
            {
                if (logWarnings) Debug.LogWarning($"Path blocked by defender at hex: {hex.coordinates}");
                ClearValidatedHighPassAttackers(updateEligibleAttackers);
                return false; // Invalid path
            }
        }
        List<PlayerToken> attackersWithinRange = GetAttackersWithinRangeOfHex(targetHex, ATTACKER_MOVE_RANGE);
        // Step 5: Check if the target hex is occupied by an attacker
        if (targetHex.isAttackOccupied)
        {
            PlayerToken targetToken = targetHex.GetOccupyingToken();
            if (IsDifficultyOneOffsideToken(targetToken))
            {
                if (logWarnings)
                {
                    latestOffsideInstruction = $"{targetToken.name} is in an offside position and cannot be selected as a High Pass target on difficulty 1.";
                    Debug.LogWarning(latestOffsideInstruction);
                }

                ClearValidatedHighPassAttackers(updateEligibleAttackers);
                return false;
            }

            if (targetToken != null
                && MatchManager.Instance != null
                && (!MatchManager.Instance.CanTokenCollectHangingPass(targetToken)
                    || IsSetPieceTakerExcludedFromHighPassTarget(targetToken)))
            {
                if (logWarnings) Debug.LogWarning($"{targetToken.name} cannot be the next player to touch the ball after taking the set piece.");
                ClearValidatedHighPassAttackers(updateEligibleAttackers);
                return false;
            }

            // Store these attackers for movement phase
            SetValidatedHighPassAttackers(attackersWithinRange, updateEligibleAttackers);
            return true;  // If occupied by an attacker, the target is valid
        }
        // Step 6: If the target is not occupied, check if any attacker can reach it within 3 moves
        if (attackersWithinRange.Count > 0)
        {
            if (logWarnings) Debug.Log("Empty hex is valid for High Pass, at least one attacker can reach it.");
            // Store these attackers for movement phase
            SetValidatedHighPassAttackers(attackersWithinRange, updateEligibleAttackers);
            return true;
        }
        else
        {
            if (logWarnings) Debug.LogWarning("No attackers can reach the target hex. High Pass is invalid.");
            ClearValidatedHighPassAttackers(updateEligibleAttackers);
            return false;
        }
    }

    private void ClearValidatedHighPassAttackers(bool updateEligibleAttackers)
    {
        if (!updateEligibleAttackers)
        {
            return;
        }

        eligibleAttackers.Clear();
    }

    private void SetValidatedHighPassAttackers(List<PlayerToken> attackers, bool updateEligibleAttackers)
    {
        if (!updateEligibleAttackers)
        {
            return;
        }

        eligibleAttackers.Clear();
        eligibleAttackers.AddRange(attackers);
    }
    
    private List<PlayerToken> GetAttackersWithinRangeOfHex(HexCell targetHex, int range, bool excludeSetPieceTaker = true)
    {
        List<PlayerToken> eligibleAttackers = new List<PlayerToken>();
        List<HexCell> reachableHexes;

        // Get all attackers currently on the field
        List<HexCell> attackerHexes = hexGrid.GetAttackerHexes();

        foreach (HexCell attackerHex in attackerHexes)
        {
            PlayerToken attackerToken = attackerHex.GetOccupyingToken();  // Get the token occupying the attacker hex

            if (attackerToken != null)
            {
                if (!CanAttackerPrepareHighPassTargetForDecisionPreview(attackerToken, excludeSetPieceTaker))
                {
                    continue;
                }

                // Calculate reachable hexes for this attacker
                reachableHexes = HexGridUtils.GetReachableHexes(hexGrid, attackerHex, range).Item1;

                // If the target hex is within their reachable hexes, add them to the eligible list
                if (reachableHexes.Contains(targetHex))
                {
                    eligibleAttackers.Add(attackerToken);
                }
            }
        }

        return eligibleAttackers;
    }

    // Shared with tactical previews; reachability and target occupancy are
    // checked separately for each landing hex.
    public bool CanAttackerPrepareHighPassTargetForDecisionPreview(PlayerToken token, bool excludeSetPieceTaker = true)
    {
        return token != null && (!excludeSetPieceTaker || !IsSetPieceTakerExcludedFromHighPassTarget(token))
            && (MatchManager.Instance == null || MatchManager.Instance.CanTokenCollectHangingPass(token));
    }

    private bool IsSetPieceTakerExcludedFromHighPassTarget(PlayerToken token)
    {
        if (token == null)
        {
            return false;
        }

        return token == activeHighPassKickerForTargetExclusion
            || (MatchManager.Instance != null && token == MatchManager.Instance.setPieceTakerExcludedFromNextTouch);
    }

    private void CaptureHighPassKickContextForInterceptionSuppression()
    {
        highPassKickHexForInterceptionSuppression = ball != null ? ball.GetCurrentHex() : null;
    }

    private bool ShouldSuppressHeaderInterceptionForDefensiveHpMove(PlayerToken defender, HexCell defenderHex)
    {
        if (defender == null || defenderHex == null)
        {
            return false;
        }

        HexCell kickHex = highPassKickHexForInterceptionSuppression ?? ball?.GetCurrentHex();
        if (kickHex == null)
        {
            return false;
        }

        return defenderHex.GetNeighbors(hexGrid).Contains(kickHex);
    }

    private PlayerToken AccuracyPasser => activeHighPassKickerForTargetExclusion
        ?? MatchManager.Instance?.LastTokenToTouchTheBallOnPurpose
        ?? ball?.GetCurrentHex()?.GetOccupyingToken();

    private void BeginAccuracyRoll()
    {
        isWaitingForAccuracyRoll = true;
        ShowAccuracyPanel();
    }

    private void ShowAccuracyPanel()
    {
        PlayerToken passer = AccuracyPasser;
        SingleRollResolutionPresentation.Accuracy(this, () => isWaitingForAccuracyRoll, passer,
            "High Pass Accuracy", AccuracyProbabilityForDecisionPreview(passer?.highPass ?? 0), ACCURACY_THRESHOLD,
            jackpotAlwaysSucceeds: true);
    }

    public void PerformAccuracyRoll(int? rigroll = null)
    {
        RollInputOverride? rollOverride = rigroll.HasValue
            ? new RollInputOverride
            {
                hasOverride = true,
                roll = rigroll.Value,
                isJackpot = false
            }
            : null;
        PerformAccuracyRoll(rollOverride);
    }

    public void PerformAccuracyRoll(RollInputOverride? rollOverride)
    {
        StartCoroutine(PresentAccuracyRoll(rollOverride));
    }

    private IEnumerator PresentAccuracyRoll(RollInputOverride? rollOverride)
    {
        int onlineVersion=onlineResolutionVersion;bool online=MatchManager.Instance?.IsOnlineAuthorityControlled==true;
        // TODO: Refine order and logs
        lockedAttacker = null;
        // Placeholder for dice roll logic (will be expanded in later steps)
        Debug.Log("Performing accuracy roll for High Pass. Please Press R key.");
        PlayerToken attackerToken = AccuracyPasser;
        if (attackerToken == null)
        {
            Debug.LogError("No passer is available for the High Pass accuracy roll.");
            yield break;
        }

        GameplayDiceRollResult accuracyRoll = MatchManager.Instance.ResolveGameplayDiceRoll(
            "high_pass_accuracy",
            rollOverride,
            actor: attackerToken,
            sourceHex: attackerToken.GetCurrentHex(),
            targetHex: intendedTargetHex,
            jackpotEnabled: true,
            details: new Dictionary<string, string>
            {
                ["highPassAttribute"] = attackerToken.highPass.ToString(),
                ["threshold"] = ACCURACY_THRESHOLD.ToString()
            });
        int diceRoll = accuracyRoll.roll;
        // int diceRoll = 6; // Melina Mode
        isWaitingForAccuracyRoll = false;
        MatchManager.Instance.gameData.gameLog.LogEvent(
            attackerToken,
            MatchManager.ActionType.AerialPassAttempt
        );

        int highPassAttribute = attackerToken.highPass;
        Debug.Log($"Passer: {attackerToken.name}, HighPass: {highPassAttribute}");
        bool accuratePass = IsAccurate(highPassAttribute, diceRoll, accuracyRoll.isJackpot);
        committedTargetMissed = !accuratePass;
        if (committedTargetMissed) ClearCommittedTargetHighlight();
        yield return SingleRollResolutionPresentation.Resolve(this, accuracyRoll,
            accuratePass ? "ACCURATE" : "INACCURATE", continueWithScatter: !accuratePass);
        if(!IsOnlineHighResolutionCurrent(onlineVersion,online))yield break;
        // Adjust threshold based on difficulty
        if (accuratePass)
        {
            Debug.Log($"High Pass is accurate, passer roll: {diceRoll}");
            // Move the ball to the intended target
            finalTargetHex = intendedTargetHex;
            MatchManager.Instance.gameData.gameLog.LogEvent(MatchManager.Instance.LastTokenToTouchTheBallOnPurpose, MatchManager.ActionType.AerialPassTargeted);
            StartCoroutine(HandleHighPassMovement(finalTargetHex));
            // await helperFunctions.StartCoroutineAndWait(HandleHighPassMovement(finalTargetHex));
            MatchManager.Instance.currentState = MatchManager.GameState.HighPassCompleted;
            ResetHighPassRolls();  // Reset flags to finish long pass
        }
        else
        {
            Debug.Log($"High Pass is NOT accurate, passer roll: {diceRoll}");
            isWaitingForDirectionRoll = true;
            SingleRollResolutionPresentation.Inaccuracy(this, () => isWaitingForDirectionRoll, attackerToken, true);
            Debug.Log("Waiting for Direction roll... Please Press R key.");
        }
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
        StartCoroutine(PresentInaccuracyDirection(rollOverride));
    }

    private IEnumerator PresentInaccuracyDirection(RollInputOverride? rollOverride)
    {
        int onlineVersion=onlineResolutionVersion;bool online=MatchManager.Instance?.IsOnlineAuthorityControlled==true;
        // directionRoll = 0; // S  : PerformDirectionRoll(1)
        // directionRoll = 1; // SW : PerformDirectionRoll(2)
        // directionRoll = 2; // NW : PerformDirectionRoll(3)
        // directionRoll = 3; // N  : PerformDirectionRoll(4)
        // directionRoll = 4; // NE : PerformDirectionRoll(5)
        // directionRoll = 5; // SE : PerformDirectionRoll(6)
        // Debug.Log("Performing Direction roll to find Long Pass destination.");
        GameplayDiceRollResult directionRoll = MatchManager.Instance.ResolveGameplayDiceRoll(
            "high_pass_direction",
            rollOverride,
            jackpotEnabled: false,
            actor: MatchManager.Instance.LastTokenToTouchTheBallOnPurpose,
            sourceHex: ball.GetCurrentHex(),
            targetHex: currentTargetHex);
        int diceRoll = directionRoll.roll - 1;
        // int diceRoll = 0; // South Mode
        directionIndex = diceRoll;  // Set the direction index for future use
        int diceRollLabel = diceRoll + 1;
        string rolledDirection = looseBallManager.TranslateRollToDirection(diceRoll);
        Debug.Log($"Rolled {diceRollLabel}: Moving in {rolledDirection} direction");
        yield return SingleRollResolutionPresentation.ResolveLooseBall(this, directionRoll, rolledDirection, true);
        if(!IsOnlineHighResolutionCurrent(onlineVersion,online))yield break;
        isWaitingForDirectionRoll = false;
        isWaitingForDistanceRoll = true;
        SingleRollResolutionPresentation.Inaccuracy(this, () => isWaitingForDistanceRoll,
            MatchManager.Instance.LastTokenToTouchTheBallOnPurpose, false);
        Debug.Log("Waiting for Distance roll... Please Press R key.");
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
        StartCoroutine(PresentInaccuracyDistance(rollOverride));
    }

    private IEnumerator PresentInaccuracyDistance(RollInputOverride? rollOverride)
    {
        int onlineVersion=onlineResolutionVersion;bool online=MatchManager.Instance?.IsOnlineAuthorityControlled==true;
        Debug.Log("Performing Direction roll to find Long Pass destination.");
        GameplayDiceRollResult diceResult = MatchManager.Instance.ResolveGameplayDiceRoll(
            "high_pass_distance",
            rollOverride,
            jackpotEnabled: false,
            actor: MatchManager.Instance.LastTokenToTouchTheBallOnPurpose,
            sourceHex: ball.GetCurrentHex(),
            targetHex: currentTargetHex,
            details: new Dictionary<string, string>
            {
                ["directionIndex"] = directionIndex.ToString()
            });
        int distanceRoll = diceResult.roll;
        // int distanceRoll = 5; // Melina Mode
        yield return SingleRollResolutionPresentation.ResolveLooseBall(this, diceResult, $"{distanceRoll} hexes", false);
        if(!IsOnlineHighResolutionCurrent(onlineVersion,online))yield break;
        isWaitingForDistanceRoll = false;
        Debug.Log($"Distance Roll: {distanceRoll} hexes away from target.");
        // Calculate the final target hex based on the direction and distance
        LooseBallManager.InaccuracyTargetResult result = looseBallManager.CalculateFinalInaccuracyTarget(currentTargetHex, directionIndex, distanceRoll);
        finalTargetHex = result.FinalHex;
        // Check if the final hex is valid (not out of bounds or blocked)
        if (finalTargetHex != null)
        {
            if (result.IsOutOfBounds)
            {
                Debug.Log("LooseBallManager resolved this inaccurate High Pass out of bounds.");
            }
            // Move the ball to the inaccurate final hex
            // yield return StartCoroutine(HandleHighPassMovement(finalTargetHex));           
            // await helperFunctions.StartCoroutineAndWait(HandleHighPassMovement(finalTargetHex)); 
            StartCoroutine(HandleHighPassMovement(finalTargetHex));
        }
        else
        {
           Debug.LogWarning("Final hex calculation failed.");
        }
        ResetHighPassRolls();  // Reset flags to finish long pass
    }

    private int GetRollValueWithoutJackpot(RollInputOverride? rollOverride, int returnedRoll)
    {
        if (!rollOverride.HasValue || !rollOverride.Value.hasOverride)
        {
            return returnedRoll;
        }

        return rollOverride.Value.isJackpot ? 6 : rollOverride.Value.roll;
    }

    private void ResetHighPassRolls()
    {
        isWaitingForAccuracyRoll = false;
        isWaitingForDirectionRoll = false;
        isWaitingForDistanceRoll = false;
        lockedAttacker = null;  // Unlock the attacker after the HP is done
    }

    private IEnumerator HandleHighPassMovement(HexCell targetHex)
    {
        int onlineVersion=onlineResolutionVersion;bool online=MatchManager.Instance?.IsOnlineAuthorityControlled==true;
        HexCell positionOfpasser = ball.GetCurrentHex();
        if (targetHex == null)
        {
            Debug.LogError("Target Hex is null in HandleHighPassMovement!");
            yield break;
        }
        Vector3 startPosition = ball.transform.position;
        Vector3 targetPosition = targetHex.GetHexCenter();
        const float travelDuration = 2f;
        const float height = 10f;
        float elapsedTime = 0f;
        onlineFlightVersion=onlineVersion;onlineFlightInProgress=true;
        try
        {
            while (elapsedTime < travelDuration)
            {
                if(!IsOnlineHighResolutionCurrent(onlineVersion,online))yield break;
                while(online && MatchManager.Instance.IsPauseMenuOpen)
                {yield return null;if(!IsOnlineHighResolutionCurrent(onlineVersion,online))yield break;}
                elapsedTime += Time.deltaTime;
                float progress = elapsedTime / travelDuration;
                Vector3 flatPosition = Vector3.Lerp(startPosition, targetPosition, progress);
                flatPosition.y += height * Mathf.Sin(Mathf.PI * progress);
                if (float.IsNaN(flatPosition.x) || float.IsInfinity(flatPosition.x)
                    || float.IsNaN(flatPosition.y) || float.IsInfinity(flatPosition.y)
                    || float.IsNaN(flatPosition.z) || float.IsInfinity(flatPosition.z))
                {
                    Debug.LogError($"❌ Invalid High Pass position at progress {progress}: {flatPosition}");
                    yield break;
                }
                ball.transform.position = flatPosition;
                GameClock.SkipAhead(travelDuration - elapsedTime);
                yield return null;
            }
        }
        finally{if(onlineFlightVersion==onlineVersion)onlineFlightInProgress=false;}
        if(!IsOnlineHighResolutionCurrent(onlineVersion,online))yield break;
        ball.PlaceAtCell(targetHex);
        if (!committedTargetHighlightCleared) ClearCommittedTargetHighlight();
        Debug.Log($"Ball has reached its destination: {targetHex.coordinates}");

        if (
            positionOfpasser.isInPenaltyBox != targetHex.isInPenaltyBox
            && goalKeeperManager.ShouldGKMove(targetHex)
        )
        {
            yield return StartCoroutine(goalKeeperManager.HandleGKFreeMove());
        }

        if(!IsOnlineHighResolutionCurrent(onlineVersion,online))yield break;
        StartCoroutine(PostBallMovementHandling());
    }

    // private IEnumerator HandleHighPassMovement(HexCell targetHex)
    // {
    //     if (targetHex == null)
    //     {
    //         Debug.LogError("Target Hex is null in HandleHighPassMovement!");
    //         yield break;
    //     }
    //     HexCell positionOfpasser = ball.GetCurrentHex();
    //     Vector3 startPosition = ball.transform.position;
    //     Vector3 targetPosition = targetHex.GetHexCenter();
    //     float travelDuration = 2.0f;  // Duration of the ball's flight
    //     float elapsedTime = 0;
    //     float height = 10f;// Height of the arc for the aerial trajectory
    //     // Debug.Log($"HandleHighPassMovement → start: {startPosition}, target: {targetPosition}, duration: {travelDuration}");
    //     int safetyCounter = 0;
    //     const int maxFrames = 300;
    //     // Debug.Log($"Time.timeScale = {Time.timeScale}");

    //     // isMoving = true;

    //     while (elapsedTime < travelDuration && safetyCounter++ < maxFrames)
    //     {
    //         if (safetyCounter == 10) Debug.Break();
    //         elapsedTime += Time.deltaTime;
    //         // float progress = elapsedTime / travelDuration;
    //         float progress = Mathf.Clamp01(elapsedTime / travelDuration);
    //         // Lerp position along the straight line
    //         Vector3 flatPosition = Vector3.Lerp(startPosition, targetPosition, progress);
    //         // // Add the arc (use a sine curve to create the arc)
    //         flatPosition.y += height * Mathf.Sin(Mathf.PI * progress);
    //         // // Combine the flat position with the height offset to create the arc
    //         ball.transform.position = flatPosition;
    //         // Debug.Log($"[HP Move] progress: {progress:F3}, elapsedTime: {elapsedTime:F3}, pos: {ball.transform.position}");
    //         if (Time.deltaTime == 0) Debug.LogWarning("⚠ Time.deltaTime == 0");
    //         if (float.IsNaN(flatPosition.x) || float.IsNaN(flatPosition.y) || float.IsNaN(flatPosition.z))
    //         {
    //             Debug.LogError($"NaN detected at progress: {progress}, elapsedTime: {elapsedTime}");
    //             yield break;
    //         }
    //         if (float.IsNaN(ball.transform.position.y))
    //         {
    //             Debug.LogError("Ball Y is NaN! Breaking early.");
    //             yield break;
    //         }
    //         if (++safetyCounter > maxFrames)
    //         {
    //             Debug.LogWarning("⚠️ Ball movement exceeded max frame count! Breaking out of animation loop.");
    //             break;
    //         }
    //         yield return null;  // Wait for the next frame
    //     }
    //     // Debug.Log($"Time.timeScale = {Time.timeScale}");
    //     // Debug.Break();
    //     // isMoving = false;  // Stop the movement
    //     // Ensure the ball ends exactly on the target hex
    //     ball.PlaceAtCell(targetHex);
    //     // Debug.Log($"Ball has reached its destination: {targetHex.coordinates}.");
        
    //     if (
    //         goalKeeperManager.ShouldGKMove(targetHex)
    //         && positionOfpasser.isInPenaltyBox * targetHex.isInPenaltyBox != 1 // The HP was played from anywhere except the same box
    //     )
    //     {
    //         yield return StartCoroutine(goalKeeperManager.HandleGKFreeMove());
    //     }
    //     StartCoroutine(PostBallMovementHandling());
    // }

    private IEnumerator PostBallMovementHandling()
    {
        int onlineVersion=onlineResolutionVersion;bool online=MatchManager.Instance?.IsOnlineAuthorityControlled==true;
        // The added-time roll can come before the rest, and by then the clean-up below has cleared these fields.
        HexCell aimedAt = currentTargetHex, landing = finalTargetHex;
        int inaccuracyDirection = directionIndex;
        // Debug.Log("[PostBallMovementHandling] Entered coroutine");
        // After movement completes, check if the ball is out of bounds
        if (finalTargetHex.isOutOfBounds)
        {
            Debug.Log("Ball landed out of bounds!");
            Debug.Log($"Passing targetHex to HandleOutOfBounds: {currentTargetHex.coordinates}");
            MatchManager.Instance.ResolveActionBeforeFinalThird(
                MatchManager.MatchActionKind.HighPass,
                () => outOfBoundsManager.HandleOutOfBounds(aimedAt, inaccuracyDirection, "inaccuracy", MatchManager.Instance.LastTokenToTouchTheBallOnPurpose));
        }
        else
        {
            MatchManager.Instance.SetHangingPass("aerial", MatchManager.Instance.LastTokenToTouchTheBallOnPurpose);
            Debug.Log("Ball landed within bounds.");
            // Check if the defending GK can challenge
            gkReachableHexes = CanDefendingGKChallenge();
            canDefGKRushWithoutMoving = CanDefendingGKChallengeFromCurrentHex();
            // Debug.Log($"gkReachableHexes.Count: {gkReachableHexes.Count}");
            if (gkReachableHexes.Count > 0 || canDefGKRushWithoutMoving)
            {
                NotifyForGkRushAvailability();
                while (isWaitingForDefGKChallengeDecision)
                {
                    yield return null;
                    if(!IsOnlineHighResolutionCurrent(onlineVersion,online))yield break;
                }
            }
            else
            {
                Debug.Log("GK cannot rush out to challenge.");
            }
            MatchManager.Instance.ResolveActionBeforeFinalThird(
                MatchManager.MatchActionKind.HighPass,
                () =>
                {
                    finalThirdManager.TriggerFinalThirdPhase();
                    StartCoroutine(headerManager.FindEligibleHeaderTokens(landing));
                });
        }
        CleanUpHighPass();
    }

    private void NotifyForGkRushAvailability()
    {
        defGK = hexGrid.GetDefendingGK();
        string noMoveOption = canDefGKRushWithoutMoving ? " Press [G] to rush without moving." : "";
        Debug.Log($"Defending GK {defGK.name} can rush out to challenge! Press [X] to forfeit, click a highlighted Hex to go and jump with GK.{noMoveOption}");
        isWaitingForDefGKChallengeDecision = true;
        ClearHighlightsPreservingCommittedTarget();
        foreach (HexCell hex in gkReachableHexes)
        {
            hex.HighlightHex("ballPath");
            hexGrid.highlightedHexes.Add(hex);  // Track the highlighted hexes
        }
    }

    private List<HexCell> CanDefendingGKChallenge()
    {
        if (didGKMoveInDefPhase) return new List<HexCell>(); // GK already used their movement
        if (hexGrid.GetDefendingGK() == null) return new List<HexCell>(); // No defending GK exists
        if (finalTargetHex == null) return new List<HexCell>();
        HexCell gkHex = hexGrid.GetDefendingGK().GetCurrentHex();
        List<HexCell> reachableHexes = HexGridUtils.GetReachableHexes(hexGrid, gkHex, 3).Item1;
        List<HexCell> challengeHexes = HexGrid.GetHexesInRange(hexGrid, finalTargetHex, 2);
        // Find intersection of reachable hexes & valid challenge spots
        return reachableHexes.Intersect(challengeHexes)
            .Where(hex => !hex.isOutOfBounds && (hex.GetOccupyingToken() == null || hex == gkHex)).ToList();
    }

    private bool CanDefendingGKChallengeFromCurrentHex()
    {
        if (didGKMoveInDefPhase) return false;
        PlayerToken defendingGK = hexGrid.GetDefendingGK();
        if (defendingGK == null || finalTargetHex == null) return false;

        HexCell gkHex = defendingGK.GetCurrentHex();
        return gkHex != null && HexGrid.GetHexesInRange(hexGrid, finalTargetHex, 2).Contains(gkHex);
    }

    private void ClearCommittedTargetHighlight()
    {
        committedTargetHighlightCleared = true;
        currentTargetHex?.ResetHighlight();
        hexGrid.highlightedHexes.Remove(currentTargetHex);
    }

    private void HighlightCommittedHighPassTarget()
    {
        if (currentTargetHex == null || committedTargetHighlightCleared)
        {
            return;
        }

        currentTargetHex.HighlightHex("passTargetCommitted");
        if (!hexGrid.highlightedHexes.Contains(currentTargetHex))
        {
            hexGrid.highlightedHexes.Add(currentTargetHex);
        }
    }

    private void HighlightHighPassArea(HexCell targetHex)
    {
        hexGrid.ClearHighlightedHexes();
        if (targetHex == null)
        {
            Debug.LogError("Target hex is null in HighlightHighPassArea!");
            return;
        }
        // Initialize highlightedHexes to ensure it's ready for use
        hexGrid.highlightedHexes = new List<HexCell>();
        // Get hexes within a radius (e.g., 6 hexes) around the targetHex
        List<HexCell> hexesInRange = HexGrid.GetHexesInRange(hexGrid, targetHex, 3);
        if (hexesInRange == null || hexesInRange.Count == 0)
        {
            Debug.LogError("No hexes found in range for highlighting.");
            return;
        }

        // Loop through the hexes and highlight each one
        foreach (HexCell hex in hexesInRange)
        {
            if (hex == null)
            {
                // Debug.LogWarning("Encountered a null hex while highlighting, skipping this hex.");
                continue;  // Skip null hexes
            }

            if (hex.isOutOfBounds || hex.isDefenseOccupied)
            {
                // Debug.LogWarning($"Hex {hex.coordinates} is out of bounds, skipping highlight.");
                continue;  // Skip out of bounds hexes
            }
            if (hex == targetHex)
            {
                // Highlight hexes (use a specific color for Long Pass)
                hex.HighlightHex("passTarget");  // Assuming HexHighlightReason.LongPass is defined for long pass highlights
            }
            else
            {
                // Highlight hexes (use a specific color for Long Pass)
                hex.HighlightHex("highPass");  // Assuming HexHighlightReason.LongPass is defined for long pass highlights
            }
            hexGrid.highlightedHexes.Add(hex);  // Track the highlighted hexes for later clearing
            // Debug.Log($"Highlighted Hex at coordinates: ({hex.coordinates.x}, {hex.coordinates.z})");
        }

        // Log the highlighted hexes if needed (optional)
        // Debug.Log($"Highlighted {hexesInRange.Count} hexes around the target for a Long Pass.");
    }

    private void HighlightAllValidHighPassTargets()
    {
        if (MatchManager.Instance != null && MatchManager.Instance.difficulty_level < 3)
        {
            if (!EnsureAvailableTargetPrecomputeReady())
            {
                hexGrid.ClearHighlightedHexes();
                Debug.Log("High Pass target map is still calculating. Target highlights will draw when ready.");
                return;
            }
        }

        RefreshDifficultyOneHighPassTargetHighlights();
        Debug.Log($"Successfully highlighted {availableHighPassTargetHexes.Count} valid hexes for High Pass.");
    }

    private bool ShouldShowDifficultyOneTargetHighlights()
    {
        return isActivated
            && isWaitingForConfirmation
            && MatchManager.Instance != null
            && MatchManager.Instance.difficulty_level < 3;
    }

    private void RefreshDifficultyOneHighPassTargetHighlights()
    {
        hexGrid.ClearHighlightedHexes();

        foreach (HexCell hex in availableHighPassTargetHexes)
        {
            if (hex == null)
            {
                continue;
            }

            bool shouldPaintTarget = isCornerKick || MatchManager.Instance.difficulty_level == 1
                || hex == currentTargetHex
                || hex == hoveredHighPassTargetHex;
            if (!shouldPaintTarget)
            {
                continue;
            }

            string highlightReason = hex == currentTargetHex || hex == hoveredHighPassTargetHex
                ? "passTargetCommitted"
                : "PaceAvailable";
            hex.HighlightHex(highlightReason);

            if (!hexGrid.highlightedHexes.Contains(hex)) hexGrid.highlightedHexes.Add(hex);
        }
    }

    private IEnumerator StartAttackerMovementPhase()
    {
        Debug.Log("Attacker HP movement phase started. Move one attacker up to 3 hexes.");
        isWaitingForAttackerSelection = true;  // Now allow attacker selection
        selectedToken = null;  // Ensure no token is auto-selected
        // Allow attackers to move one token up to 3 hexes
        // Check if the target hex is unoccupied, and find attackers that can reach it
        if (!currentTargetHex.isAttackOccupied)
        {
            eligibleAttackers = GetAttackersWithinRangeOfHex(currentTargetHex, ATTACKER_MOVE_RANGE);

            if (eligibleAttackers.Count == 0)
            {
                Debug.LogError("No attackers can reach the target hex.");
                // Handle case where no attackers can move to the target (potentially cancel the High Pass or retry)
                yield break;
            }
            else if (eligibleAttackers.Count == 1)
            {
                // **Automatic move for single eligible attacker**
                selectedToken = eligibleAttackers[0];
                isWaitingForAttackerSelection = false;
                hexGrid.ClearHighlightedHexes();
                Debug.Log($"Automatically moving attacker {selectedToken.name} to target hex.");
                // Automatically move the attacker to the target hex
                StartCoroutine(MoveSelectedAttackerToHex(currentTargetHex));
                yield break;  // Skip further input handling
            }
            else
            {
                // Multiple eligible attackers: highlight their current hexes and wait for one direct token click.
                Debug.Log($"Found {eligibleAttackers.Count} attackers who can reach the target hex.");
                HighlightEligibleAttackerHexes();
            }
        }
        else
        {
            Debug.Log("Initial target already has an attacker. Press [X] to forfeit Attacker HP movement or move another attacker up to 3 hexes.");
        }
        // Wait for player to move an attacker
    }

    private void HighlightEligibleAttackerHexes()
    {
        hexGrid.ClearHighlightedHexes();
        if (MatchManager.Instance != null && MatchManager.Instance.difficulty_level == 3)
        {
            return;
        }

        foreach (PlayerToken attacker in eligibleAttackers)
        {
            HexCell attackerHex = attacker != null ? attacker.GetCurrentHex() : null;
            if (attackerHex == null)
            {
                continue;
            }

            attackerHex.HighlightHex("ReachOverlayAttacker");
            if (!hexGrid.highlightedHexes.Contains(attackerHex))
            {
                hexGrid.highlightedHexes.Add(attackerHex);
            }
        }
    }

    private void HighlightHighPassSetupDestinations(int range)
    {
        if (MatchManager.Instance?.difficulty_level != 3)
        {
            movementPhaseManager.HighlightValidMovementHexes(selectedToken, range);
            return;
        }

        hoveredSetupMoveHex = null;
        var reachable = HexGridUtils.GetReachableHexes(hexGrid, selectedToken.GetCurrentHex(), range).Item1;
        foreach (var destination in reachable)
        {
            if (destination.isAttackOccupied || destination.isDefenseOccupied || destination.isOutOfBounds) continue;
            destination.HighlightHex("PaceAvailable");
            hexGrid.highlightedHexes.Add(destination);
        }
    }

    private bool IsValidAttackerHighPassMoveHex(HexCell hex)
    {
        if (hex == null || selectedToken == null)
        {
            return false;
        }

        if (MatchManager.Instance == null || MatchManager.Instance.difficulty_level < 3)
        {
            return hexGrid.highlightedHexes.Contains(hex);
        }

        if (hex.isAttackOccupied || hex.isDefenseOccupied || hex.isOutOfBounds)
        {
            return false;
        }

        return HexGridUtils.GetReachableHexes(hexGrid, selectedToken.GetCurrentHex(), ATTACKER_MOVE_RANGE).Item1.Contains(hex);
    }

    private void ForfeitAttackerHighPassMove()
    {
        if (lockedAttacker == null)
        {
            Debug.LogWarning("Attacker HP movement cannot be forfeited because an attacker must move onto the initial target.");
            return;
        }

        Debug.Log("Attacker HP movement forfeited. Proceeding to Defender HP movement.");
        ClearHighlightsPreservingCommittedTarget();
        selectedToken = null;
        isWaitingForAttackerMove = false;
        isWaitingForAttackerSelection = false;
        StartDefenderMovementPhase();
    }

    private void ForfeitDefenderHighPassMove()
    {
        Debug.Log("Defender HP movement forfeited. Waiting for accuracy roll. Please Press R key.");
        ClearHighlightsPreservingCommittedTarget();
        selectedToken = null;
        isWaitingForDefenderMove = false;
        isWaitingForDefenderSelection = false;
        BeginAccuracyRoll();
    }

    private IEnumerator MoveSelectedAttackerToHex(HexCell hex)
    {
        int onlineVersion=onlineResolutionVersion;bool online=MatchManager.Instance?.IsOnlineAuthorityControlled==true;
        ClearHighlightsPreservingCommittedTarget();
        isWaitingForAttackerMove = false;  // Stop waiting for attacker move
        isWaitingForAttackerSelection = false;  // Stop waiting for attacker selection
        Debug.Log($"Moving {selectedToken.name} to hex {hex.coordinates}");
        // yield return StartCoroutine(movementPhaseManager.MoveTokenToHex(hex, selectedToken, false));  // Pass the selected token
        yield return StartCoroutine(movementPhaseManager.MoveTokenToHex(targetHex: hex, token: selectedToken, isCalledDuringMovement: false, shouldCountForDistance: true, shouldCarryBall: false));  // Pass the selected token
        if(!IsOnlineHighResolutionCurrent(onlineVersion,online))yield break;
        movementPhaseManager.isActivated = false;
        selectedToken = null;
        StartDefenderMovementPhase();
    }

    private void StartDefenderMovementPhase()
    {
        Debug.Log("Defender HP movement phase started. Move one defender up to 3 hexes, or press [X] to forfeit.");
        isWaitingForDefenderSelection = true;  // Now allow defender selection
        selectedToken = null;  // Ensure no token is auto-selected
        // Find the defending goalkeeper and intialize the flag to false
        didGKMoveInDefPhase = false;
    }

    private bool IsValidDefenderHighPassMoveHex(HexCell hex)
    {
        if (hex == null || selectedToken == null)
        {
            return false;
        }

        if (MatchManager.Instance == null || MatchManager.Instance.difficulty_level < 3)
        {
            return hexGrid.highlightedHexes.Contains(hex);
        }

        if (hex.isAttackOccupied || hex.isDefenseOccupied || hex.isOutOfBounds)
        {
            return false;
        }

        return HexGridUtils.GetReachableHexes(hexGrid, selectedToken.GetCurrentHex(), DefenderMoveRange).Item1.Contains(hex);
    }

    private IEnumerator MoveSelectedDefenderToHex(HexCell hex)
    {
        int onlineVersion=onlineResolutionVersion;bool online=MatchManager.Instance?.IsOnlineAuthorityControlled==true;
        ClearHighlightsPreservingCommittedTarget();
        if (selectedToken == hexGrid.GetDefendingGK()) didGKMoveInDefPhase = true;
        PlayerToken movedDefender = selectedToken;
        isWaitingForDefenderMove = false;  // Stop waiting for attacker move
        isWaitingForDefenderSelection = false;  // Stop waiting for attacker selection
        Debug.Log($"Moving {selectedToken.name} to hex {hex.coordinates}");
        yield return StartCoroutine(movementPhaseManager.MoveTokenToHex(targetHex: hex, token: selectedToken, isCalledDuringMovement: false, shouldCountForDistance: true));  // Pass the selected token
        if(!IsOnlineHighResolutionCurrent(onlineVersion,online))yield break;
        HexCell movedDefenderHex = movedDefender != null ? movedDefender.GetCurrentHex() : hex;
        if (ShouldSuppressHeaderInterceptionForDefensiveHpMove(movedDefender, movedDefenderHex))
        {
            headerManager.SuppressHeaderInterceptionForToken(
                movedDefender,
                "defensive HP3 move ended adjacent to the original High Pass ball spot");
        }
        movementPhaseManager.isActivated = false;
        movementPhaseManager.isBallPickable = false;
        selectedToken = null;
        BeginAccuracyRoll();
        Debug.Log("Waiting for accuracy roll... Please Press R key.");
        // CompleteDefenderMovementPhase();
    }

    private async Task MoveGKForHP(HexCell hex)
    {
        int onlineVersion=onlineResolutionVersion;bool online=MatchManager.Instance?.IsOnlineAuthorityControlled==true;
        ClearHighlightsPreservingCommittedTarget();
        Debug.Log($"🧤 {defGK.name} moving to {hex.name}");
        await helperFunctions.StartCoroutineAndWait(movementPhaseManager.MoveTokenToHex(hex, defGK, false));
        if(!IsOnlineHighResolutionCurrent(onlineVersion,online))return;
        Debug.Log($"🧤 {defGK.name} moved to {hex.name}");
        ConfirmGKHighPassRush();
    }

    private void ConfirmGKHighPassRushWithoutMove()
    {
        if (defGK == null)
        {
            defGK = hexGrid.GetDefendingGK();
        }

        if (defGK == null)
        {
            Debug.LogWarning("Cannot confirm GK High Pass rush without a defending GK.");
            isWaitingForDefGKChallengeDecision = false;
            return;
        }

        ClearHighlightsPreservingCommittedTarget();
        Debug.Log($"🧤 {defGK.name} rushes out to challenge the High Pass without moving.");
        ConfirmGKHighPassRush();
    }

    private void ConfirmGKHighPassRush()
    {
        gkRushedOut = true;
        if (!headerManager.defenderWillJump.Contains(defGK))
        {
            headerManager.defenderWillJump.Add(defGK);
        }
        isWaitingForDefGKChallengeDecision = false;
    }

    public void CleanUpHighPass(bool preserveTargetPrecompute = false)
    {
        onlineResolutionVersion++;onlineKeeperMoving=false;onlineTargetFingerprint=null;
        if(MatchManager.Instance?.IsOnlineAuthorityControlled==true)DuelResolutionPanelController.Instance?.CancelSingle(this);
        committedTargetMissed = false;
        committedTargetHighlightCleared = false;
        IsDirectGoalKick = false;
        selectedToken = null;
        currentTargetHex = null;
        intendedTargetHex = null;
        finalTargetHex = null;
        hoveredHighPassTargetHex = null;
        pendingDifficultyOneTargetHighlightRefresh = false;
        canDefGKRushWithoutMoving = false;
        isCornerKick = false;
        isGoalkeeperKick = false;
        pendingSetPieceTakerForCommit = null;
        activeHighPassKickerForTargetExclusion = null;
        highPassKickHexForInterceptionSuppression = null;
        directionIndex = 240885; // Something implausible
        eligibleAttackers.Clear();
        if (!preserveTargetPrecompute)
        {
            ResetAvailableTargetPrecompute();
        }
        gkReachableHexes.Clear();
        isActivated = false;
        isWaitingForConfirmation = false;
        isWaitingForAttackerSelection = false;
        isWaitingForAttackerMove = false;
        isWaitingForDefenderSelection = false;
        isWaitingForDefenderMove = false;
        isWaitingForAccuracyRoll = false;
        isWaitingForDirectionRoll = false;
        isWaitingForDistanceRoll = false;
        isWaitingForDefGKChallengeDecision = false;
        // didGKMoveInDefPhase = false; // Reset in headerManager.FindEligibleHeaderTokens()
    }

    public void SetPendingSetPieceTakerForCommit(PlayerToken taker)
    {
        pendingSetPieceTakerForCommit = taker;
        SetHighPassKickerForTargetExclusion(taker);
    }

    public void SetHighPassKickerForTargetExclusion(PlayerToken kicker)
    {
        activeHighPassKickerForTargetExclusion = kicker;
    }

    public string GetDebugStatus()
    {
        StringBuilder sb = new();
        sb.Append("HP: ");

        if (isActivated) sb.Append("isActivated, ");
        if (isAvailable) sb.Append("isAvailable, ");
        if (isGoalkeeperKick) sb.Append("isGoalkeeperKick, ");
        if (isWaitingForConfirmation) sb.Append("isAwaitingTargetSelection, ");
        if (isWaitingForAttackerSelection) sb.Append("isWaitingForAttackerSelection, ");
        if (isWaitingForAttackerMove) sb.Append("isWaitingForAttackerMove, ");
        if (isWaitingForDefenderSelection) sb.Append("isWaitingForDefenderSelection, ");
        if (isWaitingForDefenderMove) sb.Append("isWaitingForDefenderMove, ");
        if (isWaitingForAccuracyRoll) sb.Append("isWaitingForAccuracyRoll, ");
        if (isWaitingForDirectionRoll) sb.Append("isWaitingForDirectionRoll, ");
        if (isWaitingForDistanceRoll) sb.Append("isWaitingForDistanceRoll, ");
        if (isWaitingForDefGKChallengeDecision) sb.Append("isWaitingForDefGKChallengeDecision, ");
        if (gkRushedOut) sb.Append("gkRushedOut, ");
        if (didGKMoveInDefPhase) sb.Append("didGKMoveInDefPhase, ");
        if (currentTargetHex != null) sb.Append($"currentTargetHex: {currentTargetHex.coordinates}, ");
        if (lockedAttacker != null) sb.Append($"lockedAttacker: {lockedAttacker.name}, ");

        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2; // Trim trailing comma
        return sb.ToString();
    }

    public void PopulateInstructionLogSnapshot(GameplayInstructionSnapshot snapshot)
    {
        if (snapshot == null)
        {
            return;
        }

        snapshot.details ??= new Dictionary<string, string>();
        snapshot.relatedTokenKeys ??= new List<string>();
        // Available HP shares the root instruction with an active Standard Pass.
        // Its empty target must not erase the active action's selected target.
        if (isActivated || string.Equals(snapshot.manager, nameof(HighPassManager), System.StringComparison.Ordinal))
            snapshot.currentTargetHex = RoomHexCoordinates.FromHex(currentTargetHex);

        PlayerToken passer = MatchManager.Instance != null
            ? MatchManager.Instance.LastTokenToTouchTheBallOnPurpose
            : null;
        if (passer != null)
        {
            snapshot.actorTokenKey = MatchManager.GetStableTokenKey(passer);
        }

        AddInstructionDetail(snapshot.details, "highPassIsActivated", FormatBool(isActivated));
        AddInstructionDetail(snapshot.details, "highPassIsAvailable", FormatBool(isAvailable));
        AddInstructionDetail(snapshot.details, "highPassIsAwaitingTargetSelection", FormatBool(isWaitingForConfirmation));
        AddInstructionDetail(snapshot.details, "highPassIsWaitingForAttackerSelection", FormatBool(isWaitingForAttackerSelection));
        AddInstructionDetail(snapshot.details, "highPassIsWaitingForAttackerMove", FormatBool(isWaitingForAttackerMove));
        AddInstructionDetail(snapshot.details, "highPassIsWaitingForDefenderSelection", FormatBool(isWaitingForDefenderSelection));
        AddInstructionDetail(snapshot.details, "highPassIsWaitingForDefenderMove", FormatBool(isWaitingForDefenderMove));
        AddInstructionDetail(snapshot.details, "highPassIsWaitingForAccuracyRoll", FormatBool(isWaitingForAccuracyRoll));
        AddInstructionDetail(snapshot.details, "highPassIsWaitingForDirectionRoll", FormatBool(isWaitingForDirectionRoll));
        AddInstructionDetail(snapshot.details, "highPassIsWaitingForDistanceRoll", FormatBool(isWaitingForDistanceRoll));
        AddInstructionDetail(snapshot.details, "highPassIsWaitingForDefGKChallengeDecision", FormatBool(isWaitingForDefGKChallengeDecision));
        AddInstructionDetail(snapshot.details, "highPassIsGoalkeeperKick", FormatBool(isGoalkeeperKick));
        AddInstructionDetail(snapshot.details, "highPassIsCornerKick", FormatBool(isCornerKick));
        AddInstructionDetail(snapshot.details, "highPassCurrentTargetHex", FormatHex(currentTargetHex));
        AddInstructionDetail(snapshot.details, "highPassIntendedTargetHex", FormatHex(intendedTargetHex));
        AddInstructionDetail(snapshot.details, "highPassFinalTargetHex", FormatHex(finalTargetHex));
        AddInstructionDetail(snapshot.details, "highPassSelectedTokenKey", MatchManager.GetStableTokenKey(selectedToken));
        AddInstructionDetail(snapshot.details, "highPassLockedAttackerTokenKey", MatchManager.GetStableTokenKey(lockedAttacker));
        AddInstructionDetail(snapshot.details, "highPassMinDistance", UsesGoalkeeperTargetRules ? minPassDistance : REGULAR_HIGH_PASS_MIN_DISTANCE);
        AddInstructionDetail(snapshot.details, "highPassMaxDistance", UsesGoalkeeperTargetRules ? "none" : MAX_PASS_DISTANCE.ToString());
    }

    public bool IsWaitingForDecisionTargetOptions()
    {
        return isActivated
            && isWaitingForConfirmation
            && MatchManager.Instance != null
            && MatchManager.Instance.difficulty_level < 3
            && !IsAvailableTargetEvaluationComplete;
    }

    public bool IsWaitingForAvailableDecisionTargetOptions()
    {
        if (!isAvailable
            || isActivated
            || MatchManager.Instance == null
            || MatchManager.Instance.difficulty_level >= 3
            || IsAvailableTargetEvaluationComplete)
        {
            return false;
        }

        if (!CanPrecomputeAvailableTargets())
        {
            return false;
        }

        BeginAvailableTargetPrecompute();
        return true;
    }

    public void PopulateRoomDecisionContext(RoomDecisionContext context)
    {
        if (context == null)
        {
            return;
        }

        if (isAvailable && !isActivated)
        {
            if (MatchManager.Instance != null && MatchManager.Instance.AerialTargetsOnDemand) BeginAvailableTargetPrecompute();
            if (MatchManager.Instance != null
                && MatchManager.Instance.difficulty_level < 3
                && IsAvailableTargetEvaluationComplete
                && availableHighPassTargetHexes.Count == 0)
            {
                context.AddActionSummary("High Pass unavailable: evaluated target map has no legal targets");
                return;
            }

            string key = MatchManager.Instance != null && MatchManager.Instance.currentState == MatchManager.GameState.GoalKick
                ? "K"
                : "C";
            string label = key == "K"
                ? "Press [K] to take a Goalkeeper Kick"
                : "Press [C] to play a High Pass";
            context.AddKeyActionCandidate(
                nameof(HighPassManager),
                key == "K" ? RoomActionType.GoalkeeperKick : RoomActionType.HighPass,
                RoomDecisionStep.ChooseActionType,
                key,
                label);
        }

        if (!isActivated)
        {
            return;
        }

        PopulateHighPassDecisionKeys(context);

        if (isWaitingForConfirmation)
        {
            // An unattended match has the list as soon as it asks for it.
            if (IsWaitingForDecisionTargetOptions()) BeginAvailableTargetPrecompute();
            if (IsWaitingForDecisionTargetOptions())
            {
                context.AddAction(new RoomActionCandidate
                {
                    manager = nameof(HighPassManager),
                    actionType = isGoalkeeperKick ? RoomActionType.GoalkeeperKick : RoomActionType.HighPass,
                    step = RoomDecisionStep.ChooseTarget,
                    label = "Waiting for High Pass target map",
                    isExecutableNow = false
                });
                context.AddActionSummary("Waiting for High Pass target map");
                return;
            }

            if (currentTargetHex != null)
            {
                context.AddActionSummary("Click the selected orange High Pass target to confirm");
                AddTargetHexOrToken(context, currentTargetHex, RoomDecisionStep.Confirm);
                // Difficulty 1/2 uses a two-click target confirmation. Once the
                // first click has selected a legal target, changing to another
                // target is not a new tactical decision: it can make an automated
                // player alternate forever between two near-equal destinations.
                // Expose only the required confirmation until this target commits.
                return;
            }

            context.AddActionSummary(isGoalkeeperKick
                ? "Click a valid Goalkeeper Kick target"
                : "Click a valid High Pass target");
            AddHighPassTargetOptions(context);
            return;
        }

        if (isWaitingForAttackerSelection)
        {
            if (lockedAttacker != null)
            {
                context.AddKeyActionCandidate(
                    nameof(HighPassManager),
                    RoomActionType.Decline,
                    RoomDecisionStep.InterruptionChoice,
                    "X",
                    "Press [X] to forfeit Attacker HP movement",
                    isForfeit: true);
            }

            if (isWaitingForAttackerMove)
            {
                context.AddActionSummary("Click a valid attacker movement hex");
                AddHighlightedHexes(context);
                return;
            }

            context.AddActionSummary(lockedAttacker == null
                ? "Click an eligible attacker to move to the High Pass target"
                : "Click an attacker to move for the High Pass");
            AddHighPassAttackerOptions(context);
            return;
        }

        if (isWaitingForDefenderSelection)
        {
            context.AddKeyActionCandidate(
                nameof(HighPassManager),
                RoomActionType.Decline,
                RoomDecisionStep.InterruptionChoice,
                "X",
                "Press [X] to forfeit Defender HP movement",
                isForfeit: true);
            if (isWaitingForDefenderMove)
            {
                context.AddActionSummary("Click a valid defender movement hex");
                AddHighlightedHexes(context);
                return;
            }

            context.AddActionSummary("Click a defender to move for the High Pass");
            AddTokensFromHexes(context, hexGrid != null ? hexGrid.GetDefenderHexes() : null);
            return;
        }

        if (isWaitingForDefGKChallengeDecision)
        {
            context.AddKeyActionCandidate(
                nameof(HighPassManager),
                RoomActionType.Decline,
                RoomDecisionStep.InterruptionChoice,
                "X",
                "Press [X] to decline the GK rush");
            if (canDefGKRushWithoutMoving)
            {
                context.AddKeyActionCandidate(
                    nameof(HighPassManager),
                    RoomActionType.GoalkeeperSave,
                    RoomDecisionStep.InterruptionChoice,
                    "G",
                    "Press [G] to rush without moving");
            }

            context.AddActionSummary("Click a highlighted GK rush hex");
            foreach (HexCell hex in gkReachableHexes)
            {
                if (hex != null)
                {
                    context.AddHexActionCandidate(
                        nameof(HighPassManager),
                        RoomActionType.GoalkeeperSave,
                        RoomDecisionStep.ChooseTarget,
                        hex,
                        $"Rush GK to hex {hex.coordinates}");
                }
            }
        }
    }

    private void PopulateHighPassDecisionKeys(RoomDecisionContext context)
    {
        if (isWaitingForAccuracyRoll || isWaitingForDirectionRoll || isWaitingForDistanceRoll)
        {
            context.AddKeyActionCandidate(
                nameof(HighPassManager),
                RoomActionType.Roll,
                RoomDecisionStep.Roll,
                "R",
                "Press [R] to roll for the High Pass");
        }
    }

    private void AddHighPassTargetOptions(RoomDecisionContext context)
    {
        if (isCornerKick)
        {
            AddCornerKickHighPassTargetOptions(context);
            return;
        }

        if (availableHighPassTargetHexes.Count > 0)
        {
            foreach (HexCell hex in availableHighPassTargetHexes)
            {
                AddTargetHexOrToken(context, hex);
            }

            return;
        }

        if (hexGrid == null || hexGrid.cells == null)
        {
            return;
        }

        foreach (HexCell hex in hexGrid.cells)
        {
            if (hex != null && !hex.isOutOfBounds && IsHighPassTargetAvailableForPreview(hex))
            {
                AddTargetHexOrToken(context, hex);
            }
        }
    }

    private void AddCornerKickHighPassTargetOptions(RoomDecisionContext context)
    {
        if (context == null || hexGrid == null || hexGrid.cells == null)
        {
            return;
        }

        foreach (HexCell hex in hexGrid.cells)
        {
            if (hex == null || !hex.isAttackOccupied || !IsHighPassTargetAvailableForPreview(hex))
            {
                continue;
            }

            AddTargetHexOrToken(context, hex);
        }
    }

    private void AddHighPassAttackerOptions(RoomDecisionContext context)
    {
        if (lockedAttacker == null)
        {
            foreach (PlayerToken token in eligibleAttackers)
            {
                if (token != null)
                {
                    context.AddTokenActionCandidate(
                        nameof(HighPassManager),
                        RoomActionType.SetupMove,
                        RoomDecisionStep.ChooseActor,
                        token,
                        $"Select {FormatDecisionTokenName(token)} to move for the High Pass");
                }
            }

            return;
        }

        AddTokensFromHexes(context, hexGrid != null ? hexGrid.GetAttackerHexes() : null, lockedAttacker);
    }

    private void AddHighlightedHexes(RoomDecisionContext context)
    {
        if (hexGrid == null)
        {
            return;
        }

        foreach (HexCell hex in hexGrid.highlightedHexes)
        {
            if (hex != null)
            {
                context.AddHexActionCandidate(
                    nameof(HighPassManager),
                    RoomActionType.SetupMove,
                    RoomDecisionStep.ChooseTarget,
                    hex,
                    $"Move to hex {hex.coordinates}",
                    actor: selectedToken);
            }
        }
    }

    private static void AddTokensFromHexes(RoomDecisionContext context, IEnumerable<HexCell> hexes, PlayerToken excludedToken = null)
    {
        if (context == null || hexes == null)
        {
            return;
        }

        foreach (HexCell hex in hexes)
        {
            PlayerToken token = hex != null ? hex.GetOccupyingToken() : null;
            if (token != null && token != excludedToken)
            {
                context.AddTokenActionCandidate(
                    nameof(HighPassManager),
                    RoomActionType.SetupMove,
                    RoomDecisionStep.ChooseActor,
                    token,
                    $"Select {FormatDecisionTokenName(token)} to move for the High Pass");
            }
        }
    }

    private void AddTargetHexOrToken(RoomDecisionContext context, HexCell hex)
    {
        AddTargetHexOrToken(context, hex, RoomDecisionStep.ChooseTarget);
    }

    private void AddTargetHexOrToken(RoomDecisionContext context, HexCell hex, RoomDecisionStep step)
    {
        if (context == null || hex == null)
        {
            return;
        }

        RoomActionType actionType = isGoalkeeperKick
            ? RoomActionType.GoalkeeperKick
            : RoomActionType.HighPass;

        PlayerToken targetToken = hex.GetOccupyingToken();
        if (targetToken != null)
        {
            context.AddTargetTokenActionCandidate(
                nameof(HighPassManager),
                actionType,
                step,
                targetToken,
                $"High Pass to {FormatDecisionTokenName(targetToken)}");
            return;
        }

        context.AddHexActionCandidate(
            nameof(HighPassManager),
            actionType,
            step,
            hex,
            $"High Pass to hex {hex.coordinates}");
    }

    private static string FormatDecisionTokenName(PlayerToken token)
    {
        if (token == null)
        {
            return "the selected player";
        }

        return !string.IsNullOrWhiteSpace(token.playerName) ? token.playerName : token.name;
    }

    private static void AddInstructionDetail(Dictionary<string, string> details, string key, object value)
    {
        if (details == null || string.IsNullOrWhiteSpace(key) || value == null)
        {
            return;
        }

        string text = value.ToString();
        if (!string.IsNullOrWhiteSpace(text))
        {
            details[key] = text;
        }
    }

    private static string FormatHex(HexCell hex)
    {
        return hex == null
            ? string.Empty
            : $"{hex.coordinates.x},{hex.coordinates.z}";
    }

    private static string FormatBool(bool value)
    {
        return value ? "true" : "false";
    }

    public string GetInstructions()
    {
        StringBuilder sb = new();
        MatchManager matchManager = MatchManager.Instance;
        PlayerToken passer = matchManager != null ? matchManager.LastTokenToTouchTheBallOnPurpose : null;
        string passerName = passer != null ? passer.name : "the passer";
        if (goalKeeperManager != null && goalKeeperManager.isActivated) return "";
        if (finalThirdManager != null && finalThirdManager.isActivated) return "";
        if (freeKickManager != null && freeKickManager.isWaitingForExecution) return "";
        if (isAvailable)
        {
            if (MatchManager.Instance != null && MatchManager.Instance.currentState == MatchManager.GameState.GoalKick)
            {
                sb.Append("Press [K] to take a Goalkeeper Kick, ");
            }
            else
            {
                sb.Append("Press [C] to Play a High Pass, ");
            }
        }
        if (isActivated) sb.Append("HP: ");
        if (!string.IsNullOrWhiteSpace(latestOffsideInstruction))
        {
            sb.Append($"{latestOffsideInstruction} ");
        }

        if (isWaitingForConfirmation)
        {
            if (isGoalkeeperKick)
            {
                sb.Append($"Click on an inbounds Hex at least {minPassDistance} Hexes from {passerName}, not in the opposite Final Third, on or within 3 reachable Hexes of an attacker, ");
            }
            else
            {
                sb.Append($"Click on an inbounds Hex {REGULAR_HIGH_PASS_MIN_DISTANCE}-{MAX_PASS_DISTANCE} Hexes from {passerName}, on or within 3 reachable Hexes of an attacker, ");
            }
            if (matchManager != null && matchManager.difficulty_level == 3) sb.Append("this High Pass is already committed, ");
        }
        if (isWaitingForConfirmation && currentTargetHex != null) sb.Append($"or click the orange Hex again to confirm target, ");
        if (isWaitingForAttackerSelection && lockedAttacker == null) sb.Append($"Click an eligible attacker ({string.Join(", ", eligibleAttackers.Select(t => t.name))}) to move them to the target, ");
        if (isWaitingForAttackerSelection && lockedAttacker != null)
        {
            if (matchManager != null && matchManager.difficulty_level == 3)
            {
                if (selectedToken == null) sb.Append($"Click on an Attacker (not {lockedAttacker.name}) to select them, or Press [X] to forfeit Attacker HP movement, ");
                else sb.Append($"Click a reachable Hex to move {selectedToken.name}, or Press [X] to forfeit Attacker HP movement, ");
            }
            else
            {
                if (selectedToken == null) sb.Append($"Click on an Attacker (not {lockedAttacker.name}) to show the range, or Press [X] to forfeit Attacker HP movement, ");
                else sb.Append($"Click on highlighted Hex to move {selectedToken.name}, click another attacker to switch player, or Press [X] to forfeit Attacker HP movement, ");
            }
        }
        if (isWaitingForDefenderSelection)
        {
            if (matchManager != null && matchManager.difficulty_level == 3)
            {
                if (!isWaitingForDefenderMove) sb.Append($"Click on a Defender to select them, or Press [X] to forfeit Defender HP movement, ");
                else sb.Append($"Click a reachable Hex to move {selectedToken.name}, or Press [X] to forfeit Defender HP movement, ");
            }
            else
            {
                if (!isWaitingForDefenderMove) sb.Append($"Click on a Defender to show the moveable range, or Press [X] to forfeit Defender HP movement, ");
                else sb.Append($"Click on highlighted Hex to move {selectedToken.name}, click another defender to switch player, or Press [X] to forfeit Defender HP movement, ");
            }
        }
        if (isWaitingForAccuracyRoll && passer != null) {sb.Append($"Press [R] to roll the accuracy check with {passer.name}, a roll of {8 - passer.highPass}+ is needed, ");}
        if (isWaitingForDirectionRoll) {sb.Append($"Press [R] to roll for Inacuracy Direction, ");}
        if (isWaitingForDistanceRoll) {sb.Append($"Press [R] to roll for Inacuracy Distance, ");}
        if (isWaitingForDefGKChallengeDecision)
        {
            sb.Append($"{defGK.name} can rush out to challenge");
            if (gkReachableHexes.Count > 0) sb.Append(", click a highlighted hex to rush there");
            if (canDefGKRushWithoutMoving) sb.Append(", Press [G] to rush without moving");
            sb.Append(", or Press [X] to not rush out, ");
        }

        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2; // Trim trailing comma
        return sb.ToString();
    }

    public bool? IsInstructionExpectingHomeTeam()
    {
        if (MatchManager.Instance == null || (!isActivated && !isAvailable))
        {
            return null;
        }

        bool attackingTeamIsHome = MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home;
        if (!isActivated)
        {
            return attackingTeamIsHome;
        }

        if (isWaitingForDefenderSelection || isWaitingForDefenderMove || isWaitingForDefGKChallengeDecision)
        {
            return !attackingTeamIsHome;
        }

        return attackingTeamIsHome;
    }
}
