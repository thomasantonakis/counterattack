using System.Collections;
using NUnit.Framework;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunFreeKickWithDeferredTaker(int side)
    {
        Board(side);
        var freeKick = match.freeKickManager;
        Subscribe(freeKick);
        var restart = Hex(11 * side, -5);
        freeKick.StartFreeKickPreparation(restartSpot: restart);
        Assert.That(freeKick.GetInstructions(), Does.Contain("[X] to skip initial placement"));
        LegacyKey("X");

        foreach (var phase in new[]
        {
            MatchManager.GameState.FreeKickAttGK,
            MatchManager.GameState.FreeKickDefGK1,
            MatchManager.GameState.FreeKickAtt1,
            MatchManager.GameState.FreeKickDef1,
            MatchManager.GameState.FreeKickAtt2,
            MatchManager.GameState.FreeKickDef2,
            MatchManager.GameState.FreeKickAtt3,
            MatchManager.GameState.FreeKickDef3,
            MatchManager.GameState.FreeKickDefGK2
        })
        {
            yield return NativeFreeKickState(phase);
            if (phase == MatchManager.GameState.FreeKickAtt1)
            {
                Assert.That(freeKick.GetInstructions(), Does.Contain("Potential Kicker(s): none"));
                Assert.That(freeKick.GetInstructions(), Does.Contain("place one before taking the kick"));
            }
            LegacyKey("X");
        }

        yield return Until(() => match.currentState == MatchManager.GameState.FreeKickDefineKicker
            && freeKick.isWaitingForKickerSelection, "empty final setup requires a taker");
        Assert.That(freeKick.GetInstructions(), Does.Not.Contain("[X]"));
        LegacyKey("X");
        yield return null;
        Assert.That(freeKick.isWaitingForExecution, Is.False);
        Assert.That(freeKick.isWaitingForKickerSelection, Is.True);

        input.TryExecuteSyntheticHexClick(attacker.currentHex, "Free-kick deferred taker test", out _);
        yield return Until(() => freeKick.isWaitingForExecution, "outfield taker moves next to the ball");
        Assert.That(freeKick.selectedKicker, Is.SameAs(attacker));
        Assert.That(ball.GetCurrentHex(), Is.SameAs(restart));
        Assert.That(HexGridUtils.GetHexStepDistance(attacker.currentHex, restart), Is.EqualTo(1));
    }
}
