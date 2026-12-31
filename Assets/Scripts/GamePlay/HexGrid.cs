using UnityEngine;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using System; // Now it will recognize JsonConvert

public class HexGrid : MonoBehaviour
{
    private const float HexWidth = 1f;
    private const float HexHeight = 0.866f;
    private const float HexCornerRadius = 0.5f;
    private const string ShootingPathsResource = "shootingpaths/shootingPaths";
    private const string HeadingPathsResource = "shootingpaths/headingPaths";
#if UNITY_EDITOR
    private const string ShootingPathsAssetPath = "Assets/Resources/shootingpaths/shootingPaths.json";
    private const string HeadingPathsAssetPath = "Assets/Resources/shootingpaths/headingPaths.json";
#endif
    private bool gridInitialized = false;  // Track if the grid is fully created
    private int width = 50;  // Covers x -25..24 so full-distance OOB rolls from either touchline still land on a known hex.
    private int height = 38; // Covers z -19..18 for full-distance OOB rolls from the top/bottom pitch edges.
    public Vector3 gridCenter = new Vector3(0, 0, 0);  // Center of your grid
    float hexRadius = 0.5f;
    [SerializeField] private HexCell hexCellPrefab; // Reference to the hex cell prefab
    // Straight ground paths depend only on the fixed hex positions. Previews ask for the same ones thousands of times.
    internal readonly Dictionary<(HexCell[,] cells, int from, int to, float radius), HexCell[]> groundPaths = new();
    internal const int GroundPathLimit = 50000;
    [System.NonSerialized] public HexCell[,] cells;  // 2D array to hold the cells
    [Header("Pitch Palette")]
    [SerializeField] private Color clearLightColor = new Color(0.2f, 0.8f, 0.2f);
    [SerializeField] private Color clearDarkColor = new Color(0f / 255f, 129f / 255f, 56f / 255f, 1f);
    [SerializeField] private Color snowLightColor = new Color(0.82f, 0.84f, 0.86f, 1f);
    [SerializeField] private Color snowDarkColor = new Color(0.58f, 0.6f, 0.63f, 1f);
    private Color lightColor;
    private Color darkColor;
    private Color borderColor;
    private Dictionary<HexCell, Dictionary<HexCell, List<HexCell>>> shootingPaths = new Dictionary<HexCell, Dictionary<HexCell, List<HexCell>>>();
    private Dictionary<HexCell, Dictionary<HexCell, List<HexCell>>> headingPaths = new Dictionary<HexCell, Dictionary<HexCell, List<HexCell>>>();
    public List<HexCell> highlightedHexes = new List<HexCell>();
    private HashSet<HexCell> movementAvailability = new();
    private HashSet<HexCell> nextMovementAvailability = new();

    internal void ShowMovementAvailability(IEnumerable<HexCell> available)
    {
        if (available != null)
            foreach (var hex in available)
                if (hex != null) nextMovementAvailability.Add(hex);

        foreach (var hex in movementAvailability)
            if (hex != null && !nextMovementAvailability.Contains(hex)) hex.SetMovementAvailable(false);
        foreach (var hex in nextMovementAvailability)
            if (!movementAvailability.Contains(hex)) hex.SetMovementAvailable(true);

        (movementAvailability, nextMovementAvailability) = (nextMovementAvailability, movementAvailability);
        nextMovementAvailability.Clear();
    }
    [Header("Dependencies")]
    public Ball ball;
    public GroundBallManager groundBallManager;
    private MatchManager matchManager;

    public int GridWidth => width;
    public int GridHeight => height;
    public float HexRadius => hexRadius;
    public Color CurrentBorderColor => borderColor;
    

    private void Start()
    {
        ApplyPaletteForWeather("Clear");
        BindMatchManager();
        ApplyWeatherPaletteFromLoadedSettings();

        if (cells == null)
        {
            // Initialize the cells array with the correct dimensions
            cells = new HexCell[width, height];
            Debug.Log("HexGrid initialized. Creating grid...");
            CreateGrid();  // Generate the grid
        }

        InitializePrecomputedGameplayCaches();
        // HighlightShootingHexes();
        // Debug.Log($"Thomas Log: {GetHexCellAt(new Vector3Int(12, 0, 0)).GetHexCenter()}");
        // Debug.Log($"Thomas Log: {GetHexCellAt(new Vector3Int(19, 0, -4)).GetHexCenter()}");
        // float zNE183 = GetHexCellAt(new Vector3Int(18, 0, 3)).GetHexCorners()[2].z;
        // Debug.Log($"zNE183: {zNE183}");
        // float zSE18_3 = GetHexCellAt(new Vector3Int(18, 0, -3)).GetHexCorners()[0].z;
        // Debug.Log($"zSE18_3: {zSE18_3}");
        // Debug.Log($"Thomas Log: {GetHexCellAt(new Vector3Int(2, 0, 0)).GetHexCorners()[1]}");
        // Debug.Log($"Thomas Log: {GetHexCellAt(new Vector3Int(2, 0, 0)).GetHexCorners()[2]}");
        // Debug.Log($"Thomas Log: {GetHexCellAt(new Vector3Int(2, 0, 0)).GetHexCorners()[3]}");
        // Debug.Log($"Thomas Log: {GetHexCellAt(new Vector3Int(2, 0, 0)).GetHexCorners()[4]}");
        // Debug.Log($"Thomas Log: {GetHexCellAt(new Vector3Int(2, 0, 0)).GetHexCorners()[5]}");
        // InitializePlayers(10, 10);
        // TestWorldToHex();
        
    }

    private void OnEnable()
    {
        BindMatchManager();
    }

    private void OnDisable()
    {
        if (matchManager != null)
        {
            matchManager.OnGameSettingsLoaded -= HandleGameSettingsLoaded;
        }
    }
    

    void Update()
    {
        DetectHexUnderMouse();
    }

    private void BindMatchManager()
    {
        MatchManager resolvedMatchManager = MatchManager.Instance ?? FindAnyObjectByType<MatchManager>();
        if (resolvedMatchManager == null || resolvedMatchManager == matchManager)
        {
            return;
        }

        if (matchManager != null)
        {
            matchManager.OnGameSettingsLoaded -= HandleGameSettingsLoaded;
        }

        matchManager = resolvedMatchManager;
        matchManager.OnGameSettingsLoaded -= HandleGameSettingsLoaded;
        matchManager.OnGameSettingsLoaded += HandleGameSettingsLoaded;
    }

    private void HandleGameSettingsLoaded()
    {
        ApplyWeatherPaletteFromLoadedSettings();
    }

