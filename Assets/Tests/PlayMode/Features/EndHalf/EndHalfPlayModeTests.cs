using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;
[Category("EndHalf")]
public sealed class EndHalfPlayModeTests
{
    private object fixture;
    private static Type Bridge=>UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Single(a=>a.GetName().Name=="Assembly-CSharp-Editor").GetType("OnlineFullRoomSceneFixture",true);
    [SetUp] public void Setup()=>fixture=Activator.CreateInstance(Bridge);
    [UnityTearDown] public IEnumerator Cleanup(){if(fixture!=null)yield return (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(fixture,null);fixture=null;}
    [UnityTest]
    public IEnumerator Offer([Values(1, 2, 3, 4)] int half, [Values(true, false)] bool home,
        [Values("accept", "refuse")] string reply) => Run(half, home, reply);

    [UnityTest] public IEnumerator DragCard() => Run(1, true, "drag");

    [UnityTest, Explicit("Interactive two-minute Game view preview")]
    public IEnumerator DragCardPreview() => Run(2, true, "preview");

    [UnityTest] public IEnumerator Timeout() => Run(1, true, "timeout");
    [UnityTest] public IEnumerator StraightToPenalties() => Run(2, false, "penalties");
    [UnityTest] public IEnumerator FullTime() => Run(2, true, "full");

    private IEnumerator Run(int half, bool home, string reply) =>
        (IEnumerator)Bridge.GetMethod("Run").Invoke(fixture,
            new object[] { false, 16, !home, $"end-half:{half}:{home}:{reply}" });
}
