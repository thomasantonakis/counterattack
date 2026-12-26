using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("CpuInputAcceptance")]
public sealed class CpuInputAcceptancePlayModeTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(a => a.GetName().Name == "Assembly-CSharp-Editor").GetType("GoalkeeperBoxEntryFixture", true);

    [SetUp] public void SetUp() => fixture = Activator.CreateInstance(Bridge, new object[] { false });
    [UnityTearDown] public IEnumerator TearDown() => (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(fixture, null);

    [UnityTest]
    public IEnumerator FreeKickShotNeedsTheListedSecondPress([Values(1, -1)] int side)
        => Call("RunFreeKickShotNeedsTheListedSecondPress", side);

    [UnityTest]
    public IEnumerator KickoffTakerClickIsAccepted([Values(1, -1)] int side)
        => Call("RunKickoffTakerClickIsAccepted", side);

    [UnityTest]
    public IEnumerator DribbleEndsOnlyAfterItsStep([Values(1, -1)] int side)
        => Call("RunDribbleEndsOnlyAfterItsStep", side);

    [UnityTest]
    public IEnumerator CpuUnderPressureTakesTheSnapshot([Values(1, -1)] int side, [Values(3, 0)] int paceLeft)
        => Call("RunCpuDecidesOnTheSnapshot", side, true, paceLeft);

    [UnityTest]
    public IEnumerator CpuAtAPoorAngleKeepsRunning([Values(1, -1)] int side)
        => Call("RunCpuDecidesOnTheSnapshot", side, false, 3);

    private IEnumerator Call(string method, params object[] arguments)
        => (IEnumerator)Bridge.GetMethod(method).Invoke(fixture, arguments);
}