    private void ApplyWeatherPaletteFromLoadedSettings()
    {
        string weather = matchManager?.gameData?.gameSettings?.weatherConditions;
        if (string.IsNullOrWhiteSpace(weather))
        {
            return;
        }

        ApplyPaletteForWeather(weather);
        RefreshExistingCellColors();
    }

    private void ApplyPaletteForWeather(string weather)
    {
        string normalizedWeather = weather?.Trim().ToLowerInvariant() ?? "clear";

        switch (normalizedWeather)
        {
            case "rain":
            case "rainy":
                // Swap the clear palette so the board feels darker and damp without changing the border shell.
                lightColor = clearDarkColor;
                darkColor = clearLightColor;
                break;
            case "snow":
            case "snowy":
                lightColor = snowLightColor;
                darkColor = snowDarkColor;
                break;
            default:
                lightColor = clearLightColor;
                darkColor = clearDarkColor;
                break;
        }
        borderColor=darkColor;
    }

    private void RefreshExistingCellColors()
    {
        if (cells == null)
        {
            return;
        }

        foreach (HexCell cell in cells)
        {
            if (cell == null)
            {
                continue;
            }

            cell.SetBorderColor(borderColor);
            cell.originalColor = GetBaseHexColor(cell);
            cell.ResetHighlight();
        }
    }

    private Color GetBaseHexColor(HexCell cell)
    {
        return cell != null && cell.isDark ? darkColor : lightColor;
    }

    void CreateGrid(List<GameObject> createdObjects = null)
    {
        for (int z = -height / 2; z < height / 2; z++)
        {
            for (int x = -width / 2; x < width / 2; x++)
            {
                CreateCell(x, z, createdObjects);
            }
        }
        Debug.Log("HexGrid created with dimensions: " + width + "x" + height);
        gridInitialized = true;  // Mark the grid as initialized
    }

    public bool IsGridInitialized()
    {
        return gridInitialized;
    }

    public void BindAuthoredOnlineCells(IEnumerable<HexCell> authored)
    {
        var bound=new HexCell[width,height];int count=0;
        foreach(var cell in authored)
        {
            if(cell==null)throw new ArgumentException("An authored online cell is missing");
            int x=cell.coordinates.x+width/2,z=cell.coordinates.z+height/2;
            if(x<0 || x>=width || z<0 || z>=height || bound[x,z]!=null)throw new ArgumentException("Authored online cells must cover unique in-range coordinates");
            bound[x,z]=cell;cell.occupyingToken=null;cell.isAttackOccupied=cell.isDefenseOccupied=false;count++;
        }
        if(count!=width*height)throw new ArgumentException("Authored online pitch is incomplete");
        cells=bound;gridInitialized=true;BindMatchManager();ApplyWeatherPaletteFromLoadedSettings();InitializePrecomputedGameplayCaches();
    }

    void CreateCell(int x, int z, List<GameObject> createdObjects = null)
    {
        Vector3 position = GetHexCenterForCoordinates(new Vector3Int(x, 0, z));

        // Instantiate the hex cell at the calculated position
        HexCell cell = Instantiate(hexCellPrefab, position, Quaternion.identity, transform);
        cell.coordinates = new Vector3Int(x, 0, z);
        cell.name = $"HexCell [{x}, {z}]";  // Assign the name to the GameObject
        createdObjects?.Add(cell.gameObject);
        // Assign the layer to the GameObject
        cell.gameObject.layer = LayerMask.NameToLayer("HexGrid");
        // Assign dark hex status here
        if (ShouldBeDarkHex(x, z))
        {
            cell.isDark = true;
        }
        // Apply either lightColor or darkColor when initializing the hex
        cell.InitializeHex(GetBaseHexColor(cell));
        cell.SetBorderColor(borderColor);
        // Check array bounds and log the creation of each cell
        int arrayX = x + width / 2;
        int arrayZ = z + height / 2;
        if (arrayX >= 0 && arrayX < width && arrayZ >= 0 && arrayZ < height)
        {
            cells[arrayX, arrayZ] = cell;
            // Debug.Log($"HexCell created at array position [{arrayX}, {arrayZ}] with world position {position}");
        }
        else
        {
            Debug.LogError($"Invalid position for HexCell [{x}, {z}] with array index [{arrayX}, {arrayZ}]");
        }

        // Store the cell in the array (with proper offset to account for negative coordinates)
        // cells[x + width / 2, z + height / 2] = cell; 

        // Rotate the hex tile by 90 degrees to make it flat-topped
        cell.transform.rotation = Quaternion.Euler(0, 90, 0);  // Rotate 90 degrees to make it flat-topped

        AssignHexFeatures(cell);
    }

    void AssignHexFeatures(HexCell cell)
    {
        int x = cell.coordinates.x;
        int z = cell.coordinates.z;

        // Example: Kick off Hex in the middle
        if (x == 0 && z == 0 )
        {
            cell.isKickOff = true;
        }

        // Example: Set out of bounds on the edges
        if ( x > 18 || x < -18 || ((x % 2 == 0) ? z >= 13 || z <= -13 : z >= 13 || z < -13 ))
        {
            cell.isOutOfBounds = true;
        }

        bool isPenaltyBoxColumn = Mathf.Abs(x) >= 12 && Mathf.Abs(x) <= 18;
        bool isPenaltyBoxRow = x % 2 == 0
            ? z >= -7 && z <= 7
            : z >= -8 && z <= 7;
        if (isPenaltyBoxColumn && isPenaltyBoxRow && x > 0)
        {
            cell.isInPenaltyBox = 1;
        }
        if (isPenaltyBoxColumn && isPenaltyBoxRow && x < 0)
        {
            cell.isInPenaltyBox = -1;
        }

        // Example: Set final thirds
        if ( x <= 18 && x >= 8 && ((x % 2 == 0) ? (z < 13 && z > -13) : (z < 13 && z >= -13)))
        {
            cell.isInFinalThird = 1;
        }
        if (x >= -18 && x <= -8 && ((x % 2 == 0) ? (z < 13 && z > -13) : (z < 13 && z >= -13)))
        {
            cell.isInFinalThird = -1;
        }

        // Example: Set difficult shot positions (arbitrary, near the corners)
        if ((x == -18 || x == 18) && (z >= 6 || z <= -6) ||
            (x == -17 || x == 17) && (z >= 8 || z <= -9) ||
            (x == -16 || x == 16) && (z >= 10 || z <= -10) ||
            (x == -15 || x == 15) && (z >= 11 || z <= -11) ||
            (x == -14 || x == 14) && (z >= 12 || z <= -12))
        {
            cell.isDifficultShotPosition = true;
        }
        if (
            ( x == 0 && z >= -3 && z <= 3) ||
            (( x == 1 || x == -1) && z >= -3 && z <= 2) ||
            (( x == 2 || x == -2) && z >= -2 && z <= 2) ||
            (( x == 3 || x == -3) && z >= -2 && z <= 1)
        )
        {
            cell.isInCircle = 5;
        }
        if (
            ( x == 12 && z >= -3 && z <= 3) ||
            ( x == 11 && z >= -2 && z <= 1) ||
            ( x == 10 && z >= -1 && z <= 1) 
        )
        {
            cell.isInCircle = 1;
        }
        if (
            ( x == -12 && z >= -3 && z <= 3) ||
            ( x == -11 && z >= -2 && z <= 1) ||
            ( x == -10 && z >= -1 && z <= 1) 
        )
        {
            cell.isInCircle = -1;
        }

        if (Mathf.Abs(cell.coordinates.x) == 19 && cell.coordinates.z >= -4 && cell.coordinates.z <= 3)
        {
            if (cell.coordinates.x > 0)
            {
                cell.isInGoal = 1;
            }
            else
            {
                cell.isInGoal = -1;
            }
        }

        // Debug to visually differentiate hexes in Unity (optional)
        // else if (cell.isKickOff) cell.GetComponent<Renderer>().material.color = Color.red;
        // else if (cell.isOutOfBounds) cell.GetComponent<Renderer>().material.color = Color.blue;
        // else if (cell.isDifficultShotPosition) cell.GetComponent<Renderer>().material.color = Color.magenta;
        // else if (cell.isInPenaltyBox) cell.GetComponent<Renderer>().material.color = Color.yellow;
        // else if (cell.isInFinalThird) cell.GetComponent<Renderer>().material.color = Color.green;
    }

