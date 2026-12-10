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
            var checkpoint = Path.Combine(folder, "Working", slot.ToString("N") + ".json");
            var finalDay = new CampaignMatchDay
            {
                Stage = CampaignStage.League, Number = 4, ByeTeams = new[] { 0 },
                Fixtures = new[] { new CampaignFixture
                {
                    Home = new CampaignEntrant { Index = 1 }, Away = new CampaignEntrant { Index = 2 }
                } }
            };
            saved.Calendar.MatchDays = saved.Calendar.MatchDays.Append(finalDay).ToArray();
            saved.PlayerStats[0] = new() { [14] = new CampaignPlayerStatistics { InjuryMatchesRemaining = 1 } };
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
            AssertSchedule(hub, saved, 1);
            var day = saved.Calendar.MatchDays[0];
            var fixture = day.Fixtures.Single(match => match.HomeTeam == 0 || match.AwayTeam == 0);

            var play = (Button)view.FindProperty("menuButtons").GetArrayElementAtIndex((int)CampaignHubMenu.Page.Play).objectReferenceValue;
            play.onClick.Invoke();
            yield return CampaignMatchResumeSceneFixture.CompletePrematch(hub, fixture.HomeTeam == 0, capture: false);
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
            string scorerName = scorer.playerName;
            game.gameLog.LogEvent(scorer, MatchManager.ActionType.GoalScored);
            EndGamePanelManager.ShowMatchEndedPanel();
            Assert.That(fixture.Played, Is.True);
            Assert.That(day.Fixtures.All(item => item.Played), Is.True);
            Assert.That(saved.PlayerStats[0][8].Goals, Is.EqualTo(1));
            Assert.That(saved.PlayerStats[0][8].Appearances, Is.EqualTo(1));
            AssertCheckpoint(0);

            var end = UnityEngine.Object.FindAnyObjectByType<EndGamePanelManager>(FindObjectsInactive.Include);
            var exit = (Button)new SerializedObject(end).FindProperty("mainMenuButton").objectReferenceValue;
            exit.onClick.Invoke();
            yield return WaitFor(() => SceneManager.GetActiveScene().name == CampaignSession.HubSceneName);
            yield return null;
            Assert.That(CampaignRoomMatch.IsActive, Is.False);
            var snapshot = JsonConvert.DeserializeObject<CampaignSave>(File.ReadAllText(checkpoint));
            Assert.That(snapshot.Calendar.MatchDays[0].Fixtures.All(item => item.Played), Is.True);
            var workingFixture = snapshot.Calendar.MatchDays[0].Fixtures
                .Single(item => item.HomeTeam == 0 || item.AwayTeam == 0);
            Assert.That(humanHome ? workingFixture.HomeBench : workingFixture.AwayBench,
                Is.EquivalentTo(new[] { 12, 13, 15, 16, 17, 18 }));
            Assert.That(store.Load(slot).CurrentMatchDay, Is.EqualTo(-1));
            hub = UnityEngine.Object.FindAnyObjectByType<CampaignHubMenu>();
            typeof(CampaignHubMenu).GetField("store", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hub, store);
            AssertSchedule(hub, saved, 1);
            view = new SerializedObject(hub);
            var schedule = (CampaignTableView)view.FindProperty("tableView").objectReferenceValue;
            var squad = (GameObject)view.FindProperty("lineupPanel").objectReferenceValue;
            string[] fixtureCells = { saved.Calendar.Teams[fixture.HomeTeam.Value], fixture.HomeGoals.Value.ToString(),
                "-", fixture.AwayGoals.Value.ToString(), saved.Calendar.Teams[fixture.AwayTeam.Value] };
            var reportRow = schedule.GetComponentsInChildren<CampaignFixtureReportRow>()
                .Single(row => row.GetComponentsInChildren<TMP_Text>().Take(fixtureCells.Length)
                    .Select(text => text.text).SequenceEqual(fixtureCells));
            Assert.That(schedule.transform.Find("Fixture Report").gameObject.activeSelf, Is.False);
            reportRow.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
            var report = schedule.transform.Find("Fixture Report");
            Assert.That(report.gameObject.activeSelf, Is.True);
            Assert.That(report.GetComponentsInChildren<TMP_Text>().Any(text => text.text.Contains(scorerName)), Is.True);
            Assert.That(report.GetComponentsInChildren<TMP_Text>().Count(text => text.text.Contains("Starting XI")), Is.EqualTo(2));
            TMP_Text ReportLabel(string name) => report.GetComponentsInChildren<TMP_Text>().Single(label => label.name == name);
            Assert.That(ReportLabel("Report heading").text, Is.EqualTo("Fixture report"));
            Assert.That(ReportLabel("Final score").text, Is.EqualTo($"{fixture.HomeGoals} – {fixture.AwayGoals}"));
            Assert.That(ReportLabel("Home goals").alignment, Is.EqualTo(TextAlignmentOptions.TopRight));
            Assert.That(ReportLabel("Away goals").alignment, Is.EqualTo(TextAlignmentOptions.TopLeft));
            float incidentRow = ReportLabel("Home incidents").rectTransform.anchoredPosition.y;
            Assert.That(ReportLabel("Away incidents").rectTransform.anchoredPosition.y, Is.EqualTo(incidentRow));
            Assert.That(-incidentRow, Is.GreaterThan(Mathf.Max(ReportLabel("Home goals").preferredHeight,
                ReportLabel("Away goals").preferredHeight) + 10f));
            Assert.That(ReportLabel("Home bench").rectTransform.anchoredPosition.y,
                Is.EqualTo(ReportLabel("Away bench").rectTransform.anchoredPosition.y));
            store.Save(slot, saved);
            var manualFixture = store.Load(slot).Calendar.MatchDays[0].Fixtures
                .Single(item => item.HomeTeam == 0 || item.AwayTeam == 0);
            Assert.That(manualFixture.HomeBench, Is.EqualTo(workingFixture.HomeBench));
            Assert.That(manualFixture.AwayBench, Is.EqualTo(workingFixture.AwayBench));
            Assert.That(manualFixture.Events.Select(entry => entry.Jersey), Is.EqualTo(workingFixture.Events.Select(entry => entry.Jersey)));
            report.GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Assert.That(report.gameObject.activeSelf, Is.False);

            var shootoutFixture = new CampaignFixture
            {
                HomeTeam = 0, AwayTeam = 1, HomeGoals = 1, AwayGoals = 1,
                HomePenalties = 2, AwayPenalties = 1,
                ShootoutKicks = new()
                {
                    new CampaignPenaltyKick { Home = true, Jersey = 1, Scored = true },
                    new CampaignPenaltyKick { Jersey = 3 },
                    new CampaignPenaltyKick { Home = true, Jersey = 2, Scored = true },
                    new CampaignPenaltyKick { Jersey = 3, Scored = true }
                },
                Events = new()
                {
                    new CampaignMatchEvent { Team = 0, Jersey = 1, AssistJersey = 2, Minute = 28 },
                    new CampaignMatchEvent { Team = 1, Jersey = 2, Kind = CampaignMatchEventKind.YellowCard, Minute = 40 }
                }
            };
            var names = new System.Collections.Generic.Dictionary<int, string>
            {
                [1] = "A scorer with a particularly long player name",
                [2] = "An assister with a long surname",
                [3] = "Taker"
            };
            var shootoutReport = CampaignFixtureReport.Build(shootoutFixture, "Home", "Away", names, names);
            typeof(CampaignTableView).GetMethod("OpenReport", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(schedule, new object[] { shootoutReport });
            var wrapped = ReportLabel("Home goals");
            wrapped.ForceMeshUpdate();
            Assert.That(wrapped.textInfo.lineCount, Is.GreaterThan(1));
            var homeKicks = ReportLabel("Home shootout kicks");
            homeKicks.ForceMeshUpdate();
            Assert.That(homeKicks.textInfo.characterInfo.Take(homeKicks.textInfo.characterCount)
                .Any(character => character.elementType == TMP_TextElementType.Sprite), Is.True);
            var awayKicks = ReportLabel("Away shootout kicks");
            awayKicks.ForceMeshUpdate();
            var characters = awayKicks.textInfo.characterInfo.Take(awayKicks.textInfo.characterCount).ToArray();
            Assert.That(characters.Single(character => character.character == '×').pointSize, Is.GreaterThan(awayKicks.fontSize));
            var takerOrigins = characters.Where(character => character.character == 'T').Select(character => character.origin).ToArray();
            Assert.That(takerOrigins, Has.Length.EqualTo(2));
            Assert.That(takerOrigins[0], Is.EqualTo(takerOrigins[1]).Within(.1f));
            Assert.That(ReportLabel("Away incidents").rectTransform.anchoredPosition.y,
                Is.LessThan(ReportLabel("Home shootout kicks").rectTransform.anchoredPosition.y));
            report.GetComponentsInChildren<Button>().Single().onClick.Invoke();

            hub.ShowPage((int)CampaignHubMenu.Page.Rosters);
            Assert.That(squad.GetComponentsInChildren<TMP_Text>().Any(text => text.text == "Suspension"), Is.True);
            Assert.That(squad.GetComponentsInChildren<TMP_Text>().Any(text => text.text == "Consecutive"), Is.True);
            var columns = view.FindProperty("rosterStatistics");
            Assert.That(((TMP_Text)columns.GetArrayElementAtIndex(0).objectReferenceValue).text, Does.Contain("1"));
            hub.ShowPage((int)CampaignHubMenu.Page.Lineup);
            Assert.That(squad.GetComponentsInChildren<CampaignFormationSlot>(), Is.Not.Empty);
            Assert.That(squad.GetComponentsInChildren<TMP_Text>().Any(text => text.text == "Consecutive"), Is.False);
            hub.ShowPage((int)CampaignHubMenu.Page.Schedule);
            hub.AdvanceMatchDay();
            AssertSchedule(hub, saved, 1);
            hub.SimulateNextMatch();
            AssertSchedule(hub, saved, 2);
            AssertCheckpoint(1);
            Assert.That(store.Load(slot).CurrentMatchDay, Is.Zero);
            hub.ShowPage((int)CampaignHubMenu.Page.TeamStats);
            hub.ShowPage((int)CampaignHubMenu.Page.Schedule);
            AssertSchedule(hub, saved, 2);
            hub.AdvanceMatchDay();
            AssertSchedule(hub, saved, 2);
            hub.SimulateNextMatch();
            AssertCheckpoint(2);
            AssertSchedule(hub, saved, 3);
            hub.AdvanceMatchDay();
            AssertCheckpoint(3);
            AssertSchedule(hub, saved, 4);

            void AssertCheckpoint(int index)
            {
                var copy = JsonConvert.DeserializeObject<CampaignSave>(File.ReadAllText(checkpoint));
                Assert.That(copy.CurrentMatchDay, Is.EqualTo(index), "The checkpoint must be written before the action returns.");
                Assert.That(copy.Calendar.MatchDays[index].Fixtures.All(item => item.Played), Is.True);
                Assert.That(Newtonsoft.Json.Linq.JToken.DeepEquals(
                    Newtonsoft.Json.Linq.JToken.FromObject(saved.Calendar.MatchDays[index]),
                    Newtonsoft.Json.Linq.JToken.FromObject(copy.Calendar.MatchDays[index])), Is.True);
            }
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

    public static IEnumerator GroupScheduleAndCupBracketShareTheAuthoredHub()
    {
        var setup = new CampaignSetup
        {
            Format = CampaignFormat.WorldCup,
            InternationalTeam = "Greece",
            TeamName = "Greece",
            TeamCount = 16
        };
        var session = typeof(CampaignSession).GetProperty(nameof(CampaignSession.Current));
        var previousSession = CampaignSession.Current;
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var store = new CampaignSaveStore(folder);
        try
        {
            var slot = store.Create(setup, null, out var saved);
            typeof(CampaignSession).GetMethod("Open", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { slot, saved });
            yield return WaitFor(() => SceneManager.GetActiveScene().name == CampaignSession.HubSceneName);
            yield return null;
            var hub = UnityEngine.Object.FindAnyObjectByType<CampaignHubMenu>();
            typeof(CampaignHubMenu).GetField("store", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hub, store);
            var view = new SerializedObject(hub);
            hub.ShowPage((int)CampaignHubMenu.Page.Schedule);
            var table = (CampaignTableView)view.FindProperty("tableView").objectReferenceValue;
            var groupLabels = table.GetComponentsInChildren<TMP_Text>()
                .OrderByDescending(text => text.transform.position.y).Select(text => text.text)
                .TakeWhile(label => label != "Group Stage · MD2")
                .Where(label => label.StartsWith("Group ") && label.Length == 7);
            Assert.That(groupLabels, Is.EqualTo(new[] { "Group A", "Group B", "Group C", "Group D" }));

            hub.ShowPage((int)CampaignHubMenu.Page.Standings);
            var competition = (TMP_Dropdown)view.FindProperty("competition").objectReferenceValue;
            competition.value = 1;
            var bracket = (CampaignBracketView)view.FindProperty("bracket").objectReferenceValue;
            var cards = bracket.GetComponentsInChildren<RectTransform>()
                .Where(rect => rect.name == "Tie Template(Clone)").OrderBy(rect => rect.anchoredPosition.x).ToArray();
            Assert.That(cards, Has.Length.EqualTo(8));
            var final = cards[3].anchoredPosition;
            var leftSemi = cards[2].anchoredPosition;
            var rightSemi = cards[5].anchoredPosition;
            Assert.That(leftSemi.y, Is.EqualTo(final.y).Within(.01f));
            Assert.That(rightSemi.y, Is.EqualTo(final.y).Within(.01f));
            Assert.That(final.x - leftSemi.x, Is.EqualTo(rightSemi.x - final.x).Within(.01f));
            Assert.That(cards.Take(2).Select(card => card.anchoredPosition.y).OrderBy(y => y),
                Is.EqualTo(cards.Skip(6).Select(card => card.anchoredPosition.y).OrderBy(y => y)));
        }
        finally
        {
            session.SetValue(null, previousSession);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    private static void AssertSchedule(CampaignHubMenu hub, CampaignSave save, int day)
    {
        float offset = 42f * save.Calendar.MatchDays.Take(day - 1).Sum(previous =>
            1 + previous.Fixtures.Length + previous.ByeTeams.Length);
        var view = new SerializedObject(hub);
        Assert.That(((TMP_Text)view.FindProperty("pageTitle").objectReferenceValue).text, Is.EqualTo("Schedule"));
        var table = (CampaignTableView)view.FindProperty("tableView").objectReferenceValue;
        var scroll = table.GetComponent<ScrollRect>();
        Assert.That(scroll.content.anchoredPosition.y, Is.EqualTo(offset).Within(.1f));
        var header = table.GetComponentsInChildren<TMP_Text>()
            .FirstOrDefault(text => text.text == $"Match Day {day}");
        Assert.That(header, Is.Not.Null);
    }

    private static IEnumerator WaitFor(Func<bool> ready)
    {
        float deadline = Time.realtimeSinceStartup + 25f;
        while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(ready(), Is.True, "Timed out waiting for the campaign scene.");
    }
}
