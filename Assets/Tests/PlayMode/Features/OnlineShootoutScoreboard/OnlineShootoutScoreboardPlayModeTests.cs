using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("OnlineShootoutScoreboard")]
public sealed class OnlineShootoutScoreboardPlayModeTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("OnlineFullRoomSceneFixture", true);

    [UnityTest]
    public IEnumerator ReplicaScoreboardShowsPenaltyCountersAndDots([Values(false, true)] bool spectator)
    {
        fixture = Activator.CreateInstance(Bridge);
        return (IEnumerator)Bridge.GetMethod("RunOnlineShootoutScoreboard").Invoke(fixture, new object[] { spectator });
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (fixture != null)
            yield return (IEnumerator)Bridge.GetMethod("CleanupSpectatorView").Invoke(fixture, null);
        fixture = null;
    }
}
