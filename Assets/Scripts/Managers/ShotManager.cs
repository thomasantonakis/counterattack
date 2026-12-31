using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

public partial class ShotManager : MonoBehaviour
{
    public const int SnapshotDefenderMovementRange = 2;
    private const string FreeKickShotType = "freeKick";
    private const string PenaltyShotType = "penalty";
    private const float ShotTargetElevation = 0.07f;

    [Header("Dependencies")]
    public MovementPhaseManager movementPhaseManager;
    public HeaderManager headerManager;
    public GameInputManager gameInputManager;
    public GroundBallManager groundBallManager;
    public LooseBallManager looseBallManager;
    public FinalThirdManager finalThirdManager;
    public LongBallManager longBallManager;
    public OutOfBoundsManager outOfBoundsManager;
    public GoalKeeperManager goalKeeperManager;
    public GoalFlowManager goalFlowManager;
    public GKPushManager gkPushManager;
    public HelperFunctions helperFunctions;
    public HexGrid hexGrid;
    public Ball ball;
    [Header("Flags")]
    public bool isAvailable = false;
    public bool isActivated = false;  // Tracks if a shot is active
    public bool isWaitingforBlockerSelection = false;  // Tracks if we are waiting to select a blocker
    public bool isWaitingforBlockerMovement = false;  // Tracks if we are waiting for the selected blocker to move
    public bool IsMovingSnapshotBlocker { get; private set; }
    public bool isWaitingForTargetSelection = false;  // Tracks if we are waiting for shot target selection
    public bool isWaitingForBlockDiceRoll = false;  // Tracks we are in the Blocking Phase
    public bool isWaitingForShotRoll = false;  // Tracks we are in the Blocking Phase
    public bool isWaitingForGKDiceRoll = false;
    public bool isWaitingforHandlingTest = false;
    public bool isWaitingForSaveandHoldScenario = false;
    public bool isWaitingForOutsideBoxGKShotDecision = false;
    public bool gkWasOfferedMoveForBox = false;
    public bool isWaitingForSnapshotDecisionFromLoose = false;
    public bool isWaitingForShotCommitConfirmation = false;
    public string shotType; // "snapshot" or "fullPower"
    [Header("Important Runtime Items")]
    public PlayerToken shooter; // The token that is shooting
    public int totalShotPower;
    public int shooterRoll;
    public string boxPenalty;
    public string snapPenalty;
    public string difficultPenalty;
    public string shootingPenaltyInfo;
    private bool shooterRollWasJackpot;
    public PlayerToken tokenMoveforDeflection; // The token that is shooting
    public HexCell targetHex; // The CanShootTo hex selected by the attacker
    public HexCell saveHex; // The hex (if any) where the GK will make the save on.
    public HexCell currentDefenderBlockingHex; // The Hex of the defender currently attempting to intercept
    private List<HexCell> trajectoryPath; // The list of hexes the ball will travel through
    private List<ShotInteraction> interceptors = new(); // Defenders trying to interact with the shot
    private ShotInteraction currentShotInteraction;
    private readonly List<ShotInteraction> expectedGoalOutfieldBlockInteractions = new();
    private ShotInteraction expectedGoalGkSaveInteraction;
    private bool expectedGoalLogged;
    public List<PlayerToken> alreadyInterceptedDefs;

    // Header-at-goal specific
    public bool isHeaderAtGoal = false;
    private int headerAttackerTotalScore;
    private PlayerToken headerAttacker;
    private HexCell headerTargetHex;
    private int headerGkPenalty = 0;
    private readonly List<HexCell> shotCommitPreviewTargets = new();
    private readonly List<HexCell> shotCommitPreviewPath = new();
    private HexCell shotCommitPreviewOriginHex;
    private HexCell freeKickShotOriginHex;
    private HexCell penaltyShotOriginHex;
    private HexCell hoveredShotCommitPreviewTarget;
    private readonly List<HexCell> shotTargetSelectionTargets = new();
    private readonly List<HexCell> targetSelectionPreviewPath = new();
    private HexCell hoveredTargetSelectionPreviewTarget;
    private HexCell targetSelectionPreviewSaveHex;
    private MatchManager.MatchActionKind committedShotActionKind = MatchManager.MatchActionKind.None;
    private bool shotActionResolutionPending;
    private bool shotActionResolvedRecorded;
    private bool deferShotActionResolutionUntilExternalRestart;
    private bool snapshotActionRecorded;
    private bool pendingSnapshotEndedMovementPhase;
    private bool pendingSnapshotEndedMovementConsumesExtraAction;
    private HexCell hoveredSnapshotBlockerMovementHex;
    private ShotInteraction pendingOutsideBoxGKSaveInteraction;
    private ShotInteraction pendingOutsideBoxGKBlockInteraction;
    private bool outsideBoxGKShotDecisionResolved;
    private bool pendingOutsideBoxGKDecisionAfterShotRoll;

    private enum ShotInteractionType
    {
        OutfieldBlock,
        GKSave
    }

    private sealed class ShotInteraction
    {
        public PlayerToken defender;
        public HexCell interactionHex;
        public ShotInteractionType type;
        public int pathIndex;
        public int requiredNaturalRoll;
        public int? gkPenalty;
        public int? effectiveTackling;
        public int? blockTypeNaturalRoll;
        public bool isOutsideBoxGoalkeeperHandSave;
        public bool isGoalkeeperOutfieldBlock;

        public bool IsGK => type == ShotInteractionType.GKSave;
    }



    private void ResetExpectedGoalContext()
    {
        expectedGoalOutfieldBlockInteractions.Clear();
        expectedGoalGkSaveInteraction = null;
        expectedGoalLogged = false;
    }

    private static ShotInteraction CloneShotInteraction(ShotInteraction interaction)
    {
        if (interaction == null)
        {
            return null;
        }

        return new ShotInteraction
        {
            defender = interaction.defender,
            interactionHex = interaction.interactionHex,
            type = interaction.type,
            pathIndex = interaction.pathIndex,
            requiredNaturalRoll = interaction.requiredNaturalRoll,
            gkPenalty = interaction.gkPenalty,
            effectiveTackling = interaction.effectiveTackling,
            blockTypeNaturalRoll = interaction.blockTypeNaturalRoll,
            isOutsideBoxGoalkeeperHandSave = interaction.isOutsideBoxGoalkeeperHandSave,
            isGoalkeeperOutfieldBlock = interaction.isGoalkeeperOutfieldBlock
        };
    }

    private void CaptureExpectedGoalInteractions(IEnumerable<ShotInteraction> interactions)
    {
        expectedGoalOutfieldBlockInteractions.Clear();
        expectedGoalGkSaveInteraction = null;

        if (interactions == null)
        {
            return;
        }

        foreach (ShotInteraction interaction in interactions)
        {
            if (interaction == null)
            {
                continue;
            }

            if (interaction.IsGK)
            {
                expectedGoalGkSaveInteraction = CloneShotInteraction(interaction);
            }
            else
            {
                expectedGoalOutfieldBlockInteractions.Add(CloneShotInteraction(interaction));
            }
        }
    }

    private void UpdateExpectedGoalGkInteraction(ShotInteraction interaction)
    {
        expectedGoalGkSaveInteraction = CloneShotInteraction(interaction);
    }

    private bool IsFreeKickShot()
    {
        return shotType == FreeKickShotType;
    }

    private bool IsPenaltyShot()
    {
        return shotType == PenaltyShotType;
    }

    private bool IsPenaltyShootoutShot()
    {
        return IsPenaltyShot() && PenaltyShootoutManager.ActiveShootout != null;
    }

    private HexCell GetFreeKickShotOriginHex()
    {
        return freeKickShotOriginHex != null ? freeKickShotOriginHex : ball?.GetCurrentHex();
    }

    private HexCell GetShotOriginHex()
    {
        if (IsFreeKickShot())
        {
            return GetFreeKickShotOriginHex();
        }

        if (IsPenaltyShot())
        {
            return penaltyShotOriginHex != null ? penaltyShotOriginHex : shooter?.GetCurrentHex();
        }

        return shooter?.GetCurrentHex();
    }

    private HexCell GetShotCommitPreviewOriginHex()
    {
        if (shotCommitPreviewOriginHex != null)
        {
            return shotCommitPreviewOriginHex;
        }

        PlayerToken shootingToken = MatchManager.Instance.LastTokenToTouchTheBallOnPurpose;
        return shootingToken?.GetCurrentHex();
    }

    private bool IsValidShotOriginForAttackingDirection(HexCell originHex)
    {
        if (originHex == null || !originHex.CanShootFrom || originHex.ShootingPaths == null || originHex.ShootingPaths.Count == 0)
        {
            return false;
        }

        MatchManager.TeamAttackingDirection attackingDirection = MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home
            ? MatchManager.Instance.homeTeamDirection
            : MatchManager.Instance.awayTeamDirection;

        return (attackingDirection == MatchManager.TeamAttackingDirection.LeftToRight && originHex.coordinates.x > 0)
            || (attackingDirection == MatchManager.TeamAttackingDirection.RightToLeft && originHex.coordinates.x < 0);
    }

    public bool IsFreeKickShotAvailableFromBall()
    {
        return IsValidShotOriginForAttackingDirection(ball?.GetCurrentHex());
    }

    public float CalculateCurrentShotExpectedGoals()
    {
        if (shooter == null || isHeaderAtGoal) return 0f;
        int shootingPenalty = CalculateShootingPenalty(GetShotOriginHex());
        List<ExpectedStatsCalculator.ShotBlockerExpectation> blockExpectations = expectedGoalOutfieldBlockInteractions
            .Where(interaction => interaction?.defender != null)
            .Select(interaction => new ExpectedStatsCalculator.ShotBlockerExpectation(
                interaction.defender,
                interaction.requiredNaturalRoll,
                interaction.effectiveTackling))
            .ToList();

        PlayerToken savingGk = expectedGoalGkSaveInteraction?.defender;
        int savingPenalty = expectedGoalGkSaveInteraction?.gkPenalty ?? 0;
        return ExpectedStatsCalculator.CalculateShotGoalProbability(
            shooter,
            shootingPenalty,
            blockExpectations,
            savingGk,
            savingPenalty);
    }

    private void LogExpectedGoalForCurrentShot(string outcomeContext)
    {
        if (expectedGoalLogged || shooter == null || isHeaderAtGoal) return;
        float xGoals = CalculateCurrentShotExpectedGoals();

        string context = string.IsNullOrWhiteSpace(outcomeContext)
            ? shotType
            : $"{shotType} {outcomeContext}";
        MatchManager.Instance.gameData.gameLog.LogExpectedGoal(shooter, xGoals, context);
        expectedGoalLogged = true;
    }

    public bool TryCalculateExpectedGoalsPreview(
        HexCell proposedTarget,
        out float expectedGoals,
        out int shootingPenalty,
        out int blockerCount,
        out int goalkeeperPenalty)
    {
        string previewShotType = !string.IsNullOrWhiteSpace(shotType)
            ? shotType
            : GetPendingShotProcessType();
        return TryCalculateExpectedGoalsPreview(
            proposedTarget,
            previewShotType,
            out expectedGoals,
            out shootingPenalty,
            out blockerCount,
            out goalkeeperPenalty);
    }

    public bool TryCalculateExpectedGoalsPreview(
        HexCell proposedTarget,
        string evaluatedShotType,
        out float expectedGoals,
        out int shootingPenalty,
        out int blockerCount,
        out int goalkeeperPenalty)
    {
        expectedGoals = 0f;
        shootingPenalty = 0;
        blockerCount = 0;
        goalkeeperPenalty = 0;

        PlayerToken previewShooter = shooter != null
            ? shooter
            : MatchManager.Instance?.LastTokenToTouchTheBallOnPurpose;
        HexCell originHex = GetShotOriginHex() ?? GetShotCommitPreviewOriginHex();
        return TryCalculateExpectedGoalsPreview(
            previewShooter,
            originHex,
            proposedTarget,
            evaluatedShotType,
            out expectedGoals,
            out shootingPenalty,
            out blockerCount,
            out goalkeeperPenalty);
    }

    public bool TryCalculateExpectedGoalsPreview(
        PlayerToken previewShooter,
        HexCell originHex,
        HexCell proposedTarget,
        string evaluatedShotType,
        out float expectedGoals,
        out int shootingPenalty,
        out int blockerCount,
        out int goalkeeperPenalty)
    {
        expectedGoals = 0f;
        shootingPenalty = 0;
        blockerCount = 0;
        goalkeeperPenalty = 0;

        if (previewShooter == null
            || proposedTarget == null
            || originHex?.ShootingPaths == null
            || !originHex.ShootingPaths.TryGetValue(proposedTarget, out List<HexCell> path))
        {
            return false;
        }

        List<ShotInteraction> interactions = BuildShotTargetPreviewInteractions(path);
        List<ExpectedStatsCalculator.ShotBlockerExpectation> blockExpectations = interactions
            .Where(interaction => interaction != null && !interaction.IsGK && interaction.defender != null)
            .Select(interaction => new ExpectedStatsCalculator.ShotBlockerExpectation(
                interaction.defender,
                interaction.requiredNaturalRoll,
                interaction.effectiveTackling))
            .ToList();
        ShotInteraction goalkeeperInteraction = interactions
            .FirstOrDefault(interaction => interaction != null && interaction.IsGK);

        shootingPenalty = CalculateShootingPenalty(originHex, evaluatedShotType);
        blockerCount = blockExpectations.Count;
        goalkeeperPenalty = goalkeeperInteraction?.gkPenalty ?? 0;
        expectedGoals = ExpectedStatsCalculator.CalculateShotGoalProbability(
            previewShooter,
            shootingPenalty,
            blockExpectations,
            goalkeeperInteraction?.defender,
            goalkeeperPenalty);
        return true;
    }

    public bool TryCalculateBestExpectedGoalsPreview(
        out float expectedGoals,
        out int shootingPenalty,
        out int blockerCount,
        out int goalkeeperPenalty)
    {
        string previewShotType = !string.IsNullOrWhiteSpace(shotType)
            ? shotType
            : GetPendingShotProcessType();
        return TryCalculateBestExpectedGoalsPreview(
            previewShotType,
            out expectedGoals,
            out shootingPenalty,
            out blockerCount,
            out goalkeeperPenalty);
    }

    public bool TryCalculateBestExpectedGoalsPreview(
        string evaluatedShotType,
        out float expectedGoals,
        out int shootingPenalty,
        out int blockerCount,
        out int goalkeeperPenalty)
    {
        expectedGoals = -1f;
        shootingPenalty = 0;
        blockerCount = 0;
        goalkeeperPenalty = 0;

        HexCell originHex = GetShotOriginHex() ?? GetShotCommitPreviewOriginHex();
        PlayerToken previewShooter = shooter != null
            ? shooter
            : MatchManager.Instance?.LastTokenToTouchTheBallOnPurpose;
        return TryCalculateBestExpectedGoalsPreview(
            previewShooter,
            originHex,
            evaluatedShotType,
            out expectedGoals,
            out shootingPenalty,
            out blockerCount,
            out goalkeeperPenalty);
    }

    public bool TryCalculateBestExpectedGoalsPreview(
        PlayerToken previewShooter,
        HexCell originHex,
        string evaluatedShotType,
        out float expectedGoals,
        out int shootingPenalty,
        out int blockerCount,
        out int goalkeeperPenalty)
    {
        expectedGoals = -1f;
        shootingPenalty = 0;
        blockerCount = 0;
        goalkeeperPenalty = 0;

        if (originHex?.ShootingPaths == null)
        {
            return false;
        }

        bool found = false;
        foreach (HexCell goalTarget in originHex.ShootingPaths.Keys)
        {
            if (!IsAttackingGoalForPreview(previewShooter, goalTarget)) continue;
            if (!TryCalculateExpectedGoalsPreview(
                    previewShooter,
                    originHex,
                    goalTarget,
                    evaluatedShotType,
                    out float targetExpectedGoals,
                    out int targetShootingPenalty,
                    out int targetBlockerCount,
                    out int targetGoalkeeperPenalty)
                || (found && targetExpectedGoals <= expectedGoals))
            {
                continue;
            }

            found = true;
            expectedGoals = targetExpectedGoals;
            shootingPenalty = targetShootingPenalty;
            blockerCount = targetBlockerCount;
            goalkeeperPenalty = targetGoalkeeperPenalty;
        }

        return found;
    }

    public bool TryCalculateBestExpectedGoalsAfterSnapshotDefenderMove(
        PlayerToken movingDefender,
        HexCell proposedDefenderHex,
        out float maximumExpectedGoals,
        out HexCell bestShotTarget,
        out int shootingPenalty,
        out int blockerCount,
        out int goalkeeperPenalty)
    {
        PlayerToken previewShooter = shooter != null
            ? shooter
            : MatchManager.Instance?.LastTokenToTouchTheBallOnPurpose;
        HexCell originHex = GetShotOriginHex() ?? GetShotCommitPreviewOriginHex();
        return TryCalculateBestExpectedGoalsAfterDefenderPositioning(
            previewShooter,
            originHex,
            movingDefender,
            proposedDefenderHex,
            applySnapshotGoalkeeperMovePenalty: true,
            out maximumExpectedGoals,
            out bestShotTarget,
            out shootingPenalty,
            out blockerCount,
            out goalkeeperPenalty);
    }

    public bool TryCalculateBestExpectedGoalsAfterGoalkeeperPositioning(
        PlayerToken previewShooter,
        HexCell originHex,
        PlayerToken goalkeeper,
        HexCell proposedGoalkeeperHex,
        out float maximumExpectedGoals,
        out HexCell bestShotTarget,
        out int shootingPenalty,
        out int blockerCount,
        out int goalkeeperPenalty)
    {
        return TryCalculateBestExpectedGoalsAfterDefenderPositioning(
            previewShooter,
            originHex,
            goalkeeper,
            proposedGoalkeeperHex,
            applySnapshotGoalkeeperMovePenalty: false,
            out maximumExpectedGoals,
            out bestShotTarget,
            out shootingPenalty,
            out blockerCount,
            out goalkeeperPenalty,
            isFutureShotPreview: !(isActivated && targetHex != null && shooter == previewShooter),
            evaluatedShotType: isActivated && shooter == previewShooter ? shotType
                : MatchManager.Instance?.freeKickManager?.isActivated == true ? FreeKickShotType : "snapshot",
            onlyTarget: isActivated && shooter == previewShooter ? targetHex : null,
            knownShooterRoll: isActivated && shooter == previewShooter && shooterRoll > 0
                ? shooterRollWasJackpot ? 50 : shooterRoll : null);
    }

    public bool TryCalculateFreeKickDefensePreview(PlayerToken previewShooter, PlayerToken defender, HexCell destination,
        out float xg)
    {
        return TryCalculateBestExpectedGoalsAfterDefenderPositioning(previewShooter,
            MatchManager.Instance?.ball?.GetCurrentHex(), defender, destination, false,
            out xg, out _, out _, out _, out _, true, FreeKickShotType);
    }

    public bool GoalkeeperWallAppliesForPreview(PlayerToken goalkeeper, HexCell goalkeeperHex,
        HexCell origin, HexCell target)
    {
        return origin?.ShootingPaths != null && target != null
            && origin.ShootingPaths.TryGetValue(target, out List<HexCell> path)
            && GetClosestHypotheticalGKSaveHexOnPath(path, goalkeeper, goalkeeperHex) != null;
    }

    /// <summary>A future sequence shot uses its actual shot type and fresh
    /// interactions, without inheriting spent live blocker/save flags.</summary>
    public bool TryCalculateBestFutureExpectedGoalsPreview(PlayerToken previewShooter, HexCell originHex,
        string evaluatedShotType, PlayerToken goalkeeper, out float expectedGoals,
        out int shootingPenalty, out int blockerCount, out int goalkeeperPenalty)
    {
        if (goalkeeper == null)
            return TryCalculateBestExpectedGoalsPreview(previewShooter, originHex, evaluatedShotType,
                out expectedGoals, out shootingPenalty, out blockerCount, out goalkeeperPenalty);
        return TryCalculateBestExpectedGoalsAfterDefenderPositioning(previewShooter, originHex,
            goalkeeper, goalkeeper.GetCurrentHex(), false, out expectedGoals, out _,
            out shootingPenalty, out blockerCount, out goalkeeperPenalty,
            isFutureShotPreview: true, evaluatedShotType: evaluatedShotType);
    }

    private bool TryCalculateBestExpectedGoalsAfterDefenderPositioning(
        PlayerToken previewShooter,
        HexCell originHex,
        PlayerToken movingDefender,
        HexCell proposedDefenderHex,
        bool applySnapshotGoalkeeperMovePenalty,
        out float maximumExpectedGoals,
        out HexCell bestShotTarget,
        out int shootingPenalty,
        out int blockerCount,
        out int goalkeeperPenalty,
        bool isFutureShotPreview = false,
        string evaluatedShotType = "snapshot",
        HexCell onlyTarget = null,
        int? knownShooterRoll = null)
    {
        maximumExpectedGoals = -1f;
        bestShotTarget = null;
        shootingPenalty = 0;
        blockerCount = 0;
        goalkeeperPenalty = 0;

        if (previewShooter == null
            || movingDefender == null
            || proposedDefenderHex == null
            || originHex?.ShootingPaths == null)
        {
            return false;
        }

        bool found = false;
        foreach (KeyValuePair<HexCell, List<HexCell>> shotPath in originHex.ShootingPaths)
        {
            if (onlyTarget != null && shotPath.Key != onlyTarget) continue;
            if (shotPath.Key == null || shotPath.Value == null || !IsAttackingGoalForPreview(previewShooter, shotPath.Key))
            {
                continue;
            }

            List<ShotInteraction> interactions = BuildShotTargetPreviewInteractions(
                shotPath.Value,
                movingDefender,
                proposedDefenderHex,
                applySnapshotGoalkeeperMovePenalty,
                ignoreAlreadyInteracted: isFutureShotPreview);
            List<ExpectedStatsCalculator.ShotBlockerExpectation> blockExpectations = interactions
                .Where(interaction => interaction != null && !interaction.IsGK && interaction.defender != null)
                .Select(interaction => new ExpectedStatsCalculator.ShotBlockerExpectation(
                    interaction.defender,
                    interaction.requiredNaturalRoll,
                    interaction.effectiveTackling))
                .ToList();
            ShotInteraction goalkeeperInteraction = interactions
                .FirstOrDefault(interaction => interaction != null && interaction.IsGK);
            int candidateShootingPenalty = CalculateShootingPenalty(originHex, evaluatedShotType);
            int candidateGoalkeeperPenalty = goalkeeperInteraction?.gkPenalty ?? 0;
            float candidateExpectedGoals = ExpectedStatsCalculator.CalculateShotGoalProbability(
                previewShooter,
                candidateShootingPenalty,
                blockExpectations,
                goalkeeperInteraction?.defender,
                candidateGoalkeeperPenalty,
                knownShooterRoll);
            if (found && candidateExpectedGoals <= maximumExpectedGoals)
            {
                continue;
            }

            found = true;
            maximumExpectedGoals = candidateExpectedGoals;
            bestShotTarget = shotPath.Key;
            shootingPenalty = candidateShootingPenalty;
            blockerCount = blockExpectations.Count;
            goalkeeperPenalty = candidateGoalkeeperPenalty;
        }

        return found;
    }

    /// <summary>Evaluate a whole projected unit without changing transforms,
    /// occupancy flags, live interaction lists, or goalkeeper save caches.</summary>
    public bool TryCalculateBestFutureExpectedGoalsPreview(PlayerToken previewShooter, HexCell originHex,
        string evaluatedShotType, IReadOnlyDictionary<PlayerToken, HexCell> positions,
        out float expectedGoals, out int shootingPenalty, out int blockerCount, out int goalkeeperPenalty,
        PlayerToken snapshotMovedToken = null)
    {
        expectedGoals = -1f;
        shootingPenalty = blockerCount = goalkeeperPenalty = 0;
        if (previewShooter == null || originHex?.ShootingPaths == null || positions == null) return false;
        var defenders = positions.Keys.Where(t => t != null && t.isPlaying && !t.isSentOff
            && t.isHomeTeam != previewShooter.isHomeTeam).ToList();
        var keeper = defenders.FirstOrDefault(t => t.IsGoalKeeper);
        var attackingOccupancy = positions.Where(p => p.Key != null && p.Key.isPlaying && !p.Key.isSentOff
            && p.Key.isHomeTeam == previewShooter.isHomeTeam && p.Value != null).Select(p => p.Value).ToHashSet();
        bool found = false;
        foreach (var shotPath in originHex.ShootingPaths)
        {
            if (!IsAttackingGoalForPreview(previewShooter, shotPath.Key) || shotPath.Value == null) continue;
            var blockers = new List<ExpectedStatsCalculator.ShotBlockerExpectation>();
            foreach (var defender in defenders.Where(t => !t.IsGoalKeeper))
            {
                var block = BuildPreviewOutfieldBlockInteraction(defender, positions[defender], shotPath.Value, attackingOccupancy);
                if (block != null) blockers.Add(new ExpectedStatsCalculator.ShotBlockerExpectation(defender,
                    block.requiredNaturalRoll, block.effectiveTackling));
            }
            HexCell keeperHex = keeper != null ? positions[keeper] : null;
            HexCell saveHex = GetClosestHypotheticalGKSaveHexOnPath(shotPath.Value, keeper, keeperHex);
            if (saveHex == null && evaluatedShotType is not ("header" or "penalty"))
            {
                var block = BuildPreviewGoalkeeperBlock(keeper, keeperHex, shotPath.Value, attackingOccupancy);
                if (block != null) blockers.Add(new ExpectedStatsCalculator.ShotBlockerExpectation(keeper,
                    block.requiredNaturalRoll, block.effectiveTackling));
            }
            int saveModifier = saveHex == null ? 0 : CalculateGKSavePenalty(keeper,
                HexGridUtils.GetHexStepDistance(keeperHex, saveHex), evaluatedShotType == "snapshot" && snapshotMovedToken == keeper,
                ignoreLivePenaltyMode: true);
            int shotModifier = CalculateShootingPenalty(originHex, evaluatedShotType);
            float xg = ExpectedStatsCalculator.CalculateShotGoalProbability(previewShooter, shotModifier, blockers,
                saveHex != null ? keeper : null, saveModifier);
            if (found && xg <= expectedGoals) continue;
            found = true;
            expectedGoals = xg;
            shootingPenalty = shotModifier;
            blockerCount = blockers.Count;
            goalkeeperPenalty = saveModifier;
        }
        return found;
    }

