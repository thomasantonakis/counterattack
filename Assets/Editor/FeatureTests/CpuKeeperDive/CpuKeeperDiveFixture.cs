using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    /// <summary>A dribbler enters the goalkeeper's reach. The CPU must answer the dive and roll for it.</summary>
    public IEnumerator RunCpuKeeperAnswersDribbler(int side, bool dives)
    {
        Board(side);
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

        Place(attacker, Hex(12 * side, -3));
        Place(awayGK, Hex(12 * side));
        ball.PlaceAtCell(attacker.currentHex);
        Subscribe(movement);
        movement.ActivateMovementPhase();
        movement.selectedToken = attacker;
        bool stopped = false;
        movement.StartCoroutine(Observe(movement.MoveTokenToHex(Hex(12 * side, -2), attacker), () => stopped = true));
        yield return Until(() => movement.isWaitingForGKWallDiveDecision, "the dribbler reaches the goalkeeper");
        Assert.That(movement.isPlayerMoving, Is.True, "the dribble waits for the answer");
        if (dives)
        {
            Invoke(movement, "OnKeyReceived", new KeyPressData(KeyCode.D, false, false, false));
            Assert.That(movement.isWaitingForTackleRoll, Is.True);
        }

        yield return Until(() =>
        {
            bool answered = dives ? !movement.isWaitingForTackleRoll : !movement.isWaitingForGKWallDiveDecision;
            if (!answered) Invoke(turns, "UpdateInstructionText");
            return answered;
        }, dives ? "both CPUs roll" : "the CPU goalkeeper answers");
        if (dives) yield break;
        yield return Until(() => stopped || movement.isWaitingForTackleRoll, "the dribble or the dive goes on");
    }
}
