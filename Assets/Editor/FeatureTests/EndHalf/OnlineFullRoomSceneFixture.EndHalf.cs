using UnityEngine.EventSystems;
using System.Collections;
using System.Linq;
using System.Reflection;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;

public sealed partial class OnlineFullRoomSceneFixture
{
    private IEnumerator RunEndHalf(OnlineGroundPassBoard board, OnlineMatchProtocol protocol,
        int half, bool home, string reply)
    {
        var match = board.match;
        var settings = match.gameData.gameSettings;
        settings.numberOfHalfs = 2;
        settings.halfDuration = 45;
        settings.tiebreaker = reply == "penalties" ? "Penalties" : reply == "full" ? "None" : "Extra Time";
        match.currentHalf = half;
        match.teamInAttack = home ? MatchManager.TeamInAttack.Home : MatchManager.TeamInAttack.Away;
        typeof(KickoffManager).GetMethod("DeactivateSetup", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(match.kickoffManager, null);
        match.currentState = MatchManager.GameState.BallControl;
        match.RefreshAvailableActionsForCurrentState();
        var authority = new OnlineGroundPassAuthority(match, protocol);
        Assert.That(match.CanOfferEndHalf(), Is.False);
        match.isHalfExpired = true;
        Assert.That(match.CanOfferEndHalf(), Is.False);
        match.extraActionsDetermined = true;
        match.extraActionsTotal = match.extraActionsRemaining = 3;
        match.movementPhaseManager.isActivated = true;
        Assert.That(match.CanOfferEndHalf(), Is.False);
        match.movementPhaseManager.isActivated = false;
        match.penaltyKickManager.isActivated = true;
        Assert.That(match.CanOfferEndHalf(), Is.False);
        match.penaltyKickManager.isActivated = false;

        var before = pause.Capture(authority);
        var clock = match.GetClockDisplayText();
        var attack = home ? OnlineTeam.Home : OnlineTeam.Away;
        var defence = home ? OnlineTeam.Away : OnlineTeam.Home;
        OnlineMatchCommand Command(OnlineGroundPassState state, OnlineTeam side, KeyCode key) =>
            new OnlineMatchCommand(state.matchId, protocol.LastAcceptedSequence(side) + 1,
                state.revision, state.decisionId, OnlineBoardActionPicker.Key(state, key));

        Assert.That(before.legalActions, Does.Contain("stoppage.offer"), before.stage);
        Assert.That(authority.Submit(home ? "h" : "a", Command(before, attack, KeyCode.O)).Status,
            Is.EqualTo(OnlineCommandStatus.Accepted));
        var pending = pause.Capture(authority);
        Assert.That(pending.owner, Is.EqualTo(defence.ToString()));
        Assert.That(pending.legalActions, Is.EquivalentTo(new[] { "stoppage.accept", "stoppage.refuse" }));
        Assert.That(match.CanCreateRuntimeSnapshot(out var reason), Is.False);
        Assert.That(reason, Does.Contain("end-half"));
        Assert.That(authority.Submit(home ? "h" : "a", Command(pending, attack, KeyCode.Return)).Status,
            Is.EqualTo(OnlineCommandStatus.WrongTeam));
        if (reply is "drag" or "preview")
        {
            board.localTeam = defence;
            board.controls.Configure(defence);
        }
        board.Display(pending, "End half");
        Assert.That(Object.FindAnyObjectByType<EndHalfPanel>(), Is.Not.Null);
        if (reply is "drag" or "preview")
        {
            yield return null;
            yield return null;
            CheckCardDrag(Object.FindAnyObjectByType<EndHalfPanel>());
        }
        if (reply == "preview")
        {
            void Respond(OnlineGroundPassMessage message)
            {
                var command = message.ToCommand();
                reply = command.ActionId == "stoppage.accept" ? "full" : "refuse";
                Assert.That(authority.Submit(home ? "a" : "h", command).Status, Is.EqualTo(OnlineCommandStatus.Accepted));
                board.controls.Reply(new OnlineGroundPassMessage{status="Accepted"});
            }
            board.controls.Requested += Respond;
            try
            {
                Debug.Log("EndHalf preview ready for manual drag");
                var start = Time.realtimeSinceStartup;
                int last = 10;
                while (match.EndHalfPending)
                {
                    yield return null;
                    int left = Mathf.Max(0, 10 - (int)((Time.realtimeSinceStartup-start)/12));
                    if (left == last) continue;
                    match.AdvanceOnlineAuthorityTime(1);
                    last = left;
                    if (left == 0) reply = "timeout";
                    else board.Display(pause.Capture(authority), "Inspect end-half offer");
                }
            }
            finally { board.controls.Requested -= Respond; }
        }
        else
        {
            if (reply == "drag") reply = "refuse";
            match.AdvanceOnlineAuthorityTime(9.9f);
            Assert.That(match.EndHalfPending, Is.True);
            if (reply == "timeout") match.AdvanceOnlineAuthorityTime(0.11f);
            else
            {
                var key = reply == "refuse" ? KeyCode.Escape : KeyCode.Return;
                Assert.That(authority.Submit(home ? "a" : "h", Command(pause.Capture(authority), defence, key)).Status,
                    Is.EqualTo(OnlineCommandStatus.Accepted));
            }
        }
        Assert.That(match.EndHalfPending, Is.False);
        if (reply is "timeout" or "refuse")
        {
            Assert.That(match.extraActionsRemaining, Is.EqualTo(3));
            Assert.That(match.GetClockDisplayText(), Is.EqualTo(clock));
            Assert.That(pause.Capture(authority).legalActions,
                Is.EquivalentTo(before.legalActions.Except(new[] { "stoppage.offer" })));
            match.RecordResolvedAction(MatchManager.MatchActionKind.StandardPass);
            Assert.That(match.CanOfferEndHalf(), Is.True);
        }
        else if (reply == "full" || half == 4) Assert.That(match.OnlineMatchComplete, Is.True);
        else Assert.That(match.OnlineBetweenHalves, Is.True);
        yield break;
    }

    private static void CheckCardDrag(EndHalfPanel panel)
    {
        var card = (RectTransform)panel.transform.GetChild(0);
        var stats = (RectTransform)Object.FindAnyObjectByType<MatchStatsUI>().transform;
        var canvas = card.GetComponentInParent<Canvas>().rootCanvas;
        var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 ScreenPoint(Vector3 world) => RectTransformUtility.WorldToScreenPoint(cam, world);
        var center = ScreenPoint(card.position);
        var corners = new Vector3[4];
        stats.GetWorldCorners(corners);
        var limit = ScreenPoint(corners[0]).x;

        PointerEventData Press(Vector2 point)
        {
            var pointer = new PointerEventData(EventSystem.current) { position = point, pressPosition = point };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits.Count, Is.Positive);
            pointer.pointerPressRaycast = hits[0];
            pointer.pointerDrag = ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject);
            ExecuteEvents.Execute(pointer.pointerDrag, pointer, ExecuteEvents.initializePotentialDrag);
            return pointer;
        }

