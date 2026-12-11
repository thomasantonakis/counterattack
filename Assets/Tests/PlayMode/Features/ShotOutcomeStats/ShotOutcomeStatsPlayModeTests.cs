using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

public sealed class ShotOutcomeStatsPlayModeTests
{
    private object board;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(a => a.GetName().Name == "Assembly-CSharp-Editor").GetType("GoalkeeperBoxEntryFixture", true);

    [SetUp] public void SetUp() => board = Activator.CreateInstance(Bridge);

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (board != null) yield return (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(board, null);
        board = null;
    }

    [UnityTest] public IEnumerator DefenderBlockBeforeKeeper()
        => Ground(0, onTarget: 0, blocked: 1, goals: 0, saves: 0);

    [UnityTest] public IEnumerator KeeperHoldsShot()
        => Ground(17, onTarget: 1, blocked: 0, goals: 0, saves: 1);

    [UnityTest] public IEnumerator KeeperTieDeflectsShotIntoGoal()
        => Ground(22, onTarget: 1, blocked: 0, goals: 1, saves: 0);

    [UnityTest] public IEnumerator KeeperTieKeepsShotOut()
        => Ground(24, onTarget: 1, blocked: 0, goals: 0, saves: 1);

    [UnityTest] public IEnumerator DefenderBlockAfterKeeperRoll()
        => Ground(29, onTarget: 1, blocked: 0, goals: 0, saves: 0);

    [UnityTest] public IEnumerator NaturalOneMissesAfterBlockChecks()
        => (IEnumerator)Bridge.GetMethod("RunOffTargetShotOutcomeStats").Invoke(board, null);

    [UnityTest] public IEnumerator HeaderBeatsKeeperWithoutDeflection()
        => (IEnumerator)Bridge.GetMethod("RunDirectHeaderGoalOutcomeStats").Invoke(board, null);

    [UnityTest]
    public IEnumerator HeaderKeeperTie([Values(1, -1)] int side, [Values(false, true)] bool scores)
        => (IEnumerator)Bridge.GetMethod("RunHeaderTieOutcomeStats").Invoke(board, new object[] { side, scores });

    private IEnumerator Ground(int branch, int onTarget, int blocked, int goals, int saves)
        => (IEnumerator)Bridge.GetMethod("RunGroundShotOutcomeStats").Invoke(board,
            new object[] { branch, onTarget, blocked, goals, saves });
}
