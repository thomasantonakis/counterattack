using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("AudioVolumeSliders")]
public sealed class OnlineAudioVolumeSliderTests
{
    private object fixture;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor")
        .GetType("OnlineFullRoomSceneFixture", true);

    [SetUp]
    public void Setup() => fixture = Activator.CreateInstance(Bridge);

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (fixture != null)
            yield return (IEnumerator)Bridge.GetMethod("CleanupSpectatorView").Invoke(fixture, null);
        fixture = null;
    }

    [UnityTest]
    public IEnumerator ManagersSetLocalVolumeWithoutSendingACommand([Values(false, true)] bool guest)
        => (IEnumerator)Bridge.GetMethod("RunOnlineManagerVolume").Invoke(fixture, new object[] { guest });

    [UnityTest]
    public IEnumerator SpectatorSetsLocalVolumeWhileMatchOptionsStayReadOnly()
        => (IEnumerator)Bridge.GetMethod("RunSpectatorVolume").Invoke(fixture, null);
}
