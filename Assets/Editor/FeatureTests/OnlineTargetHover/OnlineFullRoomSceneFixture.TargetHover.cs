using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed partial class OnlineFullRoomSceneFixture
{
    public IEnumerator RunSharedPassTargetHover(string mode)
    {
        InitializeFixture();
        SuppressLegacyRoomRunner();
        bool novice = mode.StartsWith("novice-", StringComparison.Ordinal);
        if (novice) mode = mode.Substring("novice-".Length);
        var data = Data(16, false);
        data.gameSettings.playerAssistance = novice ? 1 : 2;
        var protocol = NativePresentationProtocol();
        yield return LoadNativeRoom(data, false, protocol.MatchId);

        var board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var match = board.match;
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(KickoffManager).GetMethod("DeactivateSetup", Private).Invoke(match.kickoffManager, null);
        match.teamInAttack = MatchManager.TeamInAttack.Home;
        match.MakeSureEveryOneIsCorrectlyAssigned();
        match.attackHasPossession = true;
        match.currentState = MatchManager.GameState.EndOfMovementPhase;
        bool throwIn = mode.StartsWith("throw-", StringComparison.Ordinal);
        bool corner = mode.StartsWith("corner-", StringComparison.Ordinal);
        bool setPiece = corner || mode.StartsWith("free-kick-", StringComparison.Ordinal);
        var spot = corner ? Cell(18, 12) : throwIn ? Cell(0, 12) : Cell(0, 0);
        var taker = Home(9);
        Place(taker, throwIn ? Cell(0, 11) : spot);
        Place(Home(10), throwIn ? Cell(0, 8) : Cell(5, 0));
        Place(Home(11), throwIn ? Cell(1, 8) : Cell(9, 2));
        if (setPiece || throwIn)
        {
            foreach (var defender in board.grid.GetDefenderHexes().Where(cell =>
                HexGridUtils.GetHexStepDistance(cell.coordinates, spot.coordinates) <= 2).ToArray())
            {
                Place(defender.GetOccupyingToken(), board.cells.First(cell => !cell.isOutOfBounds
                    && cell.GetOccupyingToken() == null && Mathf.Abs(cell.coordinates.z - spot.coordinates.z) > 6));
            }
        }
        match.ball.PlaceAtCell(spot);
        match.SetLastToken(taker);
        var authority = new OnlineGroundPassAuthority(match, protocol);
        pause = new OnlineSharedPause(protocol, match);

        string stage = "target";
        switch (mode)
        {
            case "ground":
                match.TriggerStandardPass();
                break;
            case "ftp":
                match.TriggerFTP();
                stage = "ftp.target";
                break;
            case "high":
                match.TriggerHighPass();
                stage = "high.target";
                break;
            case "long":
                match.TriggerLongPass();
                stage = "long.target";
                break;
            case "quick-throw":
                match.TriggerQuickThrowPass();
                break;
            case "goalkeeper-kick":
                match.TriggerGoalkeeperKick(Home(1));
                stage = "high.target";
                break;
            case "goal-kick-ground":
                match.BroadcastGoalKickRestartOptions(Home(1));
                Submit(OnlineGroundPassAuthority.StartAction);
                break;
            case "free-kick-ground":
            case "free-kick-high":
            case "free-kick-long":
            case "corner-ground":
            case "corner-high":
                match.freeKickManager.StartFreeKickPreparation(corner ? spot : null);
                yield return AdvanceUntil("set-piece.execution", "set-piece.skip");
                var restartAction = mode.Substring(mode.LastIndexOf('-') + 1);
                Submit("set-piece." + restartAction);
                if (restartAction != "ground") stage = restartAction + ".target";
                break;
            default:
                var manager = Object.FindObjectsByType<ThrowInManager>().Single(item => item.ball == match.ball);
                manager.StartThrowInPreparation(spot, MatchManager.TeamInAttack.Home, false);
                Submit("throw.player:home:9");
                yield return AdvanceUntil("throw.optional", "movement.forfeit", "final-third.forfeit");
                Submit("throw.now");
                yield return AdvanceUntil("throw.execution");
                Submit(mode == "throw-head" ? "throw.head" : "throw.feet");
                if (mode == "throw-head") stage = "throw.target";
                break;
        }

        string targetPrefix = stage == "target" ? "ground.target:" : stage + ":";
        float deadline = Time.realtimeSinceStartup + 15f;
        var aiming = pause.Capture(authority);
        while ((aiming.stage != stage || !aiming.legalActions.Any(action => action.StartsWith(targetPrefix, StringComparison.Ordinal)))
            && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
            aiming = pause.Capture(authority);
        }
        Assert.That(aiming.stage, Is.EqualTo(stage));
        Assert.That(aiming.hasSelectedTarget, Is.False);
        var origin = match.ball.GetCurrentHex();
        var target = board.cells.Where(cell => !cell.isOutOfBounds && cell.isInGoal == 0
                && aiming.legalActions.Contains(targetPrefix + cell.coordinates.x + ":" + cell.coordinates.z))
            .OrderBy(cell => Mathf.Abs(Vector3.Distance(cell.GetHexCenter(), origin.GetHexCenter()) - 5f)).First();
        var coordinates = target.coordinates;
        var input = board.boardInput;
        input.samplePhysicalInput = false;
        ConfigureFixtureTeam(board, OnlineTeam.Home);
        board.controls.SetConnected(true);
        board.Display(aiming, "Target hover sender");
        var before = target.hexRenderer.material.color;
        var ray = new Ray(target.GetHexCenter() + Vector3.up * 10f, Vector3.down);
        Physics.SyncTransforms();
        input.PresentHover(ray, true);
        Color expected = novice ? Color.yellow : new Color(1f, .48f, .05f, 1f);
        AssertColor(target, expected);
        var pathColors = novice ? GroundPassCommon.GetCandidateGroundPathHexes(board.grid, origin, target)
            .Where(cell => cell != target
                && (cell.hexRenderer.material.color == Color.blue || cell.hexRenderer.material.color == Color.magenta))
            .ToDictionary(cell => cell.coordinates, cell => cell.hexRenderer.material.color) : null;
        if (novice) Assert.That(pathColors, Is.Not.Empty);
        var pointer = Capture(input);
        Assert.That(pointer.targetX, Is.EqualTo(coordinates.x));
        Assert.That(pointer.targetZ, Is.EqualTo(coordinates.z));
        Assert.That(authority.Capture().hasSelectedTarget, Is.False);
        input.PresentHover(default, false);
        AssertColor(target, before);

        if (mode == "ground" && !novice)
        {
            ConfigureFixtureTeam(board, OnlineTeam.Away);
            board.Display(aiming, "Authority receiving a peer's target hover");
            Assert.That(RoomInputOwnership.BlocksHover, Is.False, "Host Room input is ready");
            Assert.That(GameInputManager.IsPresentationModalActive, Is.False, "Host Room has no open gameplay modal");
            board.pointers.ShowRemote(pointer, 1);
            typeof(OnlineRoomPointers).GetMethod("LateUpdate", Private).Invoke(board.pointers, null);
            AssertColor(target, expected);
        }

        pause.Dispose();
        pause = null;
        yield return LoadPresentationGuest(data, protocol.MatchId, nativeRoom: true);
        board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        input = board.boardInput;
        input.samplePhysicalInput = false;
        ApplyPublication(CreateResetReplica(protocol), board, aiming);
        target = board.grid.GetHexCellAt(coordinates);
        before = target.hexRenderer.material.color;
        board.pointers.ShowRemote(pointer, 1);
        yield return null;
        yield return null;
        AssertColor(target, expected);
        Assert.That(target.IsCommittedGoalTarget, Is.False);
        if (novice)
            foreach (var entry in pathColors)
                AssertColor(board.grid.GetHexCellAt(entry.Key), entry.Value);

        board.pointers.ShowRemote(new OnlineRoomPointer(), 2);
        yield return null;
        yield return null;
        AssertColor(target, before);

        if (mode == "ground" && !novice)
        {
            ConfigureFixtureTeam(board, OnlineTeam.Home);
            board.controls.SetConnected(true);
            board.Display(aiming, "Replica sending a target hover");
            Physics.SyncTransforms();
            input.PresentHover(new Ray(target.GetHexCenter() + Vector3.up * 10f, Vector3.down), true);
            Assert.That(Capture(input).targetX, Is.EqualTo(coordinates.x));
            input.PresentHover(default, false);
            ConfigureFixtureTeam(board, OnlineTeam.Away);
            board.Display(aiming, "Replica receiving a target hover");
        }

        board.pointers.ShowRemote(pointer, 3);
        yield return null;
        yield return null;
        var next = JsonUtility.FromJson<OnlineGroundPassState>(JsonUtility.ToJson(aiming));
        next.revision++;
        board.Display(next, "Decision changed while pointer packet was in flight");
        AssertColor(target, before);
        yield return null;
        AssertColor(target, before);

        void Submit(string action)
        {
            var state = pause.Capture(authority);
            bool home = state.owner == "Home";
            Assert.That(state.legalActions, Does.Contain(action), state.stage);
            var sequence = protocol.LastAcceptedSequence(home ? OnlineTeam.Home : OnlineTeam.Away) + 1;
            Assert.That(authority.Submit(home ? "h" : "a", OnlineGroundPassMessage.Command(state, sequence, action).ToCommand()).Status,
                Is.EqualTo(OnlineCommandStatus.Accepted), action);
        }

        IEnumerator AdvanceUntil(string destination, params string[] skip)
        {
            float limit = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < limit)
            {
                var state = pause.Capture(authority);
                if (state.stage == destination) yield break;
                var action = skip.FirstOrDefault(state.legalActions.Contains);
                if (action == null && state.stage is "set-piece.initial" or "set-piece.kicker")
                    action = state.legalActions.FirstOrDefault(candidate => candidate.StartsWith("set-piece.player:", StringComparison.Ordinal));
                if (action != null) Submit(action);
                yield return null;
            }
            var last = pause.Capture(authority);
            Assert.Fail($"Did not reach {destination}. Last stage was {last.stage} ({last.gameState}), with choices {string.Join(", ", last.legalActions)}.");
        }

        PlayerToken Home(int jersey) => board.tokens.Single(token => token.isHomeTeam && token.jerseyNumber == jersey);
        HexCell Cell(int x, int z) => board.grid.GetHexCellAt(new Vector3Int(x, 0, z));

        void Place(PlayerToken token, HexCell cell)
        {
            if (cell.GetOccupyingToken() is PlayerToken occupant && occupant != token)
                Place(occupant, board.cells.First(candidate => !candidate.isOutOfBounds
                    && candidate.GetOccupyingToken() == null && Mathf.Abs(candidate.coordinates.z) > 8));
            if (token.GetCurrentHex() is HexCell old)
            {
                old.isAttackOccupied = false;
                old.isDefenseOccupied = false;
            }
            token.SetCurrentHex(cell);
            cell.isAttackOccupied = token.isHomeTeam;
            cell.isDefenseOccupied = !token.isHomeTeam;
            token.transform.position = cell.GetHexCenter() + Vector3.up * .2f;
        }

        OnlineRoomPointer Capture(OnlineBoardInput source)
        {
            var local = new OnlineRoomPointer { visible = true };
            typeof(OnlineBoardInput).GetMethod("CapturePointerHover", Private).Invoke(source, new object[] { local });
            var wire = new OnlineGroundPassWire();
            OnlineGroundPassMessage received = null;
            foreach (var packet in OnlineGroundPassWire.Encode(new OnlineGroundPassMessage
            {
                kind = "pointer", matchId = protocol.MatchId, sequence = 1, connectionGeneration = 1,
                peerNonce = Guid.NewGuid().ToString("N"), pointer = local
            }))
                received = wire.Receive(packet, packet.Length) ?? received;
            Assert.That(received, Is.Not.Null);
            return received.pointer;
        }
    }

    private static void AssertColor(HexCell cell, Color expected)
    {
        var actual = cell.hexRenderer.material.color;
        Assert.That(Vector4.Distance(actual, expected), Is.LessThan(.001f),
            $"Color at {cell.coordinates}. Expected {expected}, got {actual}.");
    }
}
