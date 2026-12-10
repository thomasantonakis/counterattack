using System.Collections;
using System.Reflection;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class OnlineFrontendEntrySceneFixture
{
    private ApplicationManager app;
    private bool createdApp;
    private string previousMode,previousReturn,previousSettings;
    private bool hadReturn,hadSettings;
    private bool initialized;
    private const string ReturnKey="CreateNewGameReturnSource",SettingsKey="currentGameSettings";
    public IEnumerator Run(string branch)
    {
        Assert.That(OnlineFrontendSession.Current,Is.Null,"Do not replace a live session");
        app=ApplicationManager.Instance;createdApp=app==null;
        if(createdApp){ApplicationManager.EnsureInstanceExists();app=ApplicationManager.Instance;}
        previousMode=app.SelectedRoomGameMode;
        hadReturn=PlayerPrefs.HasKey(ReturnKey);previousReturn=PlayerPrefs.GetString(ReturnKey);
        hadSettings=PlayerPrefs.HasKey(SettingsKey);previousSettings=PlayerPrefs.GetString(SettingsKey);initialized=true;
        PlayerPrefs.SetString(ReturnKey,"Draft");PlayerPrefs.SetString(SettingsKey,"test-sentinel-unmodified");
        string previousSave=app.LastSavedFileName;bool previousExplicit=app.HasExplicitSaveContext;
        if(branch=="offline")
        {
            PlayerPrefs.DeleteKey(ReturnKey);app.SetSelectedRoomGameMode(ApplicationManager.HotSeatGameMode);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/CreateNewGameScene.unity",new LoadSceneParameters(LoadSceneMode.Single));
        }
        else
        {
            var menu=new GameObject("Multiplayer entry under test").AddComponent<MainMenuManager>();
            menu.PlayMultiPlayerGame();
            yield return null; yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(OnlineModeMenu.SceneName));
            var onlineMenu = Object.FindAnyObjectByType<OnlineModeMenu>();
            Assert.That(onlineMenu, Is.Not.Null);
            if (branch == "join-code-length")
            {
                yield return VerifyJoinCodeInput(onlineMenu);
                yield break;
            }
            if (branch == "invalid-join")
            {
                onlineMenu.lobbyCode.text = "bad";
                onlineMenu.Join();
                Assert.That(OnlineFrontendSession.Current, Is.Null);
                Assert.That(onlineMenu.status.text, Does.Contain("8-character"));
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(OnlineModeMenu.SceneName));
                yield break;
            }
            if (branch is "host-early-setup" or "host-auto-setup")
            {
                yield return RunHostSetup(onlineMenu, early: branch == "host-early-setup");
                yield break;
            }
            if (branch is "host-cancel" or "host-retry")
            {
                yield return VerifyNativeHostLobby(onlineMenu, retry: branch == "host-retry");
                yield break;
            }
            if (branch is "save-guard" or "persistent-lifetime")
            {
                app.SetSelectedRoomGameMode(ApplicationManager.OnlineGameMode);
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/CreateNewGameScene.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
            }
            else
            {
                StageHostedLobby(onlineMenu, OnlineSetupAgreementEditorTests.Valid());
                yield return null;
                onlineMenu.continueButton.onClick.Invoke();
            }
        }
        yield return null;yield return null;
        var panel=Object.FindAnyObjectByType<OnlineSetupNetworkPanel>();Assert.That(panel,Is.Not.Null);
        Assert.That(panel.panel.activeSelf,Is.EqualTo(branch is "save-guard" or "persistent-lifetime"));
        Assert.That(app.LastSavedFileName,Is.EqualTo(previousSave));Assert.That(app.HasExplicitSaveContext,Is.EqualTo(previousExplicit));
        if(branch=="offline")
        {
            Assert.That(panel.setup.createGameButton.interactable,Is.False,"Blank offline team names must still be rejected");
            panel.setup.ApplyOnlineSetupSettings(OnlineSetupAgreementEditorTests.Valid());
            yield return null;
            Assert.That(panel.setup.createGameButton.interactable,Is.True,"Valid offline selections must remain available without hosting");
            Assert.That(OnlineFrontendSession.Current,Is.Null);yield break;
        }
        Assert.That(SceneManager.GetActiveScene().name,Is.EqualTo("CreateNewGameScene"));
        Assert.That(app.SelectedRoomGameMode,Is.EqualTo(ApplicationManager.OnlineGameMode));
        Assert.That(panel.setup.createGameButton.interactable,Is.False);
        Assert.That(PlayerPrefs.GetString(SettingsKey),Is.EqualTo("test-sentinel-unmodified"));
        Assert.That(PlayerPrefs.GetString(ReturnKey),Is.EqualTo("Draft"),"Online entry must not restore or consume an offline draft");
        if(branch=="save-guard")
        {
            panel.setup.ApplyOnlineSetupSettings(OnlineSetupAgreementEditorTests.Valid());
            panel.setup.SaveGameSettingsToJson();Assert.That(SceneManager.GetActiveScene().name,Is.EqualTo("CreateNewGameScene"));
            Assert.That(OnlineFrontendSession.Current,Is.Null);Assert.That(panel.connectionStatus.text,Does.Contain("Start an online session"));
        }
        if(branch=="persistent-lifetime")
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(OnlineFrontendEntryAuthoring.PrefabPath));
            var session=root.GetComponent<OnlineFrontendSession>();Assert.That(OnlineFrontendSession.Current,Is.SameAs(session));
            Assert.That(session.Busy,Is.False);Assert.That(session.Client,Is.Null);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity",new LoadSceneParameters(LoadSceneMode.Single));
            Assert.That(OnlineFrontendSession.Current,Is.SameAs(session));session.Close();yield return null;
            Assert.That(OnlineFrontendSession.Current,Is.Null);
        }
        if(branch=="back")
        {
            panel.setup.BackToCreateLoadRoomMenu();yield return null;
            Assert.That(SceneManager.GetActiveScene().name,Is.EqualTo(OnlineModeMenu.SceneName));
        }
        Assert.That(app.LastSavedFileName,Is.EqualTo(previousSave));Assert.That(app.HasExplicitSaveContext,Is.EqualTo(previousExplicit));
    }

    private static IEnumerator VerifyNativeHostLobby(OnlineModeMenu menu, bool retry)
    {
        string firstLobby = null;
        for (int attempt = 0; attempt < (retry ? 2 : 1); attempt++)
        {
            bool previousBackground=Application.runInBackground;
            menu.Host();var session=OnlineFrontendSession.Current;
            Assert.That(session,Is.Not.Null);Assert.That(session.Hosting,Is.True);Assert.That(Application.runInBackground,Is.True);
            double deadline=Time.realtimeSinceStartupAsDouble+65;
            while(session.Busy && session.LobbyCode==null && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            Assert.That(session.Error,Is.Null,session.Error);Assert.That(session.Busy,Is.True);
            Assert.That(OnlineFrontendSessionPolicy.ValidLobbyCode(session.LobbyCode),Is.True,"Native lobby creation must complete");
            Assert.That(session.Client,Is.Null,"No remote manager has authenticated yet");
            if (attempt == 0) firstLobby = session.LobbyCode;
            else Assert.That(session.LobbyCode, Is.Not.EqualTo(firstLobby), "Retry must create a fresh lobby");
            string directory=session.RunDirectory;menu.Back();
            deadline=Time.realtimeSinceStartupAsDouble+15;
            while(OnlineFrontendSession.Current!=null && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            Assert.That(OnlineFrontendSession.Current,Is.Null,"Cancel must dispose the lobby/session without waiting for a guest");
            Assert.That(Application.runInBackground,Is.EqualTo(previousBackground));
            string report=System.IO.File.ReadAllText(System.IO.Path.Combine(directory,"frontend-session-report.json"));
            var json=Newtonsoft.Json.Linq.JObject.Parse(report);
            Assert.That((string)json["status"],Is.EqualTo("closed"));Assert.That((string)json["routingPolicy"],Is.EqualTo("AllowRelays"));
            string evidence=SessionState.GetString("CounterAttack.FrameworkResultDirectory","");
            if(!string.IsNullOrEmpty(evidence))System.IO.File.WriteAllText(System.IO.Path.Combine(evidence,"frontend-session-report.json"),report);
            Assert.That(SceneManager.GetActiveScene().name,Is.EqualTo("MainMenu"));
            if (retry && attempt == 0)
            {
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode($"Assets/Scenes/{OnlineModeMenu.SceneName}.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                menu = Object.FindAnyObjectByType<OnlineModeMenu>();
                Assert.That(menu, Is.Not.Null);
            }
        }
    }

    private static IEnumerator VerifyJoinCodeInput(OnlineModeMenu menu)
    {
        var field = menu.lobbyCode;
        Assert.That(menu.joinButton.interactable, Is.False);
        field.ActivateInputField();
        yield return null;
        foreach (char character in "00a7f29")
            field.ProcessEvent(new Event { type = EventType.KeyDown, character = character });
        Assert.That(field.text, Is.EqualTo("00a7f29"));
        Assert.That(menu.joinButton.interactable, Is.False);
        field.ProcessEvent(new Event { type = EventType.KeyDown, character = 'c' });
        Assert.That(menu.joinButton.interactable, Is.True);
        field.text = "00a7f29";
        Assert.That(menu.joinButton.interactable, Is.False);

        // TextMeshPro forwards its Paste shortcut to Append(string).
        var paste = typeof(TMPro.TMP_InputField).GetMethod("Append", BindingFlags.Instance | BindingFlags.NonPublic,
            null, new[] { typeof(string) }, null);
        void Paste(string value)
        {
            field.text = string.Empty;
            paste.Invoke(field, new object[] { value });
            Assert.That(field.text, Is.EqualTo(value));
        }
        Paste("00a7f29c0");
        Assert.That(menu.joinButton.interactable, Is.False);
        Paste("00a7f29G");
        Assert.That(menu.joinButton.interactable, Is.False);
        Paste(" 00a7f29c ");
        Assert.That(menu.joinButton.interactable, Is.True);
        Assert.That(OnlineModeMenu.TryReadLobbyCode(field.text, out var pastedCode), Is.True);
        Assert.That(pastedCode, Is.EqualTo("00A7F29C"));
        Paste("00a7f29c");
        Assert.That(menu.joinButton.interactable, Is.True);
        Assert.That(OnlineModeMenu.TryReadLobbyCode(field.text, out var code), Is.True);
        Assert.That(code, Is.EqualTo("00A7F29C"));
    }

    private static OnlineFrontendSession StageHostedLobby(OnlineModeMenu menu, GameSettings initial)
    {
        const BindingFlags privateFields = BindingFlags.Instance | BindingFlags.NonPublic;
        var session = Object.Instantiate(menu.sessionPrefab);
        typeof(OnlineFrontendSession).GetProperty(nameof(session.Hosting)).SetValue(session, true);
        typeof(OnlineFrontendSession).GetProperty(nameof(session.LobbyCode)).SetValue(session, "00A7F29C");
        typeof(OnlineFrontendSession).GetField("initial", privateFields).SetValue(session, initial);
        typeof(OnlineModeMenu).GetField("hostedSession", privateFields).SetValue(menu, session);
        return session;
    }

    private static IEnumerator RunHostSetup(OnlineModeMenu menu, bool early)
    {
        const BindingFlags privateFields = BindingFlags.Instance | BindingFlags.NonPublic;
        var initial = OnlineSetupAgreementEditorTests.Valid();
        var session = StageHostedLobby(menu, initial);
        yield return null;

        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(OnlineModeMenu.SceneName));
        Assert.That(menu.continueButton.IsInteractable(), Is.True);
        Assert.That(session.Client, Is.Null);
        if (early)
        {
            menu.continueButton.onClick.Invoke();
            yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("CreateNewGameScene"));
            var panel = Object.FindAnyObjectByType<OnlineSetupNetworkPanel>();
            Assert.That(panel.setup.homeTeamInputField.text, Is.EqualTo(initial.homeTeamName));
            Assert.That(panel.setup.createGameButton.interactable, Is.False);
            panel.setup.homeTeamInputField.text = "Edited while waiting";
            Assert.That(panel.setup.createGameButton.interactable, Is.False,
                "Local team-name validation must not enable online confirmation before setup connects.");
            panel.setup.homeTeamInputField.SetTextWithoutNotify("Early Home");
        }

        var compatibility = OnlineFrontendSessionPolicy.Compatibility();
        var protocol = OnlineFrontendSessionPolicy.CreateMatchProtocol("host-setup-test", "home", "away", compatibility);
        Assert.That(protocol.BindAuthenticatedAccount("home", "frontend-host", compatibility), Is.True);
        Assert.That(protocol.BindAuthenticatedAccount("away", "guest", compatibility), Is.True);
        var channelFactory = typeof(OnlineFrontendSession).GetMethod("CreateHostSetupChannel", privateFields);
        var channel = (OnlineSetupHostChannel)channelFactory.Invoke(session,
            new object[] { protocol, "away", (System.Func<double>)(() => Time.realtimeSinceStartupAsDouble) });
        channel.Begin();
        typeof(OnlineFrontendSession).GetField("channel", privateFields).SetValue(session, channel);
        var clientAvailable = (System.Action<OnlineSetupClient>)typeof(OnlineFrontendSession)
            .GetField(nameof(OnlineFrontendSession.ClientAvailable), privateFields).GetValue(session);
        clientAvailable?.Invoke(channel.Client);
        yield return null;
        yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("CreateNewGameScene"));
        Assert.That(OnlineFrontendSession.Current, Is.SameAs(session));
        if (early)
            Assert.That(channel.Client.ViewSettings().homeTeamName, Is.EqualTo("Early Home"));
    }

    public IEnumerator Cleanup()
    {
        if(!initialized)yield break;
        if(OnlineFrontendSession.Current!=null){OnlineFrontendSession.Current.Close();yield return null;}
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity",new LoadSceneParameters(LoadSceneMode.Single));
        if(hadReturn)PlayerPrefs.SetString(ReturnKey,previousReturn);else PlayerPrefs.DeleteKey(ReturnKey);
        if(hadSettings)PlayerPrefs.SetString(SettingsKey,previousSettings);else PlayerPrefs.DeleteKey(SettingsKey);
        if(app!=null){app.SetSelectedRoomGameMode(previousMode);if(createdApp)Object.Destroy(app.gameObject);}
        yield return null;
    }
}
