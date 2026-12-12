using NUnit.Framework;

public sealed class OutsideBoxKeeperWallEditorTests
{
    [TestCase(-1)]
    [TestCase(1)]
    public void KeeperMustStandInTheirOwnBoxForTheSavingWall(int side)
    {
        using var board = new GoalkeeperBoxEntryFixture();
        board.Board(side);
        var goalkeeper = board.awayGK;
        Assert.That(board.keeper.GetGoalkeeperWallHexes(goalkeeper, includeGoalkeeperHex: true), Has.Count.EqualTo(7));
        Assert.That(board.grid.GetSavableHexes(), Has.Count.EqualTo(7));

        // The keeper is outside, but three hexes in the same column are inside.
        board.Place(goalkeeper, board.Hex(12 * side, 8));
        Assert.That(board.Hex(12 * side, 7).isInPenaltyBox, Is.EqualTo(side));
        Assert.That(board.keeper.GetGoalkeeperWallHexes(goalkeeper, includeGoalkeeperHex: true), Is.Empty);
        Assert.That(board.grid.GetSavableHexes(), Is.Empty);

        board.Place(board.homeGK, board.Hex(-16 * side, 1));
        board.Place(goalkeeper, board.Hex(-16 * side));
        Assert.That(board.keeper.GetGoalkeeperWallHexes(goalkeeper, includeGoalkeeperHex: true), Is.Empty);
        Assert.That(board.grid.GetSavableHexes(), Is.Empty);
    }
}
