using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>Moments the owner judged on 31 December, from the 144 matches of Ted Lasso against Mike Bassett. Ted is the CPU on every board.</summary>
public sealed partial class TedLassoTests
{
    private const string InvernessIsTed = "H1:6,2,0,0,6,0,5,5,4 H2:5,1,3,4,6,1,0,0,0 H3:5,4,3,4,5,2,0,0,0 H4:4,1,5,6,4,2,0,0,0 H5:5,4,3,4,6,5,0,0,0 H6:4,4,3,3,6,4,0,0,0 H7:5,3,1,5,4,4,0,0,0 H8:5,4,3,3,5,4,0,0,0 H9:5,4,1,4,5,5,0,0,0 H10:5,5,1,3,6,4,0,0,0 H11:4,5,1,2,5,4,0,0,0 A1:5,1,0,0,4,0,5,6,2 "
        + "A2:5,1,4,4,6,1,0,0,0 A3:5,3,4,3,6,1,0,0,0 A4:5,2,4,4,5,2,0,0,0 A5:5,1,5,3,5,4,0,0,0 A6:5,2,3,4,6,3,0,0,0 A7:4,5,1,3,6,4,0,0,0 A8:6,3,3,3,4,3,0,0,0 A9:4,2,1,6,4,5,0,0,0 A10:4,6,1,3,5,4,0,0,0 A11:5,3,2,2,6,5,0,0,0";
    private const string AuroraIsTed = "H1:5,1,0,0,4,0,5,6,2 H2:5,1,4,4,6,1,0,0,0 H3:5,3,4,3,6,1,0,0,0 H4:5,2,4,4,5,2,0,0,0 H5:5,1,5,3,5,4,0,0,0 H6:5,2,3,4,6,3,0,0,0 H7:4,5,1,3,6,4,0,0,0 H8:6,3,3,3,4,3,0,0,0 H9:4,2,1,6,4,5,0,0,0 H10:4,6,1,3,5,4,0,0,0 H11:5,3,2,2,6,5,0,0,0 A1:6,2,0,0,6,0,5,5,4 "
        + "A2:5,1,3,4,6,1,0,0,0 A3:5,4,3,4,5,2,0,0,0 A4:4,1,5,6,4,2,0,0,0 A5:5,4,3,4,6,5,0,0,0 A6:4,4,3,3,6,4,0,0,0 A7:5,3,1,5,4,4,0,0,0 A8:5,4,3,3,5,4,0,0,0 A9:5,4,1,4,5,5,0,0,0 A10:5,5,1,3,6,4,0,0,0 A11:4,5,1,2,5,4,0,0,0";

    private const string TheBallGoesOut = "H1:-18,2 H2:-6,-7 H3:-15,6 H4:-11,0 H5:-17,7 H6:-11,7 H7:-6,-9 H8:-13,9 H9:4,-2 H10:-12,5 H11:-16,10 A1:14,0 "
        + "A2:5,6 A3:5,-13 A4:-13,3 A5:-18,12 A6:-4,5 A7:-16,6 A8:-8,8 A9:-12,6 A10:-8,6 A11:-2,-10";
    private const string BeforeTheThrow = "H1:-14,-2 H2:-6,-7 H3:-15,6 H4:-6,1 H5:-17,7 H6:-5,4 H7:-6,-9 H8:-7,6 H9:4,-2 H10:-7,1 H11:-10,7 A1:14,0 "
        + "A2:5,6 A3:15,-13 A4:-12,-2 A5:-12,10 A6:-4,5 A7:-16,6 A8:-7,2 A9:-10,1 A10:-3,2 A11:-2,-10";
    private const string NobodyInRange = "H1:-14,-2 H2:-6,-7 H3:-15,6 H4:-6,1 H5:-17,7 H6:-3,0 H7:-2,-8 H8:-1,4 H9:4,-2 H10:-5,-2 H11:-5,4 A1:14,0 "
        + "A2:5,6 A3:15,-13 A4:-11,-1 A5:-11,5 A6:-2,6 A7:-16,6 A8:-4,-1 A9:-8,-3 A10:-3,2 A11:0,-9";
    private const string TheBallLiesThere = "H1:-14,-1 H2:-6,-7 H3:-15,6 H4:-6,1 H5:-17,7 H6:-3,0 H7:-2,-8 H8:-1,4 H9:4,-2 H10:-5,-2 H11:-5,4 A1:14,0 "
        + "A2:5,6 A3:15,-13 A4:-11,-1 A5:-11,5 A6:-2,6 A7:-16,6 A8:-4,-1 A9:-8,-3 A10:-3,2 A11:0,-9";

    // ---- Throw-ins ----

    /// <summary>The game's own throw-in manager, on the board. It is destroyed with the test.</summary>
    private ThrowInManager Throws(string taker)
    {
        var throws = new GameObject("Throw-ins").AddComponent<ThrowInManager>();
        throws.isActivated = true;
        throws.selectedThrower = taker == null ? null : players[taker];
        return throws;
    }

