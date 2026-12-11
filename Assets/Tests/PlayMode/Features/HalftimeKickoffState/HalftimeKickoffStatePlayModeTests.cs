using System;
using System.Collections;
using System.Linq;
using UnityEngine.TestTools;

public sealed class HalftimeKickoffStatePlayModeTests
{
    private object fixture;

    [UnityTest]
    public IEnumerator StaleClockInspectorEditDoesNotBlockSecondHalfKickoff()
    {
        var bridge = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("OnlineFullRoomSceneFixture", true);
        fixture = Activator.CreateInstance(bridge);
        return (IEnumerator)bridge.GetMethod("RunHalftimeKickoffAfterClockInspectorEdit").Invoke(fixture, null);
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (fixture != null)
            yield return (IEnumerator)fixture.GetType().GetMethod("Cleanup").Invoke(fixture, null);
        fixture = null;
    }
}
