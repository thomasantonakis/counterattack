using System.Collections;
using System.Linq;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    private void RigOnlineOffTargetShot()
    {
        for (int seed = 0; seed < 10000; seed++)
        {
            Random.InitState(seed);
            var shot = helper.DiceRoll();
            if (shot._roll == 1 && !shot._isJackPot && Random.Range(1, 7) >= 5)
            {
                Random.InitState(seed);
                return;
            }
        }

        Assert.Fail("No seed produced an off-target shot beside the goal.");
    }

    private IEnumerator VerifyOnlineGoalkeeperKick(OnlineGroundPassAuthority authority, OnlineMatchProtocol protocol, string branch)
    {
        bool saved = branch == "saved-kick";

        void Press(string connection, KeyCode key, string expectedAction)
        {
            var state = authority.Capture();
            string action = OnlineBoardActionPicker.Key(state, key);
            Assert.That(action, Is.EqualTo(expectedAction), $"{key} at {state.stage}");
            var team = connection == "home" ? OnlineTeam.Home : OnlineTeam.Away;
            OnlineAccepted(authority, connection, protocol.LastAcceptedSequence(team) + 1, action);
        }

        if (saved)
            Press("away", KeyCode.K, OnlineGroundPassAuthority.KeeperFinalThirdAction);

        yield return Until(() => match.finalThirdManager.isActivated, "shot restart begins Final Thirds", 30);
        for (int i = 0; i < 8 && match.finalThirdManager.isActivated; i++)
        {
            yield return Until(() => !match.finalThirdManager.isActivated
                || authority.Capture().stage == "final-third.keeper-choice"
                || authority.Capture().legalActions.Length > 0,
                "Final Third move or goalkeeper restart");
            var state = authority.Capture();
            if (!match.finalThirdManager.isActivated || state.stage == "final-third.keeper-choice")
                break;
            string connection = state.owner == "Home" ? "home" : "away";
            if (state.legalActions.Contains(OnlineGroundPassAuthority.FinalThirdForfeitAction))
            {
                Press(connection, KeyCode.Return, OnlineGroundPassAuthority.FinalThirdForfeitAction);
            }
            else
            {
                var select = state.legalActions.First(action => action.StartsWith("final-third.player:"));
                long NextSequence() => protocol.LastAcceptedSequence(connection == "home" ? OnlineTeam.Home : OnlineTeam.Away) + 1;
                OnlineAccepted(authority, connection, NextSequence(), select);
                yield return Until(() => authority.Capture().stage == "final-third.target", "required defensive clearance target");
                var target = authority.Capture().legalActions.First(action => action.StartsWith("final-third.target:"));
                OnlineAccepted(authority, connection, NextSequence(), target);
            }
            yield return null;
        }

        yield return Until(() => saved ? authority.Capture().stage == "final-third.keeper-choice"
            : match.currentState == MatchManager.GameState.GoalKick && !match.finalThirdManager.isActivated,
            "goalkeeper choice after both Final Thirds");
        if (branch == "goal-kick-after-pass-preview")
        {
            Press("away", KeyCode.P, OnlineGroundPassAuthority.StartAction);
            Assert.That(authority.Capture().stage, Is.EqualTo("target"));
        }

        var choice = authority.Capture();
        Assert.That(choice.owner, Is.EqualTo("Away"));
        var opponentKick = OnlineGroundCommand(choice, protocol.LastAcceptedSequence(OnlineTeam.Home) + 1,
            OnlineGroundPassAuthority.FinalThirdKickAction);
        Assert.That(authority.Submit("home", opponentKick).Status, Is.EqualTo(OnlineCommandStatus.WrongTeam));
        Press("away", KeyCode.K, OnlineGroundPassAuthority.FinalThirdKickAction);
        var kick = authority.Capture();
        Assert.That(kick.stage, Is.EqualTo("high.target"));
        Assert.That(OnlineBoardActionPicker.Key(kick, KeyCode.K), Is.Null);
        Assert.That(kick.legalActions.Any(action => action.StartsWith("high.target:")), Is.True);
        Assert.That(match.highPassManager.isGoalkeeperKick, Is.True);
        Assert.That(ground.isActivated, Is.False);
    }
}
