using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>The faster hex searches must return exactly what the previous ones returned.</summary>
public sealed class HexSearchEditorTests
{
    private GameObject root;
    private HexGrid grid;
    private readonly List<HexCell> cells = new();

    [OneTimeSetUp]
    public void BuildBoard()
    {
        root = new GameObject("Hex search board") { hideFlags = HideFlags.HideAndDontSave };
        root.SetActive(false);
        grid = root.AddComponent<HexGrid>();
        grid.cells = new HexCell[grid.GridWidth, grid.GridHeight];
        for (int x = 0; x < grid.GridWidth; x++)
            for (int z = 0; z < grid.GridHeight; z++)
            {
                var child = new GameObject("Hex") { hideFlags = HideFlags.HideAndDontSave };
                child.transform.SetParent(root.transform);
                var hex = child.AddComponent<HexCell>();
                hex.coordinates = new Vector3Int(x - grid.GridWidth / 2, 0, z - grid.GridHeight / 2);
                grid.cells[x, z] = hex;
                cells.Add(hex);
            }
    }

    [OneTimeTearDown]
    public void RemoveBoard() => Object.DestroyImmediate(root);

    [TestCase(1, 0)]
    [TestCase(2, 5)]
    [TestCase(3, 25)]
    [TestCase(4, 45)]
    public void SearchesMatchThePreviousOnes(int seed, int blockedPercent)
    {
        var random = new System.Random(seed);
        SetUpHexes(random, blockedPercent);
        int routes = 0, blocked = 0;
        for (int i = 0; i < 120; i++)
        {
            HexCell start = cells[random.Next(cells.Count)], target = cells[random.Next(cells.Count)];
            HashSet<HexCell> vacated = i % 3 == 0 ? null : new HashSet<HexCell> { start, cells[random.Next(cells.Count)] };
            List<HexCell> expected = PreviousPath(start, target, vacated);
            CollectionAssert.AreEqual(expected, HexGridUtils.FindPath(start, target, grid, vacated));
            if (expected.Count > 0) routes++; else blocked++;
            if (expected.Count > 0)
                Assert.That(expected.Count, Is.GreaterThanOrEqualTo(HexGridUtils.GetHexStepDistance(start, target)));

            int range = random.Next(-1, 13);
            var before = PreviousReach(start, range, vacated);
            var after = HexGridUtils.GetReachableHexes(grid, start, range, vacated);
            CollectionAssert.AreEqual(before.hexes, after.reachableHexes);
            CollectionAssert.AreEqual(before.distance.Keys, after.Item2.Keys);
            foreach (var pair in before.distance)
                Assert.That(after.Item2[pair.Key], Is.EqualTo((pair.Value, false)));
        }
        Assert.That(routes, Is.GreaterThan(0));
        Assert.That(blocked, Is.GreaterThan(0));
    }

    [Test]
    public void NeighborsMatchAndFollowBoardChanges()
    {
        SetUpHexes(new System.Random(7), 0);
        foreach (HexCell hex in cells) CollectionAssert.AreEqual(PreviousNeighbors(hex), hex.GetNeighbors(grid));

        HexCell center = grid.cells[grid.GridWidth / 2, grid.GridHeight / 2];
        foreach (HexCell hex in center.GetNeighbors(grid)) { hex.isOutOfBounds = false; hex.isInGoal = 0; }
        HexCell changed = center.GetNeighbors(grid)[1];
        changed.isOutOfBounds = true;
        CollectionAssert.DoesNotContain(center.GetNeighbors(grid), changed);
        changed.isInGoal = 1;
        CollectionAssert.Contains(center.GetNeighbors(grid), changed);
    }

