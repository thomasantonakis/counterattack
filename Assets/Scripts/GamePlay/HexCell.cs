using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using TMPro;  // Import TextMeshPro namespace

[ExecuteInEditMode]
public class HexCell : MonoBehaviour
{
    private static readonly Color AvailablePlayerColor = new(0.18f, 0.83f, 1f, 1f);
    private static readonly int MainColorProperty = Shader.PropertyToID("_MainColor");
    private static readonly int BorderColorProperty = Shader.PropertyToID("_BorderColor");
    private static readonly int ColorProperty = Shader.PropertyToID("_Color");
    private static readonly int BaseColorProperty = Shader.PropertyToID("_BaseColor");
    private const bool DefaultShowOccupancyHighlights = false;
    private static bool globalShowOccupancyHighlights = DefaultShowOccupancyHighlights;
    private static bool isPropagatingOccupancyHighlightSetting;

    public Vector3Int coordinates;
    public float hexRadius;
    public bool isKickOff = false;
    public bool isOutOfBounds = false;
    public int isInPenaltyBox = 0; // -1 Left, 0 No, 1 Right
    public int isInFinalThird = 0; // -1 Left, 0 No, 1 Right
    public int isInGoal = 0; // -1 Left, 0 No, 1 Right
    public bool isDifficultShotPosition = false;
    public int isInCircle = 0; // -1 Left, 0 No, 1 Right, 5 Center
    public bool isDark = false;
    [Header("Occupancy Highlighting")]
    [Tooltip("When enabled, occupied hexes are tinted green/red. When disabled, occupancy flags still work but occupied hexes keep the pitch color unless a temporary gameplay highlight is applied.")]
    public bool showOccupancyHighlights = false;
    public bool isDefenseOccupied = false;
    public bool isAttackOccupied = false;
    public TextMeshPro coordinatesText;  // Reference for the TextMeshPro
    public Renderer hexRenderer;
    public Color originalColor;
    [SerializeField] private Material hexBorderMaterial;
    [SerializeField] private Renderer fillRenderer;
    [SerializeField] private Material fillMaterial;
    [SerializeField, Range(0.85f, 0.99f)] private float fillScale = 0.96f;
    [SerializeField] private Color hoverColor = new Color(0.1f, 0.6f, 0.1f, 1f);
    public PlayerToken occupyingToken;
    public bool CanShootFrom = false; // Displayed in Inspector
    public bool CanHeadFrom = false; // Displayed in Inspector
    [Header("Goal Distance Cache")]
    public int DistanceToLeftGoal = int.MaxValue;
    public int DistanceToRightGoal = int.MaxValue;
    [SerializeField] private List<HexCell> dangerousTacklingPositionsAttackingLeft = new List<HexCell>();
    [SerializeField] private List<HexCell> dangerousTacklingPositionsAttackingRight = new List<HexCell>();
    [System.NonSerialized] public Dictionary<HexCell, List<HexCell>> ShootingPaths; // Dictionary of shooting paths
    [System.NonSerialized] public Dictionary<HexCell, List<HexCell>> HeadingPaths; // Dictionary of heading paths
    private Renderer borderRenderer;
    private bool renderersInitialized;
    private Color? requestedBorderColor;
    private string currentHighlightReason;
    private float currentHighlightDarkness;
    public string HighlightReason=>currentHighlightReason;
    public float HighlightDarkness=>currentHighlightDarkness;
    public bool IsCommittedGoalTarget=>isCommittedGoalTarget;
    private bool isCommittedGoalTarget;
    private float goalTargetOriginalHeight;
    private bool hasInitializedOccupancyHighlightInstance;
    private bool lastKnownShowOccupancyHighlights = DefaultShowOccupancyHighlights;

