using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.VisualScripting;
using System.Threading.Tasks;
using System;
using System.Text;

public enum MovementPhaseMovedTokenSection
{
    AttMP,
    DefMP,
    Att2f2
}

[Serializable]
public struct MovementPhaseMovedTokenEntry
{
    public PlayerToken token;
    public MovementPhaseMovedTokenSection section;

    public MovementPhaseMovedTokenEntry(PlayerToken token, MovementPhaseMovedTokenSection section)
    {
        this.token = token;
        this.section = section;
    }
}

public partial class MovementPhaseManager : MonoBehaviour
{
    private PlayerToken lastDuelAttacker;
    private string groundLuckContestId;
    private float lastDuelDribbleProbability = 1f;
    public const int DefaultAttackingMoveLimit = 4;
    public int AttackingMoveLimit => maxAttackerMoves;
    private const string NutmegDecisionChoiceId = "movement_nutmeg_decision";
    private enum GoalkeeperChallengeMode
    {
        None,
        WallDive,
        OutsideBoxDive,
        OutsideBoxFootTackle
    }

    [Header("Dependencies")]
    public GroundBallManager groundBallManager;
    public HeaderManager headerManager;
    public FreeKickManager freeKickManager;
    public PenaltyKickManager penaltyKickManager;
    public LooseBallManager looseBallManager;
    public FinalThirdManager finalThirdManager;
    public GoalKeeperManager goalKeeperManager;
    public GoalFlowManager goalFlowManager;
    public ShotManager shotManager;
    public HighPassManager highPassManager;
    public GameInputManager gameInputManager;
    [Header("Scene-authored tackle/nutmeg presentation")]
    public DuelResolutionPanelController duelResolutionPanel;
    private DuelResolutionPanelController activeDuelPanel;
    private bool deferredDuelDoubleInjury;
    private PlayerToken pendingDuelDoubleInjuryToken;
    private int duelPresentationVersion;
    public HelperFunctions helperFunctions;
    public HexGrid hexGrid;  // Reference to the HexGrid
    public Ball ball;
    public HexCell ballHex;
    [Header("Tokens Involved")]
    public PlayerToken selectedToken;
    public PlayerToken selectedDefender;
    public PlayerToken nutmegVictim;
    [Header("Boolean Flags")]
    public bool isAvailable = false;
    public bool isActivated = false;
    public bool isCommitted = false;  // Flag to indicate if the player has committed to an action
    public bool isMovementPhaseAttack = false;
    public bool isMovementPhaseDef = false;
    public bool isMovementPhase2f2 = false;
    public bool isAwaitingTokenSelection = false;  // Flag to indicate if waiting for token selection
    public bool isAwaitingHexDestination = false;  // Flag to indicate if waiting for the selected token's destinatiion
    public bool isBallPickable = false;
    public bool isDribblerRunning; // Flag to indicate ongoing dribbler movement
    public bool isPlayerMoving = false;  // Tracks if a player is currently moving
    private bool stepWaitsForGoalkeeper;
    public bool tokenPickedUpBall = false; // Flag to check if waiting for Nutmeg decision
    public bool isWaitingForInterceptionDiceRoll = false;  // Whether we're waiting for a dice roll
    public bool isWaitingForTackleDecision = false;  // Whether we're waiting for a dice roll
    public bool isWaitingForTackleDecisionWithoutMoving = false; // Flag to check if waiting for tackle decision
    public bool isWaitingForTackleRoll = false;  // Whether we're waiting for a dice roll
    public bool isWaitingForSnapshotDecision = false;
    public bool isWaitingForReposition = false;  // Whether we're waiting for a dice roll
    private bool tackleAttackerRolled = false;  // Whether we're waiting for a dice roll
    private bool tackleDefenderRolled = false;  // Whether we're waiting for a dice roll
    public bool isWaitingForYellowCardRoll = false;  // Whether we're waiting for a dice roll
    public bool isWaitingForInjuryRoll = false;  // Whether we're waiting for a dice roll
    public bool isWaitingForFoulDecision = false;  // Whether we're waiting for a dice roll
    public bool isWaitingForNutmegDecision = false;
    public bool isWaitingForNutmegDecisionWithoutMoving = false;
    public bool isWaitingForGKWallDiveDecision = false;
    public bool committedMovementConsumesExtraAction = true;
    private bool automaticallyCommitted;
    // public bool isWaitingForSnapshotDecisionFromLoose = false;
    public bool lookingForNutmegVictim = false;
    public bool isNutmegInProgress = false;
    [Header("Informative Runtime Items")]
    public PlayerToken repositionWinner; // The token that won the tackle duel
    public PlayerToken repositionLoser; // The token that lost the tackle duel
    public int remainingDribblerPace; // Temporary variable for dribbler's pace
    public List<PlayerToken> movedTokens = new List<PlayerToken>();  // To track moved tokens
    public List<MovementPhaseMovedTokenEntry> movedTokenEntries = new List<MovementPhaseMovedTokenEntry>();
    public List<PlayerToken> eligibleDefenders = new List<PlayerToken>();  // To track defenders eligible for interception
    public List<PlayerToken> nutmeggableDefenders = new List<PlayerToken>(); // Temporary list of defenders tha can be nutmegged
    public List<PlayerToken> defendersTriedToIntercept = new List<PlayerToken>(); // Temporary list of defenders
    public List<PlayerToken> stunnedTokens = new List<PlayerToken>(); // Temporary list of defenders
    public List<PlayerToken> stunnedforNext = new List<PlayerToken>(); // Temporary list of defenders
    public List<HexCell> repositionHexes = new List<HexCell>();
    private int defenderDiceRoll;
    private int attackerDiceRoll;
    public int attackersMoved = 0;
    public int defendersMoved = 0;
    public int attackersMovedIn2f2 = 0;
    private int maxAttackerMoves = DefaultAttackingMoveLimit;  // Max moves allowed for attackers
    public const int DefaultDefendingMoveLimit = 5;
    public int DefendingMoveLimit => maxDefenderMoves;
    private int maxDefenderMoves = DefaultDefendingMoveLimit;  // Max moves allowed for defenders
    private int maxAttackerMovesIn2f2 = 2;
    private int movementRange2f2 = 2;  // Movement range limited to 2 hexes
    public int TwoForTwoMoveLimit => maxAttackerMovesIn2f2;
    public int TwoForTwoRange => movementRange2f2;
    private bool needsReposition = false;
    public bool IsResolvingReposition { get; private set; }
    private bool isSuccessfulTackleRepositionPending = false;
    private bool isResolvingPostSuccessfulTackleSteals = false;

    /// <summary>
    /// Exposes the specific reposition window created by a successful defensive
    /// tackle.  The room AI uses this to choose the winner's intended next action
    /// first, then select the reposition hex which best supports that action.
    /// </summary>
    public bool IsSuccessfulTackleRepositionPendingForDecision =>
        isSuccessfulTackleRepositionPending && isWaitingForReposition;
    private bool isResolvingPreNutmegSteals = false;
    private bool isGkWallDiveInProgress = false;
    private bool isGkWallDiveSequenceActive = false;
    private bool movementInterruptedByGKWallDive = false;
    /// <summary>A dribbler stands still, although still marked as moving, until the goalkeeper's dive is answered.</summary>
    public bool WaitsForGoalkeeperDiveInput => isGkWallDiveSequenceActive && (isWaitingForGKWallDiveDecision || isWaitingForTackleRoll);
    private GoalkeeperChallengeMode goalkeeperChallengeMode = GoalkeeperChallengeMode.None;
    private bool suppressNextDribblerZoiStealAfterBallPickup = false;
    private int gkWallDiveSavingPenalty = 0;
    private HexCell gkWallDiveHex = null;
    private PlayerToken gkWallDiveGoalkeeper = null;
    private readonly HashSet<HexCell> gkWallDiveOfferedHexes = new();
    public IReadOnlyList<MovementPhaseMovedTokenEntry> MovedTokenEntries => movedTokenEntries;
    // Transient presentation only; deliberately excluded from match saves.
    public bool AttackingMovementForfeited { get; private set; }
    public bool DefensiveMovementForfeited { get; private set; }
    private List<HexCell> defenderHexesNearBall = new List<HexCell>();  // Defenders near the ball
    private readonly Dictionary<HexCell, bool> movementThreatByHex = new();
    private readonly HashSet<HexCell> heldReachOverlayHexes = new();
    private HexCell hoveredMovementHex;
    private HexCell hoveredRepositionHex;
    private bool showAttackerReachOverlay;
    private bool showDefenderReachOverlay;
    private bool showSafeDribblerReachOverlay;
    private PlayerToken throwInRestrictedTaker;
    private HexCell throwInProtectedHex;
    private int throwInProtectedRadius;
    private bool throwInBlocksTackleWithoutMoving;
    private bool pendingFoulIsPenalty;
    private PlayerToken pendingFouledAttacker;
    public bool PendingFoulIsPenalty => pendingFoulIsPenalty;
    private bool pendingDangerousTackleFoul;
    private bool pendingAutomaticTakeFoulAfterInjury;
    private HexCell pendingFreeKickRestartSpot;
    private int lastMovementHighlightRange;
    private const int FOUL_THRESHOLD = 1;  // Below this one is a foul
    private const int INTERCEPTION_THRESHOLD = 10;  // Below this one is a foul

    private void OnEnable()
    {
        GameInputManager.OnClick += OnClickReceived;
        GameInputManager.OnHover += OnHoverReceived;
        GameInputManager.OnKeyPress += OnKeyReceived;
    }

    private void OnDisable()
    {
        pendingFouledAttacker = null;
        duelPresentationVersion++;
        activeDuelPanel?.Cancel(this);
        activeDuelPanel = null;
        deferredDuelDoubleInjury = false;
        pendingDuelDoubleInjuryToken = null;
        GameInputManager.OnClick -= OnClickReceived;
        GameInputManager.OnHover -= OnHoverReceived;
        GameInputManager.OnKeyPress -= OnKeyReceived;
        hoveredMovementHex = null;
        ClearHeldReachOverlay();
        hexGrid?.ShowMovementAvailability(null);
    }

    private HexCell selectedMovementOrigin;

    internal IEnumerable<HexCell> GetMovementAvailabilityHexes()
    {
        var match = MatchManager.Instance;
        if (!isActivated || match == null || match.difficulty_level is not (1 or 2)
            || finalThirdManager?.isActivated == true) yield break;

        var roster = match.playerTokenManager?.allTokens;
        if (roster == null) yield break;
        foreach (var token in roster)
            if (token != null && token.isPlaying && IsSelectableMovementToken(token))
                yield return token == selectedToken && selectedMovementOrigin != null
                    ? selectedMovementOrigin : token.GetCurrentHex();
    }

    private void LateUpdate()
    {
        if (!CounterAttack.Online.OnlineRoomSession.IsGuest && MatchManager.Instance?.IsOnlineAuthorityControlled != true)
            hexGrid?.ShowMovementAvailability(finalThirdManager?.isActivated == true
                ? finalThirdManager.GetMovementAvailabilityHexes() : GetMovementAvailabilityHexes());
    }

    private void Update()
    {
        if (RoomInputOwnership.BlocksHover || (MatchManager.Instance != null && MatchManager.Instance.IsGameplayInputBlocked))
        {
            if (showAttackerReachOverlay || showDefenderReachOverlay || showSafeDribblerReachOverlay)
            {
                ClearHeldReachOverlay();
            }
            return;
        }

        RefreshHeldReachOverlay();
    }

    private bool IsResolvingFoulSequence()
    {
        return isWaitingForYellowCardRoll || isWaitingForInjuryRoll || isWaitingForFoulDecision;
    }

    internal bool CanSaveAutomaticOpening => automaticallyCommitted && isActivated && isCommitted
        && isMovementPhaseAttack && isAwaitingTokenSelection
        && attackersMoved == 0 && movedTokens.Count == 0
        && !isPlayerMoving && !isDribblerRunning && !tokenPickedUpBall
        && !isWaitingForSnapshotDecision && !isWaitingForNutmegDecision
        && !lookingForNutmegVictim && !isNutmegInProgress
        && !isWaitingForInterceptionDiceRoll && !isWaitingForTackleRoll
        && !isWaitingForGKWallDiveDecision && !IsGoalkeeperDiveChallengeInProgress()
        && !isWaitingForReposition && !IsResolvingReposition && !IsResolvingFoulSequence()
        && !IsThrowInMovementRestricted();

    public bool TryDeferDuelDoubleInjury(PlayerToken token)
    {
        if (activeDuelPanel == null || !activeDuelPanel.IsOpen
            || token != ResolveFouledAttacker()) return false;
        deferredDuelDoubleInjury = true;
        pendingDuelDoubleInjuryToken = token;
        return true;
    }

    private bool IsGoalkeeperDiveChallengeInProgress()
    {
        return goalkeeperChallengeMode == GoalkeeperChallengeMode.WallDive
            || goalkeeperChallengeMode == GoalkeeperChallengeMode.OutsideBoxDive
            || isGkWallDiveInProgress;
    }

    private bool IsOutsideBoxGoalkeeperDiveInProgress()
    {
        return goalkeeperChallengeMode == GoalkeeperChallengeMode.OutsideBoxDive;
    }

    private bool IsOutsideBoxGoalkeeperFootTackleInProgress()
    {
        return goalkeeperChallengeMode == GoalkeeperChallengeMode.OutsideBoxFootTackle;
    }

    private bool IsOutsideBoxGoalkeeperChallengeInProgress()
    {
        return IsOutsideBoxGoalkeeperDiveInProgress() || IsOutsideBoxGoalkeeperFootTackleInProgress();
    }

    private bool IsOutsideBoxGoalkeeperChallengeCandidate(PlayerToken goalkeeper, PlayerToken dribbler)
    {
        HexCell dribblerHex = dribbler != null ? dribbler.GetCurrentHex() : null;
        return goalkeeper != null
            && goalkeeper.IsGoalKeeper
            && !goalkeeper.isAttacker
            && dribbler != null
            && dribbler.IsDribbler
            && dribblerHex != null
            && (goalKeeperManager == null || !goalKeeperManager.IsGoalkeeperOwnPenaltyHex(goalkeeper, dribblerHex));
    }

    private bool IsCurrentOutsideBoxGoalkeeperChallengeCandidate()
    {
        PlayerToken defender = selectedDefender != null ? selectedDefender : selectedToken;
        PlayerToken dribbler = ball != null ? ball.GetCurrentHex()?.GetOccupyingToken() : null;
        return IsOutsideBoxGoalkeeperChallengeCandidate(defender, dribbler);
    }

    public void ApplyThrowInRestrictions(PlayerToken taker, HexCell protectedHex, int protectedRadius, bool blockTackleWithoutMoving = false)
    {
        throwInRestrictedTaker = taker;
        throwInProtectedHex = protectedHex;
        throwInProtectedRadius = Mathf.Max(0, protectedRadius);
        throwInBlocksTackleWithoutMoving = blockTackleWithoutMoving;
        Debug.Log($"Throw-in movement restrictions applied. Taker: {taker?.name ?? "none"}, protected hex: {protectedHex?.coordinates.ToString() ?? "none"}, radius: {throwInProtectedRadius}.");
    }

    public void ClearThrowInRestrictions()
    {
        throwInRestrictedTaker = null;
        throwInProtectedHex = null;
        throwInProtectedRadius = 0;
        throwInBlocksTackleWithoutMoving = false;
    }

    private bool IsThrowInRestrictedTaker(PlayerToken token)
    {
        return token != null && throwInRestrictedTaker != null && token == throwInRestrictedTaker;
    }

    private bool IsThrowInMovementRestricted()
    {
        return throwInRestrictedTaker != null || throwInProtectedHex != null;
    }

    private bool IsThrowInProtectedDefenderDestination(PlayerToken token, HexCell destinationHex)
    {
        return token != null
            && destinationHex != null
            && !token.isAttacker
            && throwInProtectedHex != null
            && HexGridUtils.GetHexStepDistance(destinationHex, throwInProtectedHex) <= throwInProtectedRadius;
    }

    /// <summary>
    /// Defenders too close to the throw-in who can still move away. A stunned player, one who just jumped, or one
    /// with nowhere to go cannot leave, and must not keep the phase from ending.
    /// </summary>
    private List<PlayerToken> GetThrowInDefendersWhoMustLeave()
    {
        if (throwInProtectedHex == null || hexGrid == null)
        {
            return new List<PlayerToken>();
        }

        return hexGrid.GetDefenders()
            .Where(token => token != null)
            .Where(token =>
            {
                HexCell tokenHex = token.GetCurrentHex();
                return tokenHex != null
                    && HexGridUtils.GetHexStepDistance(tokenHex, throwInProtectedHex) <= throwInProtectedRadius
                    && CanLeaveThrowInZone(token);
            })
            .Distinct()
            .ToList();
    }

    private bool CanLeaveThrowInZone(PlayerToken token)
    {
        if (movedTokens.Contains(token) || stunnedTokens.Contains(token)
            || headerManager != null && (headerManager.attackerWillJump.Contains(token) || headerManager.defenderWillJump.Contains(token)))
        {
            return false;
        }

        return GetReachableMovementData(token, token.pace).Item1.Any(hex => hex != null
            && !hex.isAttackOccupied && !hex.isDefenseOccupied && hex.isInGoal == 0
            && !IsThrowInProtectedDefenderDestination(token, hex));
    }

    private string FormatTokenNames(IEnumerable<PlayerToken> tokens)
    {
        List<string> names = tokens
            .Where(token => token != null)
            .Select(token => !string.IsNullOrWhiteSpace(token.playerName) ? token.playerName : token.name)
            .ToList();

        return names.Count > 0 ? string.Join(", ", names) : "none";
    }

    internal bool IsThrowInTackleWithoutMovingBlocked(PlayerToken defender)
    {
        if (!throwInBlocksTackleWithoutMoving
            || defender == null
            || defender.isAttacker
            || throwInRestrictedTaker == null
            || throwInRestrictedTaker.GetCurrentHex() == null
            || defender.GetCurrentHex() == null)
        {
            return false;
        }

        return throwInRestrictedTaker.GetCurrentHex()
            .GetNeighbors(hexGrid)
            .Contains(defender.GetCurrentHex());
    }

    private void OnClickReceived(PlayerToken token, HexCell hex)
    {
        if (activeDuelPanel != null && activeDuelPanel.IsOpen) return;
        if (!isActivated) return;
        if (finalThirdManager.isActivated) return;
        if (goalKeeperManager.isActivated) return;
        if (isPlayerMoving || IsResolvingReposition) return;
        if (shotManager.isActivated) return;
        if (highPassManager != null && highPassManager.isActivated) return;
        if (IsResolvingFoulSequence()) return;
        if (isWaitingForInterceptionDiceRoll) return;
        if (lookingForNutmegVictim)
        {
            // Nutmeg was selected with the Keyboard, and more than one nutmeggable Defender exists
            Debug.Log($"Passing {token.name} to HandleNutmegVictimSelection");
            ConsumeMovementClick(
                "movement_nutmeg_victim_selection",
                token != null && nutmeggableDefenders.Contains(token) ? "selected" : "invalid_token",
                token,
                hex);
            HandleNutmegVictimSelection(token);
            return;
        }
        if (isWaitingForReposition)
        {
            Debug.Log($"Passing the Handling of {repositionWinner.name}'s repositioning to {hex.coordinates} in AsyncRepositionTokenToHex.");
            ConsumeMovementClick(
                "movement_reposition_target_selection",
                hex != null && repositionHexes.Contains(hex) ? "target_selected" : "invalid_target",
                token,
                hex);
            _ = AsyncRepositionTokenToHex(hex);
            return;
        }
        if (isWaitingForNutmegDecision || isWaitingForNutmegDecisionWithoutMoving)
        // If we are waiting for any type of Nutmeg decision:
        {
            if (token != null) // A token was clicked
            {
                if (nutmeggableDefenders.Contains(token)) // A nutmeggable Defender was clicked
                { 
                    Debug.Log("You sneaky bastard, you are going for a nutmeg!!! Good luck");
                    ConsumeMovementClick(
                        "movement_nutmeg_choice",
                        "selected",
                        token,
                        hex);
                    RecordNutmegChoiceSelected("click", "attempt_nutmeg", IsInstructionExpectingHomeTeam());
                    CommitToNutmeg(token);
                }
                else // A non-nutmeggable Defender or and attacker was clicked
                {
                    Debug.LogWarning("While waiting for a Nutmeg Decision, a nutmeggable Defender was not clicked");
                }
            }
            else if (token == null) // The Hex Clicked is empty
            {
                if (IsHexValidForMovement(hex)) // A valid destination Hex was clicked
                {
                    // TODO: reject, if we are waiting for nutmeg decision, we must reply, in order to force interceptions.
                    if (isWaitingForNutmegDecisionWithoutMoving)
                    {
                        RecordNutmegChoiceSelected("click", "move_target", IsInstructionExpectingHomeTeam());
                    }

                    ConsumeMovementClick(
                        "movement_target_selection",
                        "target_selected",
                        token,
                        hex);
                    CommitToAction();
                    isAwaitingHexDestination = false;
                    _ = AsyncMoveTokenToHexWhileWaitingForNutmegDecision(hex);
                }
                else
                {
                    Debug.LogWarning("While awaiting for a Nutmeg Decision, an invalid hex was clicked");
                }
            }
            return;
        }
        if (
            isAwaitingHexDestination // A Hex is available to be selected for movement
            && token == null // The Hex Clicked is empty
        )
        {
            if (hex == ballHex)
            {
                if (IsThrowInProtectedDefenderDestination(selectedToken, hex))
                {
                    Debug.LogWarning($"{selectedToken?.name ?? "Selected defender"} cannot move within 2 hexes of the throw-in taker.");
                    return;
                }

                if (!isBallPickable)
                {
                    Debug.LogWarning($"{selectedToken?.playerName ?? "Selected token"} cannot reach the ball with their available pace.");
                    return;
                }

                if (!CanSelectedTokenCollectCurrentBall())
                {
                    Debug.LogWarning($"{selectedToken?.playerName ?? "Selected token"} cannot collect this hanging pass.");
                    return;
                }

                ConsumeMovementClick(
                    "movement_target_selection",
                    "target_selected",
                    token,
                    hex);
                CommitToAction();
                _ = AsyncMoveTokenToHexRegularly(hex);
                return;
            }
            if (IsHexValidForMovement(hex)) // The clicked Hex is one of the Highlighted.)
            {
                ConsumeMovementClick(
                    "movement_target_selection",
                    "target_selected",
                    token,
                    hex);
                CommitToAction();
                Debug.Log($"Passing {hex.name} to AsyncMoveTokenToHexRegularly");
                isAwaitingHexDestination = false;
                isAwaitingTokenSelection = false;
                isWaitingForSnapshotDecision = false;
                _ = AsyncMoveTokenToHexRegularly(hex);
            }
            else
            {
                Debug.LogWarning("While awaiting for a Hex Destination, an invalid hex was clicked");
                ClearSelectedTokenAfterInvalidDestinationClick();
            }
            return;
        }
        if (
            isAwaitingTokenSelection // Waiting to select or switch selection of token
            && token != null // Yay, a token was inferred from the click!
        )
        {
            if (isWaitingForSnapshotDecision && !isDribblerRunning)
            {
                Debug.LogWarning($"{selectedToken.name} exhausted their pace and is waiting for a snapshot decision. Press [S] to Snapshot or [X] to continue with MovementPhase!");
                return;
            }
            Debug.Log($"Passing {token.name} to HandleTokenSelection");
            ConsumeMovementClick(
                "movement_token_selection",
                "selected",
                token,
                hex);
            HandleTokenSelection(token);  // Select the token first
            return;
        }
    }

    private void ConsumeMovementClick(string actionName, string outcomeName, PlayerToken clickedToken, HexCell clickedHex)
    {
        GameInputManager.ConsumeCurrentClick(
            nameof(MovementPhaseManager),
            actionName,
            outcomeName,
            BuildMovementClickDetails(clickedToken, clickedHex),
            consumedByHomeTeam: IsInstructionExpectingHomeTeam());
    }

    private Dictionary<string, string> BuildMovementClickDetails(PlayerToken clickedToken, HexCell clickedHex)
    {
        return new Dictionary<string, string>
        {
            ["clickedTokenKey"] = MatchManager.GetStableTokenKey(clickedToken) ?? string.Empty,
            ["clickedHex"] = FormatHex(clickedHex),
            ["selectedTokenKey"] = MatchManager.GetStableTokenKey(selectedToken) ?? string.Empty,
            ["isAwaitingTokenSelection"] = isAwaitingTokenSelection.ToString(),
            ["isAwaitingHexDestination"] = isAwaitingHexDestination.ToString(),
            ["isDribblerRunning"] = isDribblerRunning.ToString(),
            ["remainingDribblerPace"] = remainingDribblerPace.ToString()
        };
    }

    private static string FormatHex(HexCell hex)
    {
        return hex == null
            ? string.Empty
            : $"{hex.coordinates.x},{hex.coordinates.z}";
    }

    private void OnHoverReceived(PlayerToken token, HexCell hex)
    {
        if (IsResolvingReposition || isPlayerMoving || (selectedToken != null && selectedToken.IsMoving)) return;
        if (goalKeeperManager != null && goalKeeperManager.isActivated) return;
        if (shotManager != null && shotManager.isActivated)
        {
            return;
        }

        if (CanShowRepositionHover())
        {
            HexCell nextHoveredRepositionHex = repositionHexes.Contains(hex) ? hex : null;
            if (hoveredRepositionHex != nextHoveredRepositionHex)
            {
                hoveredRepositionHex = nextHoveredRepositionHex;
                RefreshRepositionHighlights();
            }

            return;
        }

        if (hoveredRepositionHex != null)
        {
            hoveredRepositionHex = null;
            RefreshRepositionHighlights();
        }

        if (!CanShowMovementDestinationHover())
        {
            if (hoveredMovementHex != null)
            {
                hoveredMovementHex = null;
                RefreshMovementDestinationHighlights();
            }

            return;
        }

        if (hoveredMovementHex == hex)
        {
            return;
        }

        hoveredMovementHex = hex;
        RefreshMovementDestinationHighlights();
    }

