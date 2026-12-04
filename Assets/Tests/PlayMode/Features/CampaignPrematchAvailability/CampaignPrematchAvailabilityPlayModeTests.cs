using System;
using System.Collections;
using System.Linq;
using UnityEngine.TestTools;

public sealed class CampaignPrematchAvailabilityPlayModeTests
{
    [UnityTest]
    public IEnumerator ShowsUnavailableAndTiredPlayersButSpawnsOnlyEligibleSquad()
    {
        var fixture = AppDomain.CurrentDomain.GetAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("CampaignMatchResumeSceneFixture", throwOnError: true);
        return (IEnumerator)fixture.GetMethod(nameof(ShowsUnavailableAndTiredPlayersButSpawnsOnlyEligibleSquad))
            .Invoke(null, null);
    }
}
