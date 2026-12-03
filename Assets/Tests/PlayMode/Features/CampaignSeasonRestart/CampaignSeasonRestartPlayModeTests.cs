using System;
using System.Collections;
using System.Linq;
using UnityEngine.TestTools;

public sealed class CampaignSeasonRestartPlayModeTests
{
    [UnityTest]
    public IEnumerator RestartChoicesCreateSeparateSeasonSaves()
    {
        var fixture = AppDomain.CurrentDomain.GetAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("CampaignSeasonRestartSceneFixture", throwOnError: true);
        return (IEnumerator)fixture.GetMethod(nameof(RestartChoicesCreateSeparateSeasonSaves)).Invoke(null, null);
    }
}