    void Awake()
    {
        InitializeOccupancyHighlightSetting();
        borderRenderer = GetComponent<MeshRenderer>();
        if (borderRenderer == null)
        {
            Debug.LogError("HexCell MeshRenderer is missing! Check this cell's prefab or components.");
            return;
        }

        if (hexBorderMaterial != null && borderRenderer.sharedMaterial != hexBorderMaterial)
        {
            borderRenderer.sharedMaterial = hexBorderMaterial;
        }

        if (fillRenderer == null)
        {
            fillRenderer = ResolveFillRenderer();
        }

        hexRenderer = fillRenderer != null ? fillRenderer : borderRenderer;

        if (fillMaterial != null && hexRenderer.sharedMaterial != fillMaterial)
        {
            hexRenderer.sharedMaterial = fillMaterial;
        }

        ApplyFillScale();
        renderersInitialized=true;
        if(requestedBorderColor.HasValue)SetBorderColor(requestedBorderColor.Value);
        RefreshOccupancyHighlightDisplay();
    }

    private void OnEnable()
    {
        InitializeOccupancyHighlightSetting();
    }

    private void Update()
    {
        DetectOccupancyHighlightToggleChange();
    }

    private void OnValidate()
    {
        if (!isPropagatingOccupancyHighlightSetting
            && hasInitializedOccupancyHighlightInstance
            && showOccupancyHighlights != lastKnownShowOccupancyHighlights)
        {
            SetGlobalOccupancyHighlightsVisible(showOccupancyHighlights);
        }

        if (fillRenderer == null)
        {
            fillRenderer = ResolveFillRenderer();
        }

        ApplyFillScale();
    }

    private void InitializeOccupancyHighlightSetting()
    {
        showOccupancyHighlights = globalShowOccupancyHighlights;
        lastKnownShowOccupancyHighlights = showOccupancyHighlights;
        hasInitializedOccupancyHighlightInstance = true;
        RefreshOccupancyHighlightDisplay();
    }

    private void DetectOccupancyHighlightToggleChange()
    {
        if (!hasInitializedOccupancyHighlightInstance)
        {
            InitializeOccupancyHighlightSetting();
            return;
        }

        if (isPropagatingOccupancyHighlightSetting)
        {
            lastKnownShowOccupancyHighlights = showOccupancyHighlights;
            return;
        }

        if (showOccupancyHighlights != lastKnownShowOccupancyHighlights)
        {
            SetGlobalOccupancyHighlightsVisible(showOccupancyHighlights);
        }
    }

    public void SetOccupancyHighlightsVisible(bool visible)
    {
        SetGlobalOccupancyHighlightsVisible(visible);
    }

    public static void SetGlobalOccupancyHighlightsVisible(bool visible)
    {
        globalShowOccupancyHighlights = visible;

        HexCell[] cells = FindObjectsByType<HexCell>(FindObjectsInactive.Include);
        isPropagatingOccupancyHighlightSetting = true;
        try
        {
            foreach (HexCell cell in cells)
            {
                if (cell == null)
                {
                    continue;
                }

                cell.showOccupancyHighlights = visible;
                cell.lastKnownShowOccupancyHighlights = visible;
                cell.hasInitializedOccupancyHighlightInstance = true;
                cell.RefreshOccupancyHighlightDisplay();
            }
        }
        finally
        {
            isPropagatingOccupancyHighlightSetting = false;
        }
    }

    public void InitializeHex(Color initialColor)
    {
        if (hexRenderer == null)
        {
            Debug.LogError("HexCell MeshRenderer is still missing during InitializeHex! Initialization skipped for this cell.");
            return;  // Exit if no MeshRenderer is found
        }
        // Set the original color and apply it to the hex
        originalColor = initialColor;
        ApplyHexFillColor(originalColor);
        RefreshOccupancyHighlightDisplay();
    }

