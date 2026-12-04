using System;
using System.Collections;
using System.Linq;
using UnityEngine.TestTools;

public sealed class CampaignRoomLineupsPlayModeTests
{
    [UnityTest]
    public IEnumerator DraftJerseysSurviveFixtureLaunchResetAndResume()
    {
        var fixture = AppDomain.CurrentDomain.GetAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("CampaignMatchResumeSceneFixture", throwOnError: true);
        return (IEnumerator)fixture.GetMethod(nameof(DraftJerseysSurviveFixtureLaunchResetAndResume)).Invoke(null, null);
    }
}
