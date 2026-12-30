using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;

public sealed partial class GoalkeeperBoxEntryFixture
{
    /// <summary>
    /// The FINAL THIRD labels flash while somebody can move there. After both sides are done and the goalkeeper chooses [D] or
    /// [K] with the ball in their hands, nothing flashes any more.
    /// </summary>
    public IEnumerator RunFinalThirdLabels(int side, string how, string choice)
    {
        var finalThirds = match.finalThirdManager;
        var flashed = new HashSet<(int side, bool home)>();
        bool ended = false;
        IEnumerator Watch()
        {
            while (!ended)
            {
                if (finalThirds.isActivated && !finalThirds.isWaitingForWhatToDo
                    && finalThirds.TryGetPitchActionLabelState(out int third, out bool home))
                {
                    flashed.Add((third, home));
                    Assert.That(home, Is.EqualTo(finalThirds.IsInstructionExpectingHomeTeam()), "the colours of the team that moves");
                }
                yield return null;
            }
        }
        finalThirds.StartCoroutine(Watch());
        if (how == "held shot") yield return RunFreeKickSaveContinuation(side, "K");
        else
        {
            // Up to the goalkeeper's question what to do with the ball at their feet.
            yield return RunDeferredPickup(side, "direct", "ask");
            LegacyKey("H");
            flashed.Clear();
            LegacyKey("K");
            yield return Until(() => finalThirds.isActivated, "[K] starts the Final Thirds");
            yield return FinishPickupFinalThirds();
        }
        ended = true;

        Assert.That(finalThirds.isActivated && finalThirds.isWaitingForWhatToDo, Is.True, "the goalkeeper chooses");
        Assert.That(flashed, Is.Not.Empty, "the labels flash during the moves");
        Assert.That(finalThirds.IsInstructionExpectingHomeTeam(), Is.EqualTo(how != "held shot"), "the goalkeeper's team is asked");
        Assert.That(ball.GetCurrentHex().isInFinalThird, Is.Not.Zero, "the ball is in a Final Third");
        Assert.That(finalThirds.TryGetPitchActionLabelState(out _, out _), Is.False, "nobody can move, so nothing flashes");
        LegacyKey(choice);
        yield return null;
        Assert.That(finalThirds.isWaitingForWhatToDo, Is.False);
        Assert.That(finalThirds.TryGetPitchActionLabelState(out _, out _), Is.False);
    }
}
