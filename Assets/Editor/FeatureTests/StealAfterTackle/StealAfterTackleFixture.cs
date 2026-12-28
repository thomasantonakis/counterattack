using System.Collections;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    /// <summary>
    /// A defender wins the ball with a second opponent next to them. Whoever stays keeps it without a roll. A step into the
    /// reach of the second opponent gives that player one, and never the player who lost the ball.
    /// </summary>
    public IEnumerator RunStealAfterTackle(int side, string step)
    {
        Board(side);
        var second = Token("Second", attacker.isHomeTeam, false, 6);
        HexCell won = Hex(0), near = null, away = null;
        Place(attacker, Hex(side));
        Place(defender, won);
        ball.PlaceAtCell(attacker.currentHex);
        // The second opponent stands next to the winner, and next to one of the hexes the winner can step to.
        foreach (HexCell place in won.GetNeighbors(grid))
        {
            if (place == null || place.GetOccupyingToken() != null) continue;
            near = away = null;
            foreach (HexCell exit in attacker.currentHex.GetNeighbors(grid))
            {
                if (exit == null || exit == won || exit == place || exit.GetOccupyingToken() != null) continue;
                if (HexGridUtils.GetHexStepDistance(exit, place) == 1) near = exit; else away = exit;
            }
            if (near == null || away == null) continue;
            Place(second, place);
            break;
        }
        Assert.That(HexGridUtils.GetHexStepDistance(second.currentHex, won), Is.EqualTo(1));

        match.currentState = MatchManager.GameState.MovementPhase;
        movement.isActivated = true; movement.isMovementPhaseDef = true;
        movement.selectedToken = movement.selectedDefender = defender;
        movement.isWaitingForTackleDecision = true;
        Invoke(movement, "OnKeyReceived", new KeyPressData(KeyCode.T, false, false, false));
        movement.PerformTackleDiceRoll(true, 6);
        movement.PerformTackleDiceRoll(false, 2);
        yield return Until(() => movement.isWaitingForReposition, "the winner of the tackle may step");
        if (step == "stay") Invoke(movement, "OnKeyReceived", new KeyPressData(KeyCode.X, false, false, false));
        else
        {
            var move = (Task)Invoke(movement, "AsyncRepositionTokenToHex", step == "near" ? near : away);
            yield return Until(() => move.IsCompleted, "the step ends");
        }
        yield return Until(() => movement.isWaitingForInterceptionDiceRoll || !movement.isActivated, "a steal is offered or the phase ends");
        if (step == "near")
        {
            Assert.That(movement.isWaitingForInterceptionDiceRoll, Is.True);
            Assert.That(movement.eligibleDefenders, Is.EquivalentTo(new[] { second }));
            yield break;
        }
        Assert.That(movement.isWaitingForInterceptionDiceRoll, Is.False);
        Assert.That(match.currentState, Is.EqualTo(MatchManager.GameState.SuccessfulTackle));
        Assert.That(ball.GetCurrentHex(), Is.SameAs(step == "stay" ? won : away));
        Assert.That(defender.isAttacker, Is.True);
    }
}
