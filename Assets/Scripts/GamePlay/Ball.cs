using UnityEngine;
using System.Collections;
// using System.Diagnostics;

public class Ball : MonoBehaviour
{
    [SerializeField]
    private HexCell currentCell;
    [SerializeField] private MeshRenderer ballRenderer;
    private HexCell targetCell;
    private int cellMotionVersion;
    // Includes pauses and the arrival frame: MoveToCell owns position until it clears its target.
    public bool IsCellMoveInProgress => targetCell != null;
    public bool isMoving = false;
    private bool isBallSelected = false;  // Track if the ball is selected
    public HexGrid hexGrid;  // Reference to HexGrid to access grid cells
    public GoalKeeperManager goalKeeperManager;
    [SerializeField] public float ballRadius = 0.6474f;
    // Ground-path geometry follows the rendered ball footprint, not the legacy
    // center-distance cutoff stored in ballRadius.
    public float PhysicalRadius
    {
        get
        {
            MeshFilter mesh = GetComponent<MeshFilter>();
            return mesh != null && mesh.sharedMesh != null
                ? mesh.sharedMesh.bounds.extents.x * Mathf.Abs(transform.lossyScale.x)
                : 0.175f;
        }
    }
    private bool playersInstantiated = false;  // New flag to track when players are ready
    public float groundHeightOffset = 0.2f;  // Height when ball is on the ground
    public float playerHeightOffset = 0.5f;  // Height when ball is on a player
    private MaterialPropertyBlock ballPropertyBlock;
    private HexCell committedGoalTarget;
    public HexCell CommittedGoalTarget=>committedGoalTarget;
    private Vector3 goalTargetBallPosition;

    public void HoldGoalTargetUntilBallMoves(HexCell goalTarget)
    {
        ClearCommittedGoalTarget();
        if (goalTarget == null) return;

        committedGoalTarget = goalTarget;
        goalTargetBallPosition = transform.position;
        committedGoalTarget.SetCommittedGoalTarget(true);
    }

    public void ClearCommittedGoalTarget()
    {
        if (committedGoalTarget != null)
        {
            committedGoalTarget.SetCommittedGoalTarget(false);
        }
        committedGoalTarget = null;
    }

    private void LateUpdate()=>RefreshGoalTargetPresentation();

    public void RefreshGoalTargetPresentation()
    {
        // Some aerial/save animations move the transform without setting isMoving.
        // Observe actual displacement so dice presentations and player moves keep the target.
        if (committedGoalTarget != null
            && (transform.position - goalTargetBallPosition).sqrMagnitude > 0.0000000001f)
        {
            ClearCommittedGoalTarget();
        }
    }

    private void Awake()
    {
        if (ballRenderer == null)
        {
            ballRenderer = GetComponent<MeshRenderer>();
        }
    }

    private void OnEnable()
    {
        if (MatchManager.Instance != null)
        {
            MatchManager.Instance.OnGameSettingsLoaded += ApplyConfiguredBallColor;
            ApplyConfiguredBallColor();
        }
    }

    private void OnDisable()
    {
        ClearCommittedGoalTarget();
        if (MatchManager.Instance != null)
        {
            MatchManager.Instance.OnGameSettingsLoaded -= ApplyConfiguredBallColor;
            MatchManager.Instance.OnPlayersInstantiated -= PlayersReady;
        }
    }

    IEnumerator Start()
    {
        // Wait until the grid is fully initialized
        yield return new WaitUntil(() => hexGrid != null && hexGrid.IsGridInitialized());
        // OnEnable may run before MatchManager.Awake creates the singleton.
        MatchManager.Instance.OnGameSettingsLoaded -= ApplyConfiguredBallColor;
        MatchManager.Instance.OnGameSettingsLoaded += ApplyConfiguredBallColor;
        ApplyConfiguredBallColor();
        // Subscribe to the event to know when players are instantiated
        MatchManager.Instance.OnPlayersInstantiated += PlayersReady;  // Subscribe to event

        // Wait for the players to be instantiated
        yield return new WaitUntil(() => playersInstantiated);
        // Now the grid is initialized, place the ball at the initial hex
        HexCell startingHex = hexGrid.GetHexCellAt(new Vector3Int(0, 0, 0));

        if (startingHex != null)
        {
            MatchManager.Instance?.BeginGameplayEventLoggingSuppression();
            try
            {
                PlaceAtCell(startingHex);
            }
            finally
            {
                MatchManager.Instance?.EndGameplayEventLoggingSuppression();
            }

            Debug.Log("Ball placed at initial hex: " + startingHex.coordinates);
        }
        else
        {
            Debug.LogError("Starting hex is null!");
        }
        AdjustBallHeightBasedOnOccupancy();
        if (!CounterAttack.Online.OnlineRoomSession.IsGuest)
            MatchManager.Instance?.RecordInitialSetupSnapshot();
    }

