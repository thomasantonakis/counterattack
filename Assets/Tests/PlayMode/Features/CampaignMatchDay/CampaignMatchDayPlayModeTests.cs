using System;
using System.Collections;
using System.Linq;
using UnityEngine.TestTools;

public sealed class CampaignMatchDayPlayModeTests
{
    [UnityTest]
    public IEnumerator HumanFixtureReturnsFromRoomWithTheCompletedMatchday() =>
        Run(nameof(HumanFixtureReturnsFromRoomWithTheCompletedMatchday));

    [UnityTest]
    public IEnumerator GroupScheduleAndCupBracketShareTheAuthoredHub() =>
        Run(nameof(GroupScheduleAndCupBracketShareTheAuthoredHub));

    private static IEnumerator Run(string name)
    {
        var fixture = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("CampaignMatchDaySceneFixture", throwOnError: true);
        return (IEnumerator)fixture.GetMethod(name).Invoke(null, null);
    }
}
