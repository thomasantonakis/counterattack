using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Moments from the owner's match against Mike Bassett on 29 December, on the exact boards. Mike has to choose what he chose
/// that day, and Ted Lasso what the owner asked for.
/// </summary>
[Category("TedLasso")]
public sealed partial class TedLassoTests
{
    private GoalkeeperBoxEntryFixture board;

    [SetUp] public void SetUp() => board = new GoalkeeperBoxEntryFixture();
    [TearDown] public void TearDown() => board.Dispose();

    // Shirt: pace, dribbling, tackling, heading, high pass, shooting, saving, aerial, handling. H is the person's team, A the CPU's.
    private const string Squads = "H1:6,2,0,0,4,0,4,5,4 H2:5,2,5,4,6,2,0,0,0 H3:5,1,4,4,6,1,0,0,0 H4:4,2,6,6,3,2,0,0,0 H5:5,2,5,5,5,2,0,0,0 "
        + "H6:4,2,5,5,6,3,0,0,0 H7:4,5,2,4,6,5,0,0,0 H8:5,4,3,4,5,2,0,0,0 H9:4,3,1,6,4,5,0,0,0 H10:4,2,1,4,4,6,0,0,0 H11:6,2,2,2,4,5,0,0,0 "
        + "A1:5,1,0,0,4,0,6,6,4 A2:6,3,3,3,4,3,0,0,0 A3:5,4,3,3,5,4,0,0,0 A4:4,1,5,6,4,2,0,0,0 A5:4,2,5,5,4,3,0,0,0 A6:4,3,4,5,6,1,0,0,0 "
        + "A7:6,4,2,1,5,4,0,0,0 A8:5,3,3,4,4,4,0,0,0 A9:4,4,1,4,4,6,0,0,0 A10:5,5,1,3,6,4,0,0,0 A11:5,4,3,4,6,5,0,0,0";

    private Dictionary<string, PlayerToken> players;
    private int side;

    private static QuickManager Mike() => new(new ManagerTactics { name = "Mike" }, 1) { explains = true };
    private static QuickManager Ted() => new(new ManagerTactics { name = "Ted", generation = ManagerTactics.TedLasso }, 1) { explains = true };

    /// <summary>A hex of the match. With side -1 the whole board is turned round.</summary>
    private HexCell At(int x, int z) => side > 0 ? board.Hex(x, z) : board.Hex(-x, x % 2 == 0 ? -z : -z - 1);
    private (int x, int z) Real(HexCell hex)
    {
        var (x, z) = (hex.coordinates.x, hex.coordinates.z);
        return side > 0 ? (x, z) : (-x, x % 2 == 0 ? -z : -z - 1);
    }

    /// <summary>The board of one step of the match, as Documentation/Setup/LiveMatch records it. The person attacks to the right.</summary>
    private void Moment(int side, bool cpuAttacks, (int x, int z) ball, string places, string squads = Squads)
    {
        this.side = side;
        board.Board(side);
        board.match.playerTokenManager.allTokens.Clear();
        foreach (var hex in board.grid.cells) { hex.occupyingToken = null; hex.isAttackOccupied = hex.isDefenseOccupied = false; }
        board.match.teamInAttack = cpuAttacks ? MatchManager.TeamInAttack.Away : MatchManager.TeamInAttack.Home;
        players = new Dictionary<string, PlayerToken>();
        foreach (var entry in squads.Split(' '))
        {
            var (shirt, n) = (entry.Split(':')[0], entry.Split(':')[1].Split(',').Select(int.Parse).ToArray());
            int number = int.Parse(shirt.Substring(1));
            var token = players[shirt] = board.Token(shirt, shirt[0] == 'H', number == 1, number);
            token.isAttacker = shirt[0] == 'A' == cpuAttacks;
            (token.pace, token.dribbling, token.tackling, token.heading, token.highPass) = (n[0], n[1], n[2], n[3], n[4]);
            (token.shooting, token.saving, token.aerial, token.handling) = (n[5], n[6], n[7], n[8]);
        }
        foreach (var entry in places.Split(' '))
        {
            var at = entry.Split(':')[1].Split(',').Select(int.Parse).ToArray();
            board.Place(players[entry.Split(':')[0]], At(at[0], at[1]));
        }
        GoalkeeperBoxEntryFixture.Invoke(board.grid, "LoadPrecomputedShootingPaths");
        var ballHex = At(ball.x, ball.z);
        board.ball.PlaceAtCell(ballHex);
        board.match.attackHasPossession = ballHex.GetOccupyingToken() is { } holder && holder.isAttacker;
        if (board.match.attackHasPossession) board.match.SetLastToken(ballHex.GetOccupyingToken());
    }

    private static RoomActionCandidate Key(string key, RoomActionType type) => new()
        { manager = nameof(MatchManager), actionType = type, step = RoomDecisionStep.ChooseActionType, key = key, isExecutableNow = true };

    private static RoomActionCandidate[] FreePlay() => new[] { Key("P", RoomActionType.GroundPass), Key("C", RoomActionType.HighPass),
        Key("L", RoomActionType.LongBall), Key("M", RoomActionType.StartMovement) };

    private RoomActionCandidate Choose(QuickManager manager, IEnumerable<RoomActionCandidate> offered, long situation = 1)
    {
        var chosen = manager.Choose(board.match, false, offered.ToList(), situation);
        if (manager.Notes != null) TestContext.WriteLine("   " + manager.Notes);
        TestContext.WriteLine($"{chosen.actionType} {chosen.key} {(chosen.targetHex == null ? "" : Real(chosen.targetHex).ToString())}: {manager.Weighed}");
        return chosen;
    }

    /// <summary>The CPU's part of a movement phase, as the game offers it.</summary>
    private void MovementPhase(QuickManager manager, int moves, bool attacks, params string[] movedAlready) => MovementPhase(manager, false, moves, attacks, movedAlready);

    private PlayerToken tackledWithoutMoving;

