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

    /// <summary>Novice and Intermediate choose a target first. Experienced declares the high pass with [C].</summary>
    [TestCase(1, true)]
    [TestCase(2, true)]
    [TestCase(3, false)]
    public void ADeclaredHighPassCannotBeChanged(int assistance, bool canChange)
    {
        board.match.difficulty_level = assistance;
        board.high.isActivated = false;
        board.match.TriggerHighPass();
        Assert.That(board.high.isActivated, Is.True);
        bool offered = board.movement.isAvailable;
        var key = new KeyPressData(KeyCode.M, false, false, false);
        typeof(MovementPhaseManager).GetMethod("OnKeyReceived", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(board.movement, new object[] { key });
        Assert.That(offered, Is.EqualTo(canChange), "[M] is offered");
        Assert.That(board.movement.isActivated, Is.EqualTo(canChange), "[M] works");
        Assert.That(board.high.isActivated, Is.EqualTo(!canChange));
    }
}
