using System.Collections;
using System.Linq;
using NUnit.Framework;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunExperiencedActionTimeout(bool passSelected)
    {
        Board(1);
        Place(attacker, Hex(0));
        Place(defender, Hex(-10, 8));
        ball.PlaceAtCell(attacker.currentHex);
        match.SetLastToken(attacker);
        match.difficulty_level = 3;
        match.isClockRunning = true;
        match.currentState = MatchManager.GameState.EndOfMovementPhase;
        match.RefreshAvailableActionsForCurrentState();
        Subscribe(ground);
        Subscribe(movement);

        if (passSelected) LegacyKey("P");
        match.RefreshDecisionTiming();
        var decision = match.DecisionTiming.Current;
        Assert.That(decision.kind, Is.EqualTo(passSelected ? DecisionKind.StandardPassTarget : DecisionKind.SelectNextAction));
        match.AdvanceOnlineAuthorityTime(decision.remaining);
        var atExpiry = match.OnlineRegulationSeconds;

        match.AdvanceOnlineAuthorityTime(.25f);
        Assert.That(match.OnlineRegulationSeconds, Is.EqualTo(atExpiry));
        Assert.That(movement.isActivated, Is.False);

        match.AdvanceOnlineAuthorityTime(.25f);
        if (passSelected)
        {
            Assert.That(match.OnlineRegulationSeconds, Is.EqualTo(atExpiry));
            Assert.That(ground.isAwaitingTargetSelection, Is.True);
            Assert.That(match.DecisionTiming.Current.id, Is.EqualTo(decision.id));
        }
        else
        {
            Assert.That(movement.isActivated && movement.isCommitted, Is.True);
            Assert.That(match.DecisionTiming.HoldsMatchClock, Is.False);
            match.AdvanceOnlineAuthorityTime(.25f);
            Assert.That(match.OnlineRegulationSeconds, Is.GreaterThan(atExpiry));
        }
        yield break;
    }
    public IEnumerator RunExperiencedFinalThirdTimeout(string scenario)
    {
        Board(1);
        match.difficulty_level = 3;
        match.isClockRunning = true;
        Place(attacker, Hex(14));
        Place(defender, Hex(-13, 4));
        ball.PlaceAtCell(attacker.currentHex);
        match.SetLastToken(attacker);
        var mover = Token("F3 mover", true, false, 6);
        var spare = Token("F3 spare", true, false, 7);
        var origin = Hex(-14);
        var spareOrigin = Hex(-15, 4);
        Place(mover, origin);
        Place(spare, spareOrigin);
        var f3 = match.finalThirdManager;
        Subscribe(f3);
        f3.TriggerFinalThirdPhase();
        yield return Until(() => f3.OnlineDecisionStage == "select", "F3 attacker selection");
        match.RefreshDecisionTiming();
        var decision = match.DecisionTiming.Current;
        Assert.That(decision.kind, Is.EqualTo(DecisionKind.FinalThirdAttackingMovement));
        Assert.That(f3.OnlineSelectablePlayers.Length, Is.GreaterThan(1));
        Assert.That(decision.budget, Is.EqualTo(10f * f3.OnlineSelectablePlayers.Length));
        bool movementStarted = scenario != "stationary";
        bool onlineInput = scenario == "online-grace";
        bool duringGrace = scenario == "grace" || onlineInput;
        if (onlineInput) Assert.That(f3.TryExecuteOnlineFinalThird(OnlineFinalThirdIntent.SelectPlayer, mover), Is.True);
        else input.TryExecuteSyntheticHexClick(origin, "F3 timeout mover", out _);
        yield return Until(() => f3.OnlineDecisionStage == "target", "F3 selection acknowledged");
        var target = grid.highlightedHexes.First(hex => hex != origin
            && hex.GetOccupyingToken() == null && !hex.isOutOfBounds);
        if (!onlineInput)
        {
            Invoke(f3, "OnHoverReceived", null, target);
            Assert.That(target.HighlightReason, Is.EqualTo("MovementDestinationHover"));
            Invoke(f3, "OnHoverReceived", null, null);
            Assert.That(target.HighlightReason, Is.EqualTo("PaceAvailable"));
        }
        if (duringGrace)
        {
            match.AdvanceDecisionTiming(decision.remaining);
            match.AdvanceDecisionTiming(.25f);
            Assert.That(match.DecisionTiming.HoldsMatchClock, Is.True);
        }
        if (movementStarted)
        {
            if (onlineInput) Assert.That(f3.TryExecuteOnlineFinalThird(OnlineFinalThirdIntent.Move, target: target), Is.True);
            else input.TryExecuteSyntheticHexClick(target, "F3 timeout destination", out _);
            yield return Until(() => IsFinalThirdMoving(f3), "F3 move underway");
        }

        match.AdvanceDecisionTiming(duringGrace ? .25f : decision.remaining);
        Assert.That(decision.expired, Is.True);
        Assert.That(match.DecisionTiming.HoldsMatchClock, Is.EqualTo(!movementStarted));
        if (movementStarted)
        {
            yield return Until(() => !IsFinalThirdMoving(f3), "F3 move completes");
            Assert.That(mover.currentHex, Is.EqualTo(target));
            yield return Until(() =>
            {
                match.RefreshDecisionTiming();
                return match.DecisionTiming.Current?.id == decision.id;
            }, "remaining F3 moves retain the expired allowance");
            match.AdvanceDecisionTiming(0f);
        }

        match.AdvanceDecisionTiming(duringGrace ? 0f : .5f);
        yield return Until(() =>
        {
            match.RefreshDecisionTiming();
            return match.DecisionTiming.Current?.kind == DecisionKind.FinalThirdDefensiveMovement;
        }, "expired attacking F3 gives way to defense");
        Assert.That(mover.currentHex, Is.EqualTo(movementStarted ? target : origin));
        Assert.That(spare.currentHex, Is.EqualTo(spareOrigin));
        Assert.That(match.DecisionTiming.HoldsMatchClock, Is.False);
    }
    private static bool IsFinalThirdMoving(FinalThirdManager manager)
        => (bool)typeof(FinalThirdManager).GetField("isMovingToken", Private).GetValue(manager);
    public IEnumerator RunExperiencedLongKeeperPreview(int side)
    {
        Board(side);
        match.difficulty_level = 3;
        Place(awayGK, Hex(14 * side, -4));
        var rush = longBall.HandleGKLongBallMove();
        Assert.That(rush.MoveNext(), Is.True, "keeper can choose a destination");
        var destinations = longBall.OnlineGoalkeeperDestinations;
        Assert.That(destinations.Length, Is.GreaterThan(1));
        Assert.That(grid.highlightedHexes, Is.EquivalentTo(destinations));
        Assert.That(destinations.All(hex => hex.HighlightReason == "PaceAvailable"), Is.True);

        var hovered = destinations[0];
        Invoke(longBall, "OnHoverReceived", null, hovered);
        Assert.That(hovered.HighlightReason, Is.EqualTo("MovementDestinationHover"));
        Invoke(longBall, "OnHoverReceived", null, destinations[1]);
        Assert.That(hovered.HighlightReason, Is.EqualTo("PaceAvailable"));
        Assert.That(destinations[1].HighlightReason, Is.EqualTo("MovementDestinationHover"));
        yield break;
    }
}
