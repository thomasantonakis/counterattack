using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Save Game in the pause menu of a real match in Room. Every file of the match is in a temporary folder.</summary>
public sealed class SaveGameConfirmationFixture
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly UnityEngine.Random.State random = UnityEngine.Random.state;
    private readonly bool createdApp = ApplicationManager.Instance == null;
    private readonly ApplicationManager app;
    private readonly string previousSave, previousMode;
    private readonly bool previousExplicit;
    private readonly string previousFolder;
    private readonly string previousSettings = PlayerPrefs.GetString("currentGameSettings");
    private readonly bool hadSettings = PlayerPrefs.HasKey("currentGameSettings");
    private string named;
    private MatchManager match;
    private PauseMenuManager pause;
    private SaveGameDialog dialog;

    public SaveGameConfirmationFixture()
    {
        ApplicationManager.EnsureInstanceExists();
        app = ApplicationManager.Instance;
        previousSave = app.LastSavedFileName;
        previousMode = app.SelectedRoomGameMode;
        previousExplicit = app.HasExplicitSaveContext;
        Directory.CreateDirectory(folder);
        previousFolder = app.TestSaveFolder;
        app.TestSaveFolder = folder;
    }

    private static T Field<T>(object owner, string name)
        => (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(owner);
    private string Title => Field<TMP_Text>(dialog, "titleText").text;
    private string Message => Field<TMP_Text>(dialog, "messageText").text;
    private Button Ok => Field<Button>(dialog, "okButton");

    private static IEnumerator Until(Func<bool> ready, string what)
    {
        float end = Time.realtimeSinceStartup + 40f;
        while (!ready())
        {
            Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), what);
            yield return null;
        }
    }

    private IEnumerator OpenMatch(bool withName)
    {
        var game = JsonConvert.DeserializeObject<MatchManager.GameData>(File.ReadAllText("Assets/Tests/Fixtures/LegacyMatchRoster.json"));
        game.gameSettings.gameMode = ApplicationManager.SinglePlayerGameMode;
        game.gameSettings.homeTeamControl = game.gameSettings.awayTeamControl = "Human";
        game.gameSettings.homeRoomPersona = game.gameSettings.awayRoomPersona = game.gameSettings.defaultRoomPersona = "AskHuman";
        if (string.IsNullOrWhiteSpace(game.gameSettings.weatherConditions)) game.gameSettings.weatherConditions = "Clear";
        game.openingSetup = new MatchOpeningSetup { coinTossWinnerIsHome = true, homeHasFirstHalfKickoff = true, homeAttacksLeftToRight = true };
        string setup = Path.Combine(folder, "setup.json");
        File.WriteAllText(setup, JsonConvert.SerializeObject(game));
        app.SetSelectedRoomGameMode(ApplicationManager.SinglePlayerGameMode);
        app.SetActiveSaveFilePath(setup);
        app.PrepareRoomLaunchWithRegularFormation();
        yield return SceneManager.LoadSceneAsync("Room", LoadSceneMode.Single);
        yield return Until(() => MatchManager.Instance != null && MatchManager.Instance.playerTokenManager?.allTokens.Count == 22
            && MatchManager.Instance.ball?.GetCurrentHex() != null
            && !MatchManager.Instance.IsGameplayInputBlocked && !RoomLoadingScreen.IsVisible
            && MatchManager.Instance.CanCreateRuntimeSnapshot(out _), "the match can be saved");
        match = MatchManager.Instance;
        pause = Object.FindAnyObjectByType<PauseMenuManager>(FindObjectsInactive.Include);
        dialog = Field<SaveGameDialog>(pause, "saveGameDialog");
        Assert.That(dialog, Is.Not.Null, "Room has the window");
        Assert.That(dialog.IsOpen, Is.False);
        if (withName)
        {
            named = Path.Combine(folder, "My match.json");
            Assert.That(RoomSaveService.SaveToPath(match, named, overwrite: false, out _, out string error), Is.True, error);
            // As after Load Game: the match writes to its own copy, and Save Game to the named file.
            Assert.That(RoomSaveService.CreateLoadedRunCopy(named, out string run, out error), Is.True, error);
            Assert.That(run, Does.StartWith(folder).And.Not.EqualTo(named));
            app.SetActiveSaveFilePath(run);
        }
        pause.PauseGame();
        yield return null;
    }

    // For the eye: how the window looks, next to the results of the run.
    private static void Picture(string name)
    {
        string directory = UnityEditor.SessionState.GetString("CounterAttack.FrameworkResultDirectory", "");
        if (directory.Length > 0) ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(directory, name + ".png")));
    }

    private void StillPaused(string when)
    {
        Assert.That(pause.pausePanel.activeInHierarchy, Is.True, when);
        Assert.That(match.IsGameplayInputBlocked, Is.True, when);
    }

    private void Press(BaseEventData input) => ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject, input, ExecuteEvents.submitHandler);

    public IEnumerator RunOkHover()
    {
        yield return OpenMatch(withName: true);
        pause.saveMatchButton.onClick.Invoke();
        var events = EventSystem.current;
        yield return Until(() => dialog.IsOpen && !dialog.IsSaving && events.currentSelectedGameObject == Ok.gameObject,
            "OK has keyboard focus");
        var arrow = Ok.transform.Find("ArrowPanel");
        var pointer = new PointerEventData(events);
        ExecuteEvents.Execute(Ok.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        yield return Until(() => arrow.localScale.x > 0.99f, "hover reveals the OK arrow");
        Assert.That(events.currentSelectedGameObject, Is.SameAs(Ok.gameObject));
        Picture("ok-hover");
        yield return null;
        ExecuteEvents.Execute(Ok.gameObject, pointer, ExecuteEvents.pointerExitHandler);
        yield return Until(() => arrow.localScale.x < 0.01f, "leaving OK hides the arrow");
        Assert.That(events.currentSelectedGameObject, Is.SameAs(Ok.gameObject));
        Press(new BaseEventData(events));
        Assert.That(dialog.IsOpen, Is.False);
        StillPaused("after submitting OK");
    }

    public IEnumerator RunSaved(string close)
    {
        yield return OpenMatch(withName: true);
        match.gameData.stats.homeTeamStats.totalGoals = 3;
        string before = File.ReadAllText(named);

        pause.saveMatchButton.onClick.Invoke();
        StillPaused("saving");
        Assert.That(dialog.IsOpen && dialog.IsSaving, Is.True, "the message comes first");
        Assert.That(Title, Is.EqualTo("Saving Game..."));
        Assert.That(Ok.gameObject.activeInHierarchy, Is.False);
        Assert.That(File.ReadAllText(named), Is.EqualTo(before), "nothing is saved before the message is on the screen");
        Assert.That(EventSystem.current.currentSelectedGameObject, Is.Null, "no button of the menu answers to [Enter]");
        pause.saveMatchButton.onClick.Invoke();
        dialog.Close();
        Assert.That(dialog.IsOpen, Is.True, "it cannot be closed while saving");
        // One frame later it has been drawn, and it lies over the menu for the mouse.
        yield return null;
        Assert.That(dialog.IsSaving, Is.True);
        AssertCovers(pause.resumeButton);
        if (close == "OK") Picture("saving");

        yield return Until(() => !dialog.IsSaving, "the match is saved");
        Assert.That(Title, Is.EqualTo("Game Saved"));
        Assert.That(Message, Is.EqualTo("My match"));
        StillPaused("saved");
        string after = File.ReadAllText(named);
        Assert.That((int)JObject.Parse(after)["stats"]["homeTeamStats"]["totalGoals"], Is.EqualTo(3), "the file has the match as it is now");
        yield return null;
        yield return null;
        Assert.That(File.ReadAllText(named), Is.EqualTo(after), "a second click does not save again");
        Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(Ok.gameObject));

        if (close == "OK") { Picture("saved"); yield return null; yield return null; }
        if (close == "Enter") Press(new BaseEventData(EventSystem.current));
        else if (close == "Escape") dialog.Close();
        else ExecuteEvents.Execute(Ok.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
        Assert.That(dialog.IsOpen, Is.False);
        StillPaused("after OK");
        for (int frame = 0; frame < 5; frame++) yield return null;
        StillPaused("until the manager resumes");
        pause.resumeButton.onClick.Invoke();
        Assert.That(pause.pausePanel.activeInHierarchy, Is.False);
        Assert.That(match.IsGameplayInputBlocked, Is.False, "the match goes on");
    }

    private void AssertCovers(Button button)
    {
        Canvas.ForceUpdateCanvases();
        var canvas = button.GetComponentInParent<Canvas>().rootCanvas;
        var center = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,
            ((RectTransform)button.transform).TransformPoint(((RectTransform)button.transform).rect.center));
        var hits = new System.Collections.Generic.List<RaycastResult>();
        canvas.GetComponent<GraphicRaycaster>().Raycast(new PointerEventData(EventSystem.current) { position = center }, hits);
        Assert.That(hits, Is.Not.Empty);
        Assert.That(hits[0].gameObject.transform.IsChildOf(dialog.transform), Is.True, $"{hits[0].gameObject.name} is on top of {button.name}");
    }

    public IEnumerator RunFailed()
    {
        yield return OpenMatch(withName: true);
        string before = File.ReadAllText(named);
        pause.saveMatchButton.onClick.Invoke();
        // The match can no longer be saved when the message is on the screen.
        MatchManager.Instance = null;
        try { yield return Until(() => !dialog.IsSaving, "saving ends"); }
        finally { MatchManager.Instance = match; }
        Assert.That(Title, Is.EqualTo("Game Not Saved"));
        Assert.That(Message, Is.Not.Empty.And.Not.EqualTo("My match"));
        Assert.That(File.ReadAllText(named), Is.EqualTo(before), "the old save is as it was");
        Assert.That(Ok.gameObject.activeInHierarchy, Is.True);
        Picture("not-saved"); yield return null; yield return null;
        Ok.onClick.Invoke();
        Assert.That(dialog.IsOpen, Is.False);
        StillPaused("after a failed save");
    }

    public IEnumerator RunSaveAs(bool submit)
    {
        yield return OpenMatch(withName: true);
        pause.saveMatchAsButton.onClick.Invoke();
        var input = pause.saveNameInput;
        yield return Until(() => input.isFocused, "filename focus");
        Assert.That(input.text, Is.Not.Empty);
        Assert.That(Math.Abs(input.selectionStringAnchorPosition - input.selectionStringFocusPosition), Is.EqualTo(input.text.Length));
        input.text = "Second match";
        if (submit) input.onSubmit.Invoke(input.text);
        else pause.saveAsSaveButton.onClick.Invoke();
        yield return Until(() => dialog.IsOpen && !dialog.IsSaving, "Save As confirmation");
        Assert.That(File.Exists(Path.Combine(folder, "Second match.json")), Is.True);
        Assert.That(pause.saveAsOverlay.activeSelf, Is.False);
        Assert.That(Title, Is.EqualTo("Game Saved"));
        Assert.That(Message, Is.EqualTo("Second match"));
        StillPaused("after Save As");
        Ok.onClick.Invoke();
        Assert.That(dialog.IsOpen, Is.False);
        StillPaused("after OK");
    }

    public IEnumerator RunRememberName()
    {
        yield return OpenMatch(withName: false);
        pause.saveMatchAsButton.onClick.Invoke();
        var input = pause.saveNameInput;
        yield return Until(() => input.isFocused, "first filename focus");
        foreach (string name in new[] { "Cup match", "Cup match v2" })
        {
            input.text = name;
            pause.saveAsSaveButton.onClick.Invoke();
            yield return Until(() => dialog.IsOpen && !dialog.IsSaving, "saved name");
            Ok.onClick.Invoke();
            pause.saveMatchAsButton.onClick.Invoke();
            yield return Until(() => input.isFocused, "reopened filename focus");
            Assert.That(input.text, Is.EqualTo(name));
            Assert.That(Math.Abs(input.selectionStringAnchorPosition - input.selectionStringFocusPosition), Is.EqualTo(name.Length));
        }
        input.text = "Discard this edit";
        pause.saveAsCancelButton.onClick.Invoke();
        pause.saveMatchAsButton.onClick.Invoke();
        Assert.That(input.text, Is.EqualTo("Cup match v2"));
    }

    public IEnumerator RunWithoutName()
    {
        yield return OpenMatch(withName: false);
        pause.saveMatchButton.onClick.Invoke();
        Assert.That(dialog.IsOpen, Is.False, "nothing is being saved yet");
        Assert.That(pause.saveAsOverlay.activeInHierarchy, Is.True, "the match gets a name first");
        StillPaused("while choosing a name");
    }

    public IEnumerator Cleanup()
    {
        if (match != null) MatchManager.Instance = match;
        // Leave Room while the temporary save is still the active one: it writes on close.
        yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
        app.TestSaveFolder = previousFolder;
        if (hadSettings) PlayerPrefs.SetString("currentGameSettings", previousSettings);
        else PlayerPrefs.DeleteKey("currentGameSettings");
        PlayerPrefs.Save();
        if (previousExplicit) app.SetActiveSaveFilePath(previousSave);
        else
        {
            app.ClearActiveSaveContext();
            app.LastSavedFileName = previousSave;
        }
        app.SetSelectedRoomGameMode(previousMode);
        app.ConsumeRegularFormationRoomLaunch();
        if (createdApp) Object.Destroy(app.gameObject);
        UnityEngine.Random.state = random;
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }
}