    public void SetBorderColor(Color borderColor)
    {
        requestedBorderColor=borderColor;
        if(Application.isPlaying && !renderersInitialized)return;
        if (borderRenderer == null)
        {
            borderRenderer = GetComponent<MeshRenderer>();
        }

        if (borderRenderer == null)
        {
            return;
        }

        Material runtimeMaterial = borderRenderer.material;

        if (runtimeMaterial.HasProperty(MainColorProperty))
        {
            runtimeMaterial.SetColor(MainColorProperty, borderColor);
        }

        if (runtimeMaterial.HasProperty(BorderColorProperty))
        {
            runtimeMaterial.SetColor(BorderColorProperty, borderColor);
        }

        if (runtimeMaterial.HasProperty(ColorProperty))
        {
            runtimeMaterial.SetColor(ColorProperty, borderColor);
        }

        if (runtimeMaterial.HasProperty(BaseColorProperty))
        {
            runtimeMaterial.SetColor(BaseColorProperty, borderColor);
        }

        runtimeMaterial.color = borderColor;
    }

    public void SetCoordinates(int x, int z)
    {
        coordinates = new Vector3Int(x, 0, z);
        if (coordinatesText != null) 
        {
            coordinatesText.text = $"{x}, {z}";  // Set the text to display the coordinates
        }
    }
    
    public void SetCommittedGoalTarget(bool committed)
    {
        if (isCommittedGoalTarget == committed) return;

        isCommittedGoalTarget = committed;
        Vector3 position = transform.position;
        if (committed)
        {
            goalTargetOriginalHeight = position.y;
            position.y = Mathf.Max(position.y, 0.03f);
        }
        else
        {
            position.y = goalTargetOriginalHeight;
        }
        transform.position = position;
        ResetHighlight();
    }

    private (float OriginalHeight, string Reason, float Darkness)? raisedGoalTargetPreview;
    internal bool IsRaisedGoalTarget => raisedGoalTargetPreview.HasValue;

    internal (string Reason, float Darkness) BasePreviewHighlight => raisedGoalTargetPreview is { } preview
        ? (preview.Reason, preview.Darkness)
        : (HighlightReason, HighlightDarkness);

    internal void HighlightRaisedGoalTarget(string reason, float minimumHeight, float darkness = 0, string hoverReason = null)
    {
        var position = transform.position;
        raisedGoalTargetPreview = (raisedGoalTargetPreview?.OriginalHeight ?? position.y, reason, darkness);
        position.y = Mathf.Max(position.y, minimumHeight);
        transform.position = position;
        HighlightHex(hoverReason ?? reason, darkness);
    }

    internal void ClearRaisedGoalTarget()
    {
        if (raisedGoalTargetPreview is not { } preview) return;
        var position = transform.position;
        position.y = preview.OriginalHeight;
        transform.position = position;
        raisedGoalTargetPreview = null;
    }