    private void CalculateGoalDistanceAndDangerousTackleCaches()
    {
        List<HexCell> inboundHexes = GetAllCells()
            .Where(hex => hex != null && !hex.isOutOfBounds)
            .ToList();
        List<HexCell> leftGoalHexes = GetAllCells()
            .Where(hex => hex != null && hex.isInGoal == -1)
            .ToList();
        List<HexCell> rightGoalHexes = GetAllCells()
            .Where(hex => hex != null && hex.isInGoal == 1)
            .ToList();

        foreach (HexCell hex in GetAllCells())
        {
            if (hex == null)
            {
                continue;
            }

            hex.DistanceToLeftGoal = CalculateMinimumGoalDistance(hex, leftGoalHexes);
            hex.DistanceToRightGoal = CalculateMinimumGoalDistance(hex, rightGoalHexes);
            hex.ResetDangerousTacklingPositions();
        }

        foreach (HexCell dribblerHex in inboundHexes)
        {
            CalculateDangerousTacklingPositionsForDirection(dribblerHex, MatchManager.TeamAttackingDirection.LeftToRight);
            CalculateDangerousTacklingPositionsForDirection(dribblerHex, MatchManager.TeamAttackingDirection.RightToLeft);
        }

        Debug.Log("Finished calculating goal distances and dangerous tackling positions.");
    }

    private IEnumerable<HexCell> GetAllCells()
    {
        foreach (HexCell cell in cells)
        {
            yield return cell;
        }
    }

    private static int CalculateMinimumGoalDistance(HexCell hex, List<HexCell> goalHexes)
    {
        if (hex == null || goalHexes == null || goalHexes.Count == 0)
        {
            return int.MaxValue;
        }

        int minimumDistance = int.MaxValue;
        foreach (HexCell goalHex in goalHexes)
        {
            if (goalHex == null)
            {
                continue;
            }

            int distance = HexGridUtils.GetHexStepDistance(hex, goalHex);
            if (distance < minimumDistance)
            {
                minimumDistance = distance;
            }
        }

        return minimumDistance;
    }

    private void CalculateDangerousTacklingPositionsForDirection(
        HexCell dribblerHex,
        MatchManager.TeamAttackingDirection attackingDirection)
    {
        int dribblerGoalDistance = dribblerHex.GetDistanceToAttackingGoal(attackingDirection);
        if (dribblerGoalDistance == int.MaxValue)
        {
            return;
        }

        foreach (HexCell tacklingHex in dribblerHex.GetNeighbors(this))
        {
            if (!IsInboundPlayableHex(tacklingHex))
            {
                continue;
            }

            int optimalRepositionDistance = int.MaxValue;
            foreach (HexCell finalHex in tacklingHex.GetNeighbors(this))
            {
                if (finalHex == dribblerHex || !IsInboundPlayableHex(finalHex))
                {
                    continue;
                }

                int finalDistance = finalHex.GetDistanceToAttackingGoal(attackingDirection);
                if (finalDistance < optimalRepositionDistance)
                {
                    optimalRepositionDistance = finalDistance;
                }
            }

            if (optimalRepositionDistance >= dribblerGoalDistance)
            {
                dribblerHex.AddDangerousTacklingPosition(attackingDirection, tacklingHex);
            }
        }
    }

    private static bool IsInboundPlayableHex(HexCell hex)
    {
        return hex != null && !hex.isOutOfBounds && hex.isInGoal == 0;
    }
    
    private bool ShouldBeDarkHex(int x, int z)
    {
        // Define your logic to determine which hexes should be dark
        return (x % 2 == 0) ? (z % 3 == 0) : ((z+2) % 3 == 0);  // Example: every other hex is dark
    }

    public Vector3 GetHexCenterForCoordinates(Vector3Int coords)
    {
        float zOffset = (coords.x % 2 == 0) ? 0f : HexHeight / 2f;
        Vector3 localPosition = new Vector3(coords.x * 0.75f * HexWidth, 0f, coords.z * HexHeight + zOffset);
        return transform.TransformPoint(localPosition);
    }

    public Vector3[] GetHexCornersForCoordinates(Vector3Int coords)
    {
        Vector3 center = GetHexCenterForCoordinates(coords);
        Vector3[] corners = new Vector3[6];
        Quaternion rotation = transform.rotation * Quaternion.Euler(0f, 90f, 0f);

        for (int i = 0; i < 6; i++)
        {
            float angle_deg = 60 * i + 30;
            float angle_rad = Mathf.Deg2Rad * angle_deg;
            Vector3 cornerOffset = new Vector3(
                HexCornerRadius * Mathf.Cos(angle_rad),
                0f,
                HexCornerRadius * Mathf.Sin(angle_rad)
            );
            corners[i] = center + rotation * cornerOffset;
        }

        return corners;
    }

