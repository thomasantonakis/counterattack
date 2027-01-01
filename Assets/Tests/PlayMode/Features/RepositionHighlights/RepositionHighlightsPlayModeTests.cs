using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("RepositionHighlights")]
public sealed class RepositionHighlightsPlayModeTests
{
    private object fixture;

    private IEnumerator Run(string type, string method, params object[] args)
    {
        var bridge = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
            .Single(a => a.GetName().Name == "Assembly-CSharp-Editor").GetType(type, true);
        fixture = Activator.CreateInstance(bridge);
        return (IEnumerator)bridge.GetMethod(method).Invoke(fixture, args);
    }

    [UnityTest] public IEnumerator Setup([Values("opening","post-goal","corner","free","cornerGK","freeGK")] string phase,
        [Values(1,2,3)] int difficulty) => Run("GoalkeeperBoxEntryFixture","RunReposition",phase,difficulty);

    [UnityTest] public IEnumerator FinalThird([Values(1,2,3)] int difficulty)
        => Run("GoalkeeperBoxEntryFixture","RunFinalThirdHoverFeedback",1,difficulty);

    [UnityTest] public IEnumerator Online([Values(false,true)] bool away)
        => Run("OnlineFullRoomSceneFixture","RunOnlineReposition",away);

    [UnityTearDown] public IEnumerator Cleanup()
    {
        if (fixture != null) yield return (IEnumerator)fixture.GetType().GetMethod("Cleanup").Invoke(fixture, null);
        fixture = null;
    }
}
