using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("OnlineTargetHover")]
public sealed class OnlineTargetHoverPlayModeTests
{
    private object fixture;

    [UnityTest]
    public IEnumerator PeerSeesTheSamePreviewBeforeCommit(
        [Values("ground", "ftp", "high", "long", "free-kick-ground", "free-kick-high", "free-kick-long",
            "corner-ground", "corner-high", "quick-throw", "goalkeeper-kick", "goal-kick-ground",
            "throw-feet", "throw-head", "novice-ground", "novice-ftp", "novice-quick-throw")] string mode)
    {
        var bridge = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("OnlineFullRoomSceneFixture", true);
        fixture = Activator.CreateInstance(bridge);
        yield return (IEnumerator)bridge.GetMethod("RunSharedPassTargetHover").Invoke(fixture, new object[] { mode });
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (fixture != null) yield return (IEnumerator)fixture.GetType().GetMethod("Cleanup").Invoke(fixture, null);
        fixture = null;
    }
}