        foreach (var button in panel.GetComponentsInChildren<UnityEngine.UI.Button>())
        {
            var rect = (RectTransform)button.transform;
            var press = Press(ScreenPoint(rect.TransformPoint(rect.rect.center)));
            Assert.That(press.pointerPressRaycast.gameObject.GetComponentInParent<UnityEngine.UI.Button>(), Is.EqualTo(button));
            Assert.That(press.pointerDrag, Is.Null, button.name);
        }
        Assert.That(Press(new Vector2(5, 5)).pointerDrag, Is.Null, "Backdrop");
        foreach (var point in new [] {Vector2.zero, Vector2.up * .32f, Vector2.down * .4f,
            Vector2.left * .49f, Vector2.right * .49f})
        {
            var press = Press(ScreenPoint(card.TransformPoint(Vector2.Scale(point, card.rect.size))));
            Assert.That(press.pointerDrag, Is.EqualTo(panel.gameObject), point.ToString());
            press.position += new Vector2(12, 12);
            ExecuteEvents.Execute(press.pointerDrag, press, ExecuteEvents.beginDragHandler);
            ExecuteEvents.Execute(press.pointerDrag, press, ExecuteEvents.dragHandler);
            Assert.That(Vector2.Distance(ScreenPoint(card.position), center + new Vector2(12, 12)), Is.LessThan(1f));
            foreach (var direction in new [] {Vector2.left, Vector2.right, Vector2.down, Vector2.up, Vector2.zero})
            {
                press.position = press.pressPosition + direction * 2 * Mathf.Max(Screen.width, Screen.height);
                ExecuteEvents.Execute(press.pointerDrag, press, ExecuteEvents.dragHandler);
                card.GetWorldCorners(corners);
                var min = ScreenPoint(corners[0]);
                var max = ScreenPoint(corners[2]);
                Assert.That(min.x, Is.GreaterThanOrEqualTo(-1f));
                Assert.That(min.y, Is.GreaterThanOrEqualTo(-1f));
                Assert.That(max.x, Is.LessThanOrEqualTo(limit + 1f));
                Assert.That(max.y, Is.LessThanOrEqualTo(Screen.height + 1f));
                if (direction == Vector2.left) Assert.That(min.x, Is.EqualTo(0).Within(1));
                if (direction == Vector2.right) Assert.That(max.x, Is.EqualTo(limit).Within(1));
                if (direction == Vector2.down) Assert.That(min.y, Is.EqualTo(0).Within(1));
                if (direction == Vector2.up) Assert.That(max.y, Is.EqualTo(Screen.height).Within(1));
            }
        }
    }
}
