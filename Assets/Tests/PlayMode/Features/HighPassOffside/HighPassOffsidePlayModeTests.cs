using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

public sealed class HighPassOffsidePlayModeTests
{
    private object board;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("GoalkeeperBoxEntryFixture", true);

    [SetUp]
    public void SetUp() => board = Activator.CreateInstance(Bridge);

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (board != null) yield return (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(board, null);
        board = null;
    }

    [UnityTest]
    public IEnumerator OffsideNominationLeavesOnlyFreeKickInstructions(
        [Values(1, -1)] int side, [Values(false, true)] bool selectAll)
        => (IEnumerator)Bridge.GetMethod("RunHighPassOffside").Invoke(board, new object[] { side, selectAll });
}
