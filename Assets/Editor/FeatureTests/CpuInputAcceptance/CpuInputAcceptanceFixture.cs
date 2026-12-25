using System.Collections;
using System.Linq;
using NUnit.Framework;

public sealed partial class GoalkeeperBoxEntryFixture
{
    /// <summary>With assistance on, the first [S] previews a free-kick shot and the second one takes it.</summary>
    public IEnumerator RunFreeKickShotNeedsTheListedSecondPress(int side)
    {
        Board(side);
        match.difficulty_level = 1;
        Place(attacker, Hex(8 * side));
        Place(defender, Hex(-10 * side, 8));
        ball.PlaceAtCell(attacker.currentHex);
        match.SetLastToken(attacker);
        Invoke(grid, "LoadPrecomputedShootingPaths");
        var freeKick = match.freeKickManager;
        Subscribe(freeKick); Subscribe(match.shotManager);
        match.currentState = MatchManager.GameState.FreeKickExecution;
        freeKick.isActivated = true;
        freeKick.isWaitingForExecution = true;
        // Left over from open play before the foul.
        match.shotManager.isAvailable = true;

        RoomActionCandidate Shot()
        {
            // Room asks the shot first and keeps the first of two equal keys, but only the free kick may answer here.
            var choices = new RoomDecisionContext { manager = nameof(FreeKickManager) };
            match.shotManager.PopulateRoomDecisionContext(choices);
            freeKick.PopulateRoomDecisionContext(choices);
            var shot = choices.actions.SingleOrDefault(action => action.isExecutableNow && action.key == "S");
            Assert.That(shot?.manager, Is.EqualTo(nameof(FreeKickManager)));
            return shot;
        }

        Assert.That(Shot()?.step, Is.EqualTo(RoomDecisionStep.ChooseActionType));
        Assert.That(input.TryExecuteSyntheticKeyPress("S", "Free kick shot", out string error), Is.True, error);
        Assert.That(match.shotManager.isWaitingForShotCommitConfirmation, Is.True, "the first press previews the shot");
        Assert.That(Shot()?.step, Is.EqualTo(RoomDecisionStep.Confirm), "the CPU must be offered the press that takes the shot");
        Assert.That(input.TryExecuteSyntheticKeyPress("S", "Free kick shot", out error), Is.True, error);
        Assert.That(match.shotManager.isWaitingForTargetSelection, Is.True, "the second press starts the shot");
        Assert.That(freeKick.isWaitingForExecution, Is.False);

        Assert.That(input.TryExecuteSyntheticHexClick(Hex(19 * side), "Free kick aim", out error), Is.True,
            "a valid goal target must be reported as accepted: " + error);
        Assert.That(match.shotManager.isWaitingForTargetSelection, Is.False);
        yield break;
    }

    public IEnumerator RunKickoffTakerClickIsAccepted(int side)
    {
        Board(side);
        Place(attacker, Hex(-2 * side)); Place(defender, Hex(6 * side, 1));
        ball.PlaceAtCell(Hex(0));
        var kickoff = Add<KickoffManager>(); match.kickoffManager = kickoff; input.kickoffManager = kickoff;
        kickoff.ball = ball; kickoff.hexGrid = grid; kickoff.playerTokenManager = match.playerTokenManager;
        kickoff.freeKickManager = match.freeKickManager; kickoff.groundBallManager = ground;
        kickoff.movementPhaseManager = movement; kickoff.headerManager = match.shotManager.headerManager;
        Subscribe(kickoff); Subscribe(ground);
        match.currentState = MatchManager.GameState.PostGoalKickOffSetup;
        kickoff.StartPostGoalKickoffSetupPhase();
        LegacyKey("Return"); LegacyKey("Return");
        Assert.That(match.currentState, Is.EqualTo(MatchManager.GameState.KickOffTakerSelection));

        Assert.That(input.TryExecuteSyntheticTokenClick(defender, "Kickoff taker", out _), Is.False, "a defender cannot take it");
        Assert.That(input.TryExecuteSyntheticTokenClick(attacker, "Kickoff taker", out string error), Is.True, error);
        yield return Until(() => ground.isActivated, "the taker starts the kick-off pass");
        Assert.That(attacker.GetCurrentHex(), Is.SameAs(Hex(0)));
    }
}
