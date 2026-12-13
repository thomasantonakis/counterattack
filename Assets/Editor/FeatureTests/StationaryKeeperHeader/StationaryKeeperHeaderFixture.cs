using System.Collections;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunStationaryKeeperHeader(int side, bool staleNomination)
    {
        Board(side);
        var landing = Hex(11 * side);
        var keeperHex = Hex(13 * side);
        var receiver = Token("High Pass receiver", true, false, 10);
        Place(attacker, Hex(0));
        Place(receiver, landing);
        Place(awayGK, keeperHex);
        Place(defender, Hex(11 * side, 5));
        attacker.highPass = 6;
        receiver.heading = 4;
        awayGK.aerial = 4;
        ball.PlaceAtCell(attacker.currentHex);
        match.isClockRunning = true;

        var header = match.shotManager.headerManager;
        AttachAuthoredPanels();
        EnableForAuthoredPresentation(high);
        EnableForAuthoredPresentation(header);
        Subscribe(match.finalThirdManager);
        Subscribe(movement);
        match.BroadcastSafeEndofMovementPhase(false, false);
        LegacyKey("C");
        Assert.That(input.TryExecuteSyntheticHexClick(landing, "Stationary keeper challenge", out string error), Is.True, error);
        Assert.That(input.TryExecuteSyntheticHexClick(landing, "Stationary keeper challenge", out error), Is.True, error);
        yield return Until(() => high.isWaitingForAttackerSelection, "High Pass attacker move");
        LegacyKey("X");
        yield return Until(() => high.isWaitingForDefenderSelection, "High Pass defender move");
        LegacyKey("X");
        yield return Until(() => high.isWaitingForAccuracyRoll, "High Pass accuracy roll");
        input.SimulateKeyDataPress(KeyCode.Alpha6, shift: true, ctrl: true);
        yield return DismissLegacyDuel(false);
        yield return Until(() => high.isWaitingForDefGKChallengeDecision, "stationary rush is offered");
        Assert.That(landing.isInPenaltyBox, Is.Zero);
        Assert.That(keeperHex.isInPenaltyBox, Is.EqualTo(side));
        // Recreate the obsolete header wait shown on the tester's clock banner.
        // Old builds could retain it when a previous nomination ended in offside.
        if (staleNomination) header.isWaitingForAttackerSelection = true;
        LegacyKey("G");
        yield return Until(() => !high.isActivated, "stationary rush commits");
        yield return ForfeitLegacyFinalThirds();
        yield return Until(() => header.isWaitingForHeaderRoll, "attacker's first header roll");

        Assert.That(awayGK.currentHex, Is.SameAs(keeperHex));
        Assert.That(header.headerChallengePanel.IsOpen, Is.True);
        Assert.That(header.tokenRolling, Is.SameAs(receiver));
        Assert.That(header.headerChallengePanel.defenders[2].attribute.text, Does.Contain("Heading: 0"));
        input.SimulateKeyDataPress(KeyCode.Alpha6, shift: true, ctrl: true);
        Assert.That(header.tokenScores.ContainsKey(receiver), Is.True, "The panel must route roll input to the attacker.");
        Assert.That(header.tokenScores[receiver].totalScore, Is.EqualTo(10));
        yield return Until(() => header.isWaitingForHeaderRoll && header.tokenRolling == awayGK, "keeper's header roll");
        input.SimulateKeyDataPress(KeyCode.Alpha1, shift: true, ctrl: true);
        Assert.That(header.tokenScores.ContainsKey(awayGK), Is.True, "The panel must route the second roll to the keeper.");
        Assert.That(header.tokenScores[awayGK].totalScore, Is.EqualTo(1));
        yield return Until(() => header.headerChallengePanel.outcome.text.Length > 0, "header result");
        LegacyKey("Escape");
        yield return Until(() => header.isWaitingForHeaderTargetSelection, "attacker wins and can choose a headed pass");
        Assert.That(header.challengeWinner, Is.SameAs(receiver));
        Assert.That(match.DecisionTiming.Capture().decisions,
            Has.None.Matches<DecisionTimingState>(state => state.kind == DecisionKind.HighPassAttackingJumpers && !state.inactive));
    }
}
