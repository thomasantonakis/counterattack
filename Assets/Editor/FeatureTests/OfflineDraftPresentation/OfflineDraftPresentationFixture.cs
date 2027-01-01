using System;
using System.Collections;
using System.IO;
using System.Linq;
using CounterAttack.Online;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed partial class OfflineDraftPresentationFixture
{
    private ApplicationManager app;
    private string previousMode, previousSave, temporarySave;
    private bool createdApp, hadExplicitSave;
    private UnityEngine.Random.State random;
    private float previousScale;

    private void PrepareTemporarySave(string mode)
    {
        random = UnityEngine.Random.state;
        previousScale = Time.timeScale;
        createdApp = ApplicationManager.Instance == null;
        ApplicationManager.EnsureInstanceExists();
        app = ApplicationManager.Instance;
        previousMode = app.SelectedRoomGameMode;
        previousSave = app.LastSavedFileName;
        hadExplicitSave = app.HasExplicitSaveContext;
        app.SetSelectedRoomGameMode(mode);
        var settings = OnlineSetupAgreementEditorTests.Valid();
        settings.gameMode = mode;
        settings.homeTeamControl = "Human";
        settings.awayTeamControl = mode == ApplicationManager.SinglePlayerGameMode ? "CPU" : "Human";
        temporarySave = Path.Combine(Path.GetTempPath(), $"counterattack-draft-{Guid.NewGuid():N}.json");
        File.WriteAllText(temporarySave, JsonConvert.SerializeObject(new { gameSettings = settings }));
        app.SetActiveSaveFilePath(temporarySave);
        UnityEngine.Random.InitState(20261123);
    }

    private IEnumerator OpenDraft(string mode, bool? homeWins, string[] opening = null)
    {
        PrepareTemporarySave(mode);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/Scenes/Draft.unity", new LoadSceneParameters(LoadSceneMode.Single));

        var view = Object.FindAnyObjectByType<OnlineDraftView>();
        Assert.That(view.source.isActiveAndEnabled, Is.True);
        Assert.That(view.onlineRoots.All(root => root == null || !root.activeInHierarchy), Is.True);
        if (opening != null) yield return ReadOpening(view.source, opening);
        var dice = view.source.draftOrderPanel;
        float readyBy = Time.realtimeSinceStartup + 5f;
        while (!dice.IsOpen && Time.realtimeSinceStartup < readyBy) yield return null;
        Assert.That(dice.IsOpen, Is.True, "The real Draft startup opens the first-pick panel");
        if (!homeWins.HasValue) yield break;
        dice.Roll(new RollInputOverride { hasOverride = true, roll = homeWins.Value ? 6 : 1 });
        dice.Roll(new RollInputOverride { hasOverride = true, roll = homeWins.Value ? 1 : 6 });
        dice.AdvanceResult(Time.unscaledTime + 3f);
        yield return null;
        yield return null;
        Assert.That(view.source.GetCurrentTeamTurn(), Is.EqualTo(homeWins.Value ? "Home" : "Away"));
    }

    public IEnumerator RunAutomaticRoll(string mode, bool kickoff)
    {
        yield return OpenDraft(mode, kickoff ? true : null);
        var view = Object.FindAnyObjectByType<OnlineDraftView>();
        var coin = view.sourceUi.coinTossPanel;
        var panel = kickoff ? coin.dicePanel : view.source.draftOrderPanel;
        if (kickoff) Assert.That(coin.Open(view.source.currentSettings), Is.True);
        Assert.That(panel.IsAwaitingHomeRoll, Is.True);
        Assert.That(panel.footer.text, Does.Contain("Auto-roll in 5s"));
        float deadline = Time.realtimeSinceStartup + 7f;
        while (panel.IsAwaitingHomeRoll && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(panel.IsAwaitingAwayRoll, Is.True);
        Assert.That(panel.homeDie.DisplayedRoll, Is.InRange(1, 6));
        Assert.That(panel.footer.text, Does.Contain(kickoff && mode == ApplicationManager.SinglePlayerGameMode
            ? "CPU rolling" : "Auto-roll in 5s"));
        deadline = Time.realtimeSinceStartup + 7f;
        while (panel.IsAwaitingAwayRoll && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(panel.IsAwaitingAwayRoll, Is.False);
        Assert.That(panel.awayDie.DisplayedRoll, Is.InRange(1, 6));
    }

    public IEnumerator RunFooter(string mode)
    {
        yield return OpenDraft(mode, null);
        var view = Object.FindAnyObjectByType<OnlineDraftView>();
        var panel = view.source.draftOrderPanel;
        var footer = panel.footer;
        Canvas.ForceUpdateCanvases();
        footer.ForceMeshUpdate();
        Assert.That(footer.rectTransform.rect.width, Is.GreaterThan(0f));
        Assert.That(footer.textInfo.lineCount, Is.EqualTo(1));
        Assert.That(footer.preferredWidth, Is.LessThanOrEqualTo(footer.rectTransform.rect.width));
        var kickoff = view.sourceUi.coinTossPanel.dicePanel.footer;
        Assert.That(footer.font, Is.SameAs(kickoff.font));
        Assert.That(footer.rectTransform.anchoredPosition, Is.EqualTo(kickoff.rectTransform.anchoredPosition));
        Assert.That(footer.rectTransform.pivot, Is.EqualTo(kickoff.rectTransform.pivot));
        Vector3[] promptCorners = new Vector3[4], outcomeCorners = new Vector3[4];
        footer.rectTransform.GetWorldCorners(promptCorners);
        panel.outcome.rectTransform.GetWorldCorners(outcomeCorners);
        Assert.That(promptCorners[1].y, Is.LessThan(outcomeCorners[0].y), "The footer belongs below the result");
        Assert.That(view.rollPanelButton.gameObject.activeSelf, Is.False);
        Assert.That(((RectTransform)view.rollPanelButton.transform).rect.width, Is.EqualTo(footer.rectTransform.rect.width));
    }

    public IEnumerator RunCards(string mode)
    {
        yield return OpenDraft(mode, true);
        var draft = Object.FindAnyObjectByType<DraftManager>();
        var cards = draft.draftPanel.GetComponentsInChildren<PlayerCard>();
        Assert.That(cards, Has.Length.EqualTo(4));
        foreach (var card in cards)
        {
            var values = new[] { card.paceValueText, card.dribblingValueText, card.headingValueText,
                card.highPassValueText, card.resilienceValueText, card.shootingValueText, card.tacklingValueText };
            var expected = new[] { card.assignedPlayer.Pace, card.assignedPlayer.Dribbling, card.assignedPlayer.Heading,
                card.assignedPlayer.HighPass, card.assignedPlayer.Resilience, card.assignedPlayer.Shooting, card.assignedPlayer.Tackling };
            for (int i = 0; i < values.Length; i++)
            {
                var value = values[i];
                Assert.That(value.text, Is.EqualTo(expected[i].ToString()));
                var badge = value.transform.parent.Find(value.name + "Badge").GetComponent<Image>();
                Assert.That(badge.transform.GetSiblingIndex(), Is.LessThan(value.transform.GetSiblingIndex()),
                    $"{value.name} must render in front of its circle");
                Assert.That(badge.sprite.name, Is.EqualTo("Disc"));
                Assert.That(badge.rectTransform.sizeDelta, Is.EqualTo(new Vector2(45, 45)));
            }
        }
    }

    public IEnumerator RunDrop(string mode, bool homeWins)
    {
        yield return OpenDraft(mode, homeWins);
        var draft = Object.FindAnyObjectByType<DraftManager>();
        var card = draft.draftPanel.GetComponentsInChildren<PlayerCard>().First();
        var drag = card.GetComponent<PlayerCardDragHandler>();
        var own = homeWins ? draft.homeTeamPanel : draft.awayTeamPanel;
        var other = homeWins ? draft.awayTeamPanel : draft.homeTeamPanel;
        PlayerSlotDropHandler Slot(GameObject roster, int jersey) =>
            roster.GetComponentsInChildren<PlayerSlotDropHandler>().Single(slot => slot.GetJerseyNumber() == jersey);
        var permitted = Slot(own, 2);
        var forbidden = Slot(other, 2);
        var keeper = Slot(own, 1);
        var border = permitted.transform.Find("Online Drop Border");
        Assert.That(border, Is.Not.Null);
        string expected = card.assignedPlayer.Name;
        var input = new PointerEventData(EventSystem.current)
            { button = PointerEventData.InputButton.Left, pointerDrag = card.gameObject };
        drag.OnBeginDrag(input);
        input.dragging = true;
        void Hover(PlayerSlotDropHandler slot)
        {
            input.pointerCurrentRaycast = new RaycastResult { gameObject = slot.gameObject };
            drag.OnDrag(input);
        }
        Hover(permitted);
        Assert.That(border.gameObject.activeInHierarchy, Is.True, "The first hovered slot needs a four-sided border");
        Assert.That(border.GetComponentsInChildren<Image>(), Has.Length.EqualTo(4));
        Hover(forbidden);
        Assert.That(border.gameObject.activeSelf, Is.False);
        Assert.That(forbidden.transform.Find("Online Drop Border").gameObject.activeSelf, Is.False);
        Hover(keeper);
        Assert.That(border.gameObject.activeSelf, Is.False);
        Assert.That(forbidden.IsSlotPopulated(), Is.False);
        Hover(permitted);
        permitted.OnDrop(input);
        drag.OnEndDrag(input);
        yield return null;
        Assert.That(border.gameObject.activeSelf, Is.False);
        Assert.That(permitted.transform.Find("ContentWrapper/PlayerNameInSlot").GetComponent<TMPro.TMP_Text>().text,
            Is.EqualTo(expected));
    }

    public IEnumerator RunTutorialIntro()
    {
        PrepareTemporarySave(ApplicationManager.SinglePlayerGameMode);
        string before = File.ReadAllText(temporarySave);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var intro = Object.FindAnyObjectByType<TutorialIntro>();
        Assert.IsTrue(intro.tutorial.isActiveAndEnabled);
        intro.tutorial.onClick.Invoke();
        yield return null;
        var panel = (RectTransform)intro.panel.transform;
        var canvas = (RectTransform)intro.transform;
        Assert.That(panel.rect.width, Is.EqualTo(canvas.rect.width * .75f).Within(1));
        Assert.That(panel.rect.height, Is.EqualTo(canvas.rect.height * .75f).Within(1));
        Assert.IsFalse(intro.tutorial.transform.IsChildOf(intro.menu.transform));
        var lessons = TutorialIntroLessons.Create(intro);
        var authoredSize = intro.highlight.sizeDelta;
        var authoredX = intro.highlight.anchoredPosition.x;
        bool checkedSlide = false;
        for (int step = 0; step < lessons.Length; step++)
        {
            yield return null;
            Assert.IsTrue(intro.panel.activeInHierarchy);
            Assert.IsFalse(intro.body.isTextOverflowing, intro.heading.text);
            Assert.AreEqual(lessons[step].target != null, intro.highlight.gameObject.activeInHierarchy);
            Assert.AreEqual(authoredSize, intro.highlight.sizeDelta);
            Assert.AreEqual(authoredX, intro.highlight.anchoredPosition.x);
            if (step == lessons.Length - 1) break;
            var current = lessons[step].target;
            var next = lessons[step + 1].target;
            if (!checkedSlide && current && next && current.IsChildOf(intro.fruin.transform)
                && next.IsChildOf(intro.fruin.transform))
            {
                yield return new WaitForSecondsRealtime(.32f);
                var origin = intro.highlight.anchoredPosition;
                intro.next.onClick.Invoke();
                Assert.AreEqual(origin, intro.highlight.anchoredPosition);
                yield return new WaitForSecondsRealtime(.32f);
                Assert.Greater(Vector2.Distance(origin, intro.highlight.anchoredPosition), 1f);
                intro.back.onClick.Invoke();
                yield return new WaitForSecondsRealtime(.32f);
                Assert.Less(Vector2.Distance(origin, intro.highlight.anchoredPosition), 1f);
                checkedSlide = true;
            }
            intro.next.onClick.Invoke();
        }
        Assert.IsTrue(intro.startDraft.isActiveAndEnabled);
        intro.startDraft.onClick.Invoke();
        Assert.IsTrue(RoomLoadingScreen.IsVisible);
        Assert.IsFalse(intro.startDraft.interactable);
        Assert.IsFalse(intro.exit.interactable);
        Assert.IsFalse(intro.back.interactable);
        intro.RequestDraft();
        var loading = Object.FindObjectsByType<RoomLoadingScreen>().Single();
        Assert.AreEqual("Draft", loading.GetComponentInChildren<PlayerCard>(true).playerNameText.text);
        Canvas.ForceUpdateCanvases();
        var blocked = new System.Collections.Generic.List<RaycastResult>();
        var pointer = new PointerEventData(EventSystem.current)
        {
            position = RectTransformUtility.WorldToScreenPoint(null, intro.exit.transform.position)
        };
        EventSystem.current.RaycastAll(pointer, blocked);
        Assert.IsFalse(blocked.Any(hit => hit.gameObject.transform.IsChildOf(intro.transform.root)));
        yield return null;
        blocked.Clear();
        EventSystem.current.RaycastAll(pointer, blocked);
        Assert.IsTrue(blocked.First().gameObject.transform.IsChildOf(loading.transform));
        float deadline = Time.realtimeSinceStartup + 30f;
        while ((RoomLoadingScreen.IsVisible || SceneManager.GetActiveScene().name != "Draft") &&
            Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsFalse(RoomLoadingScreen.IsVisible);
        yield return null;
        var manager = Object.FindAnyObjectByType<DraftManager>();
        Assert.IsInstanceOf<TutorialDraftSettings>(manager.currentSettings);
        yield return ReadOpening(manager, Resources.Load<TutorialDraftScenario>("TutorialDraftScenario").beforeRoll);
        var dice = manager.draftOrderPanel;
        Assert.IsTrue(dice.IsOpen);
        dice.Roll();
        dice.Roll();
        dice.AdvanceResult(Time.unscaledTime + 3f);
        yield return null;
        yield return null;
        Assert.AreEqual("Home", manager.GetCurrentTeamTurn());
        CollectionAssert.AreEqual(Resources.Load<TutorialDraftScenario>("TutorialDraftScenario")
                .rounds[0].picks.OrderBy(p => p.displayPosition).Select(p => p.player),
            manager.draftPanel.GetComponentsInChildren<PlayerCard>().Select(card => card.assignedPlayer.Name));
        Assert.AreEqual(temporarySave, app.GetLastSavedFilePath());
        Assert.AreEqual(before, File.ReadAllText(temporarySave));
    }

    private static IEnumerator ReadOpening(DraftManager manager, string[] messages)
    {
        var ui = Object.FindAnyObjectByType<DraftUIManager>();
        yield return null;
        void CheckSavingFrames(bool visible)
        {
            foreach (var team in new[] { manager.homeTeamPanel, manager.awayTeamPanel })
            {
                var frame = (RectTransform)team.transform.parent.Find("TutorialSavingHighlight");
                Assert.AreEqual(visible, frame.gameObject.activeInHierarchy);
                Assert.AreEqual(4, frame.childCount);
                if (!visible) continue;
                Canvas.ForceUpdateCanvases();
                var slots = team.GetComponentsInChildren<PlayerSlotDropHandler>();
                Assert.AreEqual(16, slots.Length);
                foreach (var slot in slots)
                {
                    var badge = (RectTransform)slot.transform.Find("ContentWrapper/ShootingBadge");
                    var corners = new Vector3[4];
                    badge.GetWorldCorners(corners);
                    foreach (var corner in corners)
                    {
                        Vector2 point = frame.InverseTransformPoint(corner);
                        Assert.IsTrue(frame.rect.Contains(point), $"{team.name} {slot.name} corner {point} outside {frame.rect}");
                    }
                }
            }
        }
        for (int page = 0; page < messages.Length; page++)
        {
            CheckSavingFrames(page == 0);
            var message = messages[page];
            Assert.IsFalse(manager.draftOrderPanel.IsOpen);
            Assert.IsEmpty(manager.draftPanel.GetComponentsInChildren<PlayerCard>());
            Assert.IsTrue(ui.tutorialNext.isActiveAndEnabled);
            Assert.IsTrue(ui.tutorialInputBlocker.activeInHierarchy);
            Assert.IsFalse(ui.backMainMenuButton.IsInteractable());
            Assert.AreEqual(message, ui.tutorialCoaching.text);
            ui.tutorialNext.onClick.Invoke();
            yield return null;
        }
        yield return null;
        CheckSavingFrames(false);
        Assert.IsTrue(manager.draftOrderPanel.IsOpen);
        Assert.IsFalse(ui.tutorialFooter.activeInHierarchy);
    }

    public IEnumerator RunCustomDraft(int count)
    {
        var scenario = Object.Instantiate(Resources.Load<TutorialDraftScenario>("TutorialDraftScenario"));
        scenario.beforeRoll = Enumerable.Range(1, count).Select(i => "Message " + i).ToArray();
        var picks = scenario.rounds[0].picks;
        (picks[0].player, picks[1].player) = (picks[1].player, picks[0].player);
        for (int i = 0; i < 4; i++) picks[i].displayPosition = i + 1;
        picks[0].displayPosition = 4;
        picks[3].displayPosition = 1;
        picks[0].coaching = "[Double click to pick]";
        picks[2].coaching = count == 2 ? "Drag the card to the shirt." : "Try this [Drag the card to the shirt]";
        (picks[1], picks[2]) = (picks[2], picks[1]);
        void Configure(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "Draft")
                Object.FindAnyObjectByType<DraftManager>().currentSettings = new TutorialDraftSettings(scenario);
        }
        SceneManager.sceneLoaded += Configure;
        try
        {
            yield return OpenDraft(ApplicationManager.HotSeatGameMode, true, scenario.beforeRoll);
            var manager = Object.FindAnyObjectByType<DraftManager>();
            var cards = manager.draftPanel.GetComponentsInChildren<PlayerCard>();
            CollectionAssert.AreEqual(new[] { picks[3].player, picks[2].player, picks[1].player, picks[0].player },
                cards.Select(c => c.assignedPlayer.Name));
            Assert.IsFalse(cards[1].GetComponent<CanvasGroup>().blocksRaycasts);
            Assert.IsTrue(cards[3].GetComponent<CanvasGroup>().blocksRaycasts);
            var drag = cards[3].GetComponent<PlayerCardDragHandler>();
            drag.OnPointerClick(null);
            drag.OnPointerClick(null);
            Assert.IsNotNull(manager.homeTeamPanel.transform.Find($"Home-{picks[0].shirt}-{picks[0].player}"));
            Assert.AreEqual("Home", manager.GetCurrentTeamTurn());
            Assert.IsTrue(cards[2].GetComponent<CanvasGroup>().blocksRaycasts);
            var required = cards[2].GetComponent<PlayerCardDragHandler>();
            required.OnPointerClick(null);
            required.OnPointerClick(null);
            Assert.IsNotNull(manager.homeTeamPanel.transform.Find($"Home-{picks[1].shirt}"));
            Assert.IsTrue(cards[2].GetComponent<CanvasGroup>().blocksRaycasts);
            manager.AdvanceTutorialOpponent();
            Assert.IsFalse(cards[1].GetComponent<CanvasGroup>().blocksRaycasts);
        }
        finally
        {
            SceneManager.sceneLoaded -= Configure;
            Object.Destroy(scenario);
        }
    }

    public IEnumerator RunTutorialKickoffTimeout()
    {
        yield return OpenDraft(ApplicationManager.HotSeatGameMode, true);
        var coin = Object.FindAnyObjectByType<DraftUIManager>().coinTossPanel;
        Assert.IsTrue(coin.Open(new TutorialDraftSettings()));
        var dice = coin.dicePanel;
        float start = Time.unscaledTime;
        Assert.That(dice.footer.text, Does.Contain("5s"));
        dice.AdvanceRollWait(start + 4.99f);
        Assert.IsTrue(dice.IsAwaitingHomeRoll);
        dice.AdvanceRollWait(start + 5f);
        Assert.IsTrue(dice.IsAwaitingAwayRoll);
        Assert.AreEqual(3, dice.homeDie.DisplayedRoll);
        dice.HandleKey(new KeyPressData(KeyCode.R, false, false, false));
        Assert.IsTrue(dice.IsAwaitingAwayRoll);
        dice.AdvanceRollWait(start + 6f);
        dice.AdvanceResult(start + 9f);
        coin.AdvanceChoices();
        Assert.IsFalse(dice.HomeWon);
        Assert.IsTrue(coin.Decision.ChoosingHome);
        Assert.IsFalse(coin.Decision.CanChooseKickoff);
        coin.leftToRightButton.onClick.Invoke();
        Assert.IsFalse(coin.IsOpen);
        Assert.IsTrue(coin.Result.homeAttacksLeftToRight);
        Assert.IsFalse(coin.Result.homeHasFirstHalfKickoff);
    }

    public IEnumerator RunTutorialDraft()
    {
        yield return RunTutorialIntro();
        var manager = Object.FindAnyObjectByType<DraftManager>();
        var ui = Object.FindAnyObjectByType<DraftUIManager>();
        Assert.AreEqual(ApplicationManager.HotSeatGameMode, manager.currentSettings.gameMode);
        Assert.IsTrue(manager.draftOrderPanel.HomeWon);
        string original = File.ReadAllText(temporarySave);
        PlayerCard Card(string name) => manager.draftPanel.GetComponentsInChildren<PlayerCard>()
            .Single(card => card.assignedPlayer.Name == name);
        PlayerSlotDropHandler Slot(int shirt) => manager.homeTeamPanel.GetComponentsInChildren<PlayerSlotDropHandler>()
            .Single(slot => slot.GetJerseyNumber() == shirt);
        void Drop(GameObject source, int shirt)
        {
            var data = new PointerEventData(EventSystem.current) { pointerDrag = source };
            ExecuteEvents.Execute(source, data, ExecuteEvents.beginDragHandler);
            Slot(shirt).OnDrop(data);
            ExecuteEvents.Execute(source, data, ExecuteEvents.endDragHandler);
        }
        void QuickPick(string name)
        {
            var drag = Card(name).GetComponent<PlayerCardDragHandler>();
            drag.OnPointerClick(null);
            drag.OnPointerClick(null);
        }

        var scenario = Resources.Load<TutorialDraftScenario>("TutorialDraftScenario");
        var picks = scenario.rounds.SelectMany(r => r.picks).ToArray();
        QuickPick(picks[1].player);
        int wrong = picks[0].shirt == 2 ? 3 : 2;
        Drop(Card(picks[0].player).gameObject, wrong);
        Assert.IsFalse(Slot(wrong).IsSlotPopulated());
        Assert.IsFalse(Slot(picks[0].shirt).IsSlotPopulated());
        var opponent = new System.Collections.Generic.Queue<string>(
            picks.Where(p => p.team == TutorialDraftScenario.Team.Away).Select(p => p.player));
        IEnumerator AdvanceOpponent()
        {
            while (manager.GetCurrentTeamTurn() == "Away" && !manager.IsDraftComplete())
            {
                string expected = opponent.Dequeue();
                Assert.That(ui.draftTurnText.text, Does.Contain(expected));
                Assert.IsTrue(ui.tutorialNext.isActiveAndEnabled);
                Assert.IsTrue(ui.tutorialInputBlocker.activeInHierarchy);
                Assert.IsFalse(ui.backMainMenuButton.IsInteractable());
                Assert.IsFalse(ui.backSettingsButton.isActiveAndEnabled);
                Assert.IsFalse(ui.randomDraftButton.isActiveAndEnabled);
                Assert.IsFalse(ui.startGameButton.isActiveAndEnabled);
                Assert.IsTrue(ui.tutorialCoaching.transform.IsChildOf(ui.tutorialFooter.transform));
                Assert.IsTrue(ui.tutorialNext.transform.IsChildOf(ui.tutorialFooter.transform));
                Assert.IsNotEmpty(ui.tutorialCoaching.text);
                Assert.IsEmpty(ui.draftMetaText.text);
                Canvas.ForceUpdateCanvases();
                GameObject Hit(Transform button)
                {
                    var rect = (RectTransform)button;
                    var pointer = new PointerEventData(EventSystem.current)
                    {
                        position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
                    };
                    var hits = new System.Collections.Generic.List<RaycastResult>();
                    EventSystem.current.RaycastAll(pointer, hits);
                    return hits.First().gameObject;
                }
                Assert.AreEqual(ui.tutorialInputBlocker, Hit(ui.backMainMenuButton.transform));
                Assert.AreEqual(ui.tutorialNext, Hit(ui.tutorialNext.transform).GetComponentInParent<Button>());
                if (opponent.Count == 13) yield return new WaitForSecondsRealtime(2.2f);
                Assert.IsNotNull(Card(expected));
                ui.tutorialNext.onClick.Invoke();
                yield return null;
                Assert.IsTrue(manager.awayTeamPanel.GetComponentsInChildren<PlayerSlotDropHandler>()
                    .Any(slot => slot.name.EndsWith("-" + expected)));
            }
        }
        foreach (var pick in picks.Where(p => p.team == TutorialDraftScenario.Team.Home))
        {
            string player = pick.player;
            int shirt = pick.shirt;
            yield return AdvanceOpponent();
            Assert.IsFalse(ui.tutorialNext.isActiveAndEnabled);
            Assert.IsFalse(ui.tutorialInputBlocker.activeInHierarchy);
            Assert.IsTrue(ui.backMainMenuButton.IsInteractable());
            Assert.IsFalse(ui.randomDraftButton.isActiveAndEnabled);
            foreach (var card in manager.draftPanel.GetComponentsInChildren<PlayerCard>())
                Assert.AreEqual(card.assignedPlayer.Name == player, card.GetComponent<CanvasGroup>().blocksRaycasts);
            Assert.That(ui.draftTurnText.text, Does.Contain(player));
            QuickPick(player);
            if (pick.coaching.StartsWith("Drag ", StringComparison.OrdinalIgnoreCase) ||
                pick.coaching.IndexOf("[Drag ", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Assert.IsFalse(Slot(shirt).IsSlotPopulated(), player);
                Assert.IsTrue(Card(player).GetComponent<CanvasGroup>().blocksRaycasts);
                Drop(Card(player).gameObject, shirt);
            }
            Assert.AreEqual($"Home-{shirt}-{player}", Slot(shirt).name);
            if (pick == picks[0]) QuickPick(picks[1].player);
            yield return null;
        }
        yield return AdvanceOpponent();
        Assert.IsEmpty(opponent);
        Assert.IsTrue(manager.IsDraftComplete());
        var home = picks.Where(p => p.team == TutorialDraftScenario.Team.Home).ToDictionary(p => p.shirt, p => p.player);
        var away = picks.Where(p => p.team == TutorialDraftScenario.Team.Away).ToDictionary(p => p.shirt, p => p.player);
        home[1] = "Mikhailov";
        home[12] = "Kuzmic";
        away[1] = "Zimmer";
        away[12] = "Doxakis";
        foreach (var swap in scenario.swaps)
        {
            int from = swap.fromShirt, to = swap.toShirt;
            Drop(Slot(from).gameObject, 1);
            yield return null;
            Assert.AreEqual($"Home-{from}-{home[from]}", Slot(from).name);
            Assert.IsFalse(ui.startGameButton.interactable);
            Drop(Slot(from).gameObject, to);
            yield return null;
            (home[from], home[to]) = (home[to], home[from]);
            Assert.AreEqual($"Home-{from}-{home[from]}", Slot(from).name);
        }
        Assert.IsTrue(ui.startGameButton.interactable);
        ui.startGameButton.onClick.Invoke();
        var coin = ui.coinTossPanel;
        var dice = coin.dicePanel;
        Assert.IsTrue(coin.IsOpen);
        Assert.IsTrue(dice.IsAwaitingHomeRoll);
        Assert.IsFalse(ui.backMainMenuButton.IsInteractable());
        Assert.IsTrue(dice.HandleKey(new KeyPressData(KeyCode.R, false, false, false)));
        Assert.IsTrue(dice.IsAwaitingAwayRoll);
        float deadline = Time.realtimeSinceStartup + 10f;
        while (coin.Decision == null && Time.realtimeSinceStartup < deadline) yield return null;
        yield return null;
        Assert.IsFalse(coin.Decision.WinnerIsHome);
        Assert.IsTrue(coin.Decision.ChoosingHome);
        Assert.IsFalse(coin.kickoffButton.IsInteractable());
        Assert.IsFalse(coin.rightToLeftButton.IsInteractable());
        Assert.IsTrue(coin.leftToRightButton.IsInteractable());
        Assert.That(ui.tutorialCoaching.text, Does.Contain("Left to Right"));
        coin.rightToLeftButton.onClick.Invoke();
        coin.kickoffButton.onClick.Invoke();
        Assert.IsTrue(coin.IsOpen);
        Assert.IsNull(coin.Result);
        Assert.AreEqual(temporarySave, app.GetLastSavedFilePath());
        var button = (RectTransform)coin.leftToRightButton.transform;
        var pointer = new PointerEventData(EventSystem.current)
        {
            position = RectTransformUtility.WorldToScreenPoint(null, button.TransformPoint(button.rect.center)),
            button = PointerEventData.InputButton.Left
        };
        var hits = new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        Assert.AreEqual(coin.leftToRightButton, hits.First().gameObject.GetComponentInParent<Button>());
        ExecuteEvents.ExecuteHierarchy(hits.First().gameObject, pointer, ExecuteEvents.pointerClickHandler);
        Assert.IsFalse(coin.IsOpen);
        yield return null;
        yield return null;
        var path = app.GetLastSavedFilePath();
        Assert.AreNotEqual(temporarySave, path);
        var data = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(path));
        foreach (var (side, squad) in new[] { ("home", home), ("away", away) })
            foreach (var pair in squad)
                Assert.AreEqual(pair.Value, (string)data["rosters"][side][pair.Key.ToString()]["name"]);
        Assert.AreEqual(ApplicationManager.HotSeatGameMode, app.SelectedRoomGameMode);
        Assert.AreEqual(ApplicationManager.HotSeatGameMode, (string)data["gameSettings"]["gameMode"]);
        Assert.AreEqual("Human", (string)data["gameSettings"]["awayTeamControl"]);
        Assert.IsFalse((bool)data["openingSetup"]["coinTossWinnerIsHome"]);
        Assert.IsFalse((bool)data["openingSetup"]["homeHasFirstHalfKickoff"]);
        Assert.IsTrue((bool)data["openingSetup"]["homeAttacksLeftToRight"]);
        float end = Time.realtimeSinceStartup + 60;
        while (SceneManager.GetActiveScene().name != "Room" && Time.realtimeSinceStartup < end) yield return null;
        Assert.AreEqual("Room", SceneManager.GetActiveScene().name);
        Assert.AreEqual(original, File.ReadAllText(temporarySave));
    }

    public IEnumerator RunTutorialKeeper()
    {
        yield return RunTutorialDraft();
        float deadline = Time.realtimeSinceStartup + 45;
        PlayerToken keeper;
        do
        {
            yield return null;
            keeper = Object.FindObjectsByType<PlayerToken>()
                .SingleOrDefault(token => !token.isHomeTeam && token.jerseyNumber == 1);
        } while ((keeper == null || keeper.GetCurrentHex() == null) && Time.realtimeSinceStartup < deadline);

        Assert.IsNotNull(keeper);
        Assert.AreEqual("Zimmer", keeper.playerName);
        Assert.AreEqual(4, keeper.pace);
        Assert.AreEqual(5, keeper.saving);
        var grid = Object.FindAnyObjectByType<HexGrid>();
        HexCell At(int x, int z) => grid.GetHexCellAt(new Vector3Int(x, 0, z));
        var start = At(14, -2);
        var retreat = At(17, 0);
        var looseBall = At(14, 4);
        var reachable = HexGridUtils.GetReachableHexes(grid, start, keeper.pace).reachableHexes;
        Assert.Contains(retreat, reachable);
        Assert.AreEqual(4, HexGridUtils.GetHexStepDistance(start, retreat));
        Assert.IsFalse(reachable.Contains(At(17, 1)));
        Assert.IsTrue(reachable.All(hex => HexGridUtils.GetHexStepDistance(hex, looseBall) > 1));

        var shot = At(14, 4).ShootingPaths[At(19, 2)];
        var manager = Object.FindAnyObjectByType<GoalKeeperManager>();
        keeper.SetCurrentHex(retreat);
        var contact = manager.FindClosestGoalkeeperWallHexOnPath(shot, keeper, true);
        Assert.IsNotNull(contact);
        Assert.AreEqual(0, manager.CalculateGoalkeeperWallPenalty(keeper, contact));
    }

    public IEnumerator RunTutorialExit()
    {
        yield return RunTutorialDraft();
        var end = Time.realtimeSinceStartup + 90;
        while (TutorialRoom.Active?.Ready != true && Time.realtimeSinceStartup < end) yield return null;
        var tutorial = TutorialRoom.Active;
        Assert.AreEqual(6, tutorial.EventId);
        float speed = Time.timeScale;
        tutorial.pause.onClick.Invoke();
        tutorial.exit.onClick.Invoke();
        end = Time.realtimeSinceStartup + 30;
        while (SceneManager.GetActiveScene().name != "MainMenu" && Time.realtimeSinceStartup < end) yield return null;
        Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
        Assert.IsTrue(TutorialRoom.Active == null);
        Assert.IsFalse(app.GuidedRoom);
        Assert.AreEqual(speed, Time.timeScale);
    }

    public IEnumerator RunGuidedRoom()
    {
        yield return RunTutorialDraft();
        var rows = Newtonsoft.Json.Linq.JArray.Parse(Resources.Load<TextAsset>("TutorialRoomActions").text);
        var end = Time.realtimeSinceStartup + 90;
        while (TutorialRoom.Active == null && Time.realtimeSinceStartup < end) yield return null;
        var tutorial = TutorialRoom.Active;
        Assert.IsNotNull(tutorial);
        var match = MatchManager.Instance;
        Time.timeScale = 4;
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            int id = (int)row["id"];
            end = Time.realtimeSinceStartup + 60;
            while (tutorial.Error == null && (!tutorial.Ready || tutorial.Index != i) && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.IsNull(tutorial.Error);
            Assert.AreEqual(id, tutorial.EventId);
            Assert.IsTrue(tutorial.Ready, $"Timed out on {id}");
            Assert.AreEqual((string)row["text"], tutorial.instruction.text.Replace("<color=#FFDF75>", "").Replace("</color>", ""));
            Assert.AreEqual("Juventus", match.gameData.gameSettings.homeKit);
            Assert.AreEqual(new Vector2(0.5f, 1), tutorial.panel.anchorMax);
            Assert.AreEqual(new Vector2(760, 126), tutorial.panel.rect.size);
            Assert.AreEqual((i + 1f) / rows.Count, tutorial.progressFill.anchorMax.x, 0.0001f);
            StringAssert.DoesNotContain(" OF ", tutorial.heading.text);
            tutorial.instruction.ForceMeshUpdate();
            Assert.IsFalse(tutorial.instruction.isTextOverflowing, $"Coaching overflow at {id}");
            Debug.Log($"[GuidedTest] {id} {match.currentState}");
            int count = match.gameData.events.Count;
            tutorial.TryKey(KeyCode.F1, false);
            tutorial.TryClick(null, null);
            if (i == 0)
            {
                tutorial.pause.onClick.Invoke();
                Assert.AreEqual(0, Time.timeScale);
                tutorial.pause.onClick.Invoke();
            }
            if ((string)row["team"] != "Home")
            {
                tutorial.TryKey(KeyCode.R, false);
                Assert.AreEqual(count, match.gameData.events.Count);
                if (id >= 764)
                {
                    Assert.AreEqual(1, match.homeScorers.Count);
                    Assert.AreEqual(0, match.awayScorers.Count);
                    Assert.AreEqual(11, match.homeScorers[0].minute);
                    StringAssert.Contains("Soares", match.homeScorers[0].scorer);
                    Assert.AreEqual(15, match.gameData.events.Count(e => e.kind == "dice.roll"));
                    Assert.AreNotEqual(MatchManager.GameState.PostGoalKickOffSetup, match.currentState);
                }
                tutorial.next.onClick.Invoke();
                if (i < rows.Count - 1) tutorial.next.onClick.Invoke();
            }
            else
            {
                tutorial.next.onClick.Invoke();
                Assert.AreEqual(count, match.gameData.events.Count);
                Assert.AreEqual(i, tutorial.Index);
                if ((string)row["kind"] == "Key")
                {
                    var key = (string)row["key"];
                    var code = key == "Enter" ? KeyCode.Return : Enum.Parse<KeyCode>(key);
                    tutorial.TryKey(code, true);
                    Assert.IsTrue(tutorial.Ready);
                    tutorial.TryKey(code, false);
                }
                else
                {
                    var cell = match.hexGrid.GetHexCellAt(new Vector3Int((int)row["x"], 0, (int)row["z"]));
                    var wrong = match.hexGrid.GetHexCellAt(new Vector3Int(-15, 0, 3));
                    tutorial.TryClick(wrong.GetOccupyingToken(), wrong);
                    Assert.IsTrue(tutorial.Ready);
                    var pointer = new PointerEventData(EventSystem.current)
                    {
                        position = Camera.main.WorldToScreenPoint(cell.GetHexCenter()),
                        button = PointerEventData.InputButton.Left
                    };
                    tutorial.OnPointerClick(pointer);
                    Assert.IsFalse(tutorial.Ready, $"Pointer missed event {id}");
                }
            }
            yield return null;
        }
        end = Time.realtimeSinceStartup + 30;
        while (SceneManager.GetActiveScene().name != "MainMenu" && Time.realtimeSinceStartup < end) yield return null;
        Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
        Assert.IsTrue(TutorialRoom.Active == null);
        Assert.IsFalse(app.GuidedRoom);
    }

    public IEnumerator Cleanup()
    {
        if (app == null) yield break;
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
        app.SetSelectedRoomGameMode(previousMode);
        if (hadExplicitSave) app.SetActiveSaveFilePath(previousSave);
        else
        {
            app.ClearActiveSaveContext();
            app.LastSavedFileName = previousSave;
        }
        if (createdApp) Object.Destroy(app.gameObject);
        if (temporarySave != null) File.Delete(temporarySave);
        UnityEngine.Random.state = random;
        Time.timeScale = previousScale;
    }
}
