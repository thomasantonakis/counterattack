using System.Collections;
using NUnit.Framework;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunHighPassOffside(int side, bool selectAll)
    {
        Board(side);
        Place(attacker, Hex(0));
        attacker.highPass = 6;
        ball.PlaceAtCell(attacker.currentHex);
        var landing = Hex(8 * side);
        var receiver = Token("Offside receiver", true, false, 10);
        Place(receiver, landing);
        Place(defender, Hex(7 * side));
        Place(Token("Onside challenger", true, false, 11), Hex(7 * side, 1));

        var header = match.shotManager.headerManager;
        Subscribe(high);
        Subscribe(header);
        Subscribe(match.finalThirdManager);
        Subscribe(movement);
        match.BroadcastSafeEndofMovementPhase(false, false);
        LegacyKey("C");
        Assert.That(input.TryExecuteSyntheticHexClick(landing, "High Pass offside", out string error), Is.True, error);
        Assert.That(input.TryExecuteSyntheticHexClick(landing, "High Pass offside", out error), Is.True, error);
        Assert.That(match.offsideManager.IsTokenOffside(receiver), Is.True);
        yield return Until(() => high.isWaitingForAttackerSelection, "High Pass attacker move");
        LegacyKey("X");
        yield return Until(() => high.isWaitingForDefenderSelection, "High Pass defender move");
        LegacyKey("X");
        yield return Until(() => high.isWaitingForAccuracyRoll, "High Pass accuracy roll");
        high.PerformAccuracyRoll(6);
        yield return Until(() => !high.isActivated, "High Pass lands");
        yield return ForfeitLegacyFinalThirds();

        yield return Until(() => header.isWaitingForAttackerSelection, "contested header nominations");
        Assert.That(ball.GetCurrentHex(), Is.SameAs(landing));
        Assert.That(header.GetInstructions(), Does.Contain("jump for the header"));
        if (selectAll)
            LegacyKey("A");
        else
            input.TryExecuteSyntheticHexClick(landing, "Nominate offside receiver", out _);
        yield return null;

        Assert.That(match.teamInAttack, Is.EqualTo(MatchManager.TeamInAttack.Away));
        Assert.That(ball.GetCurrentHex(), Is.SameAs(landing));
        Assert.That(match.freeKickManager.IsIndirectFreeKick, Is.True);
        Assert.That(match.freeKickManager.isWaitingForKickerSelection, Is.True);
        Assert.That(match.freeKickManager.GetInstructions(), Does.Contain("FK:"));
        Assert.That(header.GetInstructions(), Is.Empty);
        Assert.That(header.isActivated || header.isWaitingForAttackerSelection || header.isWaitingForDefenderSelection, Is.False);
    }
}
