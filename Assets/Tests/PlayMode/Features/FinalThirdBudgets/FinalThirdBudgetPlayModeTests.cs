using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("FinalThirdBudgets")]
public sealed class FinalThirdBudgetPlayModeTests
{
    private object board;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("GoalkeeperBoxEntryFixture", true);

    [SetUp]
    public void SetUp() => board = Activator.CreateInstance(Bridge);

    [UnityTearDown]
    public IEnumerator Cleanup() => (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(board, null);

    [UnityTest]
    public IEnumerator SharedAllowance([Values(1, 2, 3)] int level, [Values(-1, 1)] int side)
        => (IEnumerator)Bridge.GetMethod("RunFinalThirdBudget").Invoke(board, new object[] { level, side });
}
