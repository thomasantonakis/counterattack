using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

/// <summary>[G] at a corner or a free kick sends the defending goalkeeper back to the middle of the goal line.</summary>
public sealed class GoalkeeperBackToGoalPlayModeTests
{
    private object board;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(a => a.GetName().Name == "Assembly-CSharp-Editor").GetType("GoalkeeperBoxEntryFixture", true);
    [SetUp] public void SetUp() => board = Activator.CreateInstance(Bridge);
    [UnityTearDown] public IEnumerator TearDown()
    {
        if (board != null) yield return (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(board, null);
        board = null;
    }

    [UnityTest] public IEnumerator SetPiece([Values(1, -1)] int side, [Values("corner", "free-kick")] string kick,
        [Values("first-move", "before-the-kick")] string step, [Values("go", "selected", "team-mate", "opponent", "there")] string branch)
        => (IEnumerator)Bridge.GetMethod("RunGoalkeeperBackToGoal").Invoke(board,
            new object[] { side, kick == "corner", step == "before-the-kick", branch });

    [UnityTest] public IEnumerator Online([Values(1, -1)] int side, [Values("free", "taken")] string middle)
        => (IEnumerator)Bridge.GetMethod("RunOnlineGoalkeeperBackToGoal").Invoke(board, new object[] { side, middle == "taken" });
}