    private static bool IsAttackingGoalForPreview(PlayerToken previewShooter, HexCell goal)
    {
        MatchManager match = MatchManager.Instance;
        if (previewShooter == null || match == null || goal == null) return goal != null;
        MatchManager.TeamAttackingDirection direction = previewShooter.isHomeTeam ? match.homeTeamDirection : match.awayTeamDirection;
        return goal.isInGoal == (direction == MatchManager.TeamAttackingDirection.LeftToRight ? 1 : -1);
    }

    public bool TryCalculateFutureShotResolutionPreview(PlayerToken previewShooter, HexCell origin, string type,
        IReadOnlyDictionary<PlayerToken, HexCell> positions, HexCell exactGoal,
        out ExpectedStatsCalculator.ShotResolutionProbabilities result, bool useCurrentShotContext = false)
    {
        result = null;
        if (previewShooter == null || origin?.ShootingPaths == null || positions == null) return false;
        var foes = positions.Keys.Where(t => t != null && t.isPlaying && !t.isSentOff && t.isHomeTeam != previewShooter.isHomeTeam).ToList();
        var keeper = foes.FirstOrDefault(t => t.IsGoalKeeper);
        var ownHexes = positions.Where(p => p.Key.isHomeTeam == previewShooter.isHomeTeam && p.Value != null).Select(p => p.Value).ToHashSet();
        foreach (var path in origin.ShootingPaths)
        {
            if (!IsAttackingGoalForPreview(previewShooter, path.Key) || exactGoal != null && path.Key != exactGoal || path.Value == null) continue;
            var interactions = new List<ShotInteraction>();
            foreach (var defender in foes.Where(t => !t.IsGoalKeeper))
            {
                var block = BuildPreviewOutfieldBlockInteraction(defender, positions[defender], path.Value, ownHexes);
                if (block != null) interactions.Add(block);
            }
            HexCell save = keeper != null ? GetClosestHypotheticalGKSaveHexOnPath(path.Value, keeper, positions[keeper]) : null;
            if (save != null) interactions.Add(new ShotInteraction { defender = keeper, interactionHex = save,
                type = ShotInteractionType.GKSave, pathIndex = path.Value.IndexOf(save),
                gkPenalty = CalculateGKSavePenalty(keeper, HexGridUtils.GetHexStepDistance(positions[keeper], save),
                    useCurrentShotContext && type == "snapshot" && tokenMoveforDeflection == keeper, true) });
            if (save == null && keeper != null && type is not ("header" or "penalty"))
            {
                var block = BuildPreviewGoalkeeperBlock(keeper, positions[keeper], path.Value, ownHexes);
                if (block != null) interactions.Add(block);
            }
            var preview = ExpectedStatsCalculator.CalculateShotResolutionProbabilities(previewShooter, CalculateShootingPenalty(origin, type),
                SortShotInteractions(interactions).Select(i => new ExpectedStatsCalculator.ShotResolutionInteraction {
                    token = i.defender, tokenHex = positions[i.defender], contactHex = i.interactionHex,
                    goalkeeper = i.IsGK, requiredRoll = i.requiredNaturalRoll, tackling = i.effectiveTackling, saveModifier = i.gkPenalty ?? 0 }));
            if (result == null || preview.goal > result.goal) result = preview;
        }
        return result != null;
    }

    void Update()
    {}

    private void OnEnable()
    {
        GameInputManager.OnClick += OnClickReceived;
        GameInputManager.OnHover += OnHoverReceived;
        GameInputManager.OnKeyPress += OnKeyReceived;
    }

    private void OnDisable()
    {
        headerSavePresentationVersion++;
        DuelResolutionPanelController.Instance?.CancelSingle(this);
        GameInputManager.OnClick -= OnClickReceived;
        GameInputManager.OnHover -= OnHoverReceived;
        GameInputManager.OnKeyPress -= OnKeyReceived;
        ClearShotCommitPreview();
        ClearShotTargetSelectionHighlights();
    }

    private GKPushManager EnsureGKPushManager()
    {
        if (gkPushManager == null)
        {
            gkPushManager = FindAnyObjectByType<GKPushManager>();
        }

        if (gkPushManager == null)
        {
            gkPushManager = gameObject.AddComponent<GKPushManager>();
        }

        gkPushManager.Configure(hexGrid, ball);
        return gkPushManager;
    }

    private IEnumerator MoveGoalkeeperToSaveHex(PlayerToken gkToken, float? synchronizedDuration = null)
    {
        GKPushManager manager = EnsureGKPushManager();
        if (manager == null)
        {
            Debug.LogError("ShotManager could not resolve a GKPushManager.");
            yield break;
        }

        yield return StartCoroutine(manager.ResolveGKPush(gkToken, saveHex, synchronizedDuration));
    }

    private IEnumerator MoveBallAndGoalkeeperToSaveHex(PlayerToken gkToken)
    {
        int movementRoll = GetShotMovementRoll();
        float ballTravelDuration = ball != null ? ball.CalculateMoveDuration(saveHex, movementRoll) : 0f;
        RecordSnapshotBallStartedIfNeeded();
        Coroutine ballMovement = StartCoroutine(groundBallManager.HandleGroundBallMovement(saveHex, movementRoll, allowGKBoxMove: false));
        Coroutine goalkeeperMovement = StartCoroutine(MoveGoalkeeperToSaveHex(gkToken, ballTravelDuration));
        yield return ballMovement;
        yield return goalkeeperMovement;
    }

    private IEnumerator MovePenaltyGoalBallAndGoalkeeper(PlayerToken gkToken, int gkRoll)
    {
        HexCell goalkeeperDiveHex = GetPenaltyGoalkeeperDiveHex(gkToken, gkRoll);
        RecordSnapshotBallStartedIfNeeded();
        Coroutine ballMovement = StartCoroutine(groundBallManager.HandleGroundBallMovement(targetHex, GetShotMovementRoll(), allowGKBoxMove: false));
        Coroutine goalkeeperMovement = null;
        if (goalkeeperDiveHex != null && gkToken != null && gkToken.GetCurrentHex() != goalkeeperDiveHex)
        {
            goalkeeperMovement = StartCoroutine(movementPhaseManager.MoveTokenToHex(
                targetHex: goalkeeperDiveHex,
                token: gkToken,
                isCalledDuringMovement: false,
                shouldCountForDistance: false,
                shouldCarryBall: false));
        }

        yield return ballMovement;
        if (goalkeeperMovement != null)
        {
            yield return goalkeeperMovement;
        }
    }

    private HexCell GetPenaltyGoalkeeperDiveHex(PlayerToken gkToken, int gkRoll)
    {
        if (targetHex == null)
        {
            Debug.LogError("Cannot resolve penalty goalkeeper dive hex because targetHex is null.");
            return null;
        }

        int side = 0;
        HexCell gkHex = gkToken?.GetCurrentHex();
        if (gkHex != null)
        {
            side = Math.Sign(gkHex.coordinates.x);
        }

        if (side == 0)
        {
            side = Math.Sign(targetHex.coordinates.x);
        }

        if (side == 0)
        {
            Debug.LogError("Cannot resolve penalty goalkeeper dive side.");
            return null;
        }

        int diveDepth = gkRoll <= 2 ? 1 : gkRoll <= 4 ? 2 : 3;
        int diveZ = targetHex.coordinates.z >= 0 ? -diveDepth : diveDepth;
        HexCell diveHex = hexGrid.GetHexCellAt(new Vector3Int(18 * side, 0, diveZ));
        if (diveHex == null)
        {
            Debug.LogError($"Penalty goalkeeper dive hex ({18 * side}, 0, {diveZ}) could not be found.");
        }

        return diveHex;
    }

    private void OnClickReceived(PlayerToken token, HexCell hex)
    {
        if (!isActivated || IsMovingSnapshotBlocker) return;
        _ = HandleClicksForSnapMovement(token, hex);
    }

    private void OnHoverReceived(PlayerToken token, HexCell hex)
    {
        if (isActivated && isWaitingforBlockerMovement && !IsMovingSnapshotBlocker)
        {
            HexCell nextHoveredBlockerHex = hexGrid.highlightedHexes.Contains(hex) ? hex : null;
            if (hoveredSnapshotBlockerMovementHex != nextHoveredBlockerHex)
            {
                hoveredSnapshotBlockerMovementHex = nextHoveredBlockerHex;
                RefreshSnapshotBlockerMovementHighlights();
            }

            return;
        }

        if (hoveredSnapshotBlockerMovementHex != null)
        {
            hoveredSnapshotBlockerMovementHex = null;
            RefreshSnapshotBlockerMovementHighlights();
        }

        if (isActivated && isWaitingForTargetSelection && MatchManager.Instance != null && MatchManager.Instance.difficulty_level <= 3)
        {
            HexCell nextHoveredTarget = shotTargetSelectionTargets.Contains(hex) ? hex : null;
            if (hoveredTargetSelectionPreviewTarget == nextHoveredTarget)
            {
                return;
            }

            hoveredTargetSelectionPreviewTarget = nextHoveredTarget;
            if (MatchManager.Instance.difficulty_level == 1)
            {
                RefreshTargetSelectionPreviewPath();
            }
            else
            {
                RefreshTargetSelectionHoverOnly();
            }
            return;
        }

        if (hoveredTargetSelectionPreviewTarget != null || targetSelectionPreviewPath.Count > 0 || targetSelectionPreviewSaveHex != null)
        {
            hoveredTargetSelectionPreviewTarget = null;
            ClearTargetSelectionPreviewPath();
        }

        if (!CanShowShotCommitPreview())
        {
            if (hoveredShotCommitPreviewTarget != null || shotCommitPreviewPath.Count > 0)
            {
                hoveredShotCommitPreviewTarget = null;
                ClearShotCommitPreviewPath();
            }

            return;
        }

        HexCell nextHoveredCommitTarget = shotCommitPreviewTargets.Contains(hex) ? hex : null;
        if (hoveredShotCommitPreviewTarget == nextHoveredCommitTarget)
        {
            return;
        }

        hoveredShotCommitPreviewTarget = nextHoveredCommitTarget;
        RefreshShotCommitPreviewPath();
    }

    private bool CanShowShotCommitPreview()
    {
        if (!isWaitingForShotCommitConfirmation
            || MatchManager.Instance == null
            || MatchManager.Instance.difficulty_level != 1)
        {
            return false;
        }

        bool isFreeKickExecutionPreview = MatchManager.Instance.currentState == MatchManager.GameState.FreeKickExecution;
        return isAvailable || isFreeKickExecutionPreview;
    }

    private void OnKeyReceived(KeyPressData keyData)
    {
        if (MatchManager.Instance?.TryDispatchTimedRoll(this, keyData, OnKeyReceived) == true) return;
        if (keyData.isConsumed) return;
        if (MatchManager.Instance != null && MatchManager.Instance.IsWaitingForExtraActionsRoll) return;
        if (finalThirdManager != null && finalThirdManager.isActivated) return;
        if (!isActivated
            && MatchManager.Instance != null
            && MatchManager.Instance.currentState == MatchManager.GameState.FreeKickExecution)
        {
            return;
        }
        if (keyData.key == KeyCode.S && IsSnapshotSuppressedByFinalExtraMovement())
        {
            keyData.Consume(nameof(ShotManager));
            isWaitingForSnapshotDecisionFromLoose = false;
            isWaitingForShotCommitConfirmation = false;
            ClearShotCommitPreview();
            Debug.Log("Shot input ignored because snapshots are not available during the final allowed stoppage movement phase.");
            return;
        }
        if (isAvailable && isWaitingForSnapshotDecisionFromLoose)
        {
            if (keyData.key == KeyCode.S)
            {
                isAvailable = false;
                isActivated = true;
                isWaitingForSnapshotDecisionFromLoose = false;
                isWaitingForShotCommitConfirmation = false;
                Debug.Log($"{MatchManager.Instance.LastTokenToTouchTheBallOnPurpose.name} decides to Snapshot!!!!");
                MatchManager.Instance.EnsureOffsideManager()?.EvaluateAndStore("snapshot_committed_loose_ball");
                StartShotProcess(MatchManager.Instance.LastTokenToTouchTheBallOnPurpose, "snapshot");
                keyData.Consume(nameof(ShotManager));
                return;
            }
            if (keyData.key == KeyCode.X)
            {
                DeclineCollectedSnapshot();
                keyData.Consume(nameof(ShotManager));
                return;
            }
        }
        if (isAvailable && isWaitingForShotCommitConfirmation)
        {
            if (keyData.key == KeyCode.S)
            {
                keyData.Consume(nameof(ShotManager));
                isWaitingForShotCommitConfirmation = false;
                ClearShotCommitPreview();
                IdentifyShotType();
                return;
            }

            isWaitingForShotCommitConfirmation = false;
            ClearShotCommitPreview();
        }
        if (isAvailable && keyData.key == KeyCode.S)
        {
            keyData.Consume(nameof(ShotManager)); // Consume the key event
            if (!CanStartShotFromCurrentPossession(MatchManager.Instance.LastTokenToTouchTheBallOnPurpose))
            {
                Debug.LogWarning("Shot input ignored because the ball is not held by the attacking team in a valid shooting position.");
                isAvailable = false;
                isWaitingForSnapshotDecisionFromLoose = false;
                isWaitingForShotCommitConfirmation = false;
                ClearShotCommitPreview();
                return;
            }

            if (MatchManager.Instance != null && !movementPhaseManager.isCommitted)
            {
                MatchManager.Instance.ClearNonShotActionPreviews();
            }

            if (ShouldRequireShotCommitConfirmation())
            {
                MatchManager.Instance.RecordActionSelection(
                    "shot",
                    MatchManager.Instance.LastTokenToTouchTheBallOnPurpose,
                    ball?.GetCurrentHex(),
                    new Dictionary<string, string> { ["selection"] = "preview" });
                isWaitingForShotCommitConfirmation = true;
                ShowShotCommitPreviewTargets();
                Debug.Log($"{GetPendingShotOfferLabel()} selected. Press [S] again to commit.");
                return;
            }

            IdentifyShotType();
            return;
        }
        if (isActivated && isWaitingForOutsideBoxGKShotDecision)
        {
            if (keyData.key == KeyCode.D)
            {
                keyData.Consume(nameof(ShotManager), IsInstructionExpectingHomeTeam());
                SelectOutsideBoxGKHandSave();
                return;
            }

            if (keyData.key == KeyCode.B)
            {
                keyData.Consume(nameof(ShotManager), IsInstructionExpectingHomeTeam());
                SelectOutsideBoxGKOutfieldBlock();
                return;
            }
        }
        bool hasRollOverride = RollInputOverride.TryParse(keyData, out RollInputOverride rollOverride);
        if (isActivated && isWaitingForBlockDiceRoll && (keyData.key == KeyCode.R || hasRollOverride))
        {
          keyData.Consume(nameof(ShotManager)); // Consume the key event
          StartCoroutine(StartShotBlockRoll(hasRollOverride ? (RollInputOverride?)rollOverride : null));  // Pass the stored list
          return;
        }
        else if (isActivated && !isHeaderAtGoal && isWaitingForGKDiceRoll && (keyData.key == KeyCode.R || hasRollOverride))
        {
          keyData.Consume(nameof(ShotManager)); // Consume the key event
          if (interceptors.Count == 0 || !interceptors[0].IsGK)
          {
              Debug.LogWarning("GK roll requested, but the current shot interaction is not a GK save.");
              return;
          }
          StartCoroutine(ResolveGKSavingAttempt(interceptors[0], hasRollOverride ? (RollInputOverride?)rollOverride : null));
          return;
        }
        else if (isActivated && isHeaderAtGoal && isWaitingForGKDiceRoll && (keyData.key == KeyCode.R || hasRollOverride))
        {
            keyData.Consume(nameof(ShotManager));
            PerformGKHeaderSave(hasRollOverride ? (RollInputOverride?)rollOverride : null);
        }
        else if (isActivated && isWaitingForShotRoll && (keyData.key == KeyCode.R || hasRollOverride))
        {
          keyData.Consume(nameof(ShotManager)); // Consume the key event
          StartCoroutine(StartShotRoll(hasRollOverride ? (RollInputOverride?)rollOverride : null));
          return;
        }
        else if (isActivated && isWaitingforHandlingTest && (keyData.key == KeyCode.R || hasRollOverride))
        {
          keyData.Consume(nameof(ShotManager)); // Consume the key event
          StartCoroutine(ResolveHandlingTest(hasRollOverride ? (RollInputOverride?)rollOverride : null));
          return;
        }
        else if (isActivated && isWaitingforBlockerSelection && keyData.key == KeyCode.X)
        {
          keyData.Consume(nameof(ShotManager)); // Consume the key event
          StartDefenderMovementPhase();
          return;
        }
        else if (isActivated && isWaitingForTargetSelection && keyData.key == KeyCode.X)
        {
          keyData.Consume(nameof(ShotManager)); // Consume the key event
          CompleteDefenderMovement();
          return;
        }
        else if (isWaitingForSaveandHoldScenario)
        {
          if (keyData.key == KeyCode.Q)
          {
            keyData.Consume(nameof(ShotManager));
            QuickThrow();
          }
          if (keyData.key == KeyCode.K)
          {
            keyData.Consume(nameof(ShotManager));
            ActivateFinalThirds();
          }
        }
    }

    private void IdentifyShotType()
    {
        StartShotProcess(MatchManager.Instance.LastTokenToTouchTheBallOnPurpose, GetPendingShotProcessType());
    }

    private string GetPendingShotProcessType()
    {
        return MatchManager.Instance != null
            && MatchManager.Instance.currentState == MatchManager.GameState.EndOfMovementPhase
                ? "fullPower"
                : "snapshot";
    }

    private string GetPendingShotOfferLabel()
    {
        return GetPendingShotProcessType() == "fullPower" ? "Shot" : "Snapshot";
    }

    public void EnterSaveAndHoldDecision()
    {
        MatchManager.Instance?.MarkGoalkeeperHolding(ball?.GetCurrentHex()?.GetOccupyingToken());
        headerSavePresentationVersion++;
        DuelResolutionPanelController.Instance?.CancelSingle(this);
        isAvailable = false;
        isActivated = false;
        isWaitingforBlockerSelection = false;
        isWaitingForBlockDiceRoll = false;
        isWaitingForShotRoll = false;
        isWaitingForGKDiceRoll = false;
        isWaitingforHandlingTest = false;
        isWaitingForOutsideBoxGKShotDecision = false;
        isWaitingForShotCommitConfirmation = false;
        isWaitingforBlockerMovement = false;
        isWaitingForTargetSelection = false;
        isWaitingForSnapshotDecisionFromLoose = false;
        isHeaderAtGoal = false;
        shooter = null;
        totalShotPower = 0;
        shooterRoll = 0;
        shooterRollWasJackpot = false;
        boxPenalty = null;
        snapPenalty = null;
        difficultPenalty = null;
        shootingPenaltyInfo = null;
        tokenMoveforDeflection = null;
        targetHex = null;
        saveHex = null;
        currentDefenderBlockingHex = null;
        trajectoryPath = null;
        interceptors.Clear();
        currentShotInteraction = null;
        ClearPendingOutsideBoxGKShotDecision();
        outsideBoxGKShotDecisionResolved = false;
        alreadyInterceptedDefs?.Clear();
        shotOnTargetLogged = false;
        headerAttackerTotalScore = 0;
        headerAttacker = null;
        headerTargetHex = null;
        headerGkPenalty = 0;
        ResetExpectedGoalContext();
        ClearShotCommitPreview();
        ClearShotTargetSelectionHighlights();
        isWaitingForSaveandHoldScenario = true;
    }

    private bool CanStartShotFromCurrentPossession(PlayerToken shootingToken)
    {
        if (shootingToken == null || MatchManager.Instance == null || ball == null)
        {
            return false;
        }

        HexCell ballHex = ball.GetCurrentHex();
        HexCell shooterHex = shootingToken.GetCurrentHex();
        if (ballHex == null || shooterHex == null || ballHex != shooterHex)
        {
            return false;
        }

        return MatchManager.Instance.attackHasPossession
            && ballHex.isAttackOccupied
            && shootingToken.isAttacker
            && IsValidShotOriginForAttackingDirection(shooterHex);
    }

    public void CommitToThisAction(MatchManager.MatchActionKind actionKind = MatchManager.MatchActionKind.Shot)
    {
        committedShotActionKind = actionKind;
        shotActionResolutionPending = actionKind == MatchManager.MatchActionKind.Shot;
        shotActionResolvedRecorded = false;
        deferShotActionResolutionUntilExternalRestart = false;
        snapshotActionRecorded = false;
        MatchManager.Instance.CommitToAction(actionKind);
    }

    private bool IsSnapshotSuppressedByFinalExtraMovement()
    {
        return MatchManager.Instance != null
            && MatchManager.Instance.IsFinalExtraMovementPhaseSnapshotSuppressed();
    }

    private void RecordSnapshotBallStartedIfNeeded()
    {
        if (snapshotActionRecorded || shotType != "snapshot")
        {
            return;
        }

        snapshotActionRecorded = true;
        MatchManager.Instance?.RecordSnapshotBallStarted();
    }

    private void RecordShotActionResolvedIfNeeded()
    {
        if (shotActionResolvedRecorded || !shotActionResolutionPending)
        {
            return;
        }

        if (deferShotActionResolutionUntilExternalRestart)
        {
            return;
        }

        CompleteShotActionResolution(null);
    }

    private bool CompleteShotActionResolution(Action continuation)
    {
        if (shotActionResolvedRecorded || !shotActionResolutionPending)
        {
            continuation?.Invoke();
            return false;
        }

        shotActionResolvedRecorded = true;
        shotActionResolutionPending = false;
        MatchManager.Instance?.ResolveActionBeforeFinalThird(MatchManager.MatchActionKind.Shot, continuation);
        return MatchManager.Instance != null && MatchManager.Instance.IsWaitingForExtraActionsRoll;
    }

    private void DeferShotActionResolutionUntilExternalRestart()
    {
        if (shotActionResolvedRecorded || !shotActionResolutionPending)
        {
            return;
        }

        deferShotActionResolutionUntilExternalRestart = true;
    }

    public bool HasDeferredShotActionResolution => deferShotActionResolutionUntilExternalRestart;

    /// <summary>The shot was the last added action. It is counted when the ball is settled, so the whistle is still to come.</summary>
    public bool DeferredShotEndsTheHalf => deferShotActionResolutionUntilExternalRestart && shotActionResolutionPending
        && MatchManager.Instance is { isHalfExpired: true, extraActionsDetermined: true } match
        && match.extraActionsRemaining <= 1;

    public bool CompleteDeferredShotActionResolution(Action continuation = null)
    {
        if (!deferShotActionResolutionUntilExternalRestart)
        {
            return false;
        }

        deferShotActionResolutionUntilExternalRestart = false;
        Action resolvedContinuation = continuation;
        if (resolvedContinuation == null && MatchManager.Instance != null)
        {
            resolvedContinuation = MatchManager.Instance.RefreshAvailableActionsForCurrentState;
        }

        bool waitingForExtraRoll = CompleteShotActionResolution(resolvedContinuation);
        if (!waitingForExtraRoll)
        {
            RecordSnapshotEndedMovementPhaseIfNeeded();
        }

        committedShotActionKind = MatchManager.MatchActionKind.None;
        shotActionResolvedRecorded = false;
        return waitingForExtraRoll;
    }

    private void EndMovementPhaseForShotResolutionIfNeeded(bool clearStunnedTokens)
    {
        if (movementPhaseManager == null || !movementPhaseManager.isActivated)
        {
            return;
        }

        bool isSnapshot = shotType == "snapshot";
        bool consumesExtraAction = movementPhaseManager.committedMovementConsumesExtraAction;
        movementPhaseManager.EndMovementPhase(false);
        if (clearStunnedTokens)
        {
            movementPhaseManager.stunnedTokens.Clear();
        }

        if (isSnapshot)
        {
            pendingSnapshotEndedMovementPhase = true;
            pendingSnapshotEndedMovementConsumesExtraAction = consumesExtraAction;
        }
    }

    private void RecordSnapshotEndedMovementPhaseIfNeeded()
    {
        if (!pendingSnapshotEndedMovementPhase)
        {
            return;
        }

        if (deferShotActionResolutionUntilExternalRestart)
        {
            return;
        }

        bool consumesExtraAction = pendingSnapshotEndedMovementConsumesExtraAction;
        pendingSnapshotEndedMovementPhase = false;
        pendingSnapshotEndedMovementConsumesExtraAction = false;
        MatchManager.Instance?.ResolveActionBeforeFinalThird(
            MatchManager.MatchActionKind.MovementPhase,
            null,
            consumesExtraAction);
    }

    private bool ShouldRequireShotCommitConfirmation()
    {
        return MatchManager.Instance.difficulty_level < 3
            && !isActivated
            && !isWaitingForSnapshotDecisionFromLoose
            && !movementPhaseManager.isActivated
            && !movementPhaseManager.isWaitingForSnapshotDecision
            && movementPhaseManager.isAvailable;
    }

