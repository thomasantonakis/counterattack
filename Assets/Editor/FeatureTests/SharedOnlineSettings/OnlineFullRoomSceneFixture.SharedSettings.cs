using System.Collections;
using System.Linq;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed partial class OnlineFullRoomSceneFixture
{
    public IEnumerator RunSharedOnlineSettings(bool awayOpens, string weather)
    {
        string expectedBall = weather == "Snow" ? "Orange" : "White";
        InitializeFixture();
        SuppressLegacyRoomRunner();
        const string matchId = "shared-online-settings";
        var compatibility = new OnlineCompatibility("ground-wire-v7", "ground-rules-v1", OnlineFullRoomBootstrap.Catalog);
        var protocol = OnlineFrontendSessionPolicy.CreateMatchProtocol(matchId, "home", "away", compatibility);
        Assert.That(protocol.BindAuthenticatedAccount("home", "h", compatibility), Is.True);
        Assert.That(protocol.BindAuthenticatedAccount("away", "a", compatibility), Is.True);
        var data = Data(16, false, useFrontendSeats: true);
        yield return LoadNativeRoom(data, false, matchId);
        var host = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var view = Object.FindAnyObjectByType<PauseMenuManager>();
        var authority = new OnlineGroundPassAuthority(host.match, protocol);
        OnlineGroundPassState paused, opened, edited, closed;
        using (var pause = new OnlineSharedPause(protocol, host.match))
        {
            string requester = awayOpens ? "a" : "h";
            string other = awayOpens ? "h" : "a";
            OnlineCommandStatus Submit(string seat, string action, long? revision = null) =>
                pause.Submit(seat, new OnlineMatchCommand(matchId,
                    pause.LastAcceptedSequence(seat == "h" ? OnlineTeam.Home : OnlineTeam.Away) + 1,
                    revision ?? pause.Revision, "shared-pause", action)).Status;
            Assert.That(Submit(requester, OnlineSharedPause.OpenSettingsAction), Is.EqualTo(OnlineCommandStatus.NotReady));
            Assert.That(Submit(requester, OnlineSharedPause.RequestAction), Is.EqualTo(OnlineCommandStatus.Accepted));
            paused = pause.Capture(authority);
            host.controls.Configure(OnlineTeam.Home);
            host.Display(paused, "host");
            host.controls.Requested += message =>
            {
                var reply = pause.Submit("h", message.ToCommand());
                Assert.That(reply.Status, Is.EqualTo(OnlineCommandStatus.Accepted));
                host.controls.Reply(new OnlineGroundPassMessage { status = reply.Status.ToString() });
                host.Display(pause.Capture(authority), "host");
            };
            Assert.That(view.pausePanel.activeInHierarchy, Is.True);
            if (awayOpens) Assert.That(Submit("a", OnlineSharedPause.OpenSettingsAction), Is.EqualTo(OnlineCommandStatus.Accepted));
            else view.editSettings.onClick.Invoke();
            opened = pause.Capture(authority);
            host.Display(opened, "host");
            Assert.That(view.editSettingsPanel.activeInHierarchy, Is.True);
            Assert.That(view.pausePanel.activeSelf, Is.False);
            AssertPermissions(view, home: true);
            Assert.That(Submit("a", "settings:3:Sunset"),
                Is.EqualTo(OnlineCommandStatus.WrongTeam));
            Assert.That(Submit("h", "settings:8:unused"),
                Is.EqualTo(OnlineCommandStatus.WrongTeam));
            Assert.That(Submit("a", "settings:2:" + weather),
                Is.EqualTo(OnlineCommandStatus.WrongTeam));

            Assert.That(Submit("a", "settings:1:3"), Is.EqualTo(OnlineCommandStatus.WrongTeam));

            // The authored dropdown initializes its tween runner on the first visible frame.
            yield return null;
            var fixtureLighting = view.editFixtureLightingDropdown;
            fixtureLighting.Show();
            Assert.That(fixtureLighting.IsExpanded, Is.True);
            var settings = host.match.gameData.gameSettings;
            var keeper = TokenKitCatalog.GetAllPresets().First(option =>
                option != null && option.Id.StartsWith("gk", System.StringComparison.OrdinalIgnoreCase)
                && option.Id != TokenKitCatalog.GetPresetByIdOrAlias(settings.awayGKKit)?.Id
                && string.IsNullOrEmpty(CreateNewGameManager.ValidateSelectedKits(
                    TokenKitCatalog.GetPresetByIdOrAlias(settings.homeKit),
                    TokenKitCatalog.GetPresetByIdOrAlias(settings.awayKit),
                    TokenKitCatalog.GetPresetByIdOrAlias(settings.homeGKKit),
                    option,
                    TokenKitCatalog.GetSimilarityBreakdown(settings.homeKit, settings.awayKit))));
            Assert.That(Submit("a", "settings:8:" + keeper.Id), Is.EqualTo(OnlineCommandStatus.Accepted));
            host.Display(pause.Capture(authority), "host");
            Assert.That(fixtureLighting.IsExpanded, Is.True, "The other seat's kit commit leaves this dropdown open.");
            Assert.That(view.editAwayGKKitDropdown.captionText.text, Is.EqualTo(keeper.DisplayName));
            fixtureLighting.Hide();
            fixtureLighting.value = fixtureLighting.options.FindIndex(option => option.text == FixtureLightingOptions.Label("Sunset"));
            view.editWeatherDropdown.value = view.editWeatherDropdown.options.FindIndex(option => option.text == weather);
            view.editPlayerAssistanceDropdown.value = view.editPlayerAssistanceDropdown.options.FindIndex(option => option.text == "Experienced");
            edited = pause.Capture(authority);
            Assert.That(settings.weatherConditions, Is.EqualTo(weather));
            Assert.That(settings.ballColor, Is.EqualTo(expectedBall));
            Assert.That(settings.playerAssistance, Is.EqualTo(3));
            Assert.That(host.match.gameData.gameSettings.fixtureLighting, Is.EqualTo("Sunset"));

            Assert.That(Submit(other, OnlineSharedPause.CloseSettingsAction), Is.EqualTo(OnlineCommandStatus.Accepted));
            closed = pause.Capture(authority);
            host.Display(closed, "host");
            Assert.That(view.pausePanel.activeInHierarchy, Is.True);
            Assert.That(view.editSettingsPanel.activeSelf, Is.False);
            Assert.That(pause.IsPaused, Is.True);
        }

        yield return LoadPresentationGuest(data, matchId, nativeRoom: true);
        var guest = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        view = Object.FindAnyObjectByType<PauseMenuManager>();
        guest.controls.Configure(OnlineTeam.Away);
        guest.Display(paused, "guest");
        guest.Display(RoundTrip(opened), "guest");
        Assert.That(view.editSettingsPanel.activeInHierarchy, Is.True);
        Assert.That(view.pausePanel.activeSelf, Is.False);
        AssertPermissions(view, home: false);
        Assert.That(view.editFixtureLightingDropdown.IsExpanded, Is.False);
        guest.Display(RoundTrip(edited), "guest");
        Assert.That(view.editFixtureLightingDropdown.captionText.text, Is.EqualTo(FixtureLightingOptions.Label("Sunset")));
        Assert.That(view.editFixtureLightingDropdown.IsExpanded, Is.False);
        Assert.That(view.editWeatherDropdown.captionText.text, Is.EqualTo(weather));
        Assert.That(view.editBallColorDropdown.captionText.text, Is.EqualTo(expectedBall));
        Assert.That(view.editPlayerAssistanceDropdown.captionText.text, Is.EqualTo("Experienced"));
        guest.Display(RoundTrip(closed), "guest");
        Assert.That(view.pausePanel.activeInHierarchy, Is.True);
        Assert.That(view.editSettingsPanel.activeSelf, Is.False);
    }

    private static void AssertPermissions(PauseMenuManager menu, bool home)
    {
        Assert.That(menu.editFixtureLightingDropdown.interactable, Is.EqualTo(home));
        Assert.That(menu.editBallColorDropdown.interactable, Is.EqualTo(home));
        Assert.That(menu.editHomeGKKitDropdown.interactable, Is.EqualTo(home));
        Assert.That(menu.editAwayGKKitDropdown.interactable, Is.EqualTo(!home));
        Assert.That(menu.editPlayerAssistanceDropdown.interactable, Is.EqualTo(home));
        Assert.That(menu.editWeatherDropdown.interactable, Is.EqualTo(home));
        Assert.That(menu.editSettingsPanel.GetComponentInChildren<GameplayAudioSettingsView>().rows
            .All(row => row.slider.IsInteractable()), Is.True);
    }

    private static OnlineGroundPassState RoundTrip(OnlineGroundPassState state)
    {
        var wire = new OnlineGroundPassWire();
        OnlineGroundPassMessage received = null;
        foreach (var packet in OnlineGroundPassWire.Encode(new OnlineGroundPassMessage
            { kind = "state", matchId = state.matchId, state = state }))
            received = wire.Receive(packet, packet.Length) ?? received;
        Assert.That(received?.state, Is.Not.Null);
        return received.state;
    }
}