    public Vector3[] GetHexEdgeMidpointsForCoordinates(Vector3Int coords)
    {
        Vector3[] corners = GetHexCornersForCoordinates(coords);
        Vector3[] midpoints = new Vector3[6];

        for (int i = 0; i < 6; i++)
        {
            int nextCornerIndex = (i + 1) % 6;
            midpoints[i] = (corners[i] + corners[nextCornerIndex]) / 2f;
        }

        return midpoints;
    }
    
    public HexCell GetHexCellAt(Vector3Int coords, bool logErrorIfOutOfBounds = true)
    {
        int x = coords.x + width / 2;  // Offset to positive index
        int z = coords.z + height / 2; // Offset to positive index
        // Ensure the coordinates are within bounds of the grid
        if (x >= 0 && x < width && z >= 0 && z < height)
        {
            if (cells[x, z] == null)
            {
                if (logErrorIfOutOfBounds)
                {
                    Debug.LogError($"HexCell is null at [{x}, {z}]");
                }
            }
            return cells[x, z];
        }
        if (logErrorIfOutOfBounds)
        {
            Debug.LogError($"Requested HexCell is out of bounds at [{coords.x}, {coords.z}]");
        }
        return null;  // Return null if out of bounds
    }

    public Vector3Int WorldToHexCoords(Vector3 worldPos)
    {
        float hexWidth = 1f;  // Width of a hexagon
        float hexHeight = 0.866f * hexWidth;  // sqrt(3)/2 * width
        float columnSpacing = 0.75f * hexWidth;  // Distance between centers of adjacent columns

        // Estimate x (column index)
        int estimatedX = Mathf.RoundToInt(worldPos.x / columnSpacing);

        // Determine stagger offset (odd/even column shift)
        float zOffset = (estimatedX % 2 == 0) ? 0f : hexHeight / 2f;

        // Estimate z (row index) with stagger correction
        int estimatedZ = Mathf.RoundToInt((worldPos.z - zOffset) / hexHeight);

        // Get closest matching hex cell from HexGrid
        HexCell closestHex = GetHexCellAt(new Vector3Int(estimatedX, 0, estimatedZ), false);
        if (closestHex != null)
        {
            return closestHex.coordinates;
        }

        Debug.LogWarning($"World position {worldPos} does not map cleanly to a hex cell.");
        return new Vector3Int(estimatedX, 0, estimatedZ);
    }

    public static List<HexCell> GetHexesInRange(HexGrid hexGrid, HexCell startHex, int range)
    {
        List<HexCell> hexesInRange = new List<HexCell>();
        if (hexGrid?.cells == null || startHex == null || range < 0) return hexesInRange;
        Vector3Int start = HexGridUtils.OffsetToCube(startHex.coordinates.x, startHex.coordinates.z);
        int columns = hexGrid.cells.GetLength(0);
        int rows = hexGrid.cells.GetLength(1);
        int minX = -hexGrid.width / 2;
        int maxX = minX + columns - 1;
        int minZ = -hexGrid.height / 2;
        int maxZ = minZ + rows - 1;
        // Clip the cube-coordinate range before looking up any cells. Even a
        // long pass near a corner never asks for coordinates outside the grid.
        for (int dx = Mathf.Max(-range, minX - start.x); dx <= Mathf.Min(range, maxX - start.x); dx++)
        {
            int column = start.x + dx;
            int rowOrigin = start.z - dx + (column - (column & 1)) / 2;
            int firstY = Mathf.Max(Mathf.Max(-range, -dx - range), rowOrigin - maxZ);
            int lastY = Mathf.Min(Mathf.Min(range, -dx + range), rowOrigin - minZ);
            for (int dy = firstY; dy <= lastY; dy++)
            {
                HexCell hex = hexGrid.cells[column - minX, rowOrigin - dy - minZ];
                if (hex != null) hexesInRange.Add(hex);
            }
        }
        return hexesInRange;
    }

    public List<HexCell> GetDefenderHexes()
    {
        List<HexCell> defenderHexes = new List<HexCell>();
        // Loop through all hex cells in the grid
        foreach (HexCell cell in cells)
        {
            if (cell is not null && cell.isDefenseOccupied)
            {
                defenderHexes.Add(cell);
            }
        }

        return defenderHexes;
    }

    public List<PlayerToken> GetDefenders()
    {
        List<PlayerToken> defenderTokens = new List<PlayerToken>();
        List<HexCell> defenderHexes = GetDefenderHexes();
        // Loop through all hex cells in the grid
        foreach (HexCell cell in defenderHexes)
        {
            PlayerToken token  = cell.GetOccupyingToken();
            if (token != null)
            {
                defenderTokens.Add(token);
            }
        }
        return defenderTokens;
    }

    public List<PlayerToken> GetAttackers()
    {
        List<PlayerToken> attackerTokens = new List<PlayerToken>();
        foreach (HexCell cell in GetAttackerHexes())
        {
            PlayerToken token = cell.GetOccupyingToken();
            if (token != null)
            {
                attackerTokens.Add(token);
            }
        }

        return attackerTokens;
    }
    
    public List<HexCell> GetAttackerHexes()
    {
        List<HexCell> attackerHexes = new List<HexCell>();
        // Loop through all hex cells in the grid
        foreach (HexCell cell in cells)
        {
            if (cell is not null && cell.isAttackOccupied)
            {
                attackerHexes.Add(cell);
            }
        }
        return attackerHexes;
    }

    public List<HexCell> GetDefenderNeighbors(List<HexCell> defenderHexes)
    {

        List<HexCell> defenderNeighbors = new List<HexCell>();

        foreach (HexCell defenderHex in defenderHexes)
        {
            HexCell[] neighbors = defenderHex.GetNeighbors(this);  // Assuming GetNeighbors already works
            foreach (HexCell neighbor in neighbors)
            {
                if (neighbor != null && !defenderNeighbors.Contains(neighbor) && !neighbor.isOutOfBounds)
                {
                    defenderNeighbors.Add(neighbor);
                }
            }
        }
        return defenderNeighbors;
    }

    public List<HexCell> GetAttackerHexesinRange(List<HexCell> attackerHexes, int range)
    {
        List<HexCell> hexesInRangeofAttackers = new List<HexCell>();

        foreach (HexCell attackerHex in attackerHexes)
        {
            List<HexCell> rangeOfAttackerHex = GetHexesInRange(this, attackerHex, range);
            foreach (HexCell rangeHex in rangeOfAttackerHex) // get me a more meaningful name to iterate on
            {
                if (rangeHex != null && !hexesInRangeofAttackers.Contains(rangeHex) && !rangeHex.isOutOfBounds)
                {
                    hexesInRangeofAttackers.Add(rangeHex);
                }
            }
        }
        return hexesInRangeofAttackers;
    }

