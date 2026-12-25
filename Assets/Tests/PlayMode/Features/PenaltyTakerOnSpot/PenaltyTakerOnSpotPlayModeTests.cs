using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("PenaltyTakerOnSpot")]
public sealed class PenaltyTakerOnSpotPlayModeTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(a => a.GetName().Name == "Assembly-CSharp-Editor").GetType("GoalkeeperBoxEntryFixture", true);

    [SetUp] public void SetUp() => fixture = Activator.CreateInstance(Bridge);
    [UnityTearDown] public IEnumerator TearDown() => (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(fixture, null);

    [UnityTest]
    public IEnumerator APenaltyStartsWhenTheTakerAlreadyStandsOnTheSpot([Values(1, -1)] int side)
        => (IEnumerator)Bridge.GetMethod("RunPenaltyTakerAlreadyOnTheSpot").Invoke(fixture, new object[] { side });
}
