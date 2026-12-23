using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("TutorialRecording")]
public sealed class TutorialRecordingPlayModeTests
{
    object fixture;

    [UnityTest]
    public IEnumerator RetryKeepsSelectionAndExportsOnlyChosenMoveAndRoll() => Run(false);

    [UnityTest]
    public IEnumerator QueueThenSaveAgainInSameRun() => Run(true);

    IEnumerator Run(bool repeat)
    {
        var type = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
            .Single(a => a.GetName().Name == "Assembly-CSharp-Editor").GetType("GoalkeeperBoxEntryFixture", true);
        fixture = Activator.CreateInstance(type);
        yield return (IEnumerator)type.GetMethod("RunTutorialRecording").Invoke(fixture, new object[] { repeat });
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (fixture != null) yield return (IEnumerator)fixture.GetType().GetMethod("Cleanup").Invoke(fixture, null);
    }
}
