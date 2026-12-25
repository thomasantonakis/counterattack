using System.Collections;
using System.Threading.Tasks;
using NUnit.Framework;
using TMPro;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    /// <summary>A duel winner repositions into the box; the CPU must answer the goalkeeper's free move.</summary>
    public IEnumerator RunCpuKeeperAnswersReposition(int side)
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

        var target = Hex(12 * side);
        movement.repositionWinner = attacker;
        movement.repositionLoser = defender;
        Place(defender, Hex(11 * side, -1));
        Invoke(movement, "FindRepositionHexes");
        Assert.That(movement.repositionHexes, Does.Contain(target));
        movement.isWaitingForReposition = true;
        var reposition = (Task)Invoke(movement, "AsyncRepositionTokenToHex", target);
        yield return Until(() => keeper.isActivated, "the box entry offers the goalkeeper a move");
        Assert.That(movement.IsResolvingReposition, Is.True);
        Assert.That(turns.GetCurrentInstructionSnapshotForLog().manager, Is.EqualTo(nameof(GoalKeeperManager)));

        yield return Until(() =>
        {
            if (!reposition.IsCompleted) Invoke(turns, "UpdateInstructionText");
            return reposition.IsCompleted;
        }, "the CPU answers and the reposition finishes");
        Assert.That(keeper.isActivated, Is.False);
        Assert.That(attacker.currentHex, Is.SameAs(target));
        Assert.That(ball.GetCurrentHex(), Is.SameAs(target));
    }
}