    public void HighlightHex(string reason, float darkness = 0)
    {
        if (hexRenderer == null)
        {
            Debug.LogError($"Hex {coordinates} is missing a renderer. Cannot highlight.");
            return;
        }
        // if (
        //     isInGoal != 0 && transform.position.y == 0
        //     // TODO: if we are in a proper state (Attackig MP, Reposition, Shot, Header at GOAL)
        // )
        // {
        //     transform.position += Vector3.up * 0.03f; // Put it back.
        // }
        // Define your color logic
        Color colorToApply = Color.white; // Default to white

        // Apply the color to the hex based on the reason
        // Debug.Log($"Highlighting hex {name} for reason: {reason}");
        currentHighlightReason = reason;
        currentHighlightDarkness = darkness;
        switch (reason)
        {
            case "hover":
                colorToApply = hoverColor != default ? hoverColor : originalColor * 0.5f;  // Darken the hex on hover
                break;
            case "passTarget":
            case "passTargetCommitted":
            case "ballPath":
            case "dangerousPass":
                colorToApply = PassPreviewFill(reason);
                break;
            case "FreeKickSelectedMoveHover":
                colorToApply = new Color(1f, 0.55f, 0f, 1f);
                break;
            case "ShotSaveHex":
                colorToApply = new Color(1f, 0.48f, 0.05f, 1f);
                break;
            case "ShotTargetHover":
                colorToApply = new Color(1f, 0.48f, 0.05f, 1f);
                break;
            case "impossiblePass":
                colorToApply = Color.magenta * 0.5f;  // Use the provided color for the ball path
                break;
            case "highPass":
                colorToApply = Color.blue;
                break;
            case "longPass":
                colorToApply = Color.blue * 3f;
                break;
            case "longPassDifficult":
                colorToApply = Color.blue * 2f;
                break;
            case "isDefenseOccupied":
                colorToApply = ShouldShowOccupancyHighlights() ? Color.red : originalColor;
                break;
            case "isAttackOccupied":
                colorToApply = ShouldShowOccupancyHighlights() ? Color.green : originalColor;
                break;
            case "PaceAvailable":
                colorToApply = Color.yellow;
                break;
            case "MovementDestinationHover":
                colorToApply = new Color(1f, 0.48f, 0.05f, 1f);
                break;
            case "PaceRisk":
            case "DangerousTackle":
                colorToApply = new Color(0.66f, 0.23f, 1f, 1f);
                break;
            case "PaceRiskHover":
                colorToApply = new Color(1f, 0.48f, 0.05f, 1f);
                break;
            case "MovementGoal":
                colorToApply = Color.white;
                break;
            case "HeaderTargetFree":
                colorToApply = Color.yellow;
                break;
            case "HeaderTargetRisk":
            case "HeaderTargetHover":
                colorToApply = new Color(1f, 0.48f, 0.05f, 1f);
                break;
            case "ReachOverlayAttacker":
                colorToApply = AvailablePlayerColor;
                break;
            case "ReachOverlayDefender":
                colorToApply = new Color(1f, 0.55f, 0.12f, 1f);
                break;
            case "ReachOverlayDribblerSafe":
                colorToApply = new Color(0.18f, 1f, 0.45f, 1f);
                break;
            case "DefenderZOI":
                colorToApply = Color.yellow * 0.5f;
                break;
            case "reposition":
                colorToApply = Color.gray;// * 0.5f;
                break;
            case "nutmeggableDef":
                colorToApply = new Color(51, 204, 242);// * 0.5f;
                break;
            case "CanShootFrom":
                colorToApply = darkness > 0 ? Color.white / darkness : Color.white;// * 0.5f;
                break;
            // Add other cases if needed
            default:
                colorToApply = originalColor;  // Reset to original color if no valid reason
                break;
        }
        ApplyHexFillColor(colorToApply);
        // // Apply the color to the hex based on the reason
        // hexRenderer.material.color = reason switch
        // {
        //   "hover" => originalColor * 0.5f,// Darken the hex on hover
        //   "ballPath" => Color.blue,// Use the provided color for the ball path
        //   "dangerousPass" => Color.magenta,// Use the provided color for the ball path
        //   "impossiblePass" => Color.magenta * 0.5f,// Use the provided color for the ball path
        //   "longPass" => Color.blue * 3f,
        //   "longPassDifficult" => Color.blue * 2f,
        //   "isDefenseOccupied" => Color.red,
        //   "isAttackOccupied" => Color.green,
        //   // Add other cases if needed
        //   _ => originalColor,// Reset to original color if no valid reason
        // };
    }

    public void ResetHighlight()
    {
        if (hexRenderer == null)
        {
            return;
        }
        currentHighlightReason = null;
        currentHighlightDarkness = 0;
        // if (isInGoal != 0 && transform.position.y > 0)
        // {
        //    transform.position -= Vector3.up * 0.03f; // Put it back.
        // }
        // If the hex is defense-occupied, reset it to red, else reset to the original color
        if (ShouldShowOccupancyHighlights() && isDefenseOccupied)
        {
            ApplyHexFillColor(Color.red);
        }
        else if (ShouldShowOccupancyHighlights() && isAttackOccupied)
        {
            ApplyHexFillColor(Color.green);
        }
        else
        {
            ApplyHexFillColor(originalColor);  // Reset to either light or dark green
        }
    }