    private void OnKeyReceived(KeyPressData keyData)
    {
        if (MatchManager.Instance?.TryDispatchTimedRoll(this, keyData, OnKeyReceived) == true) return;
        if (keyData.isConsumed) return;
        if (TryForfeitWaitingReposition(keyData)) return;
        if (isPlayerMoving && !isGkWallDiveSequenceActive) return;
        if (finalThirdManager.isActivated) return;
        if (goalKeeperManager.isActivated) return;
        if (looseBallManager.isActivated) return;
        if (shotManager.isActivated || shotManager.isWaitingForSnapshotDecisionFromLoose) return;
        // A high pass that is still being aimed can be changed for a Movement Phase, as [M] is offered then.
        if (highPassManager != null && highPassManager.isActivated && !(isAvailable && highPassManager.isWaitingForConfirmation)) return;
        if (freeKickManager != null && freeKickManager.isActivated) return;
        if (penaltyKickManager != null && penaltyKickManager.isActivated) return;
        if (IsThrowInOwningNonMovementDecision()) return;
        if (isAvailable && !isActivated && keyData.key == KeyCode.M)
        {
            MatchManager.Instance.TriggerMovement();
            ConsumeMovementKey(keyData);
            return;
        }
        if (IsResolvingFoulSequence())
        {
            bool hasRollOverride = RollInputOverride.TryParse(keyData, out RollInputOverride rollOverride);
            if (isWaitingForYellowCardRoll && (keyData.key == KeyCode.R || hasRollOverride))
            {
                PerformLeniencyTest(hasRollOverride ? rollOverride : null);
                ConsumeMovementKey(keyData);
            }
            else if (isWaitingForInjuryRoll && (keyData.key == KeyCode.R || hasRollOverride))
            {
                PerformInjuryTest(hasRollOverride ? rollOverride : null);
                ConsumeMovementKey(keyData);
            }
            else if (isWaitingForFoulDecision)
            {
                if (keyData.key == KeyCode.A)
                {
                    _ = PlayAdvantage();
                    ConsumeMovementKey(keyData);
                }
                else if (keyData.key == KeyCode.F)
                {
                    TakeAwardedFoul();
                    ConsumeMovementKey(keyData);
                }
            }

            return;
        }
        if (!isActivated) return;
        if ((isWaitingForTackleDecision || isWaitingForTackleDecisionWithoutMoving)
            && keyData.key is KeyCode.T or KeyCode.N) ConsumeMovementKey(keyData);

        bool hasInterceptionRollOverride = RollInputOverride.TryParse(keyData, out RollInputOverride interceptionRollOverride);
        if (isWaitingForInterceptionDiceRoll && (keyData.key == KeyCode.R || hasInterceptionRollOverride))
        {
            Debug.Log(hasInterceptionRollOverride ? "Rigged interception dice roll detected." : "R key detected for interception dice roll.");
            ConsumeMovementKey(keyData);
            StartCoroutine(hasInterceptionRollOverride
                ? PerformBallInterceptionDiceRoll(interceptionRollOverride)
                : PerformBallInterceptionDiceRoll());
            return;
        }
        if (isWaitingForGKWallDiveDecision)
        {
            if (keyData.key == KeyCode.N)
            {
                Debug.Log($"{gkWallDiveGoalkeeper?.name ?? "GK"} declines the GK dive at {gkWallDiveHex?.coordinates.ToString() ?? "<unknown>"}.");
                isWaitingForGKWallDiveDecision = false;
                isGkWallDiveSequenceActive = false;
                ConsumeMovementKey(keyData);
                return;
            }

            if (keyData.key == KeyCode.D)
            {
                Debug.Log($"{gkWallDiveGoalkeeper?.name ?? "GK"} dives at {gkWallDiveHex?.coordinates.ToString() ?? "<unknown>"}. Starting dice rolls.");
                isWaitingForGKWallDiveDecision = false;
                isGkWallDiveInProgress = true;
                goalkeeperChallengeMode = GoalkeeperChallengeMode.WallDive;
                selectedDefender = gkWallDiveGoalkeeper;
                StartTackleDiceRollSequence();
                ConsumeMovementKey(keyData);
                return;
            }

            ConsumeMovementKey(keyData);
            return;
        }
        else if (isWaitingForNutmegDecision)
        {
            if (keyData.key == KeyCode.N)
            {
                bool? choosingTeam = IsInstructionExpectingHomeTeam();
                RecordNutmegChoiceSelected("N", "attempt_nutmeg", choosingTeam);
                ConsumeMovementKey(keyData, choosingTeam);
                CommitToAction();
                isWaitingForNutmegDecision = false;
                isWaitingForSnapshotDecision = false;
                Debug.Log($"Starting Nutmeg Process.");
                StartNutmegVictimIdentification();
                return;
            }
            else if (keyData.key == KeyCode.X)
            {
                bool? choosingTeam = IsInstructionExpectingHomeTeam();
                RecordNutmegChoiceSelected("X", "allow_interceptions", choosingTeam);
                ConsumeMovementKey(keyData, choosingTeam);
                DeclineRunningNutmeg();
                return;
            }
        }
        if (isDribblerRunning && !isWaitingForGKWallDiveDecision)// && keyData.key == KeyCode.X)
        {
            if (isWaitingForSnapshotDecision)
            {
                if (!IsDribblerinOpponentPenaltyBox(selectedToken))
                {
                    isWaitingForSnapshotDecision = false;
                    Debug.Log("Snapshot is no longer available because the dribbler is outside the opponent penalty box.");
                }
            }
            if (isWaitingForSnapshotDecision)
            {
                if (keyData.key == KeyCode.S)
                {
                    ConsumeMovementKey(keyData);
                    if (IsSnapshotSuppressedByFinalExtraMovement())
                    {
                        Debug.Log("Snapshot input ignored because this movement phase is the final allowed stoppage action.");
                        return;
                    }

                    AcceptOfferedMovementSnapshot();
                    return;
                }
                if (keyData.key == KeyCode.X)
                {
                    bool? choosingTeam = IsInstructionExpectingHomeTeam();
                    DeclineOfferedMovementSnapshot();
                    ConsumeMovementKey(keyData, choosingTeam);
                    return;
                }
            }
            if (keyData.key == KeyCode.X)
            {
                bool? choosingTeam = IsInstructionExpectingHomeTeam();
                FinishRunningDribble();
                ConsumeMovementKey(keyData, choosingTeam);
                return;
            }
        }
        if (isWaitingForSnapshotDecision) // not during the dribbler's movement
        {
            if (keyData.key == KeyCode.S)
            {
                ConsumeMovementKey(keyData);
                if (IsSnapshotSuppressedByFinalExtraMovement())
                {
                    Debug.Log("Snapshot input ignored because this movement phase is the final allowed stoppage action.");
                    return;
                }

                AcceptOfferedMovementSnapshot();
                return;
            }
            if (keyData.key == KeyCode.X)
            {
                bool? choosingTeam = IsInstructionExpectingHomeTeam();
                DeclineOfferedMovementSnapshot();
                ConsumeMovementKey(keyData, choosingTeam);
                return;
            }
        }
        if (isWaitingForTackleDecision)
        {
            if (keyData.key == KeyCode.N)  // No tackle
            {
                Debug.Log($"{selectedToken.name} stands there without tackling.");
                isWaitingForTackleDecision = false;
                ResetTacklePhase();  // Reset tackle phase if no tackle is chosen
                AdvanceMovementPhase();
                return;
            }
            else if (keyData.key == KeyCode.D && IsCurrentOutsideBoxGoalkeeperChallengeCandidate())
            {
                PlayerToken dribbler = ball.GetCurrentHex()?.GetOccupyingToken();
                Debug.Log($"{selectedDefender.name} dives with hands at {dribbler?.name ?? "the dribbler"} outside the box. Starting saving duel.");
                goalkeeperChallengeMode = GoalkeeperChallengeMode.OutsideBoxDive;
                isWaitingForTackleDecision = false;
                isGkWallDiveInProgress = true;
                gkWallDiveGoalkeeper = selectedDefender;
                gkWallDiveHex = dribbler?.GetCurrentHex();
                gkWallDiveSavingPenalty = 0;
                StartTackleDiceRollSequence();
                ConsumeMovementKey(keyData);
                return;
            }
            else if (keyData.key == KeyCode.T)  // Tackle chosen
            {
                Debug.Log("Tackle chosen. Starting tackle dice rolls...");
                if (IsCurrentOutsideBoxGoalkeeperChallengeCandidate())
                {
                    goalkeeperChallengeMode = GoalkeeperChallengeMode.OutsideBoxFootTackle;
                    Debug.Log($"{selectedDefender.name} chooses to tackle with feet outside the box. Effective Tackling is 0.");
                }
                isWaitingForTackleDecision = false;
                StartTackleDiceRollSequence();  // Start the dice roll sequence for tackling
                return;
            }
        }
        if (isWaitingForTackleDecisionWithoutMoving)
        {
            if (keyData.key == KeyCode.N && IsCurrentOutsideBoxGoalkeeperChallengeCandidate())
            {
                Debug.Log($"{selectedToken.name} stands there without tackling.");
                selectedDefender = selectedToken;
                RegisterMovedToken(selectedToken);
                isAwaitingHexDestination = false;
                isWaitingForTackleDecisionWithoutMoving = false;
                isWaitingForTackleDecision = false;
                hexGrid.ClearHighlightedHexes();
                AdvanceMovementPhase();
                ConsumeMovementKey(keyData);
                return;
            }

            if (keyData.key == KeyCode.D && IsCurrentOutsideBoxGoalkeeperChallengeCandidate())
            {
                PlayerToken dribbler = ball.GetCurrentHex()?.GetOccupyingToken();
                Debug.Log($"{selectedToken.name} dives with hands at {dribbler?.name ?? "the dribbler"} outside the box from there. Starting saving duel.");
                selectedDefender = selectedToken;
                RegisterMovedToken(selectedToken);
                isAwaitingHexDestination = false;
                isWaitingForTackleDecisionWithoutMoving = false;
                isWaitingForTackleDecision = false;
                hexGrid.ClearHighlightedHexes();
                goalkeeperChallengeMode = GoalkeeperChallengeMode.OutsideBoxDive;
                isGkWallDiveInProgress = true;
                gkWallDiveGoalkeeper = selectedDefender;
                gkWallDiveHex = dribbler?.GetCurrentHex();
                gkWallDiveSavingPenalty = 0;
                StartTackleDiceRollSequence();
                ConsumeMovementKey(keyData);
                return;
            }

            if (keyData.key == KeyCode.T)
            {
                if (IsThrowInTackleWithoutMovingBlocked(selectedToken))
                {
                    Debug.LogWarning($"{selectedToken.name} cannot tackle the throw-in taker without moving during the mandatory throw-in Movement Phase.");
                    ConsumeMovementKey(keyData);
                    return;
                }

                // Defender chooses to tackle
                Debug.Log($"{selectedToken.name} initiates a tackle without moving. Starting Dice Rolls...");
                selectedDefender = selectedToken;
                RegisterMovedToken(selectedToken); // Mark defender as having moved
                isAwaitingHexDestination = false; // Reset hex destination flag
                isWaitingForTackleDecisionWithoutMoving = false; // Reset tackle decision flag
                isWaitingForTackleDecision = false;  // Reset tackle decision flag
                hexGrid.ClearHighlightedHexes();
                if (IsCurrentOutsideBoxGoalkeeperChallengeCandidate())
                {
                    goalkeeperChallengeMode = GoalkeeperChallengeMode.OutsideBoxFootTackle;
                    Debug.Log($"{selectedDefender.name} chooses to tackle with feet outside the box. Effective Tackling is 0.");
                }
                StartTackleDiceRollSequence();  // Start the dice roll sequence for tackling
                return;
            }
        }
        bool hasTackleRollOverride = RollInputOverride.TryParse(keyData, out RollInputOverride tackleRollOverride);
        if (isWaitingForTackleRoll && (keyData.key == KeyCode.R || hasTackleRollOverride))
        {
            if (!tackleDefenderRolled)
            {
                PerformTackleDiceRollInternal(isDefender: true, hasTackleRollOverride ? tackleRollOverride : null);  // Defender rolls first
                ConsumeMovementKey(keyData);
                return;
            }
            else if (!tackleAttackerRolled)
            {
                PerformTackleDiceRollInternal(isDefender: false, hasTackleRollOverride ? tackleRollOverride : null);  // Attacker rolls second
                ConsumeMovementKey(keyData);
                return;
            }
        }
        if (
            !isWaitingForReposition
            && !isWaitingForNutmegDecision
            && !isWaitingForNutmegDecisionWithoutMoving
            && !isWaitingForSnapshotDecision
            && !isWaitingForTackleDecision
            && keyData.key == KeyCode.X
        )
        {
            bool? choosingTeam = IsInstructionExpectingHomeTeam();
            CommitToAction();
            ForfeitTeamMovementPhase();
            ConsumeMovementKey(keyData, choosingTeam);
        }
        if (isBallPickable && keyData.key == KeyCode.V)
        {
            CommitToAction();
            _ = AsyncMoveTokenToHexRegularly(ball.GetCurrentHex());
            ConsumeMovementKey(keyData);
            return;
        }
        if (isWaitingForNutmegDecisionWithoutMoving)
        {
            if (keyData.key == KeyCode.N)
            {
                bool? choosingTeam = IsInstructionExpectingHomeTeam();
                RecordNutmegChoiceSelected("N", "attempt_nutmeg", choosingTeam);
                ConsumeMovementKey(keyData, choosingTeam);
                CommitToAction();
                hexGrid.ClearHighlightedHexes();
                isWaitingForNutmegDecisionWithoutMoving = false;
                isWaitingForSnapshotDecision = false;
                isDribblerRunning = true;
                Debug.Log($"Starting Nutmeg Process.");
                StartNutmegVictimIdentification();
                return;
            }
        }
    }

    private bool TryForfeitWaitingReposition(KeyPressData keyData)
    {
        if (!isWaitingForReposition || IsResolvingReposition || keyData.key != KeyCode.X
            || (isNutmegInProgress && !isSuccessfulTackleRepositionPending)) return false;

        ConsumeMovementKey(keyData, repositionWinner.isHomeTeam);
        if (isSuccessfulTackleRepositionPending)
        {
            Debug.Log($"{repositionWinner.name} forfeits repositioning and stays at current position after the successful tackle.");
            isWaitingForReposition = false;
            hexGrid.ClearHighlightedHexes();
            return true;
        }

        Debug.Log($"{repositionWinner.name} forfeits repositioning and stays at current position.");
        isWaitingForReposition = false;
        hexGrid.ClearHighlightedHexes();
        AdvanceMovementPhase();
        return true;
    }

    private void ConsumeMovementKey(KeyPressData keyData, bool? consumedByHomeTeam = null)
    {
        keyData.Consume(
            nameof(MovementPhaseManager),
            consumedByHomeTeam ?? IsInstructionExpectingHomeTeam());
    }

    private void RecordNutmegChoiceOffered(bool withoutMoving)
    {
        if (withoutMoving)
        {
            MatchManager.Instance?.RecordInputChoiceOffered(
                NutmegDecisionChoiceId,
                "Choose whether to attempt a nutmeg before moving or select a normal movement target.",
                selectedToken,
                IsInstructionExpectingHomeTeam(),
                ("N", "attempt_nutmeg", "Attempt nutmeg"),
                ("click", "move_target", "Select movement target"));
            return;
        }

        MatchManager.Instance?.RecordInputChoiceOffered(
            NutmegDecisionChoiceId,
            "Choose whether to attempt a nutmeg or allow interception attempts.",
            selectedToken,
            IsInstructionExpectingHomeTeam(),
            ("N", "attempt_nutmeg", "Attempt nutmeg"),
            ("X", "allow_interceptions", "Allow interceptions"));
    }

    private void RecordNutmegChoiceSelected(string selectedKey, string selectedAction, bool? teamIsHome)
    {
        MatchManager.Instance?.RecordInputChoiceSelected(
            NutmegDecisionChoiceId,
            selectedKey,
            selectedAction,
            selectedToken,
            teamIsHome);
    }

    private async Task AsyncMoveTokenToHexWhileWaitingForNutmegDecision(HexCell hex)
    {
        // Turning off wait for Nutmeg decision flags.
        if (isWaitingForTackleDecisionWithoutMoving) isWaitingForTackleDecisionWithoutMoving = false;
        if (isWaitingForNutmegDecisionWithoutMoving) isWaitingForNutmegDecisionWithoutMoving = false;
        if (isWaitingForSnapshotDecision) isWaitingForSnapshotDecision = false;
        Debug.Log($"Passing {hex.name} to MoveTokenToHex");
        await helperFunctions.StartCoroutineAndWait(MoveTokenToHex(hex));  // Move the selected token to the hex
    }
    
    private async Task AsyncMoveTokenToHexRegularly(HexCell hex)
    {
        isWaitingForSnapshotDecision = false;
        isWaitingForTackleDecisionWithoutMoving = false;
        bool temp_check = ball.GetCurrentHex() == hex && selectedToken != null && CanSelectedTokenCollectCurrentBall();
        if (temp_check)
        {
            tokenPickedUpBall = true;
            suppressNextDribblerZoiStealAfterBallPickup = true;
            // A loose-ball pickup during the attacking 2-for-2 remains part of
            // that restricted two-hex move. Do not turn it into a fresh,
            // full-Pace dribble merely because the token collected the ball.
            remainingDribblerPace = isMovementPhase2f2
                ? movementRange2f2
                : selectedToken.pace;
            isAwaitingTokenSelection = false;
        }
        Debug.Log($"Passing {hex.name} to MoveTokenToHex");
        // The below contains the ResolveMovementPhase method
        await helperFunctions.StartCoroutineAndWait(MoveTokenToHex(hex));  // Move the selected token to the hex
        if (temp_check)
        {
            isBallPickable = false;
            // isAwaitingTokenSelection = false;
        }
    }

    private void CommitToNutmeg(PlayerToken token)
    {
        // Start the Nutmeg with the Selected nutmeggable Token
        Debug.LogWarning("While waiting for a Nutmeg Decision, a nutmeggable Defender was clicked");
        CommitToAction();
        isWaitingForSnapshotDecision = false;
        isWaitingForNutmegDecision = false;
        isWaitingForNutmegDecisionWithoutMoving = false;
        nutmegVictim = token;
        isDribblerRunning = true;
        hexGrid.ClearHighlightedHexes();
        Debug.Log($"Selected {token.name} to nutmeg. Proceeding with nutmeg.");
        lookingForNutmegVictim = false;
        BeginNutmegResolution();
    }
   
   public void ActivateMovementPhase()
    {
        timingPhaseAttackIsHome = MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home;
        isActivated = true;
        isAvailable = false;
        isMovementPhaseAttack = true;
        isAwaitingTokenSelection = true;
    }

    public void CommitToAction(
        bool consumesExtraAction = true,
        string commitSource = "user",
        string commitReason = "")
    {
        if (isCommitted) return;
        string phaseSection = isMovementPhaseAttack
            ? "AttMP"
            : isMovementPhaseDef
                ? "DefMP"
                : isMovementPhase2f2
                    ? "2f2"
                    : "Unknown";
        string selectedTokenName = selectedToken != null ? selectedToken.name : "none";
        Debug.Log(
            $"Committing to Movement Phase action. section={phaseSection}, " +
            $"selectedToken={selectedTokenName}, awaitingHexDestination={isAwaitingHexDestination}, " +
            $"dribblerRunning={isDribblerRunning}, tokenPickedUpBall={tokenPickedUpBall}"
        );
        // TODO: add one action taken to the counter with an identifier
        isCommitted = true;  // Set the committed flag to true
        automaticallyCommitted = commitSource == "auto";
        committedMovementConsumesExtraAction = consumesExtraAction;
        MatchManager.Instance.currentState = MatchManager.GameState.MovementPhase;  // Update game state
        MatchManager.Instance.CommitToAction(
            consumesExtraAction ? MatchManager.MatchActionKind.MovementPhase : MatchManager.MatchActionKind.None,
            commitSource,
            commitReason);
    }

    internal void RestoreAutomaticOpening(PlayerToken previewToken)
    {
        ActivateMovementPhase();
        isCommitted = true;
        automaticallyCommitted = true;
        committedMovementConsumesExtraAction = true;
        if (previewToken != null)
            HandleTokenSelection(previewToken);
    }

    private bool IsSnapshotSuppressedByFinalExtraMovement()
    {
        return MatchManager.Instance != null
            && MatchManager.Instance.IsFinalExtraMovementPhaseSnapshotSuppressed();
    }

    private void RegisterMovedToken(PlayerToken token)
    {
        if (token == null)
        {
            return;
        }

        if (movedTokens.Contains(token))
        {
            return;
        }

        movedTokens.Add(token);

        MovementPhaseMovedTokenSection section = GetCurrentMovedTokenSection();
        // Show only moves owned by the current phase.
        bool attackingSection = section != MovementPhaseMovedTokenSection.DefMP;
        if (token.isAttacker == attackingSection)
            movedTokenEntries.Add(new MovementPhaseMovedTokenEntry(token, section));
    }

    private MovementPhaseMovedTokenSection GetCurrentMovedTokenSection()
    {
        if (isMovementPhaseDef)
        {
            return MovementPhaseMovedTokenSection.DefMP;
        }

        if (isMovementPhase2f2)
        {
            return MovementPhaseMovedTokenSection.Att2f2;
        }

        return MovementPhaseMovedTokenSection.AttMP;
    }

    private void MarkDribblerMovedAfterSnapshotDecision()
    {
        isDribblerRunning = false;
        isAwaitingHexDestination = false;
        remainingDribblerPace = 0;
        RegisterMovedToken(selectedToken);

        hexGrid.ClearHighlightedHexes();
    }

    // This method will be called when a player token is clicked
    public void HandleTokenSelection(PlayerToken token)
    {
        // Clear previous highlights
        hexGrid.ClearHighlightedHexes();

        if (IsThrowInRestrictedTaker(token))
        {
            selectedToken = null;
            isAwaitingHexDestination = false;
            Debug.LogWarning($"{token.name} is taking the throw-in and cannot move during the throw-in Movement Phase.");
            return;
        }

        if (isDribblerRunning)
        {
            Debug.LogWarning("Dribbler is running, please exhaust their pace or Press [X] to Forfeit it.");
            return;
        }
        // Ensure the token can move in this phase and hasn't already moved
        if (isMovementPhaseAttack)
        {
            if (
                !token.isAttacker
                || movedTokens.Contains(token)
                || headerManager.attackerWillJump.Contains(token)
                || headerManager.defenderWillJump.Contains(token)
                || stunnedTokens.Contains(token)
            )
            {
                selectedToken = null;  // Reset selected token
                isAwaitingHexDestination = false;  // Reset hex destination flag
                Debug.Log("MPAtt: Cannot select this token to move. Either it's not an attacker or it has already moved or is frozen due to previous header challenge.");
                return;  // Reject defender clicks or already moved tokens
            }
        }
        else if (isMovementPhaseDef)
        {
            List<PlayerToken> defendersInsideThrowInZone = GetThrowInDefendersWhoMustLeave();
            if (
                token.isAttacker
                || movedTokens.Contains(token)
                || headerManager.attackerWillJump.Contains(token)
                || headerManager.defenderWillJump.Contains(token)
                || stunnedTokens.Contains(token)
            )
            {
                selectedToken = null;  // Reset selected token
                isAwaitingHexDestination = false;  // Reset hex destination flag
                Debug.Log("MPDef: Cannot select this token to move. Either it's not a defender or it has already moved or is frozen due to previous header challenge.");
                return;  // Reject attacker clicks or already moved tokens
            }

            if (defendersInsideThrowInZone.Count > 0 && !defendersInsideThrowInZone.Contains(token))
            {
                selectedToken = null;
                isAwaitingHexDestination = false;
                Debug.LogWarning($"Throw-in requires these defenders to move away from the taker first: {FormatTokenNames(defendersInsideThrowInZone)}.");
                return;
            }
        }
        else if (isMovementPhase2f2)
        {
            // Only allow attackers who haven't moved yet in MovementPhaseAtt
            if (
                !token.isAttacker
                || movedTokens.Contains(token)
                || headerManager.attackerWillJump.Contains(token)
                || headerManager.defenderWillJump.Contains(token)
                // TODO: Check why we do not check for stunned tokens here
                // Maybe because a stunned token can only be a Defender?
            )
            {
                selectedToken = null;  // Reset selected token
                isAwaitingHexDestination = false;  // Reset hex destination flag
                Debug.Log("MP2f2:Cannot select this token to move. Either it's not an attacker or it has already moved or is frozen due to previous header challenge.");
                return;
            }
            // // Limit the movement range to 2 hexes
            // selectedToken = token;
            // Debug.Log($"Selected Token for 2f2: {selectedToken.name}");

            // // Highlight valid movement hexes for the selected token with a range of 2 hexes
            // HighlightValidMovementHexes(selectedToken, movementRange2f2);
            // return;
        }
        // Select the token
        selectedToken = token;
        selectedMovementOrigin = token.GetCurrentHex();
        isAwaitingHexDestination = true;
        // The selected token is a Defender that has not moved.
        if (
            isMovementPhaseDef
            // the below are redundant I think, any bad cases have been rejected above
            && !selectedToken.isAttacker
            && !movedTokens.Contains(selectedToken)
        )
        {
            Debug.Log($"A Valid Defender was selected: {selectedToken.name}");
            isWaitingForTackleDecisionWithoutMoving = false;
            selectedDefender = null;
            HighlightValidMovementHexes(selectedToken, token.pace);
            PlayerToken ballHolder = ball.GetCurrentHex()?.GetOccupyingToken();
            if (ballHolder != null && ballHolder.isAttacker)
            {
                // Check if defender is adjacent to the attacker with the ball
                HexCell[] neighbors = ballHolder.GetCurrentHex().GetNeighbors(hexGrid);
                if (neighbors.Contains(selectedToken.GetCurrentHex()))
                {
                    if (IsThrowInTackleWithoutMovingBlocked(selectedToken))
                    {
                        Debug.Log($"{selectedToken.name} is touching the throw-in taker and must move away before challenging.");
                        isWaitingForTackleDecisionWithoutMoving = false;
                    }
                    else if (IsOutsideBoxGoalkeeperChallengeCandidate(selectedToken, ballHolder))
                    {
                        Debug.Log($"{selectedToken.name} is adjacent to {ballHolder.name} outside the goalkeeper's penalty box. Press [D]ive, [T]ackle with feet, or [N] to stand there.");
                        isWaitingForTackleDecisionWithoutMoving = true;
                    }
                    else
                    {
                        // Defender is adjacent, enable tackle decision
                        Debug.Log($"{selectedToken.name} is adjacent to {ballHolder.name}. Press 'T' to tackle or select a hex to move.");
                        isWaitingForTackleDecisionWithoutMoving = true;
                        HighlightDangerousTackleWithoutMovingHex(selectedToken);
                    }
                }
            }
            return;
        }
        if (
            (
                isMovementPhaseAttack || isMovementPhase2f2
            ) 
            && selectedToken.isAttacker
            && !movedTokens.Contains(selectedToken)
        )
        {
            if (token.IsDribbler && !isDribblerRunning)
            {
                // This case is when The token with the ball is selected but it has not started moving in this MP.
                Debug.Log($"{token.name} selected as dribbler. Starting dribble movement.");
                if (!tokenPickedUpBall)
                // If the token did not pick up the ball in this MP, set the pace accorfingly.
                {
                    if (isMovementPhase2f2)
                    {
                        remainingDribblerPace = movementRange2f2;
                    }
                    else
                    {
                        remainingDribblerPace = token.pace; // Initialize remaining pace
                    }
                    Debug.Log($"Setting remaining Pace to {token.name}'s Pace: {remainingDribblerPace}");
                } 

                defendersTriedToIntercept.Clear(); // Reset defenders list
                HighlightValidMovementHexes(token, 1); // Highlight immediate neighbors
                nutmeggableDefenders = GetNutmeggableDefenders(token, hexGrid);
                if (remainingDribblerPace >=2 && nutmeggableDefenders.Count() > 0)
                {
                    Debug.Log($"{selectedToken.name} is next to at least one Nutmeggable Defender. Select a nutmeggable Defender, or Press [N] to attempt a Nutmeg OR Select a Hex to Move.");
                    isWaitingForNutmegDecisionWithoutMoving = true;
                    RecordNutmegChoiceOffered(withoutMoving: true);
                }
            }
            // else if (isDribblerRunning)
            // {
            //     // We clicked on a Valid Attacker (or the dribbler) while the dribbler has not exceeded their pace. 
            //     // Rejecting the click by providing message.
            //     // TODO: Maybe this should be added in the rejection list above as the token has been assigned already here.
            //     Debug.LogWarning("Dribbler is Running and has remaining Pace, please first Forfeit the rest of the Pace [X]");
            //     // HighlightValidMovementHexes(selectedToken, 1);
            // }
            else if (isMovementPhaseAttack)
            // We clicked a Valid Attacker not the dribbler, so we highlight based on Pace
            {
                HighlightValidMovementHexes(selectedToken, token.pace);
            }
            // Highlight valid movement hexes for the selected token
            else if (isMovementPhase2f2)
            { 
                HighlightValidMovementHexes(selectedToken, movementRange2f2);
            }
            else { Debug.LogError("Unknown Match State"); }
        }

    }

