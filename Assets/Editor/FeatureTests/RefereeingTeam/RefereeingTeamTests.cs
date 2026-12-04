using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

public sealed class RefereeingTeamTests
{
    [Test]
    public void RefereeCanCrossRestrictedTouchlineHexToReachAnAllowedDestination()
    {
        var root = new UnityEngine.GameObject("Referee transit test");
        root.SetActive(false);
        try
        {
            var grid = root.AddComponent<HexGrid>();
            grid.cells = new HexCell[grid.GridWidth, grid.GridHeight];
            HexCell AddHex(int x, int z)
            {
                var cellObject = new UnityEngine.GameObject("Route hex");
                cellObject.transform.SetParent(root.transform);
                var cell = cellObject.AddComponent<HexCell>();
                cell.SetCoordinates(x, z);
                grid.cells[x + grid.GridWidth / 2, z + grid.GridHeight / 2] = cell;
                return cell;
            }

            var start = AddHex(1, 10);
            var restricted = AddHex(2, 11);
            var destination = AddHex(3, 10);
            Assert.That(MainRefereeToken.IsInsideTouchlineBuffer(restricted.coordinates), Is.False);
            Assert.That(MainRefereeToken.FindRoute(start, grid, hex => hex == destination),
                Is.EqualTo(new[] { restricted, destination }));

            restricted.isOutOfBounds = true;
            Assert.That(MainRefereeToken.FindRoute(start, grid, hex => hex == destination), Is.Null);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void RefereeCrossesAnOccupiedHexOnlyWhenTheClearRouteIsBlocked(bool clearDetour)
    {
        var root = new UnityEngine.GameObject("Referee route test");
        root.SetActive(false);
        try
        {
            var grid = root.AddComponent<HexGrid>();
            grid.cells = new HexCell[grid.GridWidth, grid.GridHeight];
            HexCell AddHex(int z, int x = 0)
            {
                var cellObject = new UnityEngine.GameObject("Route hex");
                cellObject.transform.SetParent(root.transform);
                var cell = cellObject.AddComponent<HexCell>();
                cell.SetCoordinates(x, z);
                grid.cells[x + grid.GridWidth / 2, z + grid.GridHeight / 2] = cell;
                return cell;
            }

            var start = AddHex(0);
            var occupied = AddHex(1);
            occupied.isAttackOccupied = true;
            var destination = AddHex(2);
            if (clearDetour)
            {
                AddHex(0, 1);
                AddHex(1, 1);
            }

            var route = MainRefereeToken.FindRoute(start, grid, hex => hex == destination);
            Assert.That(route, Is.Not.Null);
            Assert.That(System.Linq.Enumerable.Last(route), Is.SameAs(destination));
            Assert.That(System.Linq.Enumerable.Contains(route, occupied), Is.EqualTo(!clearDetour));

            destination.isDefenseOccupied = true;
            Assert.That(MainRefereeToken.FindRoute(start, grid, hex => hex == destination), Is.Null);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [TestCase(0, -11, false)]
    [TestCase(0, -10, true)]
    [TestCase(-1, -12, false)]
    [TestCase(-1, -11, true)]
    [TestCase(1, 10, true)]
    [TestCase(1, 11, false)]
    [TestCase(14, 0, true)]
    [TestCase(15, 0, false)]
    public void RefereeAreaEnforcesThreeStepTouchlineBuffer(int x, int z, bool allowed)
    {
        Assert.That(MainRefereeToken.IsInsideTouchlineBuffer(new UnityEngine.Vector3Int(x, 0, z)),
            Is.EqualTo(allowed));
    }

    [TestCase(6, false)]
    [TestCase(7, true)]
    [TestCase(12, true)]
    [TestCase(13, false)]
    public void RefereeBallRangeIncludesBothBoundaries(int steps, bool valid)
    {
        Assert.That(MainRefereeToken.IsBallDistanceValid(new UnityEngine.Vector3Int(0, 0, steps),
            UnityEngine.Vector3Int.zero, false), Is.EqualTo(valid));
    }

    [TestCase(-1)]
    [TestCase(1)]
    public void RefereeStaysBehindTheBallInEitherFinalThird(int end)
    {
        var ball = new UnityEngine.Vector3Int(end * 10, 0, 0);
        Assert.That(MainRefereeToken.IsBallDistanceValid(new UnityEngine.Vector3Int(end * 2, 0, 0), ball, true), Is.True);
        Assert.That(MainRefereeToken.IsBallDistanceValid(new UnityEngine.Vector3Int(end * 10, 0, 8), ball, true), Is.False);
    }

    [TestCase(-1)]
    [TestCase(1)]
    public void GoalCelebrationSendsBothOfficialsToMidfieldBeforeTheirKickoffLines(int goalSide)
    {
        var root = new UnityEngine.GameObject("Goal assistant test");
        root.SetActive(false);
        try
        {
            var flow = root.AddComponent<GoalFlowManager>();
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var phase = typeof(GoalFlowManager).GetField("instructionPhase", fields);
            var positions = (Dictionary<PlayerToken, HexCell>)typeof(GoalFlowManager)
                .GetField("plannedPostGoalResetHexes", fields).GetValue(flow);
            typeof(GoalFlowManager).GetField("activeGoalSide", fields).SetValue(flow, goalSide);
            typeof(GoalFlowManager).GetField("goalScoringTeamIsHome", fields).SetValue(flow, true);

            foreach (int x in new[] { -18, -9, 18, 11 })
            {
                var child = new UnityEngine.GameObject("Reset assignment");
                child.transform.SetParent(root.transform);
                var token = child.AddComponent<PlayerToken>();
                token.isHomeTeam = (x < 0) == (goalSide > 0);
                var hex = child.AddComponent<HexCell>();
                hex.SetCoordinates(x, 0);
                positions.Add(token, hex);
            }

            phase.SetValue(flow, Enum.Parse(phase.FieldType, "Celebration"));
            Assert.That(flow.TryGetAssistantRefereeTargets(out int west, out int east), Is.True);
            Assert.That((west, east), Is.EqualTo((0, 0)));

            phase.SetValue(flow, Enum.Parse(phase.FieldType, "Reset"));
            Assert.That(flow.TryGetAssistantRefereeTargets(out west, out east), Is.True);
            Assert.That((west, east), Is.EqualTo((-9, 11)));

            phase.SetValue(flow, Enum.Parse(phase.FieldType, "None"));
            Assert.That(flow.TryGetAssistantRefereeTargets(out _, out _), Is.False);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [TestCase("gk1", "gk2", "gk1")]
    [TestCase("gk1", "gk2", "gk2")]
    public void RefereeKitReplacesAPreferredKitAlreadyUsedByAKeeper(string homeKeeper, string awayKeeper, string preferred)
    {
        string selected = RefereePreviewPanel.ResolveRoomKit(null, null, homeKeeper, awayKeeper, preferred);
        Assert.That(selected, Is.EqualTo("gk6"));
    }

    [Test]
    public void RefereeKitRejectsTheOutfieldKitAndAnOutfieldClash()
    {
        string selected = RefereePreviewPanel.ResolveRoomKit("gk6", "gk1", "gk2", "gk3", "gk6");
        Assert.That(selected, Is.Not.Null.And.Not.EqualTo("gk6").And.Not.EqualTo("gk1"));
        Assert.That(TokenKitCatalog.GetSimilarityBreakdown(selected, "gk6").IsClash, Is.False);
        Assert.That(TokenKitCatalog.GetSimilarityBreakdown(selected, "gk1").IsClash, Is.False);
    }

    [TestCase(-18, false, 13)]
    [TestCase(-17, false, 13)]
    [TestCase(0, false, 13)]
    [TestCase(0, true, -13)]
    [TestCase(17, true, -14)]
    [TestCase(18, true, -13)]
    public void AssistantLaneUsesFirstOutOfBoundsRow(int column, bool east, int row)
    {
        Assert.That(AssistantRefereeTeam.LaneCoordinates(column, east),
            Is.EqualTo(new UnityEngine.Vector3Int(column, 0, row)));
    }

    [TestCase(true, 5, 12)]
    [TestCase(true, 15, 15)]
    [TestCase(false, -5, -12)]
    [TestCase(false, -15, -15)]
    public void AssistantTracksSecondDeepestDefenderOrBall(bool east, int ballX, int expected)
    {
        int sign = east ? 1 : -1;
        int[] defenders = { 12 * sign, 18 * sign, 7 * sign };

        Assert.That(OffsideManager.CalculateAssistantLine(defenders, ballX, east, 0), Is.EqualTo(expected));
    }

    [TestCase(true, 8)]
    [TestCase(false, -8)]
    public void AssistantKeepsLastLineWhenOnlyOneDefenderIsAvailable(bool east, int previous)
    {
        Assert.That(OffsideManager.CalculateAssistantLine(new[] { 0 }, 0, east, previous), Is.EqualTo(previous));
    }

    [TestCase(true, -10)]
    [TestCase(false, 10)]
    public void AssistantLineStopsAtMidfield(bool east, int oppositeHalfX)
    {
        Assert.That(
            OffsideManager.CalculateAssistantLine(new[] { oppositeHalfX, oppositeHalfX }, oppositeHalfX, east, 0),
            Is.Zero);
    }
}
