using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("ExperiencedTimeouts")]
public sealed class ExperiencedTimeoutPlayModeTests
{
    private object board;
    private static Type Bridge => AppDomain.CurrentDomain.GetAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("GoalkeeperBoxEntryFixture", true);

    [SetUp]
    public void SetUp() => board = Activator.CreateInstance(Bridge);

    [UnityTearDown]
    public IEnumerator Cleanup() => (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(board, null);

    [UnityTest]
    public IEnumerator ActionSelectionOrPassTarget([Values(false, true)] bool passSelected)
        => (IEnumerator)Bridge.GetMethod("RunExperiencedActionTimeout").Invoke(board, new object[] { passSelected });
    [UnityTest]
    public IEnumerator FinalThirdMovement([Values("stationary", "running", "grace", "online-grace")] string scenario)
        => (IEnumerator)Bridge.GetMethod("RunExperiencedFinalThirdTimeout").Invoke(board, new object[] { scenario });
    [UnityTest]
    public IEnumerator LongKeeperRushHighlights([Values(1, -1)] int side)
        => (IEnumerator)Bridge.GetMethod("RunExperiencedLongKeeperPreview").Invoke(board, new object[] { side });
}