    private void MovementPhase(QuickManager manager, bool home, int moves, bool attacks, params string[] movedAlready)
    {
        tackledWithoutMoving = null;
        var movement = board.movement;
        movement.isActivated = true;
        (movement.isMovementPhaseAttack, movement.isMovementPhaseDef) = (attacks, !attacks);
        movement.movedTokens.Clear();
        foreach (string shirt in movedAlready) movement.movedTokens.Add(players[shirt]);
        var ball = board.ball.GetCurrentHex();
        RoomActionCandidate Offer(PlayerToken player, HexCell hex) => new() { manager = nameof(MovementPhaseManager), targetHex = hex,
            actionType = RoomActionType.StartMovement, step = hex == null ? RoomDecisionStep.ChooseActor : RoomDecisionStep.ChooseTarget,
            actor = player, targetToken = hex == null ? player : null, isExecutableNow = true };
        RoomActionCandidate End() => new() { manager = nameof(MatchManager), actionType = RoomActionType.Decline, key = "X",
            step = RoomDecisionStep.InterruptionChoice, isExecutableNow = true, isForfeit = true };
        int situation = 0;
        var waiting = players.Values.Where(p => p.isHomeTeam == home && !movement.movedTokens.Contains(p)).ToList();
        while (moves-- > 0)
        {
            var chosen = manager.Choose(board.match, home, waiting.Select(p => Offer(p, null)).Append(End()).ToList(), ++situation);
            string weighed = manager.Weighed;
            if (manager.Notes != null) TestContext.WriteLine("   " + manager.Notes);
            if (chosen.isForfeit) { TestContext.WriteLine("stops: " + weighed); break; }
            var player = chosen.actor;
            movement.selectedToken = player;
            var hexes = HexGridUtils.GetReachableHexes(board.match.hexGrid, player.GetCurrentHex(), player.pace).reachableHexes
                .Where(hex => hex != ball || board.match.CanTokenCollectHangingPass(player));
            var offers = hexes.Select(hex => Offer(player, hex)).Append(End());
            if (!attacks && manager.TacklesWithoutMoving && !player.IsGoalKeeper && board.match.attackHasPossession && TacticalBoard.Distance(player.GetCurrentHex(), ball) == 1)
                offers = offers.Append(new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.Tackle, key = "T",
                    step = RoomDecisionStep.InterruptionChoice, isExecutableNow = true });
            chosen = manager.Choose(board.match, home, offers.ToList(), ++situation);
            if (chosen.isForfeit) break;
            if (chosen.key == "T") { tackledWithoutMoving = player; TestContext.WriteLine($"{player.playerName} tackles without moving, {weighed}"); break; }
            TestContext.WriteLine($"{player.playerName}: {Real(player.GetCurrentHex())} to {Real(chosen.targetHex)}, {weighed}");
            board.Place(player, chosen.targetHex);
            // A defender who picks up a loose ball ends the phase, and the moves that are left are gone.
            if (!attacks && !board.match.attackHasPossession && chosen.targetHex == ball) break;
            waiting.Remove(player);
            movement.movedTokens.Add(player);
            if (attacks) movement.attackersMoved++; else movement.defendersMoved++;
        }
    }

    [Test]
    public void AManagerKeepsItsGenerationWhenSavedAndLoaded()
    {
        var ted = new ManagerTactics { name = "Ted", generation = ManagerTactics.TedLasso };
        Assert.That(JsonConvert.DeserializeObject<ManagerTactics>(JsonConvert.SerializeObject(ted)).generation, Is.EqualTo(ManagerTactics.TedLasso));
        Assert.That(JsonConvert.DeserializeObject<ManagerTactics>("{\"name\":\"Older\",\"values\":{}}").generation, Is.EqualTo(ManagerTactics.MikeBassett));
        Assert.That(CpuLeague.Child("Child", new ManagerTactics(), ted, new System.Random(1)).generation, Is.EqualTo(ManagerTactics.TedLasso));
    }

    private const string RobbieHasSpace = "H1:-12,0 H2:-4,-4 H3:-1,8 H4:-1,7 H5:-4,1 H6:0,3 H7:6,-9 H8:0,0 H9:6,1 H10:4,-1 H11:3,9 "
        + "A1:16,0 A2:-4,12 A3:7,-10 A4:9,-4 A5:8,3 A6:-2,8 A7:4,10 A8:2,-3 A9:-2,-2 A10:-4,4 A11:-4,-8";

    /// <summary>
    /// 24:12, "Why not a short standard pass to Jung? A long ball was very risky." The long ball was worth most to a place
    /// behind Sesay, who stood next to the ball and closed it. The rules only left worse places, and it was played there.
    /// </summary>
    [Test]
    public void ALongBallIsOnlyWorthWhatTheRulesAllow([Values(1, -1)] int side)
    {
        Moment(side, true, (4, 10), RobbieHasSpace);
        Assert.That(Choose(Mike(), FreePlay()).key, Is.EqualTo("L"), "as in the match");
        Assert.That(Choose(Ted(), FreePlay()).key, Is.EqualTo("P"));
    }

    private const string CafferataCollects = "H1:-9,0 H2:-5,-8 H3:-3,9 H4:-2,7 H5:-5,-3 H6:2,5 H7:4,-2 H8:0,5 H9:4,3 H10:7,0 H11:7,12 "
        + "A1:14,0 A2:6,6 A3:7,-8 A4:7,-3 A5:7,3 A6:-2,5 A7:-7,3 A8:-1,-1 A9:-7,0 A10:-8,0 A11:-4,-7";

    // Byrne has just lost the header to Longo and stands still.
    /// <summary>
    /// 8:41, "awful decision". Nobody of the CPU reaches the loose ball and Cafferata, two hexes away, does. Yaneva and Robbie ran
    /// to it all the same, and Sesay was alone on the wing. The three at the back only had to step up.
    /// </summary>
    [Test]
    public void ABallTheOpponentsWillCollectIsDefended([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        Moment(side, false, (-1, 10), CafferataCollects);
        MovementPhase(ted ? Ted() : Mike(), 5, false, "H11", "H6", "H8", "H7", "A6");
        board.Place(players["H3"], At(-1, 10));
        board.match.attackHasPossession = true;
        var read = new TacticalBoard(board.match, new ManagerTactics());
        bool sesay = read.Find(players["H11"]).offside, mbenga = read.Find(players["H10"]).offside;
        if (ted) Assert.That((sesay, mbenga), Is.EqualTo((true, true)), "both forwards are offside for the pass");
        else Assert.That((Real(players["A2"].GetCurrentHex()), sesay), Is.EqualTo(((0, 9), false)), "as in the match");
    }

    private const string NkosiCollects = "H1:-12,6 H2:-4,-6 H3:-4,6 H4:-4,2 H5:-4,-1 H6:0,2 H7:4,-1 H8:-1,-4 H9:6,2 H10:8,3 H11:2,6 "
        + "A1:14,1 A2:3,5 A3:-1,-7 A4:8,-2 A5:7,3 A6:-2,3 A7:-4,9 A8:-1,-3 A9:-6,-1 A10:-4,4 A11:-3,-1";

    /// <summary>45:00, "You are the attacking team, but not for long. You should reorganise the defence."</summary>
    [Test]
    public void AnAttackThatIsOverMovesToDefend([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        Moment(side, true, (-15, 9), NkosiCollects);
        MovementPhase(ted ? Ted() : Mike(), 4, true);
        if (ted) Assert.That(players.Values.Where(p => !p.isHomeTeam).Count(p => Real(p.GetCurrentHex()).x <= -8), Is.Zero, "nobody runs after a lost ball");
        else Assert.That(Real(players["A10"].GetCurrentHex()), Is.EqualTo((-9, 6)), "as in the match");
    }

    // ---- The free step at a first-time pass: the match against Ted Lasso on 30 December ----

    private const string RomaAndRichmond = "H1:5,1,0,0,4,0,5,6,2 H2:5,2,5,4,6,2,0,0,0 H3:6,1,3,5,4,1,0,0,0 H4:5,1,5,3,5,4,0,0,0 H5:5,3,4,5,5,3,0,0,0 "
        + "H6:5,2,3,3,4,3,0,0,0 H7:4,5,2,3,4,5,0,0,0 H8:4,4,1,6,5,4,0,0,0 H9:4,2,1,4,4,6,0,0,0 H10:5,5,1,3,6,4,0,0,0 H11:5,5,3,5,6,5,0,0,0 "
        + "A1:6,1,0,0,3,0,4,6,5 A2:6,2,4,4,4,3,0,0,0 A3:5,2,5,4,6,1,0,0,0 A4:4,1,6,5,6,2,0,0,0 A5:4,2,6,4,5,2,0,0,0 A6:5,4,3,4,5,2,0,0,0 "
        + "A7:5,3,2,2,6,5,0,0,0 A8:4,2,5,5,6,3,0,0,0 A9:4,2,4,6,4,3,0,0,0 A10:4,4,3,3,5,5,0,0,0 A11:6,3,1,2,6,3,0,0,0";

    // Both boards are turned round, so that the person attacks to the right here too. Gaham plays the ball first time, and Mbenga has stepped to where it will arrive.
    private const string MbengaIsThrough = "H1:-12,0 H2:-3,7 H3:-8,-4 H4:-8,5 H5:-8,1 H6:3,-5 H7:2,-8 H8:2,1 H9:8,-1 H10:-2,8 H11:7,5 "
        + "A1:14,2 A2:-3,11 A3:6,-8 A4:10,2 A5:6,6 A6:-3,8 A7:-7,11 A8:0,-3 A9:-4,-1 A10:-8,7 A11:-2,-8";

    /// <summary>The one-hex step before a first-time pass, as the game offers it: first the player, then the hex. Gives the player and the way.</summary>
    private (string shirt, HexCell from, HexCell to) FirstTimeStep(QuickManager manager, bool home, (int x, int z) target)
    {
        var pass = board.ftp;
        bool attacks = home == (board.match.teamInAttack == MatchManager.TeamInAttack.Home);
        (pass.isActivated, pass.currentTargetHex) = (true, At(target.x, target.z));
        (pass.isWaitingForAttackerSelection, pass.isWaitingForDefenderSelection) = (attacks, !attacks);
        board.match.attackHasPossession = false;
        RoomActionCandidate Offer(PlayerToken player, HexCell hex) => new() { manager = nameof(FirstTimePassManager), actionType = RoomActionType.SetupMove,
            step = hex == null ? RoomDecisionStep.ChooseActor : RoomDecisionStep.ChooseTarget, actor = player, targetToken = hex == null ? player : null,
            targetHex = hex, isExecutableNow = true };
        RoomActionCandidate End() => new() { manager = nameof(FirstTimePassManager), actionType = RoomActionType.Decline, key = "X",
            step = RoomDecisionStep.InterruptionChoice, isExecutableNow = true, isForfeit = true };
        RoomActionCandidate Next(IEnumerable<RoomActionCandidate> offered, long situation)
        {
            var chosen = manager.Choose(board.match, home, offered.Append(End()).ToList(), situation);
            TestContext.WriteLine($"{chosen.actor?.playerName} {(chosen.targetHex == null ? "" : Real(chosen.targetHex).ToString())}: {manager.Weighed}");
            return chosen;
        }
        var actor = Next(players.Values.Where(player => player.isHomeTeam == home).Select(player => Offer(player, null)), 1).actor;
        if (actor == null) return (null, null, null);
        pass.selectedToken = actor;
        var from = actor.GetCurrentHex();
        var steps = HexGridUtils.GetReachableHexes(board.grid, from, 1).reachableHexes.Where(hex => hex.GetOccupyingToken() == null && !hex.isOutOfBounds);
        return (players.First(entry => entry.Value == actor).Key, from, Next(steps.Select(hex => Offer(actor, hex)), 2).targetHex);
    }

    /// <summary>
    /// 45+. Nobody could cut out the pass to Mbenga. The step went to Petersen, because of what Petersen could do in a run of six hexes, and
    /// Mbenga scored from (12, -3). The owner would have moved Denier. Denier does not reach that shot, not even with the two hexes of the
    /// answer. The goalkeeper one hex out makes it harder.
    /// </summary>
    [Test]
    public void TheStepAtAFirstTimePassGoesToWhoeverMakesTheShotHarder([Values(1, -1)] int side, [Values] bool ted)
    {
        Moment(side, false, (2, 1), MbengaIsThrough, RomaAndRichmond);
        var (shirt, _, to) = FirstTimeStep(ted ? Ted() : Mike(), false, (8, -1));
        if (!ted) { Assert.That(shirt, Is.EqualTo("A8"), "Mike still picks by the run of six hexes"); return; }
        Assert.That((shirt, Real(to)), Is.EqualTo(("A1", (13, 1))));
    }

    /// <summary>It is no rule that the last man goes: with Denier nearer to the run it is Denier, and whoever can get into the pass goes first.</summary>
    [TestCase(1, "A4:10,2", "A4:10,-1", "A4")]
    [TestCase(-1, "A4:10,2", "A4:10,-1", "A4")]
    [TestCase(1, "A5:6,6", "A5:5,2", "A5")]
    [TestCase(-1, "A5:6,6", "A5:5,2", "A5")]
    public void AnotherDefenderTakesTheStepAtAFirstTimePass(int side, string stood, string stands, string goes)
    {
        Moment(side, false, (2, 1), MbengaIsThrough.Replace(stood, stands), RomaAndRichmond);
        Assert.That(FirstTimeStep(Ted(), false, (8, -1)).shirt, Is.EqualTo(goes));
    }

    // Petersen has the ball. Ferraro is free, five hexes ahead.
    private const string PetersenToFerraro = "H1:-14,0 H2:-6,-8 H3:-6,7 H4:-6,1 H5:-6,-3 H6:0,-4 H7:3,-8 H8:4,-4 H9:5,-4 H10:8,-2 H11:7,2 "
        + "A1:16,-2 A2:4,6 A3:11,-11 A4:6,-5 A5:9,5 A6:4,3 A7:1,8 A8:5,-8 A9:-7,-1 A10:-4,3 A11:-1,-9";

    /// <summary>9:59, "I would have placed the first-time pass a hex forward from Ferraro and moved Ferraro to the target."</summary>
    [Test]
    public void TheReceiverStepsToAFirstTimePass([Values(1, -1)] int side)
    {
        Moment(side, true, (9, 5), PetersenToFerraro, RomaAndRichmond);
        var (shirt, _, to) = FirstTimeStep(Ted(), false, (3, 6));
        Assert.That((shirt, Real(to)), Is.EqualTo(("A2", (3, 6))));
    }

    /// <summary>9:59 once more, a choice earlier: the ball itself was played to his feet, so there was nothing to step on to.</summary>
    [Test]
    public void AFirstTimePassGoesAHexAheadOfTheReceiver([Values(1, -1)] int side)
    {
        Moment(side, true, (9, 5), PetersenToFerraro, RomaAndRichmond);
        var free = board.grid.cells.Cast<HexCell>().Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && !hex.isDefenseOccupied
            && HexGridUtils.GetHexDistance(hex.coordinates, At(9, 5).coordinates) is > 0 and <= 6);
        var chosen = Choose(Ted(), free.Select(hex => new RoomActionCandidate { manager = nameof(FirstTimePassManager), actionType = RoomActionType.FirstTimePass,
            step = RoomDecisionStep.ChooseTarget, targetHex = hex, targetToken = hex.GetOccupyingToken(), isExecutableNow = true }));
        TestContext.WriteLine("target " + Real(chosen.targetHex));
        Assert.That(chosen.targetHex.GetOccupyingToken(), Is.Null, "not to his feet");
        Assert.That(HexGridUtils.GetHexDistance(chosen.targetHex.coordinates, players["A2"].GetCurrentHex().coordinates), Is.EqualTo(1), "one step from Ferraro");
        Assert.That(Real(chosen.targetHex).x, Is.LessThanOrEqualTo(4), "not behind him");
    }

    // ---- Playing on after a foul ----

    // Soares has fouled Delgado at the halfway line. Delgado is injured, and Taylor stands seven hexes away with a pace of five.
    private const string DelgadoIsFouled = "H1:-12,0 H2:-8,9 H3:-8,-4 H4:-8,5 H5:-8,1 H6:3,-5 H7:2,-8 H8:-2,3 H9:11,2 H10:-2,8 H11:7,5 "
        + "A1:14,2 A2:-3,11 A3:6,-8 A4:10,2 A5:6,6 A6:-1,8 A7:-7,11 A8:0,-3 A9:-4,-1 A10:-8,7 A11:-2,-8";

    private void Fouled(int side, string places, bool injured)
    {
        Moment(side, true, (-1, 8), places, RomaAndRichmond);
        if (injured) (players["A6"].dribbling, players["A6"].pace) = (3, 4);
        var movement = board.movement;
        movement.isActivated = movement.isMovementPhaseDef = true;
        movement.selectedDefender = players["H10"];
        movement.movedTokens.Add(players["H10"]);
    }

    /// <summary>45+, the owner: "injured, he is an easier target for Taylor's tackle". He was out of reach, and the free step took him two hexes towards Taylor.</summary>
    [Test]
    public void TheStepAfterAFoulDoesNotGoIntoATackle([Values(1, -1)] int side)
    {
        Fouled(side, DelgadoIsFouled, true);
        var to = FreeStep(Ted(), "A6", "H10").targetHex ?? players["A6"].GetCurrentHex();
        TestContext.WriteLine("step " + Real(to));
        foreach (string shirt in new[] { "H2", "H4" })
            Assert.That(HexGridUtils.GetHexStepDistance(players[shirt].GetCurrentHex().coordinates, to.coordinates) - 1, Is.GreaterThan(players[shirt].pace), shirt);
    }

    /// <summary>45+, the owner: maybe take the foul. With good tacklers in reach of every step it is the free kick, and with nobody near he plays on.</summary>
    [Test]
    public void WhoWillLoseTheNextTackleTakesTheFreeKick([Values(1, -1)] int side, [Values(false, true)] bool tacklers)
    {
        Fouled(side, tacklers ? DelgadoIsFouled.Replace("H2:-8,9", "H2:-4,10").Replace("H4:-8,5", "H4:-3,6") : DelgadoIsFouled.Replace("H4:-8,5", "H4:-15,-5"), tacklers);
        var foul = Key("F", RoomActionType.Foul);
        var advantage = Key("A", RoomActionType.FoulAdvantage);
        Assert.That(Choose(Ted(), new[] { foul, advantage }), Is.SameAs(tacklers ? foul : advantage));
    }

    // ---- The last added action ----

    /// <summary>Half-time, the owner: prefer a direct shot when one added action is left, because a run into the box leaves no action for the snapshot.</summary>
    [Test]
    public void WithOneActionLeftHeShoots([Values(1, -1)] int side, [Values(1, 3)] int left)
    {
        Moment(side, true, (-11, 0), "H1:-17,0 H2:-3,-8 H3:-3,7 H4:-4,3 H5:-4,-4 H6:3,-5 H7:2,-8 H8:4,1 H9:8,0 H10:2,1 H11:6,2 "
            + "A1:14,2 A2:-3,9 A3:7,-9 A4:7,-4 A5:7,2 A6:-1,4 A7:-6,9 A8:2,-4 A9:-4,-6 A10:-11,0 A11:-6,-10");
        (board.match.isHalfExpired, board.match.extraActionsDetermined, board.match.extraActionsRemaining) = (true, true, left);
        var chosen = Choose(Ted(), new[] { Key("S", RoomActionType.Shot), Key("M", RoomActionType.StartMovement), Key("P", RoomActionType.GroundPass) });
        Assert.That(chosen.key, Is.EqualTo(left == 1 ? "S" : "M"));
    }

    // ---- The goalkeeper far from the ball ----

    /// <summary>0:27, the owner: "We just kicked off, what is the point of moving the goalkeeper? What do you fear?" Mooney went before Dionte, and the ball was 22 hexes away.</summary>
    [Test]
    public void AfterTheKickOffTheDefendersMoveBeforeTheGoalkeeper([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        Moment(side, false, (-6, 0), "H1:-16,0 H2:-6,-8 H3:-7,8 H4:-7,2 H5:-7,-4 H6:-6,0 H7:4,-7 H8:4,0 H9:4,-2 H10:0,1 H11:5,6 "
            + "A1:16,0 A2:7,7 A3:7,-9 A4:7,-4 A5:7,5 A6:4,3 A7:1,8 A8:4,-3 A9:1,-5 A10:-1,0 A11:1,-10", RomaAndRichmond);
        var movement = board.movement;
        movement.isActivated = movement.isMovementPhaseDef = true;
        movement.defendersMoved = 2;
        var moved = new[] { "A5", "A10" };
        foreach (string shirt in moved) movement.movedTokens.Add(players[shirt]);
        var chosen = Choose(ted ? Ted() : Mike(), players.Where(p => p.Key[0] == 'A' && !moved.Contains(p.Key)).Select(p => new RoomActionCandidate {
            manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement, step = RoomDecisionStep.ChooseActor, actor = p.Value, targetToken = p.Value,
            isExecutableNow = true }));
        TestContext.WriteLine("moves " + chosen.actor.playerName);
        if (ted) Assert.That(chosen.actor, Is.Not.SameAs(players["A1"]));
    }

    // ---- Cards ----

    /// <summary>
    /// 3:59: Moriuchi, tackling 1, went in from behind on Taylor and won it three times in ten. One in six of those tackles is a straight red card, and that is a
    /// whole match with ten players.
    /// </summary>
    [Test]
    public void AWeakTacklerDoesNotGoInFromBehindEarly([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        Moment(side, false, (-6, -8), "H1:-16,0 H2:-6,-8 H3:-6,7 H4:-7,2 H5:-11,-6 H6:0,-6 H7:6,-11 H8:4,-4 H9:7,-3 H10:0,1 H11:7,2 "
            + "A1:14,-1 A2:7,7 A3:7,-9 A4:7,-4 A5:7,5 A6:4,3 A7:1,8 A8:1,-6 A9:-7,-1 A10:-4,3 A11:-7,-8", RomaAndRichmond);
        board.match.refereeLeniency = 4;
        var movement = board.movement;
        movement.isActivated = movement.isMovementPhaseDef = true;
        (movement.selectedToken, movement.selectedDefender) = (players["A11"], players["A11"]);
        GoalkeeperBoxEntryFixture.Invoke(board.grid, "CalculateGoalDistanceAndDangerousTackleCaches");
        Assert.That(At(-6, -8).IsDangerousTacklingPosition(board.match.homeTeamDirection, players["A11"].GetCurrentHex()), Is.True, "from behind");
        var tackle = Key("T", RoomActionType.Tackle);
        var stand = Key("N", RoomActionType.Decline);
        stand.isForfeit = true;
        Assert.That(Choose(ted ? Ted() : Mike(), new[] { tackle, stand }), Is.SameAs(ted ? stand : tackle));
    }

    // ---- Headers against us ----

    // Baez plays a high pass towards Gaham, who heads it on to Mbenga. Denier is the centre back nearest to the ball.
    private const string DenierIsLured = "H1:-14,0 H2:-6,-8 H3:-5,6 H4:-6,3 H5:-6,-3 H6:1,3 H7:5,-7 H8:4,-1 H9:7,-3 H10:4,1 H11:3,2 "
        + "A1:16,-2 A2:3,3 A3:7,-8 A4:6,0 A5:7,3 A6:4,3 A7:-1,8 A8:4,-6 A9:1,1 A10:-6,4 A11:-1,-9";

    /// <summary>
    /// 13:53, the owner: "I tried to play the high pass to a hex where Denier would be lured to jump." and "I would have moved Denier next to Mbenga". Denier
    /// jumped alone against Gaham, lost, and could not move in the next phase. "Denier, Manolis and Dionte were around."
    /// </summary>
    [Test]
    public void TheLastManIsNotLuredIntoAHeaderAlone([Values(1, -1)] int side)
    {
        Moment(side, false, (3, 2), DenierIsLured, RomaAndRichmond);
        var high = board.match.highPassManager;
        (high.isActivated, high.isWaitingForDefenderSelection, high.currentTargetHex) = (true, true, At(4, 1));
        var ted = Ted();
        RoomActionCandidate Offer(PlayerToken player, HexCell hex) => new() { manager = nameof(HighPassManager), actionType = RoomActionType.SetupMove,
            step = hex == null ? RoomDecisionStep.ChooseActor : RoomDecisionStep.ChooseTarget, actor = player, targetToken = hex == null ? player : null, targetHex = hex, isExecutableNow = true };
        var stay = new RoomActionCandidate { manager = nameof(HighPassManager), actionType = RoomActionType.Decline, key = "X", step = RoomDecisionStep.InterruptionChoice,
            isExecutableNow = true, isForfeit = true };
        var time = System.Diagnostics.Stopwatch.StartNew();
        var chosen = Choose(ted, players.Where(p => p.Key[0] == 'A' && p.Key != "A1").Select(p => Offer(p.Value, null)).Append(stay));
        TestContext.WriteLine($"runs {chosen.actor?.playerName} in {time.ElapsedMilliseconds} ms");
        if (chosen.actor != null)
        {
            (high.isWaitingForDefenderMove, high.selectedToken) = (true, chosen.actor);
            var steps = HexGridUtils.GetReachableHexes(board.grid, chosen.actor.GetCurrentHex(), 3).reachableHexes.Where(hex => hex.GetOccupyingToken() == null && !hex.isOutOfBounds);
            var to = Choose(ted, steps.Select(hex => Offer(chosen.actor, hex)).Append(stay), 2).targetHex;
            TestContext.WriteLine("to " + Real(to));
            board.Place(chosen.actor, to);
        }
        // The ball has come down, and the defence says who jumps.
        high.isActivated = high.isWaitingForDefenderSelection = high.isWaitingForDefenderMove = false;
        board.ball.PlaceAtCell(At(4, 1));
        var headers = board.match.shotManager.headerManager;
        (headers.isActivated, headers.isWaitingForDefenderSelection) = (true, true);
        headers.defenderWillJump.Clear();
        var near = players.Where(p => p.Key[0] == 'A' && p.Key != "A1" && HexGridUtils.GetHexStepDistance(p.Value.GetCurrentHex().coordinates, At(4, 1).coordinates) <= 2).ToList();
        var confirm = new RoomActionCandidate { manager = nameof(HeaderManager), actionType = RoomActionType.Header, step = RoomDecisionStep.Confirm, key = "Enter", isExecutableNow = true };
        for (int pick = 3; pick < 6; pick++)
        {
            var next = Choose(ted, near.Where(p => !headers.defenderWillJump.Contains(p.Value)).Select(p => new RoomActionCandidate { manager = nameof(HeaderManager),
                actionType = RoomActionType.Header, step = RoomDecisionStep.ChooseActor, actor = p.Value, targetToken = p.Value, isExecutableNow = true }).Append(confirm), pick);
            if (next.key == "Enter") break;
            headers.defenderWillJump.Add(next.actor);
        }
        TestContext.WriteLine("jump " + string.Join(" ", headers.defenderWillJump.Select(token => token.playerName)));
        Assert.That(headers.defenderWillJump, Has.Member(players["A9"]), "Dionte, the best header around, gets there and jumps");
    }

    // ---- Running with the ball ----

    /// <summary>40:57, the owner: why not two more towards the goal line? Ulisses had two hexes left and nobody of Roma within seven, and stopped.</summary>
    [Test]
    public void WithNobodyNearHeRunsOn([Values(1, -1)] int side)
    {
        Moment(side, true, (-12, 11), "H1:-17,1 H2:-5,9 H3:-11,-6 H4:-10,5 H5:-9,-4 H6:3,-5 H7:2,-8 H8:-4,1 H9:8,0 H10:2,1 H11:6,2 "
            + "A1:14,2 A2:-3,9 A3:12,-11 A4:7,-4 A5:7,2 A6:-3,4 A7:-10,9 A8:2,-4 A9:-4,-5 A10:-8,3 A11:16,-10", RomaAndRichmond);
        var way = Run(Ted(), "A7");
        TestContext.WriteLine("way " + string.Join(" ", way.Select(hex => Real(hex))));
        Assert.That(Real(way[^1]).x, Is.LessThanOrEqualTo(-14), "towards the goal line");
    }

    /// <summary>One run with the ball, hex by hex, as the game offers it. Gives the hexes on the way, the start included.</summary>
    private List<HexCell> Run(QuickManager manager, string shirt, bool shoots = false)
    {
        var movement = board.movement;
        var player = players[shirt];
        movement.isActivated = movement.isMovementPhaseAttack = true;
        var way = new List<HexCell> { player.GetCurrentHex() };
        RoomActionCandidate End(bool forfeit) => new() { manager = nameof(MatchManager), actionType = RoomActionType.Decline, key = "X",
            step = RoomDecisionStep.InterruptionChoice, isExecutableNow = true, isForfeit = forfeit };
        var select = new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement,
            step = RoomDecisionStep.ChooseActor, actor = player, targetToken = player, isExecutableNow = true };
        if (Choose(manager, new[] { select, End(true) }).isForfeit) return way;
        movement.selectedToken = player;
        int left = player.pace;
        var ball = board.ball.GetCurrentHex();
        if (ball != player.GetCurrentHex())
        {
            // First the way to the ball, and then on with the pace that is left.
            var hexes = HexGridUtils.GetReachableHexes(board.match.hexGrid, player.GetCurrentHex(), player.pace).reachableHexes.Where(hex => hex != ball)
                .Select(hex => new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement,
                    step = RoomDecisionStep.ChooseTarget, actor = player, targetHex = hex, isExecutableNow = true });
            var collect = new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement, key = "V",
                step = RoomDecisionStep.InterruptionChoice, isExecutableNow = true };
            Assert.That(Choose(manager, hexes.Append(collect), 2).key, Is.EqualTo("V"));
            left -= TacticalBoard.Distance(player.GetCurrentHex(), ball);
            board.Place(player, ball);
            board.match.attackHasPossession = true;
            board.match.SetLastToken(player);
            way = new List<HexCell> { ball };
        }
        for (int pace = left; pace > 0; pace--)
        {
            movement.isDribblerRunning = pace < player.pace;
            movement.remainingDribblerPace = pace;
            var steps = player.GetCurrentHex().GetNeighbors(board.grid).Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.GetOccupyingToken() == null)
                .Select(hex => new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement,
                    step = RoomDecisionStep.ChooseTarget, actor = player, targetHex = hex, isExecutableNow = true }).Append(End(true));
            // In the box a snapshot is offered after every step.
            bool snapshot = shoots && pace < left && player.GetCurrentHex().isInPenaltyBox == -side;
            if (snapshot)
                steps = steps.SkipLast(1).Append(Key("S", RoomActionType.Shot)).Append(Key("X", RoomActionType.ContinueWithoutShot));
            var chosen = Choose(manager, steps, 10 + pace);
            if (chosen.isForfeit || chosen.targetHex == null) break;
            board.Place(player, chosen.targetHex);
            board.ball.PlaceAtCell(chosen.targetHex);
            way.Add(chosen.targetHex);
        }
        return way;
    }

    private const string StewartOnTheWing = "H1:-14,0 H2:-5,-9 H3:-5,7 H4:-5,-6 H5:-5,2 H6:-3,-4 H7:1,-10 H8:2,-4 H9:2,2 H10:7,-6 H11:6,6 "
        + "A1:16,0 A2:8,8 A3:5,-12 A4:9,-4 A5:9,1 A6:2,1 A7:-5,5 A8:3,-4 A9:-1,-8 A10:6,-1 A11:-3,-6";

    /// <summary>31:03, "Decide where you want to go before you start dribbling, and use the fastest path. Do not go in circles."</summary>
    [Test]
    public void ARunHasItsEndBeforeItStarts([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        Moment(side, true, (5, -12), StewartOnTheWing);
        var way = Run(ted ? Ted() : Mike(), "A3");
        TestContext.WriteLine(string.Join(" ", way.Select(hex => Real(hex))));
        int shortest = TacticalBoard.Distance(way[0], way[^1]);
        if (!ted) Assert.That(way.Count - 1, Is.GreaterThan(shortest), "in a circle, as in the match");
        else Assert.That(way.Count - 1, Is.EqualTo(shortest).And.GreaterThan(0));
    }

    private const string YanevaOnTheLine = "H1:-12,0 H2:-4,-4 H3:-4,11 H4:-4,6 H5:-4,1 H6:0,3 H7:6,-9 H8:0,0 H9:6,1 H10:0,-3 H11:-1,10 "
        + "A1:16,0 A2:-1,12 A3:7,-10 A4:9,-4 A5:8,3 A6:-2,8 A7:-5,10 A8:2,-3 A9:-2,-2 A10:-5,4 A11:-4,-8";

    /// <summary>
    /// 20:46, "Now why did you stop? You had 3 more paces to force the offside line to go deeper, due to the ball." From column -7
    /// Robbie and Soares are onside again.
    /// </summary>
    [Test]
    public void ARunTakesTheOffsideLineAlong([Values(1, -1)] int side)
    {
        Moment(side, true, (-1, 12), YanevaOnTheLine);
        var way = Run(Ted(), "A2");
        TestContext.WriteLine(string.Join(" ", way.Select(hex => Real(hex))));
        Assert.That(Real(way[^1]).x, Is.LessThanOrEqualTo(-6));
    }

    private RoomActionCandidate FreeStep(QuickManager manager, string winner, string loser)
    {
        var (player, beaten) = (players[winner], players[loser]);
        var movement = board.movement;
        movement.isActivated = movement.isMovementPhaseDef = movement.isWaitingForReposition = true;
        (movement.repositionWinner, movement.repositionLoser) = (player, beaten);
        var steps = beaten.GetCurrentHex().GetNeighbors(board.grid).Where(hex => hex != null && !hex.isOutOfBounds && hex.GetOccupyingToken() == null)
            .Select(hex => new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.SetupMove,
                step = RoomDecisionStep.ChooseTarget, actor = player, targetHex = hex, isExecutableNow = true })
            .Append(new RoomActionCandidate { manager = nameof(MatchManager), actionType = RoomActionType.Decline, key = "X",
                step = RoomDecisionStep.InterruptionChoice, isExecutableNow = true, isForfeit = true });
        return Choose(manager, steps);
    }

    private const string RobbieWonIt = "H1:-12,0 H2:-4,-4 H3:-1,8 H4:-1,7 H5:-4,1 H6:0,3 H7:6,-9 H8:0,0 H9:6,1 H10:4,-1 H11:3,9 "
        + "A1:16,0 A2:-4,12 A3:7,-10 A4:9,-4 A5:8,3 A6:-2,8 A7:3,8 A8:2,-3 A9:-2,-2 A10:-4,4 A11:-4,-8";

    /// <summary>24:10, "Why not north-west of Sesay, to free up Robbie?" From there the way to goal is open, from the other side it is not.</summary>
    [Test]
    public void TheStepAfterATackleStartsTheRun([Values(1, -1)] int side)
    {
        Moment(side, true, (3, 8), RobbieWonIt);
        var to = FreeStep(Ted(), "A7", "H11").targetHex;
        Assert.That(to, Is.Not.Null);
        Assert.That(Real(to), Is.EqualTo((2, 10)).Or.EqualTo((2, 9)));
    }

    // ---- Passes ----

    private const string StewartInSpace = "H1:-14,0 H2:-5,-9 H3:-5,7 H4:-5,-3 H5:-5,2 H6:1,-2 H7:0,-6 H8:1,0 H9:2,2 H10:4,-3 H11:6,6 "
        + "A1:16,0 A2:8,8 A3:8,-8 A4:9,-4 A5:8,3 A6:1,3 A7:-5,5 A8:0,0 A9:-1,-4 A10:6,-1 A11:-5,-7";

    /// <summary>30:03, "Same result, no chances given to the defence": one hex shorter nobody can roll for the ball, and Stewart has the pace to take it on.</summary>
    [Test]
    public void APassIsPlayedWhereNobodyRollsForIt([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        Moment(side, true, (6, -1), StewartInSpace);
        var targets = HexGrid.GetHexesInRange(board.grid, At(5, -12), 2).Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0
            && TacticalBoard.Distance(hex, At(6, -1)) <= TacticalBoard.GroundRange && hex.GetOccupyingToken() == null).Select(hex => new RoomActionCandidate {
                manager = nameof(GroundBallManager), actionType = RoomActionType.GroundPass, step = RoomDecisionStep.ChooseTarget, targetHex = hex, isExecutableNow = true });
        var to = Choose(ted ? Ted() : Mike(), targets).targetHex;
        int rolls = GroundPassCommon.BuildOrderedInterceptionCandidates(board.grid, board.ball, to).Count;
        if (ted) Assert.That(rolls, Is.Zero);
        else Assert.That((Real(to), rolls), Is.EqualTo(((5, -12), 1)), "as in the match");
    }

    private const string SangInTheCorner = "H1:-14,0 H2:-6,-8 H3:-6,7 H4:-6,1 H5:-6,-3 H6:0,-4 H7:9,-9 H8:4,-4 H9:5,-4 H10:9,-7 H11:7,2 "
        + "A1:17,-2 A2:4,6 A3:11,-8 A4:6,-5 A5:8,2 A6:4,3 A7:1,8 A8:5,-8 A9:-7,-1 A10:-4,3 A11:-1,-9";

    /// <summary>
    /// 8:29, the left back near the own corner. Ted chose a short pass for the way back to his goalkeeper, nine hexes away. After a loose ball
    /// only six are allowed, so it became a pass to Manolis past Soares and Barisic, and Barisic got it. This goalkeeper is too slow to run on to it.
    /// </summary>
    [TestCase(1, 11, "P")]
    [TestCase(-1, 11, "P")]
    [TestCase(1, 6, "L")]
    [TestCase(-1, 6, "L")]
    public void APassIsOnlyChosenAsFarAsTheRulesAllow(int side, int allowed, string key)
    {
        Moment(side, true, (11, -8), SangInTheCorner, RomaAndRichmond);
        players["A1"].pace = 2;
        board.match.groundBallManager.imposedDistance = allowed;
        Assert.That(Choose(Ted(), FreePlay().Where(action => action.key != "C")).key, Is.EqualTo(key));
    }

    private const string StewartIsFree = "H1:-14,0 H2:-5,-9 H3:-5,7 H4:-5,-3 H5:-5,2 H6:1,-2 H7:0,-6 H8:1,0 H9:2,2 H10:4,-3 H11:6,6 "
        + "A1:16,0 A2:8,8 A3:8,-8 A4:9,-4 A5:8,3 A6:1,3 A7:-5,5 A8:0,0 A9:-1,-4 A10:6,-1 A11:-5,-7";

    /// <summary>Every hex a ground pass may go to.</summary>
    private RoomActionCandidate PassTarget(QuickManager manager, int range)
    {
        var from = board.ball.GetCurrentHex();
        var targets = board.grid.cells.Cast<HexCell>().Where(hex => hex != null && hex != from && !hex.isOutOfBounds && hex.isInGoal == 0
                && TacticalBoard.Distance(from, hex) <= range && hex.GetOccupyingToken() is not { isAttacker: false })
            .Select(hex => new RoomActionCandidate { manager = nameof(GroundBallManager), actionType = RoomActionType.GroundPass, step = RoomDecisionStep.ChooseTarget,
                targetHex = hex, targetToken = hex.GetOccupyingToken(), isExecutableNow = true });
        return Choose(manager, targets, 2);
    }

    /// <summary>
    /// 30:03 of the match against Mike Bassett. The pass went in front of the left back, past Mbenga, who rolled for it. To his feet
    /// it was clear, and from there he could have run with it to the same hex.
    /// </summary>
    [Test]
    public void APassGoesToFeetWhenTheReceiverCanCarryItThere([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        Moment(side, true, (6, -1), StewartIsFree);
        var read = new TacticalBoard(board.match, new ManagerTactics { generation = ManagerTactics.TedLasso });
        TestContext.WriteLine($"feet {read.PassChance(At(8, -8)):0.00} space {read.PassChance(At(5, -12)):0.00}");
        Assert.That((read.PassChance(At(8, -8)), read.PassChance(At(5, -12)) < 1f), Is.EqualTo((1f, true)), "clear to his feet, a roll in front of him");
        var target = PassTarget(ted ? Ted() : Mike(), TacticalBoard.GroundRange).targetHex;
        if (!ted) Assert.That(Real(target), Is.EqualTo((5, -12)), "as in the match");
        else Assert.That(read.PassChance(target), Is.EqualTo(1f), "nobody rolls for it");
    }

    /// <summary>The same with Mbenga in other places between them: no roll is given away while the way to somebody's feet is safer.</summary>
    [Test]
    public void NoRollIsGivenAwayForAPlaceTheReceiverCanRunTo([Values(1, -1)] int side, [Values(2, 4, 6)] int x)
    {
        for (int z = -11; z <= -3; z += 2)
        {
            Moment(side, true, (6, -1), StewartIsFree);
            if (At(x, z).GetOccupyingToken() != null) continue;
            board.Place(players["H10"], At(x, z));
            var read = new TacticalBoard(board.match, new ManagerTactics { generation = ManagerTactics.TedLasso });
            var target = PassTarget(Ted(), TacticalBoard.GroundRange).targetHex;
            if (target.GetOccupyingToken() == null)
                Assert.That(read.PassChance(target), Is.GreaterThanOrEqualTo(read.PassChance(read.WhoGets(target).hex)), $"Mbenga at {x},{z}");
        }
    }

    private const string SangGetsThereFirst = "H1:-14,0 H2:-6,-8 H3:-6,7 H4:-6,1 H5:-6,-3 H6:0,-4 H7:9,-9 H8:4,-4 H9:5,-4 H10:9,-7 H11:7,2 "
        + "A1:17,-2 A2:4,6 A3:9,-8 A4:6,-5 A5:8,2 A6:4,3 A7:1,8 A8:5,-8 A9:-7,-1 A10:-4,3 A11:-1,-9";

    /// <summary>
    /// 8:21. The loose ball was Sang's for certain, and he fetched it with the first of five moves. That ends the phase, so the other
    /// four were given away. They come first, and the ball is picked up with the last one.
    /// </summary>
    [Test]
    public void ACertainBallIsPickedUpWithTheLastMove([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        Moment(side, false, (11, -8), SangGetsThereFirst, RomaAndRichmond);
        MovementPhase(ted ? Ted() : Mike(), 5, false);
        Assert.That(players["A3"].GetCurrentHex(), Is.EqualTo(At(11, -8)), "the ball is fetched");
        Assert.That(board.movement.defendersMoved, ted ? Is.GreaterThan(0) : Is.Zero, "moves before the ball is picked up");
    }

    /// <summary>
    /// 8:29 again. The goalkeeper is out of reach for the short pass, but he can run on to it and back off with the ball. If he cannot get
    /// clear of every tackle with the pace that is left, the back pass is the wrong decision.
    /// </summary>
    [Test]
    public void TheGoalkeeperRunsOnToAShortBackPass([Values(1, -1)] int side, [Values] bool theyAreFast)
    {
        Moment(side, true, (11, -8), SangInTheCorner, RomaAndRichmond);
        var keeper = players["A1"];
        if (theyAreFast) foreach (var player in players.Values) if (player.isHomeTeam && !player.IsGoalKeeper) player.pace = 9;
        board.match.groundBallManager.imposedDistance = 6;
        string key = Choose(Ted(), FreePlay().Where(action => action.key != "C")).key;
        var target = PassTarget(Ted(), 6).targetHex;
        bool fetches = new TacticalBoard(board.match, new ManagerTactics { generation = ManagerTactics.TedLasso }).WhoGets(target)?.token == keeper;
        if (theyAreFast)
        {
            Assert.That((key, fetches), Is.EqualTo(("L", false)), "he would be tackled, and the short pass past two opponents is worse than a clearance");
            return;
        }
        Assert.That((key, fetches), Is.EqualTo(("P", true)));
        keeper.pace -= TacticalBoard.Distance(keeper.GetCurrentHex(), target);
        board.Place(keeper, target);
        board.ball.PlaceAtCell(target);
        board.match.SetLastToken(keeper);
        var way = Run(Ted(), "A1");
        TestContext.WriteLine(string.Join(" ", way.Select(hex => Real(hex))));
        Assert.That(new TacticalBoard(board.match, new ManagerTactics()).TackledWhereTheyStand(keeper, way[^1]), Is.Zero, "nobody can tackle him");
    }

    private const string KuzmicRanOnToIt = "H1:-14,-1 H2:2,-12 H3:1,6 H4:-3,-1 H5:-3,-6 H6:11,-9 H7:9,-8 H8:1,-2 H9:11,-5 H10:8,-5 H11:11,3 "
        + "A1:15,-2 A2:5,4 A3:3,-11 A4:6,-9 A5:9,-3 A6:2,2 A7:0,5 A8:11,-8 A9:-2,-8 A10:-3,0 A11:1,-6";
    private const string KuzmicAndTheOthers = "H1:5,1,5,6,4,0,5,6,4 H2:5,1,4,4,4,1,0,0,0 H3:5,3,4,3,4,1,0,0,0 H4:5,2,4,4,4,2,0,0,0 H5:5,1,5,3,4,4,0,0,0 H6:5,2,3,4,4,3,0,0,0 H7:4,5,1,3,4,4,0,0,0 H8:6,3,3,3,4,3,0,0,0 H9:4,2,1,6,4,5,0,0,0 H10:4,6,1,3,4,4,0,0,0 H11:5,3,2,2,4,5,0,0,0 "
        + "A1:6,2,5,5,4,0,5,5,4 A2:5,1,3,4,4,1,0,0,0 A3:5,4,3,4,4,2,0,0,0 A4:4,1,5,6,4,2,0,0,0 A5:5,4,3,4,4,5,0,0,0 A6:4,4,3,3,4,4,0,0,0 A7:5,3,1,5,4,4,0,0,0 A8:5,4,3,3,4,4,0,0,0 A9:5,4,1,4,4,5,0,0,0 A10:5,5,1,3,4,4,0,0,0 A11:4,5,1,2,4,4,0,0,0";
    private const string AzizRanOnToIt = "H1:-14,0 H2:-2,-11 H3:-2,7 H4:-2,4 H5:-2,-5 H6:7,-8 H7:9,-12 H8:6,0 H9:5,3 H10:8,-5 H11:2,8 "
        + "A1:16,-1 A2:5,7 A3:11,-13 A4:8,-6 A5:7,-2 A6:-1,0 A7:-1,8 A8:2,-6 A9:-2,-6 A10:-2,3 A11:-2,-12";
    private const string AzizAndTheOthers = "H1:6,2,5,5,4,0,5,5,4 H2:5,1,3,4,4,1,0,0,0 H3:5,4,3,4,4,2,0,0,0 H4:4,1,5,6,4,2,0,0,0 H5:5,4,3,4,4,5,0,0,0 H6:4,4,3,3,4,4,0,0,0 H7:5,3,1,5,4,4,0,0,0 H8:5,4,3,3,4,4,0,0,0 H9:5,4,1,4,4,5,0,0,0 H10:5,5,1,3,4,4,0,0,0 H11:4,5,1,2,4,4,0,0,0 "
        + "A1:5,1,5,6,4,0,5,6,4 A2:5,1,4,4,4,1,0,0,0 A3:5,3,4,3,4,1,0,0,0 A4:5,2,4,4,4,2,0,0,0 A5:5,1,5,3,4,4,0,0,0 A6:5,2,3,4,4,3,0,0,0 A7:4,5,1,3,4,4,0,0,0 A8:6,3,3,3,4,3,0,0,0 A9:4,2,1,6,4,5,0,0,0 A10:4,6,1,3,4,4,0,0,0 A11:5,3,2,2,4,5,0,0,0";

    /// <summary>
    /// Two matches of 30 December 2026 between Ted and Mike. The goalkeeper ran on to the back pass, took one step and went back again,
    /// where he was tackled: a rule for the place in goal took over from the run he had planned.
    /// </summary>
    [Test]
    public void TheGoalkeeperBacksOffFromEveryTackle([Values(1, -1)] int side, [Values] bool aziz)
    {
        var ball = aziz ? (13, -3) : (16, -4);
        Moment(side, true, ball, aziz ? AzizRanOnToIt : KuzmicRanOnToIt, aziz ? AzizAndTheOthers : KuzmicAndTheOthers);
        var keeper = players["A1"];
        var way = Run(Ted(), "A1");
        TestContext.WriteLine(string.Join(" ", way.Select(hex => Real(hex))));
        Assert.That(way.Distinct().Count(), Is.EqualTo(way.Count), "never back to where he was");
        Assert.That(new TacticalBoard(board.match, new ManagerTactics()).TackledWhereTheyStand(keeper, way[^1]), Is.Zero, "nobody can tackle him");
    }

    private const string KuzmicInTheCorner = "H1:-14,1 H2:-6,-5 H3:-3,9 H4:-6,3 H5:-5,-3 H6:3,1 H7:4,-4 H8:5,3 H9:9,4 H10:7,-2 H11:8,12 "
        + "A1:18,10 A2:7,12 A3:5,-8 A4:4,-3 A5:8,4 A6:3,2 A7:-2,10 A8:-1,-4 A9:-6,-3 A10:-5,3 A11:-4,-7";
    // Where the opponents went to mark the two who had come free.
    private const string TheyFollow = "H2:-6,-5 H3:-3,9 H4:-6,3 H5:-3,0 H6:3,1 H7:4,-4 H8:6,7 H9:9,8 H10:6,1 H11:11,10";

    /// <summary>
    /// 30:11 to 36:32 of a match between Mike and Ted on 30 December 2026. The goalkeeper had the ball in the corner, and Vladoiu and Abraham ran to
    /// the same two places and back five times. The owner: "running back and forth without the ball throughout is not acceptable, it reveals that
    /// you do not know what you are doing".
    /// </summary>
    [Test]
    public void NobodyRunsBackToWhereHeCameFrom([Values(1, -1)] int side)
    {
        Moment(side, true, (18, 10), KuzmicInTheCorner, KuzmicAndTheOthers);
        var ted = Ted();
        var came = new List<(PlayerToken player, HexCell from)>();
        var back = new List<string>();
        for (int phase = 0; phase < 4; phase++)
        {
            var before = players.Values.Where(p => p.isAttacker).ToDictionary(p => p, p => p.GetCurrentHex());
            MovementPhase(ted, 4, true, "A1");
            board.match.totalCompletedActions++;
            foreach (var (player, from) in before)
            {
                var to = player.GetCurrentHex();
                if (to == from) continue;
                if (TacticalBoard.Distance(from, to) >= 2 && came.Any(run => run.player == player && TacticalBoard.Distance(run.from, to) <= 1))
                    back.Add($"{player.playerName} {Real(from)} to {Real(to)}");
                came.Add((player, from));
            }
            foreach (string entry in (phase % 2 == 0 ? TheyFollow : KuzmicInTheCorner).Split(' ').Where(entry => entry[0] == 'H' && !entry.StartsWith("H1:")))
            {
                var at = entry.Split(':')[1].Split(',').Select(int.Parse).ToArray();
                if (At(at[0], at[1]).GetOccupyingToken() == null) board.Place(players[entry.Split(':')[0]], At(at[0], at[1]));
            }
        }
        Assert.That(back, Is.Empty);
    }

    private const string SoaresGoesIntoTheBox = "H1:-17,-1 H2:-10,-9 H3:-6,10 H4:-10,1 H5:-1,-4 H6:-6,-5 H7:2,-10 H8:-4,0 H9:7,3 H10:5,-6 H11:1,5 "
        + "A1:14,-1 A2:3,7 A3:-1,-10 A4:3,-9 A5:3,0 A6:-1,3 A7:-11,4 A8:-2,-4 A9:-10,-4 A10:-10,-3 A11:-10,-8";

    /// <summary>
    /// 38:00 of a match between Mike and Ted on 30 December 2026: into the box, a step out of it for a better angle, and back to the same hex. One
    /// rule wanted the angle, and the next step came from another rule that did not know about it.
    /// </summary>
    [Test]
    public void NobodyStepsBackAndForthForABetterAngle([Values(1, -1)] int side)
    {
        Moment(side, true, (-10, -3), SoaresGoesIntoTheBox, KuzmicAndTheOthers);
        var way = Run(Ted(), "A10", true);
        TestContext.WriteLine(string.Join(" ", way.Select(hex => Real(hex))));
        Assert.That(way.Count, Is.GreaterThan(1), "he goes for goal");
        Assert.That(way.Distinct().Count(), Is.EqualTo(way.Count), "never back to where he was");
    }

    private const string AbrahamHasTheBall = "H1:-13,-5 H2:-1,-13 H3:2,8 H4:-5,3 H5:-7,-5 H6:2,-3 H7:6,-12 H8:6,2 H9:7,3 H10:7,-9 H11:6,7 "
        + "A1:14,-2 A2:4,7 A3:2,-4 A4:6,-7 A5:6,1 A6:2,2 A7:4,5 A8:3,-2 A9:-5,-8 A10:-5,-1 A11:6,-9";
    // One phase later. The ball has not moved.
    private const string TheOthersMoveUp = "A2:4,7 A3:2,-4 A4:4,-8 A5:4,0 A6:2,2 A7:4,5 A8:0,-6 A9:-5,-8 A10:-5,-1 A11:4,-10 H1:-13,-5 H2:-1,-13 H3:-2,6 H4:-5,3 H5:-7,-5 H6:0,-4 H7:6,-12 H8:2,0 H9:6,-1 H10:5,-5 H11:6,7";

    /// <summary>A match between Ted and Mike on 30 December 2026: Aziz walked across his box and back while the ball lay still 27 hexes away.</summary>
    [Test]
    public void TheGoalkeeperDoesNotWalkAcrossHisBoxAndBack([Values(1, -1)] int side)
    {
        Moment(side, false, (-1, -13), AbrahamHasTheBall, AzizAndTheOthers);
        var ted = Ted();
        var keeper = players["A1"];
        var first = keeper.GetCurrentHex();
        // He went there in the match. Here it is the only hex that is offered.
        board.movement.isActivated = board.movement.isMovementPhaseDef = true;
        board.movement.selectedToken = keeper;
        var second = Choose(ted, new[] { new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement,
            step = RoomDecisionStep.ChooseTarget, actor = keeper, targetHex = At(13, 2), isExecutableNow = true } }, 500).targetHex;
        board.Place(keeper, second);
        board.match.totalCompletedActions++;
        foreach (var player in players.Values.Where(p => p != keeper)) player.GetCurrentHex().occupyingToken = null;
        foreach (string entry in TheOthersMoveUp.Split(' '))
        {
            var at = entry.Split(':')[1].Split(',').Select(int.Parse).ToArray();
            board.Place(players[entry.Split(':')[0]], At(at[0], at[1]));
        }
        MovementPhase(ted, 1, false, "A2", "A3", "A4", "A5", "A6", "A7", "A8", "A9", "A10", "A11");
        TestContext.WriteLine($"goalkeeper {Real(first)} {Real(second)} {Real(keeper.GetCurrentHex())}");
        Assert.That(TacticalBoard.Distance(first, keeper.GetCurrentHex()), Is.GreaterThan(1));
    }

    private const string SoaresIsAway = "H1:-18,0 H2:-16,-6 H3:-14,-1 H4:-10,-11 H5:-10,-4 H6:-8,-8 H7:-16,1 H8:-16,-3 H9:4,1 H10:1,-8 H11:-14,0 "
        + "A1:14,-2 A2:-10,2 A3:-13,-11 A4:-9,-3 A5:-13,-2 A6:-17,-2 A7:-15,-8 A8:-13,-6 A9:-18,-5 A10:-8,-7 A11:-11,-12";
    private const string SoaresIsStillAway = "H1:-18,0 H2:-14,-6 H3:-14,-1 H4:-10,-6 H5:-10,-4 H6:-8,-8 H7:-12,3 H8:-14,-3 H9:8,3 H10:6,-7 H11:-14,0 "
        + "A1:14,-2 A2:-10,2 A3:-9,-9 A4:-9,-3 A5:-9,-1 A6:-12,-3 A7:-10,-5 A8:-13,-6 A9:-18,-5 A10:-8,-7 A11:-5,-10";

    /// <summary>
    /// 22:42 and 24:07 of the owner's match: Soares runs at goal, and the five moves went to the players who were too far away to catch anybody.
    /// </summary>
    [Test]
    public void TheMovesGoToWhoeverCanStopTheAttack([Values(1, -1)] int side, [Values] bool later)
    {
        var ball = later ? (6, -7) : (1, -8);
        Moment(side, false, ball, later ? SoaresIsStillAway : SoaresIsAway, RomaAndRichmond);
        var before = players.Values.ToDictionary(p => p, p => p.GetCurrentHex());
        MovementPhase(Ted(), 5, false);
        TestContext.WriteLine("moved " + string.Join(" ", before.Where(p => p.Key.GetCurrentHex() != p.Value).Select(p => $"{p.Key.playerName} {Real(p.Value)}")));
        bool Moved(string shirt) => players[shirt].GetCurrentHex() != before[players[shirt]];
        // 24:07: Moriuchi is the last man and fast enough. 22:42: Ferraro and Moriuchi still have a chance, and Delgado, the furthest away, has none.
        Assert.That(Moved("A11"), Is.True, "Moriuchi runs back");
        if (!later) Assert.That(Moved("A2") && !Moved("A6"), Is.True, "Ferraro runs back, and Delgado waits");
    }

    private const string RichmondAndRoma = "H1:6,1,0,0,3,0,4,6,5 H2:6,2,4,4,4,3,0,0,0 H3:5,2,5,4,6,1,0,0,0 H4:4,1,6,5,6,2,0,0,0 H5:4,2,6,4,5,2,0,0,0 H6:5,4,3,4,5,2,0,0,0 H7:5,3,2,2,6,5,0,0,0 H8:4,2,5,5,6,3,0,0,0 H9:4,2,4,6,4,3,0,0,0 H10:4,4,3,3,5,5,0,0,0 H11:6,3,1,2,6,3,0,0,0 "
        + "A1:5,1,0,0,4,0,5,6,2 A2:5,2,5,4,6,2,0,0,0 A3:6,1,3,5,4,1,0,0,0 A4:5,1,5,3,5,4,0,0,0 A5:5,3,4,5,5,3,0,0,0 A6:5,2,3,3,4,3,0,0,0 A7:4,5,2,3,4,5,0,0,0 A8:4,4,1,6,5,4,0,0,0 A9:4,2,1,4,4,6,0,0,0 A10:5,5,1,3,6,4,0,0,0 A11:5,5,3,5,6,5,0,0,0";
    private const string MoriuchiIsBesieged = "H1:-14,2 H2:10,-2 H3:13,10 H4:9,2 H5:13,1 H6:17,1 H7:15,7 H8:13,5 H9:18,5 H10:8,7 H11:11,11 "
        + "A1:18,0 A2:16,6 A3:14,1 A4:16,11 A5:11,8 A6:10,12 A7:16,-1 A8:16,3 A9:0,0 A10:8,5 A11:14,0";

    /// <summary>
    /// 22:00, the owner: "I expect Murphy to win the following tackle, so I give him a passing option". A tackle that is won ends the phase, so
    /// the moves that are left are played first and the tackle comes last.
    /// </summary>
    [Test]
    public void TheTackleComesLast([Values(1, -1)] int side)
    {
        Moment(side, false, (11, 11), MoriuchiIsBesieged, RichmondAndRoma);
        board.movement.defendersMoved = 1;
        var before = players.Where(p => p.Key[0] == 'A').ToDictionary(p => p.Key, p => p.Value.GetCurrentHex());
        var ball = board.ball.GetCurrentHex();
        var order = new List<string>();
        for (int left = 4; left > 0 && !order.Any(shirt => TacticalBoard.Distance(players[shirt].GetCurrentHex(), ball) == 1); left--)
        {
            MovementPhase(Ted(), 1, false, order.Append("A6").ToArray());
            var moved = before.Keys.FirstOrDefault(shirt => !order.Contains(shirt) && players[shirt].GetCurrentHex() != before[shirt]);
            if (moved == null) break;
            order.Add(moved);
        }
        TestContext.WriteLine("order " + string.Join(" ", order));
        Assert.That(TacticalBoard.Distance(players[order[^1]].GetCurrentHex(), ball), Is.EqualTo(1), "somebody tackles");
        Assert.That(order.Count, Is.GreaterThan(1), "others move before the tackle");
        // All ten of the others are at column 8 or deeper.
        Assert.That(order.Take(order.Count - 1).All(shirt => Real(players[shirt].GetCurrentHex()).x < 8), Is.True, "somebody offers himself in the space in front");
    }

    private const string SangIsTheLastMan = "H1:-14,0 H2:-6,-8 H3:-5,6 H4:-7,3 H5:-6,-3 H6:-2,0 H7:3,-8 H8:0,-3 H9:5,-4 H10:4,1 H11:4,6 "
        + "A1:16,-2 A2:3,8 A3:11,-11 A4:6,-5 A5:9,6 A6:4,3 A7:-1,8 A8:5,-8 A9:-3,1 A10:-6,4 A11:-1,-9";
    private const string BeforeTheCorner = "H1:-15,-3 H2:-6,-8 H3:-6,7 H4:-7,2 H5:-7,-3 H6:-3,2 H7:4,-8 H8:-4,1 H9:4,3 H10:3,-2 H11:5,7 "
        + "A1:16,0 A2:8,8 A3:8,-8 A4:8,-3 A5:9,2 A6:4,0 A7:-5,6 A8:0,-1 A9:-3,-4 A10:-3,3 A11:-12,-4";

    /// <summary>10:58, the owner: "The defense is unbalanced, Denier and Sang could have been used in the 2f2 to gain 2 hexes up in the offside line."</summary>
    [Test]
    public void TheLastManMovesUpWhenHisTeamHasTheBall([Values(1, -1)] int side)
    {
        Moment(side, true, (3, 8), SangIsTheLastMan, RomaAndRichmond);
        var movement = board.movement;
        movement.isActivated = movement.isMovementPhase2f2 = true;
        movement.isMovementPhaseAttack = movement.isMovementPhaseDef = false;
        var moved = new[] { "A2", "A10", "A9", "A7" };
        var chosen = Choose(Ted(), players.Where(p => p.Key[0] == 'A' && !moved.Contains(p.Key)).Select(p => new RoomActionCandidate { manager = nameof(MovementPhaseManager),
            actionType = RoomActionType.StartMovement, step = RoomDecisionStep.ChooseActor, actor = p.Value, targetToken = p.Value, isExecutableNow = true }));
        Assert.That(chosen.actor, Is.EqualTo(players["A3"]), "Sang goes up");
    }

    /// <summary>17:48, the owner: "Why not keep the defense balanced? You kept my 7, 9 and 10 onside." The moves in the final third are free.</summary>
    [Test]
    public void TheDefenceGoesUpTogetherWithFreeMoves([Values(1, -1)] int side)
    {
        Moment(side, true, (-18, -12), BeforeTheCorner, RomaAndRichmond);
        var ted = Ted();
        board.match.finalThirdManager.isActivated = true;
        var free = new List<string> { "A2", "A3", "A4", "A5" };
        for (int situation = 1; free.Count > 0; situation += 2)
        {
            RoomActionCandidate Offer(string shirt, HexCell hex) => new() { manager = nameof(FinalThirdManager), actionType = RoomActionType.FinalThird,
                step = hex == null ? RoomDecisionStep.ChooseActor : RoomDecisionStep.ChooseTarget, actor = players[shirt], targetToken = hex == null ? players[shirt] : null,
                targetHex = hex, isExecutableNow = true };
            var enter = new RoomActionCandidate { manager = nameof(FinalThirdManager), actionType = RoomActionType.Decline, key = "Enter",
                step = RoomDecisionStep.InterruptionChoice, isExecutableNow = true, isForfeit = true };
            var chosen = Choose(ted, free.Select(shirt => Offer(shirt, null)).Append(enter), situation);
            if (chosen.isForfeit) break;
            string mover = players.First(p => p.Value == chosen.actor).Key;
            var hexes = HexGridUtils.GetReachableHexes(board.grid, chosen.actor.GetCurrentHex(), FinalThirdManager.StandardMovementRange).reachableHexes;
            chosen = Choose(ted, hexes.Select(hex => Offer(mover, hex)).Append(enter), situation + 1);
            if (chosen.isForfeit) break;
            board.Place(players[mover], chosen.targetHex);
            free.Remove(mover);
        }
        board.match.finalThirdManager.isActivated = false;
        int line = players.Where(p => p.Key[0] == 'A' && p.Key != "A1").Max(p => Real(p.Value.GetCurrentHex()).x);
        TestContext.WriteLine("line " + line);
        // Delgado (A6) stands on column 4 and has no free move, so the line cannot be higher than that.
        Assert.That(line, Is.EqualTo(4));
        Assert.That(Real(players["H11"].GetCurrentHex()).x, Is.GreaterThan(line), "one of the forwards who wait is offside now");
    }

    private const string DionteAtTheFarPost = "H1:-18,0 H2:-18,-3 H3:-16,1 H4:-16,-6 H5:-14,-5 H6:-6,1 H7:4,-8 H8:-16,-3 H9:4,3 H10:3,-2 H11:-14,0 "
        + "A1:14,-1 A2:-16,2 A3:8,-8 A4:-13,-1 A5:9,2 A6:-18,-2 A7:-18,-12 A8:-13,-6 A9:-17,-4 A10:-16,-5 A11:-12,-7";

    /// <summary>
    /// 17:48, the owner: "You have a 6 header in the box ... and you pass to Cuzman to snapshot with 5-1=4 and potential blocks?" The cross to Dionte
    /// was worth 23%, and the snapshot after the short corner 14%.
    /// </summary>
    [Test]
    public void ACornerGoesToTheGoodHeader([Values(1, -1)] int side)
    {
        Moment(side, true, (-18, -12), DionteAtTheFarPost, RomaAndRichmond);
        board.match.freeKickManager.isActivated = board.match.freeKickManager.isCornerKick = true;
        var chosen = Choose(Ted(), new[] { Key("P", RoomActionType.GroundPass), Key("C", RoomActionType.HighPass) });
        Assert.That(chosen.key, Is.EqualTo("C"));
    }

    /// <summary>17:48, the owner: "Wow, this is too offensive. If I win the ball, you are dead." Eight of the ten were up, and three of his forwards waited.</summary>
    [Test]
    public void EnoughStayBehindAtACorner([Values(1, -1)] int side)
    {
        Moment(side, true, (-18, -12), BeforeTheCorner, RomaAndRichmond);
        board.Place(players["A7"], At(-18, -12));
        board.match.freeKickManager.isActivated = board.match.freeKickManager.isCornerKick = true;
        board.match.currentState = MatchManager.GameState.FreeKickAtt1;
        var ted = Ted();
        RoomActionCandidate SetUp(PlayerToken player, HexCell hex) => new() { manager = nameof(FreeKickManager), actionType = RoomActionType.FreeKick, targetHex = hex,
            step = hex == null ? RoomDecisionStep.ChooseActor : RoomDecisionStep.ChooseTarget, actor = player, targetToken = hex == null ? player : null, isExecutableNow = true };
        var leave = new RoomActionCandidate { manager = nameof(FreeKickManager), actionType = RoomActionType.FreeKick, step = RoomDecisionStep.InterruptionChoice,
            key = "X", isForfeit = true, isExecutableNow = true };
        var waiting = players.Where(p => p.Key[0] == 'A' && p.Key != "A1" && p.Key != "A7").Select(p => p.Value).ToList();
        for (int move = 0; move < 7; move++)
        {
            var chosen = Choose(ted, waiting.Select(p => SetUp(p, null)).Append(leave), 2 * move + 1);
            if (chosen.isForfeit) break;
            var player = chosen.actor;
            var free = board.grid.cells.Cast<HexCell>().Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.GetOccupyingToken() == null);
            chosen = Choose(ted, free.Select(hex => SetUp(player, hex)).Append(leave), 2 * move + 2);
            if (!chosen.isForfeit) board.Place(player, chosen.targetHex);
            waiting.Remove(player);
        }
        var mine = players.Where(p => p.Key[0] == 'A' && p.Key != "A1" && p.Key != "A7").Select(p => (p.Key, Real(p.Value.GetCurrentHex()).x)).ToList();
        TestContext.WriteLine("where " + string.Join(" ", mine));
        Assert.That(mine.Count(p => p.x >= -4), Is.GreaterThanOrEqualTo(4), "four stay behind against three");
        Assert.That(players["A9"].GetCurrentHex().isInPenaltyBox, Is.EqualTo(-side), "Dionte, the best header, goes up");
    }

    // Two corners of Ted Lasso: two men back against three forwards, and then nobody but the goalkeeper.
    private const string TwoStayBack = "H1:-18,0 H2:-18,-3 H3:-16,1 H4:-16,-6 H5:-14,-5 H6:-6,1 H7:4,-8 H8:-16,-3 H9:4,3 H10:3,-2 H11:-14,0 "
        + "A1:14,-1 A2:-16,2 A3:8,-8 A4:-13,-1 A5:9,2 A6:-18,-2 A7:-18,-12 A8:-13,-6 A9:-17,-4 A10:-16,-5 A11:-12,-7";
    private const string NobodyStaysBack = "H1:-18,0 H2:-18,-3 H3:-14,-1 H4:-17,-7 H5:-14,-5 H6:-10,-5 H7:-16,1 H8:-16,-3 H9:0,0 H10:-8,0 H11:-14,0 "
        + "A1:14,-1 A2:-16,2 A3:-16,-7 A4:-13,-1 A5:-13,-2 A6:-17,-2 A7:-18,-12 A8:-13,-6 A9:-18,-5 A10:-9,-6 A11:-14,-10";

    /// <summary>17:48 and 18:27, "If I win the ball, you are dead". The second goal came from there.</summary>
    [Test]
    public void TheRunnersWhoAreFreeForACounterAttackAreSeen([Values(1, -1)] int side, [Values] bool twoStayBack)
    {
        Moment(side, true, (-18, -12), twoStayBack ? TwoStayBack : NobodyStaysBack, RomaAndRichmond);
        // The three forwards of the first corner are further away than one pass. One of them still has two men who can get in front.
        Assert.That(new TacticalBoard(board.match, new ManagerTactics()).FreeRunners(At(-18, -12)), Is.EqualTo(twoStayBack ? 1f : 3f));
        // Everybody at home again: the same loss is covered.
        for (int number = 2; number <= 11; number++) board.Place(players["A" + number], At(12, number * 2 - 13));
        Assert.That(new TacticalBoard(board.match, new ManagerTactics()).FreeRunners(At(-18, -12)), Is.Zero, "everybody at home");
    }

    private const string MarellWonIt = "H1:-12,0 H2:-4,-6 H3:-4,6 H4:-4,-2 H5:-4,3 H6:0,2 H7:5,-5 H8:-1,-4 H9:6,2 H10:8,-3 H11:-3,8 "
        + "A1:14,0 A2:-2,6 A3:-4,-3 A4:7,-4 A5:5,2 A6:-2,3 A7:-7,6 A8:-6,0 A9:-6,-1 A10:-6,3 A11:-3,-1";
    private const string MarellIsFree = "H1:-12,0 H2:-4,-6 H3:-4,6 H4:-4,-2 H5:-4,3 H6:0,2 H7:5,-5 H8:-1,-4 H9:6,2 H10:8,-3 H11:-3,8 "
        + "A1:14,0 A2:-2,6 A3:-4,-3 A4:8,-2 A5:5,2 A6:-2,3 A7:-7,6 A8:-6,0 A9:-6,-1 A10:-6,3 A11:-3,-1";

    /// <summary>42:53, "Excellent choice": back to Mikhailov, although every other way was closed.</summary>
    [Test]
    public void TheGoalkeeperIsTheWayOut([Values(1, -1)] int side)
    {
        Moment(side, true, (8, -2), MarellIsFree);
        Assert.That(Choose(Ted(), FreePlay()).key, Is.EqualTo("P"));
        var mates = players.Values.Where(p => p.isAttacker && p != players["A4"] && TacticalBoard.Distance(p.GetCurrentHex(), At(8, -2)) <= TacticalBoard.GroundRange)
            .Select(p => new RoomActionCandidate { manager = nameof(GroundBallManager), actionType = RoomActionType.GroundPass, step = RoomDecisionStep.ChooseTarget,
                targetHex = p.GetCurrentHex(), targetToken = p, isExecutableNow = true });
        Assert.That(Choose(Ted(), mates).targetToken, Is.SameAs(players["A1"]));
    }

    /// <summary>42:44, "If you had foreseen that a pass to Miki would be the next move, this is correct." Mike had not.</summary>
    [Test]
    public void TheStepAfterATackleOpensTheWayBack([Values(1, -1)] int side)
    {
        Moment(side, true, (7, -4), MarellWonIt);
        var chosen = FreeStep(Ted(), "A4", "H10");
        if (chosen.targetHex != null) { board.Place(players["A4"], chosen.targetHex); board.ball.PlaceAtCell(chosen.targetHex); }
        var back = players["A1"].GetCurrentHex();
        Assert.That(GroundPassCommon.ValidateStandardPassPath(board.grid, board.ball, back, TacticalBoard.GroundRange, logFailures: false).IsValid, Is.True);
        Assert.That(GroundPassCommon.BuildOrderedInterceptionCandidates(board.grid, board.ball, back), Is.Empty);
    }

    // ---- The goalkeeper ----

    private const string FruinHeadsItOn = "H1:-12,0 H2:-7,-6 H3:-5,7 H4:-5,3 H5:-5,-4 H6:-4,-1 H7:4,-6 H8:1,0 H9:6,1 H10:0,-3 H11:8,5 "
        + "A1:14,-1 A2:8,8 A3:7,-10 A4:8,-3 A5:7,1 A6:0,4 A7:-8,3 A8:-3,-6 A9:-8,-6 A10:2,-1 A11:-8,-7";

    /// <summary>
    /// 15:35, "I send the ball in the box now, to force Miki to move before Sesay moves on to it. Miki is wrong to not move." Sesay needs
    /// four of six paces, and with the other two finds an open goal unless Mikhailov steps to (14, 0) or (15, -1).
    /// </summary>
    [Test]
    public void TheFreeStepIsMadeForWhoGetsTheBall([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        Moment(side, false, (6, 1), FruinHeadsItOn);
        var header = board.match.shotManager.headerManager;
        header.isActivated = true;
        typeof(HeaderManager).GetProperty(nameof(HeaderManager.CommittedHeaderPassTarget)).SetValue(header, At(12, 4));
        board.keeper.isActivated = true;
        // The game lists staying first.
        var steps = At(14, -1).GetNeighbors(board.grid).Where(hex => hex.GetOccupyingToken() == null).Select(hex => new RoomActionCandidate {
            manager = nameof(GoalKeeperManager), actionType = RoomActionType.GoalkeeperSave, step = RoomDecisionStep.ChooseTarget, actor = players["A1"], targetHex = hex, isExecutableNow = true })
            .Prepend(new RoomActionCandidate { manager = nameof(GoalKeeperManager), actionType = RoomActionType.Decline, key = "X", step = RoomDecisionStep.InterruptionChoice,
                actor = players["A1"], isExecutableNow = true, isForfeit = true });
        var chosen = Choose(ted ? Ted() : Mike(), steps);
        if (ted) Assert.That(Real(chosen.targetHex), Is.EqualTo((14, 0)).Or.EqualTo((15, -1)));
        else Assert.That(chosen.key, Is.EqualTo("X"), "as in the match");
    }

    private const string SesayNextToIt = "H1:-12,0 H2:-3,-8 H3:-1,8 H4:-3,4 H5:-3,-1 H6:0,-1 H7:3,-13 H8:3,-6 H9:13,1 H10:7,-8 H11:13,7 "
        + "A1:13,2 A2:5,4 A3:7,-10 A4:7,-7 A5:6,0 A6:-2,4 A7:0,6 A8:0,-7 A9:-6,-8 A10:-7,0 A11:-3,-13";

    /// <summary>
    /// 27:49: next to the loose ball Mikhailov had one roll in two, and an empty goal behind him when it failed. Between the ball and the
    /// goal Sesay was held to one in five.
    /// </summary>
    [Test]
    public void TheGoalIsNotLeftForALooseBall([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        Moment(side, false, (14, 8), SesayNextToIt);
        MovementPhase(ted ? Ted() : Mike(), 5, false, "H11", "H9", "H5", "H2");
        var (x, z) = Real(players["A1"].GetCurrentHex());
        if (ted) Assert.That(x >= 15 && x <= 17 && z >= 0 && z <= 4, Is.True, $"({x}, {z})");
        else Assert.That((x, z), Is.EqualTo((14, 7)), "as in the match");
    }

    private const string SesayBesideTheGoal = "H1:-12,0 H2:-2,-6 H3:-1,10 H4:-2,7 H5:-2,-1 H6:4,4 H7:4,-2 H8:0,5 H9:13,2 H10:14,0 H11:17,7 "
        + "A1:17,1 A2:6,7 A3:7,-8 A4:7,-3 A5:11,4 A6:-2,5 A7:3,8 A8:-1,-1 A9:-7,0 A10:-2,2 A11:1,-5";

    /// <summary>
    /// 12:57: Sesay and Mikhailov on the same column, so the shot passed behind him and he could only block it. "Miki should have moved to
    /// cover the goal better and force a save."
    /// </summary>
    [Test]
    public void TheGoalkeeperStandsWhereTheShotStillHasToPass([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        Moment(side, false, (17, 7), SesayBesideTheGoal);
        MovementPhase(ted ? Ted() : Mike(), 5, false, "H11", "H9", "H10", "H2");
        Assert.That(Real(players["A1"].GetCurrentHex()).x, ted ? Is.EqualTo(18) : Is.EqualTo(17));
    }

    // ---- Corners ----

    private const string VladoiuTakesTheCorner = "H1:-14,3 H2:-10,-6 H3:-10,7 H4:-9,-4 H5:-12,5 H6:2,-1 H7:5,-9 H8:1,-5 H9:4,0 H10:6,-6 H11:4,4 "
        + "A1:14,1 A2:2,9 A3:6,-7 A4:3,-2 A5:3,2 A6:-2,5 A7:-12,4 A8:1,-6 A9:-3,-6 A10:-1,1 A11:-18,12";

    /// <summary>36:17, "You brought up Yaneva, and you didn't touch Marell and Jung, your best headers."</summary>
    [Test]
    public void TheBestHeadersGoUpForACorner([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        Moment(side, true, (-18, 12), VladoiuTakesTheCorner);
        board.match.freeKickManager.isActivated = board.match.freeKickManager.isCornerKick = true;
        board.match.currentState = MatchManager.GameState.FreeKickAtt1;
        var manager = ted ? Ted() : Mike();
        RoomActionCandidate SetUp(PlayerToken player, HexCell hex) => new() { manager = nameof(FreeKickManager), actionType = RoomActionType.FreeKick, targetHex = hex,
            step = hex == null ? RoomDecisionStep.ChooseActor : RoomDecisionStep.ChooseTarget, actor = player, targetToken = hex == null ? player : null, isExecutableNow = true };
        var waiting = players.Where(p => p.Key[0] == 'A' && p.Key != "A1" && p.Key != "A11").Select(p => p.Value).ToList();
        for (int move = 0; move < 6; move++)
        {
            var player = Choose(manager, waiting.Select(p => SetUp(p, null)), 2 * move + 1).actor;
            var free = board.grid.cells.Cast<HexCell>().Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.GetOccupyingToken() == null);
            board.Place(player, Choose(manager, free.Select(hex => SetUp(player, hex)), 2 * move + 2).targetHex);
            waiting.Remove(player);
        }
        bool InTheBox(string shirt) => players[shirt].GetCurrentHex().isInPenaltyBox == -side;
        if (ted) Assert.That(InTheBox("A4") && InTheBox("A5") && InTheBox("A6"), Is.True, "Marell, Jung and Byrne");
        else Assert.That(InTheBox("A4") || InTheBox("A5"), Is.False, "as in the match");
    }

    /// <summary>In the second round against Mike the goalkeeper went to the corner flag, as if the taker could run and shoot. A header into the empty goal followed.</summary>
    [Test]
    public void TheGoalkeeperStaysInGoalForACorner([Values(1, -1)] int side, [Values(false, true)] bool ted)
    {
        Moment(side, false, (18, -12), "H1:-14,1 H2:0,6 H3:-2,9 H4:3,-2 H5:3,2 H6:1,1 H7:18,-1 H8:4,-6 H9:18,-12 H10:12,-4 H11:15,-8 "
            + "A1:15,-1 A2:8,-8 A3:6,8 A4:6,3 A5:17,-10 A6:3,-7 A7:16,-10 A8:-1,0 A9:-3,3 A10:-3,-2 A11:2,4");
        board.match.freeKickManager.isActivated = board.match.freeKickManager.isCornerKick = true;
        board.match.currentState = MatchManager.GameState.FreeKickDefGK1;
        var keeper = players["A1"];
        var free = At(15, -1).GetNeighbors(board.grid).Concat(HexGrid.GetHexesInRange(board.grid, At(18, 0), 9)).Distinct()
            .Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.isInPenaltyBox == side && hex.GetOccupyingToken() == null);
        var chosen = Choose(ted ? Ted() : Mike(), free.Select(hex => new RoomActionCandidate { manager = nameof(FreeKickManager), actionType = RoomActionType.FreeKick,
            step = RoomDecisionStep.ChooseTarget, actor = keeper, targetHex = hex, isExecutableNow = true }));
        Assert.That(Mathf.Abs(Real(chosen.targetHex).z), Is.LessThanOrEqualTo(4), "between the posts");
    }

    /// <summary>
    /// 48 matches against Mike: his forward stands free and level with the back line, and the ball can be played to him. The nearest
    /// defender left him for somebody on the wing. He ran twice and took a snapshot worth 32%.
    /// </summary>
    [Test]
    public void TheForwardWhoGetsTheBallNextIsNotLeft([Values(1, -1)] int side)
    {
        Moment(side, true, (5, -10), "H1:-12,-2 H2:-6,-8 H3:-6,8 H4:-6,3 H5:-6,-3 H6:0,-2 H7:-1,-9 H8:2,0 H9:3,3 H10:3,-2 H11:-1,9 "
            + "A1:16,0 A2:8,8 A3:5,-10 A4:8,-3 A5:9,3 A6:2,3 A7:1,7 A8:1,-5 A9:-6,-6 A10:1,-1 A11:-4,-11");
        MovementPhase(Ted(), true, 5, false);
        Assert.That(GoalSide("A9", 2), Is.Not.Empty, "somebody stays with A9");
    }

    /// <summary>With a team-mate in the passing lane the nearest defender still stays: the passer can take two steps, or lift the ball.</summary>
    [Test]
    public void SomebodyInTheLaneDoesNotFreeTheMarker([Values(1, -1)] int side)
    {
        Moment(side, true, (5, -10), "H1:-12,-2 H2:-6,-8 H3:-6,8 H4:-6,3 H5:-4,-7 H6:0,-2 H7:3,-10 H8:2,0 H9:3,3 H10:3,-2 H11:-1,9 "
            + "A1:16,0 A2:8,8 A3:5,-10 A4:8,-3 A5:9,3 A6:2,3 A7:1,7 A8:1,-5 A9:-6,-6 A10:1,-1 A11:-4,-11");
        MovementPhase(Ted(), true, 3, false, "H5", "H7");
        Assert.That(GoalSide("A9", 2), Does.Contain("H2"), "H2 stays with A9");
    }

    /// <summary>The next phase of the same attack: he has the ball five steps from a snapshot, and nobody got into his way.</summary>
    [Test]
    public void SomebodyGetsBetweenTheRunnerAndTheGoal([Values(1, -1)] int side)
    {
        Moment(side, true, (-11, -8), "H1:-14,-3 H2:-3,-11 H3:-6,8 H4:-6,3 H5:-6,-3 H6:0,-2 H7:3,-9 H8:2,0 H9:3,3 H10:2,-5 H11:3,6 "
            + "A1:16,0 A2:8,8 A3:0,-9 A4:8,-3 A5:9,3 A6:3,2 A7:1,7 A8:-4,-6 A9:-11,-8 A10:1,-1 A11:-8,-9");
        MovementPhase(Ted(), true, 5, false);
        Assert.That(GoalSide("A9", 3), Is.Not.Empty, "somebody is in the way of A9");
    }

    /// <summary>The person's defenders this near to an opponent who are level with that player or closer to the own goal.</summary>
    private List<string> GoalSide(string opponent, int near)
    {
        var at = players[opponent].GetCurrentHex();
        return players.Where(p => p.Value.isHomeTeam && !p.Value.IsGoalKeeper && Real(p.Value.GetCurrentHex()).x <= Real(at).x
            && TacticalBoard.Distance(at, p.Value.GetCurrentHex()) <= near).Select(p => p.Key).ToList();
    }
}