    public bool IsPassDangerous(List<HexCell> pathHexes, List<HexCell> defenderNeighbors, bool isGk = false)
    {
        // Check if any of the path hexes are in the defender's ZOI (neighbors)
        foreach (HexCell pathHex in pathHexes)
        {
            if (isGk && pathHex != pathHexes.Last()) continue;  // Skip checking for GK
            if (defenderNeighbors.Contains(pathHex) && !pathHex.isAttackOccupied)
            {
                // Debug.Log($"Hex {pathHex.coordinates} is within a defender's ZOI, making the pass dangerous.");
                return true;
            }
        }
        return false;
    }
    
    public void ClearHighlightedHexes()
    {
        foreach (HexCell hex in highlightedHexes)
        {
            if (hex == null) continue;
            hex.ClearRaisedGoalTarget();
            hex.ResetHighlight();
        }
        highlightedHexes.Clear();  // Clear the list after resetting
    }
    
    void DetectHexUnderMouse()
    {
        // TODO: replace with hoveredToken from GIM
        // Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        // RaycastHit hit;

        // if (Physics.Raycast(ray, out hit))
        // {
        //     HexCell hoveredHex = hit.collider.GetComponent<HexCell>();
        //     if (hoveredHex != null && hoveredHex != lastHoveredHex)
        //     {
        //         if (lastHoveredHex != null)
        //         {
        //             lastHoveredHex.ResetHighlight();
        //         }
        //         if (hoveredHex != null 
        //             && MatchManager.Instance.currentState == MatchManager.GameState.StandardPassAttempt
        //             && MatchManager.Instance.difficulty_level == 1
        //         )
        //         {
        //             // HighlightGroundPathToHex(hoveredHex);
        //             var (isValid, isDangerous, pathHexes) = groundBallManager.ValidateGroundPassPath(hoveredHex, 11); // Use GameInputManager logic
        //             if (isValid)
        //             {
        //                 ClearHighlightedHexes();
        //                 groundBallManager.HighlightValidGroundPassPath(pathHexes, isDangerous); // Highlight based on danger
        //             }
        //         }
        //     }
        //     else
        //     {
        //         if (lastHoveredHex != null)
        //         {
        //             lastHoveredHex.ResetHighlight();
        //             lastHoveredHex = null;
        //         }
        //     }
        // }
    }

    // This method returns a list of valid movement hexes within the given range
    public List<HexCell> GetValidMovementHexes(HexCell startHex, int range)
    {
        List<HexCell> validHexes = new List<HexCell>();

        // Loop through all hexes in the grid to find valid hexes
        foreach (HexCell hex in cells)
        {
            int distance = HexGridUtils.GetHexStepDistance(startHex, hex);
            if (distance <= range && !hex.isAttackOccupied && !hex.isDefenseOccupied)
            {
                validHexes.Add(hex);
            }
        }
        return validHexes;
    }

    public int CheckPenaltyBox(Vector3 position)
    {
        // Ignore y component
        Vector2 pos2D = new Vector2(position.x, position.z);

        // Define the left penalty box bounds
        Vector2 leftMin = new Vector2(
            GetHexCellAt(new Vector3Int(-18, 0, -7)).GetHexCorners()[5].x,
            GetHexCellAt(new Vector3Int(-18, 0, -7)).GetHexCorners()[5].z
        );
        Vector2 leftMax = new Vector2(
            GetHexCellAt(new Vector3Int(-12, 0, 7)).GetHexEdgeMidpoints()[2].x,
            GetHexCellAt(new Vector3Int(-12, 0, 7)).GetHexEdgeMidpoints()[2].z
        );

        // Define the right penalty box bounds
        Vector2 rightMin = new Vector2(
            GetHexCellAt(new Vector3Int(12, 0, -7)).GetHexEdgeMidpoints()[5].x,
            GetHexCellAt(new Vector3Int(12, 0, -7)).GetHexEdgeMidpoints()[5].z
        );
        Vector2 rightMax = new Vector2(
            GetHexCellAt(new Vector3Int(18, 0, 7)).GetHexCorners()[2].x,
            GetHexCellAt(new Vector3Int(18, 0, 7)).GetHexCorners()[2].z
        );

        // Check if position is within left penalty box
        if (pos2D.x >= leftMin.x && pos2D.x <= leftMax.x && pos2D.y >= leftMin.y && pos2D.y <= leftMax.y)
        {
            return -1; // Left penalty box
        }

        // Check if position is within right penalty box
        if (pos2D.x >= rightMin.x && pos2D.x <= rightMax.x && pos2D.y >= rightMin.y && pos2D.y <= rightMax.y)
        {
            return 1; // Right penalty box
        }

        return 0; // Neither penalty box
    }

