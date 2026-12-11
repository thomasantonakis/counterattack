using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

public sealed class RefereeingTeamPlayModeTests
{
    private object fixture;

    private static Type FixtureType => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("OnlineFullRoomSceneFixture", true);

    [SetUp]
    public void SetUp() => fixture = Activator.CreateInstance(FixtureType);

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (fixture != null)
            yield return (IEnumerator)FixtureType.GetMethod("Cleanup").Invoke(fixture, null);
        fixture = null;
    }

    [UnityTest]
    public IEnumerator RefereeTracksBallDuringOpenAction([Values("throw-in", "free-kick", "header")] string action)
        => (IEnumerator)FixtureType.GetMethod("RunRefereeRestartTracking").Invoke(fixture, new object[] { action });

    [UnityTest]
    [Category("ShootoutOfficialsPositions")]
    public IEnumerator KeepersSwapStationsMirroredFromTheAssistant([Values(false, true)] bool eastGoal)
        => (IEnumerator)FixtureType.GetMethod("RunShootoutKeeperStations").Invoke(fixture, new object[] { eastGoal });

    [UnityTest]
    [Category("ShootoutOfficialsPositions")]
    public IEnumerator OfficialsStageAndCelebrateAtEitherGoal([Values(false, true)] bool eastGoal)
        => (IEnumerator)FixtureType.GetMethod("RunRefereeingTeamShootout").Invoke(fixture, new object[] { eastGoal });
}
