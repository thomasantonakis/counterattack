using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

public partial class PenaltyShootoutManager : MonoBehaviour
{
    private readonly string shootoutAudioEventId = System.Guid.NewGuid().ToString("N");
    private bool UseRightGoal => matchManager?.gameData?.penaltyShootoutSetup?.useRightGoal ?? false;
    private int GoalSign => UseRightGoal ? 1 : -1;
    private Vector3Int PenaltySpotCoordinates => new(14 * GoalSign, 0, 0);
    private Vector3Int DefendingGoalkeeperCoordinates => new(18 * GoalSign, 0, 0);
    private bool FirstKickIsHome => matchManager?.gameData?.penaltyShootoutSetup?.homeTakesFirstPenalty ?? true;

    public static PenaltyShootoutManager ActiveShootout { get; private set; }

    [Header("Dependencies")]
    public MatchManager matchManager;
    public HexGrid hexGrid;
    public Ball ball;
    public PlayerTokenManager playerTokenManager;
    public MovementPhaseManager movementPhaseManager;
    public GroundBallManager groundBallManager;
    public ShotManager shotManager;

    [Header("State")]
    public List<PlayerToken> homeOrder = new();
    public List<PlayerToken> awayOrder = new();
    public int homeShootoutScore;
    public int awayShootoutScore;
    public int homePreShootoutGoals;
    public int awayPreShootoutGoals;
    public int homeAttempts;
    public int awayAttempts;
    public bool isSuddenDeath;
    public bool isActive;
    public bool isComplete;
    public bool winnerIsHome;
    public PlayerToken currentShooter;
    public PlayerToken currentDefendingGoalkeeper;

    private readonly List<bool> homeResults = new();
    private readonly List<bool> awayResults = new();
    public IReadOnlyList<bool> HomeResults => homeResults;
    public IReadOnlyList<bool> AwayResults => awayResults;
    private readonly Dictionary<PlayerToken, HexCell> stagingHexes = new();
    private PenaltyShootoutOrderPanelController orderPanel;
    private PlayerToken previousShooter;
    private bool orderSelectionStarted;
    private bool orderSelectionCompleted;
    private bool nextKickIsHome = true;
    private bool resolvingShot;
    private bool transitionInstructionActive;
    private bool goalFlashInstructionActive;
    private bool goalFlashInstructionHome;
    private bool winnerFlashInstructionActive;
    private bool winnerFlashInstructionHome;
    private bool preShootoutScoreCaptured;
    private PlayerToken transitionInstructionShooter;

    public bool IsOrderSelectionOrShootoutStarted => orderSelectionStarted || orderSelectionCompleted || isActive || isComplete;
    public int HomePreShootoutGoals => preShootoutScoreCaptured ? homePreShootoutGoals : GetCurrentHomeGoals();
    public int AwayPreShootoutGoals => preShootoutScoreCaptured ? awayPreShootoutGoals : GetCurrentAwayGoals();

    public void Configure(MatchManager configuredMatchManager)
    {
        matchManager = configuredMatchManager != null ? configuredMatchManager : MatchManager.Instance;
        hexGrid = matchManager != null && matchManager.hexGrid != null ? matchManager.hexGrid : FindAnyObjectByType<HexGrid>();
        ball = matchManager != null && matchManager.ball != null ? matchManager.ball : FindAnyObjectByType<Ball>();
        playerTokenManager = matchManager != null && matchManager.playerTokenManager != null ? matchManager.playerTokenManager : FindAnyObjectByType<PlayerTokenManager>();
        movementPhaseManager = matchManager != null && matchManager.movementPhaseManager != null ? matchManager.movementPhaseManager : FindAnyObjectByType<MovementPhaseManager>();
        groundBallManager = matchManager != null && matchManager.groundBallManager != null ? matchManager.groundBallManager : FindAnyObjectByType<GroundBallManager>();
        shotManager = matchManager != null && matchManager.shotManager != null ? matchManager.shotManager : FindAnyObjectByType<ShotManager>();
    }

