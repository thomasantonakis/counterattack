using System;
using System.Collections;
using System.Linq;
using UnityEngine.TestTools;

public sealed class CampaignPrematchAvailabilityPlayModeTests
{
    [UnityTest]
    public IEnumerator ShowsUnavailableAndTiredPlayersButSpawnsOnlyEligibleSquad() =>
        Run(nameof(ShowsUnavailableAndTiredPlayersButSpawnsOnlyEligibleSquad));

    [UnityTest]
    public IEnumerator UnavailablePlayersFollowDefaultSlotOrderAtTheEndOfTheBench() =>
        Run(nameof(UnavailablePlayersFollowDefaultSlotOrderAtTheEndOfTheBench));

    private static IEnumerator Run(string method)
    {
        var fixture = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("CampaignMatchResumeSceneFixture", throwOnError: true);
        return (IEnumerator)fixture.GetMethod(method)
            .Invoke(null, null);
    }
}
