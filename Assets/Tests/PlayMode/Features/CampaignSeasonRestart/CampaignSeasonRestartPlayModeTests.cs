using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

public sealed class CampaignSeasonRestartPlayModeTests
{
    private static readonly string[] Formats =
        { "League", "Season", "KnockoutCup", "GroupAndKnockoutCup", "WorldCup" };

    [UnityTest]
    public IEnumerator FinishedCampaignOffersRestartWhenItUsesDrafts([ValueSource(nameof(Formats))] string format)
    {
        var fixture = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("CampaignSeasonRestartSceneFixture", throwOnError: true);
        return (IEnumerator)fixture.GetMethod(nameof(FinishedCampaignOffersRestartWhenItUsesDrafts))
            .Invoke(null, new object[] { format });
    }
}
