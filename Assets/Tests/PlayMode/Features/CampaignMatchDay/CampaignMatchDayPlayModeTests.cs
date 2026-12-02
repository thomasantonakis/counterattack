using System;
using System.Collections;
using System.Linq;
using UnityEngine.TestTools;

public sealed class CampaignMatchDayPlayModeTests
{
    [UnityTest]
    public IEnumerator HumanFixtureReturnsFromRoomWithTheCompletedMatchday()
    {
        var fixture = AppDomain.CurrentDomain.GetAssemblies()
            .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
            .GetType("CampaignMatchDaySceneFixture", throwOnError: true);
        return (IEnumerator)fixture.GetMethod(nameof(HumanFixtureReturnsFromRoomWithTheCompletedMatchday)).Invoke(null, null);
    }
}
