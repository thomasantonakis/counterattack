using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

public sealed class CampaignDraftPlayModeTests
{
    [UnityTest, Order(1)]
    public IEnumerator SetupOpensDraftAndBackRequiresConfirmation() => Run(nameof(SetupOpensDraftAndBackRequiresConfirmation));

    [UnityTest, Order(2)]
    public IEnumerator FinishedRosterCanBeRearrangedThenConfirmed() => Run(nameof(FinishedRosterCanBeRearrangedThenConfirmed));

    private static IEnumerator Run(string method)
    {
        var fixture = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("CampaignDraftSceneFixture", throwOnError: true);
        return (IEnumerator)fixture.GetMethod(method).Invoke(null, null);
    }
}
