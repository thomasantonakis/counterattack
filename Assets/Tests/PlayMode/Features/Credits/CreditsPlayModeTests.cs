using System;
using System.Collections;
using System.Linq;
using UnityEngine.TestTools;

public sealed class CreditsPlayModeTests
{
    [UnitySetUp]
    public IEnumerator SetUp() => Run(nameof(SetUp));

    [UnityTearDown]
    public IEnumerator TearDown() => Run(nameof(TearDown));

    [UnityTest]
    public IEnumerator MenuCreditsReturnToMainMenu() => Run(nameof(MenuCreditsReturnToMainMenu));

    [UnityTest]
    public IEnumerator ConfirmedQuitHidesBackAndWaitsFiveRealSeconds() =>
        Run(nameof(ConfirmedQuitHidesBackAndWaitsFiveRealSeconds));

    private static IEnumerator Run(string test)
    {
        var fixture = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("CreditsFixture", throwOnError: true);
        return (IEnumerator)fixture.GetMethod(test).Invoke(null, null);
    }
}