    public void ShowOrderSelection()
    {
        if(FullOnline && CounterAttack.Online.OnlineRoomSession.IsGuest)return;
        Configure(matchManager);
        if (matchManager == null || playerTokenManager == null)
        {
            Debug.LogError("[Shootout] Cannot show order selection because match/player token dependencies are missing.");
            return;
        }

        if (IsOrderSelectionOrShootoutStarted)
        {
            if (orderSelectionCompleted || isActive || isComplete)
            {
                HideOrderPanel();
            }

            if (!isComplete)
            {
                matchManager.MarkPenaltyShootoutInProgress();
            }

            Debug.Log("[Shootout] Ignoring duplicate order selection request because the shootout is already underway.");
            return;
        }

        int listLength = Mathf.Min(GetEligiblePlayingTokens(true).Count, GetEligiblePlayingTokens(false).Count);
        if (listLength <= 0)
        {
            Debug.LogError("[Shootout] Cannot start because at least one team has no eligible playing tokens.");
            return;
        }

        // Resolve and validate the authored panel before marking selection as
        // started. A missing UI must not leave a half-initialized shootout.
        if (!EnsureOrderPanel()) return;

        homeOrder = BuildDefaultOrder(true).Take(listLength).ToList();
        awayOrder = BuildDefaultOrder(false).Take(listLength).ToList();
        LineUpShootoutTeams();
        CapturePreShootoutScore();
        orderSelectionStarted = true;
        orderSelectionCompleted = false;
        matchManager.currentState = MatchManager.GameState.PenaltyShootoutOrderSelection;
        matchManager.MarkPenaltyShootoutInProgress();
        onlineHomeReady=onlineAwayReady=false;
        if(FullOnline)HideOrderPanel();else orderPanel.Configure(this, homeOrder, awayOrder);
        Debug.Log($"[Shootout] Order selection opened with {listLength} nominees per team.");
    }

    public void UpdateOrdersFromPanel(List<PlayerToken> nextHomeOrder, List<PlayerToken> nextAwayOrder)
    {
        if(FullOnline && !applyingOnlineOrder)return;
        if (nextHomeOrder != null && nextHomeOrder.Count > 0)
        {
            homeOrder = nextHomeOrder.Where(token => token != null).ToList();
        }

        if (nextAwayOrder != null && nextAwayOrder.Count > 0)
        {
            awayOrder = nextAwayOrder.Where(token => token != null).ToList();
        }
    }

    public void BeginShootoutFromOrderPanel(List<PlayerToken> selectedHomeOrder, List<PlayerToken> selectedAwayOrder)
    {
        if (orderSelectionCompleted || (FullOnline && !applyingOnlineOrder)) return;
        UpdateOrdersFromPanel(selectedHomeOrder, selectedAwayOrder);
        if (homeOrder.Count == 0 || awayOrder.Count == 0)
        {
            Debug.LogError("[Shootout] Cannot start because a team order is empty.");
            return;
        }

        orderSelectionCompleted = true;
        HideOrderPanel();

        StartCoroutine(BeginShootoutFlow());
    }

    public void OnPenaltyShotResolved(bool scored)
    {
        if (!isActive || resolvingShot)
        {
            return;
        }

        StartCoroutine(HandlePenaltyShotResolved(scored));
    }

    public string BuildResultText()
    {
        string homeName = matchManager?.gameData?.gameSettings?.homeTeamName ?? "Home";
        string awayName = matchManager?.gameData?.gameSettings?.awayTeamName ?? "Away";
        StringBuilder sb = new();
        sb.AppendLine($"{homeName} {HomePreShootoutGoals} - {AwayPreShootoutGoals} {awayName}");
        sb.AppendLine();
        sb.AppendLine($"Penalties: {homeName} {homeShootoutScore} - {awayShootoutScore} {awayName}");
        sb.AppendLine($"{(winnerIsHome ? homeName : awayName)} win on penalties.");
        sb.AppendLine();
        sb.AppendLine($"{homeName}: {FormatResults(homeResults)}");
        sb.AppendLine($"{awayName}: {FormatResults(awayResults)}");
        return sb.ToString();
    }

    private void CapturePreShootoutScore()
    {
        homePreShootoutGoals = GetCurrentHomeGoals();
        awayPreShootoutGoals = GetCurrentAwayGoals();
        preShootoutScoreCaptured = true;
    }

    private int GetCurrentHomeGoals()
    {
        return matchManager?.gameData?.stats?.homeTeamStats?.totalGoals ?? 0;
    }

    private int GetCurrentAwayGoals()
    {
        return matchManager?.gameData?.stats?.awayTeamStats?.totalGoals ?? 0;
    }

    private IEnumerator BeginShootoutFlow()
    {
        isActive = true;
        isComplete = false;
        resolvingShot = false;
        ActiveShootout = this;
        orderSelectionStarted = false;
        CapturePreShootoutScore();
        homeShootoutScore = 0;
        awayShootoutScore = 0;
        homeAttempts = 0;
        awayAttempts = 0;
        isSuddenDeath = false;
        nextKickIsHome = FirstKickIsHome;
        homeResults.Clear();
        awayResults.Clear();
        LineUpShootoutTeams();
        matchManager.currentState = MatchManager.GameState.PenaltyShootoutSetup;
        matchManager.SetSubstitutionsAvailable(false, "Penalty shootout");
        PlaceBallAtPenaltySpot(onGround: true);
        yield return PrepareNextKick();
    }

