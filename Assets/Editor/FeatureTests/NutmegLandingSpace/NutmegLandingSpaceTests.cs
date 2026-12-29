using System.Linq;
using System.Reflection;
using NUnit.Framework;

/// <summary>A nutmeg is only offered when the winner can go to a hex behind the defender. Without one the match cannot go on.</summary>
public sealed class NutmegLandingSpaceTests
{
    private GoalkeeperBoxEntryFixture board;

    [SetUp] public void SetUp() => board = new GoalkeeperBoxEntryFixture();
    [TearDown] public void TearDown() => board.Dispose();

    /// <summary>The first case froze a CPU match: the goalkeeper and the goal are behind the defender on the goal line.</summary>
    [TestCase(17, 3, 18, 3, 18, 2, false, TestName = "Only the goal behind the defender ({0},{1})")]
    [TestCase(17, 3, 18, 3, 16, 0, true, TestName = "A free hex on the goal line behind the defender ({0},{1})")]
    [TestCase(18, 1, 18, 2, 18, 3, true, TestName = "The dribbler stands in front of the goal and can walk in ({0},{1})")]
    [TestCase(10, 0, 11, 0, 16, 0, true, TestName = "Open field behind the defender ({0},{1})")]
    public void ANutmegNeedsAHexToGoTo(int x, int z, int defenderX, int defenderZ, int keeperX, int keeperZ, bool offered)
    {
        foreach (int side in new[] { 1, -1 })
        {
            HexCell At(int column, int row) => side > 0 ? board.Hex(column, row) : board.Hex(-column, column % 2 == 0 ? -row : -row - 1);
            board.Board(side);
            // The attacker first: the board starts with the attacker on one of these hexes.
            board.Place(board.attacker, At(x, z));
            board.Place(board.awayGK, At(keeperX, keeperZ));
            board.Place(board.defender, At(defenderX, defenderZ));
            board.ball.PlaceAtCell(board.attacker.GetCurrentHex());

            var victims = board.movement.GetNutmeggableDefenders(board.attacker, board.grid);
            Assert.That(victims.Contains(board.defender), Is.EqualTo(offered), $"offered, side {side}");

            // The hexes the game shows after the nutmeg is won.
            board.movement.repositionWinner = board.attacker;
            board.movement.repositionLoser = board.defender;
            typeof(MovementPhaseManager).GetMethod("FindRepositionHexes", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(board.movement, null);
            var beside = board.attacker.GetCurrentHex().GetNeighbors(board.grid);
            Assert.That(board.movement.repositionHexes.Any(hex => !beside.Contains(hex)), Is.EqualTo(offered), $"somewhere to go, side {side}");
        }
    }
}
