using System.Collections;
using System.Linq;
using NUnit.Framework;

public sealed partial class GoalkeeperBoxEntryFixture
{
    /// <summary>The moment that froze a CPU match: the only hexes behind the defender on the goal line are in the goal.</summary>
    public IEnumerator RunNutmegIntoGoal(int side, bool pastTheGoalkeeper)
    {
        HexCell At(int x, int z) => side > 0 ? Hex(x, z) : Hex(-x, x % 2 == 0 ? -z : -z - 1);
        var players = LoadLegacyRoster(side); var dribbler = players["Yaneva"];
        var goalkeeper = players.Values.Single(t => !t.isHomeTeam && t.IsGoalKeeper && t.isPlaying && t.GetCurrentHex() != null);
        var victim = pastTheGoalkeeper ? goalkeeper : players["Paterson"];
        var beside = pastTheGoalkeeper ? players["Paterson"] : goalkeeper;
        Place(dribbler, At(17, 3)); Place(beside, At(18, 2)); Place(victim, At(18, 3));
        ball.PlaceAtCell(dribbler.currentHex); match.SetLastToken(dribbler);
        AttachAuthoredPanels(); EnableForAuthoredPresentation(movement); EnableForAuthoredPresentation(loose);
        yield return AttachLegacyGoalFlow();
        match.BroadcastSafeEndofMovementPhase(false, false); LegacyKey("M");
        input.TryExecuteSyntheticHexClick(dribbler.currentHex, "Nutmeg into goal", out _);
        Assert.That(movement.isWaitingForNutmegDecisionWithoutMoving, Is.True, "the nutmeg is offered");
        LegacyKey("N");
        Assert.That(movement.nutmegVictim, Is.SameAs(victim));
        movement.PerformTackleDiceRoll(true, 2);
        yield return null;
        movement.PerformTackleDiceRoll(false, new RollInputOverride { hasOverride = true, roll = 6, isJackpot = false });
        yield return DismissLegacyDuel(false);
        yield return Until(() => movement.isWaitingForReposition, "the dribbler wins the nutmeg and has to go on");
        Assert.That(movement.repositionHexes, Is.EquivalentTo(new[] { At(19, 2), At(19, 3) }));

        input.TryExecuteSyntheticKeyPress("X", "Nutmeg into goal", out _);
        Assert.That(movement.isWaitingForReposition, Is.True, "staying is not allowed after a nutmeg");
        input.TryExecuteSyntheticHexClick(At(19, 3), "Nutmeg into goal", out _);
        yield return Until(() => match.goalFlowManager.isActivated && !movement.isActivated, "stepping into the goal scores and ends the movement phase");
        Assert.That(match.gameData.stats.homeTeamStats.totalGoals, Is.EqualTo(1));
        Assert.That(match.gameData.stats.GetPlayerStats(dribbler).goals, Is.EqualTo(1));
        Assert.That(movement.isNutmegInProgress || movement.isWaitingForReposition, Is.False);
        yield return WaitForLegacyGoalReset();
        Assert.That(match.currentState, Is.EqualTo(MatchManager.GameState.PostGoalKickOffSetup));
    }
}
