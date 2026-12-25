using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("CpuKeeperReposition")]
public sealed class CpuKeeperRepositionPlayModeTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(a => a.GetName().Name == "Assembly-CSharp-Editor").GetType("GoalkeeperBoxEntryFixture", true);

    [SetUp] public void SetUp() => fixture = Activator.CreateInstance(Bridge);
    [UnityTearDown] public IEnumerator TearDown() => (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(fixture, null);

    [UnityTest]
    public IEnumerator CpuGoalkeeperAnswersARepositionIntoTheBox([Values(1, -1)] int side)
        => (IEnumerator)Bridge.GetMethod("RunCpuKeeperAnswersReposition").Invoke(fixture, new object[] { side });
}
