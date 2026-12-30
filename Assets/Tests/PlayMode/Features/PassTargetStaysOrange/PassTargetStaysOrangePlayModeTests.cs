using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

/// <summary>The target of a confirmed ground pass is orange until the ball arrives or is intercepted, in every level.</summary>
public sealed class PassTargetStaysOrangePlayModeTests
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
    public IEnumerator ShortCorner([Values(1, -1)] int side, [Values(1, 2, 3)] int level,
        [Values("moves", "stays", "goes there")] string goalkeeper)
        => (IEnumerator)Bridge.GetMethod("RunShortCornerTarget").Invoke(board, new object[] { side, level, goalkeeper });
    [UnityTest]
    public IEnumerator OpenPlay([Values(1, -1)] int side, [Values(1, 2, 3)] int level,
        [Values("nobody", "failed", "won")] string interception)
        => (IEnumerator)Bridge.GetMethod("RunOpenPlayTarget").Invoke(board, new object[] { side, level, interception });
}
