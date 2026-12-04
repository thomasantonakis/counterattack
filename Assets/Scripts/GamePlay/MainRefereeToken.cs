using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class MainRefereeToken : MonoBehaviour
{
    public static MainRefereeToken Instance { get; private set; }

    [SerializeField] private Renderer tokenRenderer;

    private readonly Queue<HexCell> route = new();
    private readonly Dictionary<PlayerToken, HexCell> observedPlayerHexes = new();
    private bool routeMayCrossPlayers;
    private HexCell currentHex;
    private HexCell previousBall;
    private HexCell previousPassTarget;
    private MatchManager.MatchActionKind previousPassKind;
    private bool replanAfterStep;
    private HexCell selectedPlayerHex;
    private PlayerToken previousSelection;
    private MatchManager.GameState? previousState;
    private bool pointerWasOver;

    private void OnEnable() => Instance = this;

    private void OnDisable()
    {
        if (Instance == this) Instance = null;
    }

    public Renderer TokenRenderer => tokenRenderer;

    public bool IsHovered(Vector2 screenPosition)
    {
        var camera = Camera.main;
        return isActiveAndEnabled && tokenRenderer != null && camera != null
            && !(EventSystem.current?.IsPointerOverGameObject() ?? false)
            && tokenRenderer.bounds.IntersectRay(camera.ScreenPointToRay(screenPosition));
    }

    private void LateUpdate()
    {
        var match = MatchManager.Instance;
        var grid = match?.hexGrid;
        var ball = match?.ball?.GetCurrentHex();
        if (grid == null || ball == null || match.playerTokenManager == null) return;

        var state = match.currentState;
        bool kickoff = state is MatchManager.GameState.KickOffSetup or MatchManager.GameState.PostGoalKickOffSetup;
        bool penalty = state is MatchManager.GameState.PenaltyKickerSelect or MatchManager.GameState.PenaltyDef1
            or MatchManager.GameState.PenaltyAtt or MatchManager.GameState.PenaltyDef2 or MatchManager.GameState.PenaltyExecution;
        bool celebration = match.goalFlowManager != null && match.goalFlowManager.isActivated;
        var players = match.playerTokenManager.GetPlayingTokens(true)
            .Concat(match.playerTokenManager.GetPlayingTokens(false)).ToArray();
        var selection = state == MatchManager.GameState.MovementPhase ? match.movementPhaseManager?.selectedToken : null;
        var selectionHex = selection?.GetCurrentHex();
        var (passTarget, passKind) = GetBallAction(match);
        bool playersMoved = observedPlayerHexes.Count != players.Length
            || players.Any(player => !observedPlayerHexes.TryGetValue(player, out var hex) || hex != player.GetCurrentHex());
        if (playersMoved)
        {
            observedPlayerHexes.Clear();
            foreach (var player in players) observedPlayerHexes[player] = player.GetCurrentHex();
        }

        bool changed = playersMoved || previousPassTarget != passTarget || previousPassKind != passKind || previousState != state || previousBall != ball
            || previousSelection != selection || selectedPlayerHex != selectionHex;
        bool hovered = IsHovered(Input.mousePosition);
        bool entered = hovered && !pointerWasOver;
        bool enteredPhase = previousState != state;
        pointerWasOver = hovered;
        previousState = state;
        previousBall = ball;
        previousPassTarget = passTarget;
        previousPassKind = passKind;
        previousSelection = selection;
        selectedPlayerHex = selectionHex;

        if (celebration)
        {
            route.Clear();
            return;
        }

        if (currentHex == null || (enteredPhase && (kickoff || penalty)))
        {
            bool homeAttack = match.teamInAttack == MatchManager.TeamInAttack.Home;
            bool fromWest = (homeAttack ? match.homeTeamDirection : match.awayTeamDirection)
                == MatchManager.TeamAttackingDirection.LeftToRight;
            int side = penalty && ball.coordinates.x != 0 ? System.Math.Sign(ball.coordinates.x) : fromWest ? -1 : 1;
            var start = grid.GetHexCellAt(new Vector3Int(side * (penalty ? 14 : 4), 0, side * 6), false);
            if (start == null) return;
            currentHex = start;
            transform.position = Position(start);
            route.Clear();
            changed = true;
        }

        if (kickoff || penalty)
        {
            if (kickoff && entered)
            {
                var neighbor = OrderedNeighbors(currentHex, grid)
                    .FirstOrDefault(hex => LegalLanding(hex, players));
                if (neighbor != null)
                {
                    currentHex = neighbor;
                    transform.position = Position(neighbor);
                }
            }
            return;
        }

        if (state is MatchManager.GameState.HalfTime or MatchManager.GameState.MatchEnded
            or >= MatchManager.GameState.PenaltyShootoutOrderSelection and <= MatchManager.GameState.PenaltyShootoutComplete)
        {
            route.Clear();
            return;
        }

        HexCell anchor = ball;
        int actionRange = passKind == MatchManager.MatchActionKind.HighPass ? 3 : 0;
        if (passKind == MatchManager.MatchActionKind.LongBall && passTarget != null)
        {
            anchor = players.Where(player => player.isAttacker && player.GetCurrentHex() != null)
                .Select(player => player.GetCurrentHex())
                .OrderBy(hex => HexGridUtils.GetHexStepDistance(hex, passTarget))
                .ThenBy(hex => hex.coordinates.x).ThenBy(hex => hex.coordinates.z)
                .FirstOrDefault() ?? ball;
            actionRange = 5;
        }

        bool Qualifies(HexCell hex) => LegalLanding(hex, players) && hex != passTarget
            && (actionRange == 0
                ? IsBallDistanceValid(hex.coordinates, ball.coordinates, ball.isInFinalThird != 0)
                : HexGridUtils.GetHexStepDistance(hex, anchor) <= actionRange)
            && (selection == null || !grid.highlightedHexes.Contains(hex));

        bool selectionChangedReach = selection != null && grid.highlightedHexes.Contains(currentHex);
        if (changed || selectionChangedReach) replanAfterStep = true;
        if (replanAfterStep && route.Count == 0)
        {
            replanAfterStep = false;
            var path = FindRoute(currentHex, grid, Qualifies);
            routeMayCrossPlayers = path != null && path.Any(Occupied);
            if (path != null)
                foreach (var hex in path) route.Enqueue(hex);
        }

        if (route.Count == 0) return;
        var next = route.Peek();
        if ((route.Count == 1 && !Qualifies(next)) || (!routeMayCrossPlayers && Occupied(next)))
        {
            route.Clear();
            previousBall = null;
            return;
        }

        var destination = Position(next);
        transform.position = Vector3.MoveTowards(transform.position, destination, 4f * Time.deltaTime);
        if (transform.position != destination) return;
        currentHex = route.Dequeue();
        if (replanAfterStep && Qualifies(currentHex)) route.Clear();
    }

    private static (HexCell target, MatchManager.MatchActionKind kind) GetBallAction(MatchManager match)
    {
        if (match.shotManager?.isActivated == true)
            return (match.shotManager.targetHex, MatchManager.MatchActionKind.Shot);

        var header = match.movementPhaseManager?.headerManager;
        if (header?.isActivated == true && (header.CommittedHeaderPassTarget != null || header.headerAtGoalTarget != null))
            return (header.CommittedHeaderPassTarget ?? header.headerAtGoalTarget, MatchManager.MatchActionKind.Header);

        var throwIn = header?.outOfBoundsManager?.throwInManager;
        if (throwIn?.isActivated == true && throwIn.currentHeaderThrowTarget != null)
            return (throwIn.currentHeaderThrowTarget, MatchManager.MatchActionKind.Header);

        if (match.firstTimePassManager?.isActivated == true)
            return (match.firstTimePassManager.currentTargetHex, MatchManager.MatchActionKind.FirstTimePass);

        if (match.highPassManager?.isActivated == true || match.currentState == MatchManager.GameState.HighPass)
            return (match.highPassManager?.currentTargetHex, MatchManager.MatchActionKind.HighPass);

        if (match.longBallManager?.isActivated == true || match.currentState == MatchManager.GameState.LongBall)
            return (match.longBallManager?.currentTargetHex, MatchManager.MatchActionKind.LongBall);

        if (match.groundBallManager?.isActivated == true || match.currentState == MatchManager.GameState.StandardPass)
            return (match.groundBallManager?.currentTargetHex, MatchManager.MatchActionKind.StandardPass);

        return (null, MatchManager.MatchActionKind.None);
    }

    public static bool IsBallDistanceValid(Vector3Int candidate, Vector3Int ball, bool finalThird)
    {
        int distance = HexGridUtils.GetHexStepDistance(candidate, ball);
        return distance >= 7 && distance <= 12
            && (!finalThird || Mathf.Abs(candidate.x) < Mathf.Abs(ball.x));
    }

    private static bool LegalLanding(HexCell hex, IEnumerable<PlayerToken> players) =>
        IsInRefereeArea(hex) && !Occupied(hex)
        && players.All(player => player.GetCurrentHex() == null
            || HexGridUtils.GetHexStepDistance(hex, player.GetCurrentHex()) > 1);

    private static bool IsInRefereeArea(HexCell hex)
    {
        if (hex.isOutOfBounds || !IsInsideTouchlineBuffer(hex.coordinates)) return false;
        for (int x = -18; x <= 18; x += 36)
        for (int z = -12; z <= 12; z += 24)
            if (HexGridUtils.GetHexStepDistance(hex.coordinates, new Vector3Int(x, 0, z)) < 11)
                return false;
        return true;
    }

    public static bool IsInsideTouchlineBuffer(Vector3Int coordinates)
    {
        const int clearance = 3;
        // The odd-column offset puts the negative touchline one row lower.
        int negativeTouchline = coordinates.x % 2 == 0 ? -13 : -14;
        return Mathf.Abs(coordinates.x) <= 14
            && coordinates.z >= negativeTouchline + clearance
            && coordinates.z <= 13 - clearance;
    }

    private static bool Occupied(HexCell hex) => hex.isAttackOccupied || hex.isDefenseOccupied;

    private static Vector3 Position(HexCell hex) => hex.GetHexCenter() + Vector3.up * 0.2f;

    private static IEnumerable<HexCell> OrderedNeighbors(HexCell hex, HexGrid grid) =>
        hex.GetNeighbors(grid).Where(neighbor => neighbor != null)
            .OrderBy(neighbor => neighbor.coordinates.x).ThenBy(neighbor => neighbor.coordinates.z);

    public static IReadOnlyCollection<HexCell> FindRoute(HexCell start, HexGrid grid, System.Predicate<HexCell> qualifies)
    {
        return SearchRoute(start, grid, qualifies, restrictTransit: true, allowCrossingPlayers: false)
            ?? SearchRoute(start, grid, qualifies, restrictTransit: false, allowCrossingPlayers: false)
            ?? SearchRoute(start, grid, qualifies, restrictTransit: false, allowCrossingPlayers: true);
    }

    private static IReadOnlyCollection<HexCell> SearchRoute(
        HexCell start, HexGrid grid, System.Predicate<HexCell> qualifies, bool restrictTransit, bool allowCrossingPlayers)
    {
        var parents = new Dictionary<HexCell, HexCell> { [start] = null };
        var search = new Queue<HexCell>();
        search.Enqueue(start);
        while (search.Count > 0)
        {
            var hex = search.Dequeue();
            if (!Occupied(hex) && qualifies(hex))
            {
                var path = new Stack<HexCell>();
                for (; hex != start; hex = parents[hex]) path.Push(hex);
                return path;
            }

            foreach (var neighbor in OrderedNeighbors(hex, grid))
            {
                if (!neighbor.isOutOfBounds && (!restrictTransit || IsInRefereeArea(neighbor))
                    && (allowCrossingPlayers || !Occupied(neighbor)) && parents.TryAdd(neighbor, hex))
                    search.Enqueue(neighbor);
            }
        }

        return null;
    }
}
