using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("FreeKickSaveContinuation")]
public sealed class FreeKickSaveContinuationTests
{
    private object board;
    private static Type Fixture => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("GoalkeeperBoxEntryFixture", true);

    [SetUp]
    public void SetUp() => board = Activator.CreateInstance(Fixture, new object[] { false });

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (board != null) yield return (IEnumerator)Fixture.GetMethod("Cleanup").Invoke(board, null);
        board = null;
    }

    [UnityTest]
    public IEnumerator HeldFreeKickOffersDistribution([Values(1, -1)] int side, [Values("Q", "K")] string choice)
        => (IEnumerator)Fixture.GetMethod("RunFreeKickSaveContinuation").Invoke(board, new object[] { side, choice });
}
