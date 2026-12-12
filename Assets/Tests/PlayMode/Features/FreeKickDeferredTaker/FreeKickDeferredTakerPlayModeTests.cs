using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

public sealed class FreeKickDeferredTakerPlayModeTests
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
    }

    [UnityTest]
    public IEnumerator SkippingPlacementStillRequiresAFinalTaker([Values(-1, 1)] int side)
        => (IEnumerator)Bridge.GetMethod("RunFreeKickWithDeferredTaker").Invoke(board, new object[] { side });
}