    // This method is called when players are ready
    private void PlayersReady()
    {
        playersInstantiated = true;  // Set the flag to true when players are ready
    }

    internal void ApplyConfiguredBallColor()
    {
        if (ballRenderer == null)
        {
            ballRenderer = GetComponent<MeshRenderer>();
        }

        if (ballRenderer == null)
        {
            return;
        }

        string configuredColor = MatchManager.Instance?.gameData?.gameSettings?.ballColor;
        Color ballColor = ResolveBallColor(configuredColor);

        ballPropertyBlock ??= new MaterialPropertyBlock();
        ballRenderer.GetPropertyBlock(ballPropertyBlock);
        ballPropertyBlock.SetColor("_Color", ballColor);
        ballPropertyBlock.SetColor("_BaseColor", ballColor);
        ballRenderer.SetPropertyBlock(ballPropertyBlock);
    }

    internal static Color ResolveBallColor(string configuredColor)
    {
        if (string.IsNullOrWhiteSpace(configuredColor))
        {
            return Color.white;
        }

        switch (configuredColor.Trim().ToLowerInvariant())
        {
            case "orange":
                return new Color32(230, 121, 36, 255);
            case "yellow":
                return new Color32(235, 214, 58, 255);
            case "white":
            default:
                return new Color32(244, 246, 250, 255);
        }
    }

    // Adjust the ball height based on player occupancy
    public void AdjustBallHeightBasedOnOccupancy()
    {
        if (currentCell == null)
        {
            return; // No current cell to check
        }

        transform.position = GetVisualPositionForCell(currentCell);
        // Debug.Log("Ball position adjusted to: " + yOffset);

    }

    public void PlaceAtCell(HexCell cell)
    {
        if (cell == null)
        {
            Debug.LogError("Trying to place the ball at a null hex!");
            return;
        }

        HexCell previousCell = currentCell;
        currentCell = cell;  // Set the current hex to the given cell
        // transform.position = cell.GetHexCenter();  // Place at the center of the hex
        AdjustBallHeightBasedOnOccupancy();
        goalKeeperManager?.NotifyBallPosition(currentCell);
        MatchManager.Instance?.RecordBallMove(previousCell, currentCell, "place_at_cell");
    }

    private void SkipToNextCheck(Vector3 target, float speed, int penaltyBox) => GameClock.SkipAhead(
        GameClock.SecondsUntil(transform.position, target, speed, position => hexGrid.CheckPenaltyBox(position) != penaltyBox));