    private void ShowShotCommitPreviewTargets()
    {
        ClearShotCommitPreview();
        if (MatchManager.Instance.difficulty_level != 1)
        {
            return;
        }

        HexCell originHex = GetShotCommitPreviewOriginHex();
        if (originHex == null || originHex.ShootingPaths == null)
        {
            return;
        }

        foreach (HexCell canShootToHex in originHex.ShootingPaths.Keys)
        {
            canShootToHex.HighlightRaisedGoalTarget("CanShootFrom", ShotTargetElevation, 1);
            if (!hexGrid.highlightedHexes.Contains(canShootToHex))
            {
                hexGrid.highlightedHexes.Add(canShootToHex);
            }
            if (!shotCommitPreviewTargets.Contains(canShootToHex))
            {
                shotCommitPreviewTargets.Add(canShootToHex);
            }
        }
    }

    public void PreviewShotCommit()
    {
        shotCommitPreviewOriginHex = null;
        isWaitingForShotCommitConfirmation = true;
        ShowShotCommitPreviewTargets();
    }

    public void PreviewFreeKickShotCommit()
    {
        shotCommitPreviewOriginHex = ball?.GetCurrentHex();
        isWaitingForShotCommitConfirmation = true;
        ShowShotCommitPreviewTargets();
    }

    public void CancelShotCommitPreview()
    {
        isWaitingForShotCommitConfirmation = false;
        ClearShotCommitPreview();
        shotCommitPreviewOriginHex = null;
    }

    public void StartFreeKickShotProcess(PlayerToken shootingToken)
    {
        ClearShotCommitPreview();
        ClearTargetSelectionPreviewPath();
        hexGrid.ClearHighlightedHexes();
        isWaitingForShotCommitConfirmation = false;
        if (shootingToken == null)
        {
            Debug.LogError("Free Kick shooting token is NULL! Cannot proceed with shot.");
            return;
        }

        HexCell shooterHex = shootingToken.GetCurrentHex();
        if (shooterHex == null)
        {
            Debug.LogError($"Free Kick shooting token {shootingToken.name} is not on any hex! Cannot proceed with shot.");
            return;
        }

        HexCell originHex = ball?.GetCurrentHex();
        if (!IsValidShotOriginForAttackingDirection(originHex))
        {
            string originName = originHex != null ? originHex.coordinates.ToString() : "unknown";
            Debug.LogError($"Free Kick ball hex {originName} is not a valid shooting origin!");
            return;
        }

        MatchManager.Instance.RecordActionSelection(
            "shot",
            shootingToken,
            originHex,
            new Dictionary<string, string> { ["shotType"] = FreeKickShotType });
        CommitToThisAction(MatchManager.MatchActionKind.Shot);
        MatchManager.Instance.ClearLastTokenChain();
        MatchManager.Instance.SetLastToken(shootingToken);
        shooter = shootingToken;
        freeKickShotOriginHex = originHex;
        shotType = FreeKickShotType;
        isActivated = true;
        ResetExpectedGoalContext();
        MatchManager.Instance.gameData.gameLog.LogEvent(shooter, MatchManager.ActionType.ShotAttempt, shotType: FreeKickShotType);
        Debug.Log("Free Kick Shot initiated. Proceeding to target selection.");
        HandleTargetSelection();
    }

    public void StartPenaltyShotProcess(PlayerToken shootingToken, HexCell penaltySpot)
    {
        ClearShotCommitPreview();
        ClearTargetSelectionPreviewPath();
        hexGrid.ClearHighlightedHexes();
        isWaitingForShotCommitConfirmation = false;
        if (shootingToken == null)
        {
            Debug.LogError("Penalty shooting token is NULL! Cannot proceed with shot.");
            return;
        }

        if (penaltySpot == null)
        {
            Debug.LogError("Penalty spot is NULL! Cannot proceed with shot.");
            return;
        }

        if (shootingToken.GetCurrentHex() != penaltySpot || ball.GetCurrentHex() != penaltySpot)
        {
            Debug.LogError($"Penalty shot cannot start because {shootingToken.name} and the ball are not both on {penaltySpot.coordinates}.");
            return;
        }

        if (!IsValidShotOriginForAttackingDirection(penaltySpot))
        {
            Debug.LogError($"Penalty spot {penaltySpot.coordinates} is not a valid shooting origin.");
            return;
        }

        MatchManager.Instance.RecordActionSelection(
            "shot",
            shootingToken,
            penaltySpot,
            new Dictionary<string, string> { ["shotType"] = PenaltyShotType });
        CommitToThisAction();
        MatchManager.Instance.ClearLastTokenChain();
        MatchManager.Instance.SetLastToken(shootingToken);
        shooter = shootingToken;
        penaltyShotOriginHex = penaltySpot;
        shotType = PenaltyShotType;
        isActivated = true;
        ResetExpectedGoalContext();
        bool isPenaltyShootout = PenaltyShootoutManager.ActiveShootout != null;
        if (!isPenaltyShootout)
        {
            MatchManager.Instance.gameData.gameLog.LogEvent(shooter, MatchManager.ActionType.ShotAttempt, shotType: PenaltyShotType);
        }

        if (isPenaltyShootout)
        {
            if (!TrySelectRandomPenaltyShootoutTarget())
            {
                Debug.LogError("Penalty shootout kick could not find a random target.");
                ResetShotProcess();
                return;
            }

            Debug.Log($"Penalty Shootout Kick initiated. Random target selected at {targetHex.coordinates}. Waiting for shooter roll.");
            StartCoroutine(StartFreeKickShooterRollPhase());
            return;
        }

        Debug.Log("Penalty Kick initiated. Proceeding to target selection.");
        HandleTargetSelection();
    }

    private bool TrySelectRandomPenaltyShootoutTarget()
    {
        HexCell originHex = GetShotOriginHex();
        if (originHex == null || originHex.ShootingPaths == null || originHex.ShootingPaths.Count == 0)
        {
            return false;
        }

        int goalSide = GetAttackingGoalSide();
        List<HexCell> goalTargets = originHex.ShootingPaths.Keys
            .Where(hex => hex != null && hex.isInGoal == goalSide)
            .ToList();
        List<HexCell> saveableGoalTargets = goalTargets
            .Where(hex => originHex.ShootingPaths.TryGetValue(hex, out List<HexCell> path) && BuildGKSaveInteraction(path) != null)
            .ToList();
        List<HexCell> candidates = saveableGoalTargets.Count > 0
            ? saveableGoalTargets
            : goalTargets.Count > 0
            ? goalTargets
            : originHex.ShootingPaths.Keys.Where(hex => hex != null).ToList();
        if (candidates.Count == 0)
        {
            return false;
        }

        targetHex = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        trajectoryPath = originHex.ShootingPaths[targetHex];
        ClearShotTargetSelectionHighlights();
        ClearTargetSelectionPreviewPath();
        hexGrid.ClearHighlightedHexes();
        isWaitingForTargetSelection = false;
        shotTargetSelectionTargets.Clear();
        ball.HoldGoalTargetUntilBallMoves(targetHex);
        return trajectoryPath != null && trajectoryPath.Count > 0;
    }

    private void RefreshShotCommitPreviewPath()
    {
        ClearShotCommitPreviewPath();
        if (hoveredShotCommitPreviewTarget == null)
        {
            return;
        }

        HexCell originHex = GetShotCommitPreviewOriginHex();
        if (originHex == null
            || originHex.ShootingPaths == null
            || !originHex.ShootingPaths.TryGetValue(hoveredShotCommitPreviewTarget, out List<HexCell> previewPath))
        {
            return;
        }

        foreach (HexCell pathHex in previewPath)
        {
            if (pathHex == null || pathHex == hoveredShotCommitPreviewTarget)
            {
                continue;
            }

            pathHex.HighlightHex("ballPath");
            if (!hexGrid.highlightedHexes.Contains(pathHex))
            {
                hexGrid.highlightedHexes.Add(pathHex);
            }
            shotCommitPreviewPath.Add(pathHex);
        }

        hoveredShotCommitPreviewTarget.HighlightHex("ShotTargetHover");
    }

    private void ClearShotCommitPreviewPath()
    {
        foreach (HexCell pathHex in shotCommitPreviewPath)
        {
            if (pathHex == null) continue;
            pathHex.ResetHighlight();
            hexGrid.highlightedHexes.Remove(pathHex);
        }
        shotCommitPreviewPath.Clear();

        foreach (HexCell targetHex in shotCommitPreviewTargets)
        {
            if (targetHex == null) continue;
            targetHex.HighlightHex("CanShootFrom", 1);
            if (!hexGrid.highlightedHexes.Contains(targetHex))
            {
                hexGrid.highlightedHexes.Add(targetHex);
            }
        }
    }

    private void ClearShotCommitPreview()
    {
        ClearShotCommitPreviewPath();
        foreach (HexCell targetHex in shotCommitPreviewTargets)
        {
            if (targetHex == null) continue;
            targetHex.ClearRaisedGoalTarget();
            targetHex.ResetHighlight();
            hexGrid.highlightedHexes.Remove(targetHex);
        }

        shotCommitPreviewTargets.Clear();
        hoveredShotCommitPreviewTarget = null;
    }

    private void RefreshTargetSelectionPreviewPath()
    {
        ClearTargetSelectionPreviewPath();
        if (hoveredTargetSelectionPreviewTarget == null || shooter == null)
        {
            return;
        }

        HexCell originHex = GetShotOriginHex();
        if (originHex == null
            || originHex.ShootingPaths == null
            || !originHex.ShootingPaths.TryGetValue(hoveredTargetSelectionPreviewTarget, out List<HexCell> previewPath))
        {
            return;
        }

        var (outfieldBlockAttempts, previewSaveHex) = GetShotPreviewInterceptionInfo(previewPath);
        bool hasDefensiveShotInteraction = outfieldBlockAttempts > 0 || previewSaveHex != null;
        string pathHighlight = hasDefensiveShotInteraction ? "dangerousPass" : "ballPath";
        foreach (HexCell pathHex in previewPath)
        {
            if (pathHex == null || pathHex == hoveredTargetSelectionPreviewTarget)
            {
                continue;
            }

            pathHex.HighlightHex(pathHighlight);
            if (!hexGrid.highlightedHexes.Contains(pathHex))
            {
                hexGrid.highlightedHexes.Add(pathHex);
            }
            targetSelectionPreviewPath.Add(pathHex);
        }

        if (previewSaveHex != null)
        {
            if (!hexGrid.highlightedHexes.Contains(previewSaveHex))
            {
                hexGrid.highlightedHexes.Add(previewSaveHex);
            }
            if (!targetSelectionPreviewPath.Contains(previewSaveHex))
            {
                targetSelectionPreviewPath.Add(previewSaveHex);
            }
            targetSelectionPreviewSaveHex = previewSaveHex;
        }

        hoveredTargetSelectionPreviewTarget.HighlightHex("ShotTargetHover");
    }

    private void RefreshTargetSelectionHoverOnly()
    {
        ClearTargetSelectionPreviewPath();
        if (hoveredTargetSelectionPreviewTarget == null)
        {
            return;
        }

        hoveredTargetSelectionPreviewTarget.HighlightHex("ShotTargetHover");
    }

    private (int outfieldBlockAttempts, HexCell previewSaveHex) GetShotPreviewInterceptionInfo(List<HexCell> path)
    {
        HexCell previewSaveHex = null;
        PlayerToken defendingGK = hexGrid.GetDefendingGK();
        HexCell gkHex = defendingGK?.GetCurrentHex();

        if (defendingGK != null && gkHex != null && !HasAlreadyInteracted(defendingGK))
        {
            previewSaveHex = GetClosestGKSaveHexOnPath(path, gkHex);
        }

        HashSet<PlayerToken> previewDefenders = new();
        foreach (HexCell pathHex in path)
        {
            if (pathHex == null || pathHex == gkHex) continue;

            if (pathHex.isDefenseOccupied)
            {
                PlayerToken defenderOnPath = pathHex.GetOccupyingToken();
                if (defenderOnPath != null && !HasAlreadyInteracted(defenderOnPath))
                {
                    previewDefenders.Add(defenderOnPath);
                }
            }
        }

        List<HexCell> defenderHexes = hexGrid.GetDefenderHexes();
        defenderHexes.Remove(gkHex);
        List<HexCell> defenderNeighbors = hexGrid.GetDefenderNeighbors(defenderHexes) ?? new List<HexCell>();
        foreach (HexCell pathHex in path)
        {
            if (pathHex == null || pathHex.isAttackOccupied || !defenderNeighbors.Contains(pathHex)) continue;

            foreach (HexCell neighbor in pathHex.GetNeighbors(hexGrid))
            {
                if (neighbor == null || neighbor.isAttackOccupied || !neighbor.isDefenseOccupied) continue;

                PlayerToken defenderInZOI = neighbor.GetOccupyingToken();
                if (defenderInZOI != null && defenderInZOI != defendingGK && !HasAlreadyInteracted(defenderInZOI))
                {
                    previewDefenders.Add(defenderInZOI);
                }
            }
        }

        return (previewDefenders.Count, previewSaveHex);
    }

    private string BuildShotTargetSelectionPreviewInstruction()
    {
        if (MatchManager.Instance == null || MatchManager.Instance.difficulty_level != 1)
        {
            return string.Empty;
        }

        if (hoveredTargetSelectionPreviewTarget == null)
        {
            return "Hover a target to preview blockers and the goalkeeper save. ";
        }

        HexCell originHex = GetShotOriginHex();
        if (originHex == null
            || originHex.ShootingPaths == null
            || !originHex.ShootingPaths.TryGetValue(hoveredTargetSelectionPreviewTarget, out List<HexCell> previewPath))
        {
            return string.Empty;
        }

        List<ShotInteraction> previewInteractions = BuildShotTargetPreviewInteractions(previewPath);
        List<ShotInteraction> outfieldBlocks = previewInteractions
            .Where(interaction => interaction != null && !interaction.IsGK)
            .ToList();
        ShotInteraction gkSave = previewInteractions.FirstOrDefault(interaction => interaction != null && interaction.IsGK);

        if (outfieldBlocks.Count == 0 && gkSave == null)
        {
            return "No defender block or goalkeeper save is currently previewed. ";
        }

        List<string> parts = new();
        if (outfieldBlocks.Count > 0)
        {
            string blockers = string.Join(", ", outfieldBlocks.Select(BuildPreviewBlockerInstruction));
            parts.Add($"Blockers: {blockers}");
        }

        if (gkSave != null)
        {
            parts.Add(BuildPreviewGkSaveInstruction(gkSave));
        }

        return $"{string.Join(". ", parts)}. ";
    }

    private List<ShotInteraction> BuildShotTargetPreviewInteractions(List<HexCell> path)
    {
        return BuildShotTargetPreviewInteractions(path, null, null);
    }

    private List<ShotInteraction> BuildShotTargetPreviewInteractions(
        List<HexCell> path,
        PlayerToken hypotheticallyMovedDefender,
        HexCell hypotheticalDefenderHex,
        bool applySnapshotGoalkeeperMovePenalty = true,
        bool ignoreAlreadyInteracted = false)
    {
        List<ShotInteraction> previewInteractions = new();
        if (path == null || path.Count == 0)
        {
            return previewInteractions;
        }

        PlayerToken defendingGK = hexGrid.GetDefendingGK();
        foreach (PlayerToken defender in hexGrid.GetDefenders())
        {
            if (defender == null
                || defender == defendingGK
                || defender.IsGoalKeeper
                || !ignoreAlreadyInteracted && HasAlreadyInteracted(defender))
            {
                continue;
            }

            HexCell effectiveDefenderHex = defender == hypotheticallyMovedDefender
                ? hypotheticalDefenderHex
                : defender.GetCurrentHex();
            ShotInteraction interaction = BuildPreviewOutfieldBlockInteraction(defender, effectiveDefenderHex, path);
            if (interaction != null)
            {
                previewInteractions.Add(interaction);
            }
        }

        if (defendingGK != null && (ignoreAlreadyInteracted || !HasAlreadyInteracted(defendingGK)))
        {
            bool goalkeeperPositionChanged = defendingGK == hypotheticallyMovedDefender;
            HexCell gkHex = goalkeeperPositionChanged
                ? hypotheticalDefenderHex
                : defendingGK.GetCurrentHex();
            HexCell candidateSaveHex = goalkeeperPositionChanged
                ? GetClosestHypotheticalGKSaveHexOnPath(path, defendingGK, gkHex)
                : GetClosestGKSaveHexOnPath(path, gkHex);
            if (candidateSaveHex != null)
            {
                int saveDistance = HexGridUtils.GetHexStepDistance(gkHex, candidateSaveHex);
                int pathIndex = path.IndexOf(candidateSaveHex);
                previewInteractions.Add(new ShotInteraction
                {
                    defender = defendingGK,
                    interactionHex = candidateSaveHex,
                    type = ShotInteractionType.GKSave,
                    pathIndex = pathIndex >= 0 ? pathIndex : int.MaxValue,
                    requiredNaturalRoll = 0,
                    gkPenalty = CalculateGKSavePenalty(
                        defendingGK,
                        saveDistance,
                        goalkeeperPositionChanged && applySnapshotGoalkeeperMovePenalty)
                });
            }
            else if (ShouldUseOutsideBoxGKShotDecision())
            {
                ShotInteraction block = BuildPreviewGoalkeeperBlock(defendingGK, gkHex, path);
                if (block != null) previewInteractions.Add(block);
            }
        }

        return SortShotInteractions(previewInteractions);
    }

    private ShotInteraction BuildPreviewGoalkeeperBlock(PlayerToken goalkeeper, HexCell goalkeeperHex,
        List<HexCell> path, ISet<HexCell> projectedAttackingOccupancy = null)
        => goalkeeper == null ? null : ApplyGoalkeeperBlockRules(
            BuildPreviewOutfieldBlockInteraction(goalkeeper, goalkeeperHex, path, projectedAttackingOccupancy), goalkeeperHex);

    private ShotInteraction BuildPreviewOutfieldBlockInteraction(PlayerToken defender, List<HexCell> path)
    {
        return BuildPreviewOutfieldBlockInteraction(defender, defender?.GetCurrentHex(), path);
    }

    private ShotInteraction BuildPreviewOutfieldBlockInteraction(
        PlayerToken defender,
        HexCell defenderHex,
        List<HexCell> path,
        ISet<HexCell> projectedAttackingOccupancy = null)
    {
        if (defenderHex == null)
        {
            return null;
        }

        for (int i = 0; i < path.Count; i++)
        {
            HexCell pathHex = path[i];
            if (pathHex != null && pathHex == defenderHex)
            {
                return new ShotInteraction
                {
                    defender = defender,
                    interactionHex = pathHex,
                    type = ShotInteractionType.OutfieldBlock,
                    pathIndex = i,
                    requiredNaturalRoll = 5,
                    blockTypeNaturalRoll = 5,
                    gkPenalty = null
                };
            }
        }

        for (int i = 0; i < path.Count; i++)
        {
            HexCell pathHex = path[i];
            if (pathHex == null || (projectedAttackingOccupancy != null
                ? projectedAttackingOccupancy.Contains(pathHex) : pathHex.isAttackOccupied))
            {
                continue;
            }

            if (pathHex.GetNeighbors(hexGrid).Contains(defenderHex))
            {
                return new ShotInteraction
                {
                    defender = defender,
                    interactionHex = pathHex,
                    type = ShotInteractionType.OutfieldBlock,
                    pathIndex = i,
                    requiredNaturalRoll = 6,
                    blockTypeNaturalRoll = 6,
                    gkPenalty = null
                };
            }
        }

        return null;
    }

    private HexCell GetClosestHypotheticalGKSaveHexOnPath(
        List<HexCell> path, PlayerToken goalkeeper, HexCell goalkeeperHex)
        => GoalKeeperManager.SelectTrajectoryWallHex(path, goalkeeper, goalkeeperHex, allowOutsideContact: false);

    private string BuildPreviewBlockerInstruction(ShotInteraction interaction)
    {
        string blockType = GetShotBlockTypeLabel(interaction);
        int neededRoll = GetOutfieldBlockRequiredRoll(interaction);
        return $"{GetTokenInstructionName(interaction.defender)} ({blockType}, {BuildNeededRollInstruction(neededRoll, "")})";
    }

    private string BuildPreviewGkSaveInstruction(ShotInteraction gkSave)
    {
        string saveHexInfo = gkSave.interactionHex != null ? $" at {HexGridUtils.FormatHexCoordinates(gkSave.interactionHex)}" : string.Empty;
        return $"GK save: {GetTokenInstructionName(gkSave.defender)}{saveHexInfo} ({BuildSavingAttributeInstruction(gkSave.defender, gkSave.gkPenalty ?? 0)})";
    }

    private void ClearTargetSelectionPreviewPath()
    {
        foreach (HexCell pathHex in targetSelectionPreviewPath)
        {
            if (pathHex == null) continue;
            pathHex.ResetHighlight();
            hexGrid.highlightedHexes.Remove(pathHex);
        }
        targetSelectionPreviewPath.Clear();
        targetSelectionPreviewSaveHex = null;

        foreach (HexCell targetHex in shotTargetSelectionTargets)
        {
            if (targetHex == null) continue;
            targetHex.HighlightHex("CanShootFrom", 1);
            if (!hexGrid.highlightedHexes.Contains(targetHex))
            {
                hexGrid.highlightedHexes.Add(targetHex);
            }
        }
    }

    private void ClearShotTargetSelectionHighlights()
    {
        ClearTargetSelectionPreviewPath();
        foreach (HexCell targetHex in shotTargetSelectionTargets)
        {
            if (targetHex == null) continue;
            targetHex.ClearRaisedGoalTarget();
            targetHex.ResetHighlight();
            hexGrid.highlightedHexes.Remove(targetHex);
        }

        shotTargetSelectionTargets.Clear();
        hoveredTargetSelectionPreviewTarget = null;
    }
    
    public void StartShotProcess(PlayerToken shootingToken, string shotType)
    {
        ClearShotCommitPreview();
        ClearTargetSelectionPreviewPath();
        hexGrid.ClearHighlightedHexes();
        isWaitingForShotCommitConfirmation = false;
        if (shootingToken == null)
        {
            Debug.LogError("Shooting token is NULL! Cannot proceed with shot.");
            return;
        }

        HexCell shooterHex = shootingToken.GetCurrentHex();
        if (shooterHex == null)
        {
            Debug.LogError($"Shooting token {shootingToken.name} is not on any hex! Cannot proceed with shot.");
            return;
        }
        if (!shooterHex.CanShootFrom)
        {
            Debug.LogError($"Token {shootingToken.name} is on hex {shooterHex.coordinates}, but this hex is not a valid shooting hex!");
            return;
        }
        if (!CanStartShotFromCurrentPossession(shootingToken))
        {
            Debug.LogWarning($"Shot cancelled for {shootingToken.name}: current possession, ball hex, or attacking direction does not allow a shot from {shooterHex.coordinates}.");
            isActivated = false;
            isAvailable = false;
            isWaitingForSnapshotDecisionFromLoose = false;
            isWaitingForShotCommitConfirmation = false;
            return;
        }

        MatchManager.Instance.RecordActionSelection(
            shotType == "snapshot" ? "snapshot" : "shot",
            shootingToken,
            shooterHex,
            new Dictionary<string, string> { ["shotType"] = shotType });
        CommitToThisAction(shotType == "snapshot" ? MatchManager.MatchActionKind.None : MatchManager.MatchActionKind.Shot);
        shooter = shootingToken;
        this.shotType = shotType;
        isActivated = true;
        ResetExpectedGoalContext();

        if (shotType == "snapshot")
        {
            Debug.Log("Snapshot initiated. Allow one defender to move 2 hexes.");
            if (shooterHex.isInPenaltyBox == 0) MatchManager.Instance.gameData.gameLog.LogEvent(shooter, MatchManager.ActionType.ShotAttempt, shotType: "snapO");
            else MatchManager.Instance.gameData.gameLog.LogEvent(shooter, MatchManager.ActionType.ShotAttempt, shotType: "snap");
            StartDefenderMovementPhase();
        }
        else
        {
            Debug.Log("Full Power Shot initiated. Proceeding to target selection.");
            if (shooterHex.isInPenaltyBox == 0)
            {
                Debug.Log("Shooter is OUTSIDE the penalty box. -1 to shot power.");
                MatchManager.Instance.gameData.gameLog.LogEvent(shooter, MatchManager.ActionType.ShotAttempt, shotType: "shot");
                Debug.Log("Goalkeeper can move 1 hex");
                // TODO: Implement Goalkeeper movement for the Box in case of a Shot from outside the box
            }
            else
            {
                MatchManager.Instance.gameData.gameLog.LogEvent(shooter, MatchManager.ActionType.ShotAttempt, shotType: "shotO");
            }
            HandleTargetSelection();
        }
    }

    internal float CalculateResolvedHeaderExpectedGoals(int power, HexCell target)
    {
        PlayerToken keeper = hexGrid.GetDefendingGK();
        HexCell keeperHex = keeper?.GetCurrentHex();
        HexCell saveTarget = GetClosestGKSaveHexOnPath(ball.GetCurrentHex().HeadingPaths[target], keeperHex);
        if (saveTarget == null) return 1f;

        int penalty = HexGridUtils.GetHexStepDistance(keeperHex, saveTarget) == 3 ? -1 : 0;
        return ExpectedStatsCalculator.CalculateKeeperConcedeProbability(power, keeper.saving, penalty);
    }

