using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class CreditsFixture
{
    private static readonly FieldInfo CanQuit = typeof(CreditsScreen)
        .GetField("canQuit", BindingFlags.Static | BindingFlags.NonPublic);

    public static IEnumerator MenuCreditsReturnToMainMenu()
    {
        yield return SceneManager.LoadSceneAsync("MainMenu");
        FindButtonFor(nameof(MainMenuManager.OpenCredits)).onClick.Invoke();

        yield return WaitForScene(CreditsScreen.SceneName);
        var screen = Object.FindAnyObjectByType<CreditsScreen>();
        var group = screen.transform.Find("Credits");
        Assert.That(((RectTransform)group).anchoredPosition, Is.EqualTo(Vector2.zero));
        Assert.That(group.GetComponentsInChildren<TMP_Text>().Select(text => text.text), Is.EqualTo(new[]
        {
            "Board Game Creation", "Colin Webster",
            "Video Game Development", "Thomas Antonakis",
            "Video Game pitch elements Design", "Thomas Antonakis",
            "Video Game Graphic elements Design", "Simone Vettori"
        }));
        Assert.That(group.GetComponentsInChildren<TMP_Text>().All(text =>
            text.color == Color.white && text.alignment == TextAlignmentOptions.Center), Is.True);

        yield return new WaitForSecondsRealtime(5.2f);
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(CreditsScreen.SceneName));
        Assert.That(CanQuit.GetValue(null), Is.False);
        FindButtonFor(nameof(CreditsScreen.BackToMainMenu)).onClick.Invoke();
        yield return WaitForScene("MainMenu");
    }

    public static IEnumerator ConfirmedQuitHidesBackAndWaitsFiveRealSeconds()
    {
        yield return SceneManager.LoadSceneAsync("MainMenu");
        var panel = Object.FindObjectsByType<MenuConfirmation>(FindObjectsInactive.Include)
            .Single(candidate => candidate.name == "QuitGameConfirmation");
        var confirm = (Button)new SerializedObject(panel).FindProperty("confirmButton").objectReferenceValue;
        float previousTimeScale = Time.timeScale;
        try
        {
            Time.timeScale = 0f;
            int cleanupCalls = 0;
            panel.ShowQuit(() => cleanupCalls++);
            confirm.onClick.Invoke();
            Assert.That(cleanupCalls, Is.EqualTo(1));

            yield return WaitForScene(CreditsScreen.SceneName);
            float started = Time.realtimeSinceStartup;
            var screen = Object.FindAnyObjectByType<CreditsScreen>();
            var back = (Button)new SerializedObject(screen).FindProperty("backButton").objectReferenceValue;
            Assert.That(back.gameObject.activeSelf, Is.False);

            while (!(bool)CanQuit.GetValue(null) && Time.realtimeSinceStartup - started < 8f)
                yield return null;

            Assert.That(CanQuit.GetValue(null), Is.True);
            Assert.That(Time.realtimeSinceStartup - started, Is.GreaterThanOrEqualTo(4.9f));
        }
        finally
        {
            Time.timeScale = previousTimeScale;
            typeof(CreditsScreen).GetMethod("Initialize", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, null);
        }
        yield return SceneManager.LoadSceneAsync("MainMenu");
    }

    private static Button FindButtonFor(string method)
    {
        return Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude)
            .Single(button => Enumerable.Range(0, button.onClick.GetPersistentEventCount())
                .Any(index => button.onClick.GetPersistentMethodName(index) == method));
    }

    private static IEnumerator WaitForScene(string name)
    {
        float deadline = Time.realtimeSinceStartup + 5f;
        while (SceneManager.GetActiveScene().name != name && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(name));
    }
}
