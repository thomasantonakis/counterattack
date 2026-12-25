using NUnit.Framework;

/// <summary>Defenders must move away from a throw-in, but one who cannot move must not stop the match.</summary>
[Category("ThrowInZone")]
public sealed class ThrowInZoneTests
{
    private GoalkeeperBoxEntryFixture board;

    [SetUp]
    public void SetUp()
    {
        board = new GoalkeeperBoxEntryFixture();
        board.Board(1);
        var spot = board.Hex(0, 12);
        board.Place(board.attacker, spot);
        board.ball.PlaceAtCell(spot);
        board.Place(board.defender, board.Hex(0, 11));
        board.movement.isActivated = board.movement.isMovementPhaseDef = true;
        board.movement.isMovementPhaseAttack = board.movement.isMovementPhase2f2 = false;
        board.movement.isAwaitingTokenSelection = true;
        board.movement.ApplyThrowInRestrictions(board.attacker, spot, 2, true);
    }

    [TearDown]
    public void TearDown()
    {
        board.movement.ClearThrowInRestrictions();
        board.Dispose();
    }

    [Test]
    public void ADefenderWhoCanMoveMustLeaveFirst()
    {
        board.movement.ForfeitTeamMovementPhase();
        Assert.That(board.movement.isMovementPhaseDef, Is.True, "[X] is refused");
        board.Place(board.defender, board.Hex(0, 8));
        board.movement.ForfeitTeamMovementPhase();
        Assert.That(board.movement.isMovementPhaseDef, Is.False);
    }

    [TestCase("stunned")]
    [TestCase("jumped")]
    [TestCase("moved")]
    public void ADefenderWhoCannotMoveDoesNotStopThePhase(string reason)
    {
        if (reason == "stunned") board.movement.stunnedTokens.Add(board.defender);
        else if (reason == "jumped") board.match.shotManager.headerManager.defenderWillJump.Add(board.defender);
        else board.movement.movedTokens.Add(board.defender);
        var teamMate = board.defender == board.homeGK || board.homeGK.isAttacker ? board.awayGK : board.homeGK;
        board.movement.HandleTokenSelection(teamMate);
        Assert.That(board.movement.selectedToken, Is.SameAs(teamMate), "team-mates may move");
        board.movement.selectedToken = null;
        board.movement.isAwaitingHexDestination = false;
        board.movement.ForfeitTeamMovementPhase();
        Assert.That(board.movement.isMovementPhaseDef, Is.False, "[X] ends the defenders' movement");
    }
}