    public async void ProcessHeaderAtGoal(PlayerToken attacker, int attackerTotalScore, HexCell headerTargetHex,
        int attackerHeaderRoll = 0, int attackerHeaderModifier = 0, float? headerExpectedGoals = null)
    {
        isActivated = true;
        isHeaderAtGoal = true;
        shooter = attacker;
        totalShotPower = attackerTotalScore;
        targetHex = headerTargetHex;
        shotType = "header";
        this.headerAttacker = attacker;
        this.headerAttackerTotalScore = attackerTotalScore;
        this.headerTargetHex = headerTargetHex;

        // Find the defending GK and their hex
        PlayerToken defendingGK = hexGrid.GetDefendingGK();
        HexCell gkHex = defendingGK?.GetCurrentHex();

        // Find the saveHex closest to the GK, preferring the GK's own hex when it is on the path.
        // TODO: Retrieve the path from the JSON
        List<HexCell> path = ball.GetCurrentHex().HeadingPaths[headerTargetHex];
        saveHex = GetClosestGKSaveHexOnPath(path, gkHex);
        LogShotOnTarget(attacker);

        if (saveHex == null)
        {
            // No save possible, goal!
            Debug.Log("No saveHex found, header at goal is a GOAL!");
            MatchManager.Instance.gameData.gameLog.LogEvent(attacker, MatchManager.ActionType.GoalScored);
            // Animate ball to target, then trigger goal flow
            await helperFunctions.StartCoroutineAndWait(groundBallManager.HandleGroundBallMovement(headerTargetHex, allowGKBoxMove: false));
            goalFlowManager.StartGoalFlow(attacker);
            ResetShotProcess();
            return;
        }

        int saveDistance = HexGridUtils.GetHexStepDistance(gkHex, saveHex);
        headerGkPenalty = 0;
        if (saveDistance == 3) headerGkPenalty = -1;

        // GK can attempt a save
        Debug.Log($"GK {defendingGK.name} can attempt a save at {saveHex.coordinates} with penalty {headerGkPenalty}. Header power is {headerAttackerTotalScore}. Waiting for GK dice roll...");
        // StartCoroutine(PerformGKHeaderSave(defendingGK, headerGkPenalty));
        // Debug.Log($"Press [R] to roll for GK save attempt (header at goal).");
        isWaitingForGKDiceRoll = true;
        DuelResolutionPanelController.Instance?.BeginHeaderSave(this, () => isWaitingForGKDiceRoll,
            attacker, attackerHeaderRoll, attackerTotalScore, attackerHeaderModifier, defendingGK, headerGkPenalty, headerExpectedGoals);
    }

    private int headerSavePresentationVersion;
    private bool shotOnTargetLogged;
    private bool UsesGroundShotPresentation => !isHeaderAtGoal;

    public static string FreeKickShotGuidance(int naturalRoll, int power)
        => naturalRoll <= 0 ? "Natural 1: off target unless blocked · Power 9+: outfield blocks skipped · JACKPOT: perfect height"
            : naturalRoll == 1 ? "Natural 1 · Off target unless blocked"
            : power >= 9 ? "Perfect height · Outfield blocks skipped"
            : "Shot power below 9 · Outfield blocks may attempt";

    private bool BeginFreeKickShotPresentation()
    {
        var panel = DuelResolutionPanelController.Instance;
        if (panel == null) return false;
        if (panel.IsShotComparisonFor(this)) return true;
        var keeper = hexGrid.GetDefendingGK();
        var interaction = interceptors.FirstOrDefault(entry => entry != null && entry.IsGK)
            ?? expectedGoalGkSaveInteraction;
        if (keeper == null || !panel.BeginShotComparison(this,
            () => isWaitingForShotRoll || isWaitingForGKDiceRoll || isWaitingForBlockDiceRoll,
            "Free Kick Shot", shooter, keeper, BuildShotPresentationAttribute(),
            interaction != null ? BuildGroundSaveAttribute(interaction) : $"Saving {keeper.saving}",
            CalculateFreeKickPresentationExpectedGoals(), FreeKickShotGuidance(0, 0),
            "Pending shot power, blocks and goalkeeper positioning")) return false;
        // Restore the manager's authoritative shot after a result countdown or GK
        // movement. Resolving the view consumes no gameplay dice and never rerolls.
        if (shooterRoll > 0)
            panel.ResolveSingle(this, new GameplayDiceRollResult
                { roll = shooterRoll, isJackpot = shooterRollWasJackpot, jackpotEnabled = true },
                FreeKickShotGuidance(shooterRoll, totalShotPower), resolvedTotal: shooterRoll == 1 ? (int?)null : totalShotPower,
                continueWithNextRoll: true);
        return true;
    }

    private float CalculateFreeKickPresentationExpectedGoals()
    {
        // Initial presentation needs the aimed trajectory, before gameplay starts
        // gathering the post-roll block list. Do not change the logged shot context.
        if (shooterRoll == 0 && TryCalculateExpectedGoalsPreview(targetHex, FreeKickShotType,
            out float expectedGoals, out _, out _, out _)) return expectedGoals;
        return CalculateCurrentShotExpectedGoals();
    }

    private void BeginShooterPresentation()
    {
        if (!UsesGroundShotPresentation) return;
        if (IsPenaltyShot() && BeginPenaltyShotPresentation()) return;
        if (IsFreeKickShot() && BeginFreeKickShotPresentation()) return;
        var keeper = interceptors.FirstOrDefault(interaction => interaction != null && interaction.IsGK);
        var panel = DuelResolutionPanelController.Instance;
        if (keeper != null && panel != null && panel.BeginShotComparison(this,
            () => isWaitingForShotRoll || isWaitingForGKDiceRoll, GetActiveShotInstructionLabel(), shooter,
            keeper.defender, BuildShotPresentationAttribute(), BuildGroundSaveAttribute(keeper), CalculateCurrentShotExpectedGoals())) return;
        DuelResolutionPanelController.Instance?.BeginSingle(this, () => isWaitingForShotRoll,
            GetActiveShotInstructionLabel() + " · Shooter", shooter,
            BuildShotPresentationAttribute(),
            $"xGoals {CalculateCurrentShotExpectedGoals():0.00}", true, IsFreeKickShot() ? FreeKickShotGuidance(0, 0)
                : "Natural 1: off target · Other rolls: on target · JACKPOT total: JACKPOT");
    }

    private bool BeginPenaltyShotPresentation()
    {
        var panel = DuelResolutionPanelController.Instance;
        var keeper = PenaltyShootoutManager.ActiveShootout?.currentDefendingGoalkeeper
            ?? hexGrid.GetDefendingGK();
        if (panel == null || keeper == null) return false;
        float expectedGoals = TryCalculateExpectedGoalsPreview(targetHex, PenaltyShotType,
            out float preview, out _, out _, out _) ? preview : CalculateCurrentShotExpectedGoals();
        var savingPreview = new ShotInteraction
        {
            defender = keeper,
            gkPenalty = CalculateGKSavePenalty(keeper, 0)
        };
        return panel.BeginShotComparison(this, () => isWaitingForShotRoll || isWaitingForGKDiceRoll,
            GetActiveShotInstructionLabel(), shooter, keeper, BuildShotPresentationAttribute(),
            BuildGroundSaveAttribute(savingPreview), expectedGoals);
    }

    private string BuildShotPresentationAttribute()
    {
        var origin = GetShotOriginHex();
        int penalty = CalculateShootingPenalty(origin);
        if (penalty == 0) return $"Shooting {shooter.shooting}";
        var reasons = GetShootingPenaltyReasons(origin);
        string cap = reasons.Count > penalty ? "; capped at -2" : "";
        string floor = shooter.shooting < penalty ? "; minimum 0" : "";
        return $"Shooting {shooter.shooting} -{penalty} = {GameplayScore.EffectiveAttribute(shooter.shooting, -penalty)} ({string.Join(", ", reasons)}{cap}{floor})";
    }

    private string BuildGroundSaveAttribute(ShotInteraction interaction)
    {
        var keeper = interaction.defender;
        int penalty = interaction.gkPenalty ?? 0;
        if (penalty == 0) return $"Saving {keeper.saving}";
        string reason = IsPenaltyShot() ? "Penalty kick modifier"
            : shotType == "snapshot" && tokenMoveforDeflection == keeper
            ? "Snapshot movement / distance penalty" : "Distance Penalty";
        return $"Saving {keeper.saving} {penalty:+0;-0} = {GameplayScore.EffectiveAttribute(keeper.saving, penalty)} ({reason}{(keeper.saving + penalty < 0 ? "; minimum 0" : "")})";
    }

    private void BeginGroundSavePresentation(ShotInteraction interaction)
    {
        if (!UsesGroundShotPresentation || interaction == null) return;
        var keeper = interaction.defender;
        int modifier = interaction.gkPenalty ?? 0;
        var panel = DuelResolutionPanelController.Instance;
        if (panel == null) return;
        if (IsFreeKickShot()) BeginFreeKickShotPresentation();
        if (panel.ContinueShotSaving(this, () => isWaitingForGKDiceRoll, keeper,
            totalShotPower, modifier, interaction.isOutsideBoxGoalkeeperHandSave,
            BuildGroundSaveAttribute(interaction), IsFreeKickShot() ? FreeKickShotGuidance(shooterRoll, totalShotPower) : null)) return;
        // Some save interactions become available only after an external GK decision.
        // Reuse the already-resolved shot; no gameplay dice are consumed here.
        if (!panel.BeginShotComparison(this, () => isWaitingForGKDiceRoll, GetActiveShotInstructionLabel(),
            shooter, keeper, BuildShotPresentationAttribute(), BuildGroundSaveAttribute(interaction), CalculateCurrentShotExpectedGoals())) return;
        panel.ResolveSingle(this, new GameplayDiceRollResult
            { roll = shooterRoll, isJackpot = shooterRollWasJackpot, jackpotEnabled = true },
            "", resolvedTotal: totalShotPower, continueWithNextRoll: true);
        panel.ContinueShotSaving(this, () => isWaitingForGKDiceRoll, keeper,
            totalShotPower, modifier, interaction.isOutsideBoxGoalkeeperHandSave,
            BuildGroundSaveAttribute(interaction));
    }
    private static string FormatHeaderPower(int value) => value == 50 ? "JACKPOT" : value.ToString();

    private void BeginHeaderHandlingPresentation(PlayerToken goalkeeper)
    {
        DuelResolutionPanelController.Instance?.BeginSingle(this, () => isWaitingforHandlingTest,
            (isHeaderAtGoal ? "Header at Goal" : GetActiveShotInstructionLabel()) + " · Handling", goalkeeper, $"Handling: {goalkeeper.handling}",
            isHeaderAtGoal ? "Header saved" : "Shot saved",
            false, SingleRollResolutionPresentation.HandlingGuidance(goalkeeper.handling));
    }

    public void PerformGKHeaderSave(int? rigRoll = null)
    {
        RollInputOverride? rollOverride = rigRoll.HasValue
            ? new RollInputOverride
            {
                hasOverride = true,
                roll = rigRoll.Value,
                isJackpot = false
            }
            : null;
        PerformGKHeaderSave(rollOverride);
    }

    public async void PerformGKHeaderSave(RollInputOverride? rollOverride)
    {
        if (!isActivated || !isHeaderAtGoal || !isWaitingForGKDiceRoll) return;
        int presentationVersion = headerSavePresentationVersion;
        // Roll for GK
        PlayerToken gkToken = hexGrid.GetDefendingGK();
        isWaitingForGKDiceRoll = false;
        GameplayDiceRollResult saveRoll = MatchManager.Instance.ResolveGameplayDiceRoll(
            "header_at_goal_gk_save",
            rollOverride,
            actor: gkToken,
            relatedToken: headerAttacker,
            sourceHex: gkToken != null ? gkToken.GetCurrentHex() : null,
            targetHex: saveHex,
            details: new Dictionary<string, string>
            {
                ["gkPenalty"] = headerGkPenalty.ToString(),
                ["attackerTotalScore"] = headerAttackerTotalScore.ToString()
            });
        bool isJackpot = saveRoll.isJackpot;
        int gkRoll = saveRoll.roll;
        int totalSavingPower = GameplayScore.Total(gkToken.saving, gkRoll, headerGkPenalty, isJackpot);
        if (totalSavingPower == 50) Debug.Log($"GK {gkToken.name} rolls A JACKPOT!!!");
        else Debug.Log($"GK {gkToken.name} rolls {gkRoll} + Saving: {gkToken.saving} + Penalty: {headerGkPenalty} = {totalSavingPower}");
        MatchManager.Instance.gameData.gameLog.LogEvent(
            gkToken,
            MatchManager.ActionType.SaveAttempt
        );

        string saveOutcome = totalSavingPower == headerAttackerTotalScore ? "TIED SAVE · Loose ball follows"
            : totalSavingPower > headerAttackerTotalScore ? "SAVED · Handling test follows" : "GOAL";
        await helperFunctions.StartCoroutineAndWait(SingleRollResolutionPresentation.Resolve(this, saveRoll,
            $"Saving total: {FormatHeaderPower(totalSavingPower)} · {saveOutcome}",
            continueWithScatter: totalSavingPower == headerAttackerTotalScore,
            scatterOwner: looseBallManager, resolvedTotal: totalSavingPower));
        if (!IsOnlineShotContinuationCurrent(presentationVersion)) return;

        // Compare with attacker's total
        if (totalSavingPower == headerAttackerTotalScore)
        {
            Debug.Log($"{gkToken.name} ties the attacker's header! Loose Ball situation initiated.");
            MatchManager.Instance.SetLastToken(headerAttacker);
            MatchManager.Instance.SetHangingPass("shot");
            await helperFunctions.StartCoroutineAndWait(groundBallManager.HandleGroundBallMovement(saveHex, allowGKBoxMove: false));
            if(!IsOnlineShotContinuationCurrent(presentationVersion))return;
            await helperFunctions.StartCoroutineAndWait(MoveGoalkeeperToSaveHex(gkToken));
            if(!IsOnlineShotContinuationCurrent(presentationVersion))return;
            await helperFunctions.StartCoroutineAndWait(looseBallManager.ResolveLooseBall(gkToken, LooseBallSourceType.GroundDeflection, allowGKBoxMove: false, presentationContext: LooseBallPresentationContext.ShotResolution, isHeaderShotContinuation: true, isTiedGoalkeeperSave: true));
            if(!IsOnlineShotContinuationCurrent(presentationVersion))return;
            ResetShotProcess();
        }
        else if (totalSavingPower > headerAttackerTotalScore)
        {
            Debug.Log($"{gkToken.name} saves the header! Will they hold the ball? Needs to roll lower than {gkToken.handling} to hold the ball. Press [R] to roll for Handling Test!");
            await helperFunctions.StartCoroutineAndWait(groundBallManager.HandleGroundBallMovement(saveHex, allowGKBoxMove: false));
            if(!IsOnlineShotContinuationCurrent(presentationVersion))return;
            await helperFunctions.StartCoroutineAndWait(MoveGoalkeeperToSaveHex(gkToken));
            if(!IsOnlineShotContinuationCurrent(presentationVersion))return;
            // MatchManager.Instance.ChangePossession();
            isWaitingforHandlingTest = true;
            BeginHeaderHandlingPresentation(gkToken);
        }
        else // attacker wins
        {
            Debug.Log($"{headerAttacker.name} wins the header at goal! GOAL!");
            await helperFunctions.StartCoroutineAndWait(groundBallManager.HandleGroundBallMovement(headerTargetHex, headerAttackerTotalScore/2, allowGKBoxMove: false));
            if(!IsOnlineShotContinuationCurrent(presentationVersion))return;
            MatchManager.Instance.gameData.gameLog.LogEvent(
                        headerAttacker
                        , MatchManager.ActionType.GoalScored
                    );
            goalFlowManager.StartGoalFlow(headerAttacker);
            ResetShotProcess();
        }
    }

    private async Task HandleClicksForSnapMovement(PlayerToken token, HexCell hex)
    {
        if (token != null && isWaitingforBlockerSelection)
        {
            Debug.Log($"PlayerToken {token.name} clicked, for Snapshot");

            if (IsValidSnapshotBlockerToken(token))
            {
                SelectSnapshotBlocker(token);
            }
            else
            {
                Debug.LogWarning($"{token.name} cannot be selected as the Snapshot blocker.");
            }

            return;
        }

        if (CanSwitchSnapshotBlocker(token))
        {
            SelectSnapshotBlocker(token);
            return;
        }

        if (hex != null && isWaitingforBlockerMovement)
        {
            Debug.Log($"Hex clicked: {hex.name}");

            if (IsValidSnapshotBlockerDestination(hex))
            {
                if (tokenMoveforDeflection != null)
                {
                    Debug.Log($"Moving {tokenMoveforDeflection.name} to hex {hex.coordinates}");
                    GameInputManager.ConsumeCurrentClick(
                        nameof(ShotManager),
                        "snapshot_defender_movement",
                        "target_selected");
                    IsMovingSnapshotBlocker = true;
                    isWaitingforBlockerMovement = false;
                    hoveredSnapshotBlockerMovementHex = null;
                    hexGrid.ClearHighlightedHexes();
                    try
                    {
                        await helperFunctions.StartCoroutineAndWait(
                            movementPhaseManager.MoveTokenToHex(hex, tokenMoveforDeflection, false));
                    }
                    finally
                    {
                        IsMovingSnapshotBlocker = false;
                    }

                    CompleteDefenderMovement();
                }
                else
                {
                    Debug.LogWarning("No token selected to move.");
                }
            }
            else
            {
                Debug.LogWarning("Clicked hex is not a valid movement target.");
                if (token == null)
                {
                    ClearSnapshotBlockerSelection();
                }
            }
        }
        else if (
            hex != null // we clicked a Hex
            && isWaitingForTargetSelection // We are indeed waiting for a targetSelection
            && shotTargetSelectionTargets.Contains(hex) // one of the target Hexes
        )
        {
            Debug.Log($"Valid selected Target Hex: {hex.name}");
            GameInputManager.ConsumeCurrentClick(nameof(ShotManager), "select_shot_target", "target_selected");
            HandleTargetClick(hex);                    
        }
        else
        {
            Debug.LogWarning("No valid hex or token clicked.");
        }
    }

    private bool CanSwitchSnapshotBlocker(PlayerToken token)
    {
        return shotType == "snapshot"
            && MatchManager.Instance != null
            && MatchManager.Instance.difficulty_level < 3
            && isWaitingforBlockerMovement
            && IsValidSnapshotBlockerToken(token)
            && token != tokenMoveforDeflection;
    }

    private void SelectSnapshotBlocker(PlayerToken token)
    {
        if (tokenMoveforDeflection != null && tokenMoveforDeflection != token)
        {
            Debug.Log($"Switching Defender selection to {token.name}. Clearing previous highlights.");
            hexGrid.ClearHighlightedHexes();
        }

        Debug.Log($"Selecting defender {token.name}. Highlighting reachable hexes.");
        tokenMoveforDeflection = token;
        GameInputManager.ConsumeCurrentClick(nameof(ShotManager), "select_snapshot_blocker", "selected", consumedByHomeTeam: token.isHomeTeam);
        hoveredSnapshotBlockerMovementHex = null;
        movementPhaseManager.HighlightValidMovementHexes(token, SnapshotDefenderMovementRange, false);
        isWaitingforBlockerSelection = false;
        isWaitingforBlockerMovement = true;
    }

    private void RefreshSnapshotBlockerMovementHighlights()
    {
        if (tokenMoveforDeflection == null)
        {
            return;
        }

        movementPhaseManager.HighlightValidMovementHexes(tokenMoveforDeflection, SnapshotDefenderMovementRange, false);
        if (hoveredSnapshotBlockerMovementHex != null && hexGrid.highlightedHexes.Contains(hoveredSnapshotBlockerMovementHex))
        {
            hoveredSnapshotBlockerMovementHex.HighlightHex("MovementDestinationHover");
        }
    }

    private void ClearSnapshotBlockerSelection()
    {
        if (tokenMoveforDeflection != null)
        {
            Debug.Log($"Clearing selected snapshot blocker {tokenMoveforDeflection.name} after invalid destination click.");
        }

        tokenMoveforDeflection = null;
        hoveredSnapshotBlockerMovementHex = null;
        hexGrid.ClearHighlightedHexes();
        isWaitingforBlockerMovement = false;
        isWaitingforBlockerSelection = true;
    }

    private void StartDefenderMovementPhase()
    {
        isWaitingforBlockerSelection = true;
    }

    private IEnumerable<PlayerToken> GetSelectableSnapshotBlockers()
    {
        if (hexGrid == null)
        {
            yield break;
        }

        foreach (PlayerToken defender in hexGrid.GetDefenders())
        {
            if (IsValidSnapshotBlockerToken(defender))
            {
                yield return defender;
            }
        }
    }

    private bool IsValidSnapshotBlockerToken(PlayerToken token)
    {
        HeaderManager resolvedHeaderManager = EnsureHeaderManager();
        return token != null
            && !token.isAttacker
            && !token.isSentOff
            && token.GetCurrentHex() != null
            && (movementPhaseManager == null || (!movementPhaseManager.stunnedTokens.Contains(token) && !movementPhaseManager.stunnedforNext.Contains(token)))
            && (resolvedHeaderManager == null || (!resolvedHeaderManager.attackerWillJump.Contains(token) && !resolvedHeaderManager.defenderWillJump.Contains(token)))
            && GetValidSnapshotBlockerDestinations(token).Count > 0;
    }

    private HeaderManager EnsureHeaderManager()
    {
        if (headerManager == null)
        {
            headerManager = FindAnyObjectByType<HeaderManager>();
        }

        return headerManager;
    }

    public List<HexCell> GetValidSnapshotBlockerDestinationsForDecisionPreview(PlayerToken token)
    {
        return GetValidSnapshotBlockerDestinations(token);
    }

    private List<HexCell> GetValidSnapshotBlockerDestinations(PlayerToken token)
    {
        List<HexCell> validDestinations = new();
        if (token == null || hexGrid == null)
        {
            return validDestinations;
        }

        HexCell defenderHex = token.GetCurrentHex();
        if (defenderHex == null)
        {
            return validDestinations;
        }

        var (reachableHexes, _) = HexGridUtils.GetReachableHexes(hexGrid, defenderHex, SnapshotDefenderMovementRange);
        foreach (HexCell hex in reachableHexes)
        {
            if (hex != null && !hex.isAttackOccupied && !hex.isDefenseOccupied && !hex.isOutOfBounds)
            {
                validDestinations.Add(hex);
            }
        }

        return validDestinations;
    }

    private bool IsValidSnapshotBlockerDestination(HexCell hex)
    {
        if (hex == null || tokenMoveforDeflection == null)
        {
            return false;
        }

        if (hex.isAttackOccupied || hex.isDefenseOccupied || hex.isOutOfBounds)
        {
            return false;
        }

        HexCell defenderHex = tokenMoveforDeflection.GetCurrentHex();
        if (defenderHex == null)
        {
            return false;
        }

        var (reachableHexes, _) = HexGridUtils.GetReachableHexes(hexGrid, defenderHex, SnapshotDefenderMovementRange);
        if (!reachableHexes.Contains(hex))
        {
            Debug.LogWarning($"{hex.name} is not within 2 hexes of selected snapshot blocker {tokenMoveforDeflection.name}.");
            return false;
        }

        return true;
    }

    public void CompleteDefenderMovement()
    {
        Debug.Log("Defender movement phase complete. Proceeding to target selection.");
        hoveredSnapshotBlockerMovementHex = null;
        isWaitingforBlockerMovement = false;
        HandleTargetSelection();
    }

    public void HandleTargetSelection()
    {
        Debug.Log("Highlighting CanShootTo hexes for target selection.");
        ClearShotTargetSelectionHighlights();
        HexCell originHex = GetShotOriginHex();
        if (originHex == null || originHex.ShootingPaths == null)
        {
            Debug.LogError("Cannot select a shot target because the shot origin has no shooting paths.");
            ResetShotProcess();
            return;
        }

        Dictionary<HexCell, List<HexCell>> shootingPaths = originHex.ShootingPaths;

        // Highlight and raise all CanShootTo hexes
        foreach (var canShootToHex in shootingPaths.Keys)
        {
            canShootToHex.HighlightRaisedGoalTarget("CanShootFrom", ShotTargetElevation, 1);
            if (!hexGrid.highlightedHexes.Contains(canShootToHex))
            {
                hexGrid.highlightedHexes.Add(canShootToHex);
            }
            if (!shotTargetSelectionTargets.Contains(canShootToHex))
            {
                shotTargetSelectionTargets.Add(canShootToHex);
            }
        }

        Debug.Log("Waiting for target selection...");
        isWaitingForTargetSelection = true;
    }

    public void HandleTargetClick(HexCell clickedTargethex)
    {
        ClearTargetSelectionPreviewPath();
        targetHex = clickedTargethex;
        Debug.Log($"Target hex {targetHex.coordinates} selected. Preparing trajectory.");
        HexCell originHex = GetShotOriginHex();
        if (originHex == null || originHex.ShootingPaths == null)
        {
            Debug.LogError("Cannot resolve shot target because the shot origin has no shooting paths.");
            ResetShotProcess();
            return;
        }

        ClearShotTargetSelectionHighlights();
        ball.HoldGoalTargetUntilBallMoves(targetHex);
        trajectoryPath = originHex.ShootingPaths[targetHex];
        ClearPendingOutsideBoxGKShotDecision();
        outsideBoxGKShotDecisionResolved = false;
        if (MatchManager.Instance != null && MatchManager.Instance.difficulty_level == 1)
        {
            HighlightTrajectoryPath();
        }
        isWaitingForTargetSelection = false;
        shotTargetSelectionTargets.Clear();
        if (IsFreeKickShot() || IsPenaltyShot())
        {
            StartCoroutine(StartFreeKickShooterRollPhase());
        }
        else
        {
            StartCoroutine(StartInterceptionPhase());
        }
    }

