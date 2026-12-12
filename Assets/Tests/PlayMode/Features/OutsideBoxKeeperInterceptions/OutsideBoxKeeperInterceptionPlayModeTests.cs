using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

public sealed class OutsideBoxKeeperInterceptionPlayModeTests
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

    private static IEnumerable Cases()
    {
        foreach (int side in new[] { -1, 1 })
        {
            yield return ("ground", side, 5);
            yield return ("ground", side, 6);
            yield return ("ftp_path", side, 4);
            yield return ("ftp_path", side, 5);
            yield return ("ftp_target", side, 0);
            yield return ("throw_path", side, 0);
            yield return ("throw_approach", side, 5);
            yield return ("throw_approach", side, 6);
            yield return ("throw_target", side, 0);
        }
    }

    [UnityTest]
    public IEnumerator OutsideBoxInterception([ValueSource(nameof(Cases))] (string scenario, int side, int roll) test)
        => (IEnumerator)Bridge.GetMethod("RunOutsideBoxKeeperInterception")
            .Invoke(board, new object[] { test.scenario, test.side, test.roll });
}
