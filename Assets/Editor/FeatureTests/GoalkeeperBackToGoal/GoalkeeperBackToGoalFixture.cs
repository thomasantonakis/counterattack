using System.Collections;
using System.Linq;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    private const string BackToGoalText = "Press [G] to put them back in the middle of the goal line";

    /// <summary>[G] at a corner or a free kick puts the defending goalkeeper in the middle of the goal line, if it is free.</summary>
    public IEnumerator RunGoalkeeperBackToGoal(int side, bool corner, bool beforeTheKick, string branch)
    {
        Board(side);
        var free = match.freeKickManager;
        Subscribe(free);
        var middle = Hex(18 * side);
        if (branch == "team-mate") Place(defender, middle);
        if (branch == "opponent") Place(homeGK, middle);
        if (branch == "there") Place(awayGK, middle);
        free.StartFreeKickPreparation(corner ? Hex(18 * side, 12) : null);
        if (corner) input.TryExecuteSyntheticHexClick(attacker.currentHex, "Goalkeeper back to goal test", out _);
        else LegacyKey("X");

        var step = beforeTheKick ? MatchManager.GameState.FreeKickDefGK2 : MatchManager.GameState.FreeKickDefGK1;
        yield return NativeFreeKickState(MatchManager.GameState.FreeKickAttGK);
        while (match.currentState != step)
        {
            // Only the defending goalkeeper's own two moves have this key.
            var phase = match.currentState;
            var home = homeGK.currentHex;
            var away = awayGK.currentHex;
            if (phase != MatchManager.GameState.FreeKickDefGK1)
            {
                Assert.That(free.GetInstructions(), Does.Not.Contain("[G]"), phase.ToString());
                GoesUnused("G");
                yield return null;
                Assert.That(match.currentState, Is.EqualTo(phase));
                Assert.That(homeGK.currentHex, Is.SameAs(home));
                Assert.That(awayGK.currentHex, Is.SameAs(away));
            }
            LegacyKey("X");
            yield return Until(() => match.currentState != phase, $"set-up goes on after {phase}");
        }
        yield return NativeFreeKickState(step);

        if (branch is "go" or "selected")
        {
            var from = awayGK.currentHex;
            if (branch == "selected")
            {
                input.TryExecuteSyntheticHexClick(from, "Goalkeeper back to goal test", out _);
                Assert.That(free.selectedToken, Is.SameAs(awayGK));
            }
            Assert.That(free.GetInstructions(), Does.Contain(BackToGoalText));
            Assert.That(free.GetInstructions(), Does.Contain("[X] to leave them there"));
            LegacyKey("G");
            GoesUnused("G");
            yield return Until(() => match.currentState != step && !free.IsResolvingSetup, "the move uses up this step");
            Assert.That(awayGK.currentHex, Is.SameAs(middle));
            Assert.That(middle.isDefenseOccupied, Is.True);
            Assert.That(from.isDefenseOccupied, Is.False);
            Assert.That(free.SetupMovedTokens, Does.Contain(awayGK));
            Assert.That(free.selectedToken, Is.Null);
        }
        else
        {
            var stays = awayGK.currentHex;
            Assert.That(free.GetInstructions(), Does.Not.Contain("[G]"));
            GoesUnused("G");
            yield return null;
            yield return null;
            Assert.That(match.currentState, Is.EqualTo(step), "the key does nothing");
            Assert.That(awayGK.currentHex, Is.SameAs(stays));
            LegacyKey("X");
            yield return Until(() => match.currentState != step, "[X] still goes on");
            Assert.That(awayGK.currentHex, Is.SameAs(stays));
        }

        if (!beforeTheKick) Assert.That(match.currentState, Is.EqualTo(MatchManager.GameState.FreeKickAtt1));
        else if (corner) Assert.That(match.currentState, Is.EqualTo(MatchManager.GameState.FreeKickAttMovement3));
        else yield return Until(() => free.isWaitingForFinalKickerSelection || free.isWaitingForExecution, "the kick comes next");
    }

    private void GoesUnused(string key)
        => Assert.That(input.TryExecuteSyntheticKeyPress(key, "Goalkeeper back to goal test", out _), Is.False, $"[{key}] is not used");

    /// <summary>Online, [G] is a published action of the defending team only.</summary>
    public IEnumerator RunOnlineGoalkeeperBackToGoal(int side, bool taken)
    {
        const string action = "set-piece.goal-line";
        var authority = OnlineGroundBoard(side, true, false, out var protocol, out _);
        var free = match.freeKickManager;
        Subscribe(free);
        var middle = Hex(18 * side);
        var keeper = match.playerTokenManager.allTokens.Single(token => token.isPlaying && token.IsGoalKeeper && !token.isHomeTeam);
        if (keeper.currentHex == middle) Place(keeper, Hex(16 * side));
        if (taken) Place(defender, middle);
        void Submit(string id)
        {
            string connection = authority.Capture().owner == "Home" ? "home" : "away";
            OnlineAccepted(authority, connection,
                protocol.LastAcceptedSequence(connection == "home" ? OnlineTeam.Home : OnlineTeam.Away) + 1, id);
        }
        free.StartFreeKickPreparation();
        using var pause = new OnlineSharedPause(protocol, match);
        pause.Capture(authority);
        Submit("set-piece.skip");
        yield return Until(() => free.isWaitingForSetupPhase && !free.IsResolvingSetup, "the taker's step ends");
        yield return NativeFreeKickState(MatchManager.GameState.FreeKickAttGK);
        Assert.That(authority.Capture().legalActions, Does.Not.Contain(action));
        Submit("set-piece.skip");
        yield return NativeFreeKickState(MatchManager.GameState.FreeKickDefGK1);
        var turn = authority.Capture();
        Assert.That(turn.owner, Is.EqualTo("Away"));
        if (taken)
        {
            Assert.That(turn.legalActions, Does.Not.Contain(action));
            Assert.That(OnlineBoardActionPicker.Key(turn, KeyCode.G), Is.Null);
            yield break;
        }
        Assert.That(OnlineBoardActionPicker.Key(turn, KeyCode.G), Is.EqualTo(action));
        Assert.That(authority.Submit("home", OnlineGroundCommand(turn, protocol.LastAcceptedSequence(OnlineTeam.Home) + 1, action)).Status,
            Is.EqualTo(OnlineCommandStatus.WrongTeam));
        Assert.That(keeper.currentHex, Is.Not.SameAs(middle));
        Submit(action);
        yield return Until(() => match.currentState == MatchManager.GameState.FreeKickAtt1, "the attacking team goes on");
        Assert.That(keeper.currentHex, Is.SameAs(middle));
        Assert.That(authority.Capture().owner, Is.EqualTo("Home"));
        Assert.That(authority.Capture().legalActions, Does.Not.Contain(action));
    }
}