    public void CalculateShootingPaths(string shotOrHead)
    {
        List<HexCell> allHexes = new List<HexCell>();
        int rows = cells.GetLength(0); // Assuming cells is a 2D array
        int cols = cells.GetLength(1);

        for (int x = 0; x < rows; x++)
        {
            for (int z = 0; z < cols; z++)
            {
                HexCell cell = cells[x, z];
                if (cell != null) // Ensure cell exists
                {
                    allHexes.Add(cell);
                }
            }
        }
        // List<HexCell> allHexes = cells(); // All hexes on the grid
        List<HexCell> canShootToHexes = allHexes.Where(hex => Mathf.Abs(hex.coordinates.x) == 19 && hex.coordinates.z >= -4 && hex.coordinates.z <= 3).ToList();
        // Debug.Log($"Can shoot to {canShootToHexes.Count} hexes.");
        List<HexCell> potentialCanShootFromHexes = allHexes.Where(hex => Mathf.Abs(hex.coordinates.x) >= 8 && !hex.isOutOfBounds).ToList();
        // List<HexCell> potentialCanShootFromHexes = new List<HexCell>
        // {
        //   GetHexCellAt(new Vector3Int(12, 0, 0)),
        //   GetHexCellAt(new Vector3Int(12, 0, 6)),
        //   GetHexCellAt(new Vector3Int(12, 0, -6))
        //   // GetHexCellAt(new Vector3Int(16, 0, -12))
        // };

        // Outer dictionary: CanShootFrom -> (CanShootTo -> Path)
        if (shotOrHead == "shot") shootingPaths = new Dictionary<HexCell, Dictionary<HexCell, List<HexCell>>>();
        else headingPaths = new Dictionary<HexCell, Dictionary<HexCell, List<HexCell>>>();

        foreach (HexCell fromHex in potentialCanShootFromHexes)
        {
            foreach (HexCell toHex in canShootToHexes)
            {
                if (fromHex.coordinates.x * toHex.coordinates.x < 0) 
                {
                    Debug.Log($"Skipping {fromHex.coordinates} to {toHex.coordinates} because they are on opposite sides of the field.");
                    continue;
                }
                int distance = HexGridUtils.GetHexStepDistance(fromHex, toHex);
                Debug.Log($"Distance from {fromHex.coordinates} to {toHex.coordinates}: {distance}");
                if (shotOrHead == "shot")
                {
                    if (distance > 11) 
                    {
                        Debug.Log($"Distance from {fromHex.coordinates} to {toHex.coordinates} is too far: {distance}");
                        continue;
                    }
                }
                else
                {
                    if (distance > 6) 
                    {
                        Debug.Log($"Distance from {fromHex.coordinates} to {toHex.coordinates} is too far: {distance}");
                        continue;
                    }
                }

                // The ball center must cross the goal line between or exactly at a post.
                // The visual disc may overlap a post; it does not change goal eligibility.
                if (!IsCenterlineWithinGoalMouth(fromHex, toHex))
                {
                    continue;
                }

                // Calculate the path using the ball's radius
                List<HexCell> path = groundBallManager.CalculateThickPath(fromHex, toHex, ball.PhysicalRadius);
                if (path == null || path.Count == 0)
                {
                    Debug.Log($"No path found from {fromHex.coordinates} to {toHex.coordinates}.");
                    continue;
                }
                if (shotOrHead == "shot")
                {
                    // Store the result in the dictionary
                    if (!shootingPaths.ContainsKey(fromHex))
                    {
                        shootingPaths[fromHex] = new Dictionary<HexCell, List<HexCell>>();
                    }
                    shootingPaths[fromHex][toHex] = path;

                    // Mark the "from" hex as a valid shooting origin
                    fromHex.CanShootFrom = true;
                    // Debug.Log($"Shooting path found from {fromHex.coordinates} to {toHex.coordinates}.");
                }
                else
                {
                    // Store the result in the dictionary
                    if (!headingPaths.ContainsKey(fromHex))
                    {
                        headingPaths[fromHex] = new Dictionary<HexCell, List<HexCell>>();
                    }
                    headingPaths[fromHex][toHex] = path;

                    // Mark the "from" hex as a valid shooting origin
                    fromHex.CanHeadFrom = true;
                    // Debug.Log($"Shooting path found from {fromHex.coordinates} to {toHex.coordinates}.");
                }
            }
            if (fromHex.CanShootFrom && shotOrHead == "shot")
            {
                Debug.Log($"Finished calculating shooting paths from {fromHex.coordinates}, found {shootingPaths[fromHex].Count()} possible targets");
            }
            else
            {
                Debug.Log($"Finished calculating shooting paths from {fromHex.coordinates}, without finding ANY possible targets");
            }
            if (fromHex.CanHeadFrom && shotOrHead != "shot")
            {
                Debug.Log($"Finished calculating heading paths from {fromHex.coordinates}, found {headingPaths[fromHex].Count()} possible targets");
            }
            else
            {
                Debug.Log($"Finished calculating heading paths from {fromHex.coordinates}, without finding ANY possible targets");
            }
        }
        Debug.Log("Shooting / Heading paths calculated!");
    }

    private void AssignShootingPathsToHexes()
    {
        // These flags and dictionaries are derived from the shipped JSON on every
        // Room load; never depend on stale serialized values or a prior rebuild.
        if (cells != null)
            foreach (HexCell cell in cells)
                if (cell != null)
                {
                    cell.CanShootFrom = false;
                    cell.CanHeadFrom = false;
                    cell.ShootingPaths = null;
                    cell.HeadingPaths = null;
                }
        if (shootingPaths == null)
        {
            Debug.LogError("shootingPaths is null! Ensure CalculateShootingPaths is called before this.");
            return;
        }
        foreach (var fromHex in shootingPaths.Keys)
        {
            if (fromHex == null)
            {
                Debug.LogWarning("Found null fromHex in shootingPaths keys.");
                continue; // Skip null keys
            }

            fromHex.CanShootFrom = true; // Assign CanShootFrom to true

            foreach (var toHex in shootingPaths[fromHex].Keys)
            {
                if (toHex == null)
                {
                    Debug.LogWarning($"Null toHex found in shootingPaths for {fromHex.coordinates}");
                    continue; // Skip null values
                }

                // Assign the dictionary of CanShootTo paths
                if (fromHex.ShootingPaths == null)
                {
                    // Debug.Log($"There was no ShootingPaths in fromHex: {fromHex.coordinates}");
                    fromHex.ShootingPaths = new Dictionary<HexCell, List<HexCell>>();
                }

                fromHex.ShootingPaths[toHex] = shootingPaths[fromHex][toHex];
            }
        }
        Debug.Log("Finished Assigning CanShootFrom and CanShootTo paths.");

        if (headingPaths == null)
        {
            Debug.LogError("headingPaths is null! Ensure CalculateheadingPaths is called before this.");
            return;
        }

        foreach (var fromHex in headingPaths.Keys)
        {
            if (fromHex == null)
            {
                Debug.LogWarning("Found null fromHex in headingPaths keys.");
                continue; // Skip null keys
            }

            fromHex.CanHeadFrom = true; // Assign CanShootFrom to true

            foreach (var toHex in headingPaths[fromHex].Keys)
            {
                if (toHex == null)
                {
                    Debug.LogWarning($"Null toHex found in headingPaths for {fromHex.coordinates}");
                    continue; // Skip null values
                }

                // Assign the dictionary of CanShootTo paths
                if (fromHex.HeadingPaths == null)
                {
                    // Debug.Log($"There was no headingPaths in fromHex: {fromHex.coordinates}");
                    fromHex.HeadingPaths = new Dictionary<HexCell, List<HexCell>>();
                }
                fromHex.HeadingPaths[toHex] = headingPaths[fromHex][toHex];
            }
        }
        Debug.Log("Finished Assigning CanHeadFrom and CanHeadTo paths.");
    }
    
    private Dictionary<HexCell, Dictionary<HexCell, List<HexCell>>> DeserializeShootingPaths(string json)
    {
        // Deserialize into a structure with string keys first
        var serializablePaths = JsonConvert.DeserializeObject<Dictionary<string, Dictionary<string, List<string>>>>(json);

        var rehydratedPaths = new Dictionary<HexCell, Dictionary<HexCell, List<HexCell>>>();

        foreach (var fromEntry in serializablePaths)
        {
            Vector3Int fromCoords = ParseVector3Int(fromEntry.Key); // Convert string back to Vector3Int
            HexCell fromHex = GetHexCellAt(fromCoords);
            if (fromHex == null) continue;

            rehydratedPaths[fromHex] = new Dictionary<HexCell, List<HexCell>>();

            foreach (var toEntry in fromEntry.Value)
            {
                Vector3Int toCoords = ParseVector3Int(toEntry.Key); // Convert string back to Vector3Int
                HexCell toHex = GetHexCellAt(toCoords);
                if (toHex == null) continue;

                // Convert path strings back to HexCell objects
                List<HexCell> path = toEntry.Value
                    .Select(coordString => GetHexCellAt(ParseVector3Int(coordString)))
                    .Where(hex => hex != null)
                    .ToList();

                rehydratedPaths[fromHex][toHex] = path;
            }
        }

        return rehydratedPaths;
    }

