using System;
using System.Collections;
using System.Linq;
using UnityEngine.TestTools;

public sealed class CampaignLoadBrowserPlayModeTests
{
    [UnityTest]
    public IEnumerator LoadBrowserShowsSavedMatchDayAndHubSaveReplacesItsSlot()
    {
        var fixture = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("CampaignMatchResumeSceneFixture", throwOnError: true);
        return (IEnumerator)fixture.GetMethod(nameof(LoadBrowserShowsSavedMatchDayAndHubSaveReplacesItsSlot))
            .Invoke(null, null);
    }
}
