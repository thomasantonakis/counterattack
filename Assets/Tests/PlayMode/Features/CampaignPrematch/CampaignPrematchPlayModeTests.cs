using System;
using System.Collections;
using System.Linq;
using UnityEngine.TestTools;

public sealed class CampaignPrematchPlayModeTests
{
    [UnityTest]
    public IEnumerator EditSquadAndTossBeforeRoomThenResumeAndStartOver()
    {
        var fixture = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("CampaignMatchResumeSceneFixture", throwOnError: true);
        return (IEnumerator)fixture.GetMethod(nameof(EditSquadAndTossBeforeRoomThenResumeAndStartOver)).Invoke(null, null);
    }
}
