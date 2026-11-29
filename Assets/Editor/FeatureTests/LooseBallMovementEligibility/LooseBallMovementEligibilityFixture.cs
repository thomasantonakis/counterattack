using System.Collections;
using System.Linq;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunLooseBallMovementEligibility(int side, bool movedInAttack)
    {
        var authority = OnlineGroundBoard(side, true, false, out var protocol, out _, allowTestRolls: true);
        var normalProtocol = new OnlineMatchProtocol("normal-room", "home-account", "away-account", "away-account", OnlineGroundVersion());
        var normalAuthority = new OnlineGroundPassAuthority(match, normalProtocol, allowTestRolls: false);
        Place(defender, Hex(3 * side));
        Subscribe(movement);
        AttachAuthoredPanels();
        duelPanel.resultSeconds = .1f;
        using var pause = new OnlineSharedPause(protocol, match);
        pause.Capture(authority);
        var board = Add<OnlineGroundPassBoard>();
        var boardInput = Add<OnlineBoardInput>();
        boardInput.board = board;
        board.controls = Add<OnlineGroundPassControls>();
        OnlineGroundPassMessage message = null;
        board.controls.Requested += request => message = request;

        const string carrierAction = "movement.player:home:9";
        void Submit(string connection, string action)
        {
            var team = connection == "home" ? OnlineTeam.Home : OnlineTeam.Away;
            OnlineAccepted(authority, connection, protocol.LastAcceptedSequence(team) + 1, action);
        }

        void Roll(string connection, string action, int face)
        {
            var state = authority.Capture();
            var team = connection == "home" ? OnlineTeam.Home : OnlineTeam.Away;
            var other = connection == "home" ? "away" : "home";
            message = null;
            board.controls.Configure(team);
            board.controls.Display(state);
            boardInput.Display(state);
            Assert.That(Invoke(boardInput, "TryTestRollKey", KeyCode.Alpha0 + face), Is.True);
            Assert.That(message.actionId, Is.EqualTo(action));
            // The fixture reuses one view for both managers. Each real view keeps its own sequence.
            message.sequence = protocol.LastAcceptedSequence(team) + 1;
            var wire = new OnlineGroundPassWire();
            var decoded = OnlineGroundPassWire.Encode(message).Select(packet => wire.Receive(packet, packet.Length)).Last();
            Assert.That(decoded, Is.Not.Null);
            if (match.TimingRollSequence == 0)
            {
                Assert.That(normalAuthority.Submit(connection, decoded.ToCommand()).Status, Is.EqualTo(OnlineCommandStatus.IllegalAction));
                decoded.sequence = protocol.LastAcceptedSequence(OnlineTeam.Home) + 1;
                Assert.That(authority.Submit(other, decoded.ToCommand()).Status, Is.EqualTo(OnlineCommandStatus.WrongTeam));
                decoded.sequence = protocol.LastAcceptedSequence(team) + 1;
            }
            Assert.That(authority.Submit(connection, decoded.ToCommand()).Status, Is.EqualTo(OnlineCommandStatus.Accepted));
            Assert.That(match.CaptureOnlineRolls().Last().roll, Is.EqualTo(face));
            board.controls.Reply(new OnlineGroundPassMessage { status = "Accepted" });
        }

        Submit("home", "movement.start");
        if (movedInAttack)
        {
            Submit("home", carrierAction);
            Submit("home", $"movement.target:{-side}:0");
            yield return Until(() => authority.Capture().stage == "dribble.target", "carrier takes a pace in attacking movement");
            Submit("home", "dribble.finish");
        }
        Submit("home", "movement.forfeit");
        Assert.That(movement.movedTokens.Contains(attacker), Is.EqualTo(movedInAttack));

        Submit("away", "movement.player:away:8");
        Submit("away", $"movement.target:{(movedInAttack ? 0 : side)}:0");
        yield return Until(() => movement.isWaitingForTackleDecision, "defender reaches the carrier");
        Submit("away", "duel.tackle");
        Roll("away", "duel.roll", 3);
        Roll("home", "duel.roll", 3);
        yield return Until(() => authority.Capture().stage == "loose.direction", "tied tackle starts scatter");
        Roll("away", "loose.roll", side == 1 ? 5 : 3);
        yield return Until(() => authority.Capture().stage == "loose.distance", "scatter waits for distance");
        Roll("away", "loose.roll", 2);
        yield return Until(() => !loose.isActivated && movement.isMovementPhaseDef && movement.isAwaitingTokenSelection,
            "ball remains loose and defensive movement resumes");
        Assert.That(ball.GetCurrentHex(), Is.SameAs(Hex((movedInAttack ? 2 : 3) * side, 1)));
        Assert.That(match.attackHasPossession, Is.False);
        Assert.That(movement.defendersMoved, Is.EqualTo(1));

        Submit("away", "movement.forfeit");
        Assert.That(movement.isMovementPhase2f2, Is.True);
        Assert.That(movement.movedTokens.Contains(attacker), Is.EqualTo(movedInAttack));
        if (movedInAttack)
        {
            Assert.That(authority.Capture().legalActions, Does.Not.Contain(carrierAction));
            yield break;
        }

        Submit("home", carrierAction);
        Assert.That(movement.selectedToken, Is.SameAs(attacker));
        Submit("home", $"movement.target:{-side}:0");
        yield return Until(() => !movement.isPlayerMoving && movement.attackersMovedIn2f2 == 1,
            "former carrier spends one two-for-two move");
        Assert.That(attacker.GetCurrentHex(), Is.SameAs(Hex(-side)));
        Assert.That(authority.Capture().legalActions, Does.Not.Contain(carrierAction));
    }
}