    private void LineUpShootoutTeams()
    {
        stagingHexes.Clear();
        RegisterTeamStaging(true);
        RegisterTeamStaging(false);

        // Release the old cells together so crossing teams can swap cells safely.
        foreach (var move in stagingHexes)
            if (move.Key.GetCurrentHex() != move.Value) VacateShootoutHex(move.Key);

        foreach (var move in stagingHexes)
        {
            if (move.Key.GetCurrentHex() == move.Value) continue;
            Vector3 position = move.Value.GetHexCenter();
            position.y = move.Key.transform.position.y;
            move.Key.transform.position = position;
            move.Key.SetCurrentHex(move.Value);
        }

        RefreshAllOccupancyHighlights();
    }

    private void RegisterTeamStaging(bool home)
    {
        var tokens = GetEligiblePlayingTokens(home)
            .OrderBy(token => token.IsGoalKeeper).ThenBy(token => token.jerseyNumber);
        int row = 1;
        foreach (PlayerToken token in tokens)
        {
            HexCell hex = Hex(new Vector3Int(0, 0, home ? -row : row));
            if (hex != null) stagingHexes[token] = hex;
            row++;
        }
    }

    private IEnumerator PrepareNextKick()
    {
        HideOrderPanel();
        bool shooterIsHome = nextKickIsHome;
        currentShooter = ResolveShooter(shooterIsHome);
        currentDefendingGoalkeeper = GetEligiblePlayingTokens(!shooterIsHome).FirstOrDefault(token => token.IsGoalKeeper);

        if (currentShooter == null || currentDefendingGoalkeeper == null)
        {
            Debug.LogError("[Shootout] Cannot prepare kick because shooter or defending goalkeeper is missing.");
            yield break;
        }

        SetShootoutAttackContext(shooterIsHome);
        matchManager.currentState = MatchManager.GameState.PenaltyShootoutTransition;
        transitionInstructionShooter = currentShooter;
        transitionInstructionActive = true;
        FindAnyObjectByType<MatchStatsUI>()?.ShowShootoutContestants(currentShooter, currentDefendingGoalkeeper);

        HexCell penaltySpot = Hex(PenaltySpotCoordinates);
        HexCell defendingGoalkeeperHex = Hex(DefendingGoalkeeperCoordinates);
        PlayerToken waitingGoalkeeper = GetEligiblePlayingTokens(shooterIsHome).FirstOrDefault(token => token.IsGoalKeeper);
        var assistant = AssistantRefereeTeam.ShootoutGoalLineAssistant(UseRightGoal);
        HexCell waitingGoalkeeperHex = Hex(new Vector3Int(assistant.x, assistant.y, -8 * System.Math.Sign(assistant.z)));

        var positions = new List<(PlayerToken token, HexCell target)>
        {
            (currentShooter, penaltySpot),
            (currentDefendingGoalkeeper, defendingGoalkeeperHex)
        };
        if (waitingGoalkeeper != null && waitingGoalkeeper != currentShooter)
            positions.Add((waitingGoalkeeper, waitingGoalkeeperHex));
        if (previousShooter != null && !previousShooter.IsGoalKeeper && previousShooter != currentShooter)
            positions.Add((previousShooter, ResolveRestHex(previousShooter)));

        bool shooterMustVacateGoalkeeperLine = currentShooter.GetCurrentHex() == defendingGoalkeeperHex;
        // The keepers can exchange cells. Vacate all moving tokens before either claims its target.
        var moving = positions.Where(position => position.target != null
            && position.token.GetCurrentHex() != position.target).ToArray();
        foreach (var position in moving) VacateShootoutHex(position.token);

        List<Coroutine> moves = new();
        foreach (var position in moving)
        {
            if (shooterMustVacateGoalkeeperLine && position.token == currentDefendingGoalkeeper) continue;
            moves.Add(StartCoroutine(MoveTokenStraightToHex(position.token, position.target, false,
                position.token == currentDefendingGoalkeeper)));
        }

        Coroutine ballMove = null;
        if (ball != null && ball.GetCurrentHex() != penaltySpot)
            ballMove = StartCoroutine(MoveBallStraightToHex(penaltySpot));

        foreach (Coroutine move in moves) yield return move;
        if (shooterMustVacateGoalkeeperLine)
            yield return MoveTokenStraightToHex(currentDefendingGoalkeeper, defendingGoalkeeperHex, false, true);

        if (ballMove != null)
        {
            yield return ballMove;
        }

        if (currentShooter.GetCurrentHex() != penaltySpot)
        {
            Debug.LogWarning($"[Shootout] Correcting shooter {currentShooter.name} from {currentShooter.GetCurrentHex()?.coordinates.ToString() ?? "null"} to penalty spot before kick.");
            currentShooter.SetCurrentHex(penaltySpot);
        }

        PlaceBallAtPenaltySpot(onGround: false);

        transitionInstructionActive = false;
        matchManager.ClearLastTokenChain();
        matchManager.SetLastToken(currentShooter);
        matchManager.currentState = MatchManager.GameState.PenaltyShootoutKickExecution;
        Debug.Log($"[Shootout] {(shooterIsHome ? "Home" : "Away")} kick {homeAttempts + awayAttempts + 1}: {currentShooter.name} shoots at the {(UseRightGoal ? "right" : "left")} goal.");
        shotManager.StartPenaltyShotProcess(currentShooter, Hex(PenaltySpotCoordinates));
    }

