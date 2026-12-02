using System;
using System.Collections;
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

public static class CampaignMatchDaySceneFixture
{
    public static IEnumerator HumanFixtureReturnsFromRoomWithTheCompletedMatchday()
    {
        var setup = new CampaignSetup
        {
            Format = CampaignFormat.League, TeamCount = 4, TeamName = "Campaign Test FC",
            LeagueSchedule = CampaignLeagueSchedule.SingleRoundRobin, PlayerAssistance = 2,
            HomeKitId = "juvea", AwayKitId = "021", ThirdKitId = "022", GoalkeeperKitId = "gk1"
        };
        var draft = CampaignDraft.FromCatalog(setup, new System.Random(5));
        while (!draft.IsComplete)
        {
            int club = draft.CurrentTeamIndex;
            var card = draft.Available[0];
            Assert.That(club == 0 ? draft.TryHumanPick(card) : draft.TryCpuPick(club, card), Is.True);
        }
        Assert.That(draft.Confirm(), Is.True);

        var session = typeof(CampaignSession).GetProperty(nameof(CampaignSession.Current));
        var previousSession = CampaignSession.Current;
        ApplicationManager.EnsureInstanceExists();
        var app = ApplicationManager.Instance;
        string previousName = app.LastSavedFileName;
        bool explicitSave = app.HasExplicitSaveContext;
        string previousMode = app.SelectedRoomGameMode;
        bool previousFormation = app.UseRegularFormationOnNextRoomLoad;
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        string roomDirectory = null;
        var store = new CampaignSaveStore(folder);

        try
        {
            var slot = store.Create(setup, draft, out var saved);
            typeof(CampaignSession).GetMethod("Open", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { slot, saved });
            yield return WaitFor(() => SceneManager.GetActiveScene().name == CampaignSession.HubSceneName);
            yield return null;
            var hub = UnityEngine.Object.FindAnyObjectByType<CampaignHubMenu>();
            typeof(CampaignHubMenu).GetField("store", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hub, store);
            var view = new SerializedObject(hub);
            var advance = (Button)view.FindProperty("nextMatchDay").objectReferenceValue;
            Assert.That(advance.interactable, Is.True);
            Assert.That(((TMP_Text)view.FindProperty("matchDayStatus").objectReferenceValue).text, Does.Contain("ready to start"));
            advance.onClick.Invoke();
            Assert.That(advance.interactable, Is.False);
            Assert.That(saved.CurrentMatchDay, Is.Zero);
            var day = saved.Calendar.MatchDays[0];
            var fixture = day.Fixtures.Single(match => match.HomeTeam == 0 || match.AwayTeam == 0);

            var play = (Button)view.FindProperty("menuButtons").GetArrayElementAtIndex((int)CampaignHubMenu.Page.Play).objectReferenceValue;
            play.onClick.Invoke();
            Assert.That(CampaignRoomMatch.IsActive, Is.True);
            string roomPath = app.GetLastSavedFilePath();
            Assert.That(roomPath, Does.StartWith(Path.Combine(Application.temporaryCachePath, "CampaignMatches") + Path.DirectorySeparatorChar));
            roomDirectory = Path.GetDirectoryName(roomPath);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "Room"
                && MatchManager.Instance != null && MatchManager.Instance.gameData != null
                && UnityEngine.Object.FindAnyObjectByType<PlayerTokenManager>()?.allTokens.Count >= 22);
            var matchManager = MatchManager.Instance;
            var game = matchManager.gameData;
            Assert.That(game.gameSettings.homeTeamName, Is.EqualTo(saved.Calendar.Teams[fixture.HomeTeam.Value]));
            bool humanHome = fixture.HomeTeam == 0;
            Assert.That(humanHome ? game.gameSettings.homeTeamControl : game.gameSettings.awayTeamControl, Is.EqualTo("Human"));
            var tokens = UnityEngine.Object.FindAnyObjectByType<PlayerTokenManager>().allTokens;
            var scorer = tokens.First(token => token.isHomeTeam == humanHome && token.jerseyNumber == 8);
            game.gameLog.LogEvent(scorer, MatchManager.ActionType.GoalScored);
            EndGamePanelManager.ShowMatchEndedPanel();
            Assert.That(fixture.Played, Is.True);
            Assert.That(day.Fixtures.All(item => item.Played), Is.True);
            Assert.That(saved.PlayerStats[0][8].Goals, Is.EqualTo(1));
            Assert.That(saved.PlayerStats[0][8].Appearances, Is.EqualTo(1));

            var end = UnityEngine.Object.FindAnyObjectByType<EndGamePanelManager>(FindObjectsInactive.Include);
            var exit = (Button)new SerializedObject(end).FindProperty("mainMenuButton").objectReferenceValue;
            exit.onClick.Invoke();
            yield return WaitFor(() => SceneManager.GetActiveScene().name == CampaignSession.HubSceneName);
            yield return null;
            Assert.That(CampaignRoomMatch.IsActive, Is.False);
            var checkpoint = Path.Combine(folder, "Working", slot.ToString("N") + ".json");
            var snapshot = JsonConvert.DeserializeObject<CampaignSave>(File.ReadAllText(checkpoint));
            Assert.That(snapshot.Calendar.MatchDays[0].Fixtures.All(item => item.Played), Is.True);
            Assert.That(store.Load(slot).CurrentMatchDay, Is.EqualTo(-1));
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
            if (roomDirectory != null && Directory.Exists(roomDirectory)) Directory.Delete(roomDirectory, true);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    private static IEnumerator WaitFor(Func<bool> ready)
    {
        float deadline = Time.realtimeSinceStartup + 25f;
        while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(ready(), Is.True, "Timed out waiting for the campaign scene.");
    }
}