    [Test]
    public void StepDistanceMatchesCubeDistance()
    {
        var random = new System.Random(11);
        for (int i = 0; i < 5000; i++)
        {
            Vector3Int a = cells[random.Next(cells.Count)].coordinates, b = cells[random.Next(cells.Count)].coordinates;
            Assert.That(HexGridUtils.GetHexStepDistance(a, b), Is.EqualTo(HexGridUtils.GetHexDistance(
                HexGridUtils.OffsetToCube(a.x, a.z), HexGridUtils.OffsetToCube(b.x, b.z))));
        }
    }

    private void SetUpHexes(System.Random random, int blockedPercent)
    {
        foreach (HexCell hex in cells)
        {
            bool edge = Mathf.Abs(hex.coordinates.x) > 18 || Mathf.Abs(hex.coordinates.z) > 12;
            hex.isOutOfBounds = edge;
            hex.isInGoal = edge && Mathf.Abs(hex.coordinates.x) == 19 && Mathf.Abs(hex.coordinates.z) <= 3
                ? System.Math.Sign(hex.coordinates.x) : 0;
            int roll = random.Next(100);
            hex.isAttackOccupied = roll < blockedPercent / 2;
            hex.isDefenseOccupied = !hex.isAttackOccupied && roll < blockedPercent;
        }
    }

    // The searches as they were before, kept as the reference.
    private List<HexCell> PreviousNeighbors(HexCell hex)
    {
        var result = new List<HexCell>();
        foreach (Vector2Int direction in hex.GetDirectionVectors())
        {
            int x = hex.coordinates.x + direction.x + grid.GridWidth / 2, z = hex.coordinates.z + direction.y + grid.GridHeight / 2;
            if (x < 0 || x >= grid.GridWidth || z < 0 || z >= grid.GridHeight) continue;
            HexCell neighbor = grid.cells[x, z];
            if (neighbor != null && (!neighbor.isOutOfBounds || neighbor.isInGoal != 0)) result.Add(neighbor);
        }
        return result;
    }

    private static bool Occupied(HexCell hex, ISet<HexCell> vacated) =>
        (hex.isAttackOccupied || hex.isDefenseOccupied) && vacated?.Contains(hex) != true;

    private List<HexCell> PreviousPath(HexCell start, HexCell target, ISet<HexCell> vacated)
    {
        var path = new List<HexCell>();
        if (target.isInGoal == 0 && target.isOutOfBounds || Occupied(target, vacated)) return path;
        var frontier = new Queue<HexCell>(new[] { start });
        var visited = new HashSet<HexCell> { start };
        var from = new Dictionary<HexCell, HexCell>();
        while (frontier.Count > 0)
        {
            HexCell current = frontier.Dequeue();
            if (current == target)
            {
                for (; from.ContainsKey(current); current = from[current]) path.Add(current);
                path.Reverse();
                return path;
            }
            foreach (HexCell neighbor in PreviousNeighbors(current))
            {
                if (visited.Contains(neighbor) || Occupied(neighbor, vacated)
                    || neighbor.isOutOfBounds && !(neighbor == target && neighbor.isInGoal != 0)) continue;
                frontier.Enqueue(neighbor);
                visited.Add(neighbor);
                from[neighbor] = current;
            }
        }
        return path;
    }

    private (List<HexCell> hexes, Dictionary<HexCell, int> distance) PreviousReach(HexCell start, int range, ISet<HexCell> vacated)
    {
        var hexes = new List<HexCell>();
        var frontier = new Queue<HexCell>(new[] { start });
        var distance = new Dictionary<HexCell, int> { [start] = 0 };
        while (frontier.Count > 0)
        {
            HexCell current = frontier.Dequeue();
            if (distance[current] <= range) hexes.Add(current);
            if (distance[current] >= range) continue;
            foreach (HexCell neighbor in PreviousNeighbors(current))
            {
                if (neighbor.isOutOfBounds || Occupied(neighbor, vacated) || distance.ContainsKey(neighbor)) continue;
                frontier.Enqueue(neighbor);
                distance[neighbor] = distance[current] + 1;
            }
        }
        return (hexes, distance);
    }
}