    private IEnumerator HandlePenaltyShotResolved(bool scored)
    {
        HideOrderPanel();
        resolvingShot = true;
        CampaignRoomMatch.RecordShootoutKick(currentShooter, scored);
        bool shooterWasHome = currentShooter != null && currentShooter.isHomeTeam;
        if (shooterWasHome)
        {
            homeAttempts++;
            homeResults.Add(scored);
            if (scored) homeShootoutScore++;
        }
        else
        {
            awayAttempts++;
            awayResults.Add(scored);
            if (scored) awayShootoutScore++;
        }

        Debug.Log($"[Shootout] {(shooterWasHome ? "Home" : "Away")} {(scored ? "score" : "miss")}. Shootout score {homeShootoutScore}-{awayShootoutScore}.");
        FindAnyObjectByType<GameplayAudioDirector>()?.PlayPenaltyShootoutOutcome(
            $"shootout_{shootoutAudioEventId}_{homeAttempts + awayAttempts}", shooterWasHome, scored);
        previousShooter = currentShooter;
        currentShooter = null;
        currentDefendingGoalkeeper = null;

        // The ball can finish moving while the result countdown is still visible.
        // Leave the kick camera and both teams in place until the panel dismisses.
        var rollPanel = DuelResolutionPanelController.Instance;
        while (rollPanel != null && rollPanel.IsShowingShotResult(shotManager))
            yield return null;

        if (TryResolveWinner())
        {
            yield return StartCoroutine(CompleteShootout());
            resolvingShot = false;
            yield break;
        }

        if (scored)
        {
            Debug.Log("[Shootout] Goal celebration flash.");
            goalFlashInstructionHome = shooterWasHome;
            goalFlashInstructionActive = true;
            yield return new WaitForSeconds(3.25f);
            goalFlashInstructionActive = false;
        }

        nextKickIsHome = !shooterWasHome;
        isSuddenDeath = homeAttempts >= 5 && awayAttempts >= 5;
        resolvingShot = false;
        yield return StartCoroutine(PrepareNextKick());
    }

    private IEnumerator ReturnBallToSpot()
    {
        HexCell spot = Hex(PenaltySpotCoordinates);
        if (ball != null && spot != null)
        {
            PlaceBallAtPenaltySpot(onGround: true);
        }

        yield return null;
    }

    private bool TryResolveWinner() =>
        TryResolveScore(homeShootoutScore, awayShootoutScore, homeAttempts, awayAttempts, out winnerIsHome);

    private IEnumerator CompleteShootout()
    {
        isComplete = true;
        isActive = false;
        matchManager.currentState = MatchManager.GameState.PenaltyShootoutComplete;
        winnerFlashInstructionHome = winnerIsHome;
        winnerFlashInstructionActive = true;
        List<PlayerToken> winners = GetEligiblePlayingTokens(winnerIsHome);
        List<HexCell> celebrationHexes = BuildWinnerCelebrationHexes(winnerIsHome);
        List<Coroutine> celebrationMoves = new();
        for (int i = 0; i < winners.Count && i < celebrationHexes.Count; i++)
        {
            celebrationMoves.Add(StartCoroutine(MoveTokenStraightToHex(winners[i], celebrationHexes[i], false, false)));
        }

        foreach (Coroutine celebrationMove in celebrationMoves)
        {
            yield return celebrationMove;
        }

        yield return new WaitForSeconds(CelebrationHoldSeconds + WideShotSeconds);
        winnerFlashInstructionActive = false;
        matchManager.MarkPenaltyShootoutComplete();
        ActiveShootout = null;
        EndGamePanelManager.ShowPenaltyShootoutCompletePanel(BuildFinalScoreLine());
    }

