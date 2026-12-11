using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("OnlineRollingAutosave")]
public sealed class OnlineRollingAutosavePlayModeTests
{
    private object fixture;

    [UnityTest]
    public IEnumerator HostRollsRecoveryCheckpointAndResumesIt([Values(true, false)] bool homeAttacks)
    {
        var bridge = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("OnlineFullRoomSceneFixture", true);
        fixture = Activator.CreateInstance(bridge);
        return (IEnumerator)bridge.GetMethod("RunRollingAutosave").Invoke(fixture, new object[] { homeAttacks });
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (fixture != null) yield return (IEnumerator)fixture.GetType().GetMethod("Cleanup").Invoke(fixture, null);
        fixture = null;
    }
}
