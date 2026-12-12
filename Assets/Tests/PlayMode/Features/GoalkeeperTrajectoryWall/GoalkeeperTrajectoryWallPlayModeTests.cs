using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

public sealed class GoalkeeperTrajectoryWallPlayModeTests
{
    private object board;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("GoalkeeperBoxEntryFixture", true);

    [SetUp]
    public void SetUp() => board = Activator.CreateInstance(Bridge);

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (board != null) yield return (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(board, null);
    }

    private static IEnumerable PassCases()
    {
        foreach (int side in new[] { -1, 1 })
        foreach (bool firstTime in new[] { false, true })
        foreach (bool inside in new[] { false, true })
        foreach (bool success in new[] { false, true })
            yield return (side, firstTime, inside, success);
    }

    [UnityTest]
    public IEnumerator PassWallContact([ValueSource(nameof(PassCases))] (int side, bool firstTime, bool inside, bool success) test)
        => (IEnumerator)Bridge.GetMethod("RunTrajectoryWallPass")
            .Invoke(board, new object[] { test.side, test.firstTime, test.inside, test.success });

    [UnityTest]
    public IEnumerator PassZoneOfInfluence([Values(-1, 1)] int side, [Values(false, true)] bool keeperInside)
        => (IEnumerator)Bridge.GetMethod("RunTrajectoryZoiPass").Invoke(board, new object[] { side, keeperInside });

    [UnityTest]
    public IEnumerator ShotZoneOfInfluence([Values(-1, 1)] int side, [Values(false, true)] bool freeKick)
        => (IEnumerator)Bridge.GetMethod("RunTrajectoryZoiShot").Invoke(board, new object[] { side, freeKick });

    [UnityTest]
    public IEnumerator ShotWallContact([Values(-1, 1)] int side, [Values(false, true)] bool header)
        => (IEnumerator)Bridge.GetMethod("RunTrajectoryShotSave").Invoke(board, new object[] { side, header });

    [UnityTest]
    public IEnumerator OutsideShotChoice([Values("contact", "block", "decline")] string choice)
        => (IEnumerator)Bridge.GetMethod("RunOutsideKeeperShotLegacy").Invoke(board, new object[] { choice });
}