    private List<HexCell> BuildWinnerCelebrationHexes(bool home)
    {
        int z = home ? -12 : 12;
        return new List<Vector3Int>
        {
            new(-18, 0, z),
            new(-18, 0, z > 0 ? 11 : -11),
            new(-18, 0, z > 0 ? 10 : -10),
            new(-17, 0, z),
            new(-17, 0, z > 0 ? 11 : -11),
            new(-17, 0, z > 0 ? 10 : -10),
            new(-16, 0, z),
            new(-16, 0, z > 0 ? 11 : -11),
            new(-16, 0, z > 0 ? 10 : -10),
            new(-15, 0, z),
            new(-15, 0, z > 0 ? 11 : -11),
        }.Select(coords => new Vector3Int(-coords.x * GoalSign, coords.y, coords.z))
            .Select(Hex).Where(hex => hex != null).ToList();
    }

    public string GetInstructions()
    {
        if (winnerFlashInstructionActive)
        {
            string teamName = winnerFlashInstructionHome
                ? matchManager?.gameData?.gameSettings?.homeTeamName ?? "Home"
                : matchManager?.gameData?.gameSettings?.awayTeamName ?? "Away";
            return $"{teamName} WIN THE SHOOTOUT!!!";
        }

        if (goalFlashInstructionActive)
        {
            string teamName = goalFlashInstructionHome
                ? matchManager?.gameData?.gameSettings?.homeTeamName ?? "Home"
                : matchManager?.gameData?.gameSettings?.awayTeamName ?? "Away";
            return $"GOAL FOR {teamName}!!!";
        }

        if (!transitionInstructionActive || transitionInstructionShooter == null)
        {
            return string.Empty;
        }

        string homeName = matchManager?.gameData?.gameSettings?.homeTeamName ?? "Home";
        string awayName = matchManager?.gameData?.gameSettings?.awayTeamName ?? "Away";
        string shooterName = GetTokenDisplayName(transitionInstructionShooter);
        bool shooterIsHome = transitionInstructionShooter.isHomeTeam;
        string stakes = BuildKickStakesInstruction(shooterIsHome, shooterName, shooterIsHome ? homeName : awayName);
        string nextKickInfo = $"{shooterName} walks to take the Pen";
        if (!string.IsNullOrWhiteSpace(stakes))
        {
            nextKickInfo += $". {stakes}";
        }

        return nextKickInfo;
    }

    public bool? IsInstructionExpectingHomeTeam()
    {
        if (winnerFlashInstructionActive)
        {
            return winnerFlashInstructionHome;
        }

        if (goalFlashInstructionActive)
        {
            return goalFlashInstructionHome;
        }

        if (transitionInstructionActive && transitionInstructionShooter != null)
        {
            return transitionInstructionShooter.isHomeTeam;
        }

        return null;
    }

    public bool ShouldFlashInstructionColors()
    {
        return goalFlashInstructionActive || winnerFlashInstructionActive;
    }

    public void PopulateRoomDecisionContext(RoomDecisionContext context)
    {
        if (context == null)
        {
            return;
        }

        if (winnerFlashInstructionActive)
        {
            context.AddActionSummary("No Penalty Shootout decision needed; displaying the shootout winner");
            return;
        }

        if (goalFlashInstructionActive)
        {
            context.AddActionSummary("No Penalty Shootout decision needed; displaying the penalty goal");
            return;
        }

        if (transitionInstructionActive && transitionInstructionShooter != null)
        {
            context.AddActionSummary($"No Penalty Shootout decision needed; preparing {GetTokenDisplayName(transitionInstructionShooter)}'s penalty");
        }
    }

    public string GetCurrentKickStakesInstruction()
    {
        if (currentShooter == null || isComplete) return string.Empty;
        string teamName = currentShooter.isHomeTeam
            ? matchManager?.gameData?.gameSettings?.homeTeamName ?? "Home"
            : matchManager?.gameData?.gameSettings?.awayTeamName ?? "Away";
        return BuildKickStakesInstruction(currentShooter.isHomeTeam, GetTokenDisplayName(currentShooter), teamName);
    }

    private string BuildKickStakesInstruction(bool shooterIsHome, string shooterName, string shootingTeamName)
    {
        List<string> parts = new();
        if (WouldResolveWinnerAfterKick(shooterIsHome, true, out bool scoreWinnerIsHome)
            && scoreWinnerIsHome == shooterIsHome)
        {
            parts.Add($"{shootingTeamName} win if {shooterName} scores");
        }

        if (WouldResolveWinnerAfterKick(shooterIsHome, false, out bool missWinnerIsHome)
            && missWinnerIsHome != shooterIsHome)
        {
            parts.Add($"{shootingTeamName} lose if {shooterName} misses");
        }

        return string.Join(". ", parts);
    }

