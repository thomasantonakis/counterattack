using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

/// <summary>A throw-in has one taker, also when somebody else is chosen while the first one is still on the way.</summary>
public sealed class ThrowInTakerPlayModeTests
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
    public IEnumerator OnlyTheFirstTakerTakesTheThrowIn([Values(1, -1)] int side, [Values("two players", "same player twice",
        "occupied", "time runs out later", "time runs out first", "next throw-in", "what is offered")] string scenario)
        => (IEnumerator)Bridge.GetMethod("RunThrowInTaker").Invoke(board, new object[] { side, scenario });
    [UnityTest]
    public IEnumerator NobodyTacklesTheTakerBeforeTheThrow([Values(1, -1)] int side)
        => (IEnumerator)Bridge.GetMethod("RunNoTackleOnTheThrowInTaker").Invoke(board, new object[] { side });
}
