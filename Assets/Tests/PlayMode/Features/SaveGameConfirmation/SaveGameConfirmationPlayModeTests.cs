using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

/// <summary>Save Game shows that it saves and how it went, and leaves the match paused.</summary>
public sealed class SaveGameConfirmationPlayModeTests
{
    private object room;
    private static Type Bridge => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
        .Single(a => a.GetName().Name == "Assembly-CSharp-Editor").GetType("SaveGameConfirmationFixture", true);
    [SetUp] public void SetUp() => room = Activator.CreateInstance(Bridge);
    [UnityTearDown] public IEnumerator TearDown()
    {
        if (room != null) yield return (IEnumerator)Bridge.GetMethod("Cleanup").Invoke(room, null);
        room = null;
    }
    private IEnumerator Call(string name, params object[] with) => (IEnumerator)Bridge.GetMethod(name).Invoke(room, with);
    [UnityTest] public IEnumerator SavedAndStillPaused([Values("OK", "Enter", "Escape")] string close) => Call("RunSaved", close);
    [UnityTest] public IEnumerator SaveAsStaysPaused([Values(true, false)] bool submit) => Call("RunSaveAs", submit);
    [UnityTest] public IEnumerator ReopensWithLastSavedName() => Call("RunRememberName");
    [UnityTest] public IEnumerator OkHoverKeepsKeyboardFocus() => Call("RunOkHover");
    [UnityTest] public IEnumerator FailedAndStillPaused() => Call("RunFailed");
    [UnityTest] public IEnumerator AMatchWithoutANameGetsOneFirst() => Call("RunWithoutName");
}
