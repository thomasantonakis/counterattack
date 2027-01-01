using System.Collections;
using System.Linq;
using System.Reflection;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunReposition(string phase, int difficulty)
    {
        Board(1);
        match.difficulty_level = difficulty;
        bool goalkeeper = phase.EndsWith("GK");
        var player = Token("Mover", true, goalkeeper, goalkeeper ? 1 : 7);
        Place(player, Hex(-6));
        Place(attacker, Hex(-8));
        ball.PlaceAtCell(Hex(0));
        var origin = player.currentHex;
        var valid = Hex(0, 6);
        var invalid = attacker.currentHex;
        foreach (var cell in new[] { origin, valid, invalid }) cell.ResetHighlight();
        var original = origin.hexRenderer.material.color;
        var prior = valid.hexRenderer.material.color;
        var occupied = invalid.hexRenderer.material.color;
        var orange = new Color(1f,.48f,.05f);
        bool kickoff = phase == "opening" || phase == "post-goal";
        object manager;
        if (kickoff)
        {
            var setup = Add<KickoffManager>();
            setup.hexGrid = grid;
            match.kickoffManager = setup;
            if (phase == "opening") setup.StartPreKickoffPhase();
            else setup.StartPostGoalKickoffSetupPhase();
            manager = setup;
        }
        else
        {
            var setup = match.freeKickManager;
            setup.isActivated = setup.isWaitingForSetupPhase = true;
            setup.isCornerKick = phase.StartsWith("corner");
            match.currentState = goalkeeper ? MatchManager.GameState.FreeKickAttGK : MatchManager.GameState.FreeKickAtt1;
            manager = setup;
        }
        string select = kickoff ? "SelectToken" : "HandleSetupTokenSelection";
        Invoke(manager, select, player);
        AssertLegacyColor(origin, orange);
        Invoke(manager, "OnHoverReceived", null, valid);
        AssertLegacyColor(valid, difficulty < 3 ? orange : prior);
        AssertLegacyColor(origin, orange);
        if (kickoff)
        {
            Invoke(manager, "OnHoverReceived", attacker, invalid);
            AssertLegacyColor(invalid, difficulty < 3 ? orange : occupied);
            Invoke(manager, "OnHoverReceived", null, Hex(0));
            Assert.That(Vector4.Distance(Hex(0).hexRenderer.material.color, orange), Is.GreaterThan(.06f));
        }
        else Invoke(manager, "OnHoverReceived", attacker, invalid);
        AssertLegacyColor(invalid, occupied);
        AssertLegacyColor(valid, prior);
        if (!goalkeeper)
        {
            Invoke(manager, select, attacker);
            AssertLegacyColor(origin, original);
            AssertLegacyColor(invalid, orange);
        }
        Invoke(manager, "OnHoverReceived", null, valid);
        Invoke(manager, kickoff ? "DeactivateSetup" : "ResetMoves");
        AssertLegacyColor(valid, prior);
        AssertLegacyColor(invalid, occupied);
        AssertLegacyColor(origin, original);
        yield break;
    }
}

public sealed partial class OnlineFullRoomSceneFixture
{
    public IEnumerator RunOnlineReposition(bool away)
    {
        InitializeFixture();
        SuppressLegacyRoomRunner();
        var data = Data(16, false);
        data.gameSettings.playerAssistance = 2;
        var protocol = NativePresentationProtocol();
        yield return LoadNativeRoom(data, false, protocol.MatchId);
        var board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var authority = new OnlineGroundPassAuthority(board.match, protocol);
        pause = new OnlineSharedPause(protocol, board.match);
        var state = pause.Capture(authority);
        void Submit(string action)
        {
            bool home = state.owner == "Home";
            var sequence = protocol.LastAcceptedSequence(home ? OnlineTeam.Home : OnlineTeam.Away) + 1;
            Assert.That(authority.Submit(home ? "h" : "a", OnlineGroundPassMessage.Command(state, sequence, action).ToCommand()).Status,
                Is.EqualTo(OnlineCommandStatus.Accepted));
            state = pause.Capture(authority);
        }
        if (away) Submit("kickoff.confirm");
        Submit(state.legalActions.First(a => a.StartsWith("kickoff.player:")));
        var origin = board.match.kickoffManager.selectedToken.currentHex.coordinates;
        var target = board.cells.First(h => state.legalActions.Contains(OnlineGroundPassAuthority.KickoffMoveAction(h.coordinates.x,h.coordinates.z)));
        var destination = target.coordinates;
        var orange = new Color(1f,.48f,.05f);
        AssertColor(board.grid.GetHexCellAt(origin), orange);
        board.boardInput.samplePhysicalInput = false;
        ConfigureFixtureTeam(board, OnlineTeam.Home);
        board.controls.SetConnected(true);
        board.Display(state, "Host setup");
        var host = Hover(!away);
        if (away)
        {
            ConfigureFixtureTeam(board, OnlineTeam.Away);
            board.Display(state, "Away pointer source");
            var remote = Hover(true);
            board.boardInput.PresentHover(default, false);
            ConfigureFixtureTeam(board, OnlineTeam.Home);
            board.Display(state, "Host receiving Away");
            Receive(remote);
        }
        pause.Dispose();
        pause = null;
        yield return LoadPresentationGuest(data, protocol.MatchId, nativeRoom: true);
        board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        board.boardInput.samplePhysicalInput = false;
        ConfigureFixtureTeam(board, OnlineTeam.Away);
        board.controls.SetConnected(true);
        ApplyPublication(CreateResetReplica(protocol), board, state);
        AssertColor(board.grid.GetHexCellAt(origin), orange);
        Hover(away);
        if (!away) Receive(host);

        void Receive(OnlineRoomPointer pointer)
        {
            // Apply within the pointer lifetime even on a slow scene-load frame.
            board.pointers.ShowRemote(pointer, 1);
            typeof(OnlineRoomPointers).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(board.pointers, null);
            AssertColor(board.grid.GetHexCellAt(destination), orange);
            AssertColor(board.grid.GetHexCellAt(origin), orange);
        }

        OnlineRoomPointer Hover(bool owns)
        {
            var cell = board.grid.GetHexCellAt(destination);
            var prior = cell.hexRenderer.material.color;
            Physics.SyncTransforms();
            board.boardInput.PresentHover(new Ray(cell.GetHexCenter() + Vector3.up * 10f, Vector3.down), true);
            AssertColor(cell, owns ? orange : prior);
            var pointer = new OnlineRoomPointer { visible = true };
            typeof(OnlineBoardInput).GetMethod("CapturePointerHover", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(board.boardInput, new object[] { pointer });
            Assert.That(pointer.targetX, Is.EqualTo(owns ? (int?)destination.x : null));
            return pointer;
        }
    }
}
