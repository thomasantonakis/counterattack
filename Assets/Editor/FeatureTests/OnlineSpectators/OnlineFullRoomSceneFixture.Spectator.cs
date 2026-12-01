using System.Collections;
using System.Linq;
using System.Reflection;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public sealed partial class OnlineFullRoomSceneFixture
{
    private OnlineFrontendSession testSpectator;

    public IEnumerator CleanupSpectatorView()
    {
        if (testSpectator != null) testSpectator.Close();
        yield return Cleanup();
    }

    public IEnumerator RunSpectatorView(bool late) => RunSpectatorViewCore(late, checkVolume: false);

    public IEnumerator RunSpectatorDraftPool(bool arcade) =>
        RunSpectatorViewCore(late: false, checkVolume: false, poolMode: arcade ? "Arcade" : "Free");

    public IEnumerator RunSpectatorVolume() => RunSpectatorViewCore(late: true, checkVolume: true);

    private IEnumerator RunSpectatorViewCore(bool late, bool checkVolume, string poolMode = null)
    {
        InitializeFixture();
        SuppressLegacyRoomRunner();
        var data = Data(16, false, useFrontendSeats: true);
        const string matchId = "spectator-native-room";
        var compatibility = new OnlineCompatibility("ground-wire-v7", "ground-rules-v1", OnlineFullRoomBootstrap.Catalog);
        var protocol = OnlineFrontendSessionPolicy.CreateMatchProtocol(matchId, "home", "away", compatibility);
        protocol.BindAuthenticatedAccount("home", "h", compatibility);
        protocol.BindAuthenticatedAccount("away", "a", compatibility);
        yield return LoadNativeRoom(data, false, matchId);
        var host = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var room = new OnlineGroundPassAuthority(host.match, protocol).Capture();
        var hostStoppage = Object.FindAnyObjectByType<StoppageActionsPanelController>(FindObjectsInactive.Include);
        typeof(MatchManager).GetField("isWaitingForExtraActionsRoll", BindingFlags.NonPublic | BindingFlags.Instance)
            .SetValue(host.match, true);
        Assert.That(hostStoppage.Begin(host.match), Is.True);
        var roll = host.rollPanels.Capture(1);
        Assert.That(roll.diceAnimating, Does.Contain(true));
        session.Dispose();
        session = null;
        app.ClearActiveSaveContext();

        yield return SceneManager.LoadSceneAsync(OnlineModeMenu.SceneName);
        var menu = Object.FindAnyObjectByType<OnlineModeMenu>();
        var viewer = testSpectator = Object.Instantiate(menu.sessionPrefab);
        SetViewer("IsSpectator", true);
        const BindingFlags members = BindingFlags.NonPublic | BindingFlags.Instance;
        // Production transport sets the latest trusted publication before following its stage.
        var advance = typeof(OnlineFrontendSession).GetMethod("FollowSpectatorStage", members);
        var stream = new OnlineSpectatorStream(matchId);
        void Publish(byte[] payload)
        {
            foreach (var packet in stream.Encode(payload)) stream.Receive(packet, packet.Length);
            SetViewer("SpectatorPublication", stream.Latest);
            advance.Invoke(viewer, null);
        }

        if (!late)
        {
            var setup = OnlineModeMenu.HostDefaults();
            setup.homeTeamName = "First Home";
            Assert.That(OnlineSpectatorPregameWire.TryEncode(matchId, 1, setup,
                new OnlineSetupState { settings = setup }, null, out var payload), Is.True);
            Publish(payload);
            yield return WaitForScene("CreateNewGameScene");
            var setupView = Object.FindAnyObjectByType<OnlineSetupNetworkPanel>();
            Assert.That(setupView.setup.homeTeamInputField.text, Is.EqualTo("First Home"));
            Assert.That(setupView.setup.homeTeamInputField.interactable, Is.False);
            Assert.That(setupView.setup.createGameButton.gameObject.activeSelf, Is.False);
            Assert.That(setupView.backButton.IsInteractable(), Is.True);
            setup.homeTeamName = "Public Home";
            Assert.That(OnlineSpectatorPregameWire.TryEncode(matchId, 2, setup,
                new OnlineSetupState { settings = setup }, null, out payload), Is.True);
            Publish(payload);
            yield return null;
            yield return null;
            Assert.That(setupView.setup.homeTeamInputField.text, Is.EqualTo("Public Home"));

            if (poolMode != null) setup.draft = poolMode;
            var picks = OnlineDraftCatalog.Load();
            var draft = new OnlineDraftState
            {
                settings = setup, phase = "pick", turn = OnlineTeam.Away, batch = 1, totalBatches = 7,
                home = new OnlineDraftCard[16], away = new OnlineDraftCard[16],
                cards = new[] { picks.First(card => !card.goalkeeper) }, connected = true,
                freeSelection = poolMode != null, repeatable = poolMode == "Arcade", selection = "outfielders",
                available = picks.Where(card => !card.goalkeeper).Select(card => card.id).ToArray()
            };
            var drag = new OnlineDraftDragFrame { cardId = draft.cards[0].id, x = 0.1f, y = 0.12f };
            var secondDrag = new OnlineDraftDragFrame { cardId = draft.available[1], x = -0.1f, y = 0.12f };
            Assert.That(OnlineSpectatorPregameWire.TryEncode(matchId, 3, setup, null, draft, out payload,
                homeDrag: draft.repeatable ? secondDrag : null, awayDrag: drag), Is.True);
            Publish(payload);
            yield return WaitForScene("Draft");
            var draftView = Object.FindAnyObjectByType<OnlineDraftView>();
            Assert.That(draftView.Client, Is.Null);
            Assert.That(draftView.source.enabled, Is.False);
            Assert.That(draftView.actionButton.gameObject.activeSelf, Is.False);
            if (poolMode == null)
            {
                Assert.That(draftView.cards[0].gameObject.activeInHierarchy, Is.True);
                Assert.That(draftView.cards[0].assignedPlayer.Name, Is.EqualTo(draft.cards[0].name));
                Assert.That(draftView.cards[0].GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
                var cardRect = (RectTransform)draftView.cards[0].transform;
                var draggedPosition = cardRect.anchoredPosition;
                Assert.That(OnlineSpectatorPregameWire.TryEncode(matchId, 4, setup, null, draft, out payload), Is.True);
                Publish(payload);
                yield return null;
                yield return null;
                Assert.That(cardRect.anchoredPosition, Is.Not.EqualTo(draggedPosition));
            }
            else
            {
                Assert.That(draftView.poolTable.activeInHierarchy, Is.True);
                Assert.That(draftView.poolRows.First().enabled, Is.False);
                Assert.That(draftView.freeDraftDragPreview.gameObject.activeInHierarchy, Is.True);
                Assert.That(draftView.freeDraftDragPreview.assignedPlayer.Name, Is.EqualTo(draft.cards[0].name));
                Assert.That(draftView.localPoolDragPreview.gameObject.activeInHierarchy, Is.EqualTo(draft.repeatable));
                draft.available = draft.available.Skip(1).ToArray();
            }
            Assert.That(draftView.source.homeTeamName.text, Is.EqualTo("Public Home"));
            var pick = new OnlineDraftCard
            {
                id = picks.First(card => !card.goalkeeper).id,
                name = "Public pick from a different catalog",
                country = "Scotland",
                pace = 6
            };
            draft.home[1] = pick;
            Assert.That(OnlineSpectatorPregameWire.TryEncode(matchId, 5, setup, null, draft, out payload), Is.True);
            Publish(payload);
            yield return null;
            yield return null;
            Assert.That(draftView.freeDraftDragPreview.gameObject.activeSelf, Is.False);
            Assert.That(draftView.localPoolDragPreview.gameObject.activeSelf, Is.False);
            Assert.That(draftView.homeSlots[1].GetComponentsInChildren<TMPro.TMP_Text>(true)
                .Any(label => label.text.Contains(pick.name)), Is.True);
        }

        room.homeStats.totalGoals = 2;
        room.half = 2;
        room.regulationSeconds = 120;
        room.homeScorers = new[] { new MatchManager.GoalEvent { scorer = "Published scorer", minute = 48 } };
        if (late) data.gameSettings.homeKit = "kit-absent-from-viewer";
        Assert.That(OnlineSpectatorRoomWire.TryEncode(room, data.gameSettings, 6, out var roomPayload), Is.True);
        Publish(roomPayload);
        yield return WaitForScene("Room");
        var startup = Object.FindAnyObjectByType<OnlineRoomStartup>();
        float deadline = Time.realtimeSinceStartup + 15f;
        while (startup.Board == null && startup.Failure == null && Time.realtimeSinceStartup < deadline)
            yield return null;
        yield return null;
        Assert.That(startup.Board, Is.Not.Null, startup.Failure ?? "Room startup timed out");
        var board = startup.Board;
        AssertDecisionPanelHidden(board);
        if (late)
            Assert.That(board.match.gameData.gameSettings.homeKit, Is.EqualTo(OnlineModeMenu.HostDefaults().homeKit));
        Assert.That(board.controls, Is.Null);
        Assert.That(board.match.IsGameplayInputBlocked, Is.True);
        Assert.That(OnlineRoomSession.Current.AuthoritySavePath, Is.Null);
        Assert.That(app.HasExplicitSaveContext, Is.False);
        Assert.That(board.match.gameData.stats.homeTeamStats.totalGoals, Is.EqualTo(2));
        Assert.That(board.match.currentHalf, Is.EqualTo(2));
        Assert.That(board.match.OnlineRegulationSeconds, Is.EqualTo(120));
        Assert.That(board.match.homeScorers.Single().scorer, Is.EqualTo("Published scorer"));
        var player = board.tokens.First(token => token.currentHex != null);
        Physics.SyncTransforms();
        Assert.That(board.boardInput.PresentHover(new Ray(player.transform.position + 10f * Vector3.up, Vector3.down), true), Is.SameAs(player));
        Assert.That(board.boardInput.TryKey(KeyCode.Space), Is.True);
        Assert.That(RoomInspectionCard.Instance.IsOpen, Is.True);
        Assert.That(board.boardInput.TryKey(KeyCode.R), Is.False);
        Assert.That(board.boardInput.TryToken(player), Is.False);
        RoomInspectionCard.Instance.Close();

        AssertPreviewInspection(board, board.match.matchStatsUI, player);
        var input = Object.FindAnyObjectByType<GameInputManager>();
        input.SetLineupHoverToken(player);
        Assert.That(board.boardInput.TryKey(KeyCode.Space, new Vector2(-100, -100)), Is.True);
        Assert.That(RoomInspectionCard.Instance.LockedPlayer, Is.SameAs(player));
        RoomInspectionCard.Instance.Close();
        input.SetLineupHoverToken(null);

        var destination = board.cells.First(hex => hex != null && !hex.isOutOfBounds && hex.occupyingToken == null);
        var instructionText = board.instructionMonitor.instructionText;
        var awayPalette = TokenKitCatalog.GetInstructionPalette(
            TokenKitCatalog.ResolveStyle(board.match.gameData.gameSettings.awayKit));
        long phaseSequence = 20;
        foreach (var (phase, reason) in new[]
        {
            ("Movement phase", "PaceAvailable"), ("High pass", "ReachOverlayAttacker"),
            ("Long ball", "longPass"), ("Final third", "PaceAvailable"), ("Goal kick", "PaceAvailable"),
            ("Penalty kick", "FreeKickSelectedMoveHover"), ("Corner", "passTargetCommitted"), ("Throw-in", "passTarget")
        })
        {
            room.instruction = new OnlineInstructionObservation { text = phase, owner = "Away" };
            room.hexPreviews = new[] { new OnlineHexPreview { x = destination.coordinates.x, z = destination.coordinates.z,
                reason = reason, height = destination.transform.position.y } };
            room.finalThirdLabelSide = phase == "Final third" ? 1 : 0;
            room.finalThirdLabelHome = false;
            Assert.That(OnlineSpectatorRoomWire.TryEncode(room, data.gameSettings, phaseSequence++, out roomPayload), Is.True);
            Publish(roomPayload);
            yield return null;
            yield return null;
            Assert.That(instructionText.text, Is.EqualTo(phase));
            Assert.That(instructionText.color, Is.EqualTo(awayPalette.Secondary));
            Assert.That(destination.HighlightReason, Is.EqualTo(reason), phase);
        }
        room.isSharedPaused = true;
        Assert.That(OnlineSpectatorRoomWire.TryEncode(room, data.gameSettings, phaseSequence, out roomPayload), Is.True);
        Publish(roomPayload);
        yield return null;
        yield return null;
        Assert.That(instructionText.text, Is.EqualTo("Match paused"));
        Assert.That(destination.HighlightReason, Is.Null.Or.EqualTo("hover"));
        room.isSharedPaused = false;
        room.hexPreviews = null;

        room.rollPanel = roll;
        Assert.That(OnlineSpectatorRoomWire.TryEncode(room, data.gameSettings, 37, out roomPayload), Is.True);
        Publish(roomPayload);
        yield return null;
        yield return null;
        var stoppage = Object.FindAnyObjectByType<StoppageActionsPanelController>(FindObjectsInactive.Include);
        Assert.That(stoppage.visuals.activeInHierarchy && stoppage.die.IsAnimating, Is.True);
        Assert.That(stoppage.footer.text, Is.EqualTo("Press [R] to roll"));
        Assert.That(stoppage.title.text, Is.EqualTo("STOPPAGE ACTIONS"));
        AssertDecisionPanelHidden(board);
        roll.dice[0] = 4;
        roll.diceAnimating[0] = false;
        Assert.That(OnlineSpectatorRoomWire.TryEncode(room, data.gameSettings, 38, out roomPayload), Is.True);
        Publish(roomPayload);
        yield return null;
        yield return null;
        Assert.That(stoppage.die.DisplayedRoll, Is.EqualTo(4));

        room.rollPanel = null;
        room.coin = new OnlineCoinTossSnapshot { purpose = nameof(CoinTossPurpose.ExtraTime), stage = "away", homeRoll = 3 };
        Assert.That(OnlineSpectatorRoomWire.TryEncode(room, data.gameSettings, 39, out roomPayload), Is.True);
        Publish(roomPayload);
        yield return null;
        yield return null;
        var coin = board.match.coinTossPanel;
        Assert.That(coin.dicePanel.visuals.activeInHierarchy, Is.True);
        Assert.That(coin.dicePanel.homeDie.DisplayedRoll, Is.EqualTo(3));
        Assert.That(coin.dicePanel.awayDie.IsAnimating, Is.True);

        room.coin = null;
        room.isSharedPaused = true;
        room.homeStats.totalGoals = 3;
        var stats = board.match.matchStatsUI;
        var expanded = typeof(MatchStatsUI).GetField("isExpanded", members);
        bool wasExpanded = (bool)expanded.GetValue(stats);
        stats.toggleButton.onClick.Invoke();
        Assert.That((bool)expanded.GetValue(stats), Is.EqualTo(!wasExpanded));
        Assert.That(OnlineSpectatorRoomWire.TryEncode(room, data.gameSettings, 40, out roomPayload), Is.True);
        Publish(roomPayload);
        yield return null;
        yield return null;
        var pauseMenu = Object.FindAnyObjectByType<PauseMenuManager>();
        Assert.That(pauseMenu.pausePanel.activeInHierarchy, Is.True);
        Assert.That(pauseMenu.resumeButton.IsInteractable(), Is.False);
        Assert.That(board.match.gameData.stats.homeTeamStats.totalGoals, Is.EqualTo(3));
        if (checkVolume) yield return AssertLocalVolumeSliders(pauseMenu, board);
        var pauseRules = pauseMenu.pausePanel.GetComponentInChildren<RulesViewerOpener>();
        Assert.That(pauseRules, Is.Not.Null);
        pauseRules.OpenRules();
        Assert.That(RulesViewer.IsOpen, Is.True);
        Object.FindAnyObjectByType<RulesViewer>(FindObjectsInactive.Include).Close();
        Assert.That(pauseMenu.pausePanel.activeInHierarchy, Is.True);
        stats.toggleButton.onClick.Invoke();
        Assert.That((bool)expanded.GetValue(stats), Is.EqualTo(wasExpanded));
        Assert.That(board.match.gameData.stats.homeTeamStats.totalGoals, Is.EqualTo(3));
        pauseMenu.backToMainMenuButton.onClick.Invoke();
        yield return WaitForScene(OnlineModeMenu.SceneName);
        Assert.That(OnlineRoomSession.Current, Is.Null);

        void SetViewer(string property, object value) =>
            typeof(OnlineFrontendSession).GetProperty(property, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(viewer, value);
    }

    private static IEnumerator WaitForScene(string name)
    {
        float deadline = Time.realtimeSinceStartup + 15;
        while (SceneManager.GetActiveScene().name != name && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(name));
        yield return null;
        yield return null;
    }
}
