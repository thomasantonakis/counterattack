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

    public IEnumerator RunRefereeingTeamShootout(bool eastGoal) => RunRefereeingTeamShootout(eastGoal, false);

    public IEnumerator RunShootoutKeeperStations(bool eastGoal) => RunRefereeingTeamShootout(eastGoal, true);

    private IEnumerator RunRefereeingTeamShootout(bool eastGoal, bool verifyKeeperSwaps)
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

        OnlineCommandStatus Control(bool home, string decision, string action)
        {
            var team = home ? OnlineTeam.Home : OnlineTeam.Away;
            var command = new OnlineMatchCommand(protocol.MatchId, pause.LastAcceptedSequence(team) + 1,
                pause.Revision, decision, action);
            return pause.Submit(home ? "h" : "a", command).Status;
        }

        manager.ShowOrderSelection();
        Vector3 fourthPosition = Position(0, -13);
        yield return WaitFor(() => At(fourth, fourthPosition), "R4 reaches the shootout position during order selection.");
        PlayerToken homeKeeper = manager.homeOrder.Single(token => token.IsGoalKeeper);
        PlayerToken awayKeeper = manager.awayOrder.Single(token => token.IsGoalKeeper);
        if (verifyKeeperSwaps)
        {
            int keeperSlot = manager.homeOrder.IndexOf(homeKeeper);
            if (keeperSlot != 1)
            {
                Assert.That(Control(true, "shootout-order",
                    $"shootout.swap:{homeKeeper.jerseyNumber}:{manager.homeOrder[1].jerseyNumber}"),
                    Is.EqualTo(OnlineCommandStatus.Accepted));
            }
        }
        Assert.That(Control(true, "shootout-order", "shootout.ready"), Is.EqualTo(OnlineCommandStatus.Accepted));
        Assert.That(Control(false, "shootout-order", "shootout.ready"), Is.EqualTo(OnlineCommandStatus.Accepted));
        Time.timeScale = 4f;

        Vector3 expectedWest = eastGoal ? Position(0, 0) : Position(-18, 7);
        Vector3 expectedEast = eastGoal ? Position(18, -7) : Position(0, 0);
        Vector3 expectedReferee = eastGoal ? Position(14, 6) : Position(-14, -6);
        yield return WaitFor(() => At(west, expectedWest) && At(east, expectedEast)
            && At(referee, expectedReferee) && board.match.shotManager.isWaitingForShotRoll,
            "The officials reach their shootout stations during staging.");
        Assert.That(At(fourth, fourthPosition), Is.True);

        if (verifyKeeperSwaps)
        {
            var shot = board.match.shotManager;
            var authority = new OnlineGroundPassAuthority(board.match, protocol);
            int goalColumn = eastGoal ? 18 : -18;
            int assistantRow = eastGoal ? -7 : 7;
            int waitingRow = eastGoal ? 8 : -8;
            var waitingHex = board.grid.GetHexCellAt(new Vector3Int(goalColumn, 0, waitingRow));
            Assert.That(waitingHex.isInPenaltyBox, Is.Zero);
            var assistant = eastGoal ? east : west;

            void AssertStation(PlayerToken keeper, int x, int z)
            {
                HexCell cell = board.grid.GetHexCellAt(new Vector3Int(x, 0, z));
                Assert.That(keeper.GetCurrentHex(), Is.SameAs(cell));
                Assert.That(cell.GetOccupyingToken(), Is.SameAs(keeper));
                Assert.That(At(keeper.transform, Position(x, z)), Is.True);
            }

            IEnumerator MissAndWaitForNextKick()
            {
                shot.StartCoroutine(shot.StartShotRoll(new RollInputOverride { hasOverride = true, roll = 1 }));
                Assert.That(shot.isWaitingForShotRoll, Is.False);
                OnlineGroundPassState result = null;
                yield return WaitFor(() =>
                {
                    result = pause.Capture(authority);
                    return result.rollPanel?.resultId > 0;
                }, "The real miss publishes a result");
                string dismiss = $"roll.dismiss:{result.rollPanel.resultId}";
                Assert.That(Control(true, "shared-pause", dismiss), Is.EqualTo(OnlineCommandStatus.Accepted));
                Assert.That(Control(false, "shared-pause", dismiss), Is.EqualTo(OnlineCommandStatus.Accepted));
                yield return WaitFor(() => shot.isWaitingForShotRoll, "The next kick reaches its roll");
            }

            Assert.That(At(assistant, Position(goalColumn, assistantRow)), Is.True);
            AssertStation(homeKeeper, goalColumn, waitingRow);
            AssertStation(awayKeeper, goalColumn, 0);

            yield return MissAndWaitForNextKick();
            AssertStation(homeKeeper, goalColumn, 0);
            AssertStation(awayKeeper, goalColumn, waitingRow);

            yield return MissAndWaitForNextKick();
            Assert.That(manager.currentShooter, Is.SameAs(homeKeeper));
            AssertStation(homeKeeper, eastGoal ? 14 : -14, 0);
            AssertStation(awayKeeper, goalColumn, 0);

            yield return MissAndWaitForNextKick();
            AssertStation(homeKeeper, goalColumn, 0);
            AssertStation(awayKeeper, goalColumn, waitingRow);
            yield break;
        }

        // Seed the score before the last home kick, then resolve through the shootout manager.
        manager.homeAttempts = 4;
        manager.awayAttempts = 4;
        manager.homeShootoutScore = 4;
        manager.awayShootoutScore = 3;
        manager.OnPenaltyShotResolved(true);

        yield return WaitFor(() => Vector3.Distance(west.position, expectedWest) > 0.01f
            && Vector3.Distance(east.position, expectedEast) > 0.01f
            && Vector3.Distance(referee.position, expectedReferee) > 0.01f,
            "The main and assistant referees leave their stations on shootout completion.");
        Assert.That(At(fourth, fourthPosition), Is.True);
        Assert.That(manager.isComplete, Is.True);
        Assert.That(manager.winnerIsHome, Is.True);

        yield return WaitFor(() => At(west, Position(-1, -13)) && At(east, Position(1, -13))
            && At(referee, Position(0, -12)) && At(fourth, Position(0, -13)),
            "All four officials reach their celebration positions.");
    }
}