    private Vector3Int ParseVector3Int(string vectorString)
    {
        vectorString = vectorString.Trim('(', ')'); // Remove parentheses
        string[] parts = vectorString.Split(',');  // Split by commas
        int x = int.Parse(parts[0].Trim());
        int y = int.Parse(parts[1].Trim());
        int z = int.Parse(parts[2].Trim());
        return new Vector3Int(x, y, z);
    }

#if UNITY_EDITOR
    public void RebuildShootingPathAssetsInEditor()
    {
        List<GameObject> temporaryCells = null;

        if (!HasLiveGrid())
        {
            temporaryCells = new List<GameObject>();
            cells = new HexCell[width, height];
            CreateGrid(temporaryCells);
        }

        CalculateShootingPaths("shot");
        CalculateShootingPaths("head");
        SaveShootingPathsToJson();

        if (temporaryCells == null)
        {
            AssignShootingPathsToHexes();
            return;
        }

        foreach (GameObject temporaryCell in temporaryCells)
        {
            if (temporaryCell != null)
            {
                DestroyImmediate(temporaryCell);
            }
        }

        cells = null;
        gridInitialized = false;
    }
#endif

#if UNITY_EDITOR
    private void SaveShootingPathsToJson()
    {
        var serializablePaths = new Dictionary<string, Dictionary<string, List<string>>>();

        foreach (var fromHex in shootingPaths.Keys)
        {
            string fromKey = fromHex.coordinates.ToString(); // Convert Vector3Int to string
            serializablePaths[fromKey] = new Dictionary<string, List<string>>();

            foreach (var toHex in shootingPaths[fromHex].Keys)
            {
                string toKey = toHex.coordinates.ToString(); // Convert Vector3Int to string
                List<string> pathKeys = shootingPaths[fromHex][toHex]
                    .Select(pathHex => pathHex.coordinates.ToString()) // Convert path HexCells to strings
                    .ToList();

                serializablePaths[fromKey][toKey] = pathKeys;
            }
        }

        // Serialize to JSON
        string json = JsonConvert.SerializeObject(serializablePaths, Formatting.Indented);
        string filePath = Path.Combine(Application.dataPath, "Resources/shootingpaths/shootingPaths.json");
        File.WriteAllText(filePath, json);
        Debug.Log($"Shooting paths saved to {filePath}");
        // Heading
        var serializableHeadPaths = new Dictionary<string, Dictionary<string, List<string>>>();
        foreach (var fromHex in headingPaths.Keys)
        {
            string fromKey = fromHex.coordinates.ToString(); // Convert Vector3Int to string
            serializableHeadPaths[fromKey] = new Dictionary<string, List<string>>();

            foreach (var toHex in headingPaths[fromHex].Keys)
            {
                string toKey = toHex.coordinates.ToString(); // Convert Vector3Int to string
                List<string> pathKeys = headingPaths[fromHex][toHex]
                    .Select(pathHex => pathHex.coordinates.ToString()) // Convert path HexCells to strings
                    .ToList();

                serializableHeadPaths[fromKey][toKey] = pathKeys;
            }
        }

        // Serialize to JSON
        string headjson = JsonConvert.SerializeObject(serializableHeadPaths, Formatting.Indented);
        string headfilePath = Path.Combine(Application.dataPath, "Resources/shootingpaths/headingPaths.json");
        File.WriteAllText(headfilePath, headjson);
        Debug.Log($"Heading paths saved to {headfilePath}");

        UnityEditor.AssetDatabase.ImportAsset(ShootingPathsAssetPath);
        UnityEditor.AssetDatabase.ImportAsset(HeadingPathsAssetPath);
    }
#endif

    public void InitializePrecomputedGameplayCaches()
    {
        if(CounterAttack.Online.OnlineRoomSession.IsGuest)return;
        if(!HasLiveGrid())throw new InvalidOperationException("Gameplay caches require an initialized hex board");
        LoadPrecomputedShootingPaths();
        CalculateGoalDistanceAndDangerousTackleCaches();
    }

    internal IReadOnlyList<HexCell> GetPrecomputedShotPath(HexCell origin, HexCell target)
    {
        // Online guests can display authored trajectories without enabling gameplay caches.
        if (shootingPaths == null || shootingPaths.Count == 0)
        {
            var asset = Resources.Load<TextAsset>(ShootingPathsResource);
            if (asset == null) return null;
            shootingPaths = DeserializeShootingPaths(asset.text);
        }

        return shootingPaths.TryGetValue(origin, out var paths) && paths.TryGetValue(target, out var path)
            ? path : null;
    }

    private void LoadPrecomputedShootingPaths()
    {
        // Runtime only consumes the authored JSON assets. Regeneration is editor-only.
        TextAsset shootingAsset = Resources.Load<TextAsset>(ShootingPathsResource);
        TextAsset headingAsset = Resources.Load<TextAsset>(HeadingPathsResource);

        if (shootingAsset == null || headingAsset == null)
        {
            Debug.LogError("Precomputed shooting path assets are missing. Rebuild them from the editor tooling before playing Room.");
            return;
        }

        Debug.Log("Found JSON with Shooting Paths. Deserializing...");
        shootingPaths = DeserializeShootingPaths(shootingAsset.text);
        headingPaths = DeserializeShootingPaths(headingAsset.text);
        AssignShootingPathsToHexes();
    }

    private bool HasLiveGrid()
    {
        return cells != null && cells.Cast<HexCell>().Any(cell => cell != null);
    }

    private void HighlightShootingHexes()
    {
        Debug.Log("Hello from HighlightShootingHexes");
        foreach (var fromHex in shootingPaths.Keys) // Keys are already HexCell objects
        {
            float count = shootingPaths[fromHex].Count;
            Debug.Log($"Hex {fromHex.coordinates} can shoot to {shootingPaths[fromHex].Count} hexes.");
            if (fromHex != null) 
            {
                fromHex.HighlightHex("CanShootFrom", count);
            }

            // Uncomment the following if you also want to highlight the paths to CanShootTo hexes
            // foreach (var toHex in shootingPaths[fromHex].Keys)
            // {
            //     List<HexCell> path = shootingPaths[fromHex][toHex];
            //     foreach (HexCell hex in path)
            //     {
            //         hex.HighlightHex("PathHighlight");
            //     }
            // }
        }
    }

