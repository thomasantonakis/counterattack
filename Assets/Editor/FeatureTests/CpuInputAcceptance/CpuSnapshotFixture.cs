using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    /// <summary>
    /// A CPU dribbler has just made a step in the penalty area, so the game offers a snapshot, with or without pace left.
    /// Under pressure and in front of goal the CPU shoots. A weak shooter at a poor angle with nobody near goes on with the
    /// run, and does not give up the pace that is left.
    /// </summary>
    public IEnumerator RunCpuDecidesOnTheSnapshot(int side, bool pressed, int paceLeft)
    {
        Board(side);
        Invoke(grid, "LoadPrecomputedShootingPaths");
        var settings = match.gameData.gameSettings;
        settings.gameMode = ApplicationManager.SinglePlayerGameMode;
        settings.homeTeamControl = settings.awayTeamControl = "CPU";
        settings.homeRoomPersona = settings.awayRoomPersona = "Codex Tactician Ultra Hard";
        var decisions = Add<RoomDecisionManager>();
        decisions.decisionText = Child("Decision text").AddComponent<TextMeshProUGUI>();
        var turns = Add<GameDebugMonitor>();
        turns.matchManager = match;
        turns.movementPhaseManager = movement;
        turns.goalKeeperManager = keeper;
        turns.hexgrid = grid;
        turns.roomDecisionManager = decisions;

        attacker.shooting = pressed ? 5 : 1; attacker.dribbling = pressed ? 1 : 5; attacker.pace = 5;
        defender.tackling = 6; defender.pace = 5;
        var start = pressed ? Hex(13 * side) : Hex(15 * side, 6);
        var offered = pressed ? Hex(14 * side) : Hex(16 * side, 6);
        offered.isDifficultShotPosition = !pressed;
        if (!pressed) Place(awayGK, Hex(18 * side));
        Place(attacker, start);
        Place(defender, pressed ? Hex(14 * side, 4) : Hex(-12 * side, 5));
        ball.PlaceAtCell(attacker.currentHex);
        Subscribe(movement);
        movement.ActivateMovementPhase();
        movement.selectedToken = attacker;
        movement.isDribblerRunning = true;
        movement.remainingDribblerPace = paceLeft + 1;
        // The CPU chose this run itself, so its list is locked to the run.
        Set(decisions, "executionLockActionType", RoomActionType.StartMovement);
        movement.StartCoroutine(movement.MoveTokenToHex(offered, attacker));
        yield return Until(() => movement.isWaitingForSnapshotDecision, "the snapshot is offered");
        Assert.That(attacker.currentHex, Is.SameAs(offered));
        Assert.That(movement.remainingDribblerPace, Is.EqualTo(paceLeft));

        var shots = match.shotManager;
        yield return Until(() =>
        {
            bool decided = shots.isActivated || attacker.currentHex != offered || !movement.isWaitingForSnapshotDecision;
            if (!decided) Invoke(turns, "UpdateInstructionText");
            return decided;
        }, "the CPU decides");
        string chosen = (string)typeof(RoomDecisionManager).GetField("lastAutomatedSelectedAction", Private).GetValue(decisions);
        if (pressed)
        {
            Assert.That(shots.isActivated, Is.True, $"the CPU chose {chosen}");
            yield break;
        }
        yield return Until(() => attacker.currentHex != offered || !movement.isDribblerRunning, "the run goes on");
        Assert.That(shots.isActivated, Is.False, $"the CPU chose {chosen}");
        Assert.That(attacker.currentHex, Is.Not.SameAs(offered), $"the CPU gave up {paceLeft} pace: {chosen}");
    }
}
