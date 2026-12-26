using UnityEngine;
using System.Collections.Generic;

public static class HexGridUtils
{
    public static string FormatHexCoordinates(HexCell hex)
    {
        return hex == null ? "unknown" : FormatHexCoordinates(hex.coordinates);
    }

    public static string FormatHexCoordinates(Vector3Int coordinates)
    {
        return $"({coordinates.x}, {coordinates.z})";
    }

    public static Vector3Int AxialToCube(Vector3Int axialCoords)
    {
        int x = axialCoords.x;
        int z = axialCoords.z;
        int y = -x - z;
        return new Vector3Int(x, y, z);
    }

    public static int GetHexDistance(Vector3Int cubeA, Vector3Int cubeB)
    // Function to calculate distance between two hexes in cube coordinates
    {
        // Calculate the distance using cube coordinates
        return Mathf.Max(
            Mathf.Abs(cubeA.x - cubeB.x), 
            Mathf.Abs(cubeA.y - cubeB.y), 
            Mathf.Abs(cubeA.z - cubeB.z)
        );
    }

    public static int GetHexStepDistance(Vector3Int offsetA, Vector3Int offsetB)
    {
        // Cube distance, written out because planning calls this hundreds of thousands of times.
        int ax = offsetA.x, bx = offsetB.x;
        int dx = ax - bx;
        int dz = offsetA.z - (ax - (ax & 1)) / 2 - (offsetB.z - (bx - (bx & 1)) / 2);
        int dy = -dx - dz;
        if (dx < 0) dx = -dx;
        if (dy < 0) dy = -dy;
        if (dz < 0) dz = -dz;
        return dx > dy ? (dx > dz ? dx : dz) : (dy > dz ? dy : dz);
    }

    public static int GetHexStepDistance(HexCell fromHex, HexCell toHex)
    {
        if (fromHex is null || toHex is null)
        {
            Debug.LogError("GetHexStepDistance called with a null hex.");
            return int.MaxValue;
        }

        return GetHexStepDistance(fromHex.coordinates, toHex.coordinates);
    }

    public static Vector3Int OffsetToCube(int col, int row)
    {
        int x = col;
        int z = row - (col - (col & 1)) / 2;
        int y = -x - z;
        return new Vector3Int(x, y, z);  // This is the cube (q, r, s) coordinate
    }

    public static Vector2Int CubeToOffset(Vector3Int cubeCoords)
    {
        int col = cubeCoords.x;
        int row = cubeCoords.z + (cubeCoords.x - (cubeCoords.x & 1)) / 2;
        return new Vector2Int(col, row);  // This converts cube (q, r, s) back to even-q offset
    }

    public static List<HexCell> FindPath(HexCell startHex, HexCell targetHex, HexGrid hexGrid)
    {
        return FindPath(startHex, targetHex, hexGrid, null);
    }

    public static List<HexCell> FindPath(
        HexCell startHex,
        HexCell targetHex,
        HexGrid hexGrid,
        ISet<HexCell> temporarilyVacatedHexes)
    {
        if (startHex == null || targetHex == null || hexGrid == null)
        {
            Debug.LogError("StartHex, TargetHex, or HexGrid is null!");
            return new List<HexCell>();
        }
        if (!CanUseAsMovementDestination(targetHex, temporarilyVacatedHexes))
        {
            return new List<HexCell>();
        }

        if (ReferenceEquals(startHex, targetHex) || hexGrid.cells == null) return new List<HexCell>();

        // Breadth first in neighbour order. A hex keeps the first route that reaches it, so the
        // route is final as soon as the target is seen.
        BeginSearch(hexGrid);
        int head = 0, tail = 0;
        frontierCells[tail++] = startHex;
        MarkVisited(startHex, hexGrid, null);
        while (head < tail)
        {
            HexCell currentHex = frontierCells[head++];
            foreach (HexCell neighbor in currentHex.GetNeighbors(hexGrid))
            {
                if (WasVisited(neighbor, hexGrid)
                    || !CanUseForMovementPath(neighbor, targetHex, temporarilyVacatedHexes))
                {
                    continue;
                }

                MarkVisited(neighbor, hexGrid, currentHex);
                if (ReferenceEquals(neighbor, targetHex)) return ReconstructPath(startHex, neighbor, hexGrid);
                frontierCells[tail++] = neighbor;
            }
        }

        return new List<HexCell>(); // Return an empty list if no path is found
    }

    // One search runs at a time, on the main thread. Reusing its storage avoids hashing every hex.
    private static int[] visitedSearch = System.Array.Empty<int>();
    private static HexCell[] previousCells = System.Array.Empty<HexCell>();
    private static HexCell[] frontierCells = System.Array.Empty<HexCell>();
    private static int searchNumber;

    private static void BeginSearch(HexGrid grid)
    {
        int size = grid.cells.Length;
        if (visitedSearch.Length < size)
        {
            visitedSearch = new int[size];
            previousCells = new HexCell[size];
            frontierCells = new HexCell[size + 1];
            searchNumber = 0;
        }
        searchNumber++;
    }

