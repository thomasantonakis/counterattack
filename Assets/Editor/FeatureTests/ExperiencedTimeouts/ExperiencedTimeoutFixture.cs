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
    public IEnumerator RunExperiencedFinalThirdTimeout(bool movementStarted)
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
        input.TryExecuteSyntheticHexClick(origin, "F3 timeout mover", out _);
        yield return Until(() => f3.OnlineDecisionStage == "target", "F3 selection acknowledged");
        var target = grid.highlightedHexes.First(hex => hex != origin
            && hex.GetOccupyingToken() == null && !hex.isOutOfBounds);
        if (movementStarted)
        {
            input.TryExecuteSyntheticHexClick(target, "F3 timeout destination", out _);
            yield return Until(() => IsFinalThirdMoving(f3), "F3 move underway");
        }

        match.AdvanceDecisionTiming(decision.remaining);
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
        else
        {
            input.TryExecuteSyntheticHexClick(target, "F3 click after expiry", out _);
            Assert.That(IsFinalThirdMoving(f3), Is.False);
        }

        match.AdvanceDecisionTiming(.5f);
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
}
