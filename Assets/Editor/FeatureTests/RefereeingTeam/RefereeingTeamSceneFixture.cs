using System;
using System.Collections;
using System.Linq;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed partial class OnlineFullRoomSceneFixture
{
    public IEnumerator RunRefereeRestartTracking(string action)
    {
        InitializeFixture();
        SuppressLegacyRoomRunner();
        var protocol = NativePresentationProtocol();
        yield return LoadNativeRoom(Data(16, false), false, protocol.MatchId);
        var board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var match = board.match;
        var referee = Object.FindAnyObjectByType<MainRefereeToken>().transform;
        yield return null;
        Vector3 start = referee.position;
        Vector3Int startHex = board.grid.WorldToHexCoords(start);
        var header = match.movementPhaseManager.headerManager;
        int restartSide = startHex.x > 0 ? -1 : 1;
        HexCell spot;

        switch (action)
        {
            case "throw-in":
                spot = board.grid.GetHexCellAt(new Vector3Int(restartSide * 11, 0, restartSide * 12));
                match.ball.PlaceAtCell(spot);
                header.outOfBoundsManager.throwInManager.StartThrowInPreparation(
                    spot, match.teamInAttack, moveBallToHex: false);
                Assert.That(header.outOfBoundsManager.throwInManager.isWaitingForTakerSelection, Is.True);
                break;
            case "free-kick":
                spot = board.grid.GetHexCellAt(new Vector3Int(restartSide * 12, 0, restartSide * 8));
                match.freeKickManager.StartFreeKickPreparation(restartSpot: spot);
                Assert.That(match.freeKickManager.isWaitingForKickerSelection, Is.True);
                break;
            case "header":
                spot = board.tokens.Where(token => token.isPlaying && !token.IsGoalKeeper && token.GetCurrentHex() != null)
                    .Select(token => token.GetCurrentHex())
                    .OrderByDescending(hex => HexGridUtils.GetHexStepDistance(startHex, hex.coordinates))
                    .First();
                match.ball.PlaceAtCell(spot);
                match.hangingPassType = "aerial";
                header.StartCoroutine(header.FindEligibleHeaderTokens(spot));
                Assert.That(header.isActivated, Is.True);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action), action, null);
        }

        Assert.That(HexGridUtils.GetHexStepDistance(startHex, spot.coordinates), Is.GreaterThan(12));
        Time.timeScale = 4;
        float deadline = Time.realtimeSinceStartup + 10f;
        bool ReachedPosition()
        {
            Vector3Int coord = board.grid.WorldToHexCoords(referee.position);
            return MainRefereeToken.IsInsideTouchlineBuffer(coord)
                && MainRefereeToken.IsBallDistanceValid(coord, spot.coordinates, spot.isInFinalThird != 0)
                && Vector3.Distance(referee.position, board.grid.GetHexCenterForCoordinates(coord) + Vector3.up * 0.2f) < 0.015f;
        }

        while (!ReachedPosition() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(ReachedPosition(), Is.True, $"R should track the {action} ball while the action is open.");
        Assert.That(match.ball.GetCurrentHex(), Is.SameAs(spot), "The referee cannot alter the ball state.");
    }

    public IEnumerator RunRefereeingTeamShootout(bool eastGoal)
    {
        InitializeFixture();
        SuppressLegacyRoomRunner();
        var protocol = NativePresentationProtocol();
        var data = Data(16, false);
        yield return LoadNativeRoom(data, false, protocol.MatchId);
        var board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        pause = new OnlineSharedPause(protocol, board.match);
        var manager = board.match.OnlineShootoutManager;
        board.match.gameData.penaltyShootoutSetup = new PenaltyShootoutSetup
        {
            homeTakesFirstPenalty = true,
            useRightGoal = eastGoal
        };

        var officials = Object.FindAnyObjectByType<AssistantRefereeTeam>().transform;
        var west = officials.Find("AR2");
        var east = officials.Find("AR1");
        var referee = officials.Find("R");
        var fourth = officials.Find("R4");

        Vector3 Position(int x, int z) =>
            board.grid.GetHexCellAt(new Vector3Int(x, 0, z)).GetHexCenter() + Vector3.up * 0.2f;
        bool At(Transform official, Vector3 position) => Vector3.Distance(official.position, position) < 0.015f;
        IEnumerator WaitFor(Func<bool> ready, string assertion)
        {
            float deadline = Time.realtimeSinceStartup + 15f;
            while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(ready(), Is.True, assertion);
        }

        OnlineCommandStatus Ready(bool home)
        {
            var team = home ? OnlineTeam.Home : OnlineTeam.Away;
            var command = new OnlineMatchCommand(protocol.MatchId, pause.LastAcceptedSequence(team) + 1,
                pause.Revision, "shootout-order", "shootout.ready");
            return pause.Submit(home ? "h" : "a", command).Status;
        }

        manager.ShowOrderSelection();
        yield return null;
        Vector3 benchPosition = fourth.position;
        Assert.That(Ready(true), Is.EqualTo(OnlineCommandStatus.Accepted));
        Assert.That(Ready(false), Is.EqualTo(OnlineCommandStatus.Accepted));
        Time.timeScale = 4f;

        Vector3 expectedWest = eastGoal ? Position(0, 0) : Position(-18, 7);
        Vector3 expectedEast = eastGoal ? Position(18, -7) : Position(0, 0);
        Vector3 expectedReferee = eastGoal ? Position(14, 6) : Position(-14, -6);
        yield return WaitFor(() => At(west, expectedWest) && At(east, expectedEast)
            && At(referee, expectedReferee) && board.match.shotManager.isWaitingForShotRoll,
            "The officials reach their shootout stations during staging.");
        Assert.That(fourth.position, Is.EqualTo(benchPosition));

        // Seed the score before the last home kick, then resolve through the shootout manager.
        manager.homeAttempts = 4;
        manager.awayAttempts = 4;
        manager.homeShootoutScore = 4;
        manager.awayShootoutScore = 3;
        manager.OnPenaltyShotResolved(true);

        yield return WaitFor(() => Vector3.Distance(west.position, expectedWest) > 0.01f
            && Vector3.Distance(east.position, expectedEast) > 0.01f
            && Vector3.Distance(referee.position, expectedReferee) > 0.01f
            && Vector3.Distance(fourth.position, benchPosition) > 0.01f,
            "All four officials leave their stations on shootout completion.");
        Assert.That(manager.isComplete, Is.True);
        Assert.That(manager.winnerIsHome, Is.True);

        yield return WaitFor(() => At(west, Position(-1, -13)) && At(east, Position(1, -13))
            && At(referee, Position(0, -12)) && At(fourth, Position(1, -13) + Vector3.forward * 0.35f),
            "All four officials reach their celebration positions.");
    }
}
