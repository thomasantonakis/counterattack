using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

/// <summary>FINAL THIRD on the pitch flashes only while a manager can still move somebody there.</summary>
public sealed class FinalThirdLabelsPlayModeTests
{
    private object board;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(a => a.GetName().Name == "Assembly-CSharp-Editor").GetType("GoalkeeperBoxEntryFixture", true);
    [SetUp] public void SetUp() => board = Activator.CreateInstance(Bridge);
    [UnityTearDown] public IEnumerator TearDown()
    {
        if (board != null) yield return (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(board, null);
        board = null;
    }
    [UnityTest]
    public IEnumerator NothingFlashesWhenTheGoalkeeperChooses([Values(1, -1)] int side,
        [Values("held shot", "picked up")] string how, [Values("D", "K")] string choice)
        => (IEnumerator)Bridge.GetMethod("RunFinalThirdLabels").Invoke(board, new object[] { side, how, choice });
}
