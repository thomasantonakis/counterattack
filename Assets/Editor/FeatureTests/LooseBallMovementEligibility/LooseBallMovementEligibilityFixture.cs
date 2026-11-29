using System.Collections;
using System.Linq;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunOfflineLooseBallRigRolls()
    {
        Board(1);
        Place(attacker, Hex(0));
        Place(defender, Hex(10, 8));
        ball.PlaceAtCell(attacker.currentHex);
        match.SetLastToken(attacker);
        Assert.That(match.IsOnlineAuthorityControlled, Is.False);

        loose.StartCoroutine(loose.ResolveLooseBall(attacker, LooseBallSourceType.GroundDeflection, false));
        yield return Until(() => loose.isWaitingForDirectionRoll, "offline loose ball awaits direction");
        var direction = new KeyPressData(KeyCode.Alpha3, shift: true, ctrl: true, alt: false);
        Invoke(loose, "OnKeyReceived", direction);
        Assert.That(direction.isConsumed, Is.True);
        yield return Until(() => loose.isWaitingForDistanceRoll, "offline loose ball awaits distance");
        var distance = new KeyPressData(KeyCode.Alpha2, shift: true, ctrl: true, alt: false);
        Invoke(loose, "OnKeyReceived", distance);
        Assert.That(distance.isConsumed, Is.True);
        yield return Until(() => !loose.isActivated, "offline scatter lands");
        Assert.That(match.CaptureOnlineRolls().Select(roll => roll.roll), Is.EqualTo(new[] { 3, 2 }));
        Assert.That(ball.GetCurrentHex(), Is.SameAs(Hex(-2, 1)));
    }

    public IEnumerator RunLooseBallMovementEligibility(int side, bool movedInAttack)
    {
        var authority = OnlineGroundBoard(side, true, false, out var protocol, out _);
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
                decoded.sequence = protocol.LastAcceptedSequence(OnlineTeam.Home) + 1;
                Assert.That(authority.Submit(other, decoded.ToCommand()).Status, Is.EqualTo(OnlineCommandStatus.WrongTeam));
                decoded.sequence = protocol.LastAcceptedSequence(team) + 1;
            }
            Assert.That(authority.Submit(connection, decoded.ToCommand()).Status, Is.EqualTo(OnlineCommandStatus.Accepted));
            Assert.That(match.CaptureOnlineRolls().Last().roll, Is.EqualTo(face));
            board.controls.Reply(new OnlineGroundPassMessage { status = "Accepted" });
        }

        var opening = authority.Capture();
        var riggedNonRoll = new OnlineMatchCommand(opening.matchId, 1, opening.revision, opening.decisionId, "movement.start", testRoll: 3);
        Assert.That(authority.Submit("home", riggedNonRoll).Status, Is.EqualTo(OnlineCommandStatus.IllegalAction));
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