    private bool WouldResolveWinnerAfterKick(bool shooterIsHome, bool scored, out bool resolvedWinnerIsHome)
    {
        int projectedHomeScore = homeShootoutScore + (shooterIsHome && scored ? 1 : 0);
        int projectedAwayScore = awayShootoutScore + (!shooterIsHome && scored ? 1 : 0);
        int projectedHomeAttempts = homeAttempts + (shooterIsHome ? 1 : 0);
        int projectedAwayAttempts = awayAttempts + (!shooterIsHome ? 1 : 0);
        return TryResolveScore(
            projectedHomeScore,
            projectedAwayScore,
            projectedHomeAttempts,
            projectedAwayAttempts,
            out resolvedWinnerIsHome);
    }

    internal static bool TryResolveScore(int projectedHomeScore, int projectedAwayScore, int projectedHomeAttempts, int projectedAwayAttempts, out bool resolvedWinnerIsHome)
    {
        int homeRemaining = Mathf.Max(0, 5 - projectedHomeAttempts);
        int awayRemaining = Mathf.Max(0, 5 - projectedAwayAttempts);
        if (projectedHomeAttempts < 5 || projectedAwayAttempts < 5)
        {
            if (projectedHomeScore > projectedAwayScore + awayRemaining)
            {
                resolvedWinnerIsHome = true;
                return true;
            }

            if (projectedAwayScore > projectedHomeScore + homeRemaining)
            {
                resolvedWinnerIsHome = false;
                return true;
            }
        }

        if (projectedHomeAttempts >= 5 && projectedAwayAttempts >= 5 && projectedHomeAttempts == projectedAwayAttempts && projectedHomeScore != projectedAwayScore)
        {
            resolvedWinnerIsHome = projectedHomeScore > projectedAwayScore;
            return true;
        }

        resolvedWinnerIsHome = false;
        return false;
    }

    private string BuildFinalScoreLine()
    {
        string homeName = matchManager?.gameData?.gameSettings?.homeTeamName ?? "Home";
        string awayName = matchManager?.gameData?.gameSettings?.awayTeamName ?? "Away";
        return $"{homeName} a.p. {homeShootoutScore} ({HomePreShootoutGoals}-{AwayPreShootoutGoals}) {awayShootoutScore} {awayName}";
    }

