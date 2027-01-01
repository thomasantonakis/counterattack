using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

[Category("KickoffMemory")]
public sealed class KickoffMemoryPlayModeTests
{
    private object fixture;
    private static Type Bridge=>UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Single(a=>a.GetName().Name=="Assembly-CSharp-Editor").GetType("GoalkeeperBoxEntryFixture",true);
    [SetUp] public void Setup()=>fixture=Activator.CreateInstance(Bridge);
    [UnityTearDown] public IEnumerator Cleanup()
    {if(fixture!=null)yield return (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(fixture,null);fixture=null;}
    [UnityTest]
    public IEnumerator ConfirmedTeamsReturnAfterChangingEnds([Values(1,-1)] int side)
        => (IEnumerator)Bridge.GetMethod("RunKickoffMemory").Invoke(fixture, new object[]{side});
}
