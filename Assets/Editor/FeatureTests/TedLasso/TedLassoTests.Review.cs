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
        Assert.That((Ted().TacklesWithoutMoving, Mike().TacklesWithoutMoving), Is.EqualTo((true, false)), "Mike Bassett plays as he always did");
    }

    /// <summary>The same with the game's own managers: he is selected, [T] is on the list although a run was chosen, and pressing it asks for the dice.</summary>
    [Test]
    public void HeTacklesFromWhereHeStandsInTheGameItself([Values(1, -1)] int side)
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
            Assert.That(listed.Any(action => action.key == "T"), Is.False, "how it was, and still is for Mike Bassett");
            typeof(RoomDecisionManager).GetMethod("AddTackleWithoutMoving", hidden).Invoke(null, new object[] { listed, context });
            var chosen = Choose(Ted(), listed);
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
