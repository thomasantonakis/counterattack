using System.Collections;
using System.Linq;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class OnlineFullRoomSceneFixture
{
    public IEnumerator RunNativeShootoutOrder()
    {
        InitializeFixture();
        SuppressLegacyRoomRunner();
        var data = Data(16, false);
        var protocol = NativePresentationProtocol();
        yield return LoadNativeRoom(data, false, protocol.MatchId);
        var board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var authority = new OnlineGroundPassAuthority(board.match, protocol);
        pause = new OnlineSharedPause(protocol, board.match);
        var manager = board.match.OnlineShootoutManager;
        board.match.gameData.penaltyShootoutSetup = new PenaltyShootoutSetup { homeTakesFirstPenalty = true };
        manager.ShowOrderSelection();
        Assert.That(manager.OnlineOrderSelection, Is.True);

        OnlineGroundPassState Publish()
        {
            var snapshot = pause.Capture(authority);
            board.Display(snapshot, "host");
            return snapshot;
        }
        OnlineCommandStatus Home(string action)
        {
            var command = new OnlineMatchCommand(protocol.MatchId, pause.LastAcceptedSequence(OnlineTeam.Home) + 1,
                pause.Revision, "shootout-order", action);
            return pause.Submit("h", command).Status;
        }

        ConfigureFixtureTeam(board, OnlineTeam.Away);
        string awayAction = null;
        board.controls.Requested += message =>
        {
            awayAction = message.actionId;
            var receipt = pause.Submit("a", message.ToCommand());
            Assert.That(receipt.Status, Is.EqualTo(OnlineCommandStatus.Accepted));
            board.controls.Reply(new OnlineGroundPassMessage { status = receipt.Status.ToString() });
            Publish();
        };
        var opened = Publish();
        var panel = Object.FindAnyObjectByType<PenaltyShootoutOrderPanelView>();
        Assert.That(panel, Is.Not.Null);
        yield return null;
        DragShootoutRow(panel, home: true);
        Assert.That(awayAction, Is.Null, "The Away manager cannot reorder Home");

        var homeRows = panel.GetRows(true);
        string homeSwap = $"shootout.swap:{homeRows[0].Token.jerseyNumber}:{homeRows[1].Token.jerseyNumber}";
        Assert.That(Home(homeSwap), Is.EqualTo(OnlineCommandStatus.Accepted));
        Assert.That(Home("shootout.ready"), Is.EqualTo(OnlineCommandStatus.Accepted));
        Assert.That(Home(homeSwap), Is.EqualTo(OnlineCommandStatus.IllegalAction));
        var homeConfirmed = Publish();
        Assert.That(homeConfirmed.shootout.homeOrder[0], Is.EqualTo(opened.shootout.homeOrder[1]));
        Assert.That(panel.gameObject.activeInHierarchy, Is.True);
        Assert.That(panel.startButton.interactable, Is.True);
        Assert.That(manager.isActive, Is.False);

        // Away can finish a drag begun before Home's reorder and confirmation arrived.
        board.Display(opened, "host");
        DragShootoutRow(panel, home: false);
        Assert.That(awayAction, Does.StartWith("shootout.swap:"));
        var awayEdited = Publish();
        Assert.That(awayEdited.shootout.awayOrder[0], Is.EqualTo(opened.shootout.awayOrder[1]));
        Assert.That(awayEdited.shootout.homeReady, Is.True, "Editing Away preserves the Home confirmation");
        Assert.That(awayEdited.shootout.awayReady, Is.False);
        Assert.That(manager.isActive, Is.False);
        panel.startButton.onClick.Invoke();
        var started = Publish();
        Assert.That(awayAction, Is.EqualTo("shootout.ready"));
        Assert.That(started.shootout.homeReady && started.shootout.awayReady, Is.True);
        Assert.That(started.shootout.active, Is.True);
        Assert.That(panel.gameObject.activeSelf, Is.False);

        pause.Dispose();
        pause = null;
        yield return LoadPresentationGuest(data, protocol.MatchId, nativeRoom: true);
        board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        ConfigureFixtureTeam(board, OnlineTeam.Home);
        var replica = new OnlineGroundPassReplica(protocol.MatchId, board.tokens.Select(OnlineRollPublication.ActorId), OnlineFullRoomBootstrap.Catalog);
        string guestAction = null;
        board.controls.Requested += message => guestAction = message.actionId;
        ApplyPublication(replica, board, opened);
        panel = Object.FindAnyObjectByType<PenaltyShootoutOrderPanelView>();
        Assert.That(panel, Is.Not.Null);
        yield return null;
        DragShootoutRow(panel, home: true);
        Assert.That(guestAction, Is.EqualTo(homeSwap));
        board.controls.Reply(new OnlineGroundPassMessage { status = "Accepted" });
        panel.startButton.onClick.Invoke();
        Assert.That(guestAction, Is.EqualTo("shootout.ready"));
        board.controls.Reply(new OnlineGroundPassMessage { status = "Accepted" });

        ApplyPublication(replica, board, homeConfirmed);
        Assert.That(panel.homeHeaderText.text, Does.EndWith("Confirmed"));
        Assert.That(panel.startButton.interactable, Is.False);
        guestAction = null;
        DragShootoutRow(panel, home: true);
        Assert.That(guestAction, Is.Null, "A confirmed order is locked on its owner's screen");
        ApplyPublication(replica, board, awayEdited);
        Assert.That(OnlineRollPublication.ActorId(panel.GetRows(false)[0].Token), Is.EqualTo(awayEdited.shootout.awayOrder[0]));
        Assert.That(panel.gameObject.activeInHierarchy, Is.True);
        ApplyPublication(replica, board, started);
        Assert.That(panel.gameObject.activeSelf, Is.False);
    }

    public IEnumerator RunNativeShootoutRollsAndPause(bool homePauses)
        => RunNativeShootoutRollsAndPause(homePauses, guestCheck: null);

    private IEnumerator RunNativeShootoutRollsAndPause(bool homePauses, string guestCheck, bool rightGoal = false)
    {
        InitializeFixture();
        SuppressLegacyRoomRunner();
        var data = Data(16, false);
        var protocol = NativePresentationProtocol();
        yield return LoadNativeRoom(data, false, protocol.MatchId);
        var board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var authority = new OnlineGroundPassAuthority(board.match, protocol);
        pause = new OnlineSharedPause(protocol, board.match);
        var manager = board.match.OnlineShootoutManager;
        board.match.gameData.penaltyShootoutSetup = new PenaltyShootoutSetup { homeTakesFirstPenalty = true, useRightGoal = rightGoal };
        manager.ShowOrderSelection();
        bool checkCamera = guestCheck == "camera";
        var camera = board.boardCamera;
        Vector3 setupPosition = camera ? camera.transform.position : Vector3.zero;
        if (checkCamera)
        {
            Assert.That(camera, Is.Not.Null);
            AssertShootoutLineup(board);
        }


        OnlineCommandStatus Control(bool home, string action)
        {
            var team = home ? OnlineTeam.Home : OnlineTeam.Away;
            var command = new OnlineMatchCommand(protocol.MatchId, pause.LastAcceptedSequence(team) + 1,
                pause.Revision, action.StartsWith("shootout.") ? "shootout-order" : "shared-pause", action);
            return pause.Submit(home ? "h" : "a", command).Status;
        }

        Assert.That(Control(true, "shootout.ready"), Is.EqualTo(OnlineCommandStatus.Accepted));
        if (checkCamera)
        {
            yield return null;
            AssertShootoutLineup(board);
            Assert.That(camera.transform.position, Is.EqualTo(setupPosition));
        }
        Assert.That(Control(false, "shootout.ready"), Is.EqualTo(OnlineCommandStatus.Accepted));
        Time.timeScale = 8f;
        var observing = new OnlineGroundPassReplica(protocol.MatchId, board.tokens.Select(OnlineRollPublication.ActorId), OnlineFullRoomBootstrap.Catalog);
        float deadline = Time.realtimeSinceStartup + 15f;
        while (!board.match.shotManager.isWaitingForShotRoll && Time.realtimeSinceStartup < deadline)
        {
            var staging = pause.Capture(authority);
            Assert.That(observing.Apply(staging), Is.True, $"Guest accepts shootout staging frame {staging.publicationSequence}");
            yield return null;
        }
        if (checkCamera)
        {
            yield return null;
            AssertShootoutKickFrame(board, camera);
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            yield return null;
            Assert.That(camera.transform.position, Is.EqualTo(position));
            Assert.That(camera.transform.rotation, Is.EqualTo(rotation));
        }
        var shooter = pause.Capture(authority);
        Assert.That(shooter.legalActions, Does.Contain(OnlineGroundPassAuthority.ShotRollAction));
        Assert.That(shooter.rollPanel, Is.Not.Null);
        Assert.That(Control(homePauses, OnlineSharedPause.RequestAction), Is.EqualTo(OnlineCommandStatus.Accepted));
        var paused = pause.Capture(authority);
        Assert.That(paused.keeperActionBlocked, Is.False, "The waiting goalkeeper does not need an emergency keeper action during a shootout");
        Assert.That(Control(!homePauses, OnlineSharedPause.ResumeAction), Is.EqualTo(OnlineCommandStatus.WrongTeam));
        Assert.That(Control(homePauses, OnlineSharedPause.ResumeAction), Is.EqualTo(OnlineCommandStatus.Accepted));

        manager.currentShooter.shooting = 5;
        manager.currentDefendingGoalkeeper.saving = 5;
        var shot = board.match.shotManager;
        yield return shot.StartShotRoll(new RollInputOverride { hasOverride = true, roll = 4 });
        deadline = Time.realtimeSinceStartup + 10f;
        while (!shot.isWaitingForGKDiceRoll && Time.realtimeSinceStartup < deadline) yield return null;
        var save = pause.Capture(authority);
        Assert.That(save.legalActions, Does.Contain(OnlineGroundPassAuthority.ShotSaveAction));
        Assert.That(save.rollPanel, Is.Not.Null);
        Assert.That(save.rollPanel.labels, Has.Some.Contains("goalkeeper").IgnoreCase);

        for (int seed = 0; seed < 10000; seed++)
        {
            Random.InitState(seed);
            var dice = board.match.helperFunctions.DiceRoll();
            if (dice._roll != 2 || dice._isJackPot) continue;
            Random.InitState(seed);
            break;
        }
        var saveCommand = new OnlineMatchCommand(protocol.MatchId, protocol.LastAcceptedSequence(OnlineTeam.Away) + 1,
            save.revision, save.decisionId, OnlineGroundPassAuthority.ShotSaveAction);
        Assert.That(authority.Submit("a", saveCommand).Status, Is.EqualTo(OnlineCommandStatus.Accepted));
        var result = pause.Capture(authority);
        Assert.That(result.rollPanel?.resultId, Is.GreaterThan(0));
        Assert.That(Control(homePauses, OnlineSharedPause.RequestAction), Is.EqualTo(OnlineCommandStatus.Accepted));
        var pausedResult = pause.Capture(authority);
        Assert.That(pausedResult.rollPanel.resultId, Is.EqualTo(result.rollPanel.resultId));
        Assert.That(Control(homePauses, OnlineSharedPause.ResumeAction), Is.EqualTo(OnlineCommandStatus.Accepted));
        if (checkCamera)
            yield return AssertShootoutHeldByResult(manager, board.tokens, camera);

        string acknowledge = $"roll.dismiss:{result.rollPanel.resultId}";
        Assert.That(Control(true, acknowledge), Is.EqualTo(OnlineCommandStatus.Accepted));
        Assert.That(pause.Capture(authority).rollPanel?.resultId, Is.EqualTo(result.rollPanel.resultId));
        Assert.That(Control(false, acknowledge), Is.EqualTo(OnlineCommandStatus.Accepted));
        var betweenKicks = pause.Capture(authority);
        deadline = Time.realtimeSinceStartup + 15f;
        while (!shot.isWaitingForShotRoll && Time.realtimeSinceStartup < deadline)
        {
            var next = pause.Capture(authority);
            Assert.That(observing.Apply(next), Is.True, $"Guest accepts shootout transition frame {next.publicationSequence}");
            yield return null;
        }
        Assert.That(manager.homeAttempts, Is.EqualTo(1));
        Assert.That(shot.isWaitingForShotRoll && !manager.currentShooter.isHomeTeam, Is.True);
        var nextShooter = pause.Capture(authority);
        shot.StartCoroutine(shot.StartShotRoll(new RollInputOverride { hasOverride = true, roll = 1 }));
        deadline = Time.realtimeSinceStartup + 15f;
        while (!shot.isWaitingForShotRoll && Time.realtimeSinceStartup < deadline)
        {
            var next = pause.Capture(authority);
            Assert.That(observing.Apply(next), Is.True, $"Guest accepts the missed kick and restaging frame {next.publicationSequence}");
            if (next.rollPanel?.resultId > 0)
            {
                string dismiss = $"roll.dismiss:{next.rollPanel.resultId}";
                Assert.That(Control(true, dismiss), Is.EqualTo(OnlineCommandStatus.Accepted));
                Assert.That(Control(false, dismiss), Is.EqualTo(OnlineCommandStatus.Accepted));
            }
            yield return null;
        }
        Assert.That(manager.awayAttempts, Is.EqualTo(1));
        Assert.That(shot.isWaitingForShotRoll && manager.currentShooter.isHomeTeam, Is.True);
        if (checkCamera && rightGoal)
        {
            // Home already leads 1–0. Two more Home goals and two Away misses end it.
            Assert.That(manager.homeShootoutScore, Is.EqualTo(1));
            for (int kick = 0; kick < 4; kick++)
            {
                bool homeKick = manager.currentShooter.isHomeTeam;
                shot.StartCoroutine(shot.StartShotRoll(new RollInputOverride
                {
                    hasOverride = true, roll = homeKick ? 6 : 1, isJackpot = homeKick
                }));
                if (homeKick)
                {
                    deadline = Time.realtimeSinceStartup + 10f;
                    while (!shot.isWaitingForGKDiceRoll && Time.realtimeSinceStartup < deadline) yield return null;
                    Assert.That(shot.isWaitingForGKDiceRoll, Is.True);
                    for (int seed = 0; seed < 10000; seed++)
                    {
                        Random.InitState(seed);
                        var dice = board.match.helperFunctions.DiceRoll();
                        if (dice._roll != 1 || dice._isJackPot) continue;
                        Random.InitState(seed);
                        break;
                    }
                    var keeper = pause.Capture(authority);
                    var command = new OnlineMatchCommand(protocol.MatchId, protocol.LastAcceptedSequence(OnlineTeam.Away) + 1,
                        keeper.revision, keeper.decisionId, OnlineGroundPassAuthority.ShotSaveAction);
                    Assert.That(authority.Submit("a", command).Status, Is.EqualTo(OnlineCommandStatus.Accepted));
                }

                OnlineGroundPassState settled;
                deadline = Time.realtimeSinceStartup + 10f;
                do
                {
                    settled = pause.Capture(authority);
                    if (settled.rollPanel?.resultId > 0) break;
                    yield return null;
                } while (Time.realtimeSinceStartup < deadline);
                Assert.That(settled.rollPanel?.resultId, Is.GreaterThan(0));
                if (kick == 3)
                {
                    yield return AssertShootoutHeldByResult(manager, board.tokens, camera);
                    Assert.That(manager.homeShootoutScore, Is.EqualTo(3));
                }

                string dismiss = $"roll.dismiss:{settled.rollPanel.resultId}";
                Assert.That(Control(true, dismiss), Is.EqualTo(OnlineCommandStatus.Accepted));
                Assert.That(Control(false, dismiss), Is.EqualTo(OnlineCommandStatus.Accepted));
                deadline = Time.realtimeSinceStartup + 15f;
                while (!manager.isComplete && !shot.isWaitingForShotRoll && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(kick == 3 ? manager.isComplete : shot.isWaitingForShotRoll, Is.True);
            }
            Assert.That(manager.winnerIsHome, Is.True);
            Assert.That(DuelResolutionPanelController.IsVisible, Is.False);
        }
        pause.Dispose();
        pause = null;
        Time.timeScale = 1f;

        yield return LoadPresentationGuest(data, protocol.MatchId, nativeRoom: true);
        board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        ConfigureFixtureTeam(board, guestCheck == null ? OnlineTeam.Home : OnlineTeam.Away);
        var replica = new OnlineGroundPassReplica(protocol.MatchId, board.tokens.Select(OnlineRollPublication.ActorId), OnlineFullRoomBootstrap.Catalog);
        if (guestCheck == "portraits")
        {
            VerifyGuestShootoutPortraits(replica, board, shooter, save, nextShooter);
            yield break;
        }
        if (guestCheck == "camera")
        {
            foreach (var snapshot in new[] { shooter, save, nextShooter })
            {
                ApplyPublication(replica, board, snapshot);
                yield return null;
                AssertShootoutKickFrame(board, board.boardCamera);
            }
            yield break;
        }
        foreach (var snapshot in new[] { shooter, paused, save, result, pausedResult })
        {
            ApplyPublication(replica, board, snapshot);
            yield return null;
            var duel = Object.FindAnyObjectByType<DuelResolutionPanelController>();
            Assert.That(duel.visuals.activeInHierarchy, Is.True);
            Assert.That(duel.visuals.GetComponent<CanvasGroup>().alpha, Is.EqualTo(snapshot.isSharedPaused ? 0 : 1));
            if (!snapshot.isSharedPaused)
                Assert.That(duel.visuals.GetComponentsInChildren<DuelDieView>().Any(die => die.IsAnimating),
                    Is.EqualTo(snapshot.rollPanel.resultId == 0));
        }
    }

    private static void DragShootoutRow(PenaltyShootoutOrderPanelView panel, bool home)
    {
        var rows = panel.GetRows(home);
        var canvas = panel.GetComponentInParent<Canvas>();
        var eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 Center(PenaltyShootoutOrderRowView row)
        {
            var rect = (RectTransform)row.transform;
            return RectTransformUtility.WorldToScreenPoint(eventCamera, rect.TransformPoint(rect.rect.center));
        }

        Canvas.ForceUpdateCanvases();
        Assert.That(EventSystem.current, Is.Not.Null);
        var pointer = new PointerEventData(EventSystem.current) { position = Center(rows[0]) };
        int sibling = rows[0].transform.GetSiblingIndex();
        rows[0].OnBeginDrag(pointer);
        pointer.position = Center(rows[1]);
        rows[0].OnDrag(pointer);
        rows[0].OnEndDrag(pointer);
        Assert.That(rows[0].transform.GetSiblingIndex(), Is.EqualTo(sibling));
    }
}