    private static int CellIndex(HexCell hex, HexGrid grid)
    {
        int x = hex.coordinates.x + grid.GridWidth / 2, z = hex.coordinates.z + grid.GridHeight / 2;
        int rows = grid.cells.GetLength(1);
        return x < 0 || z < 0 || z >= rows || x >= grid.cells.GetLength(0) ? -1 : x * rows + z;
    }

    private static bool WasVisited(HexCell hex, HexGrid grid)
    {
        int index = CellIndex(hex, grid);
        return index >= 0 && visitedSearch[index] == searchNumber;
    }

    private static void MarkVisited(HexCell hex, HexGrid grid, HexCell previous)
    {
        int index = CellIndex(hex, grid);
        if (index < 0) return;
        visitedSearch[index] = searchNumber;
        previousCells[index] = previous;
    }

    private static List<HexCell> ReconstructPath(HexCell startHex, HexCell currentHex, HexGrid grid)
    {
        List<HexCell> totalPath = new List<HexCell>();
        while (!ReferenceEquals(currentHex, startHex))
        {
            totalPath.Add(currentHex);
            currentHex = previousCells[CellIndex(currentHex, grid)];
        }
        totalPath.Reverse();  // Reverse the path to get it from start to target
        return totalPath;
    }

    private static bool CanUseAsMovementDestination(HexCell hex, ISet<HexCell> temporarilyVacatedHexes = null)
    {
        return hex != null
            && (hex.isInGoal != 0 || !hex.isOutOfBounds)
            && (temporarilyVacatedHexes?.Contains(hex) == true
                || (!hex.isAttackOccupied && !hex.isDefenseOccupied));
    }

    private static bool CanUseForMovementPath(
        HexCell hex,
        HexCell targetHex,
        ISet<HexCell> temporarilyVacatedHexes = null)
    {
        if (hex is null
            || ((hex.isAttackOccupied || hex.isDefenseOccupied)
                && temporarilyVacatedHexes?.Contains(hex) != true))
        {
            return false;
        }

        return !hex.isOutOfBounds
            || (ReferenceEquals(hex, targetHex) && hex.isInGoal != 0);
    }

    private static bool CanUseForReachability(HexCell hex, ISet<HexCell> temporarilyVacatedHexes = null)
    {
        return hex is not null
            && !hex.isOutOfBounds
            && (temporarilyVacatedHexes?.Contains(hex) == true
                || (!hex.isAttackOccupied && !hex.isDefenseOccupied));
    }

    public static (List<HexCell> reachableHexes, Dictionary<HexCell, (int distance, bool enteredZOI)>) GetReachableHexes(HexGrid hexGrid, HexCell startHex, int range)
    {
        return GetReachableHexes(hexGrid, startHex, range, null);
    }

    public static (List<HexCell> reachableHexes, Dictionary<HexCell, (int distance, bool enteredZOI)>) GetReachableHexes(
        HexGrid hexGrid,
        HexCell startHex,
        int range,
        ISet<HexCell> temporarilyVacatedHexes)
    {
        if (startHex == null || hexGrid == null)
        {
            Debug.LogError("HexGrid or StartHex is null!");
            return (new List<HexCell>(), new Dictionary<HexCell, (int, bool)>());
        }

        List<HexCell> reachableHexes = new List<HexCell>();
        // The distances carry a dummy `enteredZOI` flag for compatibility.
        var distance = new Dictionary<HexCell, (int distance, bool enteredZOI)> { [startHex] = (0, false) };
        if (hexGrid.cells == null)
        {
            if (range >= 0) reachableHexes.Add(startHex);
            return (reachableHexes, distance);
        }
        BeginSearch(hexGrid);
        int head = 0, tail = 0, currentDistance = 0, lastAtThisDistance = 1;
        frontierCells[tail++] = startHex;
        MarkVisited(startHex, hexGrid, null);

        while (head < tail)
        {
            // Hexes leave the queue in distance order.
            if (head == lastAtThisDistance)
            {
                currentDistance++;
                lastAtThisDistance = tail;
            }
            HexCell currentHex = frontierCells[head++];

            if (currentDistance <= range)
            {
                reachableHexes.Add(currentHex);
            }

            // A boundary cell cannot contribute another reachable step. Most
            // cells in a small search are on this boundary.
            if (currentDistance >= range) continue;

            foreach (HexCell neighbor in currentHex.GetNeighbors(hexGrid))
            {
                if (WasVisited(neighbor, hexGrid)
                    || !CanUseForReachability(neighbor, temporarilyVacatedHexes))
                {
                    continue;
                }

                MarkVisited(neighbor, hexGrid, currentHex);
                frontierCells[tail++] = neighbor;
                distance[neighbor] = (currentDistance + 1, false);
            }
        }

        return (reachableHexes, distance);
    }

}
