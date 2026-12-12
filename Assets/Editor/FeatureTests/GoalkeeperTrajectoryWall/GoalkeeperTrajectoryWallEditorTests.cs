using System.Collections.Generic;
using NUnit.Framework;

public sealed class GoalkeeperTrajectoryWallEditorTests
{
    [TestCase(-1)]
    [TestCase(1)]
    public void GroundAndShotPreferClosestLegalContactToNearerOutsideContact(int side)
    {
        using var board = new GoalkeeperBoxEntryFixture();
        board.Board(side);
        var keeper = board.awayGK;
        var origin = board.Hex(12 * side, 9);
        var outside = board.Hex(12 * side, 8);
        var contact = board.Hex(12 * side, 7);
        var farther = board.Hex(12 * side, 6);
        board.Place(keeper, origin);
        var path = new List<HexCell> { outside, farther, contact };

        Assert.That(board.keeper.IsGoalkeeperOwnPenaltyHex(keeper, origin), Is.False);
        Assert.That(board.match.shotManager.GoalkeeperWallAppliesForPreview(keeper, origin, origin, contact), Is.False);
        origin.ShootingPaths = new Dictionary<HexCell, List<HexCell>> { [contact] = path };
        Assert.That(board.match.shotManager.GoalkeeperWallAppliesForPreview(keeper, origin, origin, contact), Is.True);

        var shot = board.match.shotManager;
        var interaction = GoalkeeperBoxEntryFixture.Invoke(shot, "BuildGKSaveInteraction", path);
        Assert.That(interaction, Is.Not.Null);
        Assert.That(interaction.GetType().GetField("interactionHex").GetValue(interaction), Is.SameAs(contact));
        Assert.That(interaction.GetType().GetField("isOutsideBoxGoalkeeperHandSave").GetValue(interaction), Is.False);

        board.Place(board.attacker, board.Hex(12 * side, 11));
        board.ball.PlaceAtCell(board.attacker.currentHex);
        var ground = GroundPassCommon.BuildOrderedBallPathInteractions(board.grid, board.ball, board.keeper, farther,
            includeGoalkeeperBoxMove: false);
        var wall = ground.Find(item => item.Type == GroundBallPathInteractionType.GoalkeeperWallSave);
        Assert.That(wall, Is.Not.Null);
        Assert.That(wall.InteractionHex, Is.SameAs(contact));
        Assert.That(wall.UsesHands, Is.True);
    }
}
