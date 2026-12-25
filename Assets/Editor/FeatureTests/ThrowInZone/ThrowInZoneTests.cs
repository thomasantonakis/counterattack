using System.Linq;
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

    [Test]
    public void NoDefenderMayMoveWithinTwoHexesOfTheTaker()
    {
        board.Place(board.defender, board.Hex(0, 8));
        board.movement.HandleTokenSelection(board.defender);
        var context = new RoomDecisionContext();
        board.movement.PopulateRoomDecisionContext(context);
        var spot = board.attacker.GetCurrentHex();
        var targets = context.actions.Where(action => action.targetHex != null && action.isExecutableNow)
            .Select(action => HexGridUtils.GetHexStepDistance(action.targetHex, spot)).ToList();
        Assert.That(targets, Is.Not.Empty);
        Assert.That(targets.Min(), Is.EqualTo(3), "The third hex is free, the two around the taker are not");
    }

    [TestCase("stunned")]
    [TestCase("jumped")]
    [TestCase("moved")]
    [TestCase("surrounded")]
    public void ADefenderWhoCannotMoveDoesNotStopThePhase(string reason)
    {
        if (reason == "stunned") board.movement.stunnedTokens.Add(board.defender);
        else if (reason == "jumped") board.match.shotManager.headerManager.defenderWillJump.Add(board.defender);
        else if (reason == "surrounded")
        {
            int number = 30;
            foreach (var hex in board.defender.GetCurrentHex().GetNeighbors(board.match.hexGrid))
                if (hex != null && !hex.isOutOfBounds && hex.GetOccupyingToken() == null)
                    board.Place(board.Token($"Ring {number}", board.attacker.isHomeTeam, false, number++), hex);
        }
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
