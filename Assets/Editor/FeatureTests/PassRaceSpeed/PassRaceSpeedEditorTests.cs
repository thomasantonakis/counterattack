using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;

/// <summary>The faster planner code must return exactly what the previous code returned.</summary>
public sealed class PassRaceSpeedEditorTests
{
    private GoalkeeperBoxEntryFixture board;

    [SetUp]
    public void SetUp()
    {
        board = new GoalkeeperBoxEntryFixture();
        PreviousPassRace.DefensiveReach.Clear();
        PreviousPassRace.Goals.Clear();
    }

    [TearDown]
    public void TearDown() => board.Dispose();

    [TestCase(1, 1)]
    [TestCase(2, -1)]
    [TestCase(3, 1)]
    [TestCase(4, -1)]
    public void PassRacesMatchThePreviousOnes(int seed, int side)
    {
        var random = new System.Random(seed);
        List<HexCell> pitch = board.FillWithRandomPlayers(random, side);
        RoomAIDecisionSnapshot before = new(), after = new();
        int first = 0, tackled = 0, shots = 0, unreachable = 0;
        foreach (PlayerToken collector in board.match.playerTokenManager.allTokens.Where(token => token.GetCurrentHex() != null))
            for (int i = 0; i < 12; i++)
            {
                bool alreadyThere = i % 3 == 0;
                // Half of the landings are near the collector, as in real plans.
                HexCell landing = i % 2 == 0 ? pitch[random.Next(pitch.Count)] : pitch
                    .Where(hex => HexGridUtils.GetHexStepDistance(hex, collector.GetCurrentHex()) <= collector.pace + 1)
                    .OrderBy(_ => random.Next()).First();
                RoomAIPassRacePreview expected = PreviousPassRace.Evaluate(before, collector, landing, alreadyThere);
                RoomAIPassRacePreview actual = RoomAIPassRace.Evaluate(after, collector, landing, alreadyThere);
                Assert.That(JsonConvert.SerializeObject(actual), Is.EqualTo(JsonConvert.SerializeObject(expected)),
                    $"{collector.name} to {landing.coordinates}, already there: {alreadyThere}");
                if (expected == null) { unreachable++; continue; }
                if (expected.opponentCollectsFirst) first++;
                if (expected.safeContinuationHexes < expected.continuationHexes) tackled++;
                if (expected.bestScoringRouteExpectedGoals > 0f) shots++;
            }
        TestContext.WriteLine($"opponent first {first}, contested {tackled}, shots {shots}, unreachable {unreachable}");
        Assert.That(first, Is.GreaterThan(0));
        Assert.That(tackled, Is.GreaterThan(0));
        Assert.That(shots, Is.GreaterThan(0));
    }

    [TestCase(5, 1)]
    [TestCase(6, -1)]
    public void CounterExposureMatchesThePreviousOne(int seed, int side)
    {
        var random = new System.Random(seed);
        List<HexCell> pitch = board.FillWithRandomPlayers(random, side);
        var snapshot = new RoomAIDecisionSnapshot
        {
            ball = RoomHexCoordinates.FromHex(board.ball.GetCurrentHex()), expectedTeam = seed % 2 == 0 ? "Home" : "Away",
            homeTeamDirection = board.match.homeTeamDirection.ToString(), awayTeamDirection = board.match.awayTeamDirection.ToString()
        };
        foreach (PlayerToken token in board.match.playerTokenManager.allTokens)
            snapshot.tokens.Add(new RoomAITokenSnapshot
            {
                tokenKey = (token.isHomeTeam ? "Home:" : "Away:") + token.jerseyNumber, teamSide = token.isHomeTeam ? "Home" : "Away",
                jerseyNumber = token.jerseyNumber, isGoalKeeper = token.IsGoalKeeper, isPlaying = random.Next(12) > 0,
                currentHex = RoomHexCoordinates.FromHex(token.GetCurrentHex()), pace = token.pace,
                shooting = random.Next(1, 7), heading = random.Next(1, 7)
            });
        string Key() => snapshot.tokens[random.Next(snapshot.tokens.Count)].tokenKey;
        RoomHexCoordinates Place() => random.Next(5) == 0 ? null : RoomHexCoordinates.FromHex(pitch[random.Next(pitch.Count)]);
        for (int i = 0; i < 300; i++)
        {
            string moved = Key(), second = Key();
            RoomHexCoordinates to = Place(), secondTo = Place();
            Assert.That(RoomAITacticalSafety.CounterExposure(snapshot, moved, to, second, secondTo),
                Is.EqualTo(PreviousPassRace.CounterExposure(snapshot, moved, to, second, secondTo)));
        }
    }

