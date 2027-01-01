using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

public sealed class CpuMatchPlayerPlayModeTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(a => a.GetName().Name == "Assembly-CSharp-Editor").GetType("CpuMatchPlayerFixture", true);

    [SetUp] public void SetUp() => fixture = Activator.CreateInstance(Bridge);

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (fixture != null) yield return Call("Cleanup");
        fixture = null;
    }

    [UnityTest, Category("CpuMatchPlayer")]
    public IEnumerator FixedStepCoversEveryTimer() => Call("RunFixedStepCoversEveryTimer");

    [UnityTest, Category("CpuMatchPlayer")]
    public IEnumerator BallMovementKeepsItsDuration([Values(3, -8)] int distance)
        => Call("RunBallMovementKeepsItsDuration", distance);

    [UnityTest, Category("CpuMatchPlayer")]
    public IEnumerator SkippedFramesKeepTimesAndBoxEntry([Values(1, -1)] int side)
        => Call("RunMovementMatchesNormalSpeed", side);

    [UnityTest, Category("CpuMatchPlayer")]
    public IEnumerator TokenMovementKeepsItsDuration([Values(1, 5)] int hexes, [Values(false, true)] bool dribbles)
        => Call("RunTokenMovementKeepsItsDuration", hexes, dribbles);

    [UnityTest, Category("CpuMatchPlayer")]
    public IEnumerator AerialTargetsAreReadyAtOnce([Values(1, 2)] int seed) => Call("RunAerialTargetsAreReadyAtOnce", seed);

    [UnityTest, Category("CpuMatchPlayer")]
    public IEnumerator OpenDialogsBlockInput([Values(true, false)] bool withScene) => Call("RunOpenDialogsBlockInput", withScene);

    // Whole matches take minutes, so they run only when selected by name.
    [UnityTest, Explicit, Category("CpuMatch"), Timeout(6000000)]
    public IEnumerator ShortMatch([Values(1, 2, 3)] int seed) => Call("RunMatch", 15, 1, seed);

    [UnityTest, Explicit, Category("CpuMatch"), Timeout(6000000)]
    public IEnumerator FullMatch([Values(1)] int seed) => Call("RunMatch", 45, 2, seed);

    [UnityTest, Explicit, Category("CpuMatch"), Timeout(6000000)]
    public IEnumerator QuickShortMatch([Values(1, 2, 3)] int seed) => Call("RunQuickMatch", 15, 1, seed);

    [UnityTest, Explicit, Category("CpuMatch"), Timeout(6000000)]
    public IEnumerator QuickFullMatch([Values(1, 2, 3)] int seed) => Call("RunQuickMatch", 45, 2, seed);

    [UnityTest, Explicit, Category("CpuMatch"), Timeout(6000000)]
    public IEnumerator HumanPacedMatch([Values(1, 2, 3)] int seed) => Call("RunHumanPacedMatch", seed);

    [UnityTest, Explicit, Category("CpuMatch"), Timeout(6000000)]
    public IEnumerator AgainstTheGaffer([Values(1, 2, 3)] int seed, [Values("Mike Bassett", "Ted Lasso", "Carletto")] string manager)
        => Call("RunAgainstTheGaffer", 15, 1, seed, manager);

    [UnityTest, Explicit, Category("CpuMatch"), Timeout(6000000)]
    public IEnumerator WholeMatchWithTheGaffer([Values(1)] int seed, [Values("Mike Bassett", "Ted Lasso", "Carletto")] string manager)
        => Call("RunAgainstTheGaffer", 45, 2, seed, manager);

    [UnityTest, Explicit, Category("CpuMatch"), Timeout(6000000)]
    public IEnumerator CarlettoAgainstTed([Values(1, 2, 3, 4)] int seed, [Values(true, false)] bool carlettoAtHome)
        => carlettoAtHome ? Call("RunManagers", seed, "Carletto", "Ted Lasso") : Call("RunManagers", seed, "Ted Lasso", "Carletto");

    // Both can offer and accept here, so a half can end before its added actions are used up.
    [UnityTest, Explicit, Category("CpuMatch"), Timeout(6000000)]
    public IEnumerator CarlettoAgainstHimself([Values(2)] int seed) => Call("RunManagers", seed, "Carletto", "Carletto");

    // Goes on with the copies of saved matches in TestResults/CpuMatches/Saved.
    [UnityTest, Explicit, Category("CpuMatch"), Timeout(6000000)]
    public IEnumerator SavedMatches([Values(1, 2, 3)] int seed) => Call("RunSavedMatches", seed);

    // Continues the league in TestResults/CpuMatches/League.
    [UnityTest, Explicit, Category("CpuLeague"), Timeout(100000000)]
    public IEnumerator League([Values(5, 60, 480)] int minutes) => Call("RunLeague", (double)minutes);

    private IEnumerator Call(string method, params object[] arguments)
        => (IEnumerator)Bridge.GetMethod(method).Invoke(fixture, arguments);
}
