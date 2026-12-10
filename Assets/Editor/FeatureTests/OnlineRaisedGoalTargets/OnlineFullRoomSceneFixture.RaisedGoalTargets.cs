using System.Collections;
using System.Linq;
using System.Reflection;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed partial class OnlineFullRoomSceneFixture
{
    public IEnumerator RunCommittedShootoutTargetPublication()
    {
        yield return RunShootoutStagingWithSwappedTokens(online: true);
        Time.timeScale = 1f;
        var data = OnlineRoomSession.Current.CaptureInitialData();
        var protocol = NativePresentationProtocol();
        var board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var authority = new OnlineGroundPassAuthority(board.match, protocol);
        var marker = board.match.ball.CommittedGoalTarget;
        Assert.That(marker, Is.Not.Null, "The shootout stages a committed target before the shot roll");
        Vector3Int coordinates = marker.coordinates;
        var committed = authority.Capture();
        Assert.That(committed.hexPreviews.Count(preview => preview.committedGoal), Is.EqualTo(1));
        Assert.That(committed.hexPreviews.Where(preview => preview.x == coordinates.x && preview.z == coordinates.z)
            .Select(preview => preview.committedGoal), Is.EqualTo(new[] { true }));

        board.match.ball.transform.position += Vector3.right * .1f;
        var cleared = authority.Capture();
        Assert.That(board.match.ball.CommittedGoalTarget, Is.Null);
        pause.Dispose();
        pause = null;
        yield return LoadPresentationGuest(data, protocol.MatchId, nativeRoom: true);
        board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var replica = CreateResetReplica(protocol);
        var guestTarget = board.grid.GetHexCellAt(coordinates);
        float originalHeight = guestTarget.transform.position.y;
        ApplyPublication(replica, board, committed);
        Assert.That(guestTarget.IsCommittedGoalTarget, Is.True);
        Assert.That(guestTarget.transform.position.y, Is.GreaterThan(originalHeight));
        ApplyPublication(replica, board, cleared);
        Assert.That(guestTarget.IsCommittedGoalTarget, Is.False);
        Assert.That(guestTarget.transform.position.y, Is.EqualTo(originalHeight));
    }

    public IEnumerator RunRaisedGoalTargetPublication(string mode)
        => RunRaisedGoalTarget(mode, false);

    public IEnumerator RunSharedOrangeGoalHover(string mode)
        => RunRaisedGoalTarget(mode, true);

    private IEnumerator RunRaisedGoalTarget(string mode, bool synchronizeHover)
    {
        InitializeFixture();
        SuppressLegacyRoomRunner();
        bool mirror = mode is "snapshot" or "free-kick" or "reposition";
        var data = Data(16, mirror);
        data.gameSettings.playerAssistance = 1;
        var protocol = NativePresentationProtocol();
        yield return LoadNativeRoom(data, false, protocol.MatchId);

        var board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var match = board.match;
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(KickoffManager).GetMethod("DeactivateSetup", Private).Invoke(match.kickoffManager, null);
        match.teamInAttack = MatchManager.TeamInAttack.Home;
        match.attackHasPossession = true;
        match.currentState = MatchManager.GameState.EndOfMovementPhase;

        int side = mirror ? -1 : 1;
        var shot = match.shotManager;
        var header = match.highPassManager.headerManager;
        var movement = match.movementPhaseManager;
        bool isMovement = mode is "reposition" or "walk";
        var origin = mode == "header"
            ? board.cells.First(cell => cell.HeadingPaths?.Keys.Any(target => target.isInGoal == side) == true)
            : board.grid.GetHexCellAt(new Vector3Int((isMovement ? 18 : mode == "penalty" ? 14 : 13) * side, 0, 0));
        var attacker = board.tokens.Single(token => token.isHomeTeam && token.jerseyNumber == 9);
        Place(attacker, origin);
        match.ball.PlaceAtCell(origin);
        match.SetLastToken(attacker);
        match.UpdatePossessionAfterPass(origin);

        MonoBehaviour source = shot;
        string baseReason = isMovement ? "MovementGoal" : "CanShootFrom";
        string hoverReason = isMovement ? "MovementDestinationHover" : "ShotTargetHover";
        var goalCells = board.cells.Where(cell => cell.isInGoal != 0).ToArray();
        var originalHeights = goalCells.ToDictionary(cell => cell, cell => cell.transform.position.y);
        switch (mode)
        {
            case "header":
                source = header;
                header.isActivated = true;
                header.isWaitingForHeaderAtGoal = true;
                header.LiftHexesInGoal();
                break;
            case "shot-preview":
                shot.isAvailable = true;
                shot.PreviewShotCommit();
                break;
            case "shot":
                shot.StartShotProcess(attacker, "fullPower");
                break;
            case "snapshot":
                shot.StartShotProcess(attacker, "snapshot");
                Assert.That(shot.OnlineShotStage, Is.EqualTo("snapshot.select"));
                var blocker = shot.OnlineSnapshotBlockers.First();
                Assert.That(shot.TryExecuteOnlineShot(OnlineShotIntent.SelectBlocker, blocker), Is.True);
                Assert.That(shot.TryExecuteOnlineShot(OnlineShotIntent.MoveBlocker, target: shot.OnlineSnapshotDestinations.First()), Is.True);
                float aimDeadline = Time.realtimeSinceStartup + 8f;
                while (shot.OnlineShotStage != "target" && Time.realtimeSinceStartup < aimDeadline)
                    yield return null;
                Assert.That(shot.OnlineShotStage, Is.EqualTo("target"));
                break;
            case "free-kick-preview":
                match.currentState = MatchManager.GameState.FreeKickExecution;
                shot.PreviewFreeKickShotCommit();
                break;
            case "free-kick":
                shot.StartFreeKickShotProcess(attacker);
                break;
            case "penalty":
                shot.StartPenaltyShotProcess(attacker, origin);
                break;
            case "walk":
                source = movement;
                movement.ActivateMovementPhase();
                Assert.That(movement.TryExecuteOnlineMovement(OnlineMovementIntent.SelectPlayer, attacker), Is.True);
                break;
            case "reposition":
                source = movement;
                movement.ActivateMovementPhase();
                var defender = board.tokens.Single(token => !token.isHomeTeam && token.jerseyNumber == 5);
                Place(defender, board.grid.GetHexCellAt(new Vector3Int(18 * side, 0, 1)));
                movement.repositionWinner = attacker;
                movement.repositionLoser = defender;
                movement.StartCoroutine((IEnumerator)typeof(MovementPhaseManager).GetMethod("HandlePostTackleReposition", Private).Invoke(movement, null));
                break;
        }

        var raised = goalCells.Where(cell => cell.HighlightReason == baseReason
            && cell.transform.position.y > originalHeights[cell]).ToArray();
        Assert.That(raised, Is.Not.Empty, $"{mode} raises goal-line targets");
        var hovered = raised.First(cell => cell.isInGoal == side);
        var goalCoordinates = hovered.coordinates;
        var orange = new Color(1f, .48f, .05f, 1f);
        Assert.That(raised.Select(cell => cell.hexRenderer.material.color), Is.All.EqualTo(Color.white));
        hovered.ResetHighlight();
        Assert.That(hovered.hexRenderer.material.color, Is.EqualTo(Color.white), "A generic refresh preserves the lifted base fill");
        var authority = new OnlineGroundPassAuthority(match, protocol);
        var initial = authority.Capture();
        var input = Object.FindAnyObjectByType<GameInputManager>();
        input.hoveredHex = hovered;
        source.GetType().GetMethod("OnHoverReceived", Private).Invoke(source, new object[] { null, hovered });
        Assert.That(hovered.HighlightReason, Is.EqualTo(hoverReason));
        AssertOrange(hovered, "Active host pointer");
        var duringHover = authority.Capture();
        OnlineRoomPointer hoverPointer = null;
        if (synchronizeHover)
        {
            board.boardInput.samplePhysicalInput = false;
            board.controls.Configure(OnlineTeam.Home);
            board.controls.SetConnected(true);
            board.Display(duringHover, "Local goal hover");
            Physics.SyncTransforms();
            board.boardInput.PresentHover(new Ray(hovered.GetHexCenter() + Vector3.up * 10f, Vector3.down), true);
            Vector3 center = hovered.GetHexCenter();
            Vector2 screen = board.boardCamera.WorldToScreenPoint(new Vector3(center.x, 0f, center.z));
            Assert.That(board.boardCamera.pixelRect.Contains(screen), Is.True, mode);
            var captured = (OnlineRoomPointer)typeof(OnlineRoomPointers).GetMethod("CaptureBoardPointer", Private)
                .Invoke(board.pointers, new object[] { screen, 0 });
            Assert.That(captured.visible, Is.False, "The goal target is outside the pitch cursor bounds");
            var wire = new OnlineGroundPassWire();
            foreach (var fragment in OnlineGroundPassWire.Encode(new OnlineGroundPassMessage
            {
                kind = "pointer", matchId = protocol.MatchId, sequence = 1, connectionGeneration = 1,
                peerNonce = System.Guid.NewGuid().ToString("N"), pointer = captured
            }))
                hoverPointer = wire.Receive(fragment, fragment.Length)?.pointer ?? hoverPointer;
            Assert.That(hoverPointer, Is.Not.Null);
            Assert.That(hoverPointer.goalX, Is.EqualTo(hovered.coordinates.x), mode);
            Assert.That(hoverPointer.goalZ, Is.EqualTo(hovered.coordinates.z), mode);
            Assert.That(typeof(OnlineBoardInput).GetMethod("CaptureSpectatorGoalHover", Private).Invoke(board.boardInput, null),
                Is.EqualTo(goalCoordinates));
            if (mode == "shot")
            {
                board.boardInput.PresentHover(default, false);
                hovered.ResetHighlight();
                ConfigureFixtureTeam(board, OnlineTeam.Away);
                board.Display(duringHover, "Host observes the attack");
                var presentPeer = typeof(OnlineBoardInput).GetMethod("PresentPeerHover", Private);
                presentPeer.Invoke(board.boardInput, new object[] { hoverPointer });
                AssertOrange(hovered, "Host receives the attacking guest's hover");
                Assert.That(typeof(OnlineBoardInput).GetMethod("CaptureSpectatorGoalHover", Private)
                    .Invoke(board.boardInput, null), Is.EqualTo(goalCoordinates));
                presentPeer.Invoke(board.boardInput, new object[] { null });
                Assert.That(hovered.hexRenderer.material.color, Is.EqualTo(Color.white));
            }
        }

        input.hoveredHex = null;
        switch (mode)
        {
            case "header":
                header.isActivated = false;
                header.isWaitingForHeaderAtGoal = false;
                typeof(HeaderManager).GetMethod("ClearHeaderAtGoalTargets", Private).Invoke(header, null);
                break;
            case "shot-preview":
            case "free-kick-preview":
                shot.CancelShotCommitPreview();
                break;
            case "walk":
            case "reposition":
                movement.ResetMovementPhase();
                break;
            default:
                typeof(ShotManager).GetMethod("ResetShotProcess", Private).Invoke(shot, null);
                break;
        }
        var withdrawn = authority.Capture();
        var coordinates = raised.Select(cell => cell.coordinates).ToArray();
        var hostHeights = raised.Select(cell => cell.transform.position.y).ToArray();
        var unsetHeights = raised.Select(cell => originalHeights[cell]).ToArray();

        yield return LoadPresentationGuest(data, protocol.MatchId, nativeRoom: true);
        board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var replica = CreateResetReplica(protocol);
        var targets = coordinates.Select(position => board.grid.GetHexCellAt(position)).ToArray();
        var guestHeights = targets.Select(cell => cell.transform.position.y).ToArray();
        ApplyPublication(replica, board, initial);
        var raisedHeights = targets.Select(cell => cell.transform.position.y).ToArray();
        Assert.That(raisedHeights.Zip(guestHeights, (raisedHeight, originalHeight) => raisedHeight > originalHeight), Is.All.True);
        ApplyPublication(replica, board, duringHover);
        Assert.That(targets.Select(cell => cell.transform.position.y), Is.EqualTo(raisedHeights), $"{mode} loses a raised goal target on hover");
        Assert.That(targets.Select(cell => cell.HighlightReason), Is.All.EqualTo(baseReason));
        Assert.That(targets.Select(cell => cell.hexRenderer.material.color), Is.All.EqualTo(Color.white));
        if (synchronizeHover)
        {
            var goal = board.grid.GetHexCellAt(goalCoordinates);
            Color baseColor = goal.hexRenderer.material.color;
            board.pointers.ShowRemote(hoverPointer, 1);
            yield return null;
            yield return null;
            Assert.That(Vector4.Distance(goal.hexRenderer.material.color, new Color(1f, .48f, .05f, 1f)), Is.LessThan(.001f));
            Assert.That(goal.IsCommittedGoalTarget, Is.False);
            board.pointers.ShowRemote(new OnlineRoomPointer(), 2);
            yield return null;
            yield return null;
            Assert.That(Vector4.Distance(goal.hexRenderer.material.color, baseColor), Is.LessThan(.001f));
            board.boardInput.samplePhysicalInput = false;
            Physics.SyncTransforms();
            var ray = new Ray(goal.GetHexCenter() + Vector3.up * 10f, Vector3.down);
            board.boardInput.PresentHover(ray, true);
            AssertOrange(goal, "Passive manager's own pointer");
            board.boardInput.PresentHover(default, false);
            Assert.That(goal.hexRenderer.material.color, Is.EqualTo(Color.white));

            ConfigureFixtureTeam(board, OnlineTeam.Home);
            board.Display(duringHover, "Guest controls the attack");
            board.boardInput.PresentHover(ray, true);
            var guestPointer = new OnlineRoomPointer();
            typeof(OnlineBoardInput).GetMethod("CapturePointerHover", Private).Invoke(board.boardInput, new object[] { guestPointer });
            Assert.That(guestPointer.goalX, Is.EqualTo(goalCoordinates.x));
            AssertOrange(goal, "Active guest pointer");
            board.boardInput.PresentHover(default, false);

            const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
            var encode = typeof(OnlineSpectatorRoomWire).GetMethod("TryEncode", Static);
            var project = typeof(OnlineSpectatorRoomWire).Assembly.GetType("CounterAttack.Online.OnlineSpectatorRoomProjection")
                .GetMethod("Read", Static);
            var display = typeof(OnlineGroundPassBoard).GetMethod("DisplaySpectator", Private);
            var stream = new OnlineSpectatorStream(protocol.MatchId);
            ShowPublic(initial, 1, null);
            Assert.That(goal.hexRenderer.material.color, Is.EqualTo(Color.white));
            ShowPublic(duringHover, 2, goalCoordinates);
            AssertOrange(goal, "Spectator sees the acting manager's hover");
            ShowPublic(duringHover, 3, null);
            Assert.That(goal.hexRenderer.material.color, Is.EqualTo(Color.white));
            Physics.SyncTransforms();
            board.boardInput.PresentHover(ray, true);
            AssertOrange(goal, "Spectator's own pointer");
            board.boardInput.PresentHover(default, false);
            ShowPublic(withdrawn, 4, null);
            Assert.That(goal.transform.position.y, Is.EqualTo(guestHeights[System.Array.IndexOf(targets, goal)]));

            void ShowPublic(OnlineGroundPassState state, long sequence, Vector3Int? hover)
            {
                object[] args = { state, data.gameSettings, protocol.MatchId, sequence, null, hover, null, null, null, null };
                Assert.That(encode.Invoke(null, args), Is.True);
                foreach (var packet in stream.Encode((byte[])args[4])) stream.Receive(packet, packet.Length);
                Assert.That(stream.Latest["legalActions"], Is.Null);
                var publicState = project.Invoke(null, new object[] { stream.Latest, board.match.playerTokenManager });
                display.Invoke(board, new[] { publicState, stream.Latest });
            }
        }
        ApplyPublication(replica, board, withdrawn);
        Assert.That(targets.Select(cell => cell.transform.position.y), Is.EqualTo(guestHeights));
        Assert.That(targets.Select(cell => cell.HighlightReason), Has.None.EqualTo(baseReason));
        Assert.That(hostHeights, Is.EqualTo(unsetHeights), "The host restores the authored goal heights");

        void AssertOrange(HexCell cell, string context)
            => Assert.That(Vector4.Distance(cell.hexRenderer.material.color, orange), Is.LessThan(.001f), context);

        void Place(PlayerToken token, HexCell destination)
        {
            if (destination.GetOccupyingToken() is PlayerToken occupant && occupant != token)
            {
                var free = board.cells.First(cell => !cell.isOutOfBounds && cell.GetOccupyingToken() == null
                    && Mathf.Abs(cell.coordinates.z) > 8);
                Place(occupant, free);
            }

            token.SetCurrentHex(destination);
            destination.isAttackOccupied = token.isHomeTeam;
            destination.isDefenseOccupied = !token.isHomeTeam;
            token.isAttacker = token.isHomeTeam;
            token.transform.position = destination.GetHexCenter() + Vector3.up * .2f;
        }
    }
}
