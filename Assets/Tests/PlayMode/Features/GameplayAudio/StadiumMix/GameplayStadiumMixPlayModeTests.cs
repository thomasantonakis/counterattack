using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("GameplayStadiumMix")]
public sealed class GameplayStadiumMixPlayModeTests
{
    private object board;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("GoalkeeperBoxEntryFixture", true);

    [SetUp] public void SetUp() => board = Activator.CreateInstance(Bridge);

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (board != null) yield return (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(board, null);
        board = null;
    }

    [UnityTest]
    public IEnumerator WallaFollowsAttackingDirection([Values(-1, 1)] int side) =>
        (IEnumerator)Bridge.GetMethod("RunDirectionalStadiumWalla").Invoke(board, new object[] { side });

    [UnityTest]
    public IEnumerator PostGoalChantPlaysThroughKickOff([Values(true, false)] bool homeScored,
        [Values("natural", "save", "penalty")] string ending) =>
        (IEnumerator)Bridge.GetMethod("RunStadiumPostGoalChant").Invoke(board, new object[] { homeScored, ending });
}