    private bool TieBreakerIncludesExtraTime()
    {
        return (matchManager?.gameData?.gameSettings?.tiebreaker ?? string.Empty)
            .IndexOf("Extra Time", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private (int homeGoals, int awayGoals) CountRegulationGoals()
    {
        int homeGoals = matchManager?.homeScorers?.Count(goal => goal != null && goal.minute <= 90) ?? 0;
        int awayGoals = matchManager?.awayScorers?.Count(goal => goal != null && goal.minute <= 90) ?? 0;
        return (homeGoals, awayGoals);
    }

    private static string FormatShootoutScoreLine(string teamName, List<bool> results, int nameWidth, int cellCount)
    {
        int scoreStartPx = Mathf.Max(180, Mathf.CeilToInt((nameWidth * 14.5f) + 24f));
        return $"{teamName}<pos={scoreStartPx}px>- {FormatShootoutCells(results, cellCount)}";
    }

    private static string FormatShootoutCells(List<bool> results, int cellCount)
    {
        List<string> cells = new();
        for (int i = 0; i < cellCount; i++)
        {
            if (i >= results.Count)
            {
                cells.Add("[ ]");
            }
            else
            {
                cells.Add(results[i] ? "[O]" : "[X]");
            }
        }

        return string.Join(" ", cells);
    }

    private static string GetTokenDisplayName(PlayerToken token)
    {
        if (token == null)
        {
            return "Unknown";
        }

        string name = !string.IsNullOrWhiteSpace(token.playerName) ? token.playerName : token.name;
        return token.jerseyNumber > 0 ? $"{token.jerseyNumber}.{name}" : name;
    }

    private PlayerToken ResolveShooter(bool home)
    {
        List<PlayerToken> order = home ? homeOrder : awayOrder;
        int attempts = home ? homeAttempts : awayAttempts;
        return order.Count == 0 ? null : order[attempts % order.Count];
    }

    private List<PlayerToken> BuildDefaultOrder(bool home)
    {
        return GetEligiblePlayingTokens(home)
            .OrderByDescending(token => token.shooting)
            .ThenByDescending(token => token.jerseyNumber)
            .ToList();
    }

    private List<PlayerToken> GetEligiblePlayingTokens(bool home)
    {
        return playerTokenManager.GetPlayingTokens(home)
            .Where(token => token != null && token.isPlaying)
            .ToList();
    }

    private void SetShootoutAttackContext(bool shooterIsHome)
    {
        matchManager.teamInAttack = shooterIsHome ? MatchManager.TeamInAttack.Home : MatchManager.TeamInAttack.Away;
        matchManager.attackHasPossession = true;
        matchManager.homeTeamDirection = shooterIsHome == UseRightGoal
            ? MatchManager.TeamAttackingDirection.LeftToRight
            : MatchManager.TeamAttackingDirection.RightToLeft;
        matchManager.awayTeamDirection = shooterIsHome == UseRightGoal
            ? MatchManager.TeamAttackingDirection.RightToLeft
            : MatchManager.TeamAttackingDirection.LeftToRight;

        foreach (PlayerToken token in playerTokenManager.allTokens)
        {
            if (token != null)
            {
                token.isAttacker = token.isHomeTeam == shooterIsHome;
            }
        }

        RefreshAllOccupancyHighlights();
    }

    private IEnumerator MoveTokenToHex(PlayerToken token, HexCell target, bool carryBall)
    {
        if (token == null || target == null || token.GetCurrentHex() == target)
        {
            yield break;
        }

        if (target.GetOccupyingToken() != null && target.GetOccupyingToken() != token)
        {
            PlayerToken occupyingToken = target.GetOccupyingToken();
            HexCell occupantRest = ResolveRestHex(occupyingToken);
            if (occupantRest == null || occupantRest == target || (occupantRest.GetOccupyingToken() != null && occupantRest.GetOccupyingToken() != occupyingToken))
            {
                occupantRest = FindFreeHoldingHex();
            }

            yield return StartCoroutine(MoveTokenToHex(occupyingToken, occupantRest, false));
        }

        if (movementPhaseManager != null)
        {
            yield return StartCoroutine(movementPhaseManager.MoveTokenToHex(target, token, false, false, carryBall));
        }
        else
        {
            yield return StartCoroutine(token.JumpToHex(target));
        }

        if (carryBall && ball != null)
        {
            ball.PlaceAtCell(target);
        }
    }

    private IEnumerator MoveTokenStraightToHex(PlayerToken token, HexCell target, bool carryBall, bool isDefense)
    {
        if (token == null || target == null || token.GetCurrentHex() == target)
        {
            if (carryBall && ball != null && target != null)
            {
                ball.PlaceAtCell(target);
            }
            yield break;
        }

        if (target.GetOccupyingToken() != null && target.GetOccupyingToken() != token)
        {
            PlayerToken occupyingToken = target.GetOccupyingToken();
            HexCell occupantRest = ResolveRestHex(occupyingToken);
            if (occupantRest == null || occupantRest == target || (occupantRest.GetOccupyingToken() != null && occupantRest.GetOccupyingToken() != occupyingToken))
            {
                occupantRest = FindFreeHoldingHex();
            }

            yield return StartCoroutine(MoveTokenStraightToHex(occupyingToken, occupantRest, false, isDefense));
        }

        using var movement = token.TrackMovement();
        VacateShootoutHex(token);

        Vector3 startPos = token.transform.position;
        Vector3 endPos = target.transform.position;
        float fixedY = startPos.y;
        endPos.y = fixedY;
        float distance = Vector3.Distance(startPos, endPos);
        float speed = 2f * (1 + ((token.pace - 3) * 0.3f));
        speed = Mathf.Max(0.5f, speed);

        float duration = speed > 0f ? distance / speed : 0f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float t = elapsed / duration;
            Vector3 interpolated = Vector3.Lerp(startPos, endPos, t);
            interpolated.y = fixedY;
            token.transform.position = interpolated;
            elapsed += Time.deltaTime;
            yield return null;
        }

        Vector3 finalPosition = endPos;
        finalPosition.y = fixedY;
        token.transform.position = finalPosition;
        token.SetCurrentHex(target);
        target.ResetHighlight();
        target.HighlightHex(token.isAttacker ? "isAttackOccupied" : "isDefenseOccupied");

        if (carryBall && ball != null)
        {
            ball.PlaceAtCell(target);
        }
    }

    private static void VacateShootoutHex(PlayerToken token)
    {
        HexCell previousHex = token.GetCurrentHex();
        if (previousHex == null) return;

        token.SetCurrentHex(null);
        if (previousHex.GetOccupyingToken() != null) return;

        previousHex.isAttackOccupied = false;
        previousHex.isDefenseOccupied = false;
        previousHex.ResetHighlight();
    }

    private IEnumerator MoveBallStraightToHex(HexCell target)
    {
        if (ball == null || target == null)
        {
            yield break;
        }

        Vector3 startPos = ball.transform.position;
        Vector3 endPos = target.GetHexCenter();
        endPos.y += ball.groundHeightOffset;
        float distance = Vector3.Distance(startPos, endPos);
        float speed = 10f;
        float duration = speed > 0f ? distance / speed : 0f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float t = elapsed / duration;
            ball.transform.position = Vector3.Lerp(startPos, endPos, t);
            elapsed += Time.deltaTime;
            yield return null;
        }

        ball.transform.position = endPos;
        PlaceBallAtHex(target, onGround: true);
    }

