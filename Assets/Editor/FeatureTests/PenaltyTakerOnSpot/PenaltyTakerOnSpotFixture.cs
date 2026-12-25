using System.Collections;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    /// <summary>The chosen taker already stands on the penalty spot, and the foul was elsewhere in the box.</summary>
    public IEnumerator RunPenaltyTakerAlreadyOnTheSpot(int side)
    {
        Board(side);
        Invoke(grid, "LoadPrecomputedShootingPaths");
        var spot = Hex(14 * side);
        Place(attacker, spot);
        ball.PlaceAtCell(Hex(16 * side, 5));
        var penalty = Add<PenaltyKickManager>();
        match.penaltyKickManager = penalty;
        penalty.Configure(match, grid, ball, movement, match.shotManager);
        penalty.StartPenaltyPreparation();
        yield return Until(() => awayGK.currentHex == Hex(18 * side), "the goalkeeper goes to the goal line");
        yield return null;
        Invoke(penalty, "OnClickReceived", attacker, spot);
        yield return Until(() => penalty.isWaitingForSetupPhase, "the taker is accepted");
        Assert.That(ball.GetCurrentHex(), Is.SameAs(spot), "the ball comes to the taker");
        Assert.That(match.LastTokenToTouchTheBallOnPurpose, Is.SameAs(attacker));
        for (int team = 0; team < 3; team++)
        {
            Invoke(penalty, "OnKeyReceived", new KeyPressData(KeyCode.Return, false, false, false));
            yield return null;
        }
        Assert.That(penalty.isActivated, Is.False, "the third confirmation ends the setup");
        Assert.That(match.shotManager.shotType, Is.EqualTo("penalty"));
    }
}