    private void HighlightTrajectoryPath()
    {
        foreach (HexCell hex in trajectoryPath)
        {
            hex.HighlightHex("ballPath");
            hexGrid.highlightedHexes.Add(hex);
        }
    }

    private IEnumerator StartInterceptionPhase()
    {
        Debug.Log("Starting interception phase.");
        alreadyInterceptedDefs ??= new List<PlayerToken>();
        ClearPendingOutsideBoxGKShotDecision();
        interceptors = GatherInterceptors(trajectoryPath);
        CaptureExpectedGoalInteractions(interceptors);
        Debug.Log($"Shot interactions found: {interceptors.Count}");
        StartCoroutine(OfferBlockRoll());
        yield return null;

    }

    private IEnumerator StartFreeKickShooterRollPhase()
    {
        Debug.Log(IsPenaltyShot()
            ? "Penalty Kick target selected. Shooter must roll before the GK save attempt."
            : "Free Kick Shot target selected. Shooter must roll before block attempts.");
        alreadyInterceptedDefs ??= new List<PlayerToken>();
        alreadyInterceptedDefs.Clear();
        interceptors.Clear();
        currentShotInteraction = null;
        currentDefenderBlockingHex = null;
        saveHex = null;
        ClearPendingOutsideBoxGKShotDecision();
        outsideBoxGKShotDecisionResolved = false;
        CaptureExpectedGoalInteractions(interceptors);
        isWaitingForShotRoll = true;
        BeginShooterPresentation();
        yield return null;
    }

    private List<ShotInteraction> GatherInterceptors(List<HexCell> path)
    {
        List<ShotInteraction> shotInteractions = new();
        if (path == null || path.Count == 0)
        {
            return shotInteractions;
        }

        PlayerToken defendingGK = hexGrid.GetDefendingGK();
        foreach (PlayerToken defender in hexGrid.GetDefenders())
        {
            if (defender == null
                || defender == defendingGK
                || defender.IsGoalKeeper
                || HasAlreadyInteracted(defender))
            {
                continue;
            }

            ShotInteraction outfieldInteraction = BuildOutfieldBlockInteraction(defender, path);
            if (outfieldInteraction != null)
            {
                shotInteractions.Add(outfieldInteraction);
            }
        }

        ShotInteraction gkInteraction = BuildGKSaveInteraction(path);
        if (gkInteraction != null)
        {
            shotInteractions.Add(gkInteraction);
        }

        return SortShotInteractions(shotInteractions);
    }

    private List<ShotInteraction> GatherOutfieldBlockInteractions(List<HexCell> path)
    {
        List<ShotInteraction> shotInteractions = new();
        if (path == null || path.Count == 0)
        {
            return shotInteractions;
        }

        PlayerToken defendingGK = hexGrid.GetDefendingGK();
        foreach (PlayerToken defender in hexGrid.GetDefenders())
        {
            if (defender == null
                || defender == defendingGK
                || defender.IsGoalKeeper
                || HasAlreadyInteracted(defender))
            {
                continue;
            }

            ShotInteraction outfieldInteraction = BuildOutfieldBlockInteraction(defender, path);
            if (outfieldInteraction != null)
            {
                shotInteractions.Add(outfieldInteraction);
            }
        }

        return SortShotInteractions(shotInteractions);
    }

    private ShotInteraction BuildOutfieldBlockInteraction(PlayerToken defender, List<HexCell> path)
    {
        HexCell defenderHex = defender.GetCurrentHex();
        if (defenderHex == null)
        {
            return null;
        }

        for (int i = 0; i < path.Count; i++)
        {
            HexCell pathHex = path[i];
            if (pathHex != null && pathHex.GetOccupyingToken() == defender)
            {
                Debug.Log($"Path blocked by defender {defender.name} at shot hex {pathHex.coordinates}.");
                return new ShotInteraction
                {
                    defender = defender,
                    interactionHex = pathHex,
                    type = ShotInteractionType.OutfieldBlock,
                    pathIndex = i,
                    requiredNaturalRoll = 5,
                    gkPenalty = null
                };
            }
        }

        for (int i = 0; i < path.Count; i++)
        {
            HexCell pathHex = path[i];
            if (pathHex == null || pathHex.isAttackOccupied)
            {
                continue;
            }

            if (pathHex.GetNeighbors(hexGrid).Contains(defenderHex))
            {
                Debug.Log($"Defender {defender.name} can block through ZOI at shot hex {pathHex.coordinates}.");
                return new ShotInteraction
                {
                    defender = defender,
                    interactionHex = pathHex,
                    type = ShotInteractionType.OutfieldBlock,
                    pathIndex = i,
                    requiredNaturalRoll = 6,
                    gkPenalty = null
                };
            }
        }

        return null;
    }

    private ShotInteraction BuildGoalkeeperOutfieldBlockInteraction(PlayerToken goalkeeper, List<HexCell> path)
    {
        if (goalkeeper == null)
        {
            return null;
        }

        ShotInteraction interaction = BuildOutfieldBlockInteraction(goalkeeper, path);
        if (interaction == null)
        {
            return null;
        }

        return ApplyGoalkeeperBlockRules(interaction, goalkeeper.GetCurrentHex());
    }

    private static ShotInteraction ApplyGoalkeeperBlockRules(ShotInteraction interaction, HexCell goalkeeperHex)
    {
        if (interaction == null) return null;

        bool insideOwnBox = GoalKeeperManager.IsOwnPenaltyHex(interaction.defender, goalkeeperHex);
        interaction.isGoalkeeperOutfieldBlock = true;
        interaction.effectiveTackling = insideOwnBox ? interaction.defender.saving : 0;
        interaction.blockTypeNaturalRoll = interaction.requiredNaturalRoll;
        interaction.requiredNaturalRoll = insideOwnBox ? 6 : 7;
        return interaction;
    }

    private ShotInteraction BuildGKSaveInteraction(List<HexCell> path)
    {
        PlayerToken defendingGK = hexGrid.GetDefendingGK();
        HexCell gkHex = defendingGK?.GetCurrentHex();
        if (defendingGK == null || gkHex == null || HasAlreadyInteracted(defendingGK))
        {
            return null;
        }

        bool allowOutsideHandSave = ShouldUseOutsideBoxGKShotDecision();
        HexCell contactHex = GoalKeeperManager.SelectTrajectoryWallHex(path, defendingGK, gkHex, allowOutsideHandSave);
        if (contactHex == null)
        {
            return allowOutsideHandSave ? BuildGoalkeeperOutfieldBlockInteraction(defendingGK, path) : null;
        }

        bool outsideBox = !GoalKeeperManager.IsOwnPenaltyHex(defendingGK, contactHex);
        ShotInteraction interaction = CreateGKSaveInteraction(defendingGK, contactHex, path, outsideBox);
        if (outsideBox)
        {
            if (!outsideBoxGKShotDecisionResolved)
            {
                pendingOutsideBoxGKSaveInteraction = interaction;
                saveHex = interaction.interactionHex;
                Debug.Log($"Goalkeeper {defendingGK.name} has only outside-box save hexes on this shot. Waiting for [D]ive or [B]lock decision.");
            }
            return null;
        }

        Debug.Log($"Goalkeeper {defendingGK.name} can attempt a save at {interaction.interactionHex.coordinates} with penalty {interaction.gkPenalty ?? 0}");
        return interaction;
    }

    private bool ShouldUseOutsideBoxGKShotDecision()
    {
        return !isHeaderAtGoal && !IsPenaltyShot();
    }

    private ShotInteraction CreateGKSaveInteraction(PlayerToken defendingGK, HexCell candidateSaveHex, List<HexCell> path, bool outsideBoxHandSave)
    {
        HexCell gkHex = defendingGK?.GetCurrentHex();
        int saveDistance = HexGridUtils.GetHexStepDistance(gkHex, candidateSaveHex);
        int pathIndex = path != null ? path.IndexOf(candidateSaveHex) : -1;

        return new ShotInteraction
        {
            defender = defendingGK,
            interactionHex = candidateSaveHex,
            type = ShotInteractionType.GKSave,
            pathIndex = pathIndex >= 0 ? pathIndex : int.MaxValue,
            requiredNaturalRoll = 0,
            gkPenalty = CalculateGKSavePenalty(defendingGK, saveDistance),
            isOutsideBoxGoalkeeperHandSave = outsideBoxHandSave
        };
    }

    private int CalculateGKSavePenalty(PlayerToken defendingGK, int saveDistance)
    {
        bool movedAsSnapshotDefender = shotType == "snapshot" && tokenMoveforDeflection == defendingGK;
        return CalculateGKSavePenalty(defendingGK, saveDistance, movedAsSnapshotDefender);
    }

    private int CalculateGKSavePenalty(
        PlayerToken defendingGK,
        int saveDistance,
        bool movedAsSnapshotDefender,
        bool ignoreLivePenaltyMode = false)
    {
        if (defendingGK == null)
        {
            return 0;
        }

        if (!ignoreLivePenaltyMode && IsPenaltyShot())
        {
            return -2;
        }

        if (movedAsSnapshotDefender)
        {
            if (saveDistance == 2) return -1;
            if (saveDistance == 3) return -2;
            return 0;
        }

        return saveDistance == 3 ? -1 : 0;
    }

    private HexCell GetClosestGKSaveHexOnPath(List<HexCell> path, HexCell gkHex)
        => SelectLegalGoalkeeperSaveHex(path, hexGrid.GetDefendingGK(), gkHex);

    internal static HexCell SelectLegalGoalkeeperSaveHex(List<HexCell> path, PlayerToken goalkeeper, HexCell gkHex)
        => GoalKeeperManager.SelectTrajectoryWallHex(path, goalkeeper, gkHex, allowOutsideContact: false);

    private List<ShotInteraction> SortShotInteractions(List<ShotInteraction> interactions)
    {
        HexCell originHex = GetShotOriginHex();
        return interactions
            .Where(interaction => interaction?.defender != null && interaction.interactionHex != null)
            .OrderBy(interaction => originHex != null
                ? HexGridUtils.GetHexStepDistance(originHex, interaction.interactionHex)
                : interaction.pathIndex)
            .ThenBy(interaction => interaction.IsGK ? 1 : 0)
            .ThenBy(interaction => interaction.IsGK ? int.MaxValue : GetEffectiveShotBlockTackling(interaction))
            .ThenBy(interaction => GetTokenSortName(interaction.defender), StringComparer.Ordinal)
            .ThenBy(interaction => interaction.pathIndex)
            .ToList();
    }

    private string GetTokenSortName(PlayerToken token)
    {
        if (token == null)
        {
            return string.Empty;
        }

        return !string.IsNullOrWhiteSpace(token.playerName) ? token.playerName : token.name;
    }

    private bool HasAlreadyInteracted(PlayerToken token)
    {
        return token != null && alreadyInterceptedDefs != null && alreadyInterceptedDefs.Contains(token);
    }

    private void ClearPendingOutsideBoxGKShotDecision()
    {
        pendingOutsideBoxGKSaveInteraction = null;
        pendingOutsideBoxGKBlockInteraction = null;
        pendingOutsideBoxGKDecisionAfterShotRoll = false;
        isWaitingForOutsideBoxGKShotDecision = false;
    }

    private bool TryEnterOutsideBoxGKShotDecision(bool afterShotRoll)
    {
        if (pendingOutsideBoxGKSaveInteraction == null || outsideBoxGKShotDecisionResolved)
        {
            return false;
        }

        isWaitingForOutsideBoxGKShotDecision = true;
        pendingOutsideBoxGKDecisionAfterShotRoll = afterShotRoll;
        currentShotInteraction = null;
        currentDefenderBlockingHex = null;
        saveHex = pendingOutsideBoxGKSaveInteraction.interactionHex;
        pendingOutsideBoxGKBlockInteraction = BuildGoalkeeperOutfieldBlockInteraction(
            pendingOutsideBoxGKSaveInteraction.defender, trajectoryPath);
        Debug.Log(
            $"{pendingOutsideBoxGKSaveInteraction.defender.name} can only handle this shot outside their own penalty box at {saveHex?.coordinates.ToString() ?? "<unknown>"}. " +
            BuildOutsideBoxGKShotDecisionInstruction());
        return true;
    }

    private void SelectOutsideBoxGKHandSave()
    {
        ShotInteraction handSaveInteraction = pendingOutsideBoxGKSaveInteraction;
        bool afterShotRoll = pendingOutsideBoxGKDecisionAfterShotRoll;
        ClearPendingOutsideBoxGKShotDecision();
        outsideBoxGKShotDecisionResolved = true;

        if (handSaveInteraction == null)
        {
            StartCoroutine(OfferBlockRoll(allowGKBoxMove: false));
            return;
        }

        handSaveInteraction.isOutsideBoxGoalkeeperHandSave = true;
        interceptors.RemoveAll(interaction => interaction != null && interaction.defender == handSaveInteraction.defender);
        interceptors.Add(handSaveInteraction);
        interceptors = SortShotInteractions(interceptors);
        saveHex = handSaveInteraction.interactionHex;
        UpdateExpectedGoalGkInteraction(handSaveInteraction);
        Debug.Log($"{handSaveInteraction.defender.name} chooses to dive with hands outside the box at {saveHex.coordinates}.");
        ContinueAfterOutsideBoxGKShotDecision(afterShotRoll);
    }

    private void SelectOutsideBoxGKOutfieldBlock()
    {
        PlayerToken goalkeeper = pendingOutsideBoxGKSaveInteraction?.defender;
        ShotInteraction blockInteraction = pendingOutsideBoxGKBlockInteraction;
        bool afterShotRoll = pendingOutsideBoxGKDecisionAfterShotRoll;
        ClearPendingOutsideBoxGKShotDecision();
        outsideBoxGKShotDecisionResolved = true;
        UpdateExpectedGoalGkInteraction(null);

        if (blockInteraction != null)
        {
            interceptors.RemoveAll(interaction => interaction != null && interaction.defender == goalkeeper);
            interceptors.Add(blockInteraction);
            interceptors = SortShotInteractions(interceptors);
            expectedGoalOutfieldBlockInteractions.Add(CloneShotInteraction(blockInteraction));
            Debug.Log($"{goalkeeper.name} chooses to act as an outfielder for this shot.");
        }
        else
        {
            Debug.Log($"{goalkeeper?.name ?? "The goalkeeper"} chooses to act as an outfielder, but is not on the shot path or in ZOI and cannot block.");
        }

        ContinueAfterOutsideBoxGKShotDecision(afterShotRoll);
    }

    private void ContinueAfterOutsideBoxGKShotDecision(bool afterShotRoll)
    {
        if (afterShotRoll)
        {
            if (interceptors.Count == 0)
            {
                StartCoroutine(ResolveShotGoal());
                return;
            }

            StartCoroutine(OfferBlockRoll(allowGKBoxMove: false));
            return;
        }

        StartCoroutine(OfferBlockRoll(allowGKBoxMove: false));
    }

    private IEnumerator OfferBlockRoll(bool allowGKBoxMove = true)
    {
        if (TryEnterOutsideBoxGKShotDecision(afterShotRoll: shooterRoll > 0))
        {
            yield break;
        }

        if (allowGKBoxMove && ShouldOfferGKBoxMoveBeforeNextInteraction())
        {
            if (IsFreeKickShot())
            {
                yield return StartCoroutine(OfferFreeKickGKBoxMoveOnly());
            }
            else
            {
                yield return StartCoroutine(OfferGKBoxMoveAndRefreshGKInteraction());
            }
        }

        if (TryEnterOutsideBoxGKShotDecision(afterShotRoll: shooterRoll > 0))
        {
            yield break;
        }

        if (interceptors.Count == 0)
        {
            Debug.Log($"No more defenders to Deflect! The {shooter.name} may [R]oll! Good Luck!.");
            currentShotInteraction = null;
            currentDefenderBlockingHex = null;
            isWaitingForShotRoll = true;
            BeginShooterPresentation();
            yield break;
        }

        currentShotInteraction = interceptors[0];
        currentDefenderBlockingHex = currentShotInteraction.interactionHex;

        if (currentShotInteraction.IsGK)
        {
            saveHex = currentShotInteraction.interactionHex;
            if (shooterRoll > 0)
            {
                Debug.Log($"Goalkeeper {currentShotInteraction.defender.name} now attempts a save. Press [R] to roll");
                isWaitingForGKDiceRoll = true;
                BeginGroundSavePresentation(currentShotInteraction);
            }
            else
            {
                Debug.Log("The GK is next up. Shooter must Roll to shoot. Setting isWaitingForShotRoll to true.");
                isWaitingForShotRoll = true;
                BeginShooterPresentation();
            }
        }
        else
        {
            int tackling = GetEffectiveShotBlockTackling(currentShotInteraction);
            int tacklingRollNeeded = 10 - tackling;
            int finalRollNeeded = Math.Min(tacklingRollNeeded, currentShotInteraction.requiredNaturalRoll);
            string blockType = GetShotBlockTypeLabel(currentShotInteraction);
            Debug.Log($"{currentShotInteraction.defender.name} attempts an {blockType} shot block at {currentShotInteraction.interactionHex.coordinates}. {BuildNeededRollInstruction(finalRollNeeded, " to deflect")}. [R]oll!");
            isWaitingForBlockDiceRoll = true;
            string blockAttribute = $"{GetShotBlockAttributeLabel(currentShotInteraction)}: {tackling} · {blockType}";
            string blockGuidance = BuildNeededRollInstruction(GetOutfieldBlockRequiredRoll(currentShotInteraction), " to deflect") + " · JACKPOT: block";
            if (IsFreeKickShot() && BeginFreeKickShotPresentation()
                && DuelResolutionPanelController.Instance.ContinueShotBlock(this, () => isWaitingForBlockDiceRoll,
                    currentShotInteraction.defender, blockAttribute, blockGuidance,
                    FreeKickShotGuidance(shooterRoll, totalShotPower))) yield break;
            if (UsesGroundShotPresentation)
                DuelResolutionPanelController.Instance?.BeginSingle(this, () => isWaitingForBlockDiceRoll,
                    GetActiveShotInstructionLabel() + " · Defender Block", currentShotInteraction.defender,
                    blockAttribute, null, true, blockGuidance);
        }
    }

    private bool ShouldOfferGKBoxMoveBeforeNextInteraction()
    {
        if (gkWasOfferedMoveForBox || shooter == null || trajectoryPath == null || trajectoryPath.Count == 0)
        {
            return false;
        }

        HexCell originHex = GetShotOriginHex();
        if (originHex == null || originHex.isInPenaltyBox != 0)
        {
            return false;
        }

        int firstPenaltyBoxPathIndex = GetFirstDefendingPenaltyBoxPathIndex();
        if (firstPenaltyBoxPathIndex < 0)
        {
            return false;
        }

        return !interceptors.Any(interaction => interaction != null && interaction.pathIndex < firstPenaltyBoxPathIndex);
    }

    private int GetFirstDefendingPenaltyBoxPathIndex()
    {
        int targetPenaltyBox = targetHex != null && targetHex.isInGoal != 0
            ? targetHex.isInGoal
            : Math.Sign(targetHex != null ? targetHex.coordinates.x : 0);

        for (int i = 0; i < trajectoryPath.Count; i++)
        {
            HexCell pathHex = trajectoryPath[i];
            if (pathHex == null || pathHex.isInPenaltyBox == 0)
            {
                continue;
            }

            if (targetPenaltyBox == 0 || pathHex.isInPenaltyBox == targetPenaltyBox)
            {
                return i;
            }
        }

        return -1;
    }

    private IEnumerator OfferGKBoxMoveAndRefreshGKInteraction()
    {
        int firstPenaltyBoxPathIndex = GetFirstDefendingPenaltyBoxPathIndex();
        HexCell firstPenaltyBoxHex = firstPenaltyBoxPathIndex >= 0 ? trajectoryPath[firstPenaltyBoxPathIndex] : null;
        Debug.Log($"Shot has logically entered the penalty box at {firstPenaltyBoxHex?.coordinates}. GK gets the ball-in-box free move.");

        gkWasOfferedMoveForBox = true;
        // Register logical shot entry in the same memory used by physical ball
        // movement, so the later attraction to an in-box blocker cannot offer it twice.
        if (firstPenaltyBoxHex == null || !goalKeeperManager.TryStartGKMoveForPenaltyBox(
            firstPenaltyBoxHex.isInPenaltyBox, firstPenaltyBoxHex, out _)) yield break;
        yield return StartCoroutine(goalKeeperManager.HandleGKFreeMove());
        goalKeeperManager.isActivated = false;

        RefreshGKInteractionOnly();
    }

    private IEnumerator OfferFreeKickGKBoxMoveOnly()
    {
        int firstPenaltyBoxPathIndex = GetFirstDefendingPenaltyBoxPathIndex();
        HexCell firstPenaltyBoxHex = firstPenaltyBoxPathIndex >= 0 ? trajectoryPath[firstPenaltyBoxPathIndex] : null;
        Debug.Log($"Free Kick Shot has logically entered the penalty box at {firstPenaltyBoxHex?.coordinates}. GK gets the ball-in-box free move before remaining outfield blocks.");

        gkWasOfferedMoveForBox = true;
        // Register logical shot entry in the same memory used by physical ball
        // movement, so the later attraction to an in-box blocker cannot offer it twice.
        if (firstPenaltyBoxHex == null || !goalKeeperManager.TryStartGKMoveForPenaltyBox(
            firstPenaltyBoxHex.isInPenaltyBox, firstPenaltyBoxHex, out _)) yield break;
        yield return StartCoroutine(goalKeeperManager.HandleGKFreeMove());
        goalKeeperManager.isActivated = false;
    }

    private IEnumerator StartFreeKickGKPhase()
    {
        currentShotInteraction = null;
        currentDefenderBlockingHex = null;
        interceptors.Clear();

        RefreshGKInteractionOnly();

        if (TryEnterOutsideBoxGKShotDecision(afterShotRoll: true))
        {
            yield break;
        }

        if (ShouldOfferGKBoxMoveBeforeNextInteraction())
        {
            yield return StartCoroutine(OfferGKBoxMoveAndRefreshGKInteraction());
        }

        if (TryEnterOutsideBoxGKShotDecision(afterShotRoll: true))
        {
            yield break;
        }

        ShotInteraction gkInteraction = interceptors.FirstOrDefault();
        if (gkInteraction == null)
        {
            yield return StartCoroutine(ResolveShotGoal());
            yield break;
        }
        if (!gkInteraction.IsGK)
        {
            yield return StartCoroutine(OfferBlockRoll(allowGKBoxMove: false));
            yield break;
        }

        currentShotInteraction = gkInteraction;
        currentDefenderBlockingHex = gkInteraction.interactionHex;
        saveHex = gkInteraction.interactionHex;
        Debug.Log($"Free Kick Shot has reached GK {gkInteraction.defender.name}. Press [R] to roll for the save.");
        isWaitingForGKDiceRoll = true;
        BeginGroundSavePresentation(gkInteraction);
    }

    private IEnumerator StartPenaltyGKPhase()
    {
        currentShotInteraction = null;
        currentDefenderBlockingHex = null;
        interceptors.Clear();
        RefreshGKInteractionOnly();

        ShotInteraction gkInteraction = interceptors.FirstOrDefault(interaction => interaction != null && interaction.IsGK);
        if (gkInteraction == null && IsPenaltyShootoutShot())
        {
            gkInteraction = BuildPenaltyShootoutGKSaveInteraction();
            if (gkInteraction != null)
            {
                interceptors.Add(gkInteraction);
                saveHex = gkInteraction.interactionHex;
                UpdateExpectedGoalGkInteraction(gkInteraction);
            }
        }

        if (gkInteraction == null)
        {
            yield return StartCoroutine(ResolveShotGoal());
            yield break;
        }

        currentShotInteraction = gkInteraction;
        currentDefenderBlockingHex = gkInteraction.interactionHex;
        saveHex = gkInteraction.interactionHex;
        Debug.Log($"Penalty Kick has reached GK {gkInteraction.defender.name}. Press [R] to roll for the save.");
        isWaitingForGKDiceRoll = true;
        BeginGroundSavePresentation(gkInteraction);
    }

    private ShotInteraction BuildPenaltyShootoutGKSaveInteraction()
    {
        PlayerToken defendingGK = PenaltyShootoutManager.ActiveShootout != null
            ? PenaltyShootoutManager.ActiveShootout.currentDefendingGoalkeeper
            : null;
        if (defendingGK == null)
        {
            defendingGK = hexGrid.GetDefendingGK();
        }

        HexCell gkHex = defendingGK?.GetCurrentHex();
        if (defendingGK == null || gkHex == null)
        {
            Debug.LogError("Penalty shootout could not force a GK save interaction because the defending GK is missing.");
            return null;
        }

        Debug.Log($"Penalty shootout forcing GK save interaction for {defendingGK.name} at {gkHex.coordinates}.");
        return new ShotInteraction
        {
            defender = defendingGK,
            interactionHex = gkHex,
            type = ShotInteractionType.GKSave,
            pathIndex = 0,
            requiredNaturalRoll = 0,
            gkPenalty = -2
        };
    }

