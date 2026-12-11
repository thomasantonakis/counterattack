using System;
using System.Collections;
using System.Linq;
using UnityEngine.TestTools;

public sealed class RoomLoadingScreenPlayModeTests
{
    private object onlineFixture;

    [UnityTest]
    public IEnumerator FreshAndRestoredCampaignRoom() =>
        (IEnumerator)EditorFixture("CampaignMatchResumeSceneFixture")
            .GetMethod(nameof(FreshAndRestoredCampaignRoom)).Invoke(null, null);

    [UnityTest]
    public IEnumerator GuestWaitsForAuthoritativeBoard()
    {
        var type = EditorFixture("OnlineFullRoomSceneFixture");
        onlineFixture = Activator.CreateInstance(type);
        return (IEnumerator)type.GetMethod(nameof(GuestWaitsForAuthoritativeBoard)).Invoke(onlineFixture, null);
    }

    [UnityTearDown]
    public IEnumerator CleanUp()
    {
        if (onlineFixture != null)
            yield return (IEnumerator)onlineFixture.GetType().GetMethod("Cleanup").Invoke(onlineFixture, null);
        onlineFixture = null;
    }

    private static Type EditorFixture(string name) =>
        UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType(name, throwOnError: true);
}