    private bool ShouldShowOccupancyHighlights()
    {
        return globalShowOccupancyHighlights;
    }

    private void RefreshOccupancyHighlightDisplay()
    {
        if (!string.IsNullOrEmpty(currentHighlightReason)
            && currentHighlightReason != "isAttackOccupied"
            && currentHighlightReason != "isDefenseOccupied")
        {
            return;
        }

        ResetHighlight();
    }

    private bool localGoalHover;
    private Color currentFillColor;

    internal void SetLocalGoalHover(bool visible)
    {
        if (localGoalHover == visible) return;
        localGoalHover = visible;
        ApplyHexFillColor(currentFillColor);
    }

    private bool remoteGoalHover;

    internal void SetRemoteGoalHover(bool visible)
    {
        if (remoteGoalHover == visible) return;
        remoteGoalHover = visible;
        ApplyHexFillColor(currentFillColor);
    }

    private string localPassPreviewReason;
    private string onlineShotPathHover;
    private bool movementAvailable;

    internal void SetMovementAvailable(bool visible)
    {
        if (movementAvailable == visible) return;
        movementAvailable = visible;
        ApplyHexFillColor(currentFillColor);
    }

    internal void SetOnlineShotPathHover(string reason)
    {
        if (onlineShotPathHover == reason) return;
        onlineShotPathHover = reason;
        ApplyHexFillColor(currentFillColor);
    }

    internal void SetLocalPassPreview(string reason)
    {
        if (localPassPreviewReason == reason) return;
        localPassPreviewReason = reason;
        ApplyHexFillColor(currentFillColor);
    }

    private static Color PassPreviewFill(string reason) => reason switch
    {
        "passTarget" => Color.yellow,
        "passTargetCommitted" => new Color(1f, 0.55f, 0f, 1f),
        "dangerousPass" => Color.magenta,
        _ => Color.blue
    };

    private void ApplyHexFillColor(Color fillColor)
    {
        if (hexRenderer == null)
        {
            return;
        }

        currentFillColor = fillColor;
        // Target selection survives path, challenge, and goalkeeper highlight cleanup.
        if (isCommittedGoalTarget || localGoalHover || remoteGoalHover)
        {
            fillColor = new Color(1f, 0.48f, 0.05f, 1f);
        }
        else if (IsRaisedGoalTarget)
        {
            fillColor = currentHighlightReason is "ShotTargetHover" or "MovementDestinationHover"
                ? new Color(1f, 0.48f, 0.05f, 1f) : Color.white;
        }
        else if (localPassPreviewReason != null && currentHighlightReason != "passTargetCommitted")
        {
            fillColor = PassPreviewFill(localPassPreviewReason);
        }
        else if (onlineShotPathHover != null)
        {
            fillColor = PassPreviewFill(onlineShotPathHover);
        }
        else if (movementAvailable && currentHighlightReason is null or "hover" or "isAttackOccupied" or "isDefenseOccupied")
        {
            fillColor = AvailablePlayerColor;
        }

        Material runtimeMaterial = Application.isPlaying ? hexRenderer.material : hexRenderer.sharedMaterial;
        if (runtimeMaterial == null) return;

        // Preview highlights must not instantiate or modify scene materials.
        if (!Application.isPlaying)
        {
            var properties = new MaterialPropertyBlock();
            hexRenderer.GetPropertyBlock(properties);
            if (runtimeMaterial.HasProperty(ColorProperty)) properties.SetColor(ColorProperty, fillColor);
            if (runtimeMaterial.HasProperty(BaseColorProperty)) properties.SetColor(BaseColorProperty, fillColor);
            hexRenderer.SetPropertyBlock(properties);
            return;
        }

        if (runtimeMaterial.HasProperty(ColorProperty))
        {
            runtimeMaterial.SetColor(ColorProperty, fillColor);
        }

        if (runtimeMaterial.HasProperty(BaseColorProperty))
        {
            runtimeMaterial.SetColor(BaseColorProperty, fillColor);
        }

        runtimeMaterial.color = fillColor;
    }

