using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunOfflineMovementAvailability(int side, int assistance)
    {
        Board(side);
        match.difficulty_level = assistance;
        var other = Token("Unmoved attacker", true, false, 10);
        var closer = Token("Late attacker", true, false, 12);
        var jumped = Token("Jumped attacker", true, false, 11);
        var stunned = Token("Stunned defender", false, false, 10);
        Place(other, Hex(-5 * side, 5));
        Place(closer, Hex(-3 * side, -5));
        Place(jumped, Hex(-8 * side, 5));
        Place(stunned, Hex(5 * side, -6));
        movement.headerManager.attackerWillJump.Add(jumped);
        movement.stunnedTokens.Add(stunned);
        foreach (var cell in grid.cells) cell.InitializeHex(Color.green);

        void Check(params PlayerToken[] available)
        {
            Invoke(movement, "LateUpdate");
            MovementAvailabilityAssertions.Check(grid, assistance == 3
                ? Enumerable.Empty<Vector3Int>() : available.Select(token => token.GetCurrentHex().coordinates));
        }

        IEnumerator Move(PlayerToken token, params PlayerToken[] available)
        {
            var origin = token.GetCurrentHex();
            Invoke(movement, "OnClickReceived", token, origin);
            var destination = origin.GetNeighbors(grid).First(cell => cell != null && grid.highlightedHexes.Contains(cell));
            Invoke(movement, "OnClickReceived", null, destination);
            Assert.That(movement.isPlayerMoving, Is.True);
            Check(available.Append(token).ToArray());
            yield return Until(() => movement.MovedTokenEntries.Any(entry => entry.token == token), "stable movement panel entry");
            Assert.That(token.GetCurrentHex(), Is.SameAs(destination));
            Check(available);
        }

        movement.ActivateMovementPhase();
        Check(attacker, other, closer, homeGK);
        yield return Move(other, attacker, closer, homeGK);
        movement.ForfeitTeamMovementPhase();
        Check(defender, awayGK);
        yield return Move(defender, awayGK);
        movement.ForfeitTeamMovementPhase();
        Check(attacker, closer, homeGK);
        yield return Move(closer, attacker, homeGK);
        movement.ForfeitTeamMovementPhase();
        Assert.That(movement.isActivated, Is.False);
        Assert.That(match.finalThirdManager.isActivated, Is.True);
        Check(homeGK, jumped);
    }
}

