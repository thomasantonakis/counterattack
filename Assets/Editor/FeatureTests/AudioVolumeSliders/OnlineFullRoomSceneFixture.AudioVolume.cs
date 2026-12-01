using System.Collections;
using System.Linq;
using CounterAttack.Online;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed partial class OnlineFullRoomSceneFixture
{
    public IEnumerator RunOnlineManagerVolume(bool guest)
    {
        InitializeFixture();
        SuppressLegacyRoomRunner();
        const string matchId = "audio-volume-online-room";
        var compatibility = new OnlineCompatibility("ground-wire-v7", "ground-rules-v1", OnlineFullRoomBootstrap.Catalog);
        var protocol = OnlineFrontendSessionPolicy.CreateMatchProtocol(matchId, "home", "away", compatibility);
        protocol.BindAuthenticatedAccount("home", "h", compatibility);
        protocol.BindAuthenticatedAccount("away", "a", compatibility);
        var data = Data(16, false, useFrontendSeats: true);
        yield return LoadNativeRoom(data, false, matchId);
        var host = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var authority = new OnlineGroundPassAuthority(host.match, protocol);
        var publication = authority.Capture();
        publication.isSharedPaused = true;
        publication.pauseRequester = OnlineTeam.Home.ToString();

        if (guest) yield return LoadPresentationGuest(data, matchId, nativeRoom: true);
        var board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        board.controls.Configure(board.localTeam);
        int sharedCommands = 0;
        board.controls.Requested += message =>
        {
            if (message.actionId is OnlineSharedPause.OpenSettingsAction or OnlineSharedPause.CloseSettingsAction)
            {
                publication.settingsOpen = message.actionId == OnlineSharedPause.OpenSettingsAction;
                board.controls.Reply(new OnlineGroundPassMessage { status = OnlineCommandStatus.Accepted.ToString() });
                board.Display(publication, guest ? "guest" : "host");
            }
            else sharedCommands++;
        };
        board.Display(publication, guest ? "guest" : "host");

        var menu = Object.FindAnyObjectByType<PauseMenuManager>(FindObjectsInactive.Include);
        yield return AssertLocalVolumeSliders(menu, board);
        Assert.That(sharedCommands, Is.Zero);
    }

    private static IEnumerator AssertLocalVolumeSliders(PauseMenuManager menu, OnlineGroundPassBoard board)
    {
        using var gameLevel = new LocalAudioLevelScope(GameplayAudioCategory.Game);
        using var musicLevel = new LocalAudioLevelScope(GameplayAudioCategory.Music);
        using var stadiumLevel = new LocalAudioLevelScope(GameplayAudioCategory.Stadium);
        var preferences = GameplayAudioPreferences.Local;
        var director = Object.FindAnyObjectByType<GameplayAudioDirector>();
        Assert.That(director, Is.Not.Null);
        var channels = new[]
        {
            (GameplayAudioCategory.Game, director.gameEffects),
            (GameplayAudioCategory.Music, director.music),
            (GameplayAudioCategory.Stadium, director.announcements)
        };
        foreach (var (category, _) in channels) preferences.SetLevel(category, 8);
        Assert.That(menu.editSettings.IsInteractable(), Is.True);
        Assert.That(menu.editSettings.gameObject.activeInHierarchy, Is.True);

        bool matchPausedBefore = board.match.IsPauseMenuOpen;
        string sharedBefore = JsonConvert.SerializeObject(board.match.gameData.gameSettings);
        menu.editSettings.onClick.Invoke();
        yield return null;
        Assert.That(menu.editSettingsPanel.activeInHierarchy, Is.True);
        if (board.controls == null)
        {
            Assert.That(menu.editWeatherDropdown.interactable, Is.False);
            Assert.That(menu.editTiebreakerDropdown.interactable, Is.False);
        }

        var view = menu.editSettingsPanel.GetComponentInChildren<GameplayAudioSettingsView>();
        foreach (var (category, source) in channels)
        {
            Assert.That(source, Is.Not.Null);
            var row = view.rows.Single(option => option.category == category);
            Assert.That(row.slider.IsInteractable(), Is.True);
            Assert.That(row.valueText.text, Is.EqualTo("8"));
            float baseline = source.volume;
            Assert.That(baseline, Is.GreaterThan(0f));
            row.slider.value = 3;
            Assert.That(source.volume, Is.EqualTo(baseline * 3f / 8f).Within(0.0001f));
            Assert.That(row.valueText.text, Is.EqualTo("3"));
            row.slider.value = 0;
            Assert.That(source.volume, Is.Zero);
            row.slider.value = 3;
        }
        Assert.That(board.match.IsPauseMenuOpen, Is.EqualTo(matchPausedBefore));
        Assert.That(JsonConvert.SerializeObject(board.match.gameData.gameSettings), Is.EqualTo(sharedBefore));

        menu.editSettingsBackButton.onClick.Invoke();
        yield return null;
        Assert.That(menu.editSettingsPanel.activeSelf, Is.False);
        Assert.That(menu.pausePanel.activeInHierarchy, Is.True);
        menu.editSettings.onClick.Invoke();
        yield return null;
        Assert.That(view.rows.Select(row => row.slider.value), Is.All.EqualTo(3f));
        menu.editSettingsBackButton.onClick.Invoke();
        yield return null;
    }
}