    public IEnumerator MoveToCell(HexCell newHex, int? roll = null, bool allowGKBoxMove = true, bool stopAfterGKBoxMove = false, System.Func<bool> continuationIsCurrent = null)
    {
        if (newHex == null)
        {
            Debug.LogError("Target Hex is null in MoveToCell!");
            yield break;
        }
        // Check if target is out-of-bounds
        bool isOutOfBounds = newHex.isOutOfBounds;
        // Adjust speed based on shot roll
        float baseSpeed = 3.0f;  // Default ball speed
        float speedMultiplier = 3.5f;  // Scaling factor for shot power influence
        float adjustedSpeed = roll.HasValue ? baseSpeed + (roll.Value * speedMultiplier) : baseSpeed;

        if (continuationIsCurrent != null && !continuationIsCurrent()) yield break;
        int motionVersion = ++cellMotionVersion;
        HexCell startCell = currentCell;
        targetCell = newHex;
        isMoving = true;
        Vector3 targetPosition = GetVisualPositionForCell(targetCell);
        int previousPenaltyBoxStatus = hexGrid.CheckPenaltyBox(transform.position);
        bool isFromGoal = GetCurrentHex().isInGoal != 0;
        // Move smoothly towards the target cell
        while (isMoving)
        {
            if (!IsCellMotionCurrent(motionVersion, continuationIsCurrent)) yield break;
            float step = adjustedSpeed * Time.deltaTime;
            transform.position = Vector3.MoveTowards(transform.position, targetPosition, step);
            bool reachedTarget = Vector3.Distance(transform.position, targetPosition) < 0.001f;
            if (reachedTarget)
            {
                // The arrival snap can itself cross the box line. Assess the
                // final position before stopping, so frame timing cannot skip it.
                transform.position = targetPosition;
            }
            // ✅ Detect transition into penalty box
            int currentPenaltyBoxStatus = hexGrid.CheckPenaltyBox(transform.position);
            if (previousPenaltyBoxStatus == 0 && currentPenaltyBoxStatus != 0)
            {
                Debug.Log("⚽ Ball just entered the penalty box! Checking if GK should move.");
                Vector3Int currentHexCoords = hexGrid.WorldToHexCoords(transform.position);
                HexCell currentHex = hexGrid.GetHexCellAt(currentHexCoords);
                if (currentHex == null)
                {
                    Debug.LogError("Ball is in an invalid hex cell!");
                    yield break;
                }
                // ✅ Check if GK should move
                if (
                    allowGKBoxMove
                    && roll == null // this is not called from Shot Manager
                    && !isFromGoal
                    && goalKeeperManager.ShouldGKMoveForPenaltyBox(currentPenaltyBoxStatus, currentHex) // check if we're eligible for move
                )
                {
                    Debug.Log("🛑 GK move triggered! Pausing ball.");
                    isMoving = false;
                    // ✅ Store paused position before GK move
                    Vector3 pausedPosition = transform.position;
                    HexCell pausedHex = currentHex;
                    yield return StartCoroutine(goalKeeperManager.HandleGKFreeMove());
                    if (!IsCellMotionCurrent(motionVersion, continuationIsCurrent)) yield break;
                    // ✅ Restore ball's paused position after GK move
                    transform.position = pausedPosition;
                    if (stopAfterGKBoxMove)
                    {
                        currentCell = pausedHex;
                        targetCell = null;
                        yield break;
                    }
                    isMoving = true; // Resume movement
                }
            }
            else if (previousPenaltyBoxStatus != 0 && currentPenaltyBoxStatus == 0)
            {
                goalKeeperManager?.NotifyBallPosition(null);
            }
            // Update previous status
            previousPenaltyBoxStatus = currentPenaltyBoxStatus;
            // Check if the ball has reached the target
            if (reachedTarget)
            {
                isMoving = false;  // Stop the movement
            }
            else if (GameClock.IsStepped) SkipToNextCheck(targetPosition, adjustedSpeed, currentPenaltyBoxStatus);

            yield return null;  // Wait for the next frame
        }
        if (!IsCellMotionCurrent(motionVersion, continuationIsCurrent)) yield break;
        currentCell = targetCell;  // Update current cell
        goalKeeperManager?.NotifyBallPosition(currentCell);
        MatchManager.Instance?.RecordBallMove(startCell, currentCell, "move_to_cell", roll);
        targetCell = null;         // Clear target cell
    }

    private bool IsCellMotionCurrent(int version, System.Func<bool> continuationIsCurrent)
    {
        if (version != cellMotionVersion) return false;
        if (continuationIsCurrent == null || continuationIsCurrent()) return true;
        // Only the motion that still owns these fields may clear them.
        isMoving = false;
        targetCell = null;
        return false;
    }

    public float CalculateMoveDuration(HexCell newHex, int? roll = null)
    {
        if (newHex == null)
        {
            return 0f;
        }

        float baseSpeed = 3.0f;
        float speedMultiplier = 3.5f;
        float adjustedSpeed = roll.HasValue ? baseSpeed + (roll.Value * speedMultiplier) : baseSpeed;
        if (adjustedSpeed <= 0f)
        {
            return 0f;
        }

        return Vector3.Distance(transform.position, GetVisualPositionForCell(newHex)) / adjustedSpeed;
    }

    public HexCell GetCurrentHex()
    {
        return currentCell;
    }
    
    public HexCell SetCurrentHex(HexCell newHex)
    {
        HexCell previousCell = currentCell;
        currentCell = newHex;
        goalKeeperManager?.NotifyBallPosition(currentCell);
        MatchManager.Instance?.RecordBallMove(previousCell, currentCell, "set_current_hex");
        return currentCell;
    }

    private void OnMouseDown()
    {
        if (!isBallSelected)
        {
            // Debug.Log("Ball selected! Now click on a hex to move it.");
            isBallSelected = true;  // Mark ball as selected when clicked
        }
    }

    public bool IsBallSelected()
    {
        return isBallSelected;
    }

    public void SelectBall()
    {
        isBallSelected = true;
    }
    
    public void DeselectBall()
    {
        isBallSelected = false;
    }

    private Vector3 GetVisualPositionForCell(HexCell cell)
    {
        if (cell == null)
        {
            return transform.position;
        }

        float yOffset = (cell.GetOccupyingToken() != null || cell.isAttackOccupied || cell.isDefenseOccupied)
            ? playerHeightOffset
            : groundHeightOffset;

        Vector3 cellCenter = cell.GetHexCenter();
        return new Vector3(cellCenter.x, cellCenter.y + yOffset, cellCenter.z);
    }

}
