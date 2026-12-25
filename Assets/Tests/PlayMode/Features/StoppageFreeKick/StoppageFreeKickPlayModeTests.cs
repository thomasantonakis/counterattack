using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("StoppageFreeKick")]
public sealed class StoppageFreeKickPlayModeTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(a => a.GetName().Name == "Assembly-CSharp-Editor").GetType("GoalkeeperBoxEntryFixture", true);

    // The added-actions result runs on the match itself, so this board needs a live one.
    [SetUp] public void SetUp() => fixture = Activator.CreateInstance(Bridge, new object[] { true });
    [UnityTearDown] public IEnumerator TearDown() => (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(fixture, null);

    [UnityTest]
    public IEnumerator FreeKickWaitsForTheStoppageRollAndTheFinalThirdMoves([Values(1, -1)] int side)
        => (IEnumerator)Bridge.GetMethod("RunFreeKickAfterStoppageRoll").Invoke(fixture, new object[] { side });
}
