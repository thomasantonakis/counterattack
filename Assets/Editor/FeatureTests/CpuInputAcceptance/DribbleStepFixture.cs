using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    /// <summary>[X] ends a dribble only between steps, also right after the goalkeeper's free move.</summary>
    public IEnumerator RunDribbleEndsOnlyAfterItsStep(int side)
    {
        Board(side);
        Subscribe(movement); Subscribe(keeper);
        movement.isActivated = true;
        movement.isMovementPhaseAttack = true;
        movement.selectedToken = attacker;
        movement.isDribblerRunning = true;
        movement.remainingDribblerPace = 3;
        var target = Hex(12 * side);
        bool finished = false;
        IEnumerator Step() { yield return movement.MoveTokenToHex(target); finished = true; }
        movement.StartCoroutine(Step());
        yield return Until(() => keeper.isActivated, "the box entry offers the goalkeeper a move");
        Assert.That(movement.isPlayerMoving, Is.True);
        var free = grid.highlightedHexes.First(hex => hex != awayGK.GetCurrentHex());
        Assert.That(input.TryExecuteSyntheticHexClick(free, "Goalkeeper free move", out string error), Is.True, error);
        yield return Until(() => !keeper.isActivated, "the goalkeeper has moved");
        Assert.That(input.TryExecuteSyntheticKeyPress("X", "End dribble", out _), Is.False, "the step is still moving");
        yield return Until(() => finished, "the dribble step finishes");
        Assert.That(attacker.GetCurrentHex(), Is.SameAs(target));
        Assert.That(movement.selectedToken, Is.SameAs(attacker), "the step must still know its player");
        Assert.That(movement.isPlayerMoving, Is.False);
    }
}
