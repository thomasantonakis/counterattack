using System;
using System.Collections;
using System.IO;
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

        paceFilter.text = "3";
        var visible = VisibleRows().First();
        string name = visible.Find("NameCell").GetComponentInChildren<TMP_Text>().text;
        string pace = visible.Find("PaceCell").GetComponentInChildren<TMP_Text>().text;
        var destination = (PlayerSlotDropHandler)roster.GetArrayElementAtIndex(1).objectReferenceValue;
        var target = visible.GetComponent<CampaignDraftTarget>();
        var preview = Object.Instantiate(Resources.Load<GameObject>("UI/Cards/PlayerCard")).GetComponent<PlayerCard>();
        Color previewPace;
        try
        {
            preview.UpdatePlayerCard(draft.Available.First(player => player.Name == name && player.Pace == 3));
            var value = preview.paceValueText;
            previewPace = value.transform.parent.Find(value.name + "Badge").GetComponent<Image>().color;
            Assert.That(pace, Is.EqualTo("3"));
            Assert.That(visible.Find("PaceCell/Badge").GetComponent<Image>().color, Is.EqualTo(previewPace));
        }
        finally
        {
            Object.Destroy(preview.gameObject);
        }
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
        foreach (var row in new[] { destination.transform.Find("ContentWrapper"), startingXI, teamAverage })
            Assert.That(row.Find("PaceBadge").GetComponent<Image>().color, Is.EqualTo(previewPace));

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
            string rivalName = row.Find("NameCell").GetComponentInChildren<TMP_Text>().text;
            var rivalTeam = draft.Teams.Single(team => team.Name == rivalName);
            int tier = (int)rivalTeam.Outfielders.Average(player => player.Pace);
            Assert.That(badge.GetComponent<Image>().color, Is.EqualTo(MatchStatsUI.GetInspectionAttributeColor(tier)));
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
        var setup = new CampaignSetup
        {
            Format = CampaignFormat.Season, TeamName = "Test FC", TeamCount = 5,
            LeagueSchedule = CampaignLeagueSchedule.DoubleRoundRobin,
            KnockoutSchedule = CampaignKnockoutSchedule.HomeAndAway
        };
        typeof(CampaignSetup).GetProperty(nameof(CampaignSetup.CupDraw))
            .SetValue(setup, SeasonCupQualification.ForTeams(5).Draw(new System.Random(5)));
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
        var currentSession = typeof(CampaignSession).GetProperty(nameof(CampaignSession.Current));
        var previousSession = CampaignSession.Current;
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var store = new CampaignSaveStore(folder);
        typeof(CampaignDraftMenu).GetField("saveStore", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(menu, store);
        try
        {
            confirm.onClick.Invoke();
            yield return WaitFor(() => SceneManager.GetActiveScene().name == CampaignSession.HubSceneName);
            yield return null;
            var hub = Object.FindAnyObjectByType<CampaignHubMenu>();
            Assert.That(hub, Is.Not.Null);
            typeof(CampaignHubMenu).GetField("store", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hub, store);
            var hubView = new SerializedObject(hub);
            Assert.That(Field<TMP_Text>(hubView, "title").text, Is.EqualTo("Season Menu"));
            var card = Field<GameObject>(hubView, "menuCard");
            Assert.That(card.name, Is.EqualTo("MenuCard_MainMenu"));
            Assert.That(card.activeInHierarchy, Is.True);
            Assert.That(Camera.main, Is.Not.Null);
            var hubButtons = hubView.FindProperty("menuButtons");
            Assert.That(hubButtons.arraySize, Is.EqualTo(Enum.GetValues(typeof(CampaignHubMenu.Page)).Length));
            void OpenHubPage(CampaignHubMenu.Page page) =>
                ((Button)hubButtons.GetArrayElementAtIndex((int)page).objectReferenceValue).onClick.Invoke();

            OpenHubPage(CampaignHubMenu.Page.Schedule);
            var details = Field<GameObject>(hubView, "details");
            Assert.That(details.activeInHierarchy && card.activeInHierarchy, Is.True);
            Canvas.ForceUpdateCanvases();
            var menuRects = Enumerable.Range(0, hubButtons.arraySize)
                .Select(index => (RectTransform)((Button)hubButtons.GetArrayElementAtIndex(index).objectReferenceValue).transform)
                .ToArray();
            Assert.That(menuRects.All(rect => rect.rect.width > 0 && rect.rect.height > 0), Is.True);
            Assert.That(menuRects.Zip(menuRects.Skip(1), (upper, lower) => upper.position.y > lower.position.y)
                .All(inOrder => inOrder), Is.True);
            var cardCorners = new Vector3[4];
            var detailsCorners = new Vector3[4];
            ((RectTransform)card.transform).GetWorldCorners(cardCorners);
            ((RectTransform)details.transform).GetWorldCorners(detailsCorners);
            Assert.That(detailsCorners.Min(corner => corner.x), Is.GreaterThan(cardCorners.Max(corner => corner.x)));
            var campaignTable = Field<CampaignTableView>(hubView, "tableView");
            string[] TableLabels() => campaignTable.GetComponentsInChildren<TMP_Text>().Select(text => text.text).ToArray();
            Assert.That(TableLabels(), Does.Contain("League: Match Day 1"));
            Assert.That(TableLabels(), Does.Contain("Cup - Qualifying Round - Leg 1"));
            Assert.That(TableLabels(), Does.Contain("-"));
            Assert.That(TableLabels(), Does.Not.Contain("—"));
            Assert.That(details.transform.Find("Back to Hub"), Is.Null);
            OpenHubPage(CampaignHubMenu.Page.Standings);
            Assert.That(TableLabels(), Does.Contain("Goal Diff"));
            var competition = Field<TMP_Dropdown>(hubView, "competition");
            Assert.That(competition.options.Select(option => option.text), Is.EqualTo(new[] { "League", "Cup" }));
            yield return null;
            AssertDropdownFitsOptions(competition);
            competition.value = 1;
            var bracket = Field<CampaignBracketView>(hubView, "bracket");
            Assert.That(bracket.gameObject.activeInHierarchy, Is.True);
            Assert.That(campaignTable.gameObject.activeSelf, Is.False);
            Assert.That(bracket.GetComponentsInChildren<TMP_Text>().Select(text => text.text), Does.Contain("Final"));
            Assert.That(bracket.GetComponentsInChildren<RectTransform>().Count(rect => rect.name == "Tie Template(Clone)"), Is.EqualTo(4));
            competition.value = 0;
            Assert.That(campaignTable.gameObject.activeSelf, Is.True);
            Assert.That(bracket.gameObject.activeSelf, Is.False);
            OpenHubPage(CampaignHubMenu.Page.TeamStats);
            Assert.That(TableLabels(), Does.Contain("Yellow Cards"));

            var activeSave = CampaignSession.Current.Value.Save;
            activeSave.PlayerStats[1] = new System.Collections.Generic.Dictionary<int, CampaignPlayerStatistics>
            {
                [2] = new CampaignPlayerStatistics { Goals = 5, Assists = 1, Appearances = 3, YellowCards = 2 }
            };
            OpenHubPage(CampaignHubMenu.Page.PlayerStats);
            var table = new SerializedObject(Field<CampaignStatsTable>(hubView, "statsTable"));
            var dropdown = Field<TMP_Dropdown>(table, "teamDropdown");
            Assert.That(dropdown.options.Select(option => option.text),
                Is.EqualTo(new[] { "All Teams" }.Concat(draft.Teams.Select(team => team.Name))));
            yield return null;
            AssertDropdownFitsOptions(dropdown);
            var cells = table.FindProperty("cells");
            Assert.That(cells.arraySize, Is.EqualTo(15 * CampaignStatsTable.Labels.Length));
            string Cell(int index) => ((TMP_Text)cells.GetArrayElementAtIndex(index).objectReferenceValue).text;
            Assert.That(Cell(1), Is.EqualTo($"{draft.Teams[1].OutfielderAt(2).Name} ({draft.Teams[1].Name})"));
            Assert.That(Cell(3), Is.EqualTo("5"));

            dropdown.value = 1;
            Assert.That(Cell(1), Does.Contain($"({setup.TeamName})"));
            Assert.That(Cell(3), Is.EqualTo("0"));
            dropdown.value = 0;
            var goalHeader = ((TMP_Text)table.FindProperty("headings").GetArrayElementAtIndex(3).objectReferenceValue)
                .GetComponentInParent<Button>();
            goalHeader.onClick.Invoke();
            Assert.That(Cell(3), Is.EqualTo("5"));
            goalHeader.onClick.Invoke();
            Assert.That(Cell(3), Is.EqualTo("0"));
            goalHeader.onClick.Invoke();
            Assert.That(Cell(3), Is.EqualTo("5"));

            OpenHubPage(CampaignHubMenu.Page.Rosters);
            var rosterTeam = Field<TMP_Dropdown>(hubView, "rosterTeam");
            yield return null;
            AssertDropdownFitsOptions(rosterTeam);
            rosterTeam.value = 1;
            var lineupSlots = hubView.FindProperty("lineupSlots");
            PlayerSlotDropHandler Slot(int index) =>
                ((CampaignFormationSlot)lineupSlots.GetArrayElementAtIndex(index).objectReferenceValue)
                .GetComponent<PlayerSlotDropHandler>();
            var starter = Slot(1);
            var bench = Slot(17);
            var starterPosition = ((RectTransform)starter.transform).anchoredPosition;
            var benchPosition = ((RectTransform)bench.transform).anchoredPosition;
            Assert.That(benchPosition.x, Is.EqualTo(starterPosition.x));
            Assert.That(benchPosition.y, Is.LessThan(starterPosition.y));
            Assert.That(starter.transform.localScale.x, Is.GreaterThan(.38f));
            var squad = starter.transform.parent;
            Assert.That(squad.Find("Starting eleven"), Is.Null);
            Assert.That(squad.Find("Substitutes"), Is.Null);
            Assert.That(squad.Find("Squad averages"), Is.Null);
            Assert.That(details.transform.Find("Status"), Is.Null);
            var keeperBackground = Slot(0).transform.Find("ContentWrapper").GetComponent<Image>();
            var keeperPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/List/GoalkeeperSlot.prefab");
            var outfieldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/List/PlayerSlot.prefab");
            Assert.That(keeperBackground.color, Is.EqualTo(keeperPrefab.transform.Find("ContentWrapper").GetComponent<Image>().color));
            Assert.That(starter.transform.Find("ContentWrapper").GetComponent<Image>().color,
                Is.EqualTo(outfieldPrefab.transform.Find("ContentWrapper").GetComponent<Image>().color));
            Assert.That(Slot(11).transform.Find("ContentWrapper/TopBorder").GetComponent<Image>().color.a, Is.EqualTo(1f));
            Assert.That(Slot(10).transform.Find("ContentWrapper/TopBorder").GetComponent<Image>().color.a, Is.Zero);
            Assert.That(starter.transform.Find("ContentWrapper/PlayerNameInSlot").GetComponent<TMP_Text>().text,
                Is.EqualTo(draft.Teams[1].OutfielderAt(2).Name));
            Assert.That(Field<TMP_Text>(hubView, "message").gameObject.activeSelf, Is.False);
            var rosterParent = starter.transform.parent;
            starter.GetComponent<PlayerSlotDragHandler>().OnBeginDrag(new PointerEventData(EventSystem.current));
            Assert.That(starter.transform.parent, Is.SameAs(rosterParent));

            OpenHubPage(CampaignHubMenu.Page.Lineup);
            string Jersey(PlayerSlotDropHandler drop) => drop.transform.Find("ContentWrapper/Jersey#").GetComponent<TMP_Text>().text;
            Assert.That(Jersey(starter), Is.EqualTo("2"));
            var drag = starter.GetComponent<PlayerSlotDragHandler>();
            var parent = starter.transform.parent;
            var scale = starter.transform.localScale;
            var pointer = new PointerEventData(EventSystem.current)
            {
                pointerDrag = starter.gameObject, dragging = true, button = PointerEventData.InputButton.Left,
                pointerCurrentRaycast = new RaycastResult { gameObject = bench.gameObject }
            };
            var border = bench.transform.Find("Online Drop Border").gameObject;
            drag.OnBeginDrag(pointer);
            var sourceBorder = starter.transform.Find("Online Drop Border").gameObject;
            Assert.That(sourceBorder.activeSelf, Is.True);
            drag.OnDrag(pointer);
            Assert.That(border.activeSelf, Is.True);
            bench.OnDrop(pointer);
            drag.OnEndDrag(pointer);
            Assert.That(border.activeSelf, Is.False);
            Assert.That(sourceBorder.activeSelf, Is.False);
            Assert.That(starter.transform.parent, Is.SameAs(parent));
            Assert.That(starter.transform.localScale, Is.EqualTo(scale));
            Assert.That(Jersey(starter), Is.EqualTo("18"));
            Assert.That(Jersey(bench), Is.EqualTo("2"));
            var saveLineup = Field<Button>(hubView, "saveLineup");
            Assert.That(saveLineup.interactable, Is.True);
            saveLineup.onClick.Invoke();
            Assert.That(Field<TMP_Text>(hubView, "message").text, Does.Contain("Formation applied"));
            Assert.That(CampaignSession.Current.HasValue, Is.True);
            var (slot, _) = CampaignSession.Current.Value;
            typeof(CampaignHubMenu).GetField("nextWorkingCopy", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(hub, 0f);
            string workingPath = Path.Combine(folder, "Working", slot.ToString("N") + ".json");
            yield return WaitFor(() => File.Exists(workingPath));
            var working = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(workingPath));
            Assert.That((int)working["defaultLineup"][1], Is.EqualTo(18));
            Assert.That(store.Load(slot).DefaultLineup, Is.Null);
            hub.ShowMenu();
            Field<Button>(hubView, "saveCampaign").onClick.Invoke();
            Assert.That(Field<TMP_Text>(hubView, "menuStatus").text, Is.EqualTo("Campaign saved."));
            var saved = store.Load(slot);
            Assert.That(saved.Setup.TeamName, Is.EqualTo(setup.TeamName));
            Assert.That(saved.DefaultLineup[1], Is.EqualTo(18));
            Assert.That(saved.DefaultLineup[17], Is.EqualTo(2));
            Assert.That(saved.PlayerStats[1][2].Goals, Is.EqualTo(5));
            Assert.That(draft.Teams[0].OutfielderAt(4), Is.SameAs(first));
            Assert.That(draft.SwapHumanJerseys(4, 3), Is.False);
            for (int teamIndex = 0; teamIndex < draft.Teams.Count; teamIndex++)
            {
                var team = draft.Teams[teamIndex];
                Assert.That(saved.Rosters[teamIndex].TeamName, Is.EqualTo(team.Name));
                foreach (var (jersey, player) in saved.Rosters[teamIndex].Players)
                {
                    string expectedName = CampaignDraft.IsGoalkeeperJersey(jersey)
                        ? team.GoalkeeperAt(jersey).Name : team.OutfielderAt(jersey).Name;
                    Assert.That(player.name, Is.EqualTo(expectedName), $"Team {teamIndex}, jersey {jersey}");
                }
            }

            for (int teamIndex = 1; teamIndex < draft.Teams.Count; teamIndex++)
            {
                var team = draft.Teams[teamIndex];
                Assert.That(team.Outfielders, Is.EquivalentTo(cpuRosters[teamIndex - 1]));
                Assert.That(Enumerable.Range(2, 10).Select(team.OutfielderAt), Has.None.Null);
                Assert.That(team.GoalkeeperAt(1), Is.Not.Null);
                Assert.That(team.GoalkeeperAt(12), Is.Not.Null);
            }

            MainMenuManager.ReturnToCampaignMenu();
            yield return WaitFor(() => GameObject.Find("LoadCampaignButton") != null);
            yield return OpenCampaignBrowser(store);
            var browser = new SerializedObject(Object.FindAnyObjectByType<CreateLoadRoomManager>());
            Field<Button>(browser, "loadBrowserCancelButton").onClick.Invoke();

            yield return WaitFor(() => GameObject.Find("LoadCampaignButton") != null);
            yield return OpenCampaignBrowser(store);
            browser = new SerializedObject(Object.FindAnyObjectByType<CreateLoadRoomManager>());
            var row = Field<Transform>(browser, "rowsContent").Find($"SaveRow_{slot:N}");
            Assert.That(row, Is.Not.Null);
            Assert.That(row.Find("TeamsColumn").GetComponent<TMP_Text>().text, Is.EqualTo(setup.TeamName));
            currentSession.SetValue(null, null);
            row.GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => SceneManager.GetActiveScene().name == CampaignSession.HubSceneName);
            Assert.That(CampaignSession.Current.Value.Slot, Is.EqualTo(slot));
            Assert.That(CampaignSession.Current.Value.Save.Rosters[0].Players[4].name, Is.EqualTo(first.Name));
            Assert.That(CampaignSession.Current.Value.Save.DefaultLineup[1], Is.EqualTo(18));

            MainMenuManager.ReturnToCampaignMenu();
            yield return WaitFor(() => GameObject.Find("LoadCampaignButton") != null);
            yield return OpenCampaignBrowser(store);
            browser = new SerializedObject(Object.FindAnyObjectByType<CreateLoadRoomManager>());
            row = Field<Transform>(browser, "rowsContent").Find($"SaveRow_{slot:N}");
            row.Find("DeleteColumn").GetComponent<Button>().onClick.Invoke();
            Assert.That(store.Browse(out _), Is.Empty);
            Assert.That(Field<TMP_Text>(browser, "emptyStateText").text, Is.EqualTo("No saved campaigns found."));
        }
        finally
        {
            currentSession.SetValue(null, previousSession);
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    private static IEnumerator OpenCampaignBrowser(CampaignSaveStore store)
    {
        var load = GameObject.Find("LoadCampaignButton").GetComponent<Button>();
        Assert.That(load.IsInteractable(), Is.True);
        load.onClick.Invoke();
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "CreateLoadRoom");
        yield return null;
        var manager = Object.FindAnyObjectByType<CreateLoadRoomManager>();
        typeof(CreateLoadRoomManager).GetField("campaignStore", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(manager, store);
        yield return WaitFor(() => Field<GameObject>(new SerializedObject(manager), "loadBrowserOverlay").activeSelf);
        manager.LoadRoom();
        var browser = new SerializedObject(manager);
        Assert.That(Field<TMP_Text>(browser, "loadBrowserTitleText").text, Is.EqualTo("Load Campaign"));
        yield return null;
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

    private static void AssertDropdownFitsOptions(TMP_Dropdown dropdown)
    {
        Canvas.ForceUpdateCanvases();
        Assert.That(dropdown.itemText.fontSize, Is.EqualTo(dropdown.captionText.fontSize));
        var templateItem = (RectTransform)dropdown.template.Find("Viewport/Content/Item");
        float expectedHeight = dropdown.options.Count * templateItem.rect.height;
        dropdown.Show();
        Canvas.ForceUpdateCanvases();
        var list = (RectTransform)dropdown.template.parent.Find("Dropdown List");
        Assert.That(list, Is.Not.Null);
        Assert.That(list.rect.height, Is.EqualTo(expectedHeight).Within(.1f));
        var options = list.Find("Viewport/Content").Cast<Transform>().Count(item => item.gameObject.activeSelf);
        Assert.That(options, Is.EqualTo(dropdown.options.Count));
        dropdown.Hide();
    }

    private static IEnumerator WaitFor(Func<bool> ready)
    {
        float deadline = Time.realtimeSinceStartup + 15f;
        while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(ready(), Is.True, "Timed out waiting for the campaign draft.");
    }
}
