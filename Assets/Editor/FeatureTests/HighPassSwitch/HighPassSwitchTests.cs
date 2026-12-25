using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>[M] is offered while a high pass is being aimed, so it must work.</summary>
[Category("HighPassSwitch")]
public sealed class HighPassSwitchTests
{
    private GoalkeeperBoxEntryFixture board;

    [SetUp]
    public void SetUp()
    {
        board = new GoalkeeperBoxEntryFixture();
        board.Board(1);
        board.Place(board.attacker, board.Hex(0));
        board.ball.PlaceAtCell(board.Hex(0));
        board.match.difficulty_level = 2;
        board.movement.isActivated = false;
        board.movement.isAvailable = board.high.isActivated = true;
    }

    [TearDown]
    public void TearDown() => board.Dispose();

    [TestCase(true)]
    [TestCase(false)]
    public void MovementCanReplaceAHighPassOnlyWhileItIsAimed(bool aiming)
    {
        board.high.isWaitingForConfirmation = aiming;
        var key = new KeyPressData(KeyCode.M, false, false, false);
        typeof(MovementPhaseManager).GetMethod("OnKeyReceived", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(board.movement, new object[] { key });
        Assert.That(key.isConsumed, Is.EqualTo(aiming));
        Assert.That(board.movement.isActivated, Is.EqualTo(aiming));
        Assert.That(board.high.isActivated, Is.EqualTo(!aiming));
    }
}