    private void RefreshGKInteractionOnly()
    {
        interceptors.RemoveAll(interaction => interaction != null && (interaction.IsGK || interaction.isGoalkeeperOutfieldBlock));
        pendingOutsideBoxGKSaveInteraction = null;
        expectedGoalOutfieldBlockInteractions.RemoveAll(interaction => interaction.isGoalkeeperOutfieldBlock);

        ShotInteraction updatedGKInteraction = BuildGKSaveInteraction(trajectoryPath);
        if (updatedGKInteraction != null)
        {
            interceptors.Add(updatedGKInteraction);
            saveHex = updatedGKInteraction.IsGK ? updatedGKInteraction.interactionHex : null;
            UpdateExpectedGoalGkInteraction(updatedGKInteraction.IsGK ? updatedGKInteraction : null);
            if (updatedGKInteraction.isGoalkeeperOutfieldBlock)
                expectedGoalOutfieldBlockInteractions.Add(CloneShotInteraction(updatedGKInteraction));
        }
        else
        {
            saveHex = null;
            UpdateExpectedGoalGkInteraction(null);
            Debug.Log("GK has no save interaction after the ball-in-box free move.");
        }

        interceptors = SortShotInteractions(interceptors);
    }

    private IEnumerator StartShotBlockRoll(int? rigRoll = null)
    {
        RollInputOverride? rollOverride = rigRoll.HasValue
            ? new RollInputOverride
            {
                hasOverride = true,
                roll = rigRoll.Value,
                isJackpot = false
            }
            : null;
        yield return StartCoroutine(StartShotBlockRoll(rollOverride));
    }

    private IEnumerator StartShotBlockRoll(RollInputOverride? rollOverride)
    {
        // The authenticated command ends before this coroutine resumes.
        rollOverride = MatchManager.Instance.TakeOnlineCommandRollOverride() ?? rollOverride;
        int admissionVersion=headerSavePresentationVersion;
        yield return null; // Wait for next frame
        if(!IsOnlineShotContinuationCurrent(admissionVersion) || !isActivated || !isWaitingForBlockDiceRoll)yield break;
        RecordSnapshotBallStartedIfNeeded();
        ShotInteraction currentDefenderEntry = currentShotInteraction;
        if (currentDefenderEntry != null && currentDefenderBlockingHex != null)
        {
            if (currentDefenderEntry.defender != null)
            {
                // Retrieve defender attributes
                PlayerToken defenderToken = currentDefenderEntry.defender;
                int tackling = GetEffectiveShotBlockTackling(currentDefenderEntry);
                string defenderName = defenderToken.name;

                if (currentDefenderEntry.IsGK)
                {
                    Debug.Log($"GK {defenderName} is attempting a save at {currentDefenderBlockingHex.coordinates}.");
                    Debug.Log("Shooter must roll first! Press [R] to roll for the shot.");
                    isWaitingForBlockDiceRoll = false;
                    isWaitingForShotRoll = true;  // Wait for the shooter to roll
                    yield break;  // Exit the coroutine here to wait for the shot roll
                }

                GameplayDiceRollResult blockRoll = MatchManager.Instance.ResolveGameplayDiceRoll(
                    "shot_block",
                    rollOverride,
                    actor: defenderToken,
                    relatedToken: MatchManager.Instance.LastTokenToTouchTheBallOnPurpose,
                    sourceHex: currentDefenderBlockingHex,
                    targetHex: targetHex,
                    details: new Dictionary<string, string>
                    {
                        ["defenderTackling"] = tackling.ToString(),
                        ["requiredNaturalRoll"] = currentDefenderEntry.requiredNaturalRoll.ToString()
                    });
                bool isJackpot = blockRoll.isJackpot;
                int diceRoll = blockRoll.roll;
                
                if (isJackpot) Debug.Log($"{defenderName} rolls A JACKPOT for the block at {currentDefenderBlockingHex.coordinates}!");
                else Debug.Log($"Dice roll by {defenderName} at {currentDefenderBlockingHex.coordinates}: {diceRoll}");
                MatchManager.Instance.gameData.gameLog.LogEvent(defenderToken, MatchManager.ActionType.ShotBlockAttempt);
                isWaitingForBlockDiceRoll = false;
                // Calculate interception conditions
                int requiredRoll = currentDefenderEntry.requiredNaturalRoll;
                bool successfulInterception = isJackpot || diceRoll >= requiredRoll || diceRoll + tackling >= 10;
                if (UsesGroundShotPresentation)
                {
                    int version = headerSavePresentationVersion;
                    yield return SingleRollResolutionPresentation.Resolve(this, blockRoll,
                        successfulInterception ? "BLOCKED · Loose ball follows" : "BLOCK FAILED · Shot continues",
                        continueWithScatter: successfulInterception, scatterOwner: looseBallManager,
                        continueWithNextRoll: successfulInterception);
                    if (!IsOnlineShotContinuationCurrent(version)) yield break;
                }
                if (successfulInterception)
                {
                    hexGrid.ClearHighlightedHexes();
                    Debug.Log($"Shot blocked by {defenderName}! Loose Ball from {currentDefenderBlockingHex.coordinates}!");
                    LogExpectedGoalForCurrentShot(shotOnTargetLogged ? "on target" : "blocked");
                    if (!shotOnTargetLogged)
                    {
                        MatchManager.Instance.gameData.gameLog.LogEvent(
                            MatchManager.Instance.LastTokenToTouchTheBallOnPurpose,
                            MatchManager.ActionType.ShotBlocked,
                            connectedToken: defenderToken);
                    }
                    MatchManager.Instance.gameData.gameLog.LogEvent(
                        defenderToken
                        , MatchManager.ActionType.ShotBlockMade
                        , connectedToken: MatchManager.Instance.LastTokenToTouchTheBallOnPurpose
                    );
                    MatchManager.Instance.SetHangingPass("shot"); // TODO: WHY?
                    DeferShotActionResolutionUntilExternalRestart();
                    yield return StartCoroutine(looseBallManager.ResolveLooseBall(defenderToken, LooseBallSourceType.GroundDeflection,
                        allowGKBoxMove: ball.GetCurrentHex()?.isInPenaltyBox == 0,
                        presentationContext: LooseBallPresentationContext.ShotResolution));
                    if(!IsOnlineShotContinuationCurrent(admissionVersion))yield break;
                    ResetShotProcess();
                }
                else
                {
                    Debug.Log($"{defenderName} at {currentDefenderBlockingHex.coordinates} failed to block.");
                    // Remove this defender and move to the next
                    interceptors.Remove(currentDefenderEntry);
                    alreadyInterceptedDefs.Add(currentDefenderEntry.defender);
                    currentShotInteraction = null;
                    currentDefenderBlockingHex = null;

                    if (currentDefenderEntry.isGoalkeeperOutfieldBlock)
                    {
                        if (interceptors.Count > 0 || totalShotPower == 0)
                        {
                            StartCoroutine(OfferBlockRoll(allowGKBoxMove: false));
                        }
                        else if (shooterRoll == 1)
                        {
                            yield return StartCoroutine(ResolveShotOffTarget());
                        }
                        else
                        {
                            yield return StartCoroutine(ResolveShotGoal());
                        }
                    }
                    else if (IsFreeKickShot() && interceptors.Count == 0)
                    {
                        if (shooterRoll == 1)
                        {
                            yield return StartCoroutine(ResolveShotOffTarget());
                        }
                        else
                        {
                            yield return StartCoroutine(StartFreeKickGKPhase());
                        }
                    }
                    else if (interceptors.Count > 0 || totalShotPower == 0)
                    {
                        // There may be more defenders, a GK box-entry checkpoint, or the final shooter roll.
                        StartCoroutine(OfferBlockRoll());
                    }
                    else
                    {
                        if (shooterRoll == 1)
                        {
                            yield return StartCoroutine(ResolveShotOffTarget());
                        }
                        else
                        {
                            Debug.Log($"{shooter.name} Shot roll: {shooterRoll}, that's a GOAL!!");
                            RecordSnapshotBallStartedIfNeeded();
                            LogExpectedGoalForCurrentShot("goal");
                            LogGoalScoredForCurrentShot(MatchManager.Instance.LastTokenToTouchTheBallOnPurpose);
                            DeferShotActionResolutionUntilExternalRestart();
                            yield return StartCoroutine(groundBallManager.HandleGroundBallMovement(targetHex, GetShotMovementRoll(), allowGKBoxMove: false));
                            EndMovementPhaseForShotResolutionIfNeeded(clearStunnedTokens: true);
                            goalFlowManager.StartGoalFlow(shooter);
                            ResetShotProcess();
                        }
                    }
                }
            }
        }
        yield return null;
    }

    public IEnumerator StartShotRoll(int? rigRoll = null)
    {
        RollInputOverride? rollOverride = rigRoll.HasValue
            ? new RollInputOverride
            {
                hasOverride = true,
                roll = rigRoll.Value,
                isJackpot = false
            }
            : null;
        yield return StartCoroutine(StartShotRoll(rollOverride));
    }

    public IEnumerator StartShotRoll(RollInputOverride? rollOverride)
    {
        Debug.Log("Hello from the StartShotRoll");
        
        HexCell originHex = GetShotOriginHex();
        GameplayDiceRollResult shotRoll = MatchManager.Instance.ResolveGameplayDiceRoll(
            "shot_roll",
            rollOverride,
            actor: shooter,
            sourceHex: originHex,
            targetHex: targetHex,
            details: new Dictionary<string, string>
            {
                ["shotType"] = shotType,
                ["shooterShooting"] = shooter != null ? shooter.shooting.ToString() : string.Empty
            });
        bool isJackpot = shotRoll.isJackpot;
        shooterRollWasJackpot = isJackpot;
        shooterRoll = shotRoll.roll;
        // shooterRoll = 2;
        isWaitingForShotRoll = false;
        int shootingPenalty = CalculateShootingPenalty(originHex);
        boxPenalty = originHex != null && originHex.isInPenaltyBox == 0 ? ", -1 outside the Penalty Box" : "";
        snapPenalty = shotType == "snapshot" ? ", -1 for taking a Snapshot" : "";
        difficultPenalty = originHex != null && originHex.isDifficultShotPosition ? ", -1 difficult shooting position" : "";
        shootingPenaltyInfo = BuildShootingPenaltyInfo(originHex, shootingPenalty);
        totalShotPower = shooterRoll == 1 && !isJackpot ? 0 : GameplayScore.Total(shooter.shooting, shooterRoll, -shootingPenalty, isJackpot);
        if (UsesGroundShotPresentation)
        {
            int version = headerSavePresentationVersion;
            yield return SingleRollResolutionPresentation.Resolve(this, shotRoll,
                (shooterRoll == 1 ? string.Empty : $"Shot power: {FormatHeaderPower(totalShotPower)} · ") + (IsFreeKickShot()
                    ? FreeKickShotGuidance(shooterRoll, totalShotPower)
                    : shooterRoll == 1 ? "OFF TARGET" : "ON TARGET"),
                resolvedTotal: shooterRoll == 1 ? (int?)null : totalShotPower,
                continueWhileResultVisible: IsPenaltyShootoutShot() && shooterRoll == 1,
                continueWithNextRoll: !IsFreeKickShot() && shooterRoll != 1
                    && (IsPenaltyShot() || interceptors.Count > 0 && interceptors[0].IsGK)
                    && DuelResolutionPanelController.Instance != null
                    && DuelResolutionPanelController.Instance.IsShotComparisonFor(this));
            if (!IsOnlineShotContinuationCurrent(version)) yield break;
        }

        if (IsFreeKickShot())
        {
            yield return StartCoroutine(ContinueFreeKickShotAfterShooterRoll());
            yield break;
        }

        if (IsPenaltyShot())
        {
            yield return StartCoroutine(ContinuePenaltyShotAfterShooterRoll());
            yield break;
        }

        if (shooterRoll == 1)
        {
            yield return StartCoroutine(ResolveShotOffTarget());
            yield break;
        }

        if (interceptors.Count > 0 && interceptors[0].IsGK) // Check if the GK is next
        {
            Debug.Log($"Goalkeeper {interceptors[0].defender.name} now attempts a save. Press [R] to roll");
            isWaitingForGKDiceRoll = true;
            BeginGroundSavePresentation(interceptors[0]);
        }
        else // There's NO GOALKEEPER or more defenders! Shooter is attempting to put it on target. 
            {
                Debug.Log($"{shooter.name} Shot roll: {shooterRoll} + Shooting: {shooter.shooting}{shootingPenaltyInfo}= {totalShotPower}");
                Debug.Log($"Get IN!! {shooter.name}, buries it to the top corner! Goal!!!");
                RecordSnapshotBallStartedIfNeeded();
                LogExpectedGoalForCurrentShot("goal");
                LogGoalScoredForCurrentShot(MatchManager.Instance.LastTokenToTouchTheBallOnPurpose);
            DeferShotActionResolutionUntilExternalRestart();
            EndMovementPhaseForShotResolutionIfNeeded(clearStunnedTokens: true);
            RecordSnapshotBallStartedIfNeeded();
            yield return StartCoroutine(groundBallManager.HandleGroundBallMovement(targetHex, GetShotMovementRoll(), allowGKBoxMove: false));
            goalFlowManager.StartGoalFlow(shooter);
            ResetShotProcess();
        } 
    }

    private IEnumerator ContinueFreeKickShotAfterShooterRoll()
    {
        Debug.Log($"{shooter.name} Free Kick Shot roll: {shooterRoll} + Shooting: {shooter.shooting}{shootingPenaltyInfo} = {totalShotPower}");

        if (shooterRoll == 1)
        {
            Debug.Log("Free Kick Shot roll is a natural 1. Outfield blocks may still happen; if none succeeds, the shot is off target.");
            interceptors = GatherOutfieldBlockInteractions(trajectoryPath);
            CaptureExpectedGoalInteractions(interceptors);
            if (interceptors.Count > 0)
            {
                yield return StartCoroutine(OfferBlockRoll());
            }
            else
            {
                yield return StartCoroutine(ResolveShotOffTarget());
            }
            yield break;
        }

        if (totalShotPower >= 9)
        {
            Debug.Log("Free Kick Shot has the perfect height. Outfield defender blocks are skipped.");
            interceptors.Clear();
            CaptureExpectedGoalInteractions(interceptors);
            yield return StartCoroutine(StartFreeKickGKPhase());
            yield break;
        }

        interceptors = GatherOutfieldBlockInteractions(trajectoryPath);
        CaptureExpectedGoalInteractions(interceptors);
        if (interceptors.Count > 0)
        {
            yield return StartCoroutine(OfferBlockRoll());
        }
        else
        {
            yield return StartCoroutine(StartFreeKickGKPhase());
        }
    }

    private IEnumerator ContinuePenaltyShotAfterShooterRoll()
    {
        Debug.Log($"{shooter.name} Penalty Kick roll: {shooterRoll} + Shooting: {shooter.shooting}{shootingPenaltyInfo} = {totalShotPower}");

        if (shooterRoll == 1)
        {
            yield return StartCoroutine(ResolveShotOffTarget());
            yield break;
        }

        yield return StartCoroutine(StartPenaltyGKPhase());
    }

    private int CalculateShootingPenalty(HexCell shooterHex)
    {
        return CalculateShootingPenalty(shooterHex, shotType);
    }

    private int CalculateShootingPenalty(HexCell shooterHex, string evaluatedShotType)
    {
        int penalty = 0;
        if (string.Equals(evaluatedShotType, PenaltyShotType, System.StringComparison.Ordinal))
        {
            return penalty;
        }

        if (string.Equals(evaluatedShotType, FreeKickShotType, System.StringComparison.Ordinal))
        {
            if (shooterHex != null && shooterHex.isInPenaltyBox == 0) penalty++;
            return penalty;
        }

        if (evaluatedShotType == "snapshot") penalty++;
        if (shooterHex != null && shooterHex.isInPenaltyBox == 0) penalty++;
        if (shooterHex != null && shooterHex.isDifficultShotPosition) penalty++;

        return Mathf.Min(penalty, 2);
    }

    private string BuildShootingPenaltyInfo(HexCell shooterHex, int appliedPenalty)
    {
        if (appliedPenalty <= 0)
        {
            return "";
        }

        if (IsPenaltyShot())
        {
            return "";
        }

        if (IsFreeKickShot())
        {
            return $", shooting penalties: -{appliedPenalty} (outside box)";
        }

        List<string> reasons = new();
        if (shotType == "snapshot") reasons.Add("Snapshot");
        if (shooterHex != null && shooterHex.isInPenaltyBox == 0) reasons.Add("outside box");
        if (shooterHex != null && shooterHex.isDifficultShotPosition) reasons.Add("difficult position");

        string capInfo = reasons.Count > appliedPenalty ? "; capped at -2" : "";
        return $", shooting penalties: -{appliedPenalty} ({string.Join(", ", reasons)}{capInfo})";
    }

    private List<string> GetShootingPenaltyReasons(HexCell shooterHex)
    {
        List<string> reasons = new();
        if (IsPenaltyShot())
        {
            return reasons;
        }

        if (IsFreeKickShot())
        {
            if (shooterHex != null && shooterHex.isInPenaltyBox == 0) reasons.Add("outside the box");
            return reasons;
        }

        if (shotType == "snapshot") reasons.Add("snapshot");
        if (shooterHex != null && shooterHex.isInPenaltyBox == 0) reasons.Add("outside the box");
        if (shooterHex != null && shooterHex.isDifficultShotPosition) reasons.Add("difficult shot position");
        return reasons;
    }

    private string BuildShootingModifierInstruction(HexCell shooterHex)
    {
        int appliedPenalty = CalculateShootingPenalty(shooterHex);
        if (appliedPenalty <= 0)
        {
            return "";
        }

        List<string> reasons = GetShootingPenaltyReasons(shooterHex);
        string reasonInfo = string.Join(" ", reasons.Select(reason => $"-1 for {reason}"));
        string capInfo = reasons.Count > appliedPenalty ? "; capped at -2" : "";
        return $" ({reasonInfo}{capInfo})";
    }

    private string GetTokenInstructionName(PlayerToken token)
    {
        if (token == null)
        {
            return "Unknown";
        }

        string displayName = !string.IsNullOrWhiteSpace(token.playerName) ? token.playerName : token.name;
        return token.jerseyNumber > 0 ? $"{token.jerseyNumber}.{displayName}" : displayName;
    }

    private int GetShotMovementRoll()
    {
        return shooterRollWasJackpot ? 8 : shooterRoll;
    }

    private string BuildShooterInstructionInfo(bool includeRoll)
    {
        if (shooter == null)
        {
            return "Unknown shooter";
        }

        HexCell originHex = GetShotOriginHex();
        string shootingInfo = $"Shooting: {shooter.shooting}{BuildShootingModifierInstruction(originHex)}";
        if (!includeRoll || shooterRoll <= 0)
        {
            return $"{GetTokenInstructionName(shooter)} ({shootingInfo})";
        }

        string rollInfo = shooterRollWasJackpot ? "Jackpot" : shooterRoll.ToString();
        return $"{GetTokenInstructionName(shooter)} ({shootingInfo} + Roll: {rollInfo} = {totalShotPower})";
    }

    private static string GetShotBlockAttributeLabel(ShotInteraction interaction)
        => interaction.isGoalkeeperOutfieldBlock
            && GoalKeeperManager.IsOwnPenaltyHex(interaction.defender, interaction.defender.GetCurrentHex())
            ? "Saving" : "Tackling";

    private int GetOutfieldBlockRequiredRoll(ShotInteraction interaction)
    {
        if (interaction == null || interaction.defender == null)
        {
            return 6;
        }

        int tacklingRollNeeded = 10 - GetEffectiveShotBlockTackling(interaction);
        return Mathf.Max(1, Math.Min(tacklingRollNeeded, interaction.requiredNaturalRoll));
    }

    private int GetEffectiveShotBlockTackling(ShotInteraction interaction)
    {
        if (interaction == null)
        {
            return 0;
        }

        return interaction.effectiveTackling ?? interaction.defender?.tackling ?? 0;
    }

    private string GetShotBlockTypeLabel(ShotInteraction interaction)
    {
        int naturalRoll = interaction?.blockTypeNaturalRoll ?? interaction?.requiredNaturalRoll ?? 6;
        return naturalRoll == 5 ? "on-path" : "ZOI";
    }

    private int GetGKSavingRequiredRoll(PlayerToken gkToken, int savingPenalty, int attackPower)
    {
        if (gkToken == null)
        {
            return 7;
        }

        return attackPower + 1 - GameplayScore.EffectiveAttribute(gkToken.saving, savingPenalty);
    }

    private int GetGKTieRoll(PlayerToken gkToken, int savingPenalty, int attackPower)
    {
        if (gkToken == null)
        {
            return 7;
        }

        return attackPower - GameplayScore.EffectiveAttribute(gkToken.saving, savingPenalty);
    }

    private string BuildNeededRollInstruction(int neededRoll, string outcome)
    {
        if (neededRoll <= 6)
        {
            return $"A roll of {Mathf.Max(1, neededRoll)}+ is needed{outcome}";
        }

        return $"A Jackpot is needed{outcome}";
    }

    private string BuildGKTieInstruction(PlayerToken gkToken, int savingPenalty, int attackPower)
    {
        int tieRoll = GetGKTieRoll(gkToken, savingPenalty, attackPower);
        return tieRoll >= 1 && tieRoll <= 6 ? $" ({tieRoll} ties)" : "";
    }

    private string BuildBlockRollInstruction()
    {
        ShotInteraction interaction = currentShotInteraction;
        if (interaction == null || interaction.IsGK || interaction.defender == null)
        {
            return "Press [R] to roll for the block";
        }

        int neededRoll = GetOutfieldBlockRequiredRoll(interaction);
        int tackling = GetEffectiveShotBlockTackling(interaction);
        return $"Press [R] to roll for a block with {GetTokenInstructionName(interaction.defender)} ({GetShotBlockAttributeLabel(interaction)}: {tackling}). {BuildNeededRollInstruction(neededRoll, "")}";
    }

    private string BuildShotRollInstruction()
    {
        return $"Press [R] to roll for the {GetActiveShotInstructionLabel()} with {BuildShooterInstructionInfo(false)}";
    }

    private string BuildSavingAttributeInstruction(PlayerToken gkToken, int savingPenalty)
    {
        if (gkToken == null)
        {
            return "Saving: ?";
        }

        return savingPenalty == 0
            ? $"Saving: {gkToken.saving}"
            : $"Saving: {gkToken.saving}, save penalty: {savingPenalty}";
    }

    private string BuildGKSaveRollInstruction()
    {
        ShotInteraction gkInteraction = currentShotInteraction != null && currentShotInteraction.IsGK
            ? currentShotInteraction
            : interceptors.FirstOrDefault(interaction => interaction != null && interaction.IsGK);
        PlayerToken gkToken = gkInteraction?.defender ?? hexGrid.GetDefendingGK();
        int savingPenalty = gkInteraction?.gkPenalty ?? 0;
        int neededRoll = GetGKSavingRequiredRoll(gkToken, savingPenalty, totalShotPower);
        string tieInfo = BuildGKTieInstruction(gkToken, savingPenalty, totalShotPower);
        return $"Press [R] to roll for a save with {GetTokenInstructionName(gkToken)} ({BuildSavingAttributeInstruction(gkToken, savingPenalty)}). {BuildShooterInstructionInfo(true)}. {BuildNeededRollInstruction(neededRoll, " to save")}{tieInfo}";
    }

    private string BuildHeaderGKSaveRollInstruction()
    {
        PlayerToken defendingGK = hexGrid.GetDefendingGK();
        int neededRoll = GetGKSavingRequiredRoll(defendingGK, headerGkPenalty, headerAttackerTotalScore);
        string tieInfo = BuildGKTieInstruction(defendingGK, headerGkPenalty, headerAttackerTotalScore);
        string headerInfo = headerAttacker != null
            ? $"{GetTokenInstructionName(headerAttacker)} header power: {headerAttackerTotalScore}"
            : $"Header power: {headerAttackerTotalScore}";
        return $"Press [R] to roll for a save with {GetTokenInstructionName(defendingGK)} ({BuildSavingAttributeInstruction(defendingGK, headerGkPenalty)}). {headerInfo}. {BuildNeededRollInstruction(neededRoll, " to save")}{tieInfo}";
    }

    private IEnumerator ResolveShotGoal()
    {
        Debug.Log($"{shooter.name} Shot roll: {shooterRoll} + Shooting: {shooter.shooting}{shootingPenaltyInfo} = {totalShotPower}");
        Debug.Log($"Get IN!! {shooter.name}, buries it to the top corner! Goal!!!");
        if (IsPenaltyShot() && PenaltyShootoutManager.ActiveShootout != null)
        {
            yield return StartCoroutine(groundBallManager.HandleGroundBallMovement(targetHex, GetShotMovementRoll(), allowGKBoxMove: false));
            PenaltyShootoutManager.ActiveShootout.OnPenaltyShotResolved(true);
            ResetShotProcess();
            yield break;
        }

        RecordSnapshotBallStartedIfNeeded();
        LogExpectedGoalForCurrentShot("goal");
        LogGoalScoredForCurrentShot(MatchManager.Instance.LastTokenToTouchTheBallOnPurpose);
        DeferShotActionResolutionUntilExternalRestart();
        yield return StartCoroutine(groundBallManager.HandleGroundBallMovement(targetHex, GetShotMovementRoll(), allowGKBoxMove: false));
        EndMovementPhaseForShotResolutionIfNeeded(clearStunnedTokens: true);
        goalFlowManager.StartGoalFlow(shooter);
        ResetShotProcess();
    }

    private void LogShotOnTarget(PlayerToken attacker)
    {
        if (shotOnTargetLogged) return;

        MatchManager.Instance.gameData.gameLog.LogEvent(attacker, MatchManager.ActionType.ShotOnTarget);
        shotOnTargetLogged = true;
    }

    private void LogGoalScoredForCurrentShot(PlayerToken scorer)
    {
        if (scorer == null)
        {
            Debug.LogError("Cannot log shot goal because scorer is null.");
            return;
        }

        if (IsPenaltyShot())
        {
            MatchManager.Instance.MarkNextGoalAsPenalty();
        }

        LogShotOnTarget(scorer);
        MatchManager.Instance.gameData.gameLog.LogEvent(scorer, MatchManager.ActionType.GoalScored);
    }

