using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static partial class CampaignMatchResumeSceneFixture
{
    public static IEnumerator MatchCheckpointSurvivesResumeRestartAndSimulation() => Run(verifyPrematch: false);

    public static IEnumerator EditSquadAndTossBeforeRoomThenResumeAndStartOver() => Run(verifyPrematch: true);

    private static IEnumerator Run(bool verifyPrematch, bool verifyDraftJerseys = false, bool verifyFixtureTieBreaker = false, bool verifyPrematchAvailability = false, bool verifyBenchOrder = false, bool verifyLoading = false)
    {
        var setup = verifyDraftJerseys ? new CampaignSetup
        {
            Format = CampaignFormat.Season, TeamCount = 4, TeamName = "Test Athletic",
            LeagueSchedule = CampaignLeagueSchedule.DoubleRoundRobin,
            KnockoutSchedule = CampaignKnockoutSchedule.Knockout,
            HomeKitId = "Liverpool", AwayKitId = "Everton", ThirdKitId = "Leipzig", GoalkeeperKitId = "gk1",
            StandingsTieBreaker = CampaignStandingsTieBreaker.OverallSeasonFirst,
            MatchTieBreaker = CampaignMatchTieBreaker.Penalties
        } : new CampaignSetup
        {
            Format = CampaignFormat.WorldCup, TeamCount = 16, InternationalTeam = "Greece", TeamName = "Greece"
        };
        var session = typeof(CampaignSession).GetProperty(nameof(CampaignSession.Current));
        var previousSession = CampaignSession.Current;
        var randomState = UnityEngine.Random.state;
        var originalScene = SceneManager.GetActiveScene().path;
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var store = new CampaignSaveStore(folder);
        var roomCopies = new HashSet<string>();
        ApplicationManager.EnsureInstanceExists();
        var app = ApplicationManager.Instance;
        string previousName = app.LastSavedFileName;
        bool explicitSave = app.HasExplicitSaveContext;
        string previousMode = app.SelectedRoomGameMode;
        bool previousFormation = app.UseRegularFormationOnNextRoomLoad;
        bool previousIntro = app.ConsumeDraftRoomIntro();

        try
        {
            UnityEngine.Random.InitState(29);
            Guid slot = store.Create(setup, verifyDraftJerseys ? CreateSeasonDraft(setup) : null, out var saved);
            if (verifyDraftJerseys)
            {
                saved.DefaultLineup = Enumerable.Range(1, CampaignDraft.SquadSize).ToArray();
                (saved.DefaultLineup[4], saved.DefaultLineup[7]) = (saved.DefaultLineup[7], saved.DefaultLineup[4]);
            }
            OpenHub(slot, saved);
            yield return AtScene(CampaignSession.HubSceneName);
            var hub = Hub(store);
            hub.AdvanceMatchDay();
            hub.SaveCampaign();

            var day = saved.Calendar.MatchDays[saved.CurrentMatchDay];
            var fixture = day.Fixtures.Single(match => match.HomeTeam == 0 || match.AwayTeam == 0);
            bool humanHome = fixture.HomeTeam == CampaignDraft.HumanTeamIndex;
            int editedStarter = 0;
            if (verifyPrematch)
            {
                saved.PlayerStats[CampaignDraft.HumanTeamIndex] = new Dictionary<int, CampaignPlayerStatistics>
                {
                    [3] = new CampaignPlayerStatistics { SuspensionMatchesRemaining = 1 }
                };
                if (verifyPrematchAvailability)
                {
                    saved.PlayerStats[0][4] = new CampaignPlayerStatistics { Consecutive = 3 };
                    saved.PlayerStats[0][18] = new CampaignPlayerStatistics { Consecutive = 4 };
                    if (verifyBenchOrder)
                    {
                        saved.DefaultLineup = Enumerable.Range(1, CampaignDraft.SquadSize).ToArray();
                        (saved.DefaultLineup[1], saved.DefaultLineup[17]) = (saved.DefaultLineup[17], saved.DefaultLineup[1]);
                    }
                }
                if (verifyPrematchAvailability)
                {
                    hub.ShowPage((int)CampaignHubMenu.Page.Lineup);
                    AssertFormationAvailability(hub, verifyBenchOrder);
                    yield return Capture("campaign-formation-availability");
                    hub.ShowPage((int)CampaignHubMenu.Page.Play);
                }
                fixture.Weather = CampaignWeather.Snow;
                fixture.Kickoff = FixtureLighting.Sunset;
                hub.PlayNextMatch();
                var panel = Field<CampaignPrematchPanel>(hub, "prematch");
                Assert.That(panel.gameObject.activeSelf, Is.True);
                Field<Button>(panel, "cancel").onClick.Invoke();
                Assert.That(panel.gameObject.activeSelf, Is.False);
                Assert.That(CampaignRoomMatch.IsActive, Is.False);
                Assert.That(fixture.MatchAttempt, Is.EqualTo(Guid.Empty));
            }
            hub.PlayNextMatch();
            if (verifyPrematch)
            {
                editedStarter = EditHumanLineup(hub, humanHome, fixture);
                if (verifyPrematchAvailability) AssertPrematchAvailability(hub, humanHome, verifyBenchOrder);
                yield return Capture("campaign-prematch");
            }
            if (verifyDraftJerseys) SelectDraftJerseyStarters(hub, humanHome);
            yield return CompletePrematch(hub, humanHome, verifyPrematch);
            if (verifyLoading) AssertLoadingCard();
            RememberRoomCopy();
            yield return AtScene("Room");
            Assert.That(RoomMatchIntro.Instance?.IsHoldingMatch, Is.True);
            if (verifyLoading)
            {
                yield return WaitFor(() => !RoomLoadingScreen.IsVisible, "The loading card did not hand off to the intro.");
                Assert.That(Field<GameObject>(RoomMatchIntro.Instance, "introUI").activeInHierarchy, Is.True);
            }
            if (verifyDraftJerseys)
            {
                yield return WaitFor(() => MatchManager.Instance?.playerTokenManager?.allTokens.Count == 22,
                    "The fixture did not spawn both selected starting elevens.");
                AssertDraftJerseyLineup(saved, humanHome);
            }
            RoomMatchIntro.Instance.Skip();
            yield return WaitFor(() => MatchManager.Instance?.CanCreateRuntimeSnapshot(out _) == true,
                "The Room did not reach a stable save point.");
            var match = MatchManager.Instance;
            if (verifyPrematchAvailability)
            {
                var spawned = UnityEngine.Object.FindObjectsByType<PlayerToken>(FindObjectsInactive.Include)
                    .Where(token => token.isHomeTeam == humanHome).Select(token => token.jerseyNumber).ToArray();
                Assert.That(spawned, Has.No.Member(3));
                Assert.That(spawned, Has.No.Member(18));
                Assert.That(spawned, Has.Member(4));
                ReturnWithoutSaving();
                yield return AtScene(CampaignSession.HubSceneName);
                yield break;
            }
            if (verifyDraftJerseys)
            {
                yield return match.goalFlowManager.MoveTeamsToHalfTimeResetFormation(humanHome);
                AssertDraftJerseyLineup(saved, humanHome);
                var statsUi = UnityEngine.Object.FindAnyObjectByType<MatchStatsUI>(FindObjectsInactive.Include);
                bool wasExpanded = (bool)typeof(MatchStatsUI)
                    .GetField("isExpanded", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(statsUi);
                if (!wasExpanded) statsUi.TogglePanel();
                var statsPanel = Field<RectTransform>(statsUi, "panel");
                var expanded = (Vector2)typeof(MatchStatsUI)
                    .GetField("onScreenPos", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(statsUi);
                yield return WaitFor(() => Vector2.Distance(statsPanel.anchoredPosition, expanded) < 0.1f, "MatchStats did not open.");
                yield return Capture("campaign-room-lineup-numbers");
                if (!wasExpanded) statsUi.TogglePanel();
            }
            if (verifyPrematch)
            {
                Assert.That((humanHome ? match.gameData.campaignMatch.HomeLineup : match.gameData.campaignMatch.AwayLineup)[1],
                    Is.EqualTo(editedStarter));
                Assert.That(match.gameData.gameSettings.weatherConditions, Is.EqualTo("Snow"));
                Assert.That(match.gameData.gameSettings.fixtureLighting, Is.EqualTo("Sunset"));
                Assert.That(match.gameData.gameSettings.ballColor, Is.EqualTo("Orange"));
                Assert.That(match.gameData.openingSetup.homeHasFirstHalfKickoff, Is.EqualTo(humanHome));
                AssertLockedPauseSettings();
            }
            if (verifyFixtureTieBreaker) AssertFixtureTieBreakerLocked();
            var token = verifyDraftJerseys ? match.playerTokenManager.GetPlayingTokens(humanHome).Single(player => player.jerseyNumber == 14)
                : match.playerTokenManager.allTokens.First(player => player.jerseyNumber == 8);
            match.gameData.gameLog.LogEvent(token, MatchManager.ActionType.GoalScored);
            var pause = UnityEngine.Object.FindAnyObjectByType<PauseMenuManager>(FindObjectsInactive.Include);
            pause.PauseGame();
            Assert.That(Field<Button>(pause, "saveMatchButton").interactable, Is.True);
            Assert.That(Field<Button>(pause, "saveMatchAsButton").interactable, Is.False);
            Field<Button>(pause, "saveMatchButton").onClick.Invoke();
            var saving = Field<SaveGameDialog>(pause, "saveGameDialog");
            yield return WaitFor(() => saving.IsOpen && !saving.IsSaving, "The campaign match was not saved.");
            Assert.That(Field<TMP_Text>(saving, "titleText").text, Is.EqualTo("Game Saved"));
            Field<Button>(saving, "okButton").onClick.Invoke();
            Assert.That(pause.pausePanel.activeInHierarchy, Is.True, "Saving leaves the match paused.");
            string path = Directory.GetFiles(Path.Combine(folder, "Matches"), "*.json", SearchOption.AllDirectories).Single();
            string firstCheckpoint = File.ReadAllText(path);

            match.gameData.gameLog.LogEvent(token, MatchManager.ActionType.GoalScored);
            const int goals = 2;
            Assert.That(match.gameData.stats.homeTeamStats.totalGoals + match.gameData.stats.awayTeamStats.totalGoals,
                Is.EqualTo(goals));
            pause.PauseGame();
            pause.BackToMainMenuInGame();
            Click(Field<MenuConfirmation>(pause, "leaveMatchConfirmation"), "confirmButton");
            yield return AtScene(CampaignSession.HubSceneName);

            string checkpointJson = File.ReadAllText(path);
            Assert.That(checkpointJson, Is.Not.EqualTo(firstCheckpoint));
            var checkpoint = JsonConvert.DeserializeObject<MatchManager.GameData>(checkpointJson);
            Assert.That(checkpoint.campaignMatch.CampaignId, Is.EqualTo(slot));
            Assert.That(checkpoint.campaignMatch.MatchDay, Is.EqualTo(saved.CurrentMatchDay));
            Assert.That(checkpoint.runtimeSnapshot, Is.Not.Null);
            Assert.That(fixture.Played, Is.False);

            hub = Hub(store);
            hub.ShowPage((int)CampaignHubMenu.Page.Play);
            AssertLabel(hub, "Load match in progress");
            AssertFits(Field<TMP_Text>(hub, "playMatchLabel"));
            hub.PlayNextMatch();
            var resume = Field<MenuConfirmation>(hub, "resumeMatchConfirmation");
            Assert.That(resume.IsOpen, Is.True);
            AssertPrompt(resume, "Load Match or start it over?");
            yield return Capture("load-match");
            Click(resume, "backButton");
            Assert.That(CampaignRoomMatch.IsActive, Is.False);
            Assert.That(resume.IsOpen, Is.False);

            hub.PlayNextMatch();
            Click(resume, "confirmButton");
            if (verifyLoading) Assert.That(RoomLoadingScreen.IsVisible, Is.True);
            RememberRoomCopy();
            yield return AtScene("Room");
            if (verifyLoading)
                yield return WaitFor(() => !RoomLoadingScreen.IsVisible, "The loading card did not hand off to the restored board.");
            yield return WaitFor(() => MatchManager.Instance?.gameData?.runtimeSnapshot != null
                && MatchManager.Instance.gameData.stats.homeTeamStats.totalGoals
                    + MatchManager.Instance.gameData.stats.awayTeamStats.totalGoals == goals
                && MatchManager.Instance.CanCreateRuntimeSnapshot(out _),
                "The saved Room did not restore its score and stable state.");
            Assert.That(MatchManager.Instance.gameData.playSessionId, Is.Not.EqualTo(checkpoint.playSessionId));
            Assert.That(RoomMatchIntro.Instance?.IsHoldingMatch, Is.False);
            if (verifyPrematch) AssertLockedPauseSettings();
            Assert.That(File.ReadAllText(path), Is.EqualTo(checkpointJson));
            if (verifyDraftJerseys) AssertDraftJerseyLineup(saved, humanHome);
            if (verifyFixtureTieBreaker) AssertFixtureTieBreakerLocked();
            ReturnWithoutSaving();
            yield return AtScene(CampaignSession.HubSceneName);
            if (verifyDraftJerseys || verifyFixtureTieBreaker || verifyLoading) yield break;

            hub = Hub(store);
            hub.PlayNextMatch();
            Click(Field<MenuConfirmation>(hub, "resumeMatchConfirmation"), "alternativeButton");
            Assert.That(fixture.MatchAttempt, Is.EqualTo(checkpoint.campaignMatch.Attempt));
            yield return CompletePrematch(hub, humanHome, capture: false);
            RememberRoomCopy();
            yield return AtScene("Room");
            Assert.That(RoomMatchIntro.Instance?.IsHoldingMatch, Is.True);
            RoomMatchIntro.Instance.Skip();
            yield return WaitFor(() => MatchManager.Instance?.CanCreateRuntimeSnapshot(out _) == true,
                "The restarted Room did not reach a stable save point.");
            Assert.That(MatchManager.Instance.gameData.runtimeSnapshot, Is.Null);
            Assert.That(MatchManager.Instance.gameData.campaignMatch.Attempt, Is.Not.EqualTo(checkpoint.campaignMatch.Attempt));
            if (verifyPrematch) AssertLockedPauseSettings();
            ReturnWithoutSaving();
            yield return AtScene(CampaignSession.HubSceneName);
            hub = Hub(store);
            hub.ShowPage((int)CampaignHubMenu.Page.Play);
            AssertLabel(hub, "Play Next Match");

            var manualCopy = store.Load(slot);
            OpenHub(slot, manualCopy);
            yield return null;
            yield return AtScene(CampaignSession.HubSceneName);
            hub = Hub(store);
            hub.ShowPage((int)CampaignHubMenu.Page.Play);
            AssertLabel(hub, "Load match in progress");
            hub.SimulateNextMatch();
            var simulate = Field<MenuConfirmation>(hub, "simulateMatchConfirmation");
            Assert.That(simulate.IsOpen, Is.True);
            AssertPrompt(simulate, "Discard saved progress and simulate from start?");
            yield return Capture("simulate-match");
            Click(simulate, "backButton");
            var manualFixture = manualCopy.Calendar.MatchDays[manualCopy.CurrentMatchDay].Fixtures
                .Single(item => item.HomeTeam == 0 || item.AwayTeam == 0);
            Assert.That(manualFixture.Played, Is.False);
            hub.SimulateNextMatch();
            Click(simulate, "confirmButton");
            Assert.That(manualFixture.Played, Is.True);
            AssertLabel(hub, "Play Next Match");
            Assert.That(File.ReadAllText(path), Is.EqualTo(checkpointJson));
            Assert.That(store.Load(slot).Calendar.MatchDays[saved.CurrentMatchDay].Fixtures
                .Single(item => item.HomeTeam == 0 || item.AwayTeam == 0).Played, Is.False);
        }
        finally
        {
            typeof(CampaignRoomMatch).GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            session.SetValue(null, previousSession);
            app.ClearActiveSaveContext();
            if (explicitSave) app.SetActiveSaveFilePath(previousName);
            else app.LastSavedFileName = previousName;
            app.SetSelectedRoomGameMode(previousMode);
            app.ConsumeRegularFormationRoomLaunch();
            if (previousFormation) app.PrepareRoomLaunchWithRegularFormation();
            if (previousIntro) app.PrepareDraftRoomIntro();
            UnityEngine.Random.state = randomState;
            if (!string.IsNullOrEmpty(originalScene) && SceneManager.GetActiveScene().path != originalScene)
                SceneManager.LoadScene(originalScene);
            foreach (string directory in roomCopies)
                if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }

        void RememberRoomCopy()
        {
            string directory = Path.GetDirectoryName(app.GetLastSavedFilePath());
            if (Path.GetFileName(directory) == "PlaySessions") directory = Path.GetDirectoryName(directory);
            Assert.That(Path.GetDirectoryName(directory), Is.EqualTo(Path.Combine(Application.temporaryCachePath, "CampaignMatches")));
            roomCopies.Add(directory);
        }
    }

    private static void OpenHub(Guid slot, CampaignSave save) =>
        typeof(CampaignSession).GetMethod("Open", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { slot, save });

    private static CampaignHubMenu Hub(CampaignSaveStore store)
    {
        var hub = UnityEngine.Object.FindAnyObjectByType<CampaignHubMenu>();
        typeof(CampaignHubMenu).GetField("store", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hub, store);
        return hub;
    }

    private static void ReturnWithoutSaving()
    {
        var pause = UnityEngine.Object.FindAnyObjectByType<PauseMenuManager>(FindObjectsInactive.Include);
        pause.PauseGame();
        pause.BackToMainMenuInGame();
        Click(Field<MenuConfirmation>(pause, "leaveMatchConfirmation"), "alternativeButton");
    }

    private static void AssertLabel(CampaignHubMenu hub, string expected) =>
        Assert.That(Field<TMP_Text>(hub, "playMatchLabel").text, Is.EqualTo(expected));

    private static T Field<T>(UnityEngine.Object target, string name) where T : UnityEngine.Object =>
        (T)new SerializedObject(target).FindProperty(name).objectReferenceValue;

    private static void Click(MenuConfirmation prompt, string name) =>
        Field<Button>(prompt, name).onClick.Invoke();

    private static void AssertPrompt(MenuConfirmation prompt, string copy)
    {
        var label = prompt.GetComponentsInChildren<TMP_Text>().SingleOrDefault(text => text.text == copy);
        Assert.That(label, Is.Not.Null);
        AssertFits(label);
    }

    private static void AssertFits(TMP_Text label)
    {
        Canvas.ForceUpdateCanvases();
        label.ForceMeshUpdate();
        Assert.That(label.textInfo.lineCount, Is.EqualTo(1), label.text);
        Assert.That(label.renderedWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width + 1f), label.text);
    }

    private static IEnumerator Capture(string name)
    {
        string directory = SessionState.GetString("CounterAttack.FrameworkResultDirectory", "");
        Assert.That(directory, Is.Not.Empty);
        string path = Path.GetFullPath(Path.Combine(directory, name + ".png"));
        yield return null;
        ScreenCapture.CaptureScreenshot(path);
        yield return WaitFor(() => File.Exists(path) && new FileInfo(path).Length > 0, $"Expected screenshot {name}.");
    }

    private static IEnumerator AtScene(string scene)
    {
        yield return WaitFor(() => SceneManager.GetActiveScene().name == scene, $"Expected scene {scene}.");
        yield return null;
    }

    private static IEnumerator WaitFor(Func<bool> ready, string message)
    {
        float deadline = Time.realtimeSinceStartup + 20f;
        while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(ready(), Is.True, message);
    }
}
