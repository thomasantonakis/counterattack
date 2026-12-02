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
        var goToDraft = GameObject.Find("PlayMatchButton").GetComponent<Button>();
        var arrow = goToDraft.transform.Find("ArrowPanel");
        goToDraft.OnPointerEnter(new PointerEventData(EventSystem.current));
        yield return WaitFor(() => arrow.localScale.x > .9f);
        goToDraft.onClick.Invoke();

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

        Assert.That(Field<Button>(view, "confirm").gameObject.activeSelf, Is.False);
        var table = Field<GameObject>(view, "playerTable").transform;
        var pool = Field<Transform>(view, "poolTemplate").parent;
        Transform[] VisibleRows() => pool.Cast<Transform>().Where(row => row.gameObject.activeSelf).ToArray();
        string[] Names() => VisibleRows().Select(row => row.Find("NameCell").GetComponentInChildren<TMP_Text>().text).ToArray();
        Assert.That(table.Find("HeaderRow").childCount, Is.EqualTo(9));
        Assert.That(table.Find("FilterRow").childCount, Is.EqualTo(9));
        Assert.That(Field<Transform>(view, "poolTemplate").Find("TypeCell"), Is.Null);

        var names = Names();
        var scroll = Field<ScrollRect>(view, "poolScroll");
        scroll.verticalNormalizedPosition = 0;
        yield return null;
        yield return null;
        Assert.That(Names(), Is.Not.Empty);
        Assert.That(Names().Intersect(names), Is.Empty);
        scroll.verticalNormalizedPosition = 1;
        yield return null;
        yield return null;
        Assert.That(Names(), Is.EqualTo(names));

        var nameHeader = table.Find("HeaderRow/NameHeader").GetComponent<Button>();
        var label = nameHeader.GetComponentInChildren<TMP_Text>();
        nameHeader.onClick.Invoke();
        Assert.That(label.text, Is.EqualTo("Name v"));
        Assert.That(Names(), Is.EqualTo(Names().OrderByDescending(name => name, StringComparer.OrdinalIgnoreCase)));
        nameHeader.onClick.Invoke();
        Assert.That(label.text, Is.EqualTo("Name ^"));
        Assert.That(Names(), Is.EqualTo(Names().OrderBy(name => name, StringComparer.OrdinalIgnoreCase)));
        nameHeader.onClick.Invoke();
        Assert.That(label.text, Is.EqualTo("Name"));
        Assert.That(Names(), Is.EqualTo(names));

        var paceFilter = table.Find("FilterRow/PaceFilter").GetComponentInChildren<TMP_InputField>();
        paceFilter.text = ">=6";
        Assert.That(VisibleRows(), Is.Not.Empty);
        Assert.That(VisibleRows().All(row => int.Parse(row.Find("PaceCell").GetComponentInChildren<TMP_Text>().text) >= 6), Is.True);
        paceFilter.text = ">=1";
        Assert.That(Names(), Is.EqualTo(names));

        var draft = (CampaignDraft)typeof(CampaignDraftMenu).GetField("draft", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(menu);
        var rivals = Field<Transform>(view, "rivalTemplate").parent;
        string[] rivalNames = draft.FirstRoundOrder.Where(index => index != 0).Select(index => draft.Teams[index].Name).ToArray();
        Assert.That(rivals.Cast<Transform>().Where(row => row.gameObject.activeSelf)
            .Select(row => row.Find("NameCell").GetComponentInChildren<TMP_Text>().text), Is.EqualTo(rivalNames));

        var visible = VisibleRows().First();
        string name = names[0];
        string pace = visible.Find("PaceCell").GetComponentInChildren<TMP_Text>().text;
        var destination = (PlayerSlotDropHandler)roster.GetArrayElementAtIndex(1).objectReferenceValue;
        var target = visible.GetComponent<CampaignDraftTarget>();
        target.OnPointerClick(new PointerEventData(EventSystem.current) { clickCount = 1, button = PointerEventData.InputButton.Left });
        target.OnPointerClick(new PointerEventData(EventSystem.current) { clickCount = 2, button = PointerEventData.InputButton.Left });
        Assert.That(destination.transform.Find("ContentWrapper/PlayerNameInSlot").GetComponent<TMP_Text>().text, Is.EqualTo(name));
        Assert.That(Names(), Has.No.Member(name));
        var averages = Field<Transform>(view, "humanAverage");
        Assert.That(averages.Find("PaceCell").GetComponentInChildren<TMP_Text>().text, Is.EqualTo(pace + ".0"));
        Assert.That(averages.Find("PicksCell"), Is.Null);

        var back = GameObject.Find("BackSettingsButton").GetComponent<Button>();
        back.onClick.Invoke();
        var confirmation = Field<MenuConfirmation>(view, "discardPrompt");
        Assert.That(confirmation.IsOpen, Is.True);
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(CampaignDraftMenu.SceneName));
        confirmation.Close();
        Assert.That(confirmation.IsOpen, Is.False);
        yield return WaitFor(() => Field<TMP_Text>(view, "turn").text == "Your pick");

        Assert.That(rivals.Cast<Transform>().Where(row => row.gameObject.activeSelf)
            .Select(row => row.Find("NameCell").GetComponentInChildren<TMP_Text>().text), Is.EqualTo(rivalNames));
        foreach (var row in rivals.Cast<Transform>().Where(row => row.gameObject.activeSelf))
        {
            Assert.That(row.Find("NameCell").GetComponentInChildren<TMP_Text>().text, Does.StartWith("Team "));
            Assert.That(row.Find("PicksCell").GetComponentInChildren<TMP_Text>().text, Is.Not.EqualTo("0/16"));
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
        Assert.That(Field<TMP_Text>(view, "progress").text, Is.EqualTo("18 players"));
        var first = draft.Teams[0].OutfielderAt(2);
        menu.ClickJersey(2);
        menu.ClickJersey(3);
        Assert.That(draft.Teams[0].OutfielderAt(3), Is.SameAs(first));
        yield return null;
        menu.Swap(3, 4);
        Assert.That(draft.Teams[0].OutfielderAt(4), Is.SameAs(first));
        var confirmedCampaign = typeof(CampaignDraftMenu).GetProperty(nameof(CampaignDraftMenu.ConfirmedCampaign));
        var previousCampaign = CampaignDraftMenu.ConfirmedCampaign;
        try
        {
            confirm.onClick.Invoke();
            yield return WaitFor(() => SceneManager.GetActiveScene().name == CampaignDraftMenu.ConfirmedSceneName);
            Assert.That(SceneManager.GetActiveScene().rootCount, Is.Zero);
            Assert.That(CampaignDraftMenu.ConfirmedCampaign.HasValue, Is.True);
            var confirmed = CampaignDraftMenu.ConfirmedCampaign.Value;
            Assert.That(confirmed.Setup, Is.SameAs(setup));
            Assert.That(confirmed.Draft, Is.SameAs(draft));
            Assert.That(confirmed.Draft.Teams[0].OutfielderAt(4), Is.SameAs(first));
            Assert.That(confirmed.Draft.SwapHumanJerseys(4, 3), Is.False);
        }
        finally
        {
            confirmedCampaign.SetValue(null, previousCampaign);
        }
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
