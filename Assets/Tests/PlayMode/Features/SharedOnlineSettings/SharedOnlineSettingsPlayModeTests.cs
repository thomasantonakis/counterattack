using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("SharedOnlineSettings")]
public sealed class SharedOnlineSettingsPlayModeTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("OnlineFullRoomSceneFixture", true);

    [SetUp]
    public void Setup() => fixture = Activator.CreateInstance(Bridge);

    [UnityTearDown]
    public IEnumerator Cleanup() => (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(fixture, null);

    [UnityTest]
    public IEnumerator BothSeatsSeeSettingsWithoutSharingDropdowns(
        [Values(false, true)] bool awayOpens, [Values("Rain", "Snow")] string weather)
        => (IEnumerator)Bridge.GetMethod("RunSharedOnlineSettings").Invoke(fixture, new object[] { awayOpens, weather });
}