    [TearDown]
    public void RemoveThrowIns()
    {
        foreach (var throws in Object.FindObjectsByType<ThrowInManager>()) if (throws.name == "Throw-ins") Object.DestroyImmediate(throws.gameObject);
    }

    /// <summary>League 8, match 16: "bring a player to take the throw in that is far and a good dribbler. This way you keep your nearest players close by".</summary>
    [Test]
    public void AGoodDribblerFromFarAwayTakesTheThrow([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        Moment(side, true, (15, -13), TheBallGoesOut, AuroraIsTed);
        Throws(null);
        var ball = At(15, -13);
        var near = players.Where(p => p.Key[0] == 'A' && p.Key != "A1").OrderBy(p => TacticalBoard.Distance(p.Value.GetCurrentHex(), ball)).Select(p => p.Key).ToList();
        var chosen = Choose(ted ? Ted() : Mike(), players.Where(p => p.Key[0] == 'A' && p.Key != "A1").Select(p => new RoomActionCandidate {
            manager = nameof(ThrowInManager), actionType = RoomActionType.ThrowIn, step = RoomDecisionStep.ChooseActor, actor = p.Value, targetToken = p.Value, isExecutableNow = true }));
        TestContext.WriteLine("taker " + chosen.actor.playerName + ", nearest " + string.Join(" ", near.Take(3)));
        if (!ted) { Assert.That(chosen.actor, Is.SameAs(players["A3"]), "as in the match"); return; }
        Assert.That(chosen.actor.dribbling, Is.GreaterThanOrEqualTo(4));
        Assert.That(near.Take(3).Select(shirt => players[shirt]), Has.No.Member(chosen.actor), "the nearest stay as passing options");
    }

    /// <summary>In 39 of the 43 throw-ins Ted took in 144 matches nobody stood within the six hexes a throw goes.</summary>
    [Test]
    public void BeforeAThrowSomebodyComesWithinReach([Values(1, -1)] int side)
    {
        Moment(side, true, (15, -13), BeforeTheThrow.Replace("A3:15,-13", "A3:5,-13").Replace("A10:-3,2", "A10:15,-13"), AuroraIsTed);
        Throws("A10");
        MovementPhase(Ted(), 4, true, "A10");
        var ball = At(15, -13);
        var offers = players.Where(p => p.Key[0] == 'A' && p.Key != "A10" && TacticalBoard.Distance(p.Value.GetCurrentHex(), ball) <= 6).Select(p => p.Key).ToList();
        Assert.That(offers, Is.Not.Empty);
        Assert.That(Real(players["A3"].GetCurrentHex()).x, Is.GreaterThan(5), "the nearest comes to the ball");
    }

    /// <summary>"TI plays a mandatory MP, and then another optional one. Delgado chose to skip the 2nd MP ... this was the first mistake."</summary>
    [Test]
    public void WithNobodyInReachTheTeamMovesOnceMoreBeforeTheThrow([Values(1, -1)] int side, [Values(false, true)] bool ted, [Values(false, true)] bool inReach)
    {
        Moment(side, true, (15, -13), inReach ? NobodyInRange.Replace("A11:0,-9", "A11:11,-10") : NobodyInRange, AuroraIsTed);
        Throws("A3").isWaitingForOptionalMovementDecision = true;
        var chosen = Choose(ted ? Ted() : Mike(), new[] { Key("M", RoomActionType.StartMovement), Key("T", RoomActionType.ThrowIn) });
        Assert.That(chosen.key, Is.EqualTo(ted && !inReach ? "M" : "T"));
    }

    private const string TwoMenAreMarked = "H1:-14,2 H2:-6,-8 H3:-6,8 H4:-5,3 H5:-6,-2 H6:1,-4 H7:1,-7 H8:8,4 H9:1,8 H10:6,1 H11:9,11 A1:14,-1 "
        + "A2:2,10 A3:2,-9 A4:5,-5 A5:8,3 A6:1,2 A7:-3,10 A8:-5,-5 A9:-7,-3 A10:12,12 A11:-3,-9";

    private RoomActionCandidate[] ThrowOrMove() => new[] { Key("M", RoomActionType.StartMovement), Key("T", RoomActionType.ThrowIn) };

    private List<RoomActionCandidate> ThrowsToFeet(int range = 6)
    {
        var from = board.ball.GetCurrentHex();
        return HexGrid.GetHexesInRange(board.match.hexGrid, from, range).Where(hex => hex != null && hex != from && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.GetOccupyingToken()?.isAttacker != false)
            .Select(hex => new RoomActionCandidate { manager = nameof(GroundBallManager), actionType = RoomActionType.GroundPass, step = RoomDecisionStep.ChooseTarget, targetHex = hex, isExecutableNow = true }).ToList();
    }

    /// <summary>
    /// League TedProof4_1, match 8, and the owner's order: feet, then a short throw that somebody picks up and keeps, and only then the other phase.
    /// Without the opponents near the ball a team-mate who is out of reach runs to a short throw.
    /// </summary>
    [Test]
    public void AShortThrowIntoSpaceComesBeforeTheOtherPhase([Values(1, -1)] int side, [Values(false, true)] bool closedDown)
    {
        Moment(side, true, (12, 12), closedDown ? TwoMenAreMarked : TwoMenAreMarked.Replace("H11:9,11", "H11:-2,8").Replace("H8:8,4", "H8:-1,5").Replace("H10:6,1", "H10:-1,1").Replace("H9:1,8", "H9:-4,6")
            .Replace("A5:8,3", "A5:8,5"), AuroraIsTed);
        Throws("A10").isWaitingForOptionalMovementDecision = true;
        var ted = Ted();
        Assert.That(TacticalBoard.Distance(players["A5"].GetCurrentHex(), At(12, 12)), Is.GreaterThan(6), "nobody is in reach");
        Assert.That(Choose(ted, ThrowOrMove()).key, Is.EqualTo(closedDown ? "M" : "T"));
        if (closedDown) return;
        // The game closes the throw-in as soon as the throw to feet is chosen, and then asks for the hex.
        Object.FindAnyObjectByType<ThrowInManager>().isActivated = false;
        board.match.groundBallManager = new GameObject("Throw-ins").AddComponent<GroundBallManager>();
        (board.match.groundBallManager.isActivated, board.match.groundBallManager.imposedDistance) = (true, 6);
        var to = Choose(ted, ThrowsToFeet(), 2).targetHex;
        Assert.That(to.GetOccupyingToken(), Is.Null);
        int First(char team) => players.Where(p => p.Key[0] == team && p.Key != "A1" && p.Key != "A10").Min(p => TacticalBoard.Distance(p.Value.GetCurrentHex(), to));
        Assert.That(players.Any(p => p.Key[0] == 'A' && p.Key != "A1" && p.Key != "A10" && TacticalBoard.Distance(p.Value.GetCurrentHex(), to) <= p.Value.pace), Is.True, "a team-mate gets there");
        Assert.That(First('H'), Is.GreaterThan(1), "and no opponent stands next to it");
    }

    /// <summary>"Pass the ball to teammate and back to the taker, who I remind you needs to be a good dribbler."</summary>
    [Test]
    public void TheMarkedTeamMatePlaysItBackToTheTaker([Values(1, -1)] int side)
    {
        const string marked = "H1:-14,2 H2:-6,-8 H3:-6,8 H4:-5,3 H5:-6,-2 H6:1,-4 H7:1,-7 H8:4,8 H9:-3,2 H10:4,5 H11:5,4 A1:14,-1 "
            + "A2:-6,-10 A3:2,-9 A4:8,7 A5:9,-6 A6:-1,-2 A7:-3,10 A8:-5,-5 A9:-7,-3 A10:11,12 A11:-3,-9";
        Moment(side, true, (11, 12), marked, AuroraIsTed);
        var throws = Throws("A10");
        throws.isWaitingForOptionalMovementDecision = true;
        var ted = Ted();
        Assert.That(Choose(ted, ThrowOrMove()).key, Is.EqualTo("T"));
        throws.isActivated = false;
        // The throw has arrived at Marell, who dribbles badly and has three opponents near him.
        Moment(side, true, (8, 7), marked, AuroraIsTed);
        Assert.That(Choose(ted, FreePlay(), 2).key, Is.EqualTo("P"));
        Assert.That(Choose(ted, ThrowsToFeet(11), 3).targetHex.GetOccupyingToken(), Is.SameAs(players["A10"]));
    }

    /// <summary>
    /// League TedProof4_4, match 16, 19:25: "He should be used as the first move to balance the defence and expose McN, Soares, Paterson and Gilbert."
    /// Kalla alone stood behind the line and played all four of them onside. That was Mike's team, and here it is Ted's.
    /// </summary>
    [Test]
    public void ThePasserStepsUpIntoTheLineAfterHisPass([Values(1, -1)] int side)
    {
        const string afterThePass = "H1:-17,1 H2:-6,-11 H3:-5,6 H4:-8,3 H5:-6,-3 H6:3,-5 H7:6,-10 H8:-1,4 H9:6,4 H10:6,-2 H11:1,10 A1:14,-2 "
            + "A2:1,6 A3:5,-11 A4:1,-1 A5:1,3 A6:-1,1 A7:-4,9 A8:-4,-2 A9:-9,-4 A10:-7,3 A11:-3,-11";
        Moment(side, true, (-6, -5), afterThePass, InvernessIsTed);
        MovementPhase(Ted(), 4, true);
        int line = players.Where(p => p.Key[0] == 'A' && p.Key != "A1").Max(p => Real(p.Value.GetCurrentHex()).x);
        var behindIt = new[] { "H6", "H7", "H9", "H10" }.Where(shirt => Real(players[shirt].GetCurrentHex()).x > line).ToList();
        TestContext.WriteLine($"line at {line}, Kalla at {Real(players["A3"].GetCurrentHex())}");
        Assert.That(behindIt, Has.Count.EqualTo(4), "all four stand offside");
    }

    private const string StewartWaitsForTheCross = "H1:-14,-1 H2:12,-10 H3:-4,6 H4:-7,-4 H5:18,-12 H6:18,-4 H7:17,-7 H8:15,-3 H9:12,-6 H10:12,0 H11:17,2 "
        + "A1:18,-2 A2:11,4 A3:15,-11 A4:9,-7 A5:16,-10 A6:3,1 A7:-2,7 A8:16,-7 A9:-2,1 A10:-2,-2 A11:17,-9";

    /// <summary>League TedProof4_1, match 9: "Ted is fully covering the short passes, but ignores the HP options." The last two free moves went to Nazef and Jansen, and Stewart headed alone.</summary>
    [Test]
    public void TheHeaderAtACornerIsMarked([Values(1, -1)] int side)
    {
        Moment(side, false, (18, -12), StewartWaitsForTheCross, InvernessIsTed);
        board.match.freeKickManager.isActivated = board.match.freeKickManager.isCornerKick = true;
        board.match.currentState = MatchManager.GameState.FreeKickDef2;
        var ted = Ted();
        RoomActionCandidate SetUp(PlayerToken player, HexCell hex) => new() { manager = nameof(FreeKickManager), actionType = RoomActionType.FreeKick, targetHex = hex,
            step = hex == null ? RoomDecisionStep.ChooseActor : RoomDecisionStep.ChooseTarget, actor = player, targetToken = hex == null ? player : null, isExecutableNow = true };
        var waiting = players.Where(p => p.Key[0] == 'A' && p.Key != "A1").Select(p => p.Value).ToList();
        for (int move = 0; move < 2; move++)
        {
            var player = Choose(ted, waiting.Select(p => SetUp(p, null)), 2 * move + 1).actor;
            var free = board.grid.cells.Cast<HexCell>().Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.GetOccupyingToken() == null);
            board.Place(player, Choose(ted, free.Select(hex => SetUp(player, hex)), 2 * move + 2).targetHex);
            waiting.Remove(player);
            TestContext.WriteLine($"{player.playerName} to {Real(player.GetCurrentHex())}");
        }
        int Closest(string shirt) => players.Where(p => p.Key[0] == 'A' && p.Key != "A1").Min(p => TacticalBoard.Distance(p.Value.GetCurrentHex(), players[shirt].GetCurrentHex()));
        // Everybody within two hexes jumps.
        foreach (string shirt in new[] { "H7", "H8" }) Assert.That(Closest(shirt), Is.LessThanOrEqualTo(2), $"somebody jumps with {shirt}");
    }

