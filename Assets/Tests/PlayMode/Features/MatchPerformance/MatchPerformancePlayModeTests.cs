using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

public sealed class MatchPerformancePlayModeTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(a => a.GetName().Name == "Assembly-CSharp-Editor").GetType("MatchPerformanceFixture", true);

    [SetUp] public void SetUp() => fixture = Activator.CreateInstance(Bridge);

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (fixture != null) yield return Call("Cleanup");
        fixture = null;
    }

    [UnityTest, Category("MatchPerformance")]
    public IEnumerator RememberedPlayersAreTheOnesInTheScene() => Call("RunRememberedPlayers");

    // A whole match takes a minute or two, so it runs only when selected by name.
    [UnityTest, Explicit, Category("MatchPerformanceMeasurement"), Timeout(1200000)]
    public IEnumerator MeasuredMatch([Values(1, 2)] int seed, [Values(true, false)] bool withLog) => Call("RunMeasuredMatch", seed, withLog);

    private IEnumerator Call(string method, params object[] arguments)
        => (IEnumerator)Bridge.GetMethod(method).Invoke(fixture, arguments);
}
