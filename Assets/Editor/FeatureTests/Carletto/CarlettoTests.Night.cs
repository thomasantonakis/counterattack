using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>The owner's verdicts of 2 January 2027 on the first night league (288 matches). Every board is the recorded one, with Carletto as A.</summary>
public sealed partial class CarlettoTests
{
    private const string AuroraSquads = "H1:5,1,0,0,4,0,5,6,2 H2:5,1,4,4,6,1,0,0,0 H3:5,3,4,3,6,1,0,0,0 H4:5,2,4,4,5,2,0,0,0 H5:5,1,5,3,5,4,0,0,0 H6:5,2,3,4,6,3,0,0,0 H7:4,5,1,3,6,4,0,0,0 H8:6,3,3,3,4,3,0,0,0 H9:4,2,1,6,4,5,0,0,0 H10:4,6,1,3,5,4,0,0,0 H11:5,3,2,2,6,5,0,0,0 A1:6,2,0,0,6,0,5,5,4 A2:5,1,3,4,6,1,0,0,0 A3:5,4,3,4,5,2,0,0,0 A4:4,1,5,6,4,2,0,0,0 A5:5,4,3,4,6,5,0,0,0 A6:4,4,3,3,6,4,0,0,0 A7:5,3,1,5,4,4,0,0,0 A8:5,4,3,3,5,4,0,0,0 A9:5,4,1,4,5,5,0,0,0 A10:5,5,1,3,6,4,0,0,0 A11:4,5,1,2,5,4,0,0,0";
    private const string InvernessSquads = "H1:6,2,0,0,6,0,5,5,4 H2:5,1,3,4,6,1,0,0,0 H3:5,4,3,4,5,2,0,0,0 H4:4,1,5,6,4,2,0,0,0 H5:5,4,3,4,6,5,0,0,0 H6:4,4,3,3,6,4,0,0,0 H7:5,3,1,5,4,4,0,0,0 H8:5,4,3,3,5,4,0,0,0 H9:5,4,1,4,5,5,0,0,0 H10:5,5,1,3,6,4,0,0,0 H11:4,5,1,2,5,4,0,0,0 A1:5,1,0,0,4,0,5,6,2 A2:5,1,4,4,6,1,0,0,0 A3:5,3,4,3,6,1,0,0,0 A4:5,2,4,4,5,2,0,0,0 A5:5,1,5,3,5,4,0,0,0 A6:5,2,3,4,6,3,0,0,0 A7:4,5,1,3,6,4,0,0,0 A8:6,3,3,3,4,3,0,0,0 A9:4,2,1,6,4,5,0,0,0 A10:4,6,1,3,5,4,0,0,0 A11:5,3,2,2,6,5,0,0,0";

    // ---- Match 138 and 90: the goalkeeper comes for a throw-in near the own goal ----

    private const string ThrowNearTheBox = "H1:-15,0 H2:-6,-10 H3:-5,5 H4:-6,3 H5:-5,-4 H6:-6,-1 H7:-2,-7 H8:-2,2 H9:1,4 H10:2,-3 H11:2,8 A1:14,-1 A2:2,7 A3:4,-10 A4:4,-5 A5:2,-2 A6:0,1 A7:-4,5 A8:-4,-1 A9:-8,0 A10:-7,7 A11:17,12";
    private const string ThrowAtTheLine = "H1:-14,1 H2:-4,-7 H3:-4,4 H4:-6,2 H5:-6,-3 H6:3,-4 H7:2,-10 H8:7,-1 H9:3,0 H10:5,-4 H11:7,9 A1:14,-1 A2:7,4 A3:5,-10 A4:7,-5 A5:7,0 A6:1,0 A7:-4,9 A8:1,-4 A9:-8,1 A10:13,12 A11:-2,-8";

    private int KeeperAway() => TacticalBoard.Distance(players["A1"].GetCurrentHex(), board.ball.GetCurrentHex());

    /// <summary>"Kuzmic should have been brought close to offer options. If he had come close in both MPs, Ulisses could only mark one of Abraham and Kuzmic."</summary>
    [Test]
    public void TheGoalkeeperComesCloseInBothPhasesBeforeTheThrow([Values(1, -1)] int side, [Values(false, true)] bool nearTheBox, [Values(ManagerTactics.TedLasso, ManagerTactics.Carletto)] int generation)
    {
        Moment(side, true, nearTheBox ? (17, 12) : (13, 12), nearTheBox ? ThrowNearTheBox : ThrowAtTheLine, AuroraSquads);
        Throws(nearTheBox ? "A11" : "A10");
        int before = KeeperAway();
        var manager = Manager(generation);
        string taker = nearTheBox ? "A11" : "A10";
        MovementPhase(manager, 4, true, taker);
        int between = KeeperAway();
        MovementPhase(manager, 4, true, taker);
        TestContext.WriteLine($"goalkeeper {before}, {between}, {KeeperAway()} hexes from the ball");
        if (generation == ManagerTactics.TedLasso) { Assert.That(KeeperAway(), Is.EqualTo(before), "Ted plays on as he did"); return; }
        Assert.That(between, Is.LessThan(before));
        Assert.That(KeeperAway(), Is.LessThanOrEqualTo(6), "within reach of a throw");
    }