    /// <summary>
    /// League TedProof4_1, match 14, added time and 0-0: "Spearman's reposition is idiotic. No need to go that far back." Four on the halfway line, five
    /// slightly higher and only the taker on the spot. Earlier in the match the five wait at the edge of the box.
    /// </summary>
    [Test]
    public void ThePenaltyLineUp([Values(1, -1)] int side, [Values(false, true)] bool late)
    {
        Moment(side, true, (-14, 0), "H1:-18,0 H2:-2,-9 H3:-17,9 H4:14,3 H5:6,-1 H6:1,-4 H7:3,-8 H8:-10,4 H9:2,1 H10:4,1 H11:3,3 A1:14,-1 A2:4,6 A3:5,-10 "
            + "A4:6,-6 A5:-14,0 A6:-5,9 A7:-14,6 A8:-12,1 A9:-16,-4 A10:-12,4 A11:-4,-4", AuroraIsTed);
        TheClockShows(2, late ? 44 : 10);
        var penalty = board.match.penaltyKickManager = new GameObject("Throw-ins").AddComponent<PenaltyKickManager>();
        RoomActionCandidate SetUp(PlayerToken player, HexCell hex) => new() { manager = nameof(PenaltyKickManager), actionType = RoomActionType.SetupMove, targetHex = hex,
            step = hex == null ? RoomDecisionStep.ChooseActor : RoomDecisionStep.ChooseTarget, actor = player, isExecutableNow = true };
        var enter = new RoomActionCandidate { manager = nameof(PenaltyKickManager), actionType = RoomActionType.PenaltyKick, step = RoomDecisionStep.Confirm, key = "Enter", isExecutableNow = true };
        var ted = Ted();
        var team = players.Where(p => p.Key[0] == 'A' && p.Key != "A1" && p.Key != "A5").Select(p => p.Value).ToList();
        int moves = 0;
        for (; moves < 15; moves++)
        {
            var actors = team.Select(p => SetUp(p, null)).Append(enter).ToList();
            var chosen = Choose(ted, actors, 2 * moves + 1);
            if (chosen.key == "Enter") break;
            var player = chosen.actor;
            penalty.selectedToken = player;
            var free = board.grid.cells.Cast<HexCell>().Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.GetOccupyingToken() == null
                && hex.isInPenaltyBox != -side && hex.isInCircle != -side);
            board.Place(player, Choose(ted, free.Select(hex => SetUp(null, hex)).Concat(actors), 2 * moves + 2).targetHex);
            penalty.selectedToken = null;
        }
        Assert.That(moves, Is.LessThanOrEqualTo(9), "everybody goes once");
        var columns = team.Select(p => -Real(p.GetCurrentHex()).x).OrderBy(x => x).ToList();
        TestContext.WriteLine("columns " + string.Join(" ", columns));
        Assert.That(columns.Take(4), Is.All.InRange(-1, 1), "four on the halfway line");
        Assert.That(columns.Skip(4), Is.All.InRange(late ? 3 : 7, late ? 5 : 12));
    }

    private void TheClockShows(int half, float minute)
    {
        var settings = board.match.gameData.gameSettings;
        (settings.halfDuration, settings.numberOfHalfs) = (45, 2);
        typeof(MatchManager).GetField("currentHalfRegulationSeconds", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(board.match, minute * 60f);
        board.match.currentHalf = half;
    }

    /// <summary>
    /// League TedProof4_1, match 10, 42:12, a tackle from behind with one chance in five: "Cover the passes north, and stand there." In the last minutes,
    /// to save the result, the owner calls the same tackle right.
    /// </summary>
    [Test]
    public void FromBehindOnlyWhenItIsClearlyBetter([Values(1, -1)] int side, [Values(false, true)] bool late)
    {
        Moment(side, false, (11, -5), "H1:-14,-1 H2:-3,-7 H3:-1,7 H4:-6,1 H5:-6,-3 H6:3,-3 H7:11,-5 H8:11,0 H9:8,5 H10:8,-2 H11:5,11 "
            + "A1:17,-2 A2:7,12 A3:6,-12 A4:7,1 A5:6,5 A6:1,5 A7:-3,7 A8:10,-4 A9:-6,-5 A10:-5,2 A11:-3,-9", AuroraIsTed);
        board.match.refereeLeniency = 5;
        TheClockShows(late ? 2 : 1, late ? 44f : 42.2f);
        var movement = board.movement;
        movement.isActivated = movement.isMovementPhaseDef = true;
        (movement.selectedToken, movement.selectedDefender) = (players["A8"], players["A8"]);
        GoalkeeperBoxEntryFixture.Invoke(board.grid, "CalculateGoalDistanceAndDangerousTackleCaches");
        Assert.That(At(11, -5).IsDangerousTacklingPosition(board.match.homeTeamDirection, players["A8"].GetCurrentHex()), Is.True, "from behind");
        var tackle = Key("T", RoomActionType.Tackle);
        var stand = Key("N", RoomActionType.Decline);
        stand.isForfeit = true;
        Assert.That(Choose(Ted(), new[] { tackle, stand }), Is.SameAs(late ? tackle : stand));
    }

    private const string BeforeTheCornerIsTaken = "H1:-14,0 H2:-11,-5 H3:-4,10 H4:-9,6 H5:-9,0 H6:-3,-2 H7:2,-7 H8:2,7 H9:2,-1 H10:2,2 H11:2,5 "
        + "A1:14,1 A2:5,10 A3:4,-6 A4:7,3 A5:-18,12 A6:-8,8 A7:-2,9 A8:0,0 A9:-8,1 A10:-12,0 A11:-8,-4";

    /// <summary>
    /// The owner, 31 December: "the best High Pass attribute with bad heading and shooting and dribbling attributes should be marked as the taker". Vladoiu, who
    /// shoots with 5, took this one. Abraham passes just as well and does nothing else as well.
    /// </summary>
    [Test]
    public void ACornerIsTakenByWhoIsNotNeededInTheBox([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        Moment(side, true, (-18, 12), BeforeTheCornerIsTaken, AuroraIsTed);
        var kick = board.match.freeKickManager;
        kick.isActivated = kick.isCornerKick = kick.isWaitingForKickerSelection = true;
        board.match.currentState = MatchManager.GameState.FreeKickKickerSelect;
        var chosen = Choose(ted ? Ted() : Mike(), players.Where(p => p.Key[0] == 'A').Select(p => new RoomActionCandidate { manager = nameof(FreeKickManager),
            actionType = RoomActionType.FreeKick, step = RoomDecisionStep.ChooseActor, actor = p.Value, targetToken = p.Value, isExecutableNow = true }));
        Assert.That(chosen.actor, Is.SameAs(players[ted ? "A2" : "A5"]));
    }

    /// <summary>
    /// "good headers should be positioned near the penalty spot, and good shooters with enough pace to get the ball, dribble in the box and snapshot should be
    /// the plan". Marell heads with 6 and Paterson with 5. Vladoiu shoots with 5.
    /// </summary>
    [Test]
    public void HeadersAndShootersTakeTheirPlacesAtACorner([Values(1, -1)] int side)
    {
        Moment(side, true, (-18, 12), BeforeTheCornerIsTaken, AuroraIsTed);
        (players["A2"].GetCurrentHex().occupyingToken, players["A2"].GetCurrentHex().isAttackOccupied) = (null, false);
        board.Place(players["A2"], At(-18, 12));
        board.match.freeKickManager.isActivated = board.match.freeKickManager.isCornerKick = true;
        board.match.currentState = MatchManager.GameState.FreeKickAtt1;
        var ted = Ted();
        RoomActionCandidate SetUp(PlayerToken player, HexCell hex) => new() { manager = nameof(FreeKickManager), actionType = RoomActionType.FreeKick, targetHex = hex,
            step = hex == null ? RoomDecisionStep.ChooseActor : RoomDecisionStep.ChooseTarget, actor = player, targetToken = hex == null ? player : null, isExecutableNow = true };
        var waiting = players.Where(p => p.Key[0] == 'A' && p.Key != "A1" && p.Key != "A2").Select(p => p.Value).ToList();
        for (int move = 0; move < 6; move++)
        {
            var player = Choose(ted, waiting.Select(p => SetUp(p, null)), 2 * move + 1).actor;
            var free = board.grid.cells.Cast<HexCell>().Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.GetOccupyingToken() == null);
            board.Place(player, Choose(ted, free.Select(hex => SetUp(player, hex)), 2 * move + 2).targetHex);
            waiting.Remove(player);
            TestContext.WriteLine($"{player.playerName} (heads {player.heading}, shoots {player.shooting}, pace {player.pace}) to {Real(player.GetCurrentHex())}");
        }
        var spot = At(-14, 0);
        Assert.That(new[] { "A4", "A7" }.Count(shirt => TacticalBoard.Distance(players[shirt].GetCurrentHex(), spot) <= 4), Is.EqualTo(2), "the headers near the spot");
        var shooter = players["A5"].GetCurrentHex();
        Assert.That(shooter.isInPenaltyBox, Is.EqualTo(-side), "the shooter in the box");
        Assert.That(TacticalBoard.Distance(shooter, At(-18, 12)), Is.LessThanOrEqualTo(11 + players["A5"].pace), "in reach of a short corner");
        Assert.That(players.Count(p => p.Key[0] == 'A' && p.Key is not ("A1" or "A2") && Real(p.Value.GetCurrentHex()).x >= -4), Is.GreaterThanOrEqualTo(2), "two stay behind");
    }

    /// <summary>"Kuzmic ignores the ball, Delgado cannot pick it up, Pavlovic takes it." He was seven hexes away with a pace of six, and walked to his goal line.</summary>
    [Test]
    public void TheGoalkeeperGoesToAFreeBallNobodyElseReaches([Values(1, -1)] int side)
    {
        Moment(side, true, (15, -7), TheBallLiesThere, AuroraIsTed);
        board.match.MarkSetPieceTakerForNextTouchExclusion(players["A3"]);
        MovementPhase(Ted(), 4, true);
        Assert.That(TacticalBoard.Distance(players["A1"].GetCurrentHex(), At(15, -7)), Is.LessThanOrEqualTo(2));
    }

    /// <summary>After his throw Delgado ran five hexes up and then five back, two hexes from where he had been.</summary>
    [Test]
    public void ALongRunIsNotTakenBackEvenToAHexNearby([Values(1, -1)] int side)
    {
        const string before = "H1:-14,-1 H2:-6,-7 H3:-15,6 H4:-6,1 H5:-17,7 H6:-3,0 H7:-2,-8 H8:-1,4 H9:12,-6 H10:-5,-2 H11:-5,4 "
            + "A1:18,-1 A2:5,6 A3:10,-10 A4:-5,-4 A5:-3,5 A6:0,4 A7:-10,6 A8:1,-4 A9:-2,-5 A10:-3,2 A11:8,-9";
        Moment(side, true, (15, -7), before, AuroraIsTed);
        board.match.MarkSetPieceTakerForNextTouchExclusion(players["A3"]);
        var ted = Ted();
        RoomActionCandidate Run(string shirt, HexCell to) => new() { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement, targetHex = to,
            step = to == null ? RoomDecisionStep.ChooseActor : RoomDecisionStep.ChooseTarget, actor = players[shirt], targetToken = to == null ? players[shirt] : null, isExecutableNow = true };
        // He has run from here to there, as in the match.
        board.movement.isActivated = board.movement.isMovementPhaseAttack = true;
        board.movement.selectedToken = players["A3"];
        ted.Choose(board.match, false, new[] { Run("A3", At(5, -11)) }, 100);
        board.Place(players["A3"], At(5, -11));
        // The ball was loose and the next movement phase followed at once, so no action was counted in between.
        MovementPhase(ted, 4, true);
        Assert.That(TacticalBoard.Distance(players["A3"].GetCurrentHex(), At(10, -10)), Is.GreaterThan(2).Or.EqualTo(TacticalBoard.Distance(At(5, -11), At(10, -10))));
    }

    // ---- With the ball next to him ----

    private const string KallaIsNextToTheBall = "H1:-15,-3 H2:0,-12 H3:-5,5 H4:-7,2 H5:-7,-7 H6:-1,-8 H7:3,-13 H8:4,-2 H9:2,2 H10:-1,-4 H11:1,7 A1:14,-1 "
        + "A2:3,4 A3:3,-12 A4:0,-5 A5:4,1 A6:-1,5 A7:-3,7 A8:-6,-5 A9:-7,-2 A10:-6,1 A11:-7,-9";
    private const string YanevaAtTheByline = "H1:-17,-3 H2:-12,-9 H3:-2,8 H4:-6,5 H5:-15,-10 H6:-12,-2 H7:0,-9 H8:-4,3 H9:4,4 H10:1,-3 H11:4,10 A1:14,-2 "
        + "A2:3,8 A3:0,-11 A4:7,3 A5:3,4 A6:2,1 A7:-4,10 A8:-16,-11 A9:-13,-2 A10:-2,3 A11:-15,-8";
    private const string ALooseHeader = "H1:-14,-1 H2:4,-8 H3:8,0 H4:-6,3 H5:-6,-3 H6:10,-6 H7:13,-4 H8:12,-4 H9:17,-7 H10:17,-8 H11:18,-12 A1:18,-3 "
        + "A2:17,0 A3:16,-10 A4:18,-6 A5:17,-9 A6:18,-2 A7:14,-6 A8:14,-11 A9:9,-8 A10:12,-3 A11:13,-8";

    /// <summary>League 2, match 11: Kalla stood next to Paterson, and the line that stepped up took him five hexes away. "Kalla should have tackled without moving."</summary>
    [Test]
    public void WhoStandsNextToTheBallTacklesBeforeTheLineStepsUp([Values(1, -1)] int side)
    {
        Moment(side, false, (3, -13), KallaIsNextToTheBall, InvernessIsTed);
        MovementPhase(Ted(), 5, false);
        Assert.That(tackledWithoutMoving, Is.SameAs(players["A3"]));
    }

    /// <summary>
    /// Ted wanted that tackle, and was not offered it: once a player is selected the list for a CPU only kept the places to run to. In 144 matches
    /// all of the 1,547 tackles came after a run. A goalkeeper outside the box is another choice, and at a throw-in the game does not offer it.
    /// </summary>
    [Test]
    public void TheTackleWithoutMovingIsOnTheListOnceHeIsSelected([Values("T", "T and D", "nothing")] string offered)
    {
        Moment(1, false, (3, -13), KallaIsNextToTheBall, InvernessIsTed);
        RoomActionCandidate Offer(RoomActionType type, string key, HexCell hex) => new() { manager = nameof(MovementPhaseManager), actionType = type, key = key, targetHex = hex,
            step = hex == null ? RoomDecisionStep.InterruptionChoice : RoomDecisionStep.ChooseTarget, isExecutableNow = true };
        var context = new RoomDecisionContext();
        context.actions.Add(Offer(RoomActionType.StartMovement, null, At(4, -7)));
        if (offered != "nothing") context.actions.Add(Offer(RoomActionType.Tackle, "T", null));
        if (offered == "T and D") context.actions.Add(Offer(RoomActionType.GoalkeeperSave, "D", null));
        var listed = context.actions.Take(1).ToList();
        typeof(RoomDecisionManager).GetMethod("AddTackleWithoutMoving", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
            .Invoke(null, new object[] { listed, context });
        Assert.That(listed.Any(action => action.key == "T"), Is.EqualTo(offered == "T"));
    }

    /// <summary>The same with the game's own managers: he is selected, [T] is on the list although a run was chosen, and pressing it asks for the dice.</summary>
    [Test]
    public void HeTacklesFromWhereHeStandsInTheGameItself([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        Moment(side, false, (3, -13), KallaIsNextToTheBall, InvernessIsTed);
        var movement = board.movement;
        movement.isActivated = movement.isMovementPhaseDef = movement.isAwaitingTokenSelection = true;
        movement.movedTokens.Clear();
        movement.HandleTokenSelection(players["A3"]);
        Assert.That(movement.isWaitingForTackleDecisionWithoutMoving, Is.True);
        var context = new RoomDecisionContext { manager = nameof(MovementPhaseManager) };
        movement.PopulateRoomDecisionContext(context);
        var decisions = new GameObject("Throw-ins").AddComponent<RoomDecisionManager>();
        try
        {
            typeof(RoomDecisionManager).GetField("executionLockActionType", hidden).SetValue(decisions, RoomActionType.StartMovement);
            var listed = (System.Collections.Generic.List<RoomActionCandidate>)typeof(RoomDecisionManager).GetMethod("BuildTacticalExecutableCandidatesCore", hidden)
                .Invoke(decisions, new object[] { new GameplayInstructionSnapshot { manager = context.manager }, context, true });
            Assert.That(listed.Any(action => action.key == "T"), Is.False, "how it was");
            typeof(RoomDecisionManager).GetMethod("AddTackleWithoutMoving", hidden).Invoke(null, new object[] { listed, context });
            var chosen = Choose(ted ? Ted() : Mike(), listed);
            Assert.That(chosen.key, Is.EqualTo("T"));
            typeof(MovementPhaseManager).GetMethod("OnKeyReceived", hidden).Invoke(movement, new object[] { new KeyPressData(KeyCode.T, false, false, false) });
            Assert.That(movement.selectedDefender, Is.SameAs(players["A3"]));
            Assert.That(movement.isWaitingForTackleRoll, Is.True);
        }
        finally { Object.DestroyImmediate(decisions.gameObject); }
    }

    /// <summary>League 2, match 1: "Ted should have compared: Yaneva xG after dribble and snapshot, risky pass to Ulisses, high pass to Pavlovic."</summary>
    [Test]
    public void YanevaComparesThreeWays([Values(1, -1)] int side)
    {
        Moment(side, true, (-16, -11), YanevaAtTheByline, InvernessIsTed);
        var tactics = new ManagerTactics { generation = ManagerTactics.TedLasso };
        var seen = new TacticalBoard(board.match, tactics);
        var grid = board.match.hexGrid;
        PlayerToken yaneva = players["A8"], ulisses = players["A11"];
        // The run: every hex he can reach, with the chance to keep the ball on the way when each step is as safe as it can be.
        (float worth, HexCell at, float kept, float shot) run = default;
        var kept = new System.Collections.Generic.Dictionary<HexCell, float> { [At(-16, -11)] = 1f };
        var last = kept;
        for (int step = 1; step <= yaneva.pace; step++)
        {
            var next = new System.Collections.Generic.Dictionary<HexCell, float>();
            foreach (var (from, safe) in last)
                foreach (var hex in from.GetNeighbors(grid))
                {
                    if (hex == null || hex.isOutOfBounds || hex.isInGoal != 0 || hex.GetOccupyingToken() != null) continue;
                    float now = safe * (1f - seen.DribbleDanger(hex));
                    if (!next.TryGetValue(hex, out float before) || now > before) next[hex] = now;
                }
            foreach (var (hex, safe) in next) if (safe * seen.Snapshot(yaneva, hex) > run.worth) run = (safe * seen.Snapshot(yaneva, hex), hex, safe, seen.Snapshot(yaneva, hex));
            last = next;
        }
        TestContext.WriteLine($"run: to {Real(run.at)}, keeps it {run.kept:0.00}, snapshot {run.shot:0.000}, together {run.worth:0.000}; at once {seen.Snapshot(yaneva, At(-16, -11)):0.000}");
        (float worth, HexCell at, float through, float shot) pass = default;
        foreach (var hex in HexGrid.GetHexesInRange(grid, ulisses.GetCurrentHex(), 4))
        {
            if (hex == null || hex.isOutOfBounds || hex.isInGoal != 0 || hex.GetOccupyingToken() is { } there && there != ulisses) continue;
            float through = seen.PassChance(hex), shot = seen.Snapshot(ulisses, hex);
            if (through * shot > pass.worth) pass = (through * shot, hex, through, shot);
        }
        TestContext.WriteLine($"pass to Ulisses: feet {seen.PassChance(ulisses.GetCurrentHex()):0.00} x {seen.Snapshot(ulisses, ulisses.GetCurrentHex()):0.000}; best at "
            + $"{(pass.at == null ? "none" : Real(pass.at).ToString())}, arrives {pass.through:0.00}, snapshot {pass.shot:0.000}, together {pass.worth:0.000}");
        var ted = Ted();
        var chosen = Choose(ted, FreePlay());
        Choose(ted, new[] { (-13, -2), (-4, 10) }.Select(to => new RoomActionCandidate { manager = nameof(MatchManager), actionType = RoomActionType.HighPass,
            step = RoomDecisionStep.ChooseTarget, targetHex = At(to.Item1, to.Item2), isExecutableNow = true }), 2);
        Assert.That(pass.worth, Is.GreaterThan(1.5f * run.worth), "the pass next to Ulisses is worth more than the run");
        Assert.That(chosen.actionType, Is.EqualTo(RoomActionType.GroundPass));
        var target = Choose(ted, HexGrid.GetHexesInRange(grid, At(-16, -11), 11).Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0
            && hex != At(-16, -11) && !players.Values.Any(p => p.isHomeTeam && p.GetCurrentHex() == hex)).Select(hex => new RoomActionCandidate {
            manager = nameof(GroundBallManager), actionType = RoomActionType.GroundPass, step = RoomDecisionStep.ChooseTarget, targetHex = hex, isExecutableNow = true }), 3).targetHex;
        float his = seen.PassChance(target) * seen.SnapshotInRun(ulisses, target, ulisses.pace - TacticalBoard.Distance(target, ulisses.GetCurrentHex()), grid);
        TestContext.WriteLine($"his pass: {Real(target)}, arrives {seen.PassChance(target):0.00}, together {his:0.000}");
        Assert.That(seen.WhoGets(target).token, Is.SameAs(ulisses));
        Assert.That(his, Is.GreaterThan(.9f * pass.worth), "nearly the best chance there is on this board");
    }

    /// <summary>League 2, match 4: "Poulsen was a better choice to pick up the ball, has a +1 dribbling vs Delgado."
    /// Stewart is nearer than both, and has three steps left to get clear with it. Without him it is Poulsen.</summary>
    [Test]
    public void TheBetterDribblerPicksTheBallUp([Values(1, -1)] int side, [Values(false, true)] bool stewartHasMoved)
    {
        Moment(side, true, (12, -10), ALooseHeader, AuroraIsTed);
        MovementPhase(Ted(), 3, true, stewartHasMoved ? new[] { "A8" } : new string[0]);
        Assert.That(At(12, -10).GetOccupyingToken(), Is.SameAs(players[stewartHasMoved ? "A11" : "A8"]));
    }
}
