using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("TutorialDraft")]
public sealed class TutorialDraftPlayModeTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("OfflineDraftPresentationFixture", true);

    [SetUp] public void SetUp() => fixture = Activator.CreateInstance(Bridge);

    [UnityTest]
    public IEnumerator SevenRoundsAndTwoSwapsReachRoom()
        => (IEnumerator)Bridge.GetMethod("RunTutorialDraft").Invoke(fixture, null);

    [UnityTest]
    public IEnumerator CustomDealAndConsecutiveHomePicksChangeCardAccess()
        => (IEnumerator)Bridge.GetMethod("RunCustomDraft").Invoke(fixture, new object[] { 1 });

    [UnityTest]
    public IEnumerator ThreeMessagesBeforeDraftRoll()
        => (IEnumerator)Bridge.GetMethod("RunCustomDraft").Invoke(fixture, new object[] { 3 });

    [UnityTest]
    public IEnumerator SavingFramesClearAndPlainDragPromptRejectsDoubleClick()
        => (IEnumerator)Bridge.GetMethod("RunCustomDraft").Invoke(fixture, new object[] { 2 });

    [UnityTest]
    public IEnumerator KickoffRollWaitsFiveSecondsAndOpponentTakesKickoff()
        => (IEnumerator)Bridge.GetMethod("RunTutorialKickoffTimeout").Invoke(fixture, null);

    [UnityTest]
    public IEnumerator ZimmerCanRetreatAndFaceSoaresButCannotRecoverLooseBall()
        => (IEnumerator)Bridge.GetMethod("RunTutorialKeeper").Invoke(fixture, null);

    [UnityTearDown]
    public IEnumerator Cleanup() => (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(fixture, null);
}