    [Test]
    public void TheGoalkeeperStaysInGoalForAThrowFarAway([Values(1, -1)] int side)
    {
        Moment(side, true, (-13, 12), ThrowAtTheLine.Replace("A10:13,12", "A10:-13,12"), AuroraSquads);
        Throws("A10");
        int from = Real(players["A1"].GetCurrentHex()).x;
        MovementPhase(Manager(ManagerTactics.Carletto), 4, true, "A10");
        Assert.That(Real(players["A1"].GetCurrentHex()).x, Is.EqualTo(from));
    }

    /// <summary>"You should not trap yourself and use the usually unmarked gk if needed."</summary>
    [Test]
    public void TheThrowGoesToTheFreeGoalkeeperAndNotToTheMarkedMan([Values(1, -1)] int side)
    {
        Moment(side, true, (17, 12), ThrowNearTheBox.Replace("A1:14,-1", "A1:17,7").Replace("A2:2,7", "A2:11,9").Replace("H11:2,8", "H11:12,9"), AuroraSquads);
        var throws = Throws("A11");
        throws.isWaitingForOptionalMovementDecision = true;
        var carletto = Manager(ManagerTactics.Carletto);
        Assert.That(Choose(carletto, new[] { Key("M", RoomActionType.StartMovement), Key("T", RoomActionType.ThrowIn) }).key, Is.EqualTo("T"));
        throws.isActivated = false;
        board.match.groundBallManager = new GameObject("Throw-ins").AddComponent<GroundBallManager>();
        (board.match.groundBallManager.isActivated, board.match.groundBallManager.imposedDistance) = (true, 6);
        Assert.That(Choose(carletto, ThrowsToFeet(), 2).targetHex.GetOccupyingToken(), Is.SameAs(players["A1"]));
    }

    // ---- Match 253: who runs back ----

    private const string SoaresBreaks = "H1:-16,-2 H2:-3,-7 H3:-3,6 H4:-9,-2 H5:0,-10 H6:1,-4 H7:5,-11 H8:0,1 H9:7,0 H10:7,-7 H11:3,7 A1:14,-1 A2:4,6 A3:-1,-10 A4:-3,-10 A5:1,-3 A6:4,1 A7:-2,10 A8:-1,-8 A9:1,-10 A10:-11,2 A11:-16,-7";

    /// <summary>"32:20 Pavlovic is moved back instead of faster and better tackler Murphy."</summary>
    [Test]
    public void TheFasterAndBetterTacklerRunsBack([Values(1, -1)] int side)
    {
        Moment(side, false, (7, -7), SoaresBreaks, InvernessSquads);
        var (murphy, pavlovic) = (players["A5"].GetCurrentHex(), players["A9"].GetCurrentHex());
        MovementPhase(Manager(ManagerTactics.Carletto), 5, false);
        Assert.That(Real(players["A5"].GetCurrentHex()).x, Is.GreaterThanOrEqualTo(Real(murphy).x + 3), "Murphy (pace 5, tackling 5) runs back");
        Assert.That(players["A9"].GetCurrentHex(), Is.EqualTo(pavlovic), "and Pavlovic (pace 4, tackling 1) does not");
    }

    /// <summary>In the match Murphy had just jumped for a header, and whoever jumped sits out the next phase. Others with tackling 4 could still go.</summary>
    [Test]
    public void WithoutMurphyAnotherGoodTacklerRunsBack([Values(1, -1)] int side, [Values(ManagerTactics.TedLasso, ManagerTactics.Carletto)] int generation)
    {
        Moment(side, false, (7, -7), SoaresBreaks, InvernessSquads);
        var pavlovic = players["A9"].GetCurrentHex();
        var tacklers = new[] { "A2", "A3", "A4" }.ToDictionary(shirt => shirt, shirt => players[shirt].GetCurrentHex());
        MovementPhase(Manager(generation), 5, false, "A5");
        TestContext.WriteLine($"generation {generation}: Pavlovic moved {players["A9"].GetCurrentHex() != pavlovic}");
        if (generation == ManagerTactics.TedLasso) return;
        Assert.That(tacklers.Any(before => players[before.Key].GetCurrentHex() != before.Value), Is.True, "somebody with tackling 4 goes");
        Assert.That(players["A9"].GetCurrentHex(), Is.EqualTo(pavlovic), "Pavlovic does not");
    }

    // ---- Match 129: the free kick, and the goalkeeper who dives ----