    private IEnumerator ResolveShotOffTarget()
    {
        int presentationVersion=headerSavePresentationVersion;
        bool online=MatchManager.Instance?.IsOnlineAuthorityControlled==true;
        if (IsPenaltyShootoutShot())
        {
            Debug.Log($"{shooter.name} rolled a {shooterRoll}, this means the penalty shootout kick is OFF target.");
            yield return StartCoroutine(ResolvePenaltyShootoutOffTargetAnimation());
            PenaltyShootoutManager.ActiveShootout.OnPenaltyShotResolved(false);
            ResetShotProcess();
            yield break;
        }

        Debug.Log($"{shooter.name} rolled a {shooterRoll}, this means the Shot is OFF target! GoalKick awarded.");
        LogExpectedGoalForCurrentShot("off target");
        MatchManager.Instance.gameData.gameLog.LogEvent(
            MatchManager.Instance.LastTokenToTouchTheBallOnPurpose
            , MatchManager.ActionType.ShotOffTarget
        );
        RecordSnapshotBallStartedIfNeeded();
        DeferShotActionResolutionUntilExternalRestart();
        yield return StartCoroutine(ShootOffTargetRandomizer());
        if(online && !IsOnlineShotContinuationCurrent(presentationVersion))yield break;
        EndMovementPhaseForShotResolutionIfNeeded(clearStunnedTokens: true);
        ResetShotProcess();
    }

    private IEnumerator ResolveGKSavingAttempt(ShotInteraction gkEntry, int? rigRoll = null)
    {
        RollInputOverride? rollOverride = rigRoll.HasValue
            ? new RollInputOverride
            {
                hasOverride = true,
                roll = rigRoll.Value,
                isJackpot = false
            }
            : null;
        yield return StartCoroutine(ResolveGKSavingAttempt(gkEntry, rollOverride));
    }

    private IEnumerator ResolveGKSavingAttempt(ShotInteraction gkEntry, RollInputOverride? rollOverride)
    {
        isWaitingForGKDiceRoll = false;
        // Resolve the presentation in this frame: yielding with the waiting flag cleared
        // would make the single-roll panel dismiss itself before displaying the result.
        if (gkEntry == null || !gkEntry.IsGK)
        {
            Debug.LogError("ResolveGKSavingAttempt called without a GK shot interaction.");
            yield break;
        }

        PlayerToken gkToken = gkEntry.defender;
        saveHex = gkEntry.interactionHex;
        if (shooterRoll == 1)
        {
            yield return StartCoroutine(ResolveShotOffTarget());
            yield break;
        }

        int gkPenalty = gkEntry.gkPenalty ?? 0;
        GameplayDiceRollResult saveRoll = MatchManager.Instance.ResolveGameplayDiceRoll(
            "shot_gk_save",
            rollOverride,
            actor: gkToken,
            relatedToken: shooter,
            sourceHex: gkToken != null ? gkToken.GetCurrentHex() : null,
            targetHex: saveHex,
            details: new Dictionary<string, string>
            {
                ["gkPenalty"] = gkPenalty.ToString(),
                ["totalShotPower"] = totalShotPower.ToString(),
                ["outsideHands"] = gkEntry.isOutsideBoxGoalkeeperHandSave.ToString()
            });
        bool isJackpot = saveRoll.isJackpot;
        int gkRoll = saveRoll.roll;
        int totalSavingPower = GameplayScore.Total(gkToken.saving, gkRoll, gkPenalty, isJackpot);
        if (UsesGroundShotPresentation)
        {
            int version = headerSavePresentationVersion;
            string result = gkEntry.isOutsideBoxGoalkeeperHandSave && totalSavingPower >= totalShotPower
                ? "HANDBALL · Red card and free kick"
                : totalSavingPower == totalShotPower ? IsPenaltyShootoutShot()
                    ? "TIED SAVE · Shootout deflection follows" : "TIED SAVE · Loose ball follows"
                : totalSavingPower > totalShotPower ? IsPenaltyShootoutShot()
                    ? "SAVED · Penalty missed" : "SAVED · Handling follows" : "SAVE FAILED · Shot continues";
            yield return SingleRollResolutionPresentation.Resolve(this, saveRoll,
                $"Saving total: {FormatHeaderPower(totalSavingPower)} · {result}",
                continueWithScatter: totalSavingPower == totalShotPower && !gkEntry.isOutsideBoxGoalkeeperHandSave,
                scatterOwner: looseBallManager, resolvedTotal: totalSavingPower,
                continueWhileResultVisible: IsPenaltyShootoutShot() && totalSavingPower != totalShotPower);
            if (!IsOnlineShotContinuationCurrent(version)) yield break;
        }
        // int totalSavingPower = gkRoll + gkToken.saving + gkPenalty;
        // int totalSavingPower = 6;
        if (isJackpot) Debug.Log($"GK {gkToken.name} rolls A JACKPOT!!!");
        else Debug.Log($"GK {gkToken.name} rolls {gkRoll} + Saving: {gkToken.saving} + Penalty: {gkPenalty} = {totalSavingPower}");
        if (!IsPenaltyShootoutShot())
        {
            LogShotOnTarget(shooter);
            MatchManager.Instance.gameData.gameLog.LogEvent(
                gkToken
                , MatchManager.ActionType.SaveAttempt
            );
        }

        hexGrid.ClearHighlightedHexes();
        alreadyInterceptedDefs.Add(gkToken);

        if (gkEntry.isOutsideBoxGoalkeeperHandSave && totalSavingPower >= totalShotPower && !IsPenaltyShootoutShot())
        {
            yield return StartCoroutine(ResolveOutsideBoxGKShotHandball(gkToken, saveHex));
            yield break;
        }

        if (totalSavingPower == totalShotPower)
        {
            if (IsPenaltyShootoutShot())
            {
                yield return StartCoroutine(ResolvePenaltyShootoutTiedSave(gkToken));
                ResetShotProcess();
                yield break;
            }

            yield return null;
            Debug.Log($"{gkToken.name} ties the attacker's roll!! Loose Ball situation initiated.");
            LogExpectedGoalForCurrentShot("on target");
            MatchManager.Instance.SetHangingPass("shot");
            yield return StartCoroutine(MoveBallAndGoalkeeperToSaveHex(gkToken));
            if (IsPenaltyShot())
            {
                looseBallManager.MarkNextLooseBallGoalAsPenalty();
            }
            DeferShotActionResolutionUntilExternalRestart();
            yield return StartCoroutine(looseBallManager.ResolveLooseBall(gkToken, LooseBallSourceType.GroundDeflection, allowGKBoxMove: false, presentationContext: LooseBallPresentationContext.ShotResolution, isTiedGoalkeeperSave: true));
            ResetShotProcess();
        }
        else if (totalSavingPower > totalShotPower)
        {
            if (IsPenaltyShootoutShot())
            {
                yield return StartCoroutine(ResolvePenaltyShootoutSavedMiss(gkToken));
                ResetShotProcess();
                yield break;
            }

            LogExpectedGoalForCurrentShot("on target");
            yield return StartCoroutine(MoveBallAndGoalkeeperToSaveHex(gkToken));
            // yield return null;
            Debug.Log($"{gkToken.name} saves the shot! Will they hold the ball? {gkToken} needs to roll lower than {gkToken.handling} to hold the ball. Press [R] to roll for Handling Test!");
            isWaitingforHandlingTest = true;
            if (UsesGroundShotPresentation) BeginHeaderHandlingPresentation(gkToken);
            yield break;
        }
        else if (totalSavingPower < totalShotPower)
        {
            interceptors.Remove(gkEntry);
            currentShotInteraction = null;
            currentDefenderBlockingHex = null;
            if (interceptors.Count > 0)
            {
                // There are more defenders to block, Run through them
                StartCoroutine(OfferBlockRoll(allowGKBoxMove: !gkEntry.isOutsideBoxGoalkeeperHandSave));
            }
            else
            {
                Debug.Log($"{shooter.name} Shot roll: {shooterRoll} + Shooting: {shooter.shooting}{shootingPenaltyInfo} = {totalShotPower}");
                Debug.Log($"Get IN!! {shooter.name}, buries it to the top corner! Goal!!!");
                if (IsPenaltyShot() && PenaltyShootoutManager.ActiveShootout != null)
                {
                    yield return StartCoroutine(MovePenaltyGoalBallAndGoalkeeper(gkToken, gkRoll));
                    PenaltyShootoutManager.ActiveShootout.OnPenaltyShotResolved(true);
                    ResetShotProcess();
                    yield break;
                }

                RecordSnapshotBallStartedIfNeeded();
                LogExpectedGoalForCurrentShot("goal");
                LogGoalScoredForCurrentShot(MatchManager.Instance.LastTokenToTouchTheBallOnPurpose);
                DeferShotActionResolutionUntilExternalRestart();
                if (IsPenaltyShot())
                {
                    yield return StartCoroutine(MovePenaltyGoalBallAndGoalkeeper(gkToken, gkRoll));
                }
                else
                {
                    RecordSnapshotBallStartedIfNeeded();
                    yield return StartCoroutine(groundBallManager.HandleGroundBallMovement(targetHex, GetShotMovementRoll(), allowGKBoxMove: false));
                }
                EndMovementPhaseForShotResolutionIfNeeded(clearStunnedTokens: true);
                goalFlowManager.StartGoalFlow(shooter);
                ResetShotProcess();
            }
        }
        yield return null;
    }

    private IEnumerator ResolveOutsideBoxGKShotHandball(PlayerToken goalkeeper, HexCell foulHex)
    {
        if (goalkeeper == null || foulHex == null)
        {
            Debug.LogError("Cannot resolve outside-box GK shot handball because the goalkeeper or foul hex is missing.");
            yield break;
        }

        Debug.Log($"{goalkeeper.name} deliberately handles the shot outside their own penalty box at {foulHex.coordinates}. Forced free kick and straight red card.");
        LogExpectedGoalForCurrentShot("illegal handball");
        if (MatchManager.Instance?.gameData?.gameLog != null && !goalkeeper.isSentOff)
        {
            MatchManager.Instance.gameData.gameLog.LogEvent(
                goalkeeper,
                MatchManager.ActionType.RedCardShown,
                connectedToken: shooter);
        }

        if (!goalkeeper.isSentOff)
        {
            HexCell preSentOffHex = goalkeeper.GetCurrentHex();
            MatchManager.Instance?.HandleSentOff(goalkeeper, preSentOffHex);
        }
        else
        {
            MatchManager.Instance?.HandleSentOff(goalkeeper);
        }
        ball?.PlaceAtCell(foulHex);
        ResetShotProcess();
        yield return StartCoroutine(StartForcedFreeKickAfterShotHandball(foulHex));
    }

    private IEnumerator StartForcedFreeKickAfterShotHandball(HexCell restartSpot)
    {
        MatchManager.Instance?.PauseMatchClockForSetPiecePrep();

        if (movementPhaseManager != null && movementPhaseManager.isActivated)
        {
            movementPhaseManager.EndMovementPhaseForStopPlay(triggerF3: true);
        }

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
            Debug.Log("Waiting for Final Third movement to finish before starting the outside-box GK handball Free Kick.");
            while (finalThirdManager.isActivated)
            {
                yield return null;
            }
        }

