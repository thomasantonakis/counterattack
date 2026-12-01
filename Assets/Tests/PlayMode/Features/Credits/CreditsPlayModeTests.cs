using System;
using System.Collections;
using System.Linq;
using UnityEngine.TestTools;

public sealed class CreditsPlayModeTests
{
    [UnityTest]
    public IEnumerator MenuCreditsReturnToMainMenu() => Run(nameof(MenuCreditsReturnToMainMenu));

    [UnityTest]
    public IEnumerator ConfirmedQuitHidesBackAndWaitsFiveRealSeconds() =>
        Run(nameof(ConfirmedQuitHidesBackAndWaitsFiveRealSeconds));

    private static IEnumerator Run(string test)
    {
        var fixture = AppDomain.CurrentDomain.GetAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("CreditsFixture", throwOnError: true);
        return (IEnumerator)fixture.GetMethod(test).Invoke(null, null);
    }
}