    private Renderer ResolveFillRenderer()
    {
        Transform fillTransform = transform.Find("Fill");
        return fillTransform != null ? fillTransform.GetComponent<MeshRenderer>() : null;
    }

    private void ApplyFillScale()
    {
        if (fillRenderer == null)
        {
            return;
        }

        fillScale = Mathf.Clamp(fillScale, 0.85f, 0.99f);
        fillRenderer.transform.localScale = new Vector3(fillScale, 1f, fillScale);
    }

    public Vector3[] GetHexCorners()
    {
        // [0] SE
        // [1] E
        // [2] NE
        // [3] NW
        // [4] W
        // [5] SW
        Vector3[] corners = new Vector3[6];
        float radius = 0.5f;  // Adjust this based on your hex tile size

        // Adjust the angle for the 90-degree rotation applied in CreateCell
        Quaternion rotation = Quaternion.Euler(0, 90, 0);  // Apply 90 degrees rotation on Y-axis

        for (int i = 0; i < 6; i++)
        {
            // Calculate the angle for each corner (flat-topped hexagon)
            float angle_deg = 60 * i + 30;  // Offset by 30 degrees for flat-topped hexes
            float angle_rad = Mathf.Deg2Rad * angle_deg;  // Convert degrees to radians

            // Calculate each corner's position relative to the hex's center (x, z)
            Vector3 corner = new Vector3(
                radius * Mathf.Cos(angle_rad),  // X component
                transform.position.y,           // Y component stays the same
                radius * Mathf.Sin(angle_rad)   // Z component
            );

            // Apply the rotation to each corner
            corners[i] = transform.position + rotation * corner;  // Apply rotation and add to hex's center position

            // Log each corner for debugging
            // Debug.Log($"Hex ({coordinates.x}, {coordinates.z}) - Corner [{i}] found at ({corners[i].x}, {corners[i].y}, {corners[i].z})");
        }
        return corners;
    }

    public Vector3[] GetHexEdgeMidpoints()
    {
        // [0] SW
        // [1] NW
        // [2] N
        // [3] NE
        // [4] SE
        // [5] S
        Vector3[] corners = GetHexCorners();  // First, calculate the corners
        Vector3[] midpoints = new Vector3[6];  // Array to store the midpoints of the 6 edges

        for (int i = 0; i < 6; i++)
        {
            // Get the next corner index (wrap around for the last corner)
            int nextCornerIndex = (i + 1) % 6;

            // Calculate the midpoint between corner i and the next corner
            midpoints[i] = (corners[i] + corners[nextCornerIndex]) / 2;

            // Log each midpoint for debugging
            // Debug.Log($"Hex ({coordinates.x}, {coordinates.z}) - Edge midpoint [{i}] found at ({midpoints[i].x}, {midpoints[i].y}, {midpoints[i].z})");
        }

        return midpoints;
    }

    public Vector3 GetHexCenter()
    {
        // The center of the hex is simply its current position
        Vector3 center = transform.position;

        // Log the center for debugging purposes
        // Debug.Log($"Hex ({coordinates.x}, {coordinates.z}) - Center found at ({center.x}, {center.y}, {center.z})");

        return center;
    }

    // Directions for odd and even columns
    private static readonly Vector2Int[] evenColumnDirections = new Vector2Int[]
    {
        new Vector2Int(0, -1),  // South
        new Vector2Int(-1, -1), // Southwest
        new Vector2Int(-1, 0),  // Northwest
        new Vector2Int(0, 1),    // North
        new Vector2Int(1, 0),   // Northeast
        new Vector2Int(1, -1)  // Southeast
    };

