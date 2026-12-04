using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static partial class CampaignMatchResumeSceneFixture
{
    public static IEnumerator LoadBrowserShowsSavedMatchDayAndHubSaveReplacesItsSlot()
    {
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var session = typeof(CampaignSession).GetProperty(nameof(CampaignSession.Current));
        var previousSession = CampaignSession.Current;
        var originalScene = SceneManager.GetActiveScene().path;
        var store = new CampaignSaveStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        try
        {
            var setup = new CampaignSetup
            {
                Format = CampaignFormat.WorldCup, TeamCount = 16, InternationalTeam = "Greece", TeamName = "Greece"
            };
            var slot = store.Create(setup, null, out var saved);
            var otherSlot = store.Create(setup, null, out var otherSave);
            otherSave.CurrentMatchDay = Array.FindIndex(otherSave.Calendar.MatchDays,
                day => day.Stage == CampaignStage.QuarterFinal);
            Assert.That(otherSave.CurrentMatchDay, Is.GreaterThanOrEqualTo(0));
            store.Save(otherSlot, otherSave);
            OpenHub(slot, saved);
            yield return AtScene(CampaignSession.HubSceneName);
            var hub = Hub(store);
            hub.AdvanceMatchDay();
            Assert.That(store.Load(slot).CurrentMatchDay, Is.EqualTo(-1));
            Field<Button>(hub, "saveCampaign").onClick.Invoke();
            Field<Button>(hub, "saveCampaign").onClick.Invoke();
            Assert.That(store.Browse(out _).Select(row => row.Slot), Is.EquivalentTo(new[] { slot, otherSlot }));
            Assert.That(store.Load(slot).CreatedUtc, Is.EqualTo(saved.CreatedUtc));
            Assert.That(store.Load(slot).CurrentMatchDay, Is.Zero);

            CreateLoadRoomManager.OpenCampaignBrowser();
            yield return AtScene("CreateLoadRoom");
            var manager = UnityEngine.Object.FindAnyObjectByType<CreateLoadRoomManager>();
            typeof(CreateLoadRoomManager).GetField("campaignStore", Fields).SetValue(manager, store);
            manager.LoadRoom();
            yield return null;
            var header = Field<Transform>(manager, "headerRow");
            Assert.That(header.Cast<Transform>().Where(column => column.gameObject.activeSelf)
                .Select(column => column.GetComponent<TMP_Text>().text),
                Is.EqualTo(new[] { "Format", "Team Name", "Match Day", "Created at ▼", "Delete" }));

            var rows = Field<Transform>(manager, "rowsContent");
            var row = rows.Find($"SaveRow_{slot:N}");
            Assert.That(row.Find("ScoreColumn").GetComponent<TMP_Text>().text, Is.EqualTo("World Cup"));
            Assert.That(row.Find("TeamsColumn").GetComponent<TMP_Text>().text, Is.EqualTo("Greece"));
            Assert.That(row.Find("ClockColumn").GetComponent<TMP_Text>().text, Is.EqualTo("MD1"));
            Assert.That(rows.Find($"SaveRow_{otherSlot:N}/ClockColumn").GetComponent<TMP_Text>().text, Is.EqualTo("QF"));

            var rowButton = row.GetComponent<Button>();
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            Assert.That(rowButton.targetGraphic.canvasRenderer.GetAlpha(), Is.Zero.Within(.01f));
            ExecuteEvents.Execute(row.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(rowButton.targetGraphic.canvasRenderer.GetAlpha(), Is.GreaterThan(.3f));
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("CreateLoadRoom"));
            if (!string.IsNullOrEmpty(UnityEditor.SessionState.GetString("CounterAttack.FrameworkResultDirectory", "")))
                yield return Capture("campaign-load-hover");
            ExecuteEvents.Execute(row.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(rowButton.targetGraphic.canvasRenderer.GetAlpha(), Is.Zero.Within(.01f));

            ExecuteEvents.Execute(row.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            yield return AtScene(CampaignSession.HubSceneName);
            Assert.That(CampaignSession.Current.Value.Slot, Is.EqualTo(slot));
            Assert.That(CampaignSession.Current.Value.Save.CurrentMatchDay, Is.Zero);
        }
        finally
        {
            session.SetValue(null, previousSession);
            if (!string.IsNullOrEmpty(originalScene) && SceneManager.GetActiveScene().path != originalScene)
                SceneManager.LoadScene(originalScene, LoadSceneMode.Single);
            if (Directory.Exists(store.FolderPath)) Directory.Delete(store.FolderPath, recursive: true);
        }
    }
}
