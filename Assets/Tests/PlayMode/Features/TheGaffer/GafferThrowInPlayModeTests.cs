using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

/// <summary>A CPU manager sends one player to a throw-in, also at the pace a person can follow.</summary>
public sealed class GafferThrowInPlayModeTests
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
    public IEnumerator OneTakerForAThrowIn([Values(1, -1)] int side, [Values("Mike Bassett", "Ted Lasso")] string manager)
        => (IEnumerator)Bridge.GetMethod("RunGafferChoosesOneThrowInTaker").Invoke(board, new object[] { side, manager });
}