public sealed partial class OnlineFullRoomSceneFixture
{
    public IEnumerator RunOnlineMovementAvailability(int assistance)
    {
        InitializeFixture();
        SuppressLegacyRoomRunner();
        var data = Data(16, false, useFrontendSeats: true);
        data.gameSettings.playerAssistance = assistance;
        const string matchId = "movement-availability";
        var compatibility = new OnlineCompatibility("ground-wire-v7", "ground-rules-v1", OnlineFullRoomBootstrap.Catalog);
        var protocol = OnlineFrontendSessionPolicy.CreateMatchProtocol(matchId, "home", "away", compatibility);
        Assert.That(protocol.BindAuthenticatedAccount("home", "h", compatibility), Is.True);
        Assert.That(protocol.BindAuthenticatedAccount("away", "a", compatibility), Is.True);
        yield return LoadNativeRoom(data, false, matchId);
        var board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var movement = board.match.movementPhaseManager;
        pause = new OnlineSharedPause(protocol, board.match);
        var authority = new OnlineGroundPassAuthority(board.match, protocol);
        var frames = new List<(OnlineGroundPassState state, Vector3Int[] expected)>();

        void Submit(string action)
        {
            var state = pause.Capture(authority);
            var team = state.owner == "Home" ? OnlineTeam.Home : OnlineTeam.Away;
            var command = OnlineGroundPassMessage.Command(state, protocol.LastAcceptedSequence(team) + 1, action);
            Assert.That(authority.Submit(team == OnlineTeam.Home ? "h" : "a", command.ToCommand()).Status,
                Is.EqualTo(OnlineCommandStatus.Accepted), $"{state.stage} {action}");
        }

        var opening = pause.Capture(authority);
        float deadline = Time.realtimeSinceStartup + 20f;
        while (!(opening.passActive && opening.awaitingTarget))
        {
            Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), opening.stage);
            if (opening.stage == "kickoff.setup") Submit(OnlineGroundPassAuthority.KickoffConfirmAction);
            else if (opening.stage == "kickoff.taker")
                Submit(OnlineGroundPassAuthority.KickoffTakerAction(opening.owner.ToLowerInvariant() + ":9"));
            yield return null;
            opening = pause.Capture(authority);
        }
        var direction = opening.owner == "Home" ? board.match.homeTeamDirection : board.match.awayTeamDirection;
        int side = direction == MatchManager.TeamAttackingDirection.LeftToRight ? 1 : -1;
        string pass = board.tokens.Where(token => token.isPlaying && token.isAttacker && token.jerseyNumber != 9
                && token.GetCurrentHex() != null && side * token.GetCurrentHex().coordinates.x < 0)
            .OrderBy(token => Mathf.Abs(token.GetCurrentHex().coordinates.x))
            .Select(token => OnlineGroundPassAuthority.TargetAction(token.GetCurrentHex().coordinates.x, token.GetCurrentHex().coordinates.z))
            .First(action => opening.legalActions.Contains(action));
        Submit(pass);
        if (pause.Capture(authority).legalActions.Contains(pass)) Submit(pass);
        deadline = Time.realtimeSinceStartup + 15f;
        while (board.match.groundBallManager.isActivated)
        {
            Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline));
            yield return null;
        }
        board.match.BroadcastAnyOtherScenario();
        movement.ActivateMovementPhase();
        var attacking = board.tokens.Where(token => token.isPlaying && token.isAttacker).ToArray();
        var defending = board.tokens.Where(token => token.isPlaying && !token.isAttacker).ToArray();
        var jumped = attacking.First(token => !token.IsGoalKeeper);
        var stunned = defending.First(token => !token.IsGoalKeeper);
        movement.headerManager.attackerWillJump.Add(jumped);
        movement.stunnedTokens.Add(stunned);

        void Record(IEnumerable<PlayerToken> available)
        {
            var state = authority.Capture();
            var expected = assistance == 3 ? System.Array.Empty<Vector3Int>()
                : available.Select(token => token.GetCurrentHex().coordinates).ToArray();
            Assert.That(state.MovementAvailableHexes?.Select(hex => new Vector3Int(hex.x, 0, hex.z))
                ?? Enumerable.Empty<Vector3Int>(), Is.EquivalentTo(expected));
            board.Display(state, "Authority movement availability");
            MovementAvailabilityAssertions.Check(board.grid, expected);
            frames.Add((state, expected));
        }

        Record(attacking.Where(token => token != jumped));
        var selection = pause.Capture(authority);
        var mover = attacking.First(token => token != jumped && !token.IsGoalKeeper
            && token.GetCurrentHex() != board.match.ball.GetCurrentHex()
            && selection.legalActions.Contains(OnlineGroundPassAuthority.MovementPlayerAction(OnlineRollPublication.ActorId(token))));
        Submit(OnlineGroundPassAuthority.MovementPlayerAction(OnlineRollPublication.ActorId(mover)));
        var target = pause.Capture(authority).legalActions.First(action => action.StartsWith("movement.target:"));
        Submit(target);
        Assert.That(movement.isPlayerMoving, Is.True);
        Record(attacking.Where(token => token != jumped));
        deadline = Time.realtimeSinceStartup + 10f;
        while (!movement.MovedTokenEntries.Any(entry => entry.token == mover))
        {
            Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline));
            yield return null;
        }
        yield return null;
        var panel = Object.FindAnyObjectByType<MovementPhaseMovedTokensPanel>();
        Assert.That(panel.GetComponentsInChildren<MovementPhaseMovedTokenSlotView>(true)
            .Any(slot => slot.State == MovementPhaseMovedTokenSlotView.PresentationState.Completed), Is.True);
        Record(attacking.Where(token => token != jumped && token != mover));
        Assert.That(frames.Last().state.movementPanel.attacking, Does.Contain(OnlineRollPublication.ActorId(mover)));
        Submit(OnlineGroundPassAuthority.MovementForfeitAction);
        Record(defending.Where(token => token != stunned));
        Submit(OnlineGroundPassAuthority.MovementForfeitAction);
        Record(attacking.Where(token => token != jumped && token != mover));
        Submit(OnlineGroundPassAuthority.MovementForfeitAction);
        Record(Enumerable.Empty<PlayerToken>());

        pause.Dispose();
        pause = null;
        yield return LoadPresentationGuest(data, matchId, nativeRoom: true);
        board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var replica = new OnlineGroundPassReplica(matchId, board.tokens.Select(OnlineRollPublication.ActorId), OnlineFullRoomBootstrap.Catalog);
        var wire = new OnlineGroundPassWire();
        var stream = new OnlineSpectatorStream(matchId);
        var project = typeof(OnlineSpectatorRoomWire).Assembly.GetType("CounterAttack.Online.OnlineSpectatorRoomProjection")
            .GetMethod("Read", BindingFlags.Static | BindingFlags.NonPublic);
        var display = typeof(OnlineGroundPassBoard).GetMethod("DisplaySpectator", BindingFlags.Instance | BindingFlags.NonPublic);
        long sequence = 0;
        foreach (var (state, expected) in frames)
        {
            OnlineGroundPassMessage message = null;
            foreach (var packet in OnlineGroundPassWire.Encode(new OnlineGroundPassMessage { kind = "state", matchId = matchId, state = state }))
                message = wire.Receive(packet, packet.Length);
            Assert.That(replica.Apply(message.state), Is.True);
            board.Display(replica.State, "Guest movement availability");
            MovementAvailabilityAssertions.Check(board.grid, expected);
        }
        foreach (var (state, expected) in frames)
        {
            Assert.That(OnlineSpectatorRoomWire.TryEncode(state, data.gameSettings, ++sequence, out var payload), Is.True);
            foreach (var packet in stream.Encode(payload)) stream.Receive(packet, packet.Length);
            Assert.That(stream.Latest["legalActions"], Is.Null);
            var publicState = project.Invoke(null, new object[] { stream.Latest, board.match.playerTokenManager });
            display.Invoke(board, new[] { publicState, stream.Latest });
            MovementAvailabilityAssertions.Check(board.grid, expected);
        }
    }
}

internal static class MovementAvailabilityAssertions
{
    internal static void Check(HexGrid grid, IEnumerable<Vector3Int> expected)
    {
        var available = new Color(0.18f, 0.83f, 1f, 1f);
        var actual = grid.cells.Cast<HexCell>().Where(cell => cell != null
            && Vector4.Distance(cell.hexRenderer.material.color, available) < .001f)
            .Select(cell => cell.coordinates);
        Assert.That(actual, Is.EquivalentTo(expected));
    }
}
