using System.Collections;
using System.Linq;
using UnityEngine.TestTools;

public sealed class MainMenuAboutPlayModeTests
{
    [UnitySetUp]
    public IEnumerator SetUp() => Run(nameof(SetUp));

    [UnityTearDown]
    public IEnumerator TearDown() => Run(nameof(TearDown));

    [UnityTest]
    public IEnumerator AboutReturnsToMainMenuAndReopensAtTop() => Run(nameof(AboutReturnsToMainMenuAndReopensAtTop));

    private static IEnumerator Run(string method)
    {
        var fixture = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("CreditsFixture", throwOnError: true);
        return (IEnumerator)fixture.GetMethod(method).Invoke(null, null);
    }
}