    private bool CanSelectedTokenCollectCurrentBall()
    {
        return selectedToken != null
            && ballHex != null
            && (MatchManager.Instance == null || MatchManager.Instance.CanTokenCollectHangingPass(selectedToken));
    }

    private void ClearSelectedTokenAfterInvalidDestinationClick()
    {
        if (isDribblerRunning)
        {
            return;
        }

        selectedToken = null;
        isAwaitingHexDestination = false;
        isWaitingForTackleDecisionWithoutMoving = false;
        isWaitingForNutmegDecisionWithoutMoving = false;
    }
    
    // This method will highlight valid movement hexes for the selected token
    public void HighlightValidMovementHexes(PlayerToken token, int movementRange, bool isCalledDuringMovement = true)
    {
        lastMovementHighlightRange = movementRange;
        movementThreatByHex.Clear();
        HexCell currentHex = token.GetCurrentHex();  // Get the hex the token is currently on
        if (currentHex == null)
        {
            Debug.LogError("Selected token does not have a valid hex!");
            return;
        }

        // Clear any previously highlighted hexes before highlighting new ones
        hexGrid.ClearHighlightedHexes();

        // Get valid movement hexes and their distance/ZOI data
        var (reachableHexes, distanceData) = GetReachableMovementData(token, movementRange);
        ballHex = ball.GetCurrentHex();
        AddFirstStepGoalWalkTargets(token, reachableHexes, distanceData);
        if (ballHex != null && !token.IsDribbler && MatchManager.Instance != null && !MatchManager.Instance.CanTokenCollectHangingPass(token))
        {
            reachableHexes.Remove(ballHex);
            distanceData.Remove(ballHex);
        }
        // Selection already identifies the ball carrier. The running flag is
        // only committed on the first step, but threats must be visible before it.
        bool showThreatHints = ShouldShowEasyMovementThreats() && token == selectedToken && token.IsDribbler;
        RefreshCurrentMovementHoverFromInput();

        foreach (HexCell hex in reachableHexes)
        {
            if (IsThrowInProtectedDefenderDestination(token, hex))
            {
                continue;
            }

            if (!hex.isAttackOccupied && !hex.isDefenseOccupied)
            {
                if (!CanEnterMovementGoalHexForDecisionPreview(token, hex))
                {
                    continue;
                }

                hexGrid.highlightedHexes.Add(hex);  // Store the valid hex directly in HexGrid's highlightedHexes list

                // Retrieve the distance and ZOI data for the current hex
                var (hexDistance, enteredZOI) = distanceData[hex];

                bool isHoveredMovementDestination = hoveredMovementHex == hex && CanShowMovementDestinationHover() && token == selectedToken;

                // Highlight the hex based on ZOI entry and range
                if (hexDistance <= movementRange && hex.isInGoal == 0)
                {
                    bool triggersStealAttempt = showThreatHints
                        && (DoesMovementHexTriggerStealAttempt(hex) || DoesMovementHexOfferNutmegQuestion(token, hex, hexDistance));
                    movementThreatByHex[hex] = triggersStealAttempt;
                    bool isDangerousTackleDestination = IsDangerousTackleDestinationForCurrentDribbler(token, hex);
                    string highlightReason = isHoveredMovementDestination
                        ? "MovementDestinationHover"
                        : isDangerousTackleDestination ? "DangerousTackle"
                        : triggersStealAttempt ? "PaceRisk" : "PaceAvailable";
                    hex.HighlightHex(highlightReason);
                }
                if (
                    CanDribblerWalkIntoOpponentGoal(token, hex)
                )
                {
                    hex.HighlightRaisedGoalTarget("MovementGoal", 0.07f,
                        hoverReason: isHoveredMovementDestination ? "MovementDestinationHover" : null);
                }
            }
        }
        isBallPickable = reachableHexes.Contains(ballHex) && !token.IsDribbler && isCalledDuringMovement;
        // Slight change as it seems that clicking on the ballHex while moving for FTP causes an error
        // isBallPickable = reachableHexes.Contains(ballHex) && !selectedToken.IsDribbler;
    }

    // The geometric reachability map also includes goal-line targets. Only a
    // dribbler who can legally walk into goal may use one as a movement target.
    public bool CanEnterMovementGoalHexForDecisionPreview(PlayerToken token, HexCell hex)
    {
        return hex != null && (hex.isInGoal == 0 || CanDribblerWalkIntoOpponentGoal(token, hex));
    }

    private (List<HexCell> reachableHexes, Dictionary<HexCell, (int distance, bool enteredZOI)> distanceData) GetReachableMovementData(PlayerToken token, int movementRange)
    {
        HexCell currentHex = token.GetCurrentHex();
        var (reachableHexes, distanceData) = HexGridUtils.GetReachableHexes(hexGrid, currentHex, movementRange);
        HexCell currentBallHex = ball.GetCurrentHex();

        if (currentBallHex != null && reachableHexes.Contains(currentBallHex) && !token.isAttacker)
        {
            Debug.Log("Ball is reachable, recalculating Reachable without using ballHex");
            currentBallHex.isDefenseOccupied = true;
            var (reachableWithoutBall, distanceWithoutBall) = HexGridUtils.GetReachableHexes(hexGrid, currentHex, movementRange);
            currentBallHex.isDefenseOccupied = false;

            if (!reachableWithoutBall.Contains(currentBallHex))
            {
                reachableWithoutBall.Add(currentBallHex);
            }

            if (!distanceWithoutBall.ContainsKey(currentBallHex) && distanceData.TryGetValue(currentBallHex, out (int distance, bool enteredZOI) ballDistance))
            {
                distanceWithoutBall[currentBallHex] = ballDistance;
            }

            reachableHexes = reachableWithoutBall;
            distanceData = distanceWithoutBall;
        }

        return (reachableHexes, distanceData);
    }

    private void AddFirstStepGoalWalkTargets(
        PlayerToken token,
        List<HexCell> reachableHexes,
        Dictionary<HexCell, (int distance, bool enteredZOI)> distanceData)
    {
        if (token == null)
        {
            return;
        }

        HexCell currentHex = token.GetCurrentHex();
        if (currentHex == null
            || ballHex == null
            || currentHex != ballHex
            || isMovementPhaseDef
            || !token.IsDribbler)
        {
            return;
        }

        int opponentGoalSide = GetOpponentGoalSideForTeam(token);
        if (!IsGoalMouthEntryHex(currentHex, opponentGoalSide)
            || currentHex.ShootingPaths == null
            || currentHex.ShootingPaths.Count == 0)
        {
            return;
        }

        foreach (HexCell goalTarget in currentHex.ShootingPaths.Keys)
        {
            if (goalTarget == null
                || goalTarget.isInGoal != opponentGoalSide
                || goalTarget.isAttackOccupied
                || goalTarget.isDefenseOccupied
                || HexGridUtils.GetHexStepDistance(currentHex, goalTarget) > 1)
            {
                continue;
            }

            if (!reachableHexes.Contains(goalTarget))
            {
                reachableHexes.Add(goalTarget);
            }
            distanceData[goalTarget] = (1, false);
        }
    }

    private void RefreshMovementDestinationHighlights()
    {
        if (isPlayerMoving || (selectedToken != null && selectedToken.IsMoving)
            || !isActivated || !isAwaitingHexDestination || selectedToken == null || lastMovementHighlightRange <= 0)
        {
            return;
        }

        HighlightValidMovementHexes(selectedToken, lastMovementHighlightRange);
    }

    private void RefreshCurrentMovementHoverFromInput()
    {
        if (MatchManager.Instance?.IsOnlineAuthorityControlled == true)
        {
            hoveredMovementHex = null;
            return;
        }

        if (!CanShowMovementDestinationHover())
        {
            return;
        }

        GameInputManager resolvedInputManager = gameInputManager != null
            ? gameInputManager
            : FindAnyObjectByType<GameInputManager>();
        if (resolvedInputManager == null)
        {
            return;
        }

        hoveredMovementHex = resolvedInputManager.hoveredHex;
    }

    private bool ShouldShowEasyMovementThreats()
        => MatchManager.Instance?.difficulty_level < 3 && CanShowMovementDestinationHover();

    private bool CanShowMovementDestinationHover()
    {
        return MatchManager.Instance != null
            && finalThirdManager?.isActivated != true
            && isActivated
            && isAwaitingHexDestination
            && selectedToken != null
            && !isWaitingForInterceptionDiceRoll
            && !isWaitingForReposition;
    }

    private bool DoesMovementHexTriggerStealAttempt(HexCell targetHex)
    {
        if (targetHex == null || targetHex == ballHex)
        {
            return false;
        }

        return CollectEligibleDefendersForInterception(targetHex, false).Count > 0;
    }

