using NUnit.Framework;

/// <summary>A high pass that lands where nobody can jump is a loose ball, not a ball at someone's feet.</summary>
[Category("UnreachedHighPass")]
public sealed class UnreachedHighPassTests
{
    private GoalkeeperBoxEntryFixture board;

    [SetUp] public void SetUp() => board = new GoalkeeperBoxEntryFixture();
    [TearDown] public void TearDown() => board.Dispose();

    [TestCase(1)]
    [TestCase(-1)]
    public void ADefenderWhoReachesItTriesToWinTheBallInsteadOfTackling(int side)
    {
        board.Board(side);
        var landing = board.Hex(-4 * side, -8);
        board.Place(board.attacker, board.Hex(0, 8));
        board.Place(board.defender, board.Hex(2 * side, 8));
        board.ball.PlaceAtCell(landing);
        board.match.attackHasPossession = true;
        board.match.SetHangingPass("aerial", board.attacker);
        var header = board.match.shotManager.headerManager.FindEligibleHeaderTokens(landing);
        while (header.MoveNext()) { }
        Assert.That(board.movement.isActivated, Is.True, "play goes on with a Movement Phase");
        Assert.That(board.movement.isMovementPhaseAttack, Is.True, "the team that played the high pass moves first");
        Assert.That(board.match.teamInAttack, Is.EqualTo(MatchManager.TeamInAttack.Home));
        Assert.That(board.movement.isCommitted, Is.True, "it cannot be changed for another action");
        Assert.That(board.ground.isAvailable || board.ftp.isAvailable || board.high.isAvailable || board.longBall.isAvailable
            || board.match.shotManager.isAvailable, Is.False, "nothing else is offered");
        Assert.That(board.match.attackHasPossession, Is.False);

        board.movement.isMovementPhaseAttack = false;
        board.movement.isMovementPhaseDef = true;
        var beside = landing.GetNeighbors(board.match.hexGrid)[0];
        board.Place(board.defender, beside);
        board.movement.selectedToken = board.defender;
        board.movement.ballHex = landing;
        board.movement.ResolveMovement(beside, new System.Collections.Generic.List<HexCell> { beside });
        Assert.That(board.movement.isWaitingForTackleDecision, Is.False);
        Assert.That(board.movement.isWaitingForInterceptionDiceRoll, Is.True);
    }
}
