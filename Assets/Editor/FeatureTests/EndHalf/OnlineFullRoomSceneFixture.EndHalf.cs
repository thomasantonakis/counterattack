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
        board.Display(pending, "End half");
        Assert.That(Object.FindAnyObjectByType<EndHalfPanel>(), Is.Not.Null);
        match.AdvanceOnlineAuthorityTime(9.9f);
        Assert.That(match.EndHalfPending, Is.True);
        if (reply == "timeout") match.AdvanceOnlineAuthorityTime(0.11f);
        else
        {
            var key = reply == "refuse" ? KeyCode.Escape : KeyCode.Return;
            Assert.That(authority.Submit(home ? "a" : "h", Command(pause.Capture(authority), defence, key)).Status,
                Is.EqualTo(OnlineCommandStatus.Accepted));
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
}