    private bool DoesMovementHexOfferNutmegQuestion(PlayerToken dribbler, HexCell targetHex, int movementDistance)
    {
        if (dribbler == null
            || targetHex == null
            || !dribbler.IsDribbler
            || remainingDribblerPace - movementDistance < 2)
        {
            return false;
        }

        HexCell[] dribblerNeighbors = targetHex.GetNeighbors(hexGrid);
        foreach (HexCell neighborHex in dribblerNeighbors)
        {
            PlayerToken defender = neighborHex?.GetOccupyingToken();
            if (defender == null
                || defender.isAttacker
                || stunnedTokens.Contains(defender)
                || stunnedforNext.Contains(defender)
                || defendersTriedToIntercept.Contains(defender))
            {
                continue;
            }

            foreach (HexCell defenderNeighborHex in neighborHex.GetNeighbors(hexGrid))
            {
                if (defenderNeighborHex != null
                    && !defenderNeighborHex.isAttackOccupied
                    && !defenderNeighborHex.isDefenseOccupied
                    && !dribblerNeighbors.Contains(defenderNeighborHex))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsDangerousTackleDestinationForCurrentDribbler(PlayerToken defenderToken, HexCell destinationHex)
    {
        if (MatchManager.Instance == null
            || MatchManager.Instance.difficulty_level != 1
            || !isMovementPhaseDef
            || !MatchManager.Instance.attackHasPossession
            || defenderToken == null
            || defenderToken.isAttacker
            || destinationHex == null
            || destinationHex.isInGoal != 0)
        {
            return false;
        }

        PlayerToken dribbler = ball?.GetCurrentHex()?.GetOccupyingToken();
        HexCell dribblerHex = dribbler?.GetCurrentHex();
        if (dribbler == null
            || !dribbler.isAttacker
            || dribblerHex == null
            || !dribblerHex.GetNeighbors(hexGrid).Contains(destinationHex))
        {
            return false;
        }

        return TryGetAttackingDirectionForToken(dribbler, out MatchManager.TeamAttackingDirection attackingDirection)
            && dribblerHex.IsDangerousTacklingPosition(attackingDirection, destinationHex);
    }

    private void HighlightDangerousTackleWithoutMovingHex(PlayerToken defenderToken)
    {
        HexCell defenderHex = defenderToken?.GetCurrentHex();
        if (!IsDangerousTackleDestinationForCurrentDribbler(defenderToken, defenderHex))
        {
            return;
        }

        if (!hexGrid.highlightedHexes.Contains(defenderHex))
        {
            hexGrid.highlightedHexes.Add(defenderHex);
        }

        defenderHex.HighlightHex("DangerousTackle");
    }

    private bool IsCurrentTackleDangerous(PlayerToken attackerToken, PlayerToken defenderToken)
    {
        if (attackerToken == null
            || defenderToken == null
            || isNutmegInProgress)
        {
            return false;
        }

        HexCell attackerHex = attackerToken.GetCurrentHex();
        HexCell defenderHex = defenderToken.GetCurrentHex();
        if (attackerHex == null || defenderHex == null)
        {
            return false;
        }

        // The two cached hexes behind the dribbler define danger for every tackler,
        // including Saving dives and goalkeeper foot tackles. Identity/mode is not a card policy.
        return TryGetAttackingDirectionForToken(attackerToken, out MatchManager.TeamAttackingDirection attackingDirection)
            && attackerHex.IsDangerousTacklingPosition(attackingDirection, defenderHex);
    }

    private bool HasVisibleDangerousTackleDestination(PlayerToken defenderToken)
    {
        if (defenderToken == null || MatchManager.Instance == null || MatchManager.Instance.difficulty_level != 1)
        {
            return false;
        }

        foreach (HexCell hex in hexGrid.highlightedHexes)
        {
            if (IsDangerousTackleDestinationForCurrentDribbler(defenderToken, hex))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsCurrentSelectedTackleFromBehind()
    {
        PlayerToken attackerToken = ball?.GetCurrentHex()?.GetOccupyingToken();
        PlayerToken defenderToken = selectedDefender != null ? selectedDefender : selectedToken;
        return IsCurrentTackleDangerous(attackerToken, defenderToken);
    }

    private string BuildTackleFoulRiskInstruction()
    {
        if (!IsCurrentSelectedTackleFromBehind())
        {
            return " (1 is a foul; normal leniency)";
        }

        PlayerToken defender = selectedDefender != null ? selectedDefender : selectedToken;
        bool ownBoxKeeper = defender != null && defender.IsGoalKeeper && IsCurrentBallHexInOpponentPenaltyBox();
        return ownBoxKeeper ? " (1-2 are a foul; from behind — normal leniency)"
            : " (1-2 are a foul; from behind — harsh leniency)";
    }

    private string BuildGKDiveFoulRiskInstruction()
    {
        PlayerToken goalkeeper = isWaitingForGKWallDiveDecision ? gkWallDiveGoalkeeper
            : selectedDefender != null ? selectedDefender : gkWallDiveGoalkeeper;
        bool dangerous = IsCurrentTackleDangerous(ball?.GetCurrentHex()?.GetOccupyingToken(), goalkeeper);
        string range = dangerous ? "1-2 are" : "1 is";
        string foul = IsCurrentBallHexInOpponentPenaltyBox() ? "a penalty" : "a foul";
        bool harshCards = dangerous && !(goalkeeper != null && goalkeeper.IsGoalKeeper && IsCurrentBallHexInOpponentPenaltyBox());
        return $"{range} {foul}; {(harshCards ? "from behind — harsh leniency" : "normal leniency")}";
    }

    private string BuildTackleDecisionInstruction(string selectedTokenName, bool withoutMoving)
    {
        if (IsCurrentOutsideBoxGoalkeeperChallengeCandidate())
        {
            string locationText = withoutMoving ? " from there" : "";
            PlayerToken goalkeeper = selectedDefender != null ? selectedDefender : selectedToken;
            return $"Press [D] for hands with {selectedTokenName} (Saving {goalkeeper?.saving}; win/tie = straight red and free kick), "
                + $"[T] for feet (Tackling 0){locationText}, or [N] for no challenge, ";
        }

        bool isFromBehind = IsCurrentSelectedTackleFromBehind();
        string tackleText = isFromBehind
            && MatchManager.Instance != null
            && MatchManager.Instance.difficulty_level <= 2
            ? $"Press [T] to tackle FROM BEHIND with {selectedTokenName}{(withoutMoving ? " from there" : "")}"
            : $"Press [T] to tackle with {selectedTokenName}{(withoutMoving ? " from there" : "")}";

        return withoutMoving
            ? $"{tackleText}!, "
            : $"{tackleText}, or [N] to stand there without tackling, ";
    }

    private static bool TryGetAttackingDirectionForToken(
        PlayerToken token,
        out MatchManager.TeamAttackingDirection attackingDirection)
    {
        attackingDirection = MatchManager.TeamAttackingDirection.LeftToRight;
        if (token == null || MatchManager.Instance == null)
        {
            return false;
        }

        attackingDirection = token.isHomeTeam
            ? MatchManager.Instance.homeTeamDirection
            : MatchManager.Instance.awayTeamDirection;
        return true;
    }

    // Check if the clicked hex is a valid one
    public bool IsHexValidForMovement(HexCell hex)
    {
        bool isValid = hexGrid.highlightedHexes.Contains(hex);  // Check if the clicked hex is in the list of valid hexes
        if (isValid && IsThrowInProtectedDefenderDestination(selectedToken, hex))
        {
            Debug.LogWarning($"{selectedToken?.name ?? "Selected defender"} cannot move within 2 hexes of the throw-in taker.");
            return false;
        }

        // Debug.Log($"IsHexValidForMovement called for {hex.name}: {isValid}");
        if (!isValid)
        {
            if (isDribblerRunning)
            {
                Debug.Log($"{selectedToken.name} is running with the ball. Please click on a valid Hex Or Forfeit remaining Pace [X].");
            }
            else
            {
                hexGrid.ClearHighlightedHexes();  // Clear the highlights if an invalid hex is clicked
                Debug.Log("Invalid hex clicked. All highlights cleared.");
            }
        }
        return isValid;
    }

    public IEnumerator MoveTokenToHex(
        HexCell targetHex
        , PlayerToken token = null
        , bool isCalledDuringMovement = true
        , bool shouldCountForDistance = true
        , bool shouldCarryBall = true
    )
    {
        PlayerToken movingToken = token ?? selectedToken;
        if (movingToken == null)
        {
            Debug.LogError("No token selected to move.");
            yield break;
        }

        // Find the path from the current hex to the target hex
        List<HexCell> path;
        HexCell ballHex = ball.GetCurrentHex();
        // If We call this method during HP or FTP moves, find the shortest path 
        if (targetHex != ballHex && isCalledDuringMovement)
        {
            ballHex.isDefenseOccupied = true;
            path = HexGridUtils.FindPath(movingToken.GetCurrentHex(), targetHex, hexGrid);
            ballHex.isDefenseOccupied = false;
        }
        else
        {
            path = HexGridUtils.FindPath(movingToken.GetCurrentHex(), targetHex, hexGrid);
        }

        if (path == null || path.Count == 0)
        {
            if (isCalledDuringMovement) Debug.LogError("No valid path found to the target hex.");
            else Debug.LogWarning("No movement asked");
            yield break;
        }
        
        if (movingToken.IsDribbler && !isDribblerRunning && isCalledDuringMovement)
        {
            Debug.Log("isDribblerRunning set to true");
            isDribblerRunning = true;
            gkWallDiveOfferedHexes.Clear();
        }
        // Start the token movement across the hexes in the path
        yield return StartCoroutine(MoveTokenAlongPath(movingToken, path, shouldCountForDistance, shouldCarryBall));
        if (movementInterruptedByGKWallDive)
        {
            movementInterruptedByGKWallDive = false;
            yield break;
        }
        if (!isCalledDuringMovement) {yield break;}
        if (targetHex == ballHex)
        {
            Debug.Log("isDribblerRunning set to true because someone picked up the ball.");
            isDribblerRunning = true;
            gkWallDiveOfferedHexes.Clear();
        }
        ResolveMovement(targetHex, path);
    }

    public void ResolveMovement(HexCell targetHex, List<HexCell> path)
    {
        bool isMovingTokenAttacker = selectedToken.isAttacker;
        Debug.Log($"isMovingTokenAttacker: {isMovingTokenAttacker}");

        // Defender Lands on the Ball Hex
        if (!isMovingTokenAttacker && ball.GetCurrentHex() == targetHex && !MatchManager.Instance.attackHasPossession)
        {
            Debug.LogWarning("Defender picks up the loose ball");
            Debug.Log("Defender has picked up the loose ball!");
            RegisterMovedToken(selectedToken);
            ball.SetCurrentHex(targetHex);  // Move the ball to the defender's hex
            // An uncontested defensive pickup is a guaranteed recovery. Record it
            // before possession and the purposeful-touch chain change.
            PlayerToken recoveredFrom = MatchManager.Instance.LastTokenToTouchTheBallOnPurpose;
            MatchManager.Instance.gameData.gameLog.LogExpectedRecovery(
                selectedToken, 1f, connectedToken: recoveredFrom, recoveryType: "loose");
            MatchManager.Instance.gameData.gameLog.LogEvent(
                selectedToken, MatchManager.ActionType.BallRecovery,
                connectedToken: recoveredFrom, recoveryType: "loose");
            MatchManager.Instance.ChangePossession();  // Change possession to the defender's team
            MatchManager.Instance.UpdatePossessionAfterPass(targetHex);  // Update possession
            MatchManager.Instance.ApplyBallCollectionOwnership(selectedToken);
            MatchManager.Instance.ClearOffsideForLegalCollection(selectedToken, "movement_defensive_pickup");
            MatchManager.Instance.ClearHangingPass();
            PlayerToken recoveringToken = selectedToken;
            bool consumesExtraAction = committedMovementConsumesExtraAction;
            EndMovementPhase(false);
            MatchManager.Instance.currentState = MatchManager.GameState.LooseBallPickedUp;  // Update game state
            MatchManager.Instance.ResolveActionBeforeFinalThird(
                MatchManager.MatchActionKind.MovementPhase,
                () => MatchManager.Instance.BroadcastDefensiveRecoveryOutcome(recoveringToken, targetHex),
                consumesExtraAction);
            remainingDribblerPace = 0;
        }
        // Defender does not land on Ball Hex
        else if (!isMovingTokenAttacker && isMovementPhaseDef)
        {
            Debug.LogWarning("Defender does not land on Ball Hex");
            RegisterMovedToken(selectedToken);
            // If the ball is not picked up directly, check for nearby interception or tackle possibility
            // Add the condition to check if we're in the MovementPhaseDef state
            // Ensure the defender is adjacent to the attacker with the ball
            // HexCell ballHex = ball.GetCurrentHex();
            HexCell[] ballNeighbors = ballHex.GetNeighbors(hexGrid);
            // Defender lands next to the ball.
            if (ballNeighbors.Contains(selectedToken.GetCurrentHex()))
            {
                if (MatchManager.Instance.attackHasPossession)
                {
                    selectedDefender = selectedToken;  // Store the selected defender
                    if (IsOutsideBoxGoalkeeperChallengeCandidate(selectedDefender, ball.GetCurrentHex()?.GetOccupyingToken()))
                    {
                        Debug.LogWarning("Goalkeeper lands next to the dribbler outside the box. Prompt for dive, tackle, or no tackle.");
                        Debug.Log("Goalkeeper near the attacker with the ball. Waiting for tackle decision...Press [D]ive, [T]ackle with feet, or [N]o Tackle");
                    }
                    else
                    {
                        Debug.LogWarning("Defender lands next to the dribbler Prompt for Tackle or not.");
                        Debug.Log("Defender near the attacker with the ball. Waiting for tackle decision...Press [T]ackle or [N]o Tackle");
                    }
                    isWaitingForTackleDecision = true;  // Activate tackle decision listener
                }
                // Defender lands next to the ball, Intercept.
                else
                {
                    Debug.LogWarning("Defender lands next to the unpossessed ball. Intercept the ball");
                    Debug.Log(" Defender near the ball, need to try and steal ball.");
                    // Check for interceptions
                    eligibleDefenders.Clear();
                    eligibleDefenders.Add(selectedToken);
                    Debug.Log($"{selectedToken.name} can intercept");
                    defendersTriedToIntercept.AddRange(eligibleDefenders); // Mark as tried
                    StartBallInterceptionDiceRollSequence(targetHex, eligibleDefenders);
                }
            }
            else
            {
                Debug.LogWarning("Defender is not close enough to pickup or intercept. No prompt shown.");
                AdvanceMovementPhase();
            }
        }
        // Not a defensive movement Phase
        else if (!isMovementPhaseDef)
        {
            Debug.LogWarning("We are not in a Defensive Movement Phase");
            Debug.Log($"Hello from the Attacking MP, Selected Token: {selectedToken.name}, IsDribbler: {selectedToken.IsDribbler}, remainingDribblerPace: {remainingDribblerPace}");
            // Non Dribbler Moved
            if (!selectedToken.IsDribbler)
            {
                Debug.LogWarning("The selected Token is not the dribbler");
                Debug.Log("Non Dribbler Moved.");
                if (MatchManager.Instance.currentState != MatchManager.GameState.LooseBallPickedUp) // TODO: What is this?
                {
                    RegisterMovedToken(selectedToken);
                }
                AdvanceMovementPhase(); // Basic check to advance the movement phase
            }
            else if (selectedToken.IsDribbler)
            {
                if (tokenPickedUpBall)
                {
                    if (MatchManager.Instance.TryHandleOffsideCollection(selectedToken, "movement_pickup", targetHex))
                    {
                        tokenPickedUpBall = false;
                        return;
                    }

                    PlayerToken passer = MatchManager.Instance.LastTokenToTouchTheBallOnPurpose;
                    // Debug.Log($"{!string.IsNullOrEmpty(MatchManager.Instance.hangingPassType)}");
                    // Debug.Log($"{MatchManager.Instance.hangingPassType}");
                    if (!string.IsNullOrEmpty(MatchManager.Instance.hangingPassType))
                    {
                        if (MatchManager.Instance.hangingPassType == "ground")
                        {
                            MatchManager.Instance.gameData.gameLog.LogEvent(passer, MatchManager.ActionType.PassCompleted);
                            MatchManager.Instance.ClearHangingPass();
                        }
                        else if (MatchManager.Instance.hangingPassType == "aerial")
                        {
                            MatchManager.Instance.gameData.gameLog.LogEvent(passer, MatchManager.ActionType.AerialPassCompleted);
                            MatchManager.Instance.ClearHangingPass();
                        }
                    }
                    MatchManager.Instance.ApplyBallCollectionOwnership(selectedToken);
                    MatchManager.Instance.ClearOffsideForLegalCollection(selectedToken, "movement_pickup");
                }
                Debug.LogWarning("The selected Token is the dribbler");
                Debug.Log("Hello, this is a dribbler dribbling, Reducing their pace.");
                remainingDribblerPace -= path.Count; // Reduce remaining dribbler pace
                DribblerMoved1HexOrReposition();
            }
            else { Debug.LogError("How did we end up here?");}
        }
    }

    public void DribblerMoved1HexOrReposition()
    {
        if (TryHandleMovementGoal(selectedToken, allowAssist: true))
        {
            return;
        }
        
                  
        if (isDribblerRunning && !isMovementPhaseDef)
        {
            if (isNutmegInProgress)
            {
                Debug.Log($"Reducing {repositionWinner.name}'s remaining Pace by 2 due to the Nutmeg");
                // TODO: Add log for two paces
                remainingDribblerPace -=2;
                remainingDribblerPace = Mathf.Max(remainingDribblerPace, 0);
                isNutmegInProgress = false;
                nutmegVictim = null;
                if (remainingDribblerPace == 0)
                {
                    // Keep ball-carrier foul rules active for steals on the
                    // landing hex. ContinueDribblerMovement ends the turn once
                    // those interruptions (including Play On) have resolved.
                    RegisterMovedToken(repositionWinner);
                    isAwaitingHexDestination = false;
                }
            }
            // HighlightValidMovementHexes(selectedToken, 1);
            // isAwaitingHexDestination = true;
            nutmeggableDefenders = GetNutmeggableDefenders(selectedToken, hexGrid);
            Debug.Log($"remainingDribblerPace: {remainingDribblerPace}, nutmeggableDefenders: {nutmeggableDefenders.Count}");
            if (remainingDribblerPace >= 2 && nutmeggableDefenders.Count > 0)
            {
                Debug.LogWarning("Nutmeg(s) Are available to the dribbler");
                Debug.Log($"{selectedToken.name} is next to at least one Nutmeggable Defender. Click a Nutmeggable Defender or Press [N] to attempt a Nutmeg, or [X] to allow interceptions.");
                isWaitingForNutmegDecision = true;
                isAwaitingTokenSelection = false;
                isAwaitingHexDestination = false;
                RecordNutmegChoiceOffered(withoutMoving: false);
                return;
            }
            else
            {
                if (nutmeggableDefenders.Count == 0) Debug.Log("No nutmeggable defenders available");
                else if (remainingDribblerPace < 2) Debug.Log("Not enough pace to nutmeg");
                ContinueFromRejectedNutmeg();
                return;
            }
        }
        else // repositioning
        {
            Debug.Log("Dribbler repositioned after tackle");
            ContinueFromRejectedNutmeg();
        }
    }

    public void ContinueFromRejectedNutmeg()
    {
        Debug.LogWarning("ContinueFromRejectedNutmeg: Checking for Interceptions");
        if (isMovementPhaseDef)
        {
            Debug.Log($"{MatchManager.Instance.LastTokenToTouchTheBallOnPurpose.name} avoided tackle and repositioned, forcing interceptions from adjacent defenders.");
        }
        else
        {
            Debug.Log($"{selectedToken.name} Rejected the Nutmeg option, forcing interceptions from adjacent defenders.");
        }

        if (suppressNextDribblerZoiStealAfterBallPickup)
        {
            suppressNextDribblerZoiStealAfterBallPickup = false;
            nutmeggableDefenders.Clear();
            Debug.Log("Skipping ZOI steal attempts because the dribbler has just picked up a free ball, not dribbled it into a defender's ZOI.");
            if (isMovementPhaseAttack || isMovementPhase2f2)
            {
                StartCoroutine(ContinueDribblerMovement());
            }
            else
            {
                AdvanceMovementPhase();
            }
            return;
        }

        HexCell ballHex = ball.GetCurrentHex();
        eligibleDefenders = GetEligibleDefendersForInterception(ballHex);
        nutmeggableDefenders.Clear();
        Debug.Log($"eligibleDefenders.Count: {eligibleDefenders.Count}");
        if (eligibleDefenders.Count > 0)
        {
            Debug.LogWarning("There are possible Interceptions");
            Debug.Log($"Eligible defenders for interception: {string.Join(", ", eligibleDefenders.Select(d => d.name))}");
            StartBallInterceptionDiceRollSequence(selectedToken.GetCurrentHex(), eligibleDefenders);
            return; // Exit after handling interception
        }
        else
        {
            if(isMovementPhaseAttack || isMovementPhase2f2)
            {
                Debug.LogWarning("No interceptions Available, let the dribbler move if available");
                StartCoroutine(ContinueDribblerMovement());
            }
            else // defensive movement phase
            {
                AdvanceMovementPhase();
            }
        }
    }

    private IEnumerator ContinueDribblerMovement()
    {
        // nutmeggableDefenders = GetNutmeggableDefenders(selectedToken, hexGrid); // TODO: What the fuck is this doing here?
        bool isDribblerinOppPenBox = IsDribblerinOpponentPenaltyBox(selectedToken);
        if (isDribblerinOppPenBox)
        {
            Debug.Log($"{selectedToken.name} is in the opponent penalty Box. Press [S] to take a snapshot!");
            MatchManager.Instance.EnsureOffsideManager()?.EvaluateAndStore("snapshot_available");
            isWaitingForSnapshotDecision = true;
        }
        else if (isWaitingForSnapshotDecision)
        {
            Debug.Log($"{selectedToken.name} is no longer in the opponent penalty box. Snapshot is no longer available.");
            isWaitingForSnapshotDecision = false;
        }
        if (remainingDribblerPace > 0)
        {
            Debug.LogWarning($"Dribbler has {remainingDribblerPace} remaining Pace, Highlighting 1 Hex, isAwaitingHexDestination");
            isAwaitingHexDestination = true;
            HighlightValidMovementHexes(selectedToken, 1);
            yield break;
        }
        else
        {
            Debug.LogWarning($"Dribbler has 0 remaining Pace, Adding to Moved and moving Forward.");
            Debug.Log($"{selectedToken.name} has exhausted their pace. Dribbling complete.");
            Debug.Log($"isDribblerRunning set to false;");
            isDribblerRunning = false;
            isAwaitingHexDestination = false;
            hexGrid.ClearHighlightedHexes();
            RegisterMovedToken(selectedToken);
            if (isWaitingForSnapshotDecision)
            {
                while (isWaitingForSnapshotDecision)
                {
                    yield return null;  // Wait until the snapshot decision is made
                }
                // A declared shot owns the pending mover. Its outcome (including
                // an uncollected loose ball) advances MP; do not also count it here.
                if (shotManager != null && shotManager.isActivated) yield break;
            }
            AdvanceMovementPhase();
        }
    }

    public void ContinueAfterNutmegTieLooseBallReturnsToDribbler(PlayerToken dribbler)
    {
        if (dribbler == null)
        {
            Debug.LogError("Cannot continue nutmeg tie loose-ball recovery because the dribbler is null.");
            return;
        }

        selectedToken = dribbler;
        remainingDribblerPace = 0;
        isDribblerRunning = false;
        isAwaitingHexDestination = false;
        StartCoroutine(ContinueDribblerMovement());
    }

    /// <summary>Only a winner who steps away gives the other opponents a steal. Nobody steals from one who stays.</summary>
    private void HandleSuccessfulTackleRepositionOutcome(bool stepped)
    {
        selectedToken = repositionWinner;
        if (TryHandleMovementGoal(repositionWinner, allowAssist: false))
        {
            isSuccessfulTackleRepositionPending = false;
            return;
        }

        MatchManager.Instance.UpdatePossessionAfterPass(repositionWinner.GetCurrentHex());
        MatchManager.Instance.SetLastToken(repositionWinner);
        isSuccessfulTackleRepositionPending = false;

        if (stepped && TryStartPostSuccessfulTackleStealSequence())
        {
            isResolvingPostSuccessfulTackleSteals = true;
            return;
        }

        FinalizeSuccessfulTackleOutcome();
    }

    private bool TryStartPostSuccessfulTackleStealSequence()
    {
        HexCell currentBallHex = ball.GetCurrentHex();
        if (currentBallHex == null)
        {
            Debug.LogError("Cannot look for post-tackle steals because the ball hex is null.");
            return false;
        }

        eligibleDefenders = GetEligiblePostSuccessfulTackleStealers(currentBallHex);
        Debug.Log($"postSuccessfulTackleEligibleDefenders.Count: {eligibleDefenders.Count}");
        if (eligibleDefenders.Count == 0)
        {
            return false;
        }

        Debug.Log($"{repositionWinner.name} repositioned into the new defense's ZOI. Offering steal attempts from adjacent defenders.");
        StartBallInterceptionDiceRollSequence(currentBallHex, eligibleDefenders);
        return true;
    }

    private List<PlayerToken> GetEligiblePostSuccessfulTackleStealers(HexCell targetHex)
    {
        List<PlayerToken> eligibleDefs = GetAdjacentDefenders(targetHex)
            .Where(token =>
                token != repositionLoser &&
                !stunnedTokens.Contains(token) &&
                !stunnedforNext.Contains(token) &&
                !headerManager.attackerWillJump.Contains(token))
            .ToList();

        if (eligibleDefs.Count > 0)
        {
            Debug.Log($"Post-tackle steal list: {string.Join(", ", eligibleDefs.Select(d => d.name))}");
        }

        return eligibleDefs;
    }

    private void FinalizeSuccessfulTackleOutcome()
    {
        isResolvingPostSuccessfulTackleSteals = false;
        EndMovementPhase();
        MatchManager.Instance.BroadcastSuccessfulTackle();
        Debug.Log("Movement phase ended due to successful tackle.");
    }

    private bool TryHandleMovementGoal(PlayerToken scoringToken, bool allowAssist, float expectedGoal = 1f)
    {
        HexCell ballGoalHex = ball.GetCurrentHex();
        if (ballGoalHex == null || ballGoalHex.isInGoal == 0)
        {
            return false;
        }

        PlayerToken goalScorer = scoringToken != null ? scoringToken : ballGoalHex.GetOccupyingToken();
        if (goalScorer == null)
        {
            Debug.LogError("Ball entered the goal, but no scoring token could be identified.");
            return false;
        }

        if (!IsOpponentGoalForToken(goalScorer, ballGoalHex))
        {
            Debug.LogWarning($"{goalScorer.name} is on their own goal hex {ballGoalHex.coordinates}. No goal is awarded.");
            return false;
        }

        Debug.Log($"{goalScorer.name} walked or repositioned in the goal! It's a GOAL!!!!");
        if (MatchManager.Instance.LastTokenToTouchTheBallOnPurpose != goalScorer)
        {
            MatchManager.Instance.SetLastToken(goalScorer);
        }
        if (!allowAssist)
        {
            MatchManager.Instance.PreviousTokenToTouchTheBallOnPurpose = null;
        }
        MatchManager.Instance.gameData.gameLog.LogEvent(goalScorer, MatchManager.ActionType.ShotAttempt, shotType: "shot");
        MatchManager.Instance.gameData.gameLog.LogExpectedGoal(goalScorer, Mathf.Clamp01(expectedGoal), "walk-in");
        MatchManager.Instance.gameData.gameLog.LogEvent(goalScorer, MatchManager.ActionType.ShotOnTarget);
        MatchManager.Instance.gameData.gameLog.LogEvent(goalScorer, MatchManager.ActionType.GoalScored);
        // @TODO: play-stopping outcomes (goal/set piece) currently call EndMovementPhase twice
        // to fully clear both current-MP and next-MP temporary freeze state. Replace this with
        // explicit stop-play cleanup when GoalFlow owns the restart path.
        EndMovementPhase(false);
        EndMovementPhase(false);
        goalFlowManager.StartGoalFlow(goalScorer);
        return true;
    }

    private bool IsOpponentGoalForToken(PlayerToken token, HexCell goalHex)
    {
        return token != null
            && goalHex != null
            && goalHex.isInGoal != 0
            && goalHex.isInGoal == GetOpponentGoalSideForTeam(token);
    }

    private bool CanWalkIntoOpponentGoalFromCurrentHex(PlayerToken token, HexCell goalHex)
    {
        if (!IsOpponentGoalForToken(token, goalHex))
        {
            return false;
        }

        HexCell currentHex = token.GetCurrentHex();
        return IsGoalMouthEntryHex(currentHex, goalHex.isInGoal);
    }

    private bool CanDribblerWalkIntoOpponentGoal(PlayerToken token, HexCell goalHex)
    {
        return token != null
            && token.IsDribbler
            && !isMovementPhaseDef
            && token.GetCurrentHex() == ballHex
            && CanWalkIntoOpponentGoalFromCurrentHex(token, goalHex);
    }

    private bool IsGoalMouthEntryHex(HexCell hex, int goalSide)
    {
        if (hex == null || goalSide == 0)
        {
            return false;
        }

        int goalLineX = goalSide > 0 ? 18 : -18;
        return hex.coordinates.x == goalLineX
            && Mathf.Abs(hex.coordinates.z) <= 3;
    }

    private int GetOpponentGoalSideForTeam(PlayerToken token)
    {
        MatchManager.TeamAttackingDirection attackingDirection = token.isHomeTeam
            ? MatchManager.Instance.homeTeamDirection
            : MatchManager.Instance.awayTeamDirection;
        return attackingDirection == MatchManager.TeamAttackingDirection.LeftToRight ? 1 : -1;
    }

    private List<PlayerToken> GetAdjacentDefenders(HexCell targetHex)
    {
        List<PlayerToken> adjacentDefenders = new List<PlayerToken>();
        if (targetHex == null)
        {
            return adjacentDefenders;
        }

        HexCell[] neighbors = targetHex.GetNeighbors(hexGrid);
        foreach (HexCell neighbor in neighbors)
        {
            PlayerToken token = neighbor.GetOccupyingToken();
            if (token == null || !neighbor.isDefenseOccupied || adjacentDefenders.Contains(token))
            {
                continue;
            }
            adjacentDefenders.Add(token);
        }

        return adjacentDefenders;
    }

    // Coroutine to move the token one hex at a time
    private IEnumerator MoveTokenAlongPath(
        PlayerToken token
        , List<HexCell> path
        , bool shouldCountForDistance = true
        , bool shouldCarryBall = true
    )
    {
        Debug.Log($"MoveTokenAlongPath: shouldCarryBall: {shouldCarryBall}");
        using var movement = token.TrackMovement();
        isPlayerMoving = true;  // Player starts moving
        float originalY = token.transform.position.y;
        HexCell originalHex = token.GetCurrentHex();
        HexCell previousHex = originalHex;
        bool tokenStartedWithBall = ball.GetCurrentHex() == originalHex;
        bool shouldMoveBall = shouldCarryBall && tokenStartedWithBall;
        bool shouldCompressTokenStepMoves = !shouldMoveBall && path.Count > 1;

        // ⚠️ Don't do anything with the ball if the token didn't start with it
        // Let it stay wherever it already was
        if (tokenStartedWithBall && !shouldCarryBall && !ball.IsCellMoveInProgress)
        {
            // ✅ Only leave the ball if this player had it and chose not to carry it
            ball.SetCurrentHex(originalHex);
            ball.AdjustBallHeightBasedOnOccupancy();
        }

        if (previousHex != null)
        {
            // Debug.Log($"Token leaving hex: {previousHex.name}");
            previousHex.isAttackOccupied = false;
            previousHex.isDefenseOccupied = false;
            previousHex.ResetHighlight();
        }
        else
        {
            Debug.LogError("Previous hex is null. Token might not be assigned to a valid hex.");
        }
        // Nothing can happen between the hexes of a run without the ball, so an unattended match waits once for all of them.
        bool waitsOnce = GameClock.IsStepped && shouldCompressTokenStepMoves;
        if (waitsOnce)
        {
            for (float left = path.Count * GameClock.SecondsInWholeFrames(0.3f); left > 0.001f; left -= Time.deltaTime)
            {
                GameClock.SkipAhead(left);
                yield return null;
            }
        }
        // Loop through each hex in the path
        foreach (HexCell step in path)
        {
            Vector3 startPosition = token.transform.position;  // Starting position for the current hex
            Vector3 targetPosition = new Vector3(step.GetHexCenter().x, originalY, step.GetHexCenter().z);  // Target position for the next hex
            float t = 0;  // Timer for smooth transition
            float moveDuration = 0.3f;  // Duration of the movement between hexes
            // Smoothly move the token between hexes
            if (waitsOnce)
            {
                t = 1f;
                token.transform.position = targetPosition;
            }
            while (t < 1f)
            {
                t += Time.deltaTime / moveDuration;
                token.transform.position = Vector3.Lerp(startPosition, targetPosition, t);  // Interpolate the position
                // If the player is carrying the ball, move the ball alongside the player
                if (shouldMoveBall)// && ball.GetCurrentHex() == previousHex)
                {
                    // Move the ball alongside the player, keeping the correct Y offset
                    Debug.Log("MovingBall with Token");
                    Vector3 ballPosition = new Vector3(token.transform.position.x, ball.playerHeightOffset, token.transform.position.z);
                    ball.transform.position = ballPosition;  // Move the ball along with the token
                }
                GameClock.SkipAhead((1f - t) * moveDuration);
                yield return null;  // Wait for the next frame
            }
            // Update the token's hex after reaching the next hex
            SetCurrentHexForMovementPath(token, step, shouldCompressTokenStepMoves);
            // If the player is carrying the ball, move the ball along with the player
            if (shouldMoveBall) // && ball.GetCurrentHex() == previousHex)
            {
                ball.SetCurrentHex(step);  // Update ball's hex to the current step
                ball.AdjustBallHeightBasedOnOccupancy();  // Adjust ball's height
            }
            // A concurrent shot still has its source hex until the ball move completes.
            // Repositioning it from that hex here would visibly restart the shot during a GK dive.
            if (!ball.IsCellMoveInProgress) ball.AdjustBallHeightBasedOnOccupancy();
            // 🛑 CHECK IF THE BALL ENTERED THE PENALTY BOX
            if (shouldMoveBall && previousHex.isInPenaltyBox == 0 && step.isInPenaltyBox != 0 && token.IsDribbler)
            {
                Debug.Log("⚽ Ball entered penalty box during dribble! Offering GK a free move.");
                if (goalKeeperManager.ShouldGKMove(step))
                {
                    stepWaitsForGoalkeeper = true;
                    yield return StartCoroutine(goalKeeperManager.HandleGKFreeMove());
                    stepWaitsForGoalkeeper = false;
                }
            }
            if (shouldMoveBall && token.IsDribbler)
            {
                yield return StartCoroutine(TryOfferGoalkeeperWallDive(token, step));
                if (movementInterruptedByGKWallDive)
                {
                    MarkTokenCurrentHexOccupied(token);
                    isPlayerMoving = false;
                    yield break;
                }
            }
            previousHex = step;  // Set the previous hex to the current step for the next iteration
        }
        SetCurrentHexForMovementPath(token, path.Last(), shouldCompressTokenStepMoves);  // Update the token's hex to the final step
        Debug.Log($"Token arrived at hex: {path.Last().name}");
        // Mark the final hex as occupied after the token reaches the destination
        HexCell finalHex = path[path.Count - 1];
        if (shouldCompressTokenStepMoves)
        {
            MatchManager.Instance.RecordTokenPathMove(
                token,
                originalHex,
                finalHex,
                path,
                isDribble: false,
                carriedBall: shouldMoveBall,
                countedForDistance: shouldCountForDistance,
                movementType: "movement_phase_path");
        }

        if (token.isAttacker) finalHex.isAttackOccupied = true;  // Mark the target hex as occupied by an attacker
        else finalHex.isDefenseOccupied = true;  // Mark the target hex as occupied by a defender
        // Check if the player landed on the ball hex, adjust the ball height if necessary
        if (finalHex == ball.GetCurrentHex())
        {
            MatchManager.Instance.UpdatePossessionAfterPass(finalHex);
            isBallPickable = false;
        }
        if (shouldCountForDistance) {
            MatchManager.Instance.gameData.gameLog.LogEvent(
                token
                , MatchManager.ActionType.Move
                , value: path.Count
            );
        } 
        // Maybe adjust here the remainingdribblerpace?
        hexGrid.ClearHighlightedHexes();
        finalHex.ResetHighlight();
        if (!ball.IsCellMoveInProgress) ball.AdjustBallHeightBasedOnOccupancy();
        // The goalkeeper's free move runs inside a dribble step, which is still moving.
        isPlayerMoving = stepWaitsForGoalkeeper;
    }

    private void SetCurrentHexForMovementPath(PlayerToken token, HexCell hex, bool suppressStepMoveLog)
    {
        if (!suppressStepMoveLog)
        {
            token.SetCurrentHex(hex);
            return;
        }

        MatchManager.Instance.BeginTokenStepMoveLoggingSuppression();
        try
        {
            token.SetCurrentHex(hex);
        }
        finally
        {
            MatchManager.Instance.EndTokenStepMoveLoggingSuppression();
        }
    }

    private IEnumerator TryOfferGoalkeeperWallDive(PlayerToken dribbler, HexCell dribblerHex)
    {
        if (dribbler == null
            || dribblerHex == null
            || goalKeeperManager == null
            || !dribbler.IsDribbler
            || gkWallDiveOfferedHexes.Contains(dribblerHex))
        {
            yield break;
        }

        PlayerToken goalkeeper = hexGrid.GetDefendingGK();
        HexCell gkHex = goalkeeper != null ? goalkeeper.GetCurrentHex() : null;
        if (goalkeeper == null || gkHex == null || dribblerHex == gkHex)
        {
            yield break;
        }

        if (!goalKeeperManager.GetGoalkeeperWallHexes(goalkeeper, includeGoalkeeperHex: false).Contains(dribblerHex))
        {
            yield break;
        }

        gkWallDiveOfferedHexes.Add(dribblerHex);
        gkWallDiveGoalkeeper = goalkeeper;
        gkWallDiveHex = dribblerHex;
        gkWallDiveSavingPenalty = goalKeeperManager.CalculateGoalkeeperWallPenalty(goalkeeper, dribblerHex);
        isGkWallDiveSequenceActive = true;
        isWaitingForGKWallDiveDecision = true;
        isAwaitingHexDestination = false;
        hexGrid.ClearHighlightedHexes();
        Debug.Log($"{goalkeeper.name} may dive from the GK Wall at {dribblerHex.coordinates} with penalty {gkWallDiveSavingPenalty}. Press [D]ive or [N]ot.");

        while (isGkWallDiveSequenceActive)
        {
            yield return null;
        }
    }

    private void MarkTokenCurrentHexOccupied(PlayerToken token)
    {
        HexCell tokenHex = token != null ? token.GetCurrentHex() : null;
        if (tokenHex == null)
        {
            return;
        }

        if (token.isAttacker)
        {
            tokenHex.isAttackOccupied = true;
            tokenHex.isDefenseOccupied = false;
        }
        else
        {
            tokenHex.isDefenseOccupied = true;
            tokenHex.isAttackOccupied = false;
        }
    }

    private void ResetGKWallDiveState()
    {
        isWaitingForGKWallDiveDecision = false;
        isGkWallDiveInProgress = false;
        isGkWallDiveSequenceActive = false;
        gkWallDiveSavingPenalty = 0;
        gkWallDiveHex = null;
        gkWallDiveGoalkeeper = null;
        if (goalkeeperChallengeMode == GoalkeeperChallengeMode.WallDive
            || goalkeeperChallengeMode == GoalkeeperChallengeMode.OutsideBoxDive)
        {
            goalkeeperChallengeMode = GoalkeeperChallengeMode.None;
        }
    }

    public void AdvanceMovementPhase()
    {
        Debug.Log("Advancing Movement Phase");
        if (isDribblerRunning)
        {
            hexGrid.ClearHighlightedHexes();
            // Repositioning during defence does not spend the carrier's attacking move.
            if (!isMovementPhaseDef || selectedToken?.isAttacker != true)
                RegisterMovedToken(selectedToken);
            selectedToken = null;
            isDribblerRunning = false;
            isAwaitingHexDestination = false;
        }
        if (!isWaitingForInterceptionDiceRoll
            && !isWaitingForTackleDecisionWithoutMoving
            && !isWaitingForTackleDecision
            && !isWaitingForTackleRoll
            && !isWaitingForReposition
            && !isWaitingForNutmegDecision
        )
        {
            defendersTriedToIntercept.Clear();
            remainingDribblerPace = 0;
            isDribblerRunning = false;
            selectedToken = null;
            // Check for the 2f2 special phase
            if (isMovementPhase2f2)
            {
                attackersMovedIn2f2++;
                if (attackersMovedIn2f2 >= maxAttackerMovesIn2f2)
                {
                    Debug.Log("Last two attackers have moved in 2f2 phase. Ending Movement Phase.");
                    EndMovementPhase();
                    if (!IsThrowInMovementRestricted())
                    {
                        MatchManager.Instance.BroadcastSafeEndofMovementPhase();
                    }
                    return;
                }
                isAwaitingTokenSelection = true;
            }
            // Check for defender movement phase
            if (isMovementPhaseDef)
            {
                defendersMoved++;
                isAwaitingTokenSelection = true;
                if (defendersMoved >= maxDefenderMoves)
                {
                    Debug.Log("All defenders have moved. Ready for Movement Phase 2f2.");
                    hexGrid.ClearHighlightedHexes();
                    isMovementPhaseDef = false;
                    isMovementPhase2f2 = true;
                    isAwaitingHexDestination = false;
                    isAwaitingTokenSelection = true;
                    return;
                }
            }
            // Check for attacker movement phase
            if (isMovementPhaseAttack)
            {
                attackersMoved++;
                isAwaitingTokenSelection = true;
                if (attackersMoved >= maxAttackerMoves)
                {
                    Debug.Log("All attackers have moved. Switching to Defensive Movement Phase.");
                    hexGrid.ClearHighlightedHexes();
                    isMovementPhaseAttack = false;
                    isMovementPhaseDef = true;
                    isAwaitingHexDestination = false;
                    return;
                }
            }
        }
        else
        {
            Debug.LogWarning("AdvanceMovementPhase: Waiting for dice rolls or repositioning.");
        }
    }

    public void ForfeitTeamMovementPhase()
    {
        Debug.Log("Trying to Forfeit Movement.");
        if (isMovementPhase2f2)
        {
            if (isDribblerRunning)
            {
                Debug.Log($"{selectedToken.name} does not want to run with the ball any more.");
                isDribblerRunning = false;
                hexGrid.ClearHighlightedHexes();
                RegisterMovedToken(selectedToken);
                nutmeggableDefenders.Clear();
                AdvanceMovementPhase(); // End dribbler's movement
            }
            else 
            {
                Debug.Log($"No more tokens moving in 2f2 phase. Ending Movement Phase.");
                EndMovementPhase();
                if (!IsThrowInMovementRestricted())
                {
                    MatchManager.Instance.BroadcastSafeEndofMovementPhase();
                }
            }
            return;
        }
        if (isMovementPhaseDef)
        {
            List<PlayerToken> defendersInsideThrowInZone = GetThrowInDefendersWhoMustLeave();
            if (defendersInsideThrowInZone.Count > 0)
            {
                Debug.LogWarning($"Cannot forfeit defensive movement. Throw-in requires these defenders to move away from the taker: {FormatTokenNames(defendersInsideThrowInZone)}.");
                return;
            }

            Debug.Log($"No more defenders wish to move. Attack gets 2f2 move.");
            defendersMoved = maxDefenderMoves-1;
            AdvanceMovementPhase();  // Reset the movement phase
            DefensiveMovementForfeited |= !isMovementPhaseDef && isMovementPhase2f2;
            return;
        }
        if (isMovementPhaseAttack)
        {
            if (isDribblerRunning)
            {
                Debug.Log($"{selectedToken.name} does not want to run with the ball any more.");
                isDribblerRunning = false;
                hexGrid.ClearHighlightedHexes();
                RegisterMovedToken(selectedToken);
                AdvanceMovementPhase(); // End dribbler's movement
            }
            else
            {
                Debug.Log($"No more Attackers wish to move. Defence's turn to move up to 5 tokens.");
                attackersMoved = maxAttackerMoves-1;
                AdvanceMovementPhase();  // Reset the movement phase
                AttackingMovementForfeited |= !isMovementPhaseAttack && isMovementPhaseDef;
            }
            return;
        }
    }
    
    private List<PlayerToken> CollectEligibleDefendersForInterception(HexCell targetHex, bool logResults)
    {
        if (logResults)
        {
            Debug.Log("Calculating Eligible Defenders for Interception");
        }

        List<PlayerToken> eligibleDefs = GetAdjacentDefenders(targetHex)
            .Where(token =>
                (nutmeggableDefenders == null || nutmeggableDefenders.Count == 0 || nutmeggableDefenders.Contains(token)) &&
                !defendersTriedToIntercept.Contains(token) && // has not already tried to intercept during the dribblers movement
                !headerManager.defenderWillJump.Contains(token) && // has not jumped in previous Header Challenge
                !stunnedTokens.Contains(token) && // ignore nutmegged defenders may cause problems in Loose ball.
                !stunnedforNext.Contains(token) &&
                !headerManager.attackerWillJump.Contains(token) && // wtf is this? we are looking for defenders.
                // if we are in MPDef, get only not moved, if in MP2f2, get all
                (!movedTokens.Contains(token) || isMovementPhase2f2))
            .ToList();
        if (logResults && eligibleDefs.Count() > 0) {Debug.Log($"Interception List: {string.Join(", ", eligibleDefs.Select(d => d.name))}");}
        return eligibleDefs;
    }

    /// <summary>
    /// Read-only counterpart of the live movement interception filter. The
    /// supplied set represents defenders who already attempted a steal earlier
    /// on the hypothetical dribble route.
    /// </summary>
    public IReadOnlyList<PlayerToken> GetMovementInterceptorsForPreview(
        HexCell targetHex,
        System.Collections.Generic.ISet<PlayerToken> defendersAlreadyTried)
    {
        if (targetHex == null)
        {
            return System.Array.Empty<PlayerToken>();
        }

        return GetAdjacentDefenders(targetHex)
            .Where(token =>
                token != null
                && (defendersAlreadyTried == null || !defendersAlreadyTried.Contains(token))
                && (headerManager == null || !headerManager.defenderWillJump.Contains(token))
                && !stunnedTokens.Contains(token)
                && !stunnedforNext.Contains(token)
                && (headerManager == null || !headerManager.attackerWillJump.Contains(token))
                && (!movedTokens.Contains(token) || isMovementPhase2f2))
            .ToList();
    }

    private List<PlayerToken> GetEligibleDefendersForInterception(HexCell targetHex)
    {
        return CollectEligibleDefendersForInterception(targetHex, true);
    }

    private void StartBallInterceptionDiceRollSequence(HexCell targetHex, List<PlayerToken> eligibleDefenders)
    {
        if (eligibleDefenders == null || eligibleDefenders.Count == 0)
        {
            Debug.LogError("No eligible defenders for interception. Interception sequence aborted.");
            return;
        }
        selectedDefender = eligibleDefenders[0];
        if (selectedDefender == null)
        {
            Debug.LogError("Failed to assign a valid defender from the eligible defenders list.");
            return;
        }
        Debug.Log($"Selected defender for interception: {selectedDefender.name}. Press R to roll...");
        isAwaitingTokenSelection = false;
        isAwaitingHexDestination = false;
        isWaitingForSnapshotDecision = false;
        isWaitingForNutmegDecision = false;
        isWaitingForNutmegDecisionWithoutMoving = false;
        lookingForNutmegVictim = false;
        // Set the flag to wait for interception dice roll
        isWaitingForInterceptionDiceRoll = true;
        SingleRollResolutionPresentation.Recovery(this, () => isWaitingForInterceptionDiceRoll,
            selectedDefender, "Recovery Attempt", false, 6, isDribblerRunning ? FOUL_THRESHOLD : 0, IsCurrentBallHexInOpponentPenaltyBox());
    }

    public IEnumerator PerformBallInterceptionDiceRoll(int? rigroll = null)
    {
        RollInputOverride? rollOverride = rigroll.HasValue
            ? new RollInputOverride
            {
                hasOverride = true,
                roll = rigroll.Value,
                isJackpot = false
            }
            : null;
        yield return StartCoroutine(PerformBallInterceptionDiceRoll(rollOverride));
    }

    public IEnumerator PerformBallInterceptionDiceRoll(RollInputOverride rollOverride)
    {
        yield return StartCoroutine(PerformBallInterceptionDiceRoll((RollInputOverride?)rollOverride));
    }

    private IEnumerator PerformBallInterceptionDiceRoll(RollInputOverride? rollOverride)
    {
        int version=duelPresentationVersion;
        Debug.Log("PerformBallInterceptionDiceRoll Runs");
        if (selectedDefender != null)
        {
            PlayerToken ballCarrier = MatchManager.Instance.LastTokenToTouchTheBallOnPurpose;
            if (ballCarrier == null || ballCarrier == selectedDefender)
            {
                ballCarrier = selectedToken != selectedDefender ? selectedToken : null;
            }
            if (ballCarrier == null)
            {
                ballCarrier = ball.GetCurrentHex()?.GetOccupyingToken();
            }
            if (ballCarrier == selectedDefender)
            {
                ballCarrier = null;
            }
            GameplayDiceRollResult interceptionRoll = MatchManager.Instance.ResolveGameplayDiceRoll(
                "movement_ball_interception",
                rollOverride,
                actor: selectedDefender,
                relatedToken: ballCarrier,
                sourceHex: selectedDefender.GetCurrentHex(),
                targetHex: ball.GetCurrentHex(),
                jackpotEnabled: false,
                details: new Dictionary<string, string>
                {
                    ["defenderTackling"] = selectedDefender.tackling.ToString(),
                    ["isDribblerRunning"] = isDribblerRunning.ToString()
                });
            int diceRoll = interceptionRoll.roll;
            // Debug.Log($"Dice roll by defender at {selectedDefender.GetCurrentHex().coordinates}: {diceRoll}");
            isWaitingForInterceptionDiceRoll = false;

            // Get the defender's tackling attribute
            int defenderTackling = selectedDefender.tackling;
            Debug.Log($"Defender: {selectedDefender.name}, Tackling: {defenderTackling}, Dice Roll: {diceRoll}");
            MatchManager.Instance.gameData.gameLog.LogExpectedRecovery(
                selectedDefender,
                ExpectedStatsCalculator.CalculateRecoveryProbability(selectedDefender),
                ballCarrier,
                "steal");
            MatchManager.Instance.gameData.gameLog.LogEvent(selectedDefender, MatchManager.ActionType.InterceptionAttempt);

            bool foul = isDribblerRunning && diceRoll <= FOUL_THRESHOLD;
            bool recovered = diceRoll == 6 || diceRoll + defenderTackling >= INTERCEPTION_THRESHOLD;
            if (foul)
                GameplayAudioEvents.PublishIncident(MatchManager.Instance, GameplayAudioEvents.IncidentKind.Foul, selectedDefender.isHomeTeam);
            yield return SingleRollResolutionPresentation.Resolve(this, interceptionRoll,
                foul ? (IsCurrentBallHexInOpponentPenaltyBox() ? "PENALTY!" : "FOUL")
                    : recovered ? "BALL RECOVERED" : "RECOVERY FAILED", continueWithFoulChecks: foul);
            if(version!=duelPresentationVersion || !isActivated)yield break;
            // Check if there was a foul
            if (foul)
            {
                Debug.Log("Defender committed a foul.");
                MatchEventAnnouncements.Publish(MatchBannerEvent.Foul, ballCarrier != null ? ballCarrier.playerName : string.Empty);
                eligibleDefenders.Remove(selectedDefender);
                defendersTriedToIntercept.Add(selectedDefender);
                needsReposition = false;
                isDribblerRunning = false;
                yield return StartCoroutine(HandleFoulProcess(selectedToken, selectedDefender));
            }
            // Check interception condition: either roll a 6 or roll + tackling >= 10
            else if (recovered)
            {
                // Defender successfully intercepts the ball
                Debug.Log($"Ball intercepted by {selectedDefender.name} at {selectedDefender.GetCurrentHex().coordinates}!");
                isResolvingPreNutmegSteals = false;
                MatchManager.Instance.gameData.gameLog.LogEvent(
                    selectedDefender,
                    MatchManager.ActionType.InterceptionSuccess,
                    recoveryType: "steal",
                    connectedToken: ballCarrier);
                MatchManager.Instance.ApplyBallCollectionOwnership(selectedDefender);
                StartCoroutine(HandleBallInterception(selectedDefender.GetCurrentHex()));
                ResetBallInterceptionDiceRolls();
            }
            else
            {
                Debug.Log($"{selectedDefender.name} at {selectedDefender.GetCurrentHex().coordinates} failed to intercept.");
                GameplayAudioEvents.PublishIncident(MatchManager.Instance, GameplayAudioEvents.IncidentKind.DuelLost, selectedDefender.isHomeTeam);
                // Move to the next defender, if any
                eligibleDefenders.Remove(selectedDefender);
                defendersTriedToIntercept.Add(selectedDefender);
                ContinueAfterFailedSteal();
            }
        }
        else
        {
            Debug.LogError("selectedDefender is null during dice roll.");
        }
    }

    // A foul followed by Play On consumes the same attempt as a missed steal.
    // Keep the reserved nutmeg victim and remaining queue across foul checks.
    private void ContinueAfterFailedSteal()
    {
        if (eligibleDefenders.Count > 0)
        {
            selectedDefender = eligibleDefenders[0];  // Move to the next defender
            isWaitingForInterceptionDiceRoll = true;
            SingleRollResolutionPresentation.Recovery(this, () => isWaitingForInterceptionDiceRoll,
                selectedDefender, "Recovery Attempt", false, 6, isDribblerRunning ? FOUL_THRESHOLD : 0, IsCurrentBallHexInOpponentPenaltyBox());
            Debug.Log($"Selected defender for interception: {selectedDefender.name}. Press R to roll...");
        }
        else if (isResolvingPostSuccessfulTackleSteals)
        {
            Debug.Log("No more post-tackle steal attempts remain. Completing successful tackle flow.");
            FinalizeSuccessfulTackleOutcome();
        }
        else if (isResolvingPreNutmegSteals)
        {
            Debug.Log("No more pre-nutmeg steal attempts remain. Starting the nutmeg challenge.");
            ResetBallInterceptionDiceRolls();
            StartNutmegProcess();
        }
        else if (isDribblerRunning && !isMovementPhaseDef)
        {
            Debug.Log("No more defenders to roll.");
            StartCoroutine(ContinueDribblerMovement());
        }
        else
        {
            AdvanceMovementPhase();
        }
    }

    private IEnumerator HandleBallInterception(HexCell defenderHex)
    {
        PlayerToken recoveringToken = defenderHex != null ? defenderHex.GetOccupyingToken() : selectedDefender;
        MatchManager.Instance.ChangePossession();
        yield return StartCoroutine(groundBallManager.HandleGroundBallMovement(defenderHex));
        MatchManager.Instance.UpdatePossessionAfterPass(defenderHex);  // Update possession
        bool consumesExtraAction = committedMovementConsumesExtraAction;
        EndMovementPhase(false);
        MatchManager.Instance.ResolveActionBeforeFinalThird(
            MatchManager.MatchActionKind.MovementPhase,
            () => MatchManager.Instance.BroadcastDefensiveRecoveryOutcome(recoveringToken, defenderHex),
            consumesExtraAction);
    }

    public void PerformTackleDiceRoll(bool isDefender, int? rigroll = null)
    {
        RollInputOverride? rollOverride = rigroll.HasValue
            ? new RollInputOverride
            {
                hasOverride = true,
                roll = rigroll.Value,
                isJackpot = false
            }
            : null;
        PerformTackleDiceRollInternal(isDefender, rollOverride);
    }

    public void PerformTackleDiceRoll(bool isDefender, RollInputOverride rollOverride)
    {
        PerformTackleDiceRollInternal(isDefender, rollOverride);
    }

    private void PerformTackleDiceRollInternal(bool isDefender, RollInputOverride? rollOverride)
    {
        PlayerToken attackerToken = ball.GetCurrentHex()?.GetOccupyingToken();
        PlayerToken rollingToken = isDefender ? (isNutmegInProgress ? nutmegVictim : selectedDefender) : attackerToken;
        if (isDefender) groundLuckContestId = Guid.NewGuid().ToString("N");
        PlayerToken luckDefender = isNutmegInProgress ? nutmegVictim : selectedDefender;
        GameplayDiceRollResult tackleRoll = MatchManager.Instance.ResolveGameplayDiceRoll(
            isDefender ? "movement_tackle_defender" : "movement_tackle_attacker",
            rollOverride,
            actor: rollingToken,
            relatedToken: isDefender ? attackerToken : selectedDefender,
            sourceHex: rollingToken != null ? rollingToken.GetCurrentHex() : null,
            targetHex: ball.GetCurrentHex(),
            details: new Dictionary<string, string>
            {
                ["isNutmeg"] = isNutmegInProgress.ToString(),
                ["isGkWallDive"] = (goalkeeperChallengeMode == GoalkeeperChallengeMode.WallDive).ToString(),
                ["goalkeeperChallengeMode"] = goalkeeperChallengeMode.ToString()
            },
            luckModel: GameplayLuckModel.GroundDuel(groundLuckContestId, attackerToken,
                GetDefenderGroundDuelSkill(luckDefender),
                (isNutmegInProgress ? 1 : 0) + (IsGoalkeeperDiveChallengeInProgress() ? gkWallDiveSavingPenalty : 0),
                IsCurrentTackleDangerous(attackerToken, luckDefender) ? 2 : FOUL_THRESHOLD,
                CurrentGroundDuelPresentation == GroundDuelPresentationKind.OutsideBoxHands));
        int diceRoll = tackleRoll.isJackpot ? 50 : tackleRoll.roll;
        
        // Random
        if (isDefender)
        {
            defenderDiceRoll = diceRoll;
            tackleDefenderRolled = true;
            int foulThreshold = IsCurrentTackleDangerous(attackerToken, rollingToken) ? 2 : FOUL_THRESHOLD;
            if (rollingToken != null && diceRoll <= foulThreshold)
                GameplayAudioEvents.PublishIncident(MatchManager.Instance, GameplayAudioEvents.IncidentKind.Foul, rollingToken.isHomeTeam);
            activeDuelPanel?.ShowDuelRoll(true, tackleRoll);
            if (diceRoll == 50) Debug.Log($"Defender rolled A JACKPOT!!!");
            else Debug.Log($"Defender rolled: {defenderDiceRoll}. Now it's the attacker's turn.");
        }
        else
        {
            attackerDiceRoll = diceRoll;
            tackleAttackerRolled = true;
            activeDuelPanel?.ShowDuelRoll(false, tackleRoll);
            if (diceRoll == 50) Debug.Log($"Attacker rolled A JACKPOT!!!");
            else Debug.Log($"Attacker rolled: {attackerDiceRoll}. Comparing results...");
            StartCoroutine(CompareTackleRolls());  // Compare the rolls after both rolls are complete
        }
    }

    private int GetDefenderGroundDuelSkill(PlayerToken defender)
    {
        if (defender == null)
        {
            return 0;
        }

        if (IsGoalkeeperDiveChallengeInProgress())
        {
            return defender.saving;
        }

        if (IsOutsideBoxGoalkeeperFootTackleInProgress())
        {
            return 0;
        }

        return defender.tackling;
    }

    private string GetDefenderGroundDuelSkillLabel(PlayerToken defender)
    {
        return $"{GetDefenderGroundDuelAttribute(defender)}: {(defender != null ? GetDefenderGroundDuelSkill(defender).ToString() : "?")}";
    }

    private string GetDefenderGroundDuelAttribute(PlayerToken defender)
    {
        // Ordinary keeper tackles retain the legacy effective tackling value (initialized from Saving).
        // Label that value correctly without changing resolution or expected-stat calculations.
        bool ownBox = defender != null && defender.IsGoalKeeper && goalKeeperManager != null
            && goalKeeperManager.IsGoalkeeperOwnPenaltyHex(defender, ball.GetCurrentHex());
        return IsGoalkeeperDiveChallengeInProgress() || ownBox ? "Saving" : "Tackling";
    }

    private GroundDuelPresentationKind CurrentGroundDuelPresentation => goalkeeperChallengeMode switch
    {
        GoalkeeperChallengeMode.OutsideBoxDive => GroundDuelPresentationKind.OutsideBoxHands,
        GoalkeeperChallengeMode.OutsideBoxFootTackle => GroundDuelPresentationKind.OutsideBoxFeet,
        GoalkeeperChallengeMode.WallDive => GroundDuelPresentationKind.GoalkeeperDive,
        _ => GroundDuelPresentationKind.Tackle
    };

    private IEnumerator CompareTackleRolls()
    {
        ResetTacklePhase();  // Reset tackle phase after handling results
        // Ensure selected tokens are valid
        if (isNutmegInProgress)
        {
            Debug.Log("This is a nutmeg attempt");
            selectedDefender = nutmegVictim;
        }
        if (selectedDefender == null)
        {
            Debug.LogError("Error: Defender token is not set!");
            yield break;
        }
        PlayerToken attackerToken = ball.GetCurrentHex()?.GetOccupyingToken();
        if (attackerToken == null)
        {
            Debug.LogError("Error: No attacker token found on the ball's hex!");
            yield break;
        }
        // GK Wall Dive uses saving against dribbling; normal tackle/nutmeg uses tackling.
        int defenderTackling = GetDefenderGroundDuelSkill(selectedDefender);
        int defenderSkill = defenderTackling;
        int attackerDribbling = attackerToken.dribbling;
        int defenderModifier = (isNutmegInProgress ? 1 : 0) + (IsGoalkeeperDiveChallengeInProgress() ? gkWallDiveSavingPenalty : 0);
        int defenderTotalScore = GameplayScore.Total(defenderSkill, defenderDiceRoll, defenderModifier);
        int attackerTotalScore = GameplayScore.Total(attackerToken.dribbling, attackerDiceRoll);

        Debug.Log($"Defender Name: {selectedDefender.name} with {GetDefenderGroundDuelSkillLabel(selectedDefender)}, Attacker: {attackerToken.name} with Dribbling: {attackerDribbling}");
        bool isDangerousTackle = IsCurrentTackleDangerous(attackerToken, selectedDefender);
        int foulThreshold = isDangerousTackle ? 2 : FOUL_THRESHOLD;
        pendingDangerousTackleFoul = false;
        if (defenderDiceRoll <= foulThreshold)
        {
            MatchManager.Instance.gameData.gameLog.LogEvent(
                attackerToken,
                MatchManager.ActionType.GroundDuelWon,
                connectedToken: selectedDefender,
                tackleType: "foul");
            activeDuelPanel?.ShowOutcome(IsCurrentBallHexInOpponentPenaltyBox()
                ? "PENALTY!" : "FOUL — tackler committed a foul");
            pendingDangerousTackleFoul = isDangerousTackle;
            Debug.Log(isDangerousTackle
                ? "Defender committed a foul from a dangerous tackling position."
                : "Defender committed a foul.");
            if (IsGoalkeeperDiveChallengeInProgress())
            {
                movementInterruptedByGKWallDive = true;
                MarkTokenCurrentHexOccupied(attackerToken);
                ResetGKWallDiveState();
            }
            else
            {
                goalkeeperChallengeMode = GoalkeeperChallengeMode.None;
            }
            needsReposition = true;
            isDribblerRunning = false;
            // If the nutmeg challenge results in a free-kick and attacker chooses to take it, the attacker does not get
            // through the defender and the free kick is taken from the Hex where the attacker started the nutmeg attampt.
            yield return StartCoroutine(HandleFoulProcess(attackerToken, selectedDefender));
            yield break;  // End tackle resolution as the foul process takes over
        }
        if (activeDuelPanel != null && activeDuelPanel.IsOpen)
        {
            int version = duelPresentationVersion;
            activeDuelPanel.ShowOutcome(DuelRollGuidance.Outcome(defenderTotalScore, attackerTotalScore, CurrentGroundDuelPresentation));
            // A tied outfield duel expands into the loose-ball manager's rolls instead of closing.
            bool continueWithScatter = defenderTotalScore == attackerTotalScore
                && !IsGoalkeeperDiveChallengeInProgress();
            if (continueWithScatter)
            {
                // A tie is an immediate continuation, even if the authored expansion is unavailable.
                if (!activeDuelPanel.PrepareScatterContinuation(this, looseBallManager))
                    activeDuelPanel.Cancel(this);
            }
            else
            {
                yield return activeDuelPanel.WaitForDismissal();
                if (version != duelPresentationVersion) yield break;
            }
            activeDuelPanel = null;
        }
        if (IsGoalkeeperDiveChallengeInProgress())
        {
            yield return StartCoroutine(ResolveGKWallDiveDuel(attackerToken, defenderTotalScore, attackerTotalScore));
            yield break;
        }
        bool wasOutsideBoxGoalkeeperFootTackle = IsOutsideBoxGoalkeeperFootTackleInProgress();
        if (wasOutsideBoxGoalkeeperFootTackle)
        {
            goalkeeperChallengeMode = GoalkeeperChallengeMode.None;
        }
        if (defenderTotalScore > attackerTotalScore)
        {
            if (defenderTotalScore == 50) Debug.Log($"Tackle failed! {selectedDefender.name} Rolled a JACKPOT!! Attacker {attackerToken.name}'s Roll({attackerDiceRoll})+Dribbling({attackerDribbling}) = {attackerTotalScore} is left helpless and loses possession of the ball.");
            else Debug.Log($"Tackle succeeded! {selectedDefender.name} Roll({defenderDiceRoll})+Tackling({defenderTackling})" + (isNutmegInProgress ? "+Nutmeg bonus(1)" : "")+ $"={defenderTotalScore} beats {attackerToken.name}'s Roll({attackerDiceRoll})+Dribbling({attackerDribbling}) = {attackerTotalScore}, and wins possession of the ball.");
            MatchManager.Instance.gameData.gameLog.LogEvent(
                selectedDefender,
                MatchManager.ActionType.GroundDuelWon,
                connectedToken: attackerToken,
                tackleType: "successful");
            MatchManager.Instance.gameData.gameLog.LogEvent(
                selectedDefender,
                MatchManager.ActionType.BallRecovery,
                connectedToken: attackerToken,
                recoveryType: "tackle");
            if (isNutmegInProgress)
            {
                Debug.Log($"{attackerToken.name} will be stunned in next Movement Phase");
                stunnedforNext.Add(attackerToken);
                // DO NOT Set it to true
            }
            repositionWinner = selectedDefender;
            repositionLoser = attackerToken;
            isDribblerRunning  = false;
            remainingDribblerPace = 0;
            isSuccessfulTackleRepositionPending = true;
            // Recovery is decided before the attraction/reposition. This makes
            // the previous attacking GK the defending GK for any box entry.
            MatchManager.Instance.ChangePossession();
            MatchManager.Instance.ApplyBallCollectionOwnership(repositionWinner);
            yield return StartCoroutine(groundBallManager.HandleGroundBallMovement(repositionWinner.GetCurrentHex()));
            Debug.Log($"{repositionWinner.name} can reposition!");
            HexCell wonAt = repositionWinner.GetCurrentHex();
            yield return StartCoroutine(HandlePostTackleReposition());
            if (isNutmegInProgress)
            {
                nutmegVictim = null;
                isNutmegInProgress = false;
            }
            HandleSuccessfulTackleRepositionOutcome(repositionWinner.GetCurrentHex() != wonAt);
            yield break;
        }
        else if (defenderTotalScore < attackerTotalScore)
        {
            // Defender Loses and gets stunned
            if (attackerTotalScore == 50) Debug.Log($"{attackerToken.name} rolled A JACKPOT!!! {selectedDefender.name} Roll({defenderDiceRoll})+Tackling({defenderTackling})" + (isNutmegInProgress ? "+Nutmeg bonus(1)" : "")+ $"={defenderTotalScore}. {attackerToken.name} retains possession of the ball.");
            else Debug.Log($"Tackle failed! {selectedDefender.name} Roll({defenderDiceRoll})+Tackling({defenderTackling})" + (isNutmegInProgress ? "+Nutmeg bonus(1)" : "")+ $"={defenderTotalScore} loses to {attackerToken.name}'s Roll({attackerDiceRoll})+Dribbling({attackerDribbling}) = {attackerTotalScore}, who retains possession of the ball.");
            MatchManager.Instance.gameData.gameLog.LogEvent(
                attackerToken,
                MatchManager.ActionType.GroundDuelWon,
                connectedToken: selectedDefender,
                tackleType: isNutmegInProgress ? "nutmeg" : "keep");
            yield return StartCoroutine(PrepareAttackerReposition(attackerToken));
        }
        else if (defenderTotalScore == attackerTotalScore)
        {
            if (defenderTotalScore == 50) Debug.Log("Oh, my! A DOUBLE JACKPOT!! Loose Ball situation from the defender");
            else Debug.Log($"{selectedDefender.name} Roll({defenderDiceRoll})+Tackling({defenderTackling})" + (isNutmegInProgress ? "+Nutmeg bonus(1)" : "")+ $"={defenderTotalScore} is equal to {attackerToken.name}'s Roll({attackerDiceRoll})+Dribbling({attackerDribbling}) = {attackerTotalScore}. Tackle results in a tie. Loose ball situation from the defender Hex.");
            isDribblerRunning = false;
            isNutmegInProgress = false;
            nutmegVictim = null;
            remainingDribblerPace = 0;
            // A defensive tackle cannot spend the carrier's attacking move.
            if (!isMovementPhaseDef)
                RegisterMovedToken(attackerToken);
            StartCoroutine(looseBallManager.ResolveLooseBall(selectedDefender, LooseBallSourceType.GroundDeflection,
                presentationContext: LooseBallPresentationContext.GroundDuelResolution));
            // No further handling from here, LooseBallManager needs to handle everything from here on.
        }
    }

    private IEnumerator ResolveGKWallDiveDuel(PlayerToken attackerToken, int defenderTotalScore, int attackerTotalScore)
    {
        PlayerToken goalkeeper = selectedDefender;
        HexCell diveHex = gkWallDiveHex != null ? gkWallDiveHex : attackerToken?.GetCurrentHex();
        int appliedPenalty = gkWallDiveSavingPenalty;

        if (goalkeeper == null || attackerToken == null || diveHex == null)
        {
            Debug.LogError("Cannot resolve GK Wall Dive because goalkeeper, attacker, or dive hex is missing.");
            movementInterruptedByGKWallDive = true;
            ResetGKWallDiveState();
            yield break;
        }

        if (defenderTotalScore > attackerTotalScore)
        {
            if (IsOutsideBoxGoalkeeperDiveInProgress())
            {
                yield return StartCoroutine(ResolveOutsideBoxGoalkeeperHandball(attackerToken, goalkeeper, diveHex));
                yield break;
            }

            Debug.Log($"{goalkeeper.name} wins the GK Wall Dive at {diveHex.coordinates} with saving penalty {appliedPenalty}. Save and Hold.");
            MatchManager.Instance.gameData.gameLog.LogEvent(
                goalkeeper,
                MatchManager.ActionType.GroundDuelWon,
                connectedToken: attackerToken,
                tackleType: "gk wall dive");
            MatchManager.Instance.gameData.gameLog.LogEvent(goalkeeper, MatchManager.ActionType.SaveAttempt);
            MarkTokenCurrentHexOccupied(attackerToken);
            isDribblerRunning = false;
            remainingDribblerPace = 0;
            movementInterruptedByGKWallDive = true;
            ResetGKWallDiveState();
            yield return StartCoroutine(goalKeeperManager.ResolveGoalkeeperSaveAndHold(
                goalkeeper,
                diveHex,
                "gkWallDive"));
            yield break;
        }

        if (defenderTotalScore == attackerTotalScore)
        {
            if (IsOutsideBoxGoalkeeperDiveInProgress())
            {
                yield return StartCoroutine(ResolveOutsideBoxGoalkeeperHandball(attackerToken, goalkeeper, diveHex));
                yield break;
            }

            Debug.Log($"{goalkeeper.name} ties the dribbler on the GK Wall Dive. Loose Ball from the defending GK without moving tokens.");
            MarkTokenCurrentHexOccupied(attackerToken);
            isDribblerRunning = false;
            remainingDribblerPace = 0;
            movementInterruptedByGKWallDive = true;
            ResetGKWallDiveState();
            StartCoroutine(looseBallManager.ResolveLooseBall(goalkeeper, LooseBallSourceType.GroundDeflection, allowGKBoxMove: false));
            yield break;
        }

        if (IsOutsideBoxGoalkeeperDiveInProgress())
        {
            Debug.Log($"{attackerToken.name} beats {goalkeeper.name}'s outside-box GK dive and can reposition.");
            MatchManager.Instance.gameData.gameLog.LogEvent(
                attackerToken,
                MatchManager.ActionType.GroundDuelWon,
                connectedToken: goalkeeper,
                tackleType: "outside box gk dive keep");
            ResetGKWallDiveState();
            yield return StartCoroutine(PrepareAttackerReposition(attackerToken));
            yield break;
        }

        Debug.Log($"{attackerToken.name} beats {goalkeeper.name}'s GK Wall Dive and continues dribbling.");
        MatchManager.Instance.gameData.gameLog.LogEvent(
            attackerToken,
            MatchManager.ActionType.GroundDuelWon,
            connectedToken: goalkeeper,
            tackleType: "gk wall dive keep");
        ResetGKWallDiveState();
    }

    private IEnumerator ResolveOutsideBoxGoalkeeperHandball(PlayerToken attackerToken, PlayerToken goalkeeper, HexCell foulHex)
    {
        if (attackerToken == null || goalkeeper == null)
        {
            Debug.LogError("Cannot resolve outside-box GK handball because attacker or goalkeeper is missing.");
            ResetGKWallDiveState();
            yield break;
        }

        foulHex ??= attackerToken.GetCurrentHex();
        GameplayAudioEvents.PublishIncident(MatchManager.Instance, GameplayAudioEvents.IncidentKind.Foul, goalkeeper.isHomeTeam);
        MatchEventAnnouncements.Publish(MatchBannerEvent.Foul, attackerToken.playerName);
        Debug.Log($"{goalkeeper.name} touches the ball with hands outside the penalty box at {foulHex?.coordinates.ToString() ?? "<unknown>"}. Forced free kick and straight red card.");
        selectedDefender = goalkeeper;
        MarkTokenCurrentHexOccupied(attackerToken);
        isDribblerRunning = false;
        remainingDribblerPace = 0;
        movementInterruptedByGKWallDive = true;
        if (foulHex != null)
        {
            ball.PlaceAtCell(foulHex);
        }

        ResetGKWallDiveState();
        pendingFoulIsPenalty = false;
        pendingDangerousTackleFoul = false;
        pendingAutomaticTakeFoulAfterInjury = false;
        pendingFreeKickRestartSpot = foulHex;
        isWaitingForYellowCardRoll = false;
        isWaitingForInjuryRoll = false;
        isWaitingForFoulDecision = false;
        SendOffSelectedDefender(attackerToken);
        TakeFreeKick();
        yield return null;
    }

    private IEnumerator PrepareAttackerReposition(PlayerToken attackerToken)
    {
        if (isMovementPhase2f2)
        {
            Debug.Log($"{selectedDefender.name} will be stunned in the next Movement Phase");
            stunnedforNext.Add(selectedDefender);
        }
        else if (isMovementPhaseAttack)
        {
            Debug.Log($"{selectedDefender.name} will be stunned in the Defensive Part of the Movement Phase");
            stunnedTokens.Add(selectedDefender);
        }
        Debug.Log($"{attackerToken.name} can reposition!");
        repositionWinner = attackerToken;
        repositionLoser = selectedDefender;
        yield return StartCoroutine(HandlePostTackleReposition());
        // DribblerMoved1HexOrReposition clears the completed nutmeg before
        // offering the next choice. This coroutine can resume after that next
        // nutmeg has started, so it must not clear the new victim here.
    }
    
    private List<HexCell> FindRepositionHexes()
    {
        HexCell loserHex = repositionLoser.GetCurrentHex();
        HexCell[] repositionHexesArray = loserHex.GetNeighbors(hexGrid);
        repositionHexes = new List<HexCell>(repositionHexesArray); // Convert array to list
        repositionHexes = repositionHexes
            .Where(hex => hex != loserHex
                && !hex.isDefenseOccupied
                && !hex.isAttackOccupied
                && (hex.isInGoal == 0 || CanWalkIntoOpponentGoalFromCurrentHex(repositionWinner, hex)))
            .ToList();
        return repositionHexes;
    }

    private IEnumerator HandlePostTackleReposition()
    {
        // Get the loser's hex and neighboring hexes
        FindRepositionHexes();
        if (isNutmegInProgress && !isSuccessfulTackleRepositionPending)
        {
            Debug.Log($"{repositionWinner.name} won the nutmeg tackle and is repositioning around {repositionLoser.name}. Click a Highlighted Hex to move there.");
            // @TODO: What if defense wins?
            HexCell winnerHex = repositionWinner.GetCurrentHex();
            HexCell[] nutmegHexesArray = winnerHex.GetNeighbors(hexGrid);
            List<HexCell> nutmegUnavailable = new List<HexCell>(nutmegHexesArray); // Convert array to list
            repositionHexes.RemoveAll(thomas => nutmegUnavailable.Contains(thomas));
            // isNutmegInProgress = false;
        }
        else 
        {
            Debug.Log($"{repositionWinner.name} won the tackle and is repositioning around {repositionLoser.name}. Click a Highlighted Hex to move there or Press X to stay put.");
        }
        // Highlight repositioning options
        hoveredRepositionHex = null;
        RefreshRepositionHighlights();
        isWaitingForReposition = true;
        while (isWaitingForReposition)
        {
            yield return null;
        }
    }

    private void RefreshRepositionHighlights()
    {
        if (IsResolvingReposition) return;
        foreach (HexCell hex in repositionHexes)
        {
            if (hex == null || hex.isDefenseOccupied || hex.isAttackOccupied)
            {
                continue;
            }

            string hoverReason = hoveredRepositionHex == hex ? "MovementDestinationHover" : null;
            if (hex.isInGoal != 0)
            {
                hex.HighlightRaisedGoalTarget("MovementGoal", 0.03f, hoverReason: hoverReason);
            }
            else
            {
                hex.HighlightHex(hoverReason ?? "reposition");
            }
            if (!hexGrid.highlightedHexes.Contains(hex))
            {
                hexGrid.highlightedHexes.Add(hex);
            }
        }
    }

    private bool CanShowRepositionHover()
    {
        return MatchManager.Instance != null
            && isActivated
            && isWaitingForReposition
            && !IsResolvingReposition
            && repositionHexes != null
            && repositionHexes.Count > 0;
    }

    private async Task AsyncRepositionTokenToHex(HexCell hex)
    {
        if (IsResolvingReposition) return;
        if (hex == null)
        {
            Debug.LogError("Hex is null. Repositioning failed.");
            return;  // Exit if the hex is null
        }
        if (hex.isAttackOccupied || hex.isDefenseOccupied)
        {
            Debug.LogWarning($"Hex {hex.name} is already occupied. Repositioning failed.");
            return;  // Exit if the hex is already occupied
        }
        if (!repositionHexes.Contains(hex))
        {
            Debug.LogWarning($"Hex {hex.name} is not a valid repositioning option. Repositioning failed.");
            return;  // Exit if the hex is not a valid repositioning option
        }
        if (hex.isInGoal != 0 && !CanWalkIntoOpponentGoalFromCurrentHex(repositionWinner, hex))
        {
            Debug.LogWarning($"{repositionWinner.name} cannot reposition into goal hex {hex.coordinates} from {repositionWinner.GetCurrentHex()?.coordinates.ToString() ?? "no current hex"}.");
            return;
        }

        IsResolvingReposition = true;
        try { await CompleteRepositionToHex(hex); }
        finally { IsResolvingReposition = false; }
    }

    private async Task CompleteRepositionToHex(HexCell hex)
    {
        Debug.Log($"{repositionWinner.name} repositioning to {hex.name}.");
        HexCell winnerHex = repositionWinner.GetCurrentHex();
        // the check seems to be redundant as before the call of this method, the Possession has been changed if needed
        if (repositionWinner.isAttacker)
        {
            winnerHex.isAttackOccupied = false;
            winnerHex.ResetHighlight();
            hex.isAttackOccupied = true;  // Mark the target hex as occupied by an attacker
        }
        else
        {
            winnerHex.isDefenseOccupied = false;
            winnerHex.ResetHighlight();
            hex.isDefenseOccupied = true;  // Mark the target hex as occupied by an attacker
        }
        foreach (HexCell needToresetHighlightHex in hexGrid.highlightedHexes) needToresetHighlightHex.ResetHighlight();
        hexGrid.ClearHighlightedHexes();
        hoveredRepositionHex = null;
        await helperFunctions.StartCoroutineAndWait(repositionWinner.JumpToHex(hex));
        ball.PlaceAtCell(hex); // Move the ball
        if (!isSuccessfulTackleRepositionPending && hex.isInGoal != 0
            && TryHandleMovementGoal(repositionWinner, allowAssist: true,
                expectedGoal: repositionWinner == lastDuelAttacker ? lastDuelDribbleProbability : 1f))
            return;
        // clickedHex.ResetHighlight();
        // clickedHex.HighlightHex("isAttackOccupied");
        Debug.Log("Repositioning complete.");
        if (winnerHex.isInPenaltyBox == 0 && hex.isInPenaltyBox != 0 && repositionWinner.IsDribbler)
        {
            Debug.Log("⚽ Ball entered penalty box during a reposition! Offering GK a free move.");
            if (goalKeeperManager.ShouldGKMove(hex))
            {
                await helperFunctions.StartCoroutineAndWait(goalKeeperManager.HandleGKFreeMove());
            }
        }
        // Keep the owning duel waiting until the nested GK decision finishes;
        // otherwise it can end/reset movement while the GK is choosing a hex.
        isWaitingForReposition = false;
        // this shows that it was the dribber winning the tackle
        if (isSuccessfulTackleRepositionPending)
        {
            return;
        }
        selectedToken = repositionWinner;
        if (MatchManager.Instance.currentState == MatchManager.GameState.MovementPhase) DribblerMoved1HexOrReposition();
    }

    private PlayerToken ResolveFouledAttacker() => pendingFouledAttacker
        ?? ball?.GetCurrentHex()?.GetOccupyingToken()
        ?? MatchManager.Instance.LastTokenToTouchTheBallOnPurpose;

    private IEnumerator HandleFoulProcess(PlayerToken attackerToken, PlayerToken defenderToken)
    {
        int foulVersion=duelPresentationVersion;
        onlineFoulVersion=foulVersion;
        pendingFouledAttacker = attackerToken;
        isWaitingForFoulDecision = false;
        Debug.Log("Handling foul resolution process...");
        pendingFoulIsPenalty = IsCurrentBallHexInOpponentPenaltyBox();
        // Keep the from-behind foul threshold, but avoid double jeopardy for an
        // own-box goalkeeper foul. Outside-box challenges retain normal card policy.
        if (defenderToken != null && defenderToken.IsGoalKeeper && pendingFoulIsPenalty)
            pendingDangerousTackleFoul = false;
        // Recovery fouls reuse the open single-roll layout and the same leniency/injury flow
        // as tackling fouls. No second panel, fresh roll, or intermediate dismissal is needed.
        if (activeDuelPanel == null && duelResolutionPanel != null
            && duelResolutionPanel.ContinueRecoveryFoul(this, attackerToken, defenderToken, pendingFoulIsPenalty))
            activeDuelPanel = duelResolutionPanel;
        isDribblerRunning = false;
        isAwaitingHexDestination = false;
        isAwaitingTokenSelection = false;
        hexGrid.ClearHighlightedHexes();
        // Phase 1: Yellow card decision
        Debug.Log("Press 'R' to roll for a Booking.");
        isWaitingForYellowCardRoll = true;
        activeDuelPanel?.BeginLeniency(MatchManager.Instance.refereeLeniency,
            pendingDangerousTackleFoul, defenderToken.isBooked,
            attackerToken.resilience, attackerToken.isInjured);
        // Introduce a brief delay to ensure previous keypresses are ignored
        yield return null;
        while (isWaitingForYellowCardRoll && foulVersion==duelPresentationVersion)
        {
            yield return null;  // Wait for the next frame
        }
        if(foulVersion!=duelPresentationVersion)yield break;
        // Phase 2: Injury decision
        Debug.Log("Press 'R' to roll for attacker injury.");
        isWaitingForInjuryRoll = true;
        activeDuelPanel?.BeginInjury(attackerToken.resilience, attackerToken.isInjured);
        yield return null;   // Delay to avoid immediate triggering
        while (isWaitingForInjuryRoll && foulVersion==duelPresentationVersion)
        {
            yield return null;  // Wait for the next frame
        }
        if(foulVersion!=duelPresentationVersion)yield break;
        Debug.Log("Foul process completed.");
        // Substitution clears requiresSubstitution on the outgoing token. Commit
        // the stoppage before dismissing the result or opening that modal.
        bool forceTakeFoul = pendingAutomaticTakeFoulAfterInjury
            || ShouldForceFreeKickAfterFoul(attackerToken, defenderToken);
        if (activeDuelPanel != null && activeDuelPanel.IsOpen)
        {
            int version = duelPresentationVersion;
            yield return activeDuelPanel.WaitForDismissal();
            if (version != duelPresentationVersion) yield break;
            activeDuelPanel = null;
        }
        if (deferredDuelDoubleInjury)
        {
            deferredDuelDoubleInjury = false;
            PlayerToken injuredToken = pendingDuelDoubleInjuryToken;
            pendingDuelDoubleInjuryToken = null;
            MatchManager.Instance.HandleDoubleInjuredToken(injuredToken);
            while (MatchManager.Instance.IsGameplayInputBlocked) yield return null;
        }
        if(foulVersion!=duelPresentationVersion)yield break;
        pendingAutomaticTakeFoulAfterInjury = false;
        if (forceTakeFoul)
        {
            Debug.Log("Play On is not available after the foul resolution.");
            onlineFoulVersion=null;
            TakeAwardedFoul();
            yield break;
        }
        // Phase 3: Foul decision (Play On or Take the Foul)
        Debug.Log(pendingFoulIsPenalty
            ? "Press 'A' to Play On or 'F' to Take a PENALTY!!"
            : "Press 'A' to Play On or 'F' to Take the Foul.");
        isWaitingForFoulDecision = true;
        while (isWaitingForFoulDecision && foulVersion==duelPresentationVersion)
        {
            yield return null;  // Wait for the next frame
        }
        if(foulVersion==duelPresentationVersion)onlineFoulVersion=null;
    }

    private static bool ShouldForceFreeKickAfterFoul(PlayerToken attackerToken, PlayerToken defenderToken)
    {
        return (attackerToken != null && attackerToken.requiresSubstitution)
            || (defenderToken != null && defenderToken.isSentOff);
    }

    private async Task PlayAdvantage()
    {
        isWaitingForFoulDecision = false;
        pendingFoulIsPenalty = false;
        pendingFreeKickRestartSpot = null;
        isDribblerRunning = true;

        PlayerToken attackerToken = ResolveFouledAttacker();
        if (needsReposition)
        {
            await helperFunctions.StartCoroutineAndWait(PrepareAttackerReposition(attackerToken));
        }
        else
        {
            ContinueAfterFailedSteal();
        }
        // AdvanceMovementPhase();
    }

    private void TakeFreeKick()
    {
        Debug.Log("Attacker chooses to take the foul. Transitioning to Free Kick.");
        if (CanExposeSetPieceSubstitutions())
        {
            MatchManager.Instance?.SetSubstitutionsAvailable(true, "Foul awarded");
        }
        isWaitingForFoulDecision = false;  // Cancel the decision phase
        pendingFoulIsPenalty = false;
        StartCoroutine(TakeFreeKickAfterFinalThirds());
    }

    private void TakeAwardedFoul()
    {
        if (pendingFoulIsPenalty)
        {
            TakePenaltyKick();
        }
        else
        {
            TakeFreeKick();
        }
    }

    private void TakePenaltyKick()
    {
        Debug.Log("Attacker chooses to take the foul in the box. Transitioning to Penalty Kick.");
        if (CanExposeSetPieceSubstitutions())
        {
            MatchManager.Instance?.SetSubstitutionsAvailable(true, "Penalty awarded");
        }
        isWaitingForFoulDecision = false;
        StartCoroutine(TakePenaltyKickAfterFinalThirds());
    }

    private static bool CanExposeSetPieceSubstitutions()
    {
        return MatchManager.Instance == null
            || (!MatchManager.Instance.IsAnyGoalkeeperReplacementRequired
                && !MatchManager.Instance.IsEmergencyGoalkeeperNominationRequired);
    }

    private IEnumerator TakeFreeKickAfterFinalThirds()
    {
        HexCell restartSpot = pendingFreeKickRestartSpot;
        pendingFreeKickRestartSpot = null;
        MatchManager.Instance?.PauseMatchClockForSetPiecePrep();
        EndMovementPhaseForStopPlay(triggerF3: true);

        while (MatchManager.Instance != null && MatchManager.Instance.IsResolvingExtraActionsRoll)
        {
            yield return null;
        }

        if (MatchManager.Instance != null
            && (MatchManager.Instance.currentState == MatchManager.GameState.HalfTime
                || MatchManager.Instance.currentState == MatchManager.GameState.MatchEnded))
        {
            yield break;
        }

        if (finalThirdManager != null && finalThirdManager.isActivated)
        {
            Debug.Log("Waiting for Final Third movement to finish before starting Free Kick preparation.");
            while (finalThirdManager.isActivated)
            {
                yield return null;
            }
        }

        freeKickManager.StartFreeKickPreparation(restartSpot: restartSpot);
    }

    private IEnumerator TakePenaltyKickAfterFinalThirds()
    {
        pendingFoulIsPenalty = false;
        PenaltyKickManager manager = ResolvePenaltyKickManager();
        if (manager == null)
        {
            Debug.LogError("Cannot start Penalty Kick preparation because PenaltyKickManager could not be resolved.");
            yield break;
        }

        bool penaltyPreparationStarted = false;
        EndMovementPhaseForStopPlay(
            triggerF3: false,
            continuation: () =>
            {
                manager.StartPenaltyPreparation();
                penaltyPreparationStarted = true;
            },
            allowContinuationAfterFinalExtraAction: true);

        while (!penaltyPreparationStarted
            && MatchManager.Instance != null
            && MatchManager.Instance.IsResolvingExtraActionsRoll)
        {
            yield return null;
        }
    }

    internal void EndMovementPhaseForStopPlay(bool triggerF3)
    {
        EndMovementPhaseForStopPlay(triggerF3, null);
    }

    internal void EndMovementPhaseForStopPlay(
        bool triggerF3,
        Action continuation,
        bool allowContinuationAfterFinalExtraAction = false)
    {
        bool consumesExtraAction = committedMovementConsumesExtraAction;
        EndMovementPhase(false);
        MatchManager.Instance.ResolveActionBeforeFinalThird(
            MatchManager.MatchActionKind.MovementPhase,
            () =>
            {
                if (triggerF3 && finalThirdManager != null)
                {
                    finalThirdManager.TriggerFinalThirdPhase();
                }

                continuation?.Invoke();
            },
            consumesExtraAction,
            allowContinuationAfterFinalExtraAction);
    }

    private PenaltyKickManager ResolvePenaltyKickManager()
    {
        if (penaltyKickManager != null)
        {
            return penaltyKickManager;
        }

        if (MatchManager.Instance != null)
        {
            penaltyKickManager = MatchManager.Instance.EnsurePenaltyKickManager();
        }
        else
        {
            penaltyKickManager = FindAnyObjectByType<PenaltyKickManager>();
        }

        return penaltyKickManager;
    }

    public void PerformLeniencyTest(int? rigroll = null)
    {
        RollInputOverride? rollOverride = rigroll.HasValue
            ? new RollInputOverride
            {
                hasOverride = true,
                roll = rigroll.Value,
                isJackpot = false
            }
            : null;
        PerformLeniencyTest(rollOverride);
    }

    public void PerformLeniencyTest(RollInputOverride? rollOverride)
    {
        PlayerToken fouledAttacker = ResolveFouledAttacker();
        GameplayDiceRollResult leniencyRoll = MatchManager.Instance.ResolveGameplayDiceRoll(
            "movement_foul_card_leniency",
            rollOverride,
            actor: selectedDefender,
            relatedToken: fouledAttacker,
            sourceHex: selectedDefender != null ? selectedDefender.GetCurrentHex() : null,
            targetHex: fouledAttacker != null ? fouledAttacker.GetCurrentHex() : null,
            jackpotEnabled: false,
            details: new Dictionary<string, string>
            {
                ["refereeLeniency"] = MatchManager.Instance.refereeLeniency.ToString(),
                ["pendingDangerousTackleFoul"] = pendingDangerousTackleFoul.ToString()
            });
        int roll = leniencyRoll.roll;
        bool usesHarshCardPolicy = pendingDangerousTackleFoul;
        bool presentationWasBooked = selectedDefender.isBooked;
        try
        {
            Debug.Log(leniencyRoll.overrideUsed && leniencyRoll.isJackpot ? "Yellow card roll: 6 (jackpot override)" : $"Yellow card roll: {roll}");
            if (roll >= MatchManager.Instance.refereeLeniency)
            {
                if (usesHarshCardPolicy)
                {
                    Debug.Log($"Harsh leniency failed: defender {selectedDefender.name} receives a straight red card.");
                    pendingDangerousTackleFoul = false;
                    SendOffSelectedDefender(fouledAttacker);
                    pendingAutomaticTakeFoulAfterInjury = true;
                    isWaitingForYellowCardRoll = false;
                    return;
                }
                Debug.Log($"Defender {selectedDefender.name} receives a yellow card!");
                bool wasBooked = selectedDefender.isBooked;
                HexCell preCardHex = selectedDefender.IsGoalKeeper ? selectedDefender.GetCurrentHex() : null;
                selectedDefender.ReceiveYellowCard();
                if ((!wasBooked && selectedDefender.isBooked) || (CampaignRoomMatch.IsActive && wasBooked && selectedDefender.isSentOff))
                {
                    MatchManager.Instance.gameData.gameLog.LogEvent(
                        selectedDefender,
                        MatchManager.ActionType.YellowCardShown,
                        connectedToken: fouledAttacker
                    );
                }
                if (selectedDefender.isSentOff)
                {
                    Debug.Log($"{selectedDefender.name} cannot continue after a second yellow.");
                    MatchManager.Instance.gameData.gameLog.LogEvent(
                        selectedDefender,
                        MatchManager.ActionType.RedCardShown,
                        connectedToken: fouledAttacker
                    );

                    // Handle GK sent off
                    if (selectedDefender.IsGoalKeeper)
                    {
                        Debug.Log($"Goalkeeper {selectedDefender.name} has been sent off. Substitution will be required.");
                        MatchManager.Instance.HandleSentOff(selectedDefender, preCardHex);
                    }

                    isWaitingForYellowCardRoll = false;
                    pendingAutomaticTakeFoulAfterInjury = true;
                    return;
                }
            }
            else
            {
                if (usesHarshCardPolicy)
                {
                    Debug.Log("Harsh leniency passed: defender still receives a yellow card.");
                    pendingDangerousTackleFoul = false;
                    Debug.Log($"Defender {selectedDefender.name} receives a yellow card!");
                    bool wasBooked = selectedDefender.isBooked;
                    HexCell preCardHex = selectedDefender.IsGoalKeeper ? selectedDefender.GetCurrentHex() : null;
                    selectedDefender.ReceiveYellowCard();
                    if ((!wasBooked && selectedDefender.isBooked) || (CampaignRoomMatch.IsActive && wasBooked && selectedDefender.isSentOff))
                    {
                        MatchManager.Instance.gameData.gameLog.LogEvent(
                            selectedDefender,
                            MatchManager.ActionType.YellowCardShown,
                            connectedToken: fouledAttacker
                        );
                    }
                    if (selectedDefender.isSentOff)
                    {
                        Debug.Log($"{selectedDefender.name} cannot continue after a second yellow.");
                        MatchManager.Instance.gameData.gameLog.LogEvent(
                            selectedDefender,
                            MatchManager.ActionType.RedCardShown,
                            connectedToken: fouledAttacker
                        );

                        if (selectedDefender.IsGoalKeeper)
                        {
                            Debug.Log($"Goalkeeper {selectedDefender.name} has been sent off. Substitution will be required.");
                            MatchManager.Instance.HandleSentOff(selectedDefender, preCardHex);
                        }

                        isWaitingForYellowCardRoll = false;
                        pendingAutomaticTakeFoulAfterInjury = true;
                        return;
                    }
                    isWaitingForYellowCardRoll = false;
                    return;
                }
                Debug.Log($"Defender {selectedDefender.name} escapes a yellow card.");

            }
            pendingDangerousTackleFoul = false;
            isWaitingForYellowCardRoll = false;
        }
        finally
        {
            string card = selectedDefender.isSentOff
                ? usesHarshCardPolicy && roll >= MatchManager.Instance.refereeLeniency ? "STRAIGHT RED"
                    : "SECOND YELLOW — RED CARD"
                : !presentationWasBooked && selectedDefender.isBooked ? "YELLOW CARD" : "NO CARD";
            activeDuelPanel?.ShowLeniency(leniencyRoll, card);
        }
    }

    private void SendOffSelectedDefender(PlayerToken fouledAttacker)
    {
        if (selectedDefender == null)
        {
            return;
        }

        if (!selectedDefender.isSentOff)
        {
            HexCell preSentOffHex = selectedDefender.IsGoalKeeper ? selectedDefender.GetCurrentHex() : null;
            MatchManager.Instance.gameData.gameLog.LogEvent(
                selectedDefender,
                MatchManager.ActionType.RedCardShown,
                connectedToken: fouledAttacker
            );
            MatchManager.Instance.HandleSentOff(selectedDefender, preSentOffHex);
            return;
        }

        if (selectedDefender.IsGoalKeeper)
        {
            Debug.Log($"Goalkeeper {selectedDefender.name} has been sent off. Substitution will be required.");
            MatchManager.Instance.HandleSentOff(selectedDefender);
        }
    }
    
    public void PerformInjuryTest(int? rigroll = null)
    {
        RollInputOverride? rollOverride = rigroll.HasValue
            ? new RollInputOverride
            {
                hasOverride = true,
                roll = rigroll.Value,
                isJackpot = false
            }
            : null;
        PerformInjuryTest(rollOverride);
    }

    public void PerformInjuryTest(RollInputOverride? rollOverride)
    {
        PlayerToken attackerToken = ResolveFouledAttacker();
        GameplayDiceRollResult injuryRoll = MatchManager.Instance.ResolveGameplayDiceRoll(
            "movement_injury",
            rollOverride,
            actor: attackerToken,
            relatedToken: selectedDefender,
            sourceHex: attackerToken != null ? attackerToken.GetCurrentHex() : null,
            targetHex: selectedDefender != null ? selectedDefender.GetCurrentHex() : null,
            jackpotEnabled: false,
            details: new Dictionary<string, string>
            {
                ["attackerResilience"] = attackerToken != null ? attackerToken.resilience.ToString() : string.Empty
            });
        int roll = injuryRoll.roll;
        bool presentationInjured = roll >= attackerToken.resilience;
        Debug.Log(injuryRoll.overrideUsed && injuryRoll.isJackpot ? "Injury roll: 6 (jackpot override)" : $"Injury roll: {roll}");
        if (roll >= attackerToken.resilience)
        {
            Debug.Log($"Attacker {attackerToken.name} is injured!");
            bool wasAlreadyInjured = attackerToken.isInjured;
            if (wasAlreadyInjured) pendingAutomaticTakeFoulAfterInjury = true;
            attackerToken.ReceiveInjury();
            MatchManager.Instance.gameData.gameLog.LogEvent(
                attackerToken,
                MatchManager.ActionType.Injured,
                connectedToken: selectedDefender
            );
            if (attackerToken.requiresSubstitution)
            {
                Debug.Log($"{attackerToken.name} cannot continue after a second injury.");
            }
            else if (!wasAlreadyInjured)
            {
                remainingDribblerPace -= 1;
            }
        }
        else
        {
            Debug.Log($"Attacker {attackerToken.name} avoids injury.");
        }
        isWaitingForInjuryRoll = false;
        activeDuelPanel?.ShowInjury(injuryRoll, !presentationInjured ? "NO INJURY"
            : attackerToken.requiresSubstitution ? "SECOND INJURY — CANNOT CONTINUE" : "INJURED");
    }

    private void StartTackleDiceRollSequence()
    {
        pendingFouledAttacker = null;
        duelPresentationVersion++;
        activeDuelPanel?.Cancel(this);
        activeDuelPanel = null;
        // Reset the tackle dice roll flags
        tackleDefenderRolled = false;
        tackleAttackerRolled = false;
        PlayerToken attackerToken = ball.GetCurrentHex()?.GetOccupyingToken();
        PlayerToken defenderToken = isNutmegInProgress && nutmegVictim != null ? nutmegVictim : selectedDefender;
        if (attackerToken != null && defenderToken != null)
        {
            int defenderBonusMalus = (isNutmegInProgress ? 1 : 0) + (IsGoalkeeperDiveChallengeInProgress() ? gkWallDiveSavingPenalty : 0);
            int threshold = IsCurrentTackleDangerous(attackerToken, defenderToken) ? 2 : FOUL_THRESHOLD;
            var expectation = ExpectedStatsCalculator.CalculateGroundDuelExpectationWithDefenderSkill(
                attackerToken, defenderToken, GetDefenderGroundDuelSkill(defenderToken), defenderBonusMalus, threshold);
            if (duelResolutionPanel != null)
            {
                if (duelResolutionPanel.Begin(this, attackerToken, defenderToken, isNutmegInProgress,
                    GetDefenderGroundDuelSkill(defenderToken), defenderBonusMalus, threshold,
                    expectation, IsCurrentBallHexInOpponentPenaltyBox(),
                    GetDefenderGroundDuelAttribute(defenderToken), CurrentGroundDuelPresentation))
                    activeDuelPanel = duelResolutionPanel;
            }
            lastDuelAttacker = attackerToken;
            lastDuelDribbleProbability = expectation.dribbleContinuationProbability;
            MatchManager.Instance.gameData.gameLog.LogEvent(
                attackerToken,
                MatchManager.ActionType.GroundDuelAttempt,
                connectedToken: defenderToken);
            MatchManager.Instance.gameData.gameLog.LogExpectedGroundDuel(
                attackerToken,
                defenderToken,
                expectation,
                goalkeeperChallengeMode == GoalkeeperChallengeMode.OutsideBoxDive
                    ? "outside box gk dive"
                    : goalkeeperChallengeMode == GoalkeeperChallengeMode.OutsideBoxFootTackle
                        ? "outside box gk foot tackle"
                        : isGkWallDiveInProgress ? "gk wall dive" : isNutmegInProgress ? "nutmeg duel" : "tackle duel");
        }
        // Set flag to wait for dice rolls
        isWaitingForTackleRoll = true;
        isAwaitingTokenSelection = false;
        isAwaitingHexDestination = false;
        isWaitingForTackleDecision = false;
        isWaitingForTackleDecisionWithoutMoving = false;
        Debug.Log("Press R to roll the dice for tackle. Defender rolls first.");
    }

    private void ResetTacklePhase()
    {
        isWaitingForTackleDecision = false;
        isWaitingForTackleRoll = false;
        tackleDefenderRolled = false;
        tackleAttackerRolled = false;
        Debug.Log("Tackle phase reset.");
    }

    public void ResetMovementPhase()
    {
        selectedMovementOrigin = null;
        hexGrid?.ShowMovementAvailability(null);
        timingPhaseAttackIsHome = null;
        normalCompletionPending = false;
        goalKeeperManager?.CancelDeferredPickup();
        pendingFouledAttacker = null;
        duelPresentationVersion++;
        activeDuelPanel?.Cancel(this);
        activeDuelPanel = null;
        deferredDuelDoubleInjury = false;
        pendingDuelDoubleInjuryToken = null;
        lastDuelAttacker = null;
        lastDuelDribbleProbability = 1f;
        movedTokens.Clear();  // Reset the list of moved tokens
        movedTokenEntries.Clear();
        AttackingMovementForfeited = false;
        DefensiveMovementForfeited = false;
        eligibleDefenders.Clear();
        nutmeggableDefenders.Clear();
        defendersTriedToIntercept.Clear();
        repositionHexes.Clear();
        defenderHexesNearBall.Clear();
        attackersMoved = 0;    // Reset the number of attackers that have moved
        defendersMoved = 0;    // Reset the number of defenders that have moved
        attackersMovedIn2f2 = 0;  // Reset the 2f2 phase counter
        remainingDribblerPace = 0;
        defenderDiceRoll = 0;
        attackerDiceRoll = 0;
        selectedToken = null;  // Reset the selected token
        selectedDefender = null;
        nutmegVictim = null;
        repositionWinner = null;  // Reset the reposition winner
        repositionLoser = null;  // Reset the reposition loser
        ballHex = null;
        isAvailable = false;
        isBallPickable = false;
        isCommitted = false;
        automaticallyCommitted = false;
        isDribblerRunning = false;
        stepWaitsForGoalkeeper = false;
        isPlayerMoving = false;
        tokenPickedUpBall = false;
        isActivated = false;
        isMovementPhaseAttack = false;  // Reset the movement phase state
        isMovementPhaseDef = false;  // Reset the movement phase state
        isMovementPhase2f2 = false;  // Reset the movement phase state
        isAwaitingTokenSelection = false;  // Reset the token selection state
        isAwaitingHexDestination = false;  // Reset the hex destination state
        isWaitingForInterceptionDiceRoll = false;
        isWaitingForTackleDecision = false;
        isWaitingForTackleDecisionWithoutMoving = false;
        isWaitingForTackleRoll = false;
        isWaitingForSnapshotDecision = false;
        isWaitingForReposition = false;
        isWaitingForYellowCardRoll = false;
        isWaitingForInjuryRoll = false;
        isWaitingForFoulDecision = false;
        isWaitingForNutmegDecision = false;
        isWaitingForNutmegDecisionWithoutMoving = false;
        isWaitingForGKWallDiveDecision = false;
        lookingForNutmegVictim = false;
        isNutmegInProgress = false;
        isGkWallDiveInProgress = false;
        isGkWallDiveSequenceActive = false;
        movementInterruptedByGKWallDive = false;
        goalkeeperChallengeMode = GoalkeeperChallengeMode.None;
        suppressNextDribblerZoiStealAfterBallPickup = false;
        gkWallDiveSavingPenalty = 0;
        gkWallDiveHex = null;
        gkWallDiveGoalkeeper = null;
        gkWallDiveOfferedHexes.Clear();
        tackleAttackerRolled = false;
        tackleDefenderRolled = false;
        needsReposition = false;
        pendingDangerousTackleFoul = false;
        pendingAutomaticTakeFoulAfterInjury = false;
        isSuccessfulTackleRepositionPending = false;
        isResolvingPostSuccessfulTackleSteals = false;
        isResolvingPreNutmegSteals = false;
        hexGrid.ClearHighlightedHexes();
        Debug.Log("Movement phase has been reset.");
    }

    private void ResetBallInterceptionDiceRolls()
    {
        defenderHexesNearBall.Clear();
        selectedDefender = null;
        eligibleDefenders.Clear();
        isWaitingForInterceptionDiceRoll = false;
        isResolvingPreNutmegSteals = false;
    }

    public void ClearSetPieceTransientState()
    {
        stunnedTokens.Clear();
        stunnedforNext.Clear();
        headerManager?.ResetHeader();
    }

    private bool normalCompletionPending;

    public bool TryConsumeNormalMovementCompletion()
    {
        if (!normalCompletionPending) return false;
        normalCompletionPending = false;
        return true;
    }

    public void EndMovementPhase(bool triggerF3 = true)
    {
        bool completedNormally = isActivated && triggerF3;
        ResetMovementPhase();  // Reset the moved tokens and phase counters
        normalCompletionPending = completedNormally;
        nutmeggableDefenders.Clear();
        stunnedTokens.Clear();
        stunnedTokens.AddRange(stunnedforNext);
        stunnedforNext.Clear();
        headerManager.ResetHeader();  // Reset the header to free up unmovable players
        isActivated = false;
        isCommitted = false;
        remainingDribblerPace = 0;  // Reset the remaining dribbler pace
        defendersTriedToIntercept.Clear();  // Clear the list of defenders who tried to intercept
        Debug.Log("Movement phase is over.");
    }

    public List<PlayerToken> GetNutmeggableDefenders(PlayerToken dribbler, HexGrid hexGrid)
    {
        Debug.Log("Checking for nutmeggable Defenders");
        List<PlayerToken> nutmeggableList = new List<PlayerToken>();

        if (dribbler == null || !dribbler.IsDribbler)
        {
            Debug.Log("Nutmeg is not available: Dribbler is null, not active.");
            return nutmeggableList;
        }

        HexCell dribblerHex = dribbler.GetCurrentHex();
        if (dribblerHex == null)
        {
            Debug.LogError("Dribbler's current hex is null.");
            return nutmeggableList;
        }

        // Get all neighbors of the dribbler
        HexCell[] dribblerNeighbors = dribblerHex.GetNeighbors(hexGrid);

        // Identify defenders in the dribbler's neighbors
        foreach (HexCell neighborHex in dribblerNeighbors)
        {
            PlayerToken defender = neighborHex?.GetOccupyingToken();

            // Skip null or non-defender tokens
            if (
                defender == null // ignore unoccupied Hexes
                || defender.isAttacker // Ignore Defenders
                || stunnedTokens.Contains(defender) // Ignored stunned Defenders
                || stunnedforNext.Contains(defender) // Ignore Stunned defenders for next
                || defendersTriedToIntercept.Contains(defender)
            )
            {
                continue;
            }

            // Check if there's at least one valid hex beyond the defender for the dribbler to land
            bool validNutmegHexFound = false;
            foreach (HexCell defenderNeighborHex in neighborHex.GetNeighbors(hexGrid))
            {
                // A valid landing hex must:
                // 1. Be in bounds
                // 2. Not be occupied
                // 3. Not be in the dribbler's neighbors
                // 4. Not be inside the goal, unless the dribbler can walk in. FindRepositionHexes asks for the same.
                if (defenderNeighborHex != null &&
                    !defenderNeighborHex.isAttackOccupied &&
                    !defenderNeighborHex.isDefenseOccupied &&
                    (defenderNeighborHex.isInGoal == 0 || CanWalkIntoOpponentGoalFromCurrentHex(dribbler, defenderNeighborHex)) &&
                    !dribblerNeighbors.Contains(defenderNeighborHex))
                {
                    validNutmegHexFound = true;
                    break; // No need to check further; at least one valid hex is sufficient
                }
            }

            if (validNutmegHexFound)
            {
                nutmeggableList.Add(defender);
            }
        }
        if (nutmeggableList.Count() > 0) {Debug.Log($"Nutmeg options: {string.Join(", ", nutmeggableList.Select(d => d.name))}");}
        return nutmeggableList;
    }

    public void StartNutmegVictimIdentification()
    {
        Debug.Log("Starting Nutmeg Victim Identification...");
        lookingForNutmegVictim = true ;
        if (nutmeggableDefenders.Count == 1)
        {
            nutmegVictim = nutmeggableDefenders[0];
            Debug.Log($"Only one nutmeggable defender: {nutmegVictim.name}. Proceeding with nutmeg.");
            lookingForNutmegVictim = false;
            StartNutmegProcess();
            return;
        }
        // HighlightNutmeggableDefenders();
        Debug.Log($"Multiple nutmeggable defenders found: {nutmeggableDefenders.Count}. Waiting for player selection.");
    }
    
    public void HandleNutmegVictimSelection(PlayerToken potentialVictim)
    {
        if (potentialVictim == null)
        {
            Debug.LogError("Victim Provided is not a token");
            return;
        }
        else if (potentialVictim.isAttacker)
        {
            Debug.LogError("This is an Attacker, please click on one of the nutmeggable defenders");
            return;
        }
        else if (!nutmeggableDefenders.Contains(potentialVictim))
        {
            Debug.LogError("This is not a nutmeggable Defender, please click on one of the nutmeggable defenders");
            return;
        }
        else
        {
            Debug.Log($"{potentialVictim.name} has been selected as the nutmeg victim. Proceeding with nutmeg.");
            lookingForNutmegVictim = false;
            nutmegVictim = potentialVictim;
            // hexGrid.ClearHighlightedHexes(); // In case we highlight Nutmeggable Defenders.
            // TODO: Highlight Nutmeggable Defenders Hexes
            BeginNutmegResolution();
        }
    }
    
    private void HighlightNutmeggableDefenders()
    {
        foreach (PlayerToken nutmegdef in nutmeggableDefenders)
        {
            HexCell nutmegHex = nutmegdef.GetCurrentHex();
            if (nutmegHex == null) continue; // to next hex (loop)
            nutmegHex.HighlightHex("nutmeggableDef");
            hexGrid.highlightedHexes.Add(nutmegHex);  // Track the highlighted hexes
        }
    }

    public void StartNutmegProcess()
    {
        isNutmegInProgress = true;
        isWaitingForTackleRoll = true;
        StartTackleDiceRollSequence();
    }

    private void BeginNutmegResolution()
    {
        if (TryStartPreNutmegStealSequence())
        {
            return;
        }

        StartNutmegProcess();
    }

    private bool TryStartPreNutmegStealSequence()
    {
        if (nutmegVictim == null)
        {
            Debug.LogError("Cannot start pre-nutmeg steals because no nutmeg victim is set.");
            return false;
        }

        List<PlayerToken> preNutmegStealers = nutmeggableDefenders
            .Where(defender => defender != null && defender != nutmegVictim)
            .ToList();

        if (preNutmegStealers.Count == 0)
        {
            return false;
        }

        HexCell currentBallHex = ball.GetCurrentHex();
        if (currentBallHex == null)
        {
            Debug.LogError("Cannot start pre-nutmeg steals because the ball hex is null.");
            return false;
        }

        eligibleDefenders = preNutmegStealers;
        isResolvingPreNutmegSteals = true;
        Debug.Log($"Selected nutmeg victim {nutmegVictim.name}. Offering pre-nutmeg steals from: {string.Join(", ", eligibleDefenders.Select(defender => defender.name))}");
        StartBallInterceptionDiceRollSequence(currentBallHex, eligibleDefenders);
        return true;
    }
    
    public string GetDebugStatus()
    {
        StringBuilder sb = new();
        sb.Append("MP: ");

        if (isActivated) sb.Append("isActivated, ");
        if (isAvailable) sb.Append("isAvailable, ");
        if (isMovementPhaseAttack) sb.Append("isMovementPhaseAttack, ");
        if (isMovementPhaseDef) sb.Append("isMovementPhaseDef, ");
        if (isMovementPhase2f2) sb.Append("isMovementPhase2f2, ");
        if (isAwaitingTokenSelection) sb.Append("isAwaitingTokenSelection, ");
        if (isAwaitingHexDestination) sb.Append("isAwaitingHexDestination, ");
        if (isBallPickable) sb.Append("isBallPickable, ");
        if (isPlayerMoving) sb.Append("isPlayerMoving, ");
        if (isDribblerRunning) sb.Append("isDribblerRunning, ");
        if (tokenPickedUpBall) sb.Append("tokenPickedUpBall, ");
        if (isWaitingForInterceptionDiceRoll) sb.Append("isWaitingForInterceptionDiceRoll, ");
        if (isWaitingForTackleDecision) sb.Append("isWaitingForTackleDecision, ");
        if (isWaitingForTackleDecisionWithoutMoving) sb.Append("isWaitingForTackleDecisionWithoutMoving, ");
        if (isWaitingForTackleRoll) sb.Append("isWaitingForTackleRoll, ");
        if (isWaitingForSnapshotDecision) sb.Append("isWaitingForSnapshotDecision, ");
        if (isWaitingForGKWallDiveDecision) sb.Append("isWaitingForGKWallDiveDecision, ");
        if (isWaitingForReposition) sb.Append("isWaitingForReposition, ");
        if (isWaitingForYellowCardRoll) sb.Append("isWaitingForYellowCardRoll, ");
        if (isWaitingForInjuryRoll) sb.Append("isWaitingForInjuryRoll, ");
        if (isWaitingForFoulDecision) sb.Append("isWaitingForFoulDecision, ");
        if (isWaitingForNutmegDecision) sb.Append("isWaitingForNutmegDecision, ");
        if (isWaitingForNutmegDecisionWithoutMoving) sb.Append("isWaitingForNutmegDecisionWithoutMoving, ");
        if (lookingForNutmegVictim) sb.Append("lookingForNutmegVictim, ");
        if (isNutmegInProgress) sb.Append("isNutmegInProgress, ");
        // if (isWaitingForSnapshotDecisionFromLoose) sb.Append("isWaitingForSnapshotDecisionFromLoose, ");
        if (selectedToken != null) sb.Append($"selectedToken: {selectedToken.name}, ");

        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2; // Trim trailing comma
        return sb.ToString();
    }

    public string GetInstructions()
    {
        if (activeDuelPanel != null && activeDuelPanel.IsOpen && !activeDuelPanel.IsAwaitingRoll)
            return activeDuelPanel.footer.text;
        StringBuilder sb = new();
        if (goalKeeperManager != null && goalKeeperManager.isActivated) return "";
        if (finalThirdManager != null && finalThirdManager.isActivated) return "";
        if (shotManager != null && shotManager.isActivated) return "";
        if (looseBallManager != null && looseBallManager.isActivated) return "";
        if (isAvailable) sb.Append("Press [M] to start a Movement Phase, "); //TODO: this is suppressed in case a Snapshot it available.
        if (isActivated) sb.Append("MP: ");
        if (IsResolvingFoulSequence())
        {
            if (isWaitingForYellowCardRoll)
            {
                string defenderName = selectedDefender != null ? selectedDefender.playerName : "the defender";
                if (pendingDangerousTackleFoul)
                {
                    sb.Append($"Press [R] to roll the leniency check for {defenderName}. Referee's leniency: {MatchManager.Instance.refereeLeniency}. Fail: straight red card. Pass: yellow card, ");
                }
                else
                {
                    string card = selectedDefender != null && selectedDefender.isBooked ? "second yellow — red card" : "yellow card";
                    sb.Append($"Press [R] to roll the leniency check for {defenderName}. Referee's leniency: {MatchManager.Instance.refereeLeniency}. Fail: {card}. Pass: no card, ");
                }
            }
            if (isWaitingForInjuryRoll) sb.Append($"Press [R] to roll the injury check for {MatchManager.Instance.LastTokenToTouchTheBallOnPurpose.playerName} whose Resilience is {MatchManager.Instance.LastTokenToTouchTheBallOnPurpose.resilience}, ");
            if (isWaitingForFoulDecision)
            {
                sb.Append(pendingFoulIsPenalty
                    ? "Press [A] to play on, or [F] to take a PENALTY!! "
                    : "Press [A] to play on, or [F] to take the foul, ");
            }
            if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2;
            return sb.ToString();
        }
        if (isWaitingForInterceptionDiceRoll)
        {
            sb.Append(BuildInterceptionRollInstruction());
            if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2;
            return sb.ToString();
        }
        if (isWaitingForTackleRoll)
        {
            sb.Append(BuildTackleRollInstruction());
            if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2;
            return sb.ToString();
        }
        if (isWaitingForGKWallDiveDecision && !isNutmegInProgress)
        {
            sb.Append(BuildGKDiveDecisionInstruction());
            if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2;
            return sb.ToString();
        }
        if (isAwaitingTokenSelection) sb.Append(GetTokenSelectionInstructions());
        if (isAwaitingHexDestination)
        {
            string movingTokenName = selectedToken != null ? selectedToken.playerName : "the selected player";
            if (isWaitingForNutmegDecisionWithoutMoving)
            {
                sb.Append($"Click on a Nutmeggable Defender to nutmeg immediately, press [N] to choose a nutmeg, or click on a Free Hex to move {movingTokenName} there, ");
            }
            else
            {
                sb.Append($"Click on a Free Hex to move {movingTokenName} there!, ");
            }
            if (HasVisibleDangerousTackleDestination(selectedToken))
            {
                sb.Append("Tackles from Purple Hexes are considered tackles from behind, ");
            }
        }
        if (isAwaitingHexDestination && isBallPickable && CanSelectedTokenCollectCurrentBall())
        {
            string movingTokenName = selectedToken != null ? selectedToken.playerName : "the selected player";
            if (MatchManager.Instance != null
                && MatchManager.Instance.offsideManager != null
                && MatchManager.Instance.offsideManager.ShouldWarnForToken(selectedToken))
            {
                sb.Append($"{movingTokenName} is in an offside position. Picking up the ball will call offside, ");
            }

            sb.Append($"Press [V] to pick up the ball with {movingTokenName}, ");
        }
        if (isAwaitingHexDestination && selectedToken != null && ballHex != null && !CanSelectedTokenCollectCurrentBall())
        {
            sb.Append($"{selectedToken?.playerName ?? "Selected player"} cannot collect this hanging pass, ");
        }
        if (isWaitingForNutmegDecision && !isWaitingForGKWallDiveDecision) sb.Append("Press [N] to nutmeg, or [X] to allow interceptions, ");
        if (lookingForNutmegVictim) sb.Append("Click on one of the Nutmeggable Defenders to choose which one to nutmeg, ");
        // if (isWaitingForSnapshotDecisionFromLoose)
        // {
        //     sb.Append($"Press [S] to take a Snapshot, or [X] to not take it and continue the movement phase, ");
        // }
        // else
        // {
            if (isWaitingForSnapshotDecision && isDribblerRunning && !isWaitingForGKWallDiveDecision && !isWaitingForInterceptionDiceRoll)
            {
                sb.Append(IsSnapshotSuppressedByFinalExtraMovement()
                    ? $"Press [X] to forfeit rest of remaining pace ({remainingDribblerPace}) and not shoot"
                    : $"Press [S] to take a Snapshot and forfeit remaining pace ({remainingDribblerPace}), or [X] to forfeit remaining pace and not shoot");
            }
            if (isWaitingForSnapshotDecision && !isDribblerRunning && !isWaitingForGKWallDiveDecision && !isWaitingForInterceptionDiceRoll)
            {
                sb.Append(IsSnapshotSuppressedByFinalExtraMovement()
                    ? "Press [X] to end your move, "
                    : "Press [S] to take a Snapshot, or [X] to end your move, ");
            }
            string selectedTokenName = selectedToken != null ? selectedToken.playerName : "the selected player";
            if (isDribblerRunning && !isWaitingForGKWallDiveDecision && !isWaitingForReposition &&!isWaitingForInterceptionDiceRoll && !isWaitingForSnapshotDecision && !isWaitingForNutmegDecision && !isWaitingForTackleRoll) sb.Append($"Press [X] to forfeit {selectedTokenName}'s remaining pace ({remainingDribblerPace}), ");
            if (isWaitingForTackleDecision) sb.Append(BuildTackleDecisionInstruction(selectedTokenName, false));
            if (isWaitingForTackleDecisionWithoutMoving) sb.Append(BuildTackleDecisionInstruction(selectedTokenName, true));
            if (isWaitingForReposition && isNutmegInProgress && !isSuccessfulTackleRepositionPending) sb.Append($"Click on a Reposition Hex to move {repositionWinner.playerName} there! (you cannot stay there due the the nutmeg), ");
            if (isWaitingForReposition && (!isNutmegInProgress || isSuccessfulTackleRepositionPending)) sb.Append($"Click on a Reposition Hex to move {repositionWinner.playerName} there! Press [X] to stay put, ");
        // }

        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2; // Safely trim trailing comma + space
        return sb.ToString();
    }

    public void PopulateRoomDecisionContext(RoomDecisionContext context)
    {
        if (activeDuelPanel != null && activeDuelPanel.IsOpen && !activeDuelPanel.IsAwaitingRoll) return;
        if (context == null || IsResolvingReposition)
        {
            return;
        }

        if (!isActivated && isAvailable && !IsThrowInOwningNonMovementDecision())
        {
            context.AddKeyActionCandidate(
                nameof(MovementPhaseManager),
                RoomActionType.StartMovement,
                RoomDecisionStep.ChooseActionType,
                "M",
                "Press [M] to start a Movement Phase");
            return;
        }

        if (!isActivated)
        {
            return;
        }

        PopulateMovementPhaseKeys(context);

        // Once a token has been selected, the next automated decision is its
        // destination (or the phase forfeit), not selecting a mover again.
        // Gameplay keeps token selection open so a human can switch players,
        // but exposing those choices to automation can re-click one token forever.
        if (isAwaitingTokenSelection && selectedToken == null)
        {
            context.AddActionSummary(BuildMovementTokenSelectionSummary());
            foreach (PlayerToken token in GetSelectableMovementTokens())
            {
                context.AddTokenActionCandidate(
                    nameof(MovementPhaseManager),
                    RoomActionType.StartMovement,
                    RoomDecisionStep.ChooseActor,
                    token,
                    $"Select {FormatDecisionTokenName(token)} to move");
            }
        }

        if (lookingForNutmegVictim)
        {
            context.AddActionSummary(BuildNamedTokenSummary("Click a nutmeggable defender", nutmeggableDefenders));
            foreach (PlayerToken defender in nutmeggableDefenders)
            {
                context.AddTargetTokenActionCandidate(
                    nameof(MovementPhaseManager),
                    RoomActionType.Nutmeg,
                    RoomDecisionStep.ChooseTarget,
                    defender,
                    $"Nutmeg {FormatDecisionTokenName(defender)}");
            }
        }

        if (isAwaitingHexDestination && hexGrid != null)
        {
            context.AddActionSummary("Click a highlighted hex");
            foreach (HexCell hex in hexGrid.highlightedHexes)
            {
                if (hex != null)
                {
                    context.AddHexActionCandidate(
                        nameof(MovementPhaseManager),
                        RoomActionType.StartMovement,
                        RoomDecisionStep.ChooseTarget,
                        hex,
                        $"Move to hex {hex.coordinates}",
                        actor: selectedToken);
                }
            }
        }

        if (isWaitingForReposition)
        {
            context.AddActionSummary("Click a highlighted reposition hex");
            foreach (HexCell hex in repositionHexes)
            {
                if (hex != null)
                {
                    context.AddHexActionCandidate(
                        nameof(MovementPhaseManager),
                        RoomActionType.SetupMove,
                        RoomDecisionStep.ChooseTarget,
                        hex,
                        $"Reposition to hex {hex.coordinates}",
                        actor: repositionWinner);
                }
            }
        }
    }

    private void PopulateMovementPhaseKeys(RoomDecisionContext context)
    {
        if (IsResolvingFoulSequence())
        {
            if (isWaitingForYellowCardRoll || isWaitingForInjuryRoll)
            {
                AddMovementKeyCandidate(context, "R", RoomActionType.Roll, RoomDecisionStep.Roll, "Press [R] to roll for the foul sequence");
            }

            if (isWaitingForFoulDecision)
            {
                AddMovementKeyCandidate(context, "A", RoomActionType.FoulAdvantage, RoomDecisionStep.InterruptionChoice, "Press [A] to play advantage");
                AddMovementKeyCandidate(context, "F", RoomActionType.Foul, RoomDecisionStep.InterruptionChoice, "Press [F] to accept the foul");
            }

            return;
        }

        if (isWaitingForInterceptionDiceRoll || isWaitingForTackleRoll)
        {
            AddMovementKeyCandidate(context, "R", RoomActionType.Roll, RoomDecisionStep.Roll, "Press [R] to roll for the Movement Phase interaction");
        }

        if (isWaitingForNutmegDecision || isWaitingForNutmegDecisionWithoutMoving)
        {
            AddMovementKeyCandidate(context, "N", RoomActionType.Nutmeg, RoomDecisionStep.InterruptionChoice, "Press [N] to attempt a nutmeg");
        }

        if (isWaitingForNutmegDecision || isWaitingForNutmegDecisionWithoutMoving || isWaitingForReposition)
        {
            AddMovementKeyCandidate(context, "X", RoomActionType.Decline, RoomDecisionStep.InterruptionChoice, "Press [X] to decline", isForfeit: true);
        }

        if (isWaitingForGKWallDiveDecision)
        {
            AddMovementKeyCandidate(
                context,
                "D",
                RoomActionType.GoalkeeperSave,
                RoomDecisionStep.InterruptionChoice,
                "Press [D] to dive at feet with the goalkeeper",
                executionCommand: "goalkeeper_wall_dive");
            AddMovementKeyCandidate(
                context,
                "N",
                RoomActionType.Decline,
                RoomDecisionStep.InterruptionChoice,
                "Press [N] to keep the goalkeeper in place",
                executionCommand: "goalkeeper_wall_no_dive");
        }

        if (isWaitingForSnapshotDecision && !isWaitingForGKWallDiveDecision && !isWaitingForInterceptionDiceRoll)
        {
            if (!IsSnapshotSuppressedByFinalExtraMovement())
            {
                AddMovementKeyCandidate(context, "S", RoomActionType.Shot, RoomDecisionStep.InterruptionChoice, "Press [S] to take the Snapshot");
            }

            AddMovementKeyCandidate(context, "X", RoomActionType.ContinueWithoutShot, RoomDecisionStep.InterruptionChoice, "Press [X] to continue without shooting", isForfeit: true);
        }

        if (isDribblerRunning && !isWaitingForGKWallDiveDecision && !isWaitingForReposition && !isWaitingForInterceptionDiceRoll && !isWaitingForSnapshotDecision && !isWaitingForNutmegDecision && !isWaitingForTackleRoll)
        {
            AddMovementKeyCandidate(context, "X", RoomActionType.Decline, RoomDecisionStep.InterruptionChoice, "Press [X] to stop movement", isForfeit: true);
        }

        if (isWaitingForTackleDecision || isWaitingForTackleDecisionWithoutMoving)
        {
            bool outsideBoxGoalkeeperChallenge = IsCurrentOutsideBoxGoalkeeperChallengeCandidate();
            if (outsideBoxGoalkeeperChallenge)
            {
                AddMovementKeyCandidate(
                    context,
                    "D",
                    RoomActionType.GoalkeeperSave,
                    RoomDecisionStep.InterruptionChoice,
                    $"Press [D] for hands outside the box (Saving {(selectedDefender != null ? selectedDefender : selectedToken)?.saving}; win/tie = straight red and free kick)",
                    executionCommand: "outside_box_goalkeeper_hands_dive");
                AddMovementKeyCandidate(
                    context,
                    "T",
                    RoomActionType.Tackle,
                    RoomDecisionStep.InterruptionChoice,
                    "Press [T] to tackle with feet outside the box (Tackling 0)",
                    executionCommand: "outside_box_goalkeeper_foot_tackle");
                AddMovementKeyCandidate(
                    context,
                    "N",
                    RoomActionType.Decline,
                    RoomDecisionStep.InterruptionChoice,
                    "Press [N] to stand there without challenging",
                    executionCommand: "outside_box_goalkeeper_no_challenge");
            }
            else
            {
                AddMovementKeyCandidate(
                    context,
                    "T",
                    RoomActionType.Tackle,
                    RoomDecisionStep.InterruptionChoice,
                    "Press [T] to tackle",
                    executionCommand: "tackle");
                AddMovementKeyCandidate(
                    context,
                    "N",
                    RoomActionType.Decline,
                    RoomDecisionStep.InterruptionChoice,
                    "Press [N] to stand there without tackling",
                    executionCommand: "no_tackle");
            }
        }

        if (isAwaitingHexDestination && isBallPickable && CanSelectedTokenCollectCurrentBall())
        {
            AddMovementKeyCandidate(context, "V", RoomActionType.StartMovement, RoomDecisionStep.InterruptionChoice, "Press [V] to collect the ball");
        }

        if (isAwaitingTokenSelection)
        {
            AddMovementKeyCandidate(context, "X", RoomActionType.Decline, RoomDecisionStep.InterruptionChoice, "Press [X] to end Movement Phase selection", isForfeit: true);
        }
    }

    private static void AddMovementKeyCandidate(
        RoomDecisionContext context,
        string key,
        RoomActionType actionType,
        RoomDecisionStep step,
        string label,
        bool isForfeit = false,
        string executionCommand = "")
    {
        context.AddKeyActionCandidate(
            nameof(MovementPhaseManager),
            actionType,
            step,
            key,
            label,
            executionCommand: executionCommand,
            isForfeit: isForfeit);
    }

    private static bool IsThrowInOwningNonMovementDecision()
    {
        ThrowInManager throwInManager = FindAnyObjectByType<ThrowInManager>();
        return throwInManager != null
            && throwInManager.isActivated
            && !throwInManager.isRunningMandatoryMovement
            && !throwInManager.isRunningOptionalMovement;
    }

    private static string FormatDecisionTokenName(PlayerToken token)
    {
        if (token == null)
        {
            return "the selected player";
        }

        return !string.IsNullOrWhiteSpace(token.playerName) ? token.playerName : token.name;
    }

    private IEnumerable<PlayerToken> GetSelectableMovementTokens()
    {
        IEnumerable<PlayerToken> tokens = MatchManager.Instance?.playerTokenManager?.allTokens;
        if (tokens == null)
        {
            tokens = FindObjectsByType<PlayerToken>();
        }

        foreach (PlayerToken token in tokens)
        {
            if (IsSelectableMovementToken(token) && HasAnyLegalMovementOutcome(token))
            {
                yield return token;
            }
        }
    }

    public IReadOnlyList<PlayerToken> GetSelectableMovementTokensForDecisionPreview()
    {
        return GetSelectableMovementTokens().ToList();
    }

    private bool HasAnyLegalMovementOutcome(PlayerToken token)
    {
        if (token == null || hexGrid == null || token.GetCurrentHex() == null)
        {
            return false;
        }

        int movementRange = isMovementPhase2f2
            ? movementRange2f2
            : token.IsDribbler
                ? 1
                : token.pace;
        if (movementRange > 0)
        {
            (List<HexCell> reachableHexes, _) = GetReachableMovementData(token, movementRange);
            foreach (HexCell hex in reachableHexes)
            {
                if (hex == null
                    || hex.isAttackOccupied
                    || hex.isDefenseOccupied
                    || IsThrowInProtectedDefenderDestination(token, hex))
                {
                    continue;
                }

                if (hex.isInGoal == 0 || CanDribblerWalkIntoOpponentGoal(token, hex))
                {
                    return true;
                }
            }
        }

        if (!isMovementPhaseDef)
        {
            // Walled in on every side, the player on the ball can still nutmeg somebody.
            return token.IsDribbler
                && (isMovementPhase2f2 ? movementRange2f2 : token.pace) >= 2
                && GetNutmeggableDefenders(token, hexGrid).Count > 0;
        }

        PlayerToken ballHolder = ball?.GetCurrentHex()?.GetOccupyingToken();
        HexCell tokenHex = token.GetCurrentHex();
        HexCell ballHolderHex = ballHolder?.GetCurrentHex();
        return ballHolder != null
            && ballHolder.isAttacker
            && ballHolderHex != null
            && ballHolderHex.GetNeighbors(hexGrid).Contains(tokenHex)
            && !IsThrowInTackleWithoutMovingBlocked(token);
    }

    private bool IsSelectableMovementToken(PlayerToken token)
    {
        if (token == null || token.isSentOff || token.GetCurrentHex() == null)
        {
            return false;
        }

        if (movedTokens.Contains(token) || stunnedTokens.Contains(token))
        {
            return false;
        }

        if ((headerManager != null && headerManager.attackerWillJump.Contains(token))
            || (headerManager != null && headerManager.defenderWillJump.Contains(token)))
        {
            return false;
        }

        if (IsThrowInRestrictedTaker(token))
        {
            return false;
        }

        if (isMovementPhaseAttack)
        {
            return token.isAttacker;
        }

        if (isMovementPhaseDef)
        {
            if (token.isAttacker)
            {
                return false;
            }

            if (throwInProtectedHex == null) return true;
            List<PlayerToken> defendersInsideThrowInZone = GetThrowInDefendersWhoMustLeave();
            return defendersInsideThrowInZone.Count == 0 || defendersInsideThrowInZone.Contains(token);
        }

        if (isMovementPhase2f2)
        {
            return token.isAttacker;
        }

        return false;
    }

    private string BuildMovementTokenSelectionSummary()
    {
        string tokenType = isMovementPhaseDef ? "defender" : "attacker";
        List<string> excludedNames = GetMovementTokenSelectionExclusionNames();
        if (excludedNames.Count == 0)
        {
            return $"Click a {tokenType}";
        }

        return $"Click a {tokenType}, excluding {string.Join(", ", excludedNames)}";
    }

    private List<string> GetMovementTokenSelectionExclusionNames()
    {
        IEnumerable<PlayerToken> tokens = MatchManager.Instance?.playerTokenManager?.allTokens;
        if (tokens == null)
        {
            tokens = FindObjectsByType<PlayerToken>();
        }

        bool wantDefenders = isMovementPhaseDef;
        List<string> excluded = new List<string>();
        foreach (PlayerToken token in tokens)
        {
            if (token == null || token.GetCurrentHex() == null || token.isSentOff)
            {
                continue;
            }

            if (wantDefenders == token.isAttacker)
            {
                continue;
            }

            if (IsMovementTokenUnavailableForSummary(token))
            {
                excluded.Add(FormatTokenName(token));
            }
        }

        return excluded.Distinct().ToList();
    }

    private bool IsMovementTokenUnavailableForSummary(PlayerToken token)
    {
        if (token == null)
        {
            return false;
        }

        return movedTokens.Contains(token)
            || stunnedTokens.Contains(token)
            || stunnedforNext.Contains(token)
            || (headerManager != null && headerManager.attackerWillJump.Contains(token))
            || (headerManager != null && headerManager.defenderWillJump.Contains(token))
            || IsThrowInRestrictedTaker(token);
    }

    private static string BuildNamedTokenSummary(string prefix, IEnumerable<PlayerToken> tokens)
    {
        List<string> names = tokens?
            .Where(token => token != null)
            .Select(FormatTokenName)
            .Distinct()
            .ToList() ?? new List<string>();

        return names.Count == 0
            ? prefix
            : $"{prefix}: {string.Join(", ", names)}";
    }

    private static string FormatTokenName(PlayerToken token)
    {
        if (token == null)
        {
            return string.Empty;
        }

        string tokenName = !string.IsNullOrWhiteSpace(token.playerName) ? token.playerName : token.name;
        return token.jerseyNumber > 0 ? $"{token.jerseyNumber}. {tokenName}" : tokenName;
    }

    private string BuildInterceptionRollInstruction()
    {
        string defenderName = selectedDefender != null
            ? selectedDefender.playerName
            : eligibleDefenders != null && eligibleDefenders.Count > 0 && eligibleDefenders[0] != null
                ? eligibleDefenders[0].playerName
                : "the defender";
        return $"Press [R] to roll for interception with {defenderName}, ";
    }

    private string BuildTackleRollInstruction()
    {
        if (!isNutmegInProgress)
        {
            if (!tackleDefenderRolled && isGkWallDiveInProgress)
            {
                return BuildGKDiveGoalkeeperRollInstruction();
            }

            if (!tackleDefenderRolled)
            {
                string defenderName = selectedDefender != null ? selectedDefender.playerName : "the defender";
                string foulRiskText = BuildTackleFoulRiskInstruction();
                return $"Press [R] to roll with {defenderName} for the tackle. {GetDefenderGroundDuelSkillLabel(selectedDefender)}{foulRiskText}, ";
            }

            if (isGkWallDiveInProgress)
            {
                return BuildGKDiveDribblerRollInstruction();
            }

            PlayerToken dribbler = MatchManager.Instance.LastTokenToTouchTheBallOnPurpose;
            int threshold = IsCurrentTackleDangerous(dribbler, selectedDefender) ? 2 : FOUL_THRESHOLD;
            int defenderTotal = GameplayScore.Total(GetDefenderGroundDuelSkill(selectedDefender), defenderDiceRoll);
            string need = DuelRollGuidance.ForDribbler(dribbler.dribbling, defenderTotal,
                defenderDiceRoll == 50, defenderDiceRoll <= threshold);
            return $"Press [R] to roll with {dribbler.playerName} for the tackle. Dribbling: {dribbler.dribbling}; {need}, ";
        }

        if (!tackleDefenderRolled && nutmegVictim != null)
        {
            return $"Press [R] to roll with {nutmegVictim.playerName} for the nutmeg. {GetDefenderGroundDuelSkillLabel(nutmegVictim)}+1 = {GetDefenderGroundDuelSkill(nutmegVictim) + 1}; needs {FOUL_THRESHOLD + 1}+ to avoid a foul, ";
        }

        if (tackleDefenderRolled)
        {
            PlayerToken attackerToken = MatchManager.Instance.LastTokenToTouchTheBallOnPurpose;
            if (attackerToken != null)
            {
                return $"Press [R] to roll with {attackerToken.playerName} for the nutmeg. Dribbling: {attackerToken.dribbling}; {BuildNutmegAttackerRollNeed(attackerToken)}, ";
            }
        }

        return "Press [R] to roll for the tackle, ";
    }

    private string BuildGKDiveDecisionInstruction()
    {
        PlayerToken goalkeeper = gkWallDiveGoalkeeper;
        if (goalkeeper == null)
        {
            return "Press [D] to dive with the GK, or [N] not to dive, ";
        }

        return $"Press [D] to dive with {goalkeeper.playerName}, or [N] not to dive. {FormatGKDiveSaving(goalkeeper)}. {BuildGKDiveFoulRiskInstruction()}, ";
    }

    private string BuildGKDiveGoalkeeperRollInstruction()
    {
        PlayerToken goalkeeper = selectedDefender != null ? selectedDefender : gkWallDiveGoalkeeper;
        if (goalkeeper == null)
        {
            return "Press [R] to roll for the GK dive, ";
        }

        string handballRisk = IsOutsideBoxGoalkeeperDiveInProgress() ? " Win/tie = handball, straight red and free kick." : "";
        return $"Press [R] to roll with {goalkeeper.playerName} for the GK dive. {FormatGKDiveSaving(goalkeeper)}. {BuildGKDiveFoulRiskInstruction()}.{handballRisk}, ";
    }

    private string BuildGKDiveDribblerRollInstruction()
    {
        PlayerToken dribbler = MatchManager.Instance != null
            ? MatchManager.Instance.LastTokenToTouchTheBallOnPurpose
            : null;
        if (dribbler == null)
        {
            dribbler = selectedToken;
        }

        if (dribbler == null)
        {
            return "Press [R] to roll for the dribbler, ";
        }

        PlayerToken goalkeeper = selectedDefender != null ? selectedDefender : gkWallDiveGoalkeeper;
        if (goalkeeper == null)
        {
            return $"Press [R] to roll with {dribbler.playerName} for the GK dive. Dribbling {dribbler.dribbling}, ";
        }

        int defenderTotal = GameplayScore.Total(goalkeeper.saving, defenderDiceRoll, gkWallDiveSavingPenalty);
        string needText = DuelRollGuidance.ForDribbler(dribbler.dribbling, defenderTotal,
            defenderDiceRoll == 50, defenderDiceRoll <= (IsCurrentTackleDangerous(dribbler, goalkeeper) ? 2 : FOUL_THRESHOLD),
            IsCurrentBallHexInOpponentPenaltyBox(), CurrentGroundDuelPresentation);

        return $"Press [R] to roll with {dribbler.playerName} for the GK dive. Dribbling {dribbler.dribbling} vs GK total {defenderTotal}; {needText}, ";
    }

    private string FormatGKDiveSaving(PlayerToken goalkeeper)
    {
        if (goalkeeper == null)
        {
            return "Saving";
        }

        if (gkWallDiveSavingPenalty == 0)
        {
            return $"Saving {goalkeeper.saving}";
        }

        int effectiveSaving = GameplayScore.EffectiveAttribute(goalkeeper.saving, gkWallDiveSavingPenalty);
        if (gkWallDiveSavingPenalty > 0)
        {
            return $"Saving: {goalkeeper.saving}+{gkWallDiveSavingPenalty}={effectiveSaving}";
        }

        return $"Saving: {goalkeeper.saving}-{Mathf.Abs(gkWallDiveSavingPenalty)}={effectiveSaving}";
    }

    private string BuildNutmegAttackerRollNeed(PlayerToken attackerToken)
    {
        if (attackerToken == null || nutmegVictim == null)
        {
            return "roll to resolve";
        }

        int defenderTotal = defenderDiceRoll == 50
            ? 50
            : GameplayScore.Total(nutmegVictim.tackling, defenderDiceRoll, 1);
        return DuelRollGuidance.ForDribbler(attackerToken.dribbling, defenderTotal,
            defenderDiceRoll == 50, defenderDiceRoll <= FOUL_THRESHOLD);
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

        if (isWaitingForReposition && repositionWinner != null)
        {
            return repositionWinner.isHomeTeam;
        }

        if (isWaitingForYellowCardRoll && selectedDefender != null)
        {
            return selectedDefender.isHomeTeam;
        }

        if ((isWaitingForInjuryRoll || isWaitingForFoulDecision) && MatchManager.Instance.LastTokenToTouchTheBallOnPurpose != null)
        {
            return MatchManager.Instance.LastTokenToTouchTheBallOnPurpose.isHomeTeam;
        }

        if (isWaitingForGKWallDiveDecision && gkWallDiveGoalkeeper != null)
        {
            return gkWallDiveGoalkeeper.isHomeTeam;
        }

        if (lookingForNutmegVictim || isWaitingForNutmegDecision || isWaitingForNutmegDecisionWithoutMoving || isWaitingForSnapshotDecision)
        {
            return attackingTeamIsHome;
        }

        if (isWaitingForInterceptionDiceRoll || isWaitingForTackleDecision || isWaitingForTackleDecisionWithoutMoving)
        {
            return !attackingTeamIsHome;
        }

        if (isWaitingForTackleRoll)
        {
            if (isNutmegInProgress)
            {
                if (!tackleDefenderRolled && nutmegVictim != null)
                {
                    return nutmegVictim.isHomeTeam;
                }

                if (MatchManager.Instance.LastTokenToTouchTheBallOnPurpose != null)
                {
                    return MatchManager.Instance.LastTokenToTouchTheBallOnPurpose.isHomeTeam;
                }
            }

            if (!tackleDefenderRolled && selectedDefender != null)
            {
                return selectedDefender.isHomeTeam;
            }

            if (MatchManager.Instance.LastTokenToTouchTheBallOnPurpose != null)
            {
                return MatchManager.Instance.LastTokenToTouchTheBallOnPurpose.isHomeTeam;
            }
        }

        if (isMovementPhaseDef)
        {
            return !attackingTeamIsHome;
        }

        return attackingTeamIsHome;
    }

    private void RefreshHeldReachOverlay()
    {
        bool ctrlHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
        bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        bool lHeld = Input.GetKey(KeyCode.L);
        bool uHeld = Input.GetKey(KeyCode.U);

        bool canShowOverlay = CanShowHeldReachOverlay();
        bool nextShowAttack = canShowOverlay && ctrlHeld && lHeld && !shiftHeld && !uHeld;
        bool nextShowDefense = canShowOverlay && ctrlHeld && shiftHeld && lHeld && !uHeld;
        bool nextShowSafeDribbler = canShowOverlay && ctrlHeld && shiftHeld && uHeld && !lHeld;

        if (showAttackerReachOverlay == nextShowAttack
            && showDefenderReachOverlay == nextShowDefense
            && showSafeDribblerReachOverlay == nextShowSafeDribbler)
        {
            return;
        }

        showAttackerReachOverlay = nextShowAttack;
        showDefenderReachOverlay = nextShowDefense;
        showSafeDribblerReachOverlay = nextShowSafeDribbler;
        ApplyHeldReachOverlay();
    }

    private void ApplyHeldReachOverlay()
    {
        ClearHeldReachOverlay();

        if (!showAttackerReachOverlay && !showDefenderReachOverlay && !showSafeDribblerReachOverlay)
        {
            return;
        }

        if (showSafeDribblerReachOverlay)
        {
            ApplySafeDribblerReachOverlay();
            return;
        }

        IEnumerable<PlayerToken> tokens = showAttackerReachOverlay
            ? GetOverlayAttackers()
            : GetOverlayDefenders();
        string overlayReason = showAttackerReachOverlay ? "ReachOverlayAttacker" : "ReachOverlayDefender";

        foreach (PlayerToken token in tokens)
        {
            if (!IsTokenEligibleForHeldReachOverlay(token))
            {
                continue;
            }

            int movementRange = GetOverlayMovementRange(token);
            if (movementRange <= 0)
            {
                continue;
            }

            (List<HexCell> reachableHexes, _) = GetReachableMovementData(token, movementRange);
            foreach (HexCell hex in reachableHexes)
            {
                if (hex == null || hex.isAttackOccupied || hex.isDefenseOccupied)
                {
                    continue;
                }

                if (heldReachOverlayHexes.Add(hex))
                {
                    hex.HighlightHex(overlayReason);
                }
            }
        }
    }

    private void ApplySafeDribblerReachOverlay()
    {
        PlayerToken dribbler = GetOverlayDribbler();
        if (dribbler == null || !IsTokenEligibleForHeldReachOverlay(dribbler))
        {
            return;
        }

        int dribblerRange = GetOverlayMovementRange(dribbler);
        if (dribblerRange <= 0)
        {
            return;
        }

        (List<HexCell> dribblerReachableHexes, _) = GetReachableMovementData(dribbler, dribblerRange);
        HashSet<HexCell> defenderThreatHexes = BuildHeldOverlayDefenderThreatHexes();

        foreach (HexCell destination in dribblerReachableHexes)
        {
            if (destination == null || destination.isAttackOccupied || destination.isDefenseOccupied)
            {
                continue;
            }

            if (!IsSafeDribblerDestination(destination, defenderThreatHexes))
            {
                continue;
            }

            if (heldReachOverlayHexes.Add(destination))
            {
                destination.HighlightHex("ReachOverlayDribblerSafe");
            }
        }
    }

    private void ClearHeldReachOverlay()
    {
        if (hexGrid == null)
        {
            heldReachOverlayHexes.Clear();
            return;
        }

        foreach (HexCell hex in heldReachOverlayHexes)
        {
            if (hex != null)
            {
                hex.ResetHighlight();
            }
        }

        heldReachOverlayHexes.Clear();

        RestoreHighlightsAfterHeldOverlay();
    }

    private bool CanShowHeldReachOverlay()
    {
        return isActivated
            && MatchManager.Instance != null
            && MatchManager.Instance.difficulty_level == 1
            && !isWaitingForInterceptionDiceRoll
            && !isWaitingForReposition
            && !isWaitingForTackleRoll
            && !isWaitingForNutmegDecision
            && !isWaitingForNutmegDecisionWithoutMoving
            && !lookingForNutmegVictim
            && !isPlayerMoving;
    }

    private void RestoreHighlightsAfterHeldOverlay()
    {
        if (isAwaitingHexDestination && selectedToken != null && lastMovementHighlightRange > 0)
        {
            RefreshMovementDestinationHighlights();
        }
    }

    private IEnumerable<PlayerToken> GetOverlayAttackers()
    {
        foreach (HexCell attackerHex in hexGrid.GetAttackerHexes())
        {
            PlayerToken token = attackerHex?.GetOccupyingToken();
            if (token != null)
            {
                yield return token;
            }
        }
    }

    private IEnumerable<PlayerToken> GetOverlayDefenders()
    {
        foreach (PlayerToken token in hexGrid.GetDefenders())
        {
            if (token != null)
            {
                yield return token;
            }
        }
    }

    private PlayerToken GetOverlayDribbler()
    {
        if (selectedToken != null && selectedToken.IsDribbler)
        {
            return selectedToken;
        }

        PlayerToken ballHolder = ball?.GetCurrentHex()?.GetOccupyingToken();
        if (ballHolder != null && ballHolder.IsDribbler)
        {
            return ballHolder;
        }

        return null;
    }

    private HashSet<HexCell> BuildHeldOverlayDefenderThreatHexes()
    {
        HashSet<HexCell> threatenedHexes = new();

        foreach (PlayerToken defender in GetOverlayDefenders())
        {
            if (!IsTokenEligibleForHeldReachOverlay(defender))
            {
                continue;
            }

            HexCell defenderHex = defender.GetCurrentHex();
            if (defenderHex != null)
            {
                threatenedHexes.Add(defenderHex);
            }

            int movementRange = GetOverlayMovementRange(defender);
            if (movementRange <= 0)
            {
                continue;
            }

            (List<HexCell> reachableHexes, _) = GetReachableMovementData(defender, movementRange);
            foreach (HexCell reachableHex in reachableHexes)
            {
                if (reachableHex != null)
                {
                    threatenedHexes.Add(reachableHex);
                }
            }
        }

        return threatenedHexes;
    }

    private bool IsSafeDribblerDestination(HexCell destination, HashSet<HexCell> defenderThreatHexes)
    {
        if (destination == null)
        {
            return false;
        }

        if (defenderThreatHexes.Contains(destination))
        {
            return false;
        }

        foreach (HexCell neighbor in destination.GetNeighbors(hexGrid))
        {
            if (neighbor != null && defenderThreatHexes.Contains(neighbor))
            {
                return false;
            }
        }

        return true;
    }

    private bool IsTokenEligibleForHeldReachOverlay(PlayerToken token)
    {
        if (token == null || token.GetCurrentHex() == null || token.isSentOff)
        {
            return false;
        }

        if (movedTokens.Contains(token))
        {
            return false;
        }

        if (stunnedTokens.Contains(token))
        {
            return false;
        }

        if (headerManager.attackerWillJump.Contains(token) || headerManager.defenderWillJump.Contains(token))
        {
            return false;
        }

        return true;
    }

    private int GetOverlayMovementRange(PlayerToken token)
    {
        if (token == null)
        {
            return 0;
        }

        if (token == selectedToken && token.IsDribbler && isDribblerRunning)
        {
            return Mathf.Max(0, remainingDribblerPace);
        }

        if (isMovementPhase2f2 && token.isAttacker)
        {
            return movementRange2f2;
        }

        return Mathf.Max(1, token.pace);
    }

    private string GetTokenSelectionInstructions()
    {
        int movesRemaining;
        string sectionName;

        if (isMovementPhaseAttack)
        {
            movesRemaining = Mathf.Max(0, maxAttackerMoves - attackersMoved);
            sectionName = "Attacking";
        }
        else if (isMovementPhaseDef)
        {
            movesRemaining = Mathf.Max(0, maxDefenderMoves - defendersMoved);
            sectionName = "Defending";
        }
        else
        {
            movesRemaining = Mathf.Max(0, maxAttackerMovesIn2f2 - attackersMovedIn2f2);
            sectionName = "2f2";
        }

        return $"Click on a Player to Select them for Movement! Press [X] to forfeit {movesRemaining} remaining moves of {sectionName} part of phase, ";
    }
    public bool IsDribblerinOpponentPenaltyBox(PlayerToken token)
    {
        if (token == null || token.GetCurrentHex() == null || ball == null || MatchManager.Instance == null)
        {
            return false;
        }

        HexCell currentBallHex = ball.GetCurrentHex();
        if (currentBallHex == null
            || currentBallHex != token.GetCurrentHex()
            || !MatchManager.Instance.attackHasPossession
            || !currentBallHex.isAttackOccupied
            || !token.isAttacker)
        {
            return false;
        }

        return IsBallHexInOpponentPenaltyBox(currentBallHex);
    }

    private bool IsCurrentBallHexInOpponentPenaltyBox()
    {
        if (ball == null)
        {
            return false;
        }

        return IsBallHexInOpponentPenaltyBox(ball.GetCurrentHex());
    }

    private bool IsBallHexInOpponentPenaltyBox(HexCell currentBallHex)
    {
        if (currentBallHex == null || MatchManager.Instance == null)
        {
            return false;
        }

        MatchManager.TeamAttackingDirection attackingDirection;
        if (MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home)
        {
            attackingDirection = MatchManager.Instance.homeTeamDirection;
        }
        else
        {
            attackingDirection = MatchManager.Instance.awayTeamDirection;
        }
        // If the ball/foul hex is in the attacker's opponent penalty box.
        if (
            (
                attackingDirection == MatchManager.TeamAttackingDirection.LeftToRight // Attackers shoot to the Right
                && currentBallHex.isInPenaltyBox == 1 // In Right PenaltyBox
                && currentBallHex.coordinates.x > 0 // Ball is in the right half of pitch
            )
            ||
            (
                attackingDirection == MatchManager.TeamAttackingDirection.RightToLeft // Attackers shoot to the Left
                && currentBallHex.isInPenaltyBox == -1 // In Left PenaltyBox
                && currentBallHex.coordinates.x < 0 // Ball is in the left half of pitch
            )
        )
        {
            return true;
        }

        return false;
    }

}
