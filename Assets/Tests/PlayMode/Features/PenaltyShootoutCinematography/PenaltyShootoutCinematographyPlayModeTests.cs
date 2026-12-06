using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("PenaltyShootoutCinematography")]
public sealed class PenaltyShootoutCinematographyPlayModeTests
{
    private object fixture;

    [UnityTest]
    public IEnumerator BothManagersConfirmBeforeTheCameraFramesEachKick([Values(false, true)] bool rightGoal)
    {
        var bridge = AppDomain.CurrentDomain.GetAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("OnlineFullRoomSceneFixture", true);
        fixture = Activator.CreateInstance(bridge);
        return (IEnumerator)bridge.GetMethod("RunShootoutCamera").Invoke(fixture, new object[] { rightGoal });
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (fixture != null) yield return (IEnumerator)fixture.GetType().GetMethod("Cleanup").Invoke(fixture, null);
        fixture = null;
    }
}
