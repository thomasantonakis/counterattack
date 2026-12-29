using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("RestartStalls")]
public sealed class RestartStallsPlayModeTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(a => a.GetName().Name == "Assembly-CSharp-Editor").GetType("GoalkeeperBoxEntryFixture", true);

    [SetUp] public void SetUp() => fixture = Activator.CreateInstance(Bridge);
    [UnityTearDown] public IEnumerator TearDown() => (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(fixture, null);

    [UnityTest]
    public IEnumerator AGoalkeeperWhoHoldsTheBallGoesOnWhenNobodyThereMayMove([Values(1, -1)] int side, [Values(false, true)] bool othersCanMove)
        => (IEnumerator)Bridge.GetMethod("RunKeeperHoldsWhereNobodyMayMove").Invoke(fixture, new object[] { side, othersCanMove });

    [UnityTest]
    public IEnumerator TheHalfEndsWhenTheGoalkeeperHoldsItsLastShot([Values(1, -1)] int side, [Values(false, true)] bool snapshot)
        => (IEnumerator)Bridge.GetMethod("RunKeeperHoldsTheLastShotOfTheHalf").Invoke(fixture, new object[] { side, snapshot });

    [UnityTest]
    public IEnumerator TheHalfEndsWhenTheGoalkeeperSpillsItsLastShot([Values(1, -1)] int side, [Values("nobody", "attacker", "defender", "corner")] string end)
        => (IEnumerator)Bridge.GetMethod("RunKeeperSpillsTheLastShotOfTheHalf").Invoke(fixture, new object[] { side, end });

    [UnityTest]
    public IEnumerator TheHalfEndsWhenItsLastSnapshotGoesWide([Values(1, -1)] int side)
        => (IEnumerator)Bridge.GetMethod("RunLastSnapshotGoesWide").Invoke(fixture, new object[] { side });

    [UnityTest]
    public IEnumerator AHighPassGoesOnAfterTheAddedTimeRoll([Values(1, -1)] int side, [Values(false, true)] bool outOfBounds)
        => (IEnumerator)Bridge.GetMethod("RunHighPassAtTheEndOfRegulation").Invoke(fixture, new object[] { side, outOfBounds });

    [UnityTest]
    public IEnumerator ABlockedSnapshotThatReachesATeammateOutsideTheBoxGoesOn([Values(1, -1)] int side, [Values(false, true)] bool twoForTwo)
        => (IEnumerator)Bridge.GetMethod("RunBlockedSnapshotReachesTeammateOutsideTheBox").Invoke(fixture, new object[] { side, twoForTwo });

    [UnityTest]
    public IEnumerator ABlockedSnapshotThatReachesATeammateInTheLastAddedActionGoesOn([Values(1, -1)] int side, [Values(false, true)] bool twoForTwo)
        => (IEnumerator)Bridge.GetMethod("RunBlockedSnapshotReachesTeammateInTheLastAddedAction").Invoke(fixture, new object[] { side, twoForTwo });

    [UnityTest]
    public IEnumerator ABlockedSnapshotThatReachesATeammateInTheBoxMayBeShotOrNot([Values(1, -1)] int side, [Values(false, true)] bool twoForTwo)
        => (IEnumerator)Bridge.GetMethod("RunBlockedSnapshotReachesTeammateInTheBox").Invoke(fixture, new object[] { side, twoForTwo });
}
