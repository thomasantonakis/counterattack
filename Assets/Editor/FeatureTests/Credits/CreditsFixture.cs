using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class CreditsFixture
{
    private static readonly FieldInfo CanQuit = typeof(CreditsScreen)
        .GetField("canQuit", BindingFlags.Static | BindingFlags.NonPublic);

    private static float previousTimeScale;

    public static IEnumerator SetUp()
    {
        previousTimeScale = Time.timeScale;
        yield return SceneManager.LoadSceneAsync("MainMenu");
    }

    public static IEnumerator TearDown()
    {
        Time.timeScale = previousTimeScale;
        typeof(CreditsScreen).GetMethod("Initialize", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, null);
        if (SceneManager.GetActiveScene().name != "MainMenu" ||
            Object.FindAnyObjectByType<AboutMenuPage>() != null)
            yield return SceneManager.LoadSceneAsync("MainMenu");
    }

    public static IEnumerator AboutReturnsToMainMenuAndReopensAtTop()
    {
        var about = FindButtonFor(nameof(MainMenuManager.OpenAbout));
        Assert.That(about.GetComponentInChildren<TMP_Text>().text.Trim(), Is.EqualTo("About"));
        EventSystem.current.SetSelectedGameObject(about.gameObject);
        about.onClick.Invoke();

        var page = Object.FindAnyObjectByType<AboutMenuPage>();
        Assert.That(page, Is.Not.Null);
        Assert.That(page.GetComponent<Image>().color, Is.EqualTo(Color.white));
        Assert.That(about.gameObject.activeInHierarchy, Is.False);
        var scroll = page.GetComponentInChildren<ScrollRect>();
        Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height));
        Assert.That(page.GetComponentsInChildren<Button>().Any(button =>
            button.onClick.GetPersistentMethodName(0) == nameof(AboutMenuPage.BuyBoardGame)), Is.True);

        scroll.verticalNormalizedPosition = 0f;
        FindButtonFor(nameof(AboutMenuPage.BackToMainMenu)).onClick.Invoke();
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("MainMenu"));
        Assert.That(page.gameObject.activeSelf, Is.False);
        Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(about.gameObject));

        about.onClick.Invoke();
        yield return null;
        Assert.That(scroll.verticalNormalizedPosition, Is.EqualTo(1f).Within(0.001f));
    }

    public static IEnumerator MenuCreditsReturnToMainMenu()
    {
        FindButtonFor(nameof(MainMenuManager.OpenAbout)).onClick.Invoke();
        FindButtonFor(nameof(AboutMenuPage.OpenCredits)).onClick.Invoke();

        yield return WaitForScene(CreditsScreen.SceneName);
        var screen = Object.FindAnyObjectByType<CreditsScreen>();
        var background = screen.transform.Find("Black Background").GetComponent<Image>();
        Assert.That(background.color, Is.EqualTo(Color.black));
        Assert.That(background.rectTransform.anchorMin, Is.EqualTo(Vector2.zero));
        Assert.That(background.rectTransform.anchorMax, Is.EqualTo(Vector2.one));
        Assert.That(background.rectTransform.offsetMin, Is.EqualTo(Vector2.zero));
        Assert.That(background.rectTransform.offsetMax, Is.EqualTo(Vector2.zero));

        var draftHeader = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Resources/UI/Common/DraftStateHeader.prefab");
        var instructionFont = draftHeader.transform.Find("MetaText").GetComponent<TMP_Text>().font;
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
            text.color == Color.white && text.alignment == TextAlignmentOptions.Center && text.font == instructionFont), Is.True);

        yield return new WaitForSecondsRealtime(5.2f);
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(CreditsScreen.SceneName));
        Assert.That(CanQuit.GetValue(null), Is.False);
        FindButtonFor(nameof(CreditsScreen.BackToMainMenu)).onClick.Invoke();
        yield return WaitForScene("MainMenu");
    }

    public static IEnumerator ConfirmedQuitHidesBackAndWaitsFiveRealSeconds()
    {
        var panel = Object.FindObjectsByType<MenuConfirmation>(FindObjectsInactive.Include)
            .Single(candidate => candidate.name == "QuitGameConfirmation");
        var confirm = (Button)new SerializedObject(panel).FindProperty("confirmButton").objectReferenceValue;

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
