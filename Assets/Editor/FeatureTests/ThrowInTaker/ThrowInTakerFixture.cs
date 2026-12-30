using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    /// <summary>One throw-in has one taker: whoever is accepted first. Nothing that comes while they are on the way changes that.</summary>
    public IEnumerator RunThrowInTaker(int side, string scenario)
    {
        Board(side);
        match.difficulty_level = 3;
        var spot = Hex(0, 12 * side);
        var second = Token("Second", true, false, 2);
        var firstHome = Hex(-4 * side, 8 * side);
        var secondHome = Hex(4 * side, 8 * side);
        Place(attacker, firstHome);
        Place(second, secondHome);
        Place(defender, Hex(0, -8 * side));
        PlayerToken onTheSpot = null;
        if (scenario == "occupied")
        {
            onTheSpot = Token("On the spot", true, false, 8);
            Place(onTheSpot, spot);
        }
        ball.PlaceAtCell(spot);
        var throwIn = CreateLegacyThrowInManager();
        yield return OfferThrowIn(throwIn, spot);

        var first = attacker;
        if (scenario == "time runs out first")
        {
            // The game chooses the lowest number when the time is up.
            first = second;
            second = attacker;
            (firstHome, secondHome) = (secondHome, firstHome);
            TimeRunsOut();
        }
        else
        {
            bool accepted = input.TryExecuteSyntheticTokenClick(first, "Throw-in taker test", out string error);
            if (scenario == "what is offered") Assert.That(accepted, Is.True, "the game says that it took the click: " + error);
        }
        yield return Until(() => (first.transform.position - firstHome.GetHexCenter()).magnitude > 1f, "the taker is on the way");
        Assert.That(throwIn.selectedThrower, Is.SameAs(first));
        Assert.That(first.currentHex, Is.Not.SameAs(spot), "still in the air");

        if (scenario == "what is offered")
        {
            var context = new RoomDecisionContext();
            throwIn.PopulateRoomDecisionContext(context);
            Assert.That(context.actions, Is.Empty, "no other taker is offered");
            Assert.That(throwIn.GetInstructions(), Does.Not.Contain("Select an outfield player"));
            yield break;
        }

        if (scenario == "time runs out later") TimeRunsOut();
        else
        {
            var clicked = scenario == "same player twice" ? first : second;
            input.TryExecuteSyntheticTokenClick(clicked, "Throw-in taker test", out _);
        }

        yield return FinishThrowInTaker(throwIn, first, second, spot, secondHome);
        if (onTheSpot != null) Assert.That(onTheSpot.currentHex, Is.Not.SameAs(spot), "whoever stood there makes room");
        if (scenario != "next throw-in") yield break;

        // The first throw-in ends, and the next one offers the choice again.
        for (int part = 0; part < 3 && movement.isActivated; part++)
        {
            bool attack = movement.isMovementPhaseAttack, defense = movement.isMovementPhaseDef;
            LegacyKey("X");
            yield return Until(() => !movement.isActivated || movement.isMovementPhaseAttack != attack
                || movement.isMovementPhaseDef != defense, "one part of the movement ends");
        }
        yield return Until(() => throwIn.isWaitingForOptionalMovementDecision, "the movement of the throw-in ends");
        var next = Hex(-6 * side, 12 * side);
        ball.PlaceAtCell(next);
        yield return OfferThrowIn(throwIn, next);
        input.TryExecuteSyntheticTokenClick(second, "Throw-in taker test", out _);
        yield return FinishThrowInTaker(throwIn, second, first, next, spot);
    }

    /// <summary>Nobody can win the ball before the throw: the opponents next to the taker have no tackle, and the taker stays.</summary>
    public IEnumerator RunNoTackleOnTheThrowInTaker(int side)
    {
        Board(side);
        match.difficulty_level = 3;
        var spot = Hex(0, 12 * side);
        Place(attacker, Hex(-4 * side, 8 * side));
        Place(defender, Hex(0, 11 * side));
        ball.PlaceAtCell(spot);
        var throwIn = CreateLegacyThrowInManager();
        yield return OfferThrowIn(throwIn, spot);
        input.TryExecuteSyntheticTokenClick(attacker, "Throw-in taker test", out _);
        yield return Until(() => movement.isActivated && movement.isMovementPhaseAttack, "the movement of the throw-in starts");
        input.TryExecuteSyntheticTokenClick(attacker, "Throw-in taker test", out _);
        Assert.That(movement.selectedToken, Is.Not.SameAs(attacker), "the taker stays");
        LegacyKey("X");
        yield return Until(() => movement.isMovementPhaseDef, "the defence moves");
        Assert.That(HexGridUtils.GetHexStepDistance(defender.currentHex, spot), Is.EqualTo(1));
        input.TryExecuteSyntheticTokenClick(defender, "Throw-in taker test", out _);
        Assert.That(movement.isWaitingForTackleDecisionWithoutMoving, Is.False);
        input.TryExecuteSyntheticKeyPress("T", "Throw-in taker test", out _);
        yield return null;
        Assert.That(movement.isWaitingForTackleDecision || movement.isWaitingForTackleRoll, Is.False);
        Assert.That(ball.GetCurrentHex(), Is.SameAs(spot));
        Assert.That(match.LastTokenToTouchTheBallOnPurpose, Is.SameAs(attacker));
    }

    private IEnumerator OfferThrowIn(ThrowInManager throwIn, HexCell spot)
    {
        throwIn.StartThrowInPreparation(spot, MatchManager.TeamInAttack.Home);
        yield return Until(() => throwIn.isWaitingForTakerSelection && !ball.IsCellMoveInProgress, "the choice of the taker is offered");
        match.RefreshDecisionTiming();
        Assert.That(match.DecisionTiming.Current.kind, Is.EqualTo(DecisionKind.ThrowInTakerSelection));
    }

    private IEnumerator FinishThrowInTaker(ThrowInManager throwIn, PlayerToken taker, PlayerToken other, HexCell spot, HexCell otherHome)
    {
        int before = MandatoryThrowInMovements();
        for (int phase = 0; phase < 2; phase++)
        {
            yield return Until(() => match.finalThirdManager.isActivated || throwIn.isRunningMandatoryMovement, "the taker arrives");
            yield return ForfeitLegacyFinalThirds();
        }
        yield return Until(() => movement.isActivated && movement.isMovementPhaseAttack, "the movement of the throw-in starts");
        // Longer than a jump: a second taker would have arrived by now.
        float later = Time.time + 1.5f;
        yield return Until(() => Time.time > later, "time for a second taker to arrive");
        Assert.That(throwIn.selectedThrower, Is.SameAs(taker));
        Assert.That(taker.currentHex, Is.SameAs(spot));
        Assert.That(spot.GetOccupyingToken(), Is.SameAs(taker));
        Assert.That(other.currentHex, Is.SameAs(otherHome), "the other player stays where they were");
        Assert.That(match.playerTokenManager.allTokens.Count(token => token.currentHex == spot), Is.EqualTo(1), "one player on the throw-in");
        Assert.That(ball.GetCurrentHex(), Is.SameAs(spot));
        Assert.That(match.LastTokenToTouchTheBallOnPurpose, Is.SameAs(taker));
        Assert.That(MandatoryThrowInMovements() - before, Is.EqualTo(1), "one movement phase starts");
    }

    private void TimeRunsOut()
    {
        // The time ends, then the short wait before the game chooses.
        match.AdvanceDecisionTiming(60);
        match.AdvanceDecisionTiming(60);
    }

    private int MandatoryThrowInMovements()
        => match.gameData.events.Count(item => item.kind == "restart.phase" && item.result?.outcome == "mandatory_movement_started");
}
