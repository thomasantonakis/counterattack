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
        var averages = Field<Transform>(view, "humanAveragePanel");
        var startingXI = averages.Find("Home-XI/ContentWrapper");
        var teamAverage = averages.Find("Home-TeamAverage/ContentWrapper");
        Assert.That(startingXI.Find("PlayerNameInSlot").GetComponent<TMP_Text>().text, Is.EqualTo("Starting XI"));
        Assert.That(teamAverage.Find("PlayerNameInSlot").GetComponent<TMP_Text>().text, Is.EqualTo("Team Average"));
        Assert.That(averages.childCount, Is.EqualTo(2));
        string AveragesPace(Transform row) => row.Find("PaceInSlot").GetComponent<TMP_Text>().text;
        Assert.That(AveragesPace(startingXI), Is.EqualTo(int.Parse(pace).ToString("F1")));
        Assert.That(AveragesPace(teamAverage), Is.EqualTo(AveragesPace(startingXI)));

        var bench = (PlayerSlotDropHandler)roster.GetArrayElementAtIndex(17).objectReferenceValue;
        DragRosterSlot(destination, bench);
        Assert.That(bench.transform.Find("ContentWrapper/PlayerNameInSlot").GetComponent<TMP_Text>().text, Is.EqualTo(name));
        Assert.That(draft.Teams[0].OutfielderAt(18).Name, Is.EqualTo(name));
        Assert.That(AveragesPace(startingXI), Is.EqualTo(0f.ToString("F1")));
        Assert.That(AveragesPace(teamAverage), Is.EqualTo(int.Parse(pace).ToString("F1")));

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
            var cell = row.Find("PaceCell");
            var value = cell.GetComponentInChildren<TMP_Text>();
            Assert.That(value.text, Is.Not.EqualTo("—"));
            var reference = startingXI.Find("PaceInSlot").GetComponent<TMP_Text>();
            string originalText = reference.text;
            reference.text = value.text;
            reference.ForceMeshUpdate();
            value.ForceMeshUpdate();
            Assert.That(value.fontSize, Is.EqualTo(reference.fontSize).Within(0.1f));
            reference.text = originalText;

            var badge = (RectTransform)cell.Find("Badge");
            Assert.That(value.isTextOverflowing, Is.False);
            for (int i = 0; i < value.textInfo.characterCount; i++)
            {
                var character = value.textInfo.characterInfo[i];
                var glyph = character.textElement.glyph.metrics;
                // The text mesh includes transparent SDF padding around each glyph.
                Vector2 center = (character.bottomLeft + character.topRight) * 0.5f;
                Vector2 halfSize = new Vector2(glyph.width, glyph.height) * (character.scale * 0.5f);
                Vector2 badgeCenter = badge.InverseTransformPoint(value.rectTransform.TransformPoint(center));
                Vector2 farthestCorner = new Vector2(Mathf.Abs(badgeCenter.x), Mathf.Abs(badgeCenter.y)) + halfSize;
                Assert.That(farthestCorner.magnitude, Is.LessThan(badge.rect.width * 0.5f));
            }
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
        var roster = view.FindProperty("roster");
        var source = (PlayerSlotDropHandler)roster.GetArrayElementAtIndex(2).objectReferenceValue;
        var destination = (PlayerSlotDropHandler)roster.GetArrayElementAtIndex(3).objectReferenceValue;
        DragRosterSlot(source, destination);
        Assert.That(draft.Teams[0].OutfielderAt(4), Is.SameAs(first));
        var cpuRosters = draft.Teams.Skip(1).Select(team => team.Outfielders.ToArray()).ToArray();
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
            for (int teamIndex = 1; teamIndex < confirmed.Draft.Teams.Count; teamIndex++)
            {
                var team = confirmed.Draft.Teams[teamIndex];
                Assert.That(team.Outfielders, Is.EquivalentTo(cpuRosters[teamIndex - 1]));
                Assert.That(Enumerable.Range(2, 10).Select(team.OutfielderAt), Has.None.Null);
                Assert.That(team.GoalkeeperAt(1), Is.Not.Null);
                Assert.That(team.GoalkeeperAt(12), Is.Not.Null);
            }
        }
        finally
        {
            confirmedCampaign.SetValue(null, previousCampaign);
        }
    }

    private static void DragRosterSlot(PlayerSlotDropHandler source, PlayerSlotDropHandler destination)
    {
        var roster = source.transform.parent;
        int originalIndex = source.transform.GetSiblingIndex();
        var input = new PointerEventData(EventSystem.current)
        {
            pointerDrag = source.gameObject,
            button = PointerEventData.InputButton.Left,
            dragging = true,
            pointerCurrentRaycast = new RaycastResult { gameObject = destination.gameObject }
        };
        var drag = source.GetComponent<PlayerSlotDragHandler>();
        Assert.That(drag.isActiveAndEnabled && destination.isActiveAndEnabled, Is.True);
        drag.OnBeginDrag(input);
        Assert.That(source.transform.parent, Is.Not.SameAs(roster));
        Assert.That(source.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
        drag.OnDrag(input);
        destination.OnDrop(input);
        drag.OnEndDrag(input);
        Assert.That(source.transform.parent, Is.SameAs(roster));
        Assert.That(source.transform.GetSiblingIndex(), Is.EqualTo(originalIndex));
        Assert.That(source.GetComponent<CanvasGroup>().blocksRaycasts, Is.True);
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
