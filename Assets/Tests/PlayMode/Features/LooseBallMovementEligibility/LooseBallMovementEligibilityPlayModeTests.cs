using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

public sealed class LooseBallMovementEligibilityPlayModeTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("GoalkeeperBoxEntryFixture", true);

    [SetUp]
    public void SetUp() => fixture = Activator.CreateInstance(Bridge);

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (fixture != null)
            yield return (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(fixture, null);
        fixture = null;
    }

    [UnityTest]
    public IEnumerator TiedDefensiveTacklePreservesAttackingMoveEligibility(
        [Values(1, -1)] int side, [Values(false, true)] bool movedInAttack)
        => (IEnumerator)Bridge.GetMethod("RunLooseBallMovementEligibility")
            .Invoke(fixture, new object[] { side, movedInAttack });

    [UnityTest]
    public IEnumerator RiggedRollReachesDeferredShotBlock([Values(1, -1)] int side)
        => (IEnumerator)Bridge.GetMethod("RunOnlineShotBlock").Invoke(fixture, new object[] { side, "rigged" });

    [UnityTest]
    public IEnumerator OfflineScatterUsesRigRollShortcutsByDefault()
        => (IEnumerator)Bridge.GetMethod("RunOfflineLooseBallRigRolls").Invoke(fixture, null);
}