    private static readonly Vector2Int[] oddColumnDirections = new Vector2Int[]
    {
        new Vector2Int(0, -1),  // South
        new Vector2Int(-1, 0),  // Southwest
        new Vector2Int(-1, 1),  // Northwest
        new Vector2Int(0, 1),    // North
        new Vector2Int(1, 1),   // Northeast
        new Vector2Int(1, 0)   // Southeast
    };

    // Function to return the proper direction set based on the x coordinate (even or odd)
    public Vector2Int[] GetDirectionVectors()
    {
        // Return the appropriate direction vectors based on the x coordinate
        return (coordinates.x % 2 == 0) ? evenColumnDirections : oddColumnDirections;
    }

    private HexCell[] neighborCache;

    /// <summary>The playable neighbours in direction order. The array is shared: do not change it.</summary>
    public HexCell[] GetNeighbors(HexGrid grid)
    {
        if (grid?.cells == null) return System.Array.Empty<HexCell>();
        HexCell[,] cells = grid.cells;
        Vector2Int[] directions = GetDirectionVectors();
        int column = coordinates.x + grid.GridWidth / 2, row = coordinates.z + grid.GridHeight / 2;
        int columns = cells.GetLength(0), rows = cells.GetLength(1);
        HexCell[] cached = neighborCache;
        int count = 0;
        bool unchanged = cached != null;
        for (int i = 0; i < directions.Length; i++)
        {
            int x = column + directions[i].x, z = row + directions[i].y;
            if (x < 0 || x >= columns || z < 0 || z >= rows) continue;
            HexCell neighbor = cells[x, z];
            if (neighbor is null || neighbor.isOutOfBounds && neighbor.isInGoal == 0) continue;
            if (unchanged && (count >= cached.Length || !ReferenceEquals(cached[count], neighbor))) unchanged = false;
            NeighborBuffer[count++] = neighbor;
        }
        if (unchanged && count == cached.Length) return cached;
        neighborCache = new HexCell[count];
        System.Array.Copy(NeighborBuffer, neighborCache, count);
        return neighborCache;
    }

    private static readonly HexCell[] NeighborBuffer = new HexCell[6];

    public PlayerToken GetOccupyingToken()
    {
        return occupyingToken;
    }

    public void ResetDangerousTacklingPositions()
    {
        dangerousTacklingPositionsAttackingLeft.Clear();
        dangerousTacklingPositionsAttackingRight.Clear();
    }

    public void AddDangerousTacklingPosition(MatchManager.TeamAttackingDirection attackingDirection, HexCell tacklingHex)
    {
        if (tacklingHex == null)
        {
            return;
        }

        List<HexCell> targetList = GetDangerousTacklingPositions(attackingDirection);
        if (!targetList.Contains(tacklingHex))
        {
            targetList.Add(tacklingHex);
        }
    }

    public bool IsDangerousTacklingPosition(MatchManager.TeamAttackingDirection attackingDirection, HexCell tacklingHex)
    {
        return tacklingHex != null && GetDangerousTacklingPositions(attackingDirection).Contains(tacklingHex);
    }

    public int GetDistanceToAttackingGoal(MatchManager.TeamAttackingDirection attackingDirection)
    {
        return attackingDirection == MatchManager.TeamAttackingDirection.LeftToRight
            ? DistanceToRightGoal
            : DistanceToLeftGoal;
    }

    private List<HexCell> GetDangerousTacklingPositions(MatchManager.TeamAttackingDirection attackingDirection)
    {
        return attackingDirection == MatchManager.TeamAttackingDirection.LeftToRight
            ? dangerousTacklingPositionsAttackingRight
            : dangerousTacklingPositionsAttackingLeft;
    }

}