    [TestCase(11, 1)]
    [TestCase(12, -1)]
    public void DefendersNextToTheBallBlockTheSameAerialPasses(int seed, int side)
    {
        List<HexCell> pitch = board.FillWithRandomPlayers(new System.Random(seed), side);
        int blocked = 0, open = 0;
        foreach (HexCell origin in pitch.Where((_, i) => i % 40 == 0))
        {
            var blockers = new HashSet<HexCell>(origin.GetNeighbors(board.grid).Where(hex => hex != null && (hex.coordinates.x + hex.coordinates.z) % 2 == 0));
            foreach (HexCell target in pitch.Where((_, i) => i % 7 == 0))
            {
                bool expected = GroundPassCommon.CalculateThickPath(board.grid, origin, target, board.ball.PhysicalRadius).Any(blockers.Contains);
                bool actual = !GroundPassCommon.IsLegalTarget(origin, target, board.ball.PhysicalRadius, 0, blockers, ignoreMaxDistance: true);
                Assert.That(actual, Is.EqualTo(expected), $"{origin.coordinates} to {target.coordinates}");
                if (expected) blocked++; else open++;
            }
        }
        Assert.That(blocked, Is.GreaterThan(100));
        Assert.That(open, Is.GreaterThan(100));
    }

    [Test]
    public void RememberedGroundPathsAreCorrectAndPrivate()
    {
        var random = new System.Random(9);
        List<HexCell> pitch = board.FillWithRandomPlayers(random, 1);
        var remembered = (System.Collections.IDictionary)typeof(HexGrid).GetField("groundPaths",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(board.grid);
        for (int i = 0; i < 40; i++)
        {
            HexCell from = pitch[random.Next(pitch.Count)], to = pitch[random.Next(pitch.Count)];
            List<HexCell> first = GroundPassCommon.CalculateThickPath(board.grid, from, to, board.ball.PhysicalRadius);
            HexCell[] copy = first.ToArray();
            first.Clear();
            CollectionAssert.AreEqual(copy, GroundPassCommon.CalculateThickPath(board.grid, from, to, board.ball.PhysicalRadius));
            remembered.Clear();
            CollectionAssert.AreEqual(copy, GroundPassCommon.CalculateThickPath(board.grid, from, to, board.ball.PhysicalRadius));
        }
    }
}

public sealed partial class GoalkeeperBoxEntryFixture
{
    /// <summary>Two full teams on random hexes, crowded enough for contested and blocked routes.</summary>
    public List<HexCell> FillWithRandomPlayers(System.Random random, int side)
    {
        Board(side);
        Invoke(grid, "LoadPrecomputedShootingPaths");
        for (int i = 0; i < 9; i++)
        {
            Token($"Home {i}", true, false, i + (i + 2 < attacker.jerseyNumber ? 2 : 3));
            Token($"Away {i}", false, false, i + (i + 2 < defender.jerseyNumber ? 2 : 3));
        }
        List<HexCell> pitch = grid.cells.Cast<HexCell>().Where(hex => !hex.isOutOfBounds).ToList();
        foreach (PlayerToken token in match.playerTokenManager.allTokens)
        {
            token.pace = random.Next(3, 7);
            token.dribbling = random.Next(1, 7);
            token.tackling = random.Next(1, 7);
            token.shooting = random.Next(1, 7);
            if (token.IsGoalKeeper) continue;
            HexCell hex;
            do hex = pitch[random.Next(pitch.Count)];
            while (hex.GetOccupyingToken() != null);
            Place(token, hex);
        }
        ball.PlaceAtCell(attacker.GetCurrentHex());
        return pitch;
    }
}
