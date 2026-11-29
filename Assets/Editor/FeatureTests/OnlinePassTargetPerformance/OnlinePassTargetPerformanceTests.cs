using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;

public sealed class OnlinePassTargetPerformanceTests
{
    [TestCase(1, "ground")]
    [TestCase(-1, "ground")]
    [TestCase(1, "first-time")]
    [TestCase(-1, "first-time")]
    [TestCase(1, "quick-throw")]
    [TestCase(-1, "kickoff")]
    public void PublishedTargetListMatchesFullValidation(int side, string pass)
    {
        using var board = new GoalkeeperBoxEntryFixture();
        board.ComparePassTargetPerformance(side, pass);
    }
}

public sealed partial class GoalkeeperBoxEntryFixture
{
    internal void ComparePassTargetPerformance(int side, string pass)
    {
        Board(side);
        var origin = Hex(0);
        Place(attacker, origin);
        ball.PlaceAtCell(origin);
        Place(defender, Hex(0, 3));
        Place(Token("Second defender", false, false, 7), Hex(side, 1));
        Place(Token("Covering defender", false, false, 6), Hex(3 * side, -2));
        ground.isQuickThrow = pass == "quick-throw";
        ground.isKickoffPass = pass == "kickoff";
        bool firstTime = pass == "first-time";
        int range = FirstTimePassManager.MaxPassDistanceForDecisionPreview;

        IReadOnlyList<HexCell> FullValidation() => firstTime
            ? HexGrid.GetHexesInRange(grid, origin, range).Where(hex => hex != null && hex != origin && !hex.isOutOfBounds
                && (hex.GetOccupyingToken() == null || hex.GetOccupyingToken().isAttacker)
                && GroundPassCommon.ValidateStandardPassPath(grid, ball, hex, range, logFailures: false).IsValid).ToArray()
            : ((List<HexCell>)Invoke(ground, "GetGroundPassDecisionCandidateHexes"))
                .Where(ground.IsGroundPassTargetLegalForDecision).ToArray();
        IReadOnlyList<HexCell> Published() => firstTime
            ? ftp.GetLegalFirstTimePassTargetsForDecisionPreview()
            : ground.GetLegalGroundPassTargetsForDecisionPreview();

        var expected = FullValidation();
        Assert.That(expected.Count, Is.GreaterThan(0));
        Assert.That(Published(), Is.EquivalentTo(expected));
        CollectionAssert.DoesNotContain(Published(), Hex(0, 3));
        Measure(pass, side, expected.Count, FullValidation, Published);

        Place(defender, Hex(4 * side, 3));
        Assert.That(Published(), Is.EquivalentTo(FullValidation()), "recompute against current defender positions");
    }

    private static void Measure(string pass, int side, int count,
        Func<IReadOnlyList<HexCell>> baseline, Func<IReadOnlyList<HexCell>> optimized)
    {
        const int repeats = 15;
        double Sample(Func<IReadOnlyList<HexCell>> operation)
        {
            var timer = Stopwatch.StartNew();
            operation();
            return timer.Elapsed.TotalMilliseconds;
        }

        var before = new double[repeats];
        var after = new double[repeats];
        for (int i = 0; i < repeats; i++)
        {
            before[i] = Sample(baseline);
            after[i] = Sample(optimized);
        }
        Array.Sort(before);
        Array.Sort(after);
        TestContext.Out.WriteLine($"{pass} direction {side}, {count} targets: median {before[repeats / 2]:F3} -> {after[repeats / 2]:F3} ms");
    }
}