    private void PlaceBallAtPenaltySpot(bool onGround)
    {
        PlaceBallAtHex(Hex(PenaltySpotCoordinates), onGround);
    }

    private void PlaceBallAtHex(HexCell target, bool onGround)
    {
        if (ball == null || target == null)
        {
            return;
        }

        if (!onGround)
        {
            ball.PlaceAtCell(target);
            return;
        }

        ball.SetCurrentHex(target);
        Vector3 groundPosition = target.GetHexCenter();
        groundPosition.y += ball.groundHeightOffset;
        ball.transform.position = groundPosition;
    }

    private HexCell ResolveRestHex(PlayerToken token)
    {
        if (token != null && stagingHexes.TryGetValue(token, out HexCell hex) && hex != null)
        {
            return hex;
        }

        return token != null ? token.GetCurrentHex() : null;
    }

    private HexCell FindFreeHoldingHex()
    {
        if (hexGrid == null)
        {
            return null;
        }

        for (int x = -2; x <= 2; x++)
        {
            for (int z = -12; z <= 12; z++)
            {
                HexCell candidate = Hex(new Vector3Int(x, 0, z));
                if (candidate != null
                    && !candidate.isOutOfBounds
                    && candidate.isInGoal == 0
                    && candidate.GetOccupyingToken() == null)
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private void RefreshAllOccupancyHighlights()
    {
        if (hexGrid?.cells == null)
        {
            return;
        }

        foreach (HexCell hex in hexGrid.cells)
        {
            if (hex == null)
            {
                continue;
            }

            PlayerToken token = hex.GetOccupyingToken();
            hex.isAttackOccupied = token != null && token.isAttacker;
            hex.isDefenseOccupied = token != null && !token.isAttacker;
            hex.ResetHighlight();
            if (token != null)
            {
                hex.HighlightHex(token.isAttacker ? "isAttackOccupied" : "isDefenseOccupied");
            }
        }
    }

    private bool EnsureOrderPanel()
    {
        var scene = matchManager != null ? matchManager.gameObject.scene : gameObject.scene;
        if (orderPanel == null || orderPanel.gameObject.scene != scene)
        {
            // Runtime overlays and additive scenes can contain other Canvases.
            // Find the actual inactive scene-owned panel, preserving its parent
            // and designer layout instead of guessing a Canvas and reparenting.
            orderPanel = scene.IsValid() && scene.isLoaded
                ? scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<PenaltyShootoutOrderPanelController>(true))
                    .FirstOrDefault(controller => controller.name == "PenaltyShootoutOrderPanel")
                : null;
        }

        if (orderPanel == null)
        {
            Debug.LogError("[Shootout] Missing designer-owned PenaltyShootoutOrderPanel in the match scene.");
            return false;
        }

        var view = orderPanel.GetComponent<PenaltyShootoutOrderPanelView>();
        if (orderPanel.GetComponentInParent<Canvas>(true) == null || view == null || !view.HasRequiredReferences())
        {
            Debug.LogError("[Shootout] PenaltyShootoutOrderPanel scene references are incomplete. Use Tools/Counter Attack/Ensure Scene-Owned Match Panels In Room.");
            return false;
        }
        return true;
    }

    private void HideOrderPanel()
    {
        if (orderPanel != null && orderPanel.gameObject.activeSelf)
        {
            orderPanel.gameObject.SetActive(false);
        }
    }

    private HexCell Hex(Vector3Int coordinates)
    {
        return hexGrid != null ? hexGrid.GetHexCellAt(coordinates) : null;
    }

    private static string FormatResults(List<bool> results)
    {
        return results.Count == 0 ? "-" : string.Join(" ", results.Select(result => result ? "G" : "M"));
    }
}
