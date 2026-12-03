using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class CampaignSeasonRestartSceneFixture
{
    public static IEnumerator FinishedCampaignOffersRestartWhenItUsesDrafts(string formatName)
    {
        var format = Enum.Parse<CampaignFormat>(formatName);
        bool usesDraft = format != CampaignFormat.WorldCup;
        var setup = new CampaignSetup
        {
            Format = format,
            TeamCount = format switch
            {
                CampaignFormat.League or CampaignFormat.Season => 4,
                CampaignFormat.WorldCup => 16,
                _ => 8
            },
            TeamName = usesDraft ? "Restart FC" : "Greece",
            InternationalTeam = usesDraft ? null : "Greece",
            LeagueSchedule = CampaignLeagueSchedule.DoubleRoundRobin,
            KnockoutSchedule = CampaignKnockoutSchedule.Knockout
        };
        if (format == CampaignFormat.Season)
            typeof(CampaignSetup).GetProperty(nameof(CampaignSetup.CupDraw))
                .SetValue(setup, SeasonCupQualification.ForTeams(setup.TeamCount).Draw(new System.Random(5)));
        CampaignDraft draft = null;
        if (usesDraft)
        {
            draft = CampaignDraft.FromCatalog(setup, new System.Random(15));
            FillDraft(draft, reverse: false);
            Assert.That(draft.Confirm(), Is.True);
        }

        var session = typeof(CampaignSession).GetProperty(nameof(CampaignSession.Current));
        var previousSession = CampaignSession.Current;
        var randomState = UnityEngine.Random.state;
        string originalScene = SceneManager.GetActiveScene().path;
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var store = new CampaignSaveStore(folder);

        try
        {
            Guid originalSlot = store.Create(setup, draft, out var completed);
            completed.DefaultLineup = new CampaignHubData(completed).EditDefaultLineup();
            (completed.DefaultLineup[1], completed.DefaultLineup[2]) =
                (completed.DefaultLineup[2], completed.DefaultLineup[1]);
            var progress = new CampaignMatchDayProgress(completed, new System.Random(23).Next);
            while (progress.Advance())
                while (progress.SimulatePlayer()) { }

            int finalDay = completed.CurrentMatchDay;
            var finalFixture = completed.Calendar.MatchDays[finalDay].Fixtures[0];
            int? finalHomeGoals = finalFixture.HomeGoals;
            finalFixture.HomeGoals = null;
            OpenHub(originalSlot, completed);
            yield return AtScene(CampaignSession.HubSceneName);
            var hub = Hub(store);
            Assert.That(Serialized<Button>(hub, "nextMatchDay").interactable, Is.False);
            Assert.That(Serialized<TMP_Text>(hub, "nextMatchDayLabel").text, Is.EqualTo("Go to Next Match Day"));
            finalFixture.HomeGoals = finalHomeGoals;
            hub.ShowPage((int)CampaignHubMenu.Page.Schedule);
            store.Save(originalSlot, completed);
            string originalPath = Directory.GetFiles(folder, "*.json").Single();
            string originalJson = File.ReadAllText(originalPath);

            var next = Serialized<Button>(hub, "nextMatchDay");
            if (!usesDraft)
            {
                Assert.That(next.interactable, Is.False);
                Assert.That(Serialized<TMP_Text>(hub, "nextMatchDayLabel").text, Is.EqualTo("Go to Next Match Day"));
                next.onClick.Invoke();
                Assert.That(Serialized<MenuConfirmation>(hub, "resumeMatchConfirmation").IsOpen, Is.False);
                Assert.That(Directory.GetFiles(folder, "*.json"), Has.Length.EqualTo(1));
                yield break;
            }

            Assert.That(next.interactable, Is.True);
            Assert.That(Serialized<TMP_Text>(hub, "nextMatchDayLabel").text, Is.EqualTo("Restart Season"));
            next.onClick.Invoke();
            var prompt = Serialized<MenuConfirmation>(hub, "resumeMatchConfirmation");
            Assert.That(prompt.IsOpen, Is.True);
            AssertLabelFits(Serialized<TMP_Text>(hub, "confirmationTitle"), "Start a new Season with new draft?");
            AssertLabelFits(Serialized<TMP_Text>(hub, "confirmationPrimaryLabel"), "SAME DRAFT");
            AssertLabelFits(Serialized<TMP_Text>(hub, "confirmationAlternativeLabel"), "NEW DRAFT");
            Click(prompt, "backButton");
            Assert.That(prompt.IsOpen, Is.False);
            Assert.That(CampaignSession.Current.Value.Slot, Is.EqualTo(originalSlot));
            Assert.That(Directory.GetFiles(folder, "*.json"), Has.Length.EqualTo(1));

            next.onClick.Invoke();
            Click(prompt, "confirmButton");
            yield return null;
            yield return AtScene(CampaignSession.HubSceneName);
            hub = Hub(store);
            var sameDraftSlot = CampaignSession.Current.Value.Slot;
            Assert.That(sameDraftSlot, Is.Not.EqualTo(originalSlot));
            var sameDraft = store.Load(sameDraftSlot);
            AssertFreshSeason(sameDraft, setup);
            Assert.That(JToken.DeepEquals(JArray.FromObject(sameDraft.Rosters), JArray.FromObject(completed.Rosters)), Is.True);
            Assert.That(sameDraft.DefaultLineup, Is.EqualTo(completed.DefaultLineup));
            Assert.That(Serialized<TMP_Text>(hub, "nextMatchDayLabel").text, Is.EqualTo("Go to Next Match Day"));
            Assert.That(Serialized<Button>(hub, "nextMatchDay").interactable, Is.True);

            OpenHub(originalSlot, completed);
            yield return null;
            yield return AtScene(CampaignSession.HubSceneName);
            OpenNewDraft(Hub(store));
            yield return AtScene(CampaignDraftMenu.SceneName);
            var draftMenu = UnityEngine.Object.FindAnyObjectByType<CampaignDraftMenu>();
            Assert.That(Private<CampaignSetup>(draftMenu, "setup"), Is.SameAs(setup));
            Assert.That(Private<CampaignDraft>(draftMenu, "draft").IsComplete, Is.False);
            Assert.That(Directory.GetFiles(folder, "*.json"), Has.Length.EqualTo(2));
            draftMenu.Back();
            Click(Serialized<MenuConfirmation>(draftMenu, "discardPrompt"), "confirmButton");
            yield return AtScene(CampaignSession.HubSceneName);
            Assert.That(CampaignSession.Current.Value.Slot, Is.EqualTo(originalSlot));

            OpenNewDraft(Hub(store));
            yield return AtScene(CampaignDraftMenu.SceneName);
            draftMenu = UnityEngine.Object.FindAnyObjectByType<CampaignDraftMenu>();
            var newDraft = Private<CampaignDraft>(draftMenu, "draft");
            FillDraft(newDraft, reverse: true);
            typeof(CampaignDraftMenu).GetMethod("Refresh", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(draftMenu, null);
            SetStore(draftMenu, "saveStore", store);
            Serialized<Button>(draftMenu, "confirm").onClick.Invoke();
            yield return AtScene(CampaignSession.HubSceneName);
            Hub(store);
            Guid newDraftSlot = CampaignSession.Current.Value.Slot;
            Assert.That(newDraftSlot, Is.Not.EqualTo(originalSlot).And.Not.EqualTo(sameDraftSlot));
            var redrafted = store.Load(newDraftSlot);
            AssertFreshSeason(redrafted, setup);
            Assert.That(JToken.DeepEquals(JArray.FromObject(redrafted.Rosters), JArray.FromObject(completed.Rosters)), Is.False);
            Assert.That(redrafted.DefaultLineup, Is.Null);
            Assert.That(Directory.GetFiles(folder, "*.json"), Has.Length.EqualTo(3));
            Assert.That(File.ReadAllText(originalPath), Is.EqualTo(originalJson));
        }
        finally
        {
            session.SetValue(null, previousSession);
            UnityEngine.Random.state = randomState;
            if (!string.IsNullOrEmpty(originalScene) && SceneManager.GetActiveScene().path != originalScene)
                SceneManager.LoadScene(originalScene);
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    private static void FillDraft(CampaignDraft draft, bool reverse)
    {
        while (!draft.IsComplete)
        {
            var card = reverse ? draft.Available.Last() : draft.Available.First();
            int team = draft.CurrentTeamIndex;
            Assert.That(team == 0 ? draft.TryHumanPick(card) : draft.TryCpuPick(team, card), Is.True);
        }
    }

    private static void AssertFreshSeason(CampaignSave season, CampaignSetup setup)
    {
        Assert.That(JToken.DeepEquals(JObject.FromObject(season.Setup), JObject.FromObject(setup)), Is.True);
        Assert.That(season.CurrentMatchDay, Is.EqualTo(-1));
        Assert.That(season.PlayerStats, Is.Empty);
        Assert.That(season.Calendar.MatchDays.SelectMany(day => day.Fixtures).All(fixture => !fixture.Played), Is.True);
    }

    private static void OpenHub(Guid slot, CampaignSave save) =>
        typeof(CampaignSession).GetMethod("Open", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { slot, save });

    private static CampaignHubMenu Hub(CampaignSaveStore store)
    {
        var hub = UnityEngine.Object.FindAnyObjectByType<CampaignHubMenu>();
        SetStore(hub, "store", store);
        return hub;
    }

    private static void OpenNewDraft(CampaignHubMenu hub)
    {
        Serialized<Button>(hub, "nextMatchDay").onClick.Invoke();
        Click(Serialized<MenuConfirmation>(hub, "resumeMatchConfirmation"), "alternativeButton");
    }

    private static void AssertLabelFits(TMP_Text label, string expected)
    {
        Assert.That(label.text, Is.EqualTo(expected));
        Canvas.ForceUpdateCanvases();
        label.ForceMeshUpdate();
        Assert.That(label.textInfo.lineCount, Is.EqualTo(1), expected);
        Assert.That(label.renderedWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width + 1f), expected);
    }

    private static void Click(MenuConfirmation prompt, string name) =>
        Serialized<Button>(prompt, name).onClick.Invoke();

    private static T Serialized<T>(UnityEngine.Object target, string name) where T : UnityEngine.Object =>
        (T)new SerializedObject(target).FindProperty(name).objectReferenceValue;

    private static T Private<T>(object target, string name) =>
        (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

    private static void SetStore(object target, string name, CampaignSaveStore store) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, store);

    private static IEnumerator AtScene(string name)
    {
        float deadline = Time.realtimeSinceStartup + 15f;
        while (SceneManager.GetActiveScene().name != name && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(name));
        yield return null;
    }
}
