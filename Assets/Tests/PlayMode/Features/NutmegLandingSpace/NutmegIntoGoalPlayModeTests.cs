using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

/// <summary>A dribbler who nutmegs somebody on the goal line may step into the goal and scores.</summary>
public sealed class NutmegIntoGoalPlayModeTests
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
    [UnityTest]
    public IEnumerator ANutmegOnTheGoalLineCanEndInTheGoal([Values(1, -1)] int side, [Values(false, true)] bool pastTheGoalkeeper)
        => (IEnumerator)Bridge.GetMethod("RunNutmegIntoGoal").Invoke(board, new object[] { side, pastTheGoalkeeper });
}