    public bool IsCenterlineWithinGoalMouth(HexCell fromHex, HexCell toHex)
    {
        if (fromHex == null || toHex == null) return false;
        float intersectionZ = CalculateIntersectionWithGoalLine(fromHex, toHex);
        float postZ = Mathf.Abs(GetHexCellAt(new Vector3Int(18, 0, -3)).GetHexCorners()[0].z);
        // HexHeight is authored as 0.866 while the polygon corners use trig.
        // Their ~0.000013 difference must not reject a centerline on the post.
        const float postTolerance = 0.00002f;
        return !float.IsNaN(intersectionZ) && Mathf.Abs(intersectionZ) <= postZ + postTolerance;
    }

    private float CalculateIntersectionWithGoalLine(HexCell fromHex, HexCell toHex)
    {

        // Calculate the intersection z-value
        Vector3 fromCenter = fromHex.GetHexCenter();
        Vector3 toCenter = toHex.GetHexCenter();

        // Extract world coordinates
        float x1 = fromCenter.x;
        float z1 = fromCenter.z;
        float x2 = toCenter.x;
        float z2 = toCenter.z;

        // Check if the line is vertical
        if (Mathf.Abs(x2 - x1) < Mathf.Epsilon)
        {
            Debug.LogError("The line is vertical. Cannot calculate intersection with goal line.");
            return float.NaN; // Return invalid value
        }

        // Calculate the slope and intercept of the line in world coordinates
        float slope = (z2 - z1) / (x2 - x1);
        float intercept = z1 - (slope * x1);
        float xNE183 = GetHexCellAt(new Vector3Int(18, 0, 3)).GetHexCorners()[2].x;
        float xSW_18_3 = GetHexCellAt(new Vector3Int(-18, 0, -3)).GetHexCorners()[5].x;
        Debug.Log($"slope is {slope}, intercept is {intercept}, xNE183 is {xNE183}, xSW_18_3 is {xSW_18_3}");
        // Calculate the intersection Z value when x = 18 (goal line)
        float xFinal = fromHex.coordinates.x > 0 ? xNE183 : xSW_18_3;
        float intersectionZ = (slope * xFinal) + intercept;
        Debug.Log($"Intersection Z value: {intersectionZ} for line from {fromHex.coordinates} to {toHex.coordinates}");
        return intersectionZ; // Intersection is out of bounds
        // return float.NaN;
    }

    public PlayerToken GetDefendingGK()
    {
        // **Step 1: Find the defending Goalkeeper**
        PlayerToken defendingGK = GetDefenders().Find(gk => gk.IsGoalKeeper); // TODO is not benched
        return defendingGK;
    }
    
    public List<HexCell> GetSavableHexes()
    {
        // **Step 1: Find the defending Goalkeeper**
        PlayerToken defendingGK = GetDefendingGK();
        HexCell gkHex = defendingGK?.GetCurrentHex();
        // **Step 2: Calculate Saveable Hexes**
        List<HexCell> saveableHexes = new List<HexCell>();
        if (GoalKeeperManager.IsOwnPenaltyHex(defendingGK, gkHex))
        {
            MatchManager.TeamAttackingDirection gkDirection = defendingGK.isHomeTeam
                ? MatchManager.Instance.homeTeamDirection
                : MatchManager.Instance.awayTeamDirection;
            int ownPenaltyBox = gkDirection == MatchManager.TeamAttackingDirection.LeftToRight ? -1 : 1;

            for (int i = -3; i <= 3; i++)  // Add GK hex plus 3 hexes forward and backward in the same column
            {
                HexCell saveableHex = GetHexCellAt(new Vector3Int(gkHex.coordinates.x, 0, gkHex.coordinates.z + i), false);
                if (saveableHex != null && saveableHex.isInPenaltyBox == ownPenaltyBox)
                {
                    saveableHexes.Add(saveableHex);
                }
            }
        }
        return saveableHexes;
    }

    public void RemoveHighlightsFromAllHexes()
    {
      foreach (HexCell i in cells)
      {
          i.isAttackOccupied = false;
          i.isDefenseOccupied = false;
          i.ClearRaisedGoalTarget();
          i.ResetHighlight();
      }
    }
    
    private void TestWorldToHex()
    {
        Debug.Log("Testing WorldToHexCoords...");

        // List of sample world positions to test
        List<Vector3> testPositions = new List<Vector3>
        {
            new Vector3(0, 0, 0),   // Center of the grid
            // NORTHEAST CORNER OF (10,-9)
            new Vector3(
                GetHexCellAt(new Vector3Int(10, 0, -9)).GetHexCorners()[3].x,
                0,
                GetHexCellAt(new Vector3Int(10, 0, -9)).GetHexCorners()[3].z - 0.001f
            ),
            new Vector3(
                GetHexCellAt(new Vector3Int(10, 0, -9)).GetHexCorners()[3].x + 0.01f,
                0,
                GetHexCellAt(new Vector3Int(10, 0, -9)).GetHexCorners()[3].z
            ),
            new Vector3(
                GetHexCellAt(new Vector3Int(10, 0, -9)).GetHexCorners()[3].x - 0.01f,
                0,
                GetHexCellAt(new Vector3Int(10, 0, -9)).GetHexCorners()[3].z + 0.01f
            ),
            new Vector3(
                GetHexCellAt(new Vector3Int(10, 0, -9)).GetHexCorners()[3].x - 0.01f,
                0,
                GetHexCellAt(new Vector3Int(10, 0, -9)).GetHexCorners()[3].z - 0.01f
            ),
            new Vector3(
                GetHexCellAt(new Vector3Int(10, 0, -9)).GetHexCorners()[3].x,
                0,
                GetHexCellAt(new Vector3Int(10, 0, -9)).GetHexCorners()[3].z - 0.01f
            ),
            new Vector3(
                GetHexCellAt(new Vector3Int(10, 0, -9)).GetHexCorners()[3].x,
                0,
                GetHexCellAt(new Vector3Int(10, 0, -9)).GetHexCorners()[3].z + 0.01f
            ),
        };

        // Loop through test positions and log results
        foreach (Vector3 worldPos in testPositions)
        {
            Vector3Int hexCoords = WorldToHexCoords(worldPos);
            Debug.Log($"World Pos: {worldPos} -> Hex Coords: {hexCoords}");
        }
    }

}
