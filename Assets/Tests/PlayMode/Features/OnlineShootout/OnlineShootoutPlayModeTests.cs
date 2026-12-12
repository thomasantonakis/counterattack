using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("OnlineShootout")]
public sealed class OnlineShootoutPlayModeTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("OnlineFullRoomSceneFixture", true);

    [SetUp]
    public void Setup() => fixture = Activator.CreateInstance(Bridge);

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (fixture != null)
            yield return (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(fixture, null);
        fixture = null;
    }

    [UnityTest]
    public IEnumerator OrderingTracksPausedSubstitution([Values(false, true)] bool home, [Values(false, true)] bool mirror)
        => Run(homeFirst: true, uneven: false, mirror, outcome: home ? "roster-home" : "roster-away");

    [UnityTest]
    public IEnumerator CompleteShootout([Values(false, true)] bool winnerHome, [Values(false, true)] bool sudden)
        // Each format and each winner runs once in each direction across the four cases.
        => Run(homeFirst: !winnerHome, uneven: false, mirror: winnerHome != sudden,
            outcome: $"{(sudden ? "sudden" : "finish")}-{(winnerHome ? "home" : "away")}", verifyGuest: true);

    [UnityTest]
    public IEnumerator FirstKickOutcomeContinues([Values(false, true)] bool homeFirst,
        [Values("goal", "offtarget", "save", "tie")] string outcome, [Values(false, true)] bool mirror)
    {
        // Each outcome crosses the wire once. Both first teams and pitch directions
        // still run every outcome through the real authority.
        bool verifyGuest = outcome switch
        {
            "goal" => !homeFirst && !mirror,
            "offtarget" => homeFirst && mirror,
            "save" => !homeFirst && mirror,
            "tie" => homeFirst && !mirror,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome))
        };
        return Run(homeFirst, uneven: false, mirror, outcome, verifyGuest);
    }

    [UnityTest]
    public IEnumerator OwnOrdersRequireBothManagers([Values(false, true)] bool homeFirst,
        [Values(false, true)] bool uneven, [Values(false, true)] bool mirror)
        => Run(homeFirst, uneven, mirror, verifyGuest: homeFirst == uneven && uneven == mirror);

    private IEnumerator Run(bool homeFirst, bool uneven, bool mirror, string outcome = null, bool verifyGuest = false)
        => (IEnumerator)Bridge.GetMethod("Run").Invoke(fixture,
            new object[] { false, 16, mirror, $"shootout:{homeFirst}:{uneven}:{outcome}:{verifyGuest}" });
}
