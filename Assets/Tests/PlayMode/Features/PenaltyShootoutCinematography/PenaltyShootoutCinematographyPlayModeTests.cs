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
        => Run("RunShootoutCamera", rightGoal);

    [UnityTest]
    public IEnumerator OfflineWalkUpWaitsForDismissalAfterTheBallStops()
        => Run("RunOfflineShootoutResultHold");

    private IEnumerator Run(string method, params object[] arguments)
    {
        var bridge = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("OnlineFullRoomSceneFixture", true);
        fixture = Activator.CreateInstance(bridge);
        return (IEnumerator)bridge.GetMethod(method).Invoke(fixture, arguments);
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (fixture != null) yield return (IEnumerator)fixture.GetType().GetMethod("Cleanup").Invoke(fixture, null);
        fixture = null;
    }
}
