using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

public sealed class MovementAvailabilityPlayModeTests
{
    private object fixture;

    private IEnumerator Run(string fixtureName, string method, params object[] arguments)
    {
        var assembly = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Single(item => item.GetName().Name == "Assembly-CSharp-Editor");
        fixture = Activator.CreateInstance(assembly.GetType(fixtureName, true));
        return (IEnumerator)fixture.GetType().GetMethod(method).Invoke(fixture, arguments);
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (fixture != null)
            yield return (IEnumerator)fixture.GetType().GetMethod("Cleanup").Invoke(fixture, null);
        fixture = null;
    }

    [UnityTest]
    public IEnumerator OfflineMoveStaysHighlightedUntilStable(
        [Values(1, -1)] int side, [Values(1, 2, 3)] int assistance)
        => Run("GoalkeeperBoxEntryFixture", "RunOfflineMovementAvailability", side, assistance);

    [UnityTest]
    public IEnumerator ManagerAndSpectatorFollowTheSamePhases([Values(1, 3)] int assistance)
        => Run("OnlineFullRoomSceneFixture", "RunOnlineMovementAvailability", assistance);
}
