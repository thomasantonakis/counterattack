using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

/// <summary>
/// The owner's rule of 29 December 2026. The three hexes around the defender that the dribbler does not touch are where a
/// nutmeg leads. A free one is enough, on the pitch or in the goal the dribbler attacks. The offer and the choice agree.
/// </summary>
public sealed class NutmegLandingSpaceTests
{
    private GoalkeeperBoxEntryFixture board;

    [SetUp] public void SetUp() => board = new GoalkeeperBoxEntryFixture();
    [TearDown] public void TearDown() => board.Dispose();

    // Dribbler, defender, and another defender who takes one of the hexes behind. Then the hexes to choose from.
    [TestCase(17, 3, 18, 3, 18, 2, "19,2 19,3", TestName = "On the goal line, the goalkeeper beside the defender ({0},{1})")]
    [TestCase(17, 0, 18, 0, 16, 5, "18,-1 19,-1 19,0", TestName = "On the goal line in front of the goal ({0},{1})")]
    [TestCase(18, 1, 18, 2, 16, 5, "17,2 18,3 19,2", TestName = "Along the goal line ({0},{1})")]
    [TestCase(17, 4, 18, 4, 18, 3, "19,3", TestName = "Just outside the far post ({0},{1})")]
    [TestCase(17, -5, 18, -4, 18, -3, "19,-4", TestName = "Just outside the near post ({0},{1})")]
    [TestCase(17, 6, 18, 6, 16, 0, "18,5", TestName = "The goal line away from the goal ({0},{1})")]
    [TestCase(17, 6, 18, 6, 18, 5, "", TestName = "The goal line away from the goal, no hex free ({0},{1})")]
    [TestCase(10, 11, 10, 12, 16, 0, "9,12 11,12", TestName = "On the touchline ({0},{1})")]
    [TestCase(10, 0, 11, 0, 16, 0, "11,1 12,0 12,1", TestName = "In open play ({0},{1})")]
    public void ANutmegLeadsToTheFreeHexesBehindTheDefender(int x, int z, int defenderX, int defenderZ, int otherX, int otherZ, string free)
    {
        foreach (int side in new[] { 1, -1 })
            Check(side, side, x, z, defenderX, defenderZ, otherX, otherZ, free);
    }

    [Test]
    public void TheOwnGoalIsNoPlaceToGo()
    {
        foreach (int side in new[] { 1, -1 })
            Check(side, -side, 17, 3, 18, 3, 18, 2, "");
    }

    private void Check(int side, int attacks, int x, int z, int defenderX, int defenderZ, int otherX, int otherZ, string free)
    {
        HexCell At(int column, int row) => side > 0 ? board.Hex(column, row) : board.Hex(-column, column % 2 == 0 ? -row : -row - 1);
        board.Board(attacks);
        // The attacker first: the board starts with the attacker on one of these hexes.
        board.Place(board.attacker, At(x, z));
        board.Place(board.awayGK, At(otherX, otherZ));
        board.Place(board.defender, At(defenderX, defenderZ));
        board.ball.PlaceAtCell(board.attacker.GetCurrentHex());
        var expected = free.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries)
            .Select(text => text.Split(',').Select(int.Parse).ToArray()).Select(at => At(at[0], at[1])).ToArray();

        Assert.That(board.movement.GetNutmeggableDefenders(board.attacker, board.grid).Contains(board.defender),
            Is.EqualTo(expected.Length > 0), $"offered, side {side}");

        // What the game lights up after the nutmeg is won.
        board.movement.repositionWinner = board.attacker;
        board.movement.repositionLoser = board.defender;
        board.movement.isNutmegInProgress = true;
        var choice = (IEnumerator)typeof(MovementPhaseManager)
            .GetMethod("HandlePostTackleReposition", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(board.movement, null);
        choice.MoveNext();
        Assert.That(board.movement.repositionHexes.Select(hex => hex.coordinates),
            Is.EquivalentTo(expected.Select(hex => hex.coordinates)), $"hexes to choose from, side {side}");
        board.movement.isWaitingForReposition = false;
        board.movement.isNutmegInProgress = false;
        board.movement.repositionHexes.Clear();
    }
}