    private const string AnArcAroundTheKicker = "H1:-16,-2 H2:-7,-11 H3:-6,9 H4:-6,4 H5:-6,-6 H6:-8,-7 H7:-9,-9 H8:-6,-4 H9:6,5 H10:-3,-7 H11:-1,9 A1:14,-2 A2:-6,3 A3:1,-12 A4:7,-6 A5:-8,-10 A6:-1,4 A7:-8,-8 A8:1,-8 A9:-6,0 A10:-2,1 A11:-5,-9";
    private const string AloneWithTheGoalkeeper = "H1:-18,-1 H2:-4,-8 H3:-6,9 H4:-7,5 H5:-3,5 H6:-8,-6 H7:4,4 H8:-5,3 H9:6,0 H10:2,-1 H11:0,6 A1:14,-1 A2:6,10 A3:6,-9 A4:6,-4 A5:6,6 A6:2,5 A7:0,9 A8:-1,0 A9:-16,-6 A10:-2,4 A11:-7,-7";

    /// <summary>"Ted built an arc around the kicker and left Pavlovic alone. A HP to Pav and he heads it to a space, or a pass back to Noruega."</summary>
    [Test]
    public void TheFreeKickGoesOverTheArcBackOrToAShot([Values(1, -1)] int side)
    {
        FreeKick(side, true, AnArcAroundTheKicker, MatchManager.GameState.FreeKickExecution, InvernessSquads, (-5, -9));
        var carletto = Manager(ManagerTactics.Carletto);
        string key = Choose(carletto, Kicks()).key;
        Assert.That(key, Is.EqualTo("C").Or.EqualTo("P"));
        var type = key == "C" ? RoomActionType.HighPass : RoomActionType.GroundPass;
        var ball = board.ball.GetCurrentHex();
        var to = Choose(carletto, HexGrid.GetHexesInRange(board.match.hexGrid, ball, key == "C" ? 15 : 11).Where(hex => hex != ball && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.GetOccupyingToken()?.isAttacker != false)
            .Select(hex => new RoomActionCandidate { manager = nameof(FreeKickManager), actionType = type, step = RoomDecisionStep.ChooseTarget, targetHex = hex, isExecutableNow = true }), 2).targetHex;
        if (key == "C") { Assert.That(TacticalBoard.Distance(to, players["A9"].GetCurrentHex()), Is.LessThanOrEqualTo(3), "Pavlovic heads it"); return; }
        // Through the arc even the pass back to Noruega is cut out three times in ten. A pass forward at the same risk has to end in a shot.
        var now = new TacticalBoard(board.match, new ManagerTactics { generation = ManagerTactics.Carletto });
        var noruega = players["A10"].GetCurrentHex();
        float shot = players.Where(p => p.Key[0] == 'A' && p.Key != "A1" && p.Key != "A11" && TacticalBoard.Distance(p.Value.GetCurrentHex(), to) <= p.Value.pace).Select(p => now.Snapshot(p.Value, to)).DefaultIfEmpty(0f).Max();
        TestContext.WriteLine($"to {Real(to)}: gets through {now.PassChanceByTheRules(to):0.00}, to Noruega {now.PassChanceByTheRules(noruega):0.00}, snapshot after it {shot:0.00}");
        Assert.That(now.PassChanceByTheRules(to), Is.GreaterThanOrEqualTo(now.PassChanceByTheRules(noruega) - .01f), "no riskier than the pass back");
        Assert.That(to == noruega || shot > .15f, Is.True, "back, or to somebody who shoots");
    }

    /// <summary>"Toothnail is wrongly left behind to cover McN": whoever stays behind stands on the goal side of the finisher they left upfield.</summary>
    [Test]
    public void WhoeverStaysBehindMarksTheirFinisher([Values(1, -1)] int side)
    {
        FreeKick(side, true, AnArcAroundTheKicker, MatchManager.GameState.FreeKickAtt1, InvernessSquads, (-5, -9));
        long situation = 0;
        Place(Manager(ManagerTactics.Carletto), "A", 7, ref situation);
        Assert.That(players.Where(p => p.Key[0] == 'A' && p.Key != "A1").Any(p => TacticalBoard.Distance(p.Value.GetCurrentHex(), players["H9"].GetCurrentHex()) <= 2
            && Real(p.Value.GetCurrentHex()).x >= 6), Is.True);
    }

    /// <summary>"McN should have taken a shot (on a 5) instead of going into Aziz's diving (as he dribbles on a 4)." Here he is Carletto's.</summary>
    [Test]
    public void AloneWithTheGoalkeeperHeShoots([Values(1, -1)] int side)
    {
        Moment(side, true, (-16, -6), AloneWithTheGoalkeeper, AuroraSquads);
        Assert.That(Choose(Manager(ManagerTactics.Carletto), FreePlay().Append(Key("S", RoomActionType.Shot))).key, Is.EqualTo("S"));
    }
}
