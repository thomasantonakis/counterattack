using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

public sealed class DefensiveHeaderShotPlayModeTests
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
    public IEnumerator DefensiveWinContinues(
        [Values(1, -1)] int side, [Values("save", "keeper-jumped", "miss", "pass", "wrong-end", "catch", "four-player")] string outcome)
        => (IEnumerator)Bridge.GetMethod("RunDefensiveHeaderShot").Invoke(fixture, new object[] { side, outcome });

    [UnityTest]
    public IEnumerator OnlineShotChoiceFollowsPossession([Values(1, -1)] int side)
        => (IEnumerator)Bridge.GetMethod("RunOnlineDefensiveHeaderShot").Invoke(fixture, new object[] { side });
}
