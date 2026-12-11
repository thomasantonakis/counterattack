using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

public sealed class UnchallengedHeaderShotPlayModeTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("GoalkeeperBoxEntryFixture", true);

    [SetUp]
    public void SetUp() => fixture = Activator.CreateInstance(Bridge);

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (fixture != null)
            yield return (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(fixture, null);
        fixture = null;
    }

    [UnityTest]
    public IEnumerator FreeHeaderContinues(
        [Values(1, -1)] int side, [Values("shot-one", "shot-two", "pass", "control", "out-of-range", "cancel")] string outcome)
        => (IEnumerator)Bridge.GetMethod("RunUnchallengedHeaderShot").Invoke(fixture, new object[] { side, outcome });

    [UnityTest]
    public IEnumerator FailedControlScatterCreditsController(
        [Values(1, -1)] int side, [Values(false, true)] bool ownGoal)
        => (IEnumerator)Bridge.GetMethod("RunFailedControlScatterGoal").Invoke(fixture, new object[] { side, ownGoal });
}
