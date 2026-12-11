using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;
[Category("OnlinePickupKey")]
public sealed class OnlinePickupKeyPlayModeTests
{
    private object fixture;
    private static Type Bridge=>UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Single(a=>a.GetName().Name=="Assembly-CSharp-Editor").GetType("GoalkeeperBoxEntryFixture",true);
    [SetUp] public void Setup()=>fixture=Activator.CreateInstance(Bridge);
    [UnityTearDown] public IEnumerator Cleanup(){if(fixture!=null)yield return (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(fixture,null);fixture=null;}
    [UnityTest] public IEnumerator RealPickupThroughV([Values(1,-1)]int side,[Values(false,true)]bool home,[Values(false,true)]bool defending)
        =>(IEnumerator)Bridge.GetMethod("RunOnlinePickupKey").Invoke(fixture,new object[]{side,home,defending});
    [UnityTest] public IEnumerator ExcludedCollectorCannotUseV([Values(1,-1)]int side,[Values(false,true)]bool home,[Values(false,true)]bool setPiece)
        =>(IEnumerator)Bridge.GetMethod("RunOnlineRestrictedPickup").Invoke(fixture,new object[]{side,home,setPiece});
}
