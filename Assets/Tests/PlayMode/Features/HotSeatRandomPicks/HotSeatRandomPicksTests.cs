using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("HotSeatRandomPicks")]
public sealed class HotSeatRandomPicksTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("OfflineDraftPresentationFixture", true);

    [SetUp] public void SetUp() => fixture = Activator.CreateInstance(Bridge);

    [UnityTest]
    public IEnumerator RandomPicks([Values("Full", "Partial", "Repeated", "Failure", "Leave", "Parity")] string scenario)
        => (IEnumerator)Bridge.GetMethod("RunRandomPicks").Invoke(fixture, new object[] { scenario });

    [UnityTearDown]
    public IEnumerator Cleanup() => (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(fixture, null);
}
