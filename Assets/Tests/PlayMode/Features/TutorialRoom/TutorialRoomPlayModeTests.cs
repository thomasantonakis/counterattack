using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("TutorialRoom")]
public sealed class TutorialRoomPlayModeTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("OfflineDraftPresentationFixture", true);

    [SetUp] public void SetUp() => fixture = Activator.CreateInstance(Bridge);

    [UnityTest, Timeout(240000)]
    public IEnumerator ExitDuringSetupRestoresMenu()
        => (IEnumerator)Bridge.GetMethod("RunTutorialExit").Invoke(fixture, null);

    [UnityTest, Timeout(600000)]
    public IEnumerator GuidedMatchThroughCelebrationAndOutro()
        => (IEnumerator)Bridge.GetMethod("RunGuidedRoom").Invoke(fixture, null);

    [UnityTearDown]
    public IEnumerator Cleanup() => (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(fixture, null);
}
