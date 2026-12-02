using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class CampaignDraftSceneFixture
{
    public static IEnumerator SetupOpensDraftAndBackRequiresConfirmation()
    {
        CampaignSetupMenu.Open(CampaignFormat.League);
        yield return WaitFor(() => SceneManager.GetActiveScene().name == CampaignSetupMenu.SceneName);
        yield return null;
        var setup = Object.FindAnyObjectByType<CampaignSetupMenu>();
        var fields = new SerializedObject(setup);
        Field<TMP_InputField>(fields, "teamName").text = "Test FC";
        ChooseKit(fields, "homeKit", "juvea");
        ChooseKit(fields, "awayKit", "021");
        ChooseKit(fields, "thirdKit", "022");
        ChooseKit(fields, "goalkeeperKit", "gk1");
        GameObject.Find("PlayMatchButton").GetComponent<Button>().onClick.Invoke();

        yield return WaitFor(() => SceneManager.GetActiveScene().name == CampaignDraftMenu.SceneName);
        var menu = Object.FindAnyObjectByType<CampaignDraftMenu>();
        var view = new SerializedObject(menu);
        yield return WaitFor(() => Field<TMP_Text>(view, "turn").text == "Your pick");
        var roster = view.FindProperty("roster");
        Assert.That(roster.arraySize, Is.EqualTo(18));
        for (int index = 0; index < roster.arraySize; index++)
        {
            var slot = (PlayerSlotDropHandler)roster.GetArrayElementAtIndex(index).objectReferenceValue;
            Assert.That(slot.transform.Find("ContentWrapper/PlayerNameInSlot").GetComponent<TMP_Text>().text == string.Empty,
                Is.EqualTo(index != 0 && index != 11));
        }

        var pool = Field<Transform>(view, "poolTemplate").parent;
        var visible = pool.Cast<Transform>().First(row => row.gameObject.activeSelf);
        string name = visible.Find("NameCell").GetComponentInChildren<TMP_Text>().text;
        var destination = (PlayerSlotDropHandler)roster.GetArrayElementAtIndex(1).objectReferenceValue;
        destination.GetComponent<CampaignDraftTarget>().OnDrop(new PointerEventData(EventSystem.current)
        {
            pointerDrag = visible.gameObject
        });
        Assert.That(destination.transform.Find("ContentWrapper/PlayerNameInSlot").GetComponent<TMP_Text>().text, Is.EqualTo(name));
        Assert.That(pool.Cast<Transform>().Where(row => row.gameObject.activeSelf)
            .Select(row => row.Find("NameCell").GetComponentInChildren<TMP_Text>().text), Has.No.Member(name));

        var back = GameObject.Find("BackSettingsButton").GetComponent<Button>();
        back.onClick.Invoke();
        var confirmation = Field<MenuConfirmation>(view, "discardPrompt");
        Assert.That(confirmation.IsOpen, Is.True);
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(CampaignDraftMenu.SceneName));
        confirmation.Close();
        Assert.That(confirmation.IsOpen, Is.False);
        yield return WaitFor(() => Field<TMP_Text>(view, "turn").text == "Your pick");

        var rivals = Field<Transform>(view, "rivalTemplate").parent;
        foreach (var row in rivals.Cast<Transform>().Where(row => row.gameObject.activeSelf))
        {
            Assert.That(row.Find("NameCell").GetComponentInChildren<TMP_Text>().text, Does.StartWith("Team "));
            Assert.That(row.Find("TypeCell").GetComponentInChildren<TMP_Text>().text, Is.Not.EqualTo("0/16"));
            Assert.That(row.Find("PaceCell").GetComponentInChildren<TMP_Text>().text, Is.Not.EqualTo("—"));
        }

        back.onClick.Invoke();
        Field<Button>(new SerializedObject(confirmation), "confirmButton").onClick.Invoke();
        yield return WaitFor(() => SceneManager.GetActiveScene().name == CampaignSetupMenu.SceneName);
        yield return null;
        var restored = new SerializedObject(Object.FindAnyObjectByType<CampaignSetupMenu>());
        Assert.That(Field<TMP_InputField>(restored, "teamName").text, Is.EqualTo("Test FC"));
    }

    public static IEnumerator FinishedRosterCanBeRearrangedThenConfirmed()
    {
        yield return SceneManager.LoadSceneAsync(CampaignDraftMenu.SceneName);
        yield return null;
        var menu = Object.FindAnyObjectByType<CampaignDraftMenu>();
        var setup = new CampaignSetup { Format = CampaignFormat.League, TeamName = "Test FC", TeamCount = 4 };
        var draft = CampaignDraft.FromCatalog(setup, new System.Random(58));
        while (!draft.IsComplete)
        {
            var card = draft.Available.First();
            if (draft.CurrentTeamIndex == 0) Assert.That(draft.TryHumanPick(card), Is.True);
            else Assert.That(draft.TryCpuPick(draft.CurrentTeamIndex, card), Is.True);
            // Keep the Editor responsive while arranging the scripted CPU rosters.
            if (draft.Round >= 10) yield return null;
        }

        typeof(CampaignDraftMenu).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(menu, new object[] { setup, draft });
        yield return null;
        var view = new SerializedObject(menu);
        var confirm = Field<Button>(view, "confirm");
        Assert.That(confirm.isActiveAndEnabled && confirm.interactable, Is.True);
        Assert.That(Field<TMP_Text>(view, "progress").text, Does.Contain("to rearrange"));
        var first = draft.Teams[0].OutfielderAt(2);
        menu.ClickJersey(2);
        menu.ClickJersey(3);
        Assert.That(draft.Teams[0].OutfielderAt(3), Is.SameAs(first));
        typeof(CampaignDraftMenu).GetField("reviewDeadline", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(menu, Time.unscaledTimeAsDouble);
        yield return null;
        menu.Swap(3, 4);
        Assert.That(draft.Teams[0].OutfielderAt(3), Is.SameAs(first));
        Assert.That(Field<TMP_Text>(view, "progress").text, Is.EqualTo("0:00 to rearrange"));
        confirm.onClick.Invoke();
        Assert.That(Field<TMP_Text>(view, "turn").text, Is.EqualTo("Roster confirmed"));
        Assert.That(confirm.interactable, Is.False);
        menu.Swap(3, 4);
        Assert.That(draft.Teams[0].OutfielderAt(3), Is.SameAs(first));
    }

    private static void ChooseKit(SerializedObject fields, string field, string id)
    {
        var dropdown = Field<TMP_Dropdown>(fields, field);
        var label = TokenKitCatalog.GetPresetByIdOrAlias(id).DisplayName;
        int index = dropdown.options.FindIndex(option => option.text == label);
        Assert.That(index, Is.Positive);
        dropdown.value = index;
    }

    private static T Field<T>(SerializedObject obj, string name) where T : Object =>
        (T)obj.FindProperty(name).objectReferenceValue;

    private static IEnumerator WaitFor(Func<bool> ready)
    {
        float deadline = Time.realtimeSinceStartup + 15f;
        while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(ready(), Is.True, "Timed out waiting for the campaign draft.");
    }
}
