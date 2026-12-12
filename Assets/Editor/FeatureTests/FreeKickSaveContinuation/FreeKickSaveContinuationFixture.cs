using System.Collections;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunFreeKickSaveContinuation(int side, string choice)
    {
        Board(side);
        var origin = Hex(8 * side);
        Place(attacker, origin);
        Place(defender, Hex(-10 * side, 8));
        Place(awayGK, Hex(16 * side));
        attacker.shooting = 8;
        awayGK.saving = 10;
        awayGK.handling = 5;
        ball.PlaceAtCell(origin);
        match.SetLastToken(attacker);
        Invoke(grid, "LoadPrecomputedShootingPaths");
        Assert.That(origin.isInPenaltyBox, Is.Zero);

        AttachAuthoredPanels();
        var shot = match.shotManager;
        EnableForAuthoredPresentation(shot);
        Subscribe(match.finalThirdManager);
        match.currentState = MatchManager.GameState.FreeKickExecution;
        shot.StartFreeKickShotProcess(attacker);
        Assert.That(shot.isWaitingForTargetSelection, Is.True);
        input.TryExecuteSyntheticHexClick(Hex(19 * side), "Aim free kick", out _);
        yield return Until(() => shot.isWaitingForShotRoll, "free-kick shot roll");

        shot.StartCoroutine(shot.StartShotRoll(3));
        yield return DismissNativeShotResult();
        yield return Until(() => keeper.isActivated || shot.isWaitingForGKDiceRoll, "free-kick goalkeeper reaction");
        if (keeper.isActivated) LegacyKey("X");
        yield return Until(() => shot.isWaitingForGKDiceRoll, "free-kick save roll");
        shot.StartCoroutine(InvokeLegacyShotRoll("ResolveGKSavingAttempt", 6, CurrentLegacyShotInteraction()));
        yield return DismissNativeShotResult();
        yield return Until(() => shot.isWaitingforHandlingTest, "free-kick handling roll");
        shot.StartCoroutine(shot.ResolveHandlingTest(2));
        yield return DismissNativeShotResult();
        yield return Until(() => shot.isWaitingForSaveandHoldScenario, "keeper holds the free kick");

        Assert.That(match.teamInAttack, Is.EqualTo(MatchManager.TeamInAttack.Away));
        Assert.That(ball.GetCurrentHex(), Is.SameAs(awayGK.GetCurrentHex()));
        Assert.That(shot.GetInstructions(), Does.Contain("[Q]").And.Contain("[K]"));
        var decision = new RoomDecisionContext();
        shot.PopulateRoomDecisionContext(decision);
        Assert.That(decision.validKeys, Is.EquivalentTo(new[] { "Q", "K" }));
        LegacyKey(choice);
        Assert.That(shot.isWaitingForSaveandHoldScenario, Is.False);
        if (choice == "Q")
            Assert.That(ground.isActivated && ground.isQuickThrow, Is.True);
        else
        {
            yield return FinishPickupFinalThirds();
            Assert.That(match.finalThirdManager.isWaitingForWhatToDo, Is.True);
        }
    }
}