        FreeKickManager restartManager = MatchManager.Instance?.freeKickManager ?? FindAnyObjectByType<FreeKickManager>();
        restartManager?.StartFreeKickPreparation(restartSpot: restartSpot);
    }

    private IEnumerator ResolvePenaltyShootoutTiedSave(PlayerToken gkToken)
    {
        yield return StartCoroutine(MoveBallAndGoalkeeperToSaveHex(gkToken));

        int directionIndex = 0;
        if (looseBallManager != null)
        {
            looseBallManager.isActivated = true;
            looseBallManager.causingDeflection = gkToken;
            looseBallManager.directionRoll = 240885;
            looseBallManager.isWaitingForDirectionRoll = true;
            SingleRollResolutionPresentation.LooseBall(looseBallManager,
                () => looseBallManager.isWaitingForDirectionRoll, gkToken, true, showCompass: false);
            Debug.Log($"Penalty shootout save tie. Loose ball starts from {saveHex?.coordinates}. Press [R] for direction.");
            while (looseBallManager.isWaitingForDirectionRoll)
            {
                yield return null;
            }

            directionIndex = looseBallManager.directionRoll;
            looseBallManager.isActivated = false;
        }
        else
        {
            directionIndex = UnityEngine.Random.Range(0, 6);
        }

        HexCell oneHexTarget = CalculateDirectionalShotSpillTarget(saveHex, directionIndex, 1);
        bool behindIntoGoal = oneHexTarget != null && oneHexTarget.isInGoal == GetAttackingGoalSide();
        DuelResolutionPanelController.Instance?.CompleteShootoutDeflection(
            looseBallManager, this, behindIntoGoal ? 1 : 2, behindIntoGoal);
        Debug.Log($"Penalty shootout save tie direction {FormatShotSpillDirection(directionIndex)} from {saveHex?.coordinates}; forced distance {(behindIntoGoal ? 1 : 2)}.");

        if (behindIntoGoal)
        {
            yield return StartCoroutine(MoveShootoutSpillBall(oneHexTarget, 1));
            PenaltyShootoutManager.ActiveShootout.OnPenaltyShotResolved(true);
            yield break;
        }

        HexCell spillTarget = CalculateDirectionalShotSpillTarget(saveHex, directionIndex, 2);
        yield return StartCoroutine(MoveShootoutSpillBall(spillTarget, 2));
        PenaltyShootoutManager.ActiveShootout.OnPenaltyShotResolved(false);
    }

    private IEnumerator ResolvePenaltyShootoutSavedMiss(PlayerToken gkToken)
    {
        yield return StartCoroutine(MoveBallAndGoalkeeperToSaveHex(gkToken));

        int directionIndex = UnityEngine.Random.Range(0, 6);
        bool spillDirection = IsGoalkeeperSpillDirection(gkToken, directionIndex);
        Debug.Log($"Penalty shootout save. Random direction {FormatShotSpillDirection(directionIndex)} from {saveHex?.coordinates}; {(spillDirection ? "spilling two hexes" : "breaking behind for a dead ball")}.");

        if (spillDirection)
        {
            HexCell spillTarget = CalculateDirectionalShotSpillTarget(saveHex, directionIndex, 2);
            yield return StartCoroutine(MoveShootoutSpillBall(spillTarget, 2));
        }
        else
        {
            HexCell deadBallTarget = ResolveShootoutCornerBreakTarget(directionIndex);
            yield return StartCoroutine(MoveShootoutDeadBallBehind(deadBallTarget));
        }

        PenaltyShootoutManager.ActiveShootout.OnPenaltyShotResolved(false);
    }

    private HexCell CalculateDirectionalShotSpillTarget(HexCell startHex, int directionIndex, int distance)
    {
        if (startHex == null || directionIndex < 0 || directionIndex > 5 || distance < 0)
        {
            return startHex;
        }

        HexCell currentHex = startHex;
        Vector3Int currentPosition = startHex.coordinates;
        for (int i = 0; i < distance; i++)
        {
            Vector2Int[] directionVectors = currentHex.GetDirectionVectors();
            Vector2Int direction2D = directionVectors[directionIndex];
            currentPosition = new Vector3Int(currentPosition.x + direction2D.x, 0, currentPosition.z + direction2D.y);
            HexCell nextHex = hexGrid.GetHexCellAt(currentPosition);
            if (nextHex == null)
            {
                return currentHex;
            }

            currentHex = nextHex;
        }

        return currentHex;
    }

    private IEnumerator MoveShootoutSpillBall(HexCell target, int distance)
    {
        if (target == null)
        {
            yield break;
        }

        yield return StartCoroutine(groundBallManager.HandleGroundBallMovement(target, allowGKBoxMove: false));
    }

    private IEnumerator MoveShootoutDeadBallBehind(HexCell target)
    {
        if (target == null)
        {
            yield break;
        }

        if (longBallManager != null)
        {
            yield return StartCoroutine(longBallManager.HandleLongBallMovement(target, true));
            yield break;
        }

        yield return StartCoroutine(groundBallManager.HandleGroundBallMovement(target, 2, allowGKBoxMove: false));
    }

    private bool IsGoalkeeperSpillDirection(PlayerToken gkToken, int directionIndex)
    {
        int penaltyBoxSide = gkToken != null && gkToken.currentHex != null
            ? gkToken.currentHex.isInPenaltyBox
            : saveHex != null ? saveHex.isInPenaltyBox : 0;

        if (penaltyBoxSide == 1)
        {
            return directionIndex == 1 || directionIndex == 2;
        }

        if (penaltyBoxSide == -1)
        {
            return directionIndex == 4 || directionIndex == 5;
        }

        return false;
    }

    private HexCell ResolveShootoutCornerBreakTarget(int directionIndex)
    {
        int goalSide = GetAttackingGoalSide();
        int z = directionIndex == 2 || directionIndex == 3 || directionIndex == 4 ? 6 : -6;
        return hexGrid.GetHexCellAt(new Vector3Int(22 * goalSide, 0, z));
    }

    private string FormatShotSpillDirection(int directionIndex)
    {
        return directionIndex switch
        {
            0 => "S",
            1 => "SW",
            2 => "NW",
            3 => "N",
            4 => "NE",
            5 => "SE",
            _ => "?"
        };
    }

    public IEnumerator ResolveHandlingTest(int? rigRoll = null)
    {
        RollInputOverride? rollOverride = rigRoll.HasValue
            ? new RollInputOverride
            {
                hasOverride = true,
                roll = rigRoll.Value,
                isJackpot = false
            }
            : null;
        yield return StartCoroutine(ResolveHandlingTest(rollOverride));
    }

    public IEnumerator ResolveHandlingTest(RollInputOverride? rollOverride)
    {
        bool presentHeaderHandling = isHeaderAtGoal || UsesGroundShotPresentation;
        if (presentHeaderHandling && !isWaitingforHandlingTest) yield break;
        int presentationVersion = headerSavePresentationVersion;
        PlayerToken gkToken = hexGrid.GetDefendingGK();
        GameplayDiceRollResult handlingRoll = MatchManager.Instance.ResolveGameplayDiceRoll(
            "goalkeeper_handling",
            rollOverride,
            jackpotEnabled: false,
            actor: gkToken,
            relatedToken: MatchManager.Instance.LastTokenToTouchTheBallOnPurpose,
            sourceHex: gkToken != null ? gkToken.GetCurrentHex() : null,
            targetHex: saveHex,
            details: new Dictionary<string, string>
            {
                ["goalkeeperHandling"] = gkToken != null ? gkToken.handling.ToString() : string.Empty
            });
        int gkRoll = handlingRoll.roll;
        isWaitingforHandlingTest = false;
        if (presentHeaderHandling)
        {
            // Handling has no jackpot rule: the numeric roll alone controls hold/spill.
            var displayRoll = new GameplayDiceRollResult { roll = gkRoll, jackpotEnabled = false };
            yield return SingleRollResolutionPresentation.Resolve(this, displayRoll,
                gkRoll < gkToken.handling ? "HELD · Save-and-hold choice follows" : "SPILLED · Loose ball follows",
                continueWithScatter: gkRoll >= gkToken.handling, scatterOwner: looseBallManager);
            if (!IsOnlineShotContinuationCurrent(presentationVersion)) yield break;
        }
        // Handling Test
        if (gkRoll < gkToken.handling)
        {
            MatchManager.Instance.gameData.gameLog.LogEvent(
                gkToken
                , MatchManager.ActionType.SaveMade
                , saveType: "held"
            );
            MatchManager.Instance.gameData.gameLog.LogEvent(
                gkToken
                , MatchManager.ActionType.BallRecovery
                , connectedToken: MatchManager.Instance.LastTokenToTouchTheBallOnPurpose
                , recoveryType: "shot"
            );
            MatchManager.Instance.ChangePossession();
            MatchManager.Instance.SetLastToken(gkToken);
            Debug.Log($"{gkToken.name} rolled {gkRoll} and holds the ball.");
            EndMovementPhaseForShotResolutionIfNeeded(clearStunnedTokens: false);
            bool waitingForExtraRoll = CompleteShotActionResolution(null);
            // A snapshot also ends the Movement Phase it came from. In added time that has to count before
            // the goalkeeper chooses, or the whistle interrupts the goalkeeper's choice.
            if (MatchManager.Instance != null && MatchManager.Instance.extraActionsDetermined)
            {
                RecordSnapshotEndedMovementPhaseIfNeeded();
            }
            if (!waitingForExtraRoll
                && MatchManager.Instance != null
                && MatchManager.Instance.TryEnterExtraActionsRollBeforeRestart(null))
            {
                waitingForExtraRoll = true;
            }

            if (waitingForExtraRoll)
            {
                while (MatchManager.Instance != null && MatchManager.Instance.IsResolvingExtraActionsRoll)
                {
                    yield return null;
                }
            }

            if (MatchManager.Instance == null
                || MatchManager.Instance.currentState == MatchManager.GameState.HalfTime
                || MatchManager.Instance.currentState == MatchManager.GameState.MatchEnded)
            {
                ResetShotProcess();
                yield break;
            }

            var match = MatchManager.Instance;
            if (match.currentState == MatchManager.GameState.FreeKickExecution)
            {
                match.currentState = MatchManager.GameState.ActivateFinalThirdsAfterSave;
            }

            EnterSaveAndHoldDecision();
            Debug.Log($"{gkToken.name} held the shot. Press [Q]uickThrow, or [K] to activate Final Thirds");
            while (isWaitingForSaveandHoldScenario)
            {
                yield return null;  // Wait for the next frame
            }
        }
        else 
        {
            Debug.Log($"{gkToken.name} rolled {gkRoll} and can't hold it!");
            DeferShotActionResolutionUntilExternalRestart();
            yield return StartCoroutine(looseBallManager.ResolveLooseBall(gkToken, LooseBallSourceType.GoalkeeperHandlingSpill, allowGKBoxMove: false, presentationContext: LooseBallPresentationContext.ShotResolution, isHeaderShotContinuation: isHeaderAtGoal));
        }
        ResetShotProcess();
    }

    private int GetRollValueWithoutJackpot(RollInputOverride? rollOverride, int returnedRoll)
    {
        if (!rollOverride.HasValue || !rollOverride.Value.hasOverride)
        {
            return returnedRoll;
        }

        return rollOverride.Value.isJackpot ? 6 : rollOverride.Value.roll;
    }

    private int GetRollValueWithJackpot(RollInputOverride? rollOverride, int returnedRoll)
    {
        if (!rollOverride.HasValue || !rollOverride.Value.hasOverride)
        {
            return returnedRoll;
        }

        return rollOverride.Value.isJackpot ? 50 : rollOverride.Value.roll;
    }

    private bool IsJackpotRoll(RollInputOverride? rollOverride, bool returnedJackpot)
    {
        if (!rollOverride.HasValue || !rollOverride.Value.hasOverride)
        {
            return returnedJackpot;
        }

        return rollOverride.Value.isJackpot;
    }

    private void QuickThrow()
    {
        isWaitingForSaveandHoldScenario = false;
        Debug.Log("QuickThrow Scenario chosen, NOBODY MOVES! Click Hex to select target for GK's throw");
        ResetShotProcess();
        MatchManager.Instance.BroadcastQuickThrow();
    }
    private void ActivateFinalThirds()
    {
        isWaitingForSaveandHoldScenario = false;  // Cancel the decision phase
        Debug.Log("GK Decided to activate F3 Moves");
        MatchManager.Instance.BroadcastActivateFinalThirdsAfterSave();
        finalThirdManager.TriggerSaveAndHoldFinalThirds();
    }

    private void ResetShotProcess()
    {
        headerSavePresentationVersion++;
        DuelResolutionPanelController.Instance?.CancelSingle(this, preserveResultCountdown: true);
        bool preserveSaveAndHoldDecision = isWaitingForSaveandHoldScenario
            && MatchManager.Instance != null
            && MatchManager.Instance.currentState == MatchManager.GameState.ActivateFinalThirdsAfterSave;
        RecordShotActionResolvedIfNeeded();
        RecordSnapshotEndedMovementPhaseIfNeeded();
        MatchManager.Instance?.ClearPendingShotGoalTimeLabel();
        isActivated = false;
        isWaitingforBlockerSelection = false;
        isWaitingForBlockDiceRoll = false;
        isWaitingForShotRoll = false;
        isWaitingForGKDiceRoll = false;
        isWaitingforHandlingTest = false;
        isWaitingForSaveandHoldScenario = preserveSaveAndHoldDecision;
        // A blocked snapshot can fall to a team-mate in the box. That new choice, to shoot or to go on, outlives this shot.
        isWaitingForSnapshotDecisionFromLoose = isWaitingForSnapshotDecisionFromLoose && isAvailable
            && movementPhaseManager != null && movementPhaseManager.isActivated;
        isWaitingForOutsideBoxGKShotDecision = false;
        isWaitingForShotCommitConfirmation = false;
        isWaitingforBlockerMovement = false;
        IsMovingSnapshotBlocker = false;
        isWaitingForTargetSelection = false;
        ResetExpectedGoalContext();
        shotOnTargetLogged = false;
        ClearShotTargetSelectionHighlights();
        shooter = null;
        freeKickShotOriginHex = null;
        penaltyShotOriginHex = null;
        shotCommitPreviewOriginHex = null;
        targetHex = null;
        trajectoryPath = null;
        interceptors.Clear();
        alreadyInterceptedDefs ??= new List<PlayerToken>();
        alreadyInterceptedDefs.Clear();
        currentShotInteraction = null;
        totalShotPower = 0;
        shooterRoll = 0;
        shooterRollWasJackpot = false;
        boxPenalty = "";
        snapPenalty = "";
        difficultPenalty = "";
        shootingPenaltyInfo = "";
        tokenMoveforDeflection = null;
        saveHex = null;
        currentDefenderBlockingHex = null;
        gkWasOfferedMoveForBox = false;
        shotType = null;
        ClearPendingOutsideBoxGKShotDecision();
        outsideBoxGKShotDecisionResolved = false;
        if (!deferShotActionResolutionUntilExternalRestart)
        {
            committedShotActionKind = MatchManager.MatchActionKind.None;
            shotActionResolutionPending = false;
            shotActionResolvedRecorded = false;
            pendingSnapshotEndedMovementPhase = false;
            pendingSnapshotEndedMovementConsumesExtraAction = false;
        }
        snapshotActionRecorded = false;
        isHeaderAtGoal = false;
        headerAttackerTotalScore = 0;
        headerAttacker = null;
        headerTargetHex = null;
        headerGkPenalty = 0;
    }

    private IEnumerator ShootOffTargetRandomizer()
    {
        GameplayDiceRollResult randomizerRoll = MatchManager.Instance.ResolveGameplayDiceRoll(
            "shot_off_target_randomizer",
            actor: shooter,
            sourceHex: GetShotOriginHex(),
            targetHex: targetHex,
            jackpotEnabled: false);
        int diceRoll = randomizerRoll.roll;
        switch (diceRoll)
        {
            case 1:
            case 2:
                yield return StartCoroutine(FailedLob());
                break;
            case 3:
                Debug.Log("Camera");
                yield return StartCoroutine(oGamosTouKaragkiozi());
                break;
            case 4:
            case 5:
            case 6:
                yield return StartCoroutine(NextToBar());
                break;
            default:
                yield return StartCoroutine(NextToBar());
                Debug.Log("Value is something else");
                break;
        }
    }

    private IEnumerator ResolvePenaltyShootoutOffTargetAnimation()
    {
        if (UnityEngine.Random.Range(0, 2) == 0)
        {
            yield return StartCoroutine(PenaltyShootoutFailedLobNoRestart());
            yield break;
        }

        yield return StartCoroutine(PenaltyShootoutNextToBarNoRestart());
    }

    private IEnumerator PenaltyShootoutFailedLobNoRestart()
    {
        HexCell originHex = GetShotOriginHex();
        if (originHex == null || targetHex == null)
        {
            yield break;
        }

        int goalSide = GetAttackingGoalSide();
        int targetX = 22 * goalSide;
        float xDelta = targetHex.coordinates.x - originHex.coordinates.x;
        if (Mathf.Approximately(xDelta, 0f))
        {
            yield return StartCoroutine(PenaltyShootoutNextToBarNoRestart());
            yield break;
        }

        float slope = (float)(targetHex.coordinates.z - originHex.coordinates.z) / xDelta;
        int intercept = targetHex.coordinates.z - Mathf.RoundToInt(slope * targetHex.coordinates.x);
        int intersectionZ = Mathf.RoundToInt(slope * targetX + intercept);
        HexCell finalHex = GetOffTargetHex(targetX, intersectionZ);
        if (finalHex == null)
        {
            yield break;
        }

        if (longBallManager != null)
        {
            yield return StartCoroutine(longBallManager.HandleLongBallMovement(finalHex, true));
            yield break;
        }

        yield return StartCoroutine(groundBallManager.HandleGroundBallMovement(finalHex, allowGKBoxMove: false));
    }

    private IEnumerator PenaltyShootoutNextToBarNoRestart()
    {
        HexCell originHex = GetShotOriginHex();
        if (originHex == null)
        {
            yield break;
        }

        int goalSide = GetAttackingGoalSide();
        int targetZ = originHex.coordinates.z >= 0 ? 4 : -5;
        HexCell finalHex = GetOffTargetHex(19 * goalSide, targetZ);
        if (finalHex == null)
        {
            yield break;
        }

        yield return StartCoroutine(groundBallManager.HandleGroundBallMovement(finalHex, 4, allowGKBoxMove: false));
    }

    private IEnumerator FailedLob()
    {
        int presentationVersion = headerSavePresentationVersion;
        bool online = MatchManager.Instance?.IsOnlineAuthorityControlled == true;
        HexCell originHex = GetShotOriginHex();
        int goalSide = GetAttackingGoalSide();
        int targetX = 22 * goalSide;
        float slope = (float)(targetHex.coordinates.z - originHex.coordinates.z) /
                  (targetHex.coordinates.x - originHex.coordinates.x);
        int intercept = targetHex.coordinates.z - Mathf.RoundToInt(slope * targetHex.coordinates.x);
        int intersectionZ = Mathf.RoundToInt(slope * targetX + intercept);
        yield return StartCoroutine(longBallManager.HandleLongBallMovement(GetOffTargetHex(targetX, intersectionZ), true,
            continuationIsCurrent: online ? () => IsOnlineShotContinuationCurrent(presentationVersion) : (System.Func<bool>)null));
        if (online && !IsOnlineShotContinuationCurrent(presentationVersion)) yield break;
        HexCell lastInboundsHex = GetOffTargetHex(18 * goalSide, Mathf.RoundToInt(slope * (18 * goalSide) + intercept));
        yield return StartCoroutine(ResolveOffTargetGoalKick(lastInboundsHex, goalSide));
    }
    
    private IEnumerator NextToBar()
    {
        int presentationVersion = headerSavePresentationVersion;
        bool online = MatchManager.Instance?.IsOnlineAuthorityControlled == true;
        HexCell originHex = GetShotOriginHex();
        int goalSide = GetAttackingGoalSide();
        int targetZ = originHex.coordinates.z >= 0 ? 4 : -5;
        HexCell finalHex = GetOffTargetHex(19 * goalSide, targetZ);
        yield return StartCoroutine(groundBallManager.HandleGroundBallMovement(finalHex, 4, allowGKBoxMove: false,
            continuationIsCurrent: online ? () => IsOnlineShotContinuationCurrent(presentationVersion) : (System.Func<bool>)null));
        if (online && !IsOnlineShotContinuationCurrent(presentationVersion)) yield break;
        HexCell lastInboundsHex = GetOffTargetHex(18 * goalSide, targetZ);
        yield return StartCoroutine(ResolveOffTargetGoalKick(lastInboundsHex, goalSide));
    }

    private IEnumerator oGamosTouKaragkiozi()
    {
        int presentationVersion=headerSavePresentationVersion;
        bool online=MatchManager.Instance?.IsOnlineAuthorityControlled==true;
        if(online)onlineCameraPresentationVersion=presentationVersion;
        int goalSide=0;HexCell finalHex=null;
        try
        {
            hexGrid.ClearHighlightedHexes();
            HexCell originHex=GetShotOriginHex();
            Transform camTransform=Camera.main.transform;
            Vector3 closeUpPosition=camTransform.position+camTransform.forward.normalized;
            float elapsedTime=0;const float moveDuration=.4f;
            Vector3 startPos=originHex.GetHexCenter();
            while(elapsedTime<moveDuration)
            {
                if(online && !IsOnlineShotContinuationCurrent(presentationVersion))yield break;
                elapsedTime+=Time.deltaTime;
                ball.transform.position=Vector3.Lerp(startPos,closeUpPosition,elapsedTime/moveDuration);
                GameClock.SkipAhead(moveDuration-elapsedTime);
                yield return null;
            }
            // Shared pause/recovery owns timeScale, including this original hold.
            yield return new WaitForSeconds(2f);
            if(online && !IsOnlineShotContinuationCurrent(presentationVersion))yield break;
            goalSide=GetAttackingGoalSide();finalHex=GetOffTargetHex(22*goalSide,0);
            if(finalHex!=null)
            {
                ball.transform.position=finalHex.GetHexCenter();ball.PlaceAtCell(finalHex);
            }
            else Debug.LogWarning($"Final hex at ({22*goalSide}, 0, 0) is null!");
        }
        finally
        {
            if(online && onlineCameraPresentationVersion==presentationVersion)onlineCameraPresentationVersion=-1;
        }
        if(online && !IsOnlineShotContinuationCurrent(presentationVersion))yield break;
        if(finalHex!=null)
        {
            HexCell lastInboundsHex=GetOffTargetHex(18*goalSide,0);
            yield return StartCoroutine(ResolveOffTargetGoalKick(lastInboundsHex,goalSide));
        }
    }

    private int GetAttackingGoalSide()
    {
        MatchManager.TeamAttackingDirection attackingDirection = MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home
            ? MatchManager.Instance.homeTeamDirection
            : MatchManager.Instance.awayTeamDirection;

        return attackingDirection == MatchManager.TeamAttackingDirection.LeftToRight ? 1 : -1;
    }

    private HexCell GetOffTargetHex(int x, int z)
    {
        int clampedZ = Mathf.Clamp(z, -hexGrid.GridHeight / 2, hexGrid.GridHeight / 2 - 1);
        return hexGrid.GetHexCellAt(new Vector3Int(x, 0, clampedZ));
    }

    /// <summary>
    /// A snapshot also ends the Movement Phase it came from. When that was the last added action it has to count
    /// before the goal kick is set up, or the whistle interrupts the goal kick.
    /// </summary>
    private bool TryEndTheHalfAfterItsLastSnapshot()
    {
        MatchManager match = MatchManager.Instance;
        if (shotType != "snapshot" || match == null || !match.isHalfExpired || !match.extraActionsDetermined
            || match.extraActionsRemaining > 1 || movementPhaseManager == null || !movementPhaseManager.isActivated
            || !movementPhaseManager.committedMovementConsumesExtraAction)
        {
            return false;
        }

        EndMovementPhaseForShotResolutionIfNeeded(clearStunnedTokens: true);
        RecordSnapshotEndedMovementPhaseIfNeeded();
        return true;
    }

    private IEnumerator ResolveOffTargetGoalKick(HexCell lastInboundsHex, int goalSide)
    {
        OutOfBoundsManager manager = EnsureOutOfBoundsManager();
        if (manager == null || lastInboundsHex == null)
        {
            Debug.LogError("Shot off-target could not start GoalKick flow because OutOfBoundsManager or last inbounds hex is missing.");
            yield break;
        }

        if (TryEndTheHalfAfterItsLastSnapshot()) yield break;

        string outOfBoundsSide = goalSide > 0 ? "RightGoalLine" : "LeftGoalLine";
        PlayerToken lastTouchToken = MatchManager.Instance.LastTokenToTouchTheBallOnPurpose ?? shooter;
        yield return StartCoroutine(manager.HandleGoalKickOrCorner(lastInboundsHex, outOfBoundsSide, "inaccuracy", lastTouchToken));
    }

    private OutOfBoundsManager EnsureOutOfBoundsManager()
    {
        if (outOfBoundsManager == null)
        {
            outOfBoundsManager = FindAnyObjectByType<OutOfBoundsManager>();
        }

        return outOfBoundsManager;
    }

    public string GetDebugStatus()
    {
        StringBuilder sb = new();
        sb.Append("Shot: ");

        if (isActivated) sb.Append("isActivated, ");
        if (isAvailable) sb.Append("isAvailable, ");
        if (isWaitingforBlockerSelection) sb.Append("isWaitingforBlockerSelection, ");
        if (isWaitingforBlockerMovement) sb.Append("isWaitingforBlockerMovement, ");
        if (isWaitingForTargetSelection) sb.Append("isWaitingForTargetSelection, ");
        if (isWaitingForBlockDiceRoll) sb.Append("isWaitingForBlockDiceRoll, ");
        if (isWaitingForShotRoll) sb.Append("isWaitingForShotRoll, ");
        if (isWaitingForGKDiceRoll) sb.Append("isWaitingForGKDiceRoll, ");
        if (isWaitingForOutsideBoxGKShotDecision) sb.Append("isWaitingForOutsideBoxGKShotDecision, ");
        if (isWaitingforHandlingTest) sb.Append("isWaitingforHandlingTest, ");
        if (isWaitingForSaveandHoldScenario) sb.Append("isWaitingForSaveandHoldScenario, ");
        if (gkWasOfferedMoveForBox) sb.Append("gkWasOfferedMoveForBox, ");
        if (isWaitingForShotCommitConfirmation) sb.Append("isWaitingForShotCommitConfirmation, ");
        if (isHeaderAtGoal) sb.Append("isHeaderAtGoal, ");
        if (!string.IsNullOrEmpty(shotType)) sb.Append($"shotType: {shotType}, ");
        if (shooter != null) sb.Append($"shooter: {shooter.name}, ");
        if (totalShotPower != 0) sb.Append($"totalShotPower: {totalShotPower}, ");
        if (targetHex != null) sb.Append($"targetHex: {targetHex.name}, ");
        if (saveHex != null) sb.Append($"saveHex: {saveHex.name}, ");
        if (isHeaderAtGoal && headerAttacker != null) sb.Append($"headerAttacker: {headerAttacker.name}, ");
        if (isHeaderAtGoal) sb.Append($"headerPower: {headerAttackerTotalScore}, headerGkPenalty: {headerGkPenalty}, ");

        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2; // Trim trailing comma
        return sb.ToString();
    }

    private string BuildOutsideBoxGKShotDecisionInstruction()
    {
        PlayerToken goalkeeper = pendingOutsideBoxGKSaveInteraction?.defender ?? hexGrid.GetDefendingGK();
        int savingPenalty = pendingOutsideBoxGKSaveInteraction?.gkPenalty ?? 0;
        string hexInfo = pendingOutsideBoxGKSaveInteraction?.interactionHex != null
            ? $" at {HexGridUtils.FormatHexCoordinates(pendingOutsideBoxGKSaveInteraction.interactionHex)}"
            : "";
        return $"Press [D] to dive with hands{hexInfo} using {GetTokenInstructionName(goalkeeper)} ({BuildSavingAttributeInstruction(goalkeeper, savingPenalty)}). "
            + BuildOutsideBoxGKBlockInstruction();
    }

    private string BuildOutsideBoxGKBlockInstruction()
    {
        ShotInteraction block = pendingOutsideBoxGKBlockInteraction;
        if (block == null)
        {
            return "Press [B] to let the shot continue. The keeper is out of blocking reach";
        }

        int requiredRoll = GetOutfieldBlockRequiredRoll(block);
        string roll = requiredRoll > 6 ? "Jackpot only" : BuildNeededRollInstruction(requiredRoll, " to block");
        return $"Press [B] to attempt a block ({GetShotBlockAttributeLabel(block)}: {GetEffectiveShotBlockTackling(block)}, {roll})";
    }

    private string GetActiveShotInstructionLabel()
    {
        return shotType switch
        {
            "snapshot" => "Snapshot",
            "header" => "Header",
            FreeKickShotType => "Free Kick Shot",
            PenaltyShotType => "Penalty Kick",
            _ => "Shot",
        };
    }

    public string GetInstructions()
    {
        StringBuilder sb = new();
        if (MatchManager.Instance != null && MatchManager.Instance.IsWaitingForExtraActionsRoll) return "";
        if (finalThirdManager != null && finalThirdManager.isActivated) return "";
        if (goalKeeperManager != null && goalKeeperManager.isActivated) return "";
        if (!isActivated
            && MatchManager.Instance != null
            && MatchManager.Instance.currentState == MatchManager.GameState.FreeKickExecution)
        {
            return "";
        }
        bool snapshotSuppressed = IsSnapshotSuppressedByFinalExtraMovement();
        string pendingShotOfferLabel = GetPendingShotOfferLabel();
        if (!snapshotSuppressed && isAvailable && isWaitingForSnapshotDecisionFromLoose) sb.Append("Press [S] to take a Snapshot directly from there, or [X] to continue without shooting, ");
        if (!snapshotSuppressed && isAvailable && isWaitingForShotCommitConfirmation) sb.Append($"Press [S] again to commit the {pendingShotOfferLabel}, ");
        else if (!snapshotSuppressed && isAvailable && !isWaitingForSnapshotDecisionFromLoose) sb.Append($"Press [S] to take a {pendingShotOfferLabel}, ");
        if (isActivated) sb.Append($"{GetActiveShotInstructionLabel()}: ");
        if (isWaitingforBlockerSelection) sb.Append($"Click on a defender to move 2 Hexes in an attempt to block the Snapshot, ");
        if (isWaitingforBlockerMovement) sb.Append($"Click on a Highlighted Hex to move the blocker there, ");
        if (isWaitingForTargetSelection)
        {
            sb.Append($"Click on a Hex in the Goal to target the {GetActiveShotInstructionLabel()} there, ");
            sb.Append(BuildShotTargetSelectionPreviewInstruction());
        }
        if (isWaitingForBlockDiceRoll) sb.Append($"{BuildBlockRollInstruction()}, ");
        if (isWaitingForShotRoll) sb.Append($"{BuildShotRollInstruction()}, ");
        if (isWaitingForOutsideBoxGKShotDecision) sb.Append($"{BuildOutsideBoxGKShotDecisionInstruction()}, ");
        if (isHeaderAtGoal && isWaitingForGKDiceRoll)
        {
            sb.Append($"{BuildHeaderGKSaveRollInstruction()}, ");
        }
        else if (isWaitingForGKDiceRoll)
        {
            sb.Append($"{BuildGKSaveRollInstruction()}, ");
        }
        if (isWaitingforHandlingTest) sb.Append($"Press [R] to roll for the Handling Test, ");
        if (isWaitingForSaveandHoldScenario) sb.Append($"Press [Q]uick Throw or [K] to Activate Final thirds, ");

        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2; // Safely trim trailing comma + space
        return sb.ToString();
    }

    public void PopulateRoomDecisionContext(RoomDecisionContext context)
    {
        if (context == null)
        {
            return;
        }

        if (isWaitingForSaveandHoldScenario)
        {
            context.AddKeyActionCandidate(
                nameof(ShotManager),
                RoomActionType.QuickThrow,
                RoomDecisionStep.ChooseActionType,
                "Q",
                "Press [Q] for a Quick Throw");
            context.AddKeyActionCandidate(
                nameof(ShotManager),
                RoomActionType.FinalThird,
                RoomDecisionStep.ChooseActionType,
                "K",
                "Press [K] to activate Final Thirds");
            return;
        }

        // The free kick owns the input until its shot starts, as in OnKeyReceived.
        if (!isActivated && MatchManager.Instance?.currentState == MatchManager.GameState.FreeKickExecution) return;

        bool snapshotSuppressed = IsSnapshotSuppressedByFinalExtraMovement();
        string pendingShotOfferLabel = GetPendingShotOfferLabel();

        if (!snapshotSuppressed && isAvailable && isWaitingForSnapshotDecisionFromLoose)
        {
            context.AddKeyActionCandidate(
                nameof(ShotManager),
                RoomActionType.Shot,
                RoomDecisionStep.ChooseActionType,
                "S",
                "Press [S] to take a Snapshot");
            context.AddKeyActionCandidate(
                nameof(ShotManager),
                RoomActionType.ContinueWithoutShot,
                RoomDecisionStep.ChooseActionType,
                "X",
                "Press [X] to continue without shooting");
            return;
        }

        if (!snapshotSuppressed && isAvailable && isWaitingForShotCommitConfirmation)
        {
            context.AddKeyActionCandidate(
                nameof(ShotManager),
                RoomActionType.Shot,
                RoomDecisionStep.Confirm,
                "S",
                $"Press [S] again to commit the {pendingShotOfferLabel}");
            return;
        }

        if (!snapshotSuppressed && isAvailable)
        {
            context.AddKeyActionCandidate(
                nameof(ShotManager),
                RoomActionType.Shot,
                RoomDecisionStep.ChooseActionType,
                "S",
                $"Press [S] to take a {pendingShotOfferLabel}");
        }

        if (!isActivated)
        {
            return;
        }

        if (IsMovingSnapshotBlocker)
        {
            context.AddActionSummary("Snapshot blocker is moving; wait for movement to complete");
            return;
        }

        if (isWaitingforBlockerSelection)
        {
            context.AddActionSummary("Click a moveable defender to block the Snapshot");
            foreach (PlayerToken defender in GetSelectableSnapshotBlockers())
            {
                context.AddTokenActionCandidate(
                    nameof(ShotManager),
                    RoomActionType.Block,
                    RoomDecisionStep.ChooseActor,
                    defender,
                    $"Select {FormatDecisionTokenName(defender)} to block the Snapshot");
            }
            return;
        }

        if (isWaitingforBlockerMovement)
        {
            context.AddActionSummary(tokenMoveforDeflection != null
                ? $"Click a valid 2-hex move for {GetTokenInstructionName(tokenMoveforDeflection)}"
                : "Click a valid Snapshot blocker movement hex");
            foreach (HexCell hex in tokenMoveforDeflection != null
                ? GetValidSnapshotBlockerDestinations(tokenMoveforDeflection)
                : Enumerable.Empty<HexCell>())
            {
                if (hex != null)
                {
                    context.AddHexActionCandidate(
                        nameof(ShotManager),
                        RoomActionType.Block,
                        RoomDecisionStep.ChooseTarget,
                        hex,
                        $"Move blocker to hex {hex.coordinates}");
                }
            }

            foreach (PlayerToken defender in GetSelectableSnapshotBlockers())
            {
                if (defender != tokenMoveforDeflection)
                {
                    context.AddTokenActionCandidate(
                        nameof(ShotManager),
                        RoomActionType.Block,
                        RoomDecisionStep.ChooseActor,
                        defender,
                        $"Select {FormatDecisionTokenName(defender)} to block the Snapshot");
                }
            }
            return;
        }

        if (isWaitingForTargetSelection)
        {
            context.AddActionSummary($"Click an in-goal hex to target the {GetActiveShotInstructionLabel()}");
            AddShotTargetSelectionTargets(context);
            return;
        }

        if (isWaitingForBlockDiceRoll || isWaitingForShotRoll || isWaitingForGKDiceRoll || isWaitingforHandlingTest)
        {
            context.AddKeyActionCandidate(
                nameof(ShotManager),
                RoomActionType.Roll,
                RoomDecisionStep.Roll,
                "R",
                $"Press [R] to roll for the {GetActiveShotInstructionLabel()}");
        }

        if (isWaitingForOutsideBoxGKShotDecision)
        {
            context.AddKeyActionCandidate(
                nameof(ShotManager),
                RoomActionType.GoalkeeperSave,
                RoomDecisionStep.InterruptionChoice,
                "D",
                "Press [D] to dive with hands outside the box",
                executionCommand: "outside_box_goalkeeper_shot_hands");
            context.AddKeyActionCandidate(
                nameof(ShotManager),
                RoomActionType.Block,
                RoomDecisionStep.InterruptionChoice,
                "B",
                BuildOutsideBoxGKBlockInstruction(),
                executionCommand: "outside_box_goalkeeper_shot_block");
        }

    }

    private void AddShotTargetSelectionTargets(RoomDecisionContext context)
    {
        int addedTargetCount = 0;
        if (shotTargetSelectionTargets.Count == 0)
        {
            HexCell originHex = GetShotOriginHex();
            if (originHex?.ShootingPaths != null)
            {
                foreach (HexCell hex in originHex.ShootingPaths.Keys)
                {
                    if (hex != null && hex.isInGoal != 0)
                    {
                        context.AddHexActionCandidate(
                            nameof(ShotManager),
                            RoomActionType.Shot,
                            RoomDecisionStep.ChooseTarget,
                            hex,
                            $"Shoot at goal hex {hex.coordinates}");
                        addedTargetCount++;
                    }
                }

                if (addedTargetCount == 0)
                {
                    foreach (HexCell hex in originHex.ShootingPaths.Keys)
                    {
                        if (hex != null)
                        {
                            context.AddHexActionCandidate(
                                nameof(ShotManager),
                                RoomActionType.Shot,
                                RoomDecisionStep.ChooseTarget,
                                hex,
                                $"Shoot at hex {hex.coordinates}");
                        }
                    }
                }
            }

            return;
        }

        foreach (HexCell hex in shotTargetSelectionTargets)
        {
            if (hex != null && hex.isInGoal != 0)
            {
                context.AddHexActionCandidate(
                    nameof(ShotManager),
                    RoomActionType.Shot,
                    RoomDecisionStep.ChooseTarget,
                    hex,
                    $"Shoot at goal hex {hex.coordinates}");
                addedTargetCount++;
            }
        }

        if (addedTargetCount > 0)
        {
            return;
        }

        foreach (HexCell hex in shotTargetSelectionTargets)
        {
            if (hex != null)
            {
                context.AddHexActionCandidate(
                    nameof(ShotManager),
                    RoomActionType.Shot,
                    RoomDecisionStep.ChooseTarget,
                    hex,
                    $"Shoot at hex {hex.coordinates}");
            }
        }
    }

    private static string FormatDecisionTokenName(PlayerToken token)
    {
        if (token == null)
        {
            return "the selected player";
        }

        return !string.IsNullOrWhiteSpace(token.playerName) ? token.playerName : token.name;
    }

    public bool? IsInstructionExpectingHomeTeam()
    {
        if (MatchManager.Instance == null || (!isActivated && !isAvailable && !isWaitingForSaveandHoldScenario))
        {
            return null;
        }

        bool attackingTeamIsHome = MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home;
        if (isWaitingForSaveandHoldScenario)
        {
            return attackingTeamIsHome;
        }

        if (!isActivated)
        {
            return attackingTeamIsHome;
        }

        if (isWaitingforBlockerSelection
            || isWaitingforBlockerMovement
            || isWaitingForBlockDiceRoll
            || isWaitingForOutsideBoxGKShotDecision
            || isWaitingForGKDiceRoll
            || isWaitingforHandlingTest)
        {
            return !attackingTeamIsHome;
        }

        return attackingTeamIsHome;
    }
}
