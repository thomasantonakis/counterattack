using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;

[Category("QuickManager")]
public sealed class QuickManagerTests
{
    private GoalkeeperBoxEntryFixture board;

    [SetUp] public void SetUp() => board = new GoalkeeperBoxEntryFixture();
    [TearDown] public void TearDown() => board.Dispose();

    private TacticalBoard Read(ManagerTactics tactics = null) => new(board.match, tactics ?? new ManagerTactics());

    [Test]
    public void ManagersKeepTheirTacticsWhenSavedAndLoaded()
    {
        var manager = new ManagerTactics { name = "Brave" };
        manager[Tactic.ShotUrge] = 2.5f;
        manager[Tactic.LossFear] = -3f;
        var loaded = JsonConvert.DeserializeObject<ManagerTactics>(JsonConvert.SerializeObject(manager));
        Assert.That(loaded.name, Is.EqualTo("Brave"));
        Assert.That(loaded[Tactic.ShotUrge], Is.EqualTo(2.5f));
        Assert.That(loaded[Tactic.LossFear], Is.EqualTo(ManagerTactics.Lowest), "values stay in range");
        Assert.That(loaded[Tactic.Press], Is.EqualTo(1f), "an unknown tactic is neutral");
    }

    [TestCase(1)]
    [TestCase(-1)]
    public void EveryHexForwardIsWorthMore(int side)
    {
        board.Board(side);
        var read = Read();
        float before = 0f;
        for (int x = -17; x <= 17; x++)
        {
            float worth = read.Worth(board.attacker, board.Hex(x * side));
            Assert.That(worth, Is.GreaterThan(before), $"x {x}");
            before = worth;
        }
    }

    [TestCase(1)]
    [TestCase(-1)]
    public void TheDefenceGainsByStandingNearTheBallAndTheAttackLosesByIt(int side)
    {
        board.Board(side);
        var read = Read();
        var defender = read.Find(board.defender);
        float now = read.Value(null, null);
        Assert.That(read.Value(defender, board.Hex(12 * side)), Is.LessThan(now));
        Assert.That(read.Value(defender, board.Hex(12 * side)), Is.LessThan(read.Value(defender, board.Hex(16 * side, 4))));
    }

    [Test]
    public void OneMoveIsJudgedAsIfTheBoardWereReadAgain()
    {
        for (int seed = 1; seed <= 4; seed++)
        {
            var random = new System.Random(seed);
            var pitch = board.FillWithRandomPlayers(random, seed % 2 == 0 ? 1 : -1);
            var read = Read();
            foreach (var piece in read.attackers.Concat(read.defenders).Where(piece => piece != read.holder && !piece.keeper).ToList())
            {
                var to = pitch.First(hex => hex.GetOccupyingToken() == null && hex != read.ballHex && TacticalBoard.Distance(hex, piece.hex) == 1);
                var from = piece.token.GetCurrentHex();
                float judged = read.Value(piece, to);
                board.Place(piece.token, to);
                float after = Read().Value(null, null);
                board.Place(piece.token, from);
                Assert.That(judged, Is.EqualTo(after).Within(.0005f), $"seed {seed} {piece.token.name}");
            }
        }
    }

    [Test]
    public void AChoiceWithoutEffectIsNotRepeatedAndPlayNeverStops()
    {
        board.Board(1);
        var manager = new QuickManager(null, 1);
        var listed = new List<RoomActionCandidate>
        {
            Key("P", RoomActionType.GroundPass), Key("C", RoomActionType.HighPass), Key("M", RoomActionType.StartMovement)
        };
        var chosen = new List<string>();
        for (int look = 0; look < 60; look++)
            if (manager.Choose(board.match, true, listed, 7) is { } action) chosen.Add(action.key);
        CollectionAssert.AreEquivalent(new[] { "P", "C", "M" }, chosen.Take(3), "all options are tried before one is repeated");
        Assert.That(chosen.Count, Is.GreaterThan(3), "a manager without a working option keeps trying");
    }

    [Test]
    public void AnActionWithoutTargetsIsNotOpenedAgainOnTheSameBoard()
    {
        board.Board(1);
        var manager = new QuickManager(null, 1);
        var menu = new List<RoomActionCandidate>
        {
            Key("P", RoomActionType.GroundPass), Key("C", RoomActionType.HighPass), Key("L", RoomActionType.LongBall), Key("M", RoomActionType.StartMovement)
        };
        var player = new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement,
            step = RoomDecisionStep.ChooseActor, actor = board.attacker, targetToken = board.attacker, isExecutableNow = true };
        RoomActionCandidate last = null;
        var opened = new List<string>();
        for (int turn = 1; turn <= 8 && last != player; turn++)
        {
            // The game lists every action but the one that is open, and players once movement is open.
            var listed = menu.Where(action => action != last).ToList();
            if (last?.key == "M") listed.Add(player);
            last = manager.Choose(board.match, true, listed, turn);
            if (last != player) opened.Add(last.key);
        }
        Assert.That(last, Is.SameAs(player), string.Join(" ", opened));
        CollectionAssert.AllItemsAreUnique(opened);
    }

    [Test]
    public void RollsComeFirstAndNothingIsChosenWithoutOptions()
    {
        board.Board(1);
        var manager = new QuickManager(null, 1);
        Assert.That(manager.Choose(board.match, true, new List<RoomActionCandidate>(), 1), Is.Null);
        var roll = Key("R", RoomActionType.Roll);
        roll.step = RoomDecisionStep.Roll;
        var listed = new List<RoomActionCandidate> { Key("P", RoomActionType.GroundPass), roll };
        Assert.That(manager.Choose(board.match, true, listed, 2), Is.SameAs(roll));
    }

    /// <summary>A defending player beside the player on the ball, both on the line through the middle.</summary>
    private void Beside(int side, int x, int tackling, int dribbling)
    {
        board.Board(side);
        board.match.refereeLeniency = 5;
        AllowShots();
        var ball = board.Hex(x * side);
        board.Place(board.attacker, ball);
        board.ball.PlaceAtCell(ball);
        board.attacker.dribbling = dribbling;
        board.attacker.shooting = 5;
        board.Place(board.defender, board.Hex((x + 1) * side));
        board.defender.tackling = tackling;
        board.defender.shooting = 5;
        board.movement.selectedDefender = board.defender;
    }

    /// <summary>The test board does not work out where a shot is possible.</summary>
    private void AllowShots()
    {
        foreach (var hex in board.grid.cells)
            if (hex != null) hex.CanShootFrom = !hex.isOutOfBounds && System.Math.Abs(hex.coordinates.x) >= 10 && System.Math.Abs(hex.coordinates.z) <= 7;
    }

    private bool Tackles(ManagerTactics tactics = null)
    {
        var tackle = Key("T", RoomActionType.Tackle);
        var stay = Key("N", RoomActionType.Tackle);
        stay.isForfeit = true;
        return new QuickManager(tactics, 1).Choose(board.match, false, new List<RoomActionCandidate> { tackle, stay }, 1) == tackle;
    }

    /// <summary>Winning the ball there is a chance to score, whoever tackles and whatever the referee did before.</summary>
    [Test]
    public void AForwardAlwaysTacklesADefenderWhoBuildsUp([Values(1, -1)] int side, [Values(1, 3, 6)] int tackling,
        [Values(2, 6)] int dribbling, [Values(true, false)] bool booked)
    {
        Beside(side, -13, tackling, dribbling);
        board.defender.jerseyNumber = 9;
        if (booked) board.defender.ReceiveYellowCard();
        Assert.That(Tackles(), Is.True);
    }

    /// <summary>The same weak tackler against the same good dribbler, near the box where the attack begins.</summary>
    [Test]
    public void OnlyForwardsTackleThereAgainstTheOdds([Values(1, -1)] int side, [Values(2, 5, 8, 7, 9, 10, 11)] int number)
    {
        Beside(side, -13, 1, 6);
        board.defender.jerseyNumber = number;
        Assert.That(Tackles(), Is.EqualTo(number is 7 or 9 or 10 or 11));
    }

    [TestCase(1)]
    [TestCase(-1)]
    public void AForwardRunsToADefenderWhoBuildsUpAndTackles(int side)
    {
        Beside(side, -13, 3, 4);
        board.defender.jerseyNumber = 11;
        board.Place(board.defender, board.Hex(-9 * side));
        board.movement.isActivated = true;
        board.movement.isMovementPhaseDef = true;
        var manager = new QuickManager(null, 1);
        RoomActionCandidate Offer(RoomDecisionStep step, HexCell hex) => new() { manager = nameof(MovementPhaseManager), targetHex = hex,
            actionType = RoomActionType.StartMovement, step = step, actor = board.defender, targetToken = hex == null ? board.defender : null, isExecutableNow = true };
        var chosen = manager.Choose(board.match, false, new List<RoomActionCandidate> { Offer(RoomDecisionStep.ChooseActor, null),
            Offer(RoomDecisionStep.ChooseActor, null) }, 1);
        Assert.That(chosen.actor, Is.SameAs(board.defender));
        board.movement.selectedToken = board.defender;
        var hexes = HexGridUtils.GetReachableHexes(board.match.hexGrid, board.defender.GetCurrentHex(), board.defender.pace).reachableHexes;
        chosen = manager.Choose(board.match, false, hexes.Select(hex => Offer(RoomDecisionStep.ChooseTarget, hex)).ToList(), 2);
        Assert.That(TacticalBoard.Distance(chosen.targetHex, board.Hex(-13 * side)), Is.EqualTo(1));
        board.Place(board.defender, chosen.targetHex);
        Assert.That(Tackles(), Is.True);
    }

    [TestCase(1)]
    [TestCase(-1)]
    public void ALikelyLoserOfTheDuelStandsInTheWayInFrontOfTheOwnGoal(int side)
    {
        Beside(side, 13, 1, 6);
        Assert.That(Tackles(), Is.False, "weak against strong");
        (board.defender.tackling, board.attacker.dribbling) = (6, 1);
        Assert.That(Tackles(), Is.True, "strong against weak");
    }

    [Test]
    public void OnlyAnImportantBookedPlayerAvoidsTackles([Values(1, -1)] int side, [Values(true, false)] bool important, [Values(true, false)] bool late)
    {
        Beside(side, 0, 4, 4);
        board.match.gameData.gameSettings.halfDuration = 45;
        board.match.gameData.gameSettings.numberOfHalfs = 1;
        GoalkeeperBoxEntryFixture.Set(board.match, "currentHalfRegulationSeconds", late ? 44f * 60f : 0f);
        for (int i = 0; i < 6; i++)
        {
            var mate = board.Token($"Mate {i}", false, false, 30 + i);
            (mate.pace, mate.dribbling, mate.shooting, mate.heading, mate.highPass) = (4, 3 + i % 2, 3, 3, 3);
            board.Place(mate, board.Hex((10 + i) * side, 8));
        }
        if (important) (board.defender.pace, board.defender.dribbling, board.defender.heading, board.defender.highPass) = (6, 6, 6, 6);
        Assert.That(Tackles(), Is.True, "without a booking");
        board.defender.ReceiveYellowCard();
        Assert.That(Tackles(), Is.EqualTo(!important || late), "with a booking");
    }

    [TestCase(1)]
    [TestCase(-1)]
    public void TheBetterTacklerIsSent(int side)
    {
        Beside(side, 0, 2, 3);
        var other = board.Token("Other", false, false, 30);
        other.tackling = 6;
        other.isAttacker = false;
        board.Place(other, board.Hex(side, -1).GetNeighbors(board.match.hexGrid).Append(board.Hex(side, -1))
            .First(hex => hex != null && hex.GetOccupyingToken() == null && TacticalBoard.Distance(hex, board.Hex(0)) == 1));
        board.movement.isActivated = true;
        board.movement.isMovementPhaseDef = true;
        var listed = new[] { board.defender, other }.Select(token => new RoomActionCandidate { manager = nameof(MovementPhaseManager),
            actionType = RoomActionType.StartMovement, step = RoomDecisionStep.ChooseActor, actor = token, targetToken = token, isExecutableNow = true }).ToList();
        Assert.That(new QuickManager(null, 1).Choose(board.match, false, listed, 1).actor, Is.SameAs(other));
    }

    [TestCase(1, true)]
    [TestCase(-1, true)]
    [TestCase(1, false)]
    [TestCase(-1, false)]
    public void TheGoalkeeperDivesOnlyWhenItIsWorthAPossiblePenalty(int side, bool danger)
    {
        board.Board(side);
        board.Place(board.awayGK, board.Hex(16 * side));
        var there = board.Hex(16 * side, -2);
        there.CanShootFrom = danger; // The test board does not work out where a shot is possible.
        board.Place(board.attacker, there);
        board.ball.PlaceAtCell(there);
        board.match.refereeLeniency = 4;
        (board.attacker.shooting, board.attacker.dribbling, board.awayGK.saving) = danger ? (6, 2, 5) : (1, 6, 1);
        var dive = Key("D", RoomActionType.GoalkeeperSave);
        dive.executionCommand = "goalkeeper_wall_dive";
        var hold = Key("N", RoomActionType.Decline);
        var chosen = new QuickManager(null, 1).Choose(board.match, false, new List<RoomActionCandidate> { dive, hold }, 1);
        Assert.That(chosen, Is.SameAs(danger ? dive : hold));
        var brave = new ManagerTactics();
        brave[Tactic.DiveWill] = ManagerTactics.Highest;
        brave[Tactic.CardFear] = ManagerTactics.Lowest;
        var timid = new ManagerTactics();
        timid[Tactic.DiveWill] = ManagerTactics.Lowest;
        Assert.That(new QuickManager(timid, 1).Choose(board.match, false, new List<RoomActionCandidate> { dive, hold }, 1), Is.SameAs(hold));
        if (danger) Assert.That(new QuickManager(brave, 1).Choose(board.match, false, new List<RoomActionCandidate> { dive, hold }, 1), Is.SameAs(dive));
    }

    [TestCase(1)]
    [TestCase(-1)]
    public void TheGoalkeeperUsesTheFreeMoveOnlyWhenItImprovesThePosition(int side)
    {
        board.Board(side);
        var ball = board.Hex(13 * side, 6);
        board.Place(board.attacker, ball);
        board.ball.PlaceAtCell(ball);
        List<RoomActionCandidate> Offer(HexCell from)
        {
            board.Place(board.awayGK, from);
            var listed = from.GetNeighbors(board.match.hexGrid).Where(hex => hex != null && !hex.isOutOfBounds)
                .Select(hex => new RoomActionCandidate { manager = nameof(GoalKeeperManager), actionType = RoomActionType.GoalkeeperSave,
                    step = RoomDecisionStep.ChooseTarget, actor = board.awayGK, targetHex = hex, isExecutableNow = true }).ToList();
            var stay = Key("X", RoomActionType.Decline);
            stay.manager = nameof(GoalKeeperManager);
            stay.actor = board.awayGK;
            stay.isForfeit = true;
            stay.step = RoomDecisionStep.InterruptionChoice;
            listed.Add(stay);
            return listed;
        }
        var place = board.Hex(17 * side, -5); // Far from the line between the ball and the goal.
        for (int moves = 0; ; moves++)
        {
            Assert.That(moves, Is.LessThan(12), "The goalkeeper never settles");
            var chosen = new QuickManager(null, 1).Choose(board.match, false, Offer(place), moves + 1);
            if (chosen.key == "X") { Assert.That(moves, Is.GreaterThan(1)); break; }
            Assert.That(TacticalBoard.Distance(chosen.targetHex, ball), Is.LessThanOrEqualTo(TacticalBoard.Distance(place, ball)));
            place = chosen.targetHex;
        }
        Assert.That(place.coordinates.z, Is.InRange(-1, 3), "between the ball and the goal");
    }

    [Test]
    public void AnEnclosedPlayerIsTackledByADefenderAlreadyThereAndTriesANutmeg([Values(true, false)] bool attacking)
    {
        board.Board(1);
        board.Place(board.attacker, board.Hex(0));
        board.ball.PlaceAtCell(board.Hex(0));
        board.match.attackHasPossession = true;
        board.match.refereeLeniency = 7;
        board.attacker.pace = 5;
        int number = 30;
        var ring = board.Hex(0).GetNeighbors(board.match.hexGrid).Where(hex => hex != null).ToList();
        foreach (var hex in ring)
        {
            var defender = hex == ring[0] ? board.defender : board.Token($"Ring {number}", !board.attacker.isHomeTeam, false, number++);
            defender.isAttacker = false;
            board.Place(defender, hex);
        }
        board.movement.isActivated = true;
        board.movement.isMovementPhaseAttack = attacking;
        board.movement.isMovementPhaseDef = !attacking;
        var stop = Key("X", RoomActionType.Decline);
        stop.isForfeit = true;
        stop.step = RoomDecisionStep.InterruptionChoice;
        var listed = board.match.playerTokenManager.allTokens.Where(token => token.isAttacker == attacking && !token.IsGoalKeeper)
            .Select(token => new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement,
                step = RoomDecisionStep.ChooseActor, actor = token, targetToken = token, isExecutableNow = true }).Append(stop).ToList();
        var chosen = new QuickManager(null, 1).Choose(board.match, board.attacker.isHomeTeam == attacking, listed, 1);
        if (attacking) Assert.That(chosen.actor, Is.SameAs(board.attacker));
        else Assert.That(ring.Any(hex => hex.GetOccupyingToken() == chosen.actor), Is.True);

        var yes = attacking ? Key("N", RoomActionType.Nutmeg) : Key("T", RoomActionType.Tackle);
        var no = attacking ? stop : Key("N", RoomActionType.Decline);
        board.movement.selectedToken = chosen.actor;
        Assert.That(new QuickManager(null, 1).Choose(board.match, board.attacker.isHomeTeam == attacking,
            new List<RoomActionCandidate> { yes, no }, 2), Is.SameAs(yes));
    }

    /// <summary>
    /// Walled in at the touchline no kick is possible. Team-mates always find a slightly better place, and once four of
    /// them have moved the player on the ball cannot, so that player goes first when the first phase did not help.
    /// </summary>
    [Test]
    public void APlayerWalledInAtTheTouchlineDoesNotWaitForever([Values(12, -12)] int z)
    {
        board.Board(1);
        var ball = board.Hex(0, z);
        board.Place(board.attacker, ball);
        board.ball.PlaceAtCell(ball);
        board.attacker.pace = 5;
        board.match.attackHasPossession = true;
        int number = 30;
        foreach (var hex in ball.GetNeighbors(board.match.hexGrid).Where(hex => hex != null && !hex.isOutOfBounds))
        {
            var defender = number == 30 ? board.defender : board.Token($"Wall {number}", !board.attacker.isHomeTeam, false, number);
            number++;
            defender.isAttacker = false;
            board.Place(defender, hex);
        }
        for (int i = 0; i < 6; i++) board.Place(board.Token($"Mate {i}", board.attacker.isHomeTeam, false, 12 + i), board.Hex(-14, i - 3));
        bool home = board.attacker.isHomeTeam;
        var tactics = new ManagerTactics(); // Everyone wants to be somewhere else, as in the matches where this happened.
        tactics[Tactic.Support] = tactics[Tactic.Openness] = tactics[Tactic.ShotThreat] = tactics[Tactic.Progress] = ManagerTactics.Highest;
        var manager = new QuickManager(tactics, 1);
        board.movement.isMovementPhaseAttack = true;
        var selectable = board.movement.GetSelectableMovementTokensForDecisionPreview();
        Assert.That(selectable, Does.Contain(board.attacker), "The nutmeg is something to do without a free hex");
        var actors = selectable.Where(token => !token.IsGoalKeeper).Select(token => new RoomActionCandidate { manager = nameof(MovementPhaseManager),
            actionType = RoomActionType.StartMovement, step = RoomDecisionStep.ChooseActor, actor = token, targetToken = token, isExecutableNow = true }).ToList();
        var first = new List<PlayerToken>();
        for (int phase = 0; phase < 2; phase++)
        {
            board.movement.isActivated = false;
            board.match.totalCompletedActions++;
            Assert.That(manager.Choose(board.match, home, new List<RoomActionCandidate> { Key("M", RoomActionType.StartMovement) }, phase * 2 + 1).key, Is.EqualTo("M"));
            board.movement.isActivated = true;
            first.Add(manager.Choose(board.match, home, actors, phase * 2 + 2).actor);
        }
        Assert.That(first[0], Is.Not.SameAs(board.attacker), "Team-mates come to help first");
        Assert.That(first[1], Is.SameAs(board.attacker));
    }

    [Test]
    public void TheBallIsPlayedAfterManyMovementPhasesInARow()
    {
        board.Board(1);
        var manager = new QuickManager(null, 1);
        var listed = new List<RoomActionCandidate> { Key("M", RoomActionType.StartMovement), Key("P", RoomActionType.GroundPass) };
        var chosen = "";
        for (int turn = 1; turn <= 40; turn++)
        {
            board.Place(board.defender, board.Hex(-10, turn % 2)); // Another board every time, so nothing counts as opened.
            chosen += manager.Choose(board.match, true, listed, turn).key;
        }
        Assert.That(chosen, Does.StartWith("M"));
        // Opening the pass did not play it, so the team keeps trying instead of starting to count again.
        Assert.That(chosen, Does.EndWith("PPPPPPPPPP"), chosen);
    }

    [TestCase(1)]
    [TestCase(-1)]
    public void ALongBallIsOnlyOpenedWhenThereIsSomewhereToPlayIt(int side)
    {
        board.Board(side);
        board.Place(board.attacker, board.Hex(0));
        board.ball.PlaceAtCell(board.Hex(0));
        board.match.attackHasPossession = true;
        var listed = new List<RoomActionCandidate> { Key("M", RoomActionType.StartMovement), Key("L", RoomActionType.LongBall) };
        var eager = new ManagerTactics();
        eager[Tactic.MoveUrge] = ManagerTactics.Lowest;
        eager[Tactic.LongBallUrge] = ManagerTactics.Highest;
        eager[Tactic.LossFear] = ManagerTactics.Lowest;
        eager[Tactic.Progress] = ManagerTactics.Highest;
        var runner = board.Token("Runner", board.attacker.isHomeTeam, false, 7);
        runner.pace = 9;
        board.Place(runner, board.Hex(-side, 3));
        board.Place(board.defender, board.Hex(-10 * side));
        bool home = board.attacker.isHomeTeam;
        Assert.That(new QuickManager(eager, 1).Choose(board.match, home, listed, 1).key, Is.EqualTo("L"));
        // Team-mates all over the attacking half leave no hex six away from everyone.
        for (int x = 1; x <= 16; x += 5)
            for (int z = -10; z <= 10; z += 5)
                board.Place(board.Token($"Mate {x} {z}", home, false, 20 + x * 10 + z), board.Hex(x * side, z));
        Assert.That(new QuickManager(eager, 1).Choose(board.match, home, listed, 1).key, Is.EqualTo("M"));
    }

    /// <summary>The taker of a throw-in may not touch the ball next, so somebody else has to fetch it.</summary>
    /// <summary>However happy a manager is with the positions, a ball nobody has is worth a run.</summary>
    [Test]
    public void SomebodyRunsToALooseBallHoweverFarAway([Values(1, -1)] int side, [Values(true, false)] bool attacking, [Values(true, false)] bool eager)
    {
        var mate = LooseBall(side, attacking);
        var tactics = new ManagerTactics();
        for (int i = 0; i < ManagerTactics.Count; i++) tactics[(Tactic)i] = ManagerTactics.Highest;
        tactics[Tactic.LooseBall] = eager ? ManagerTactics.Highest : ManagerTactics.Lowest;
        int before = TacticalBoard.Distance(mate.GetCurrentHex(), board.ball.GetCurrentHex());
        MovementPhase(new QuickManager(tactics, 1), mate);
        Assert.That(TacticalBoard.Distance(mate.GetCurrentHex(), board.ball.GetCurrentHex()), Is.LessThan(before));
    }

    [TestCase(1)]
    [TestCase(-1)]
    public void ATeamMateFetchesTheBallThatTheThrowInTakerMayNotTouch(int side)
    {
        var mate = LooseBall(side, true);
        int before = TacticalBoard.Distance(mate.GetCurrentHex(), board.ball.GetCurrentHex());
        board.match.MarkSetPieceTakerForNextTouchExclusion(board.attacker);
        MovementPhase(new QuickManager(null, 1), board.attacker, mate);
        Assert.That(TacticalBoard.Distance(mate.GetCurrentHex(), board.ball.GetCurrentHex()), Is.LessThan(before));
    }

    /// <summary>A ball in the corner that the attack started from, and one more player further away.</summary>
    private PlayerToken LooseBall(int side, bool attacking)
    {
        board.Board(side);
        board.ball.PlaceAtCell(board.Hex(-16 * side, 8));
        board.Place(board.attacker, board.Hex(-13 * side, 10));
        board.attacker.pace = 5;
        var mate = board.Token("Mate", board.attacker.isHomeTeam == attacking, false, 6);
        mate.pace = 5;
        board.Place(mate, board.Hex(-4 * side, 2));
        board.Place(board.defender, board.Hex(12 * side));
        board.movement.isActivated = true;
        board.movement.isMovementPhaseAttack = attacking;
        board.movement.isMovementPhaseDef = !attacking;
        return mate;
    }

    /// <summary>One team's part of a movement phase, as the game offers it: a hex with the ball only for who may touch it.</summary>
    private void MovementPhase(QuickManager manager, params PlayerToken[] players)
    {
        var waiting = players.ToList();
        var ball = board.ball.GetCurrentHex();
        bool home = players[0].isHomeTeam;
        int situation = 0;
        RoomActionCandidate Offer(PlayerToken player, HexCell hex) => new() { manager = nameof(MovementPhaseManager), targetHex = hex,
            actionType = RoomActionType.StartMovement, step = hex == null ? RoomDecisionStep.ChooseActor : RoomDecisionStep.ChooseTarget,
            actor = player, targetToken = hex == null ? player : null, isExecutableNow = true };
        RoomActionCandidate End()
        {
            var end = Key("X", RoomActionType.Decline);
            end.step = RoomDecisionStep.InterruptionChoice;
            end.isForfeit = true;
            return end;
        }
        while (waiting.Count > 0)
        {
            var chosen = manager.Choose(board.match, home, waiting.Select(p => Offer(p, null)).Append(End()).ToList(), ++situation);
            if (chosen.isForfeit) break;
            var player = chosen.actor;
            board.movement.selectedToken = player;
            var hexes = HexGridUtils.GetReachableHexes(board.match.hexGrid, player.GetCurrentHex(), player.pace).reachableHexes
                .Where(hex => hex != ball || board.match.CanTokenCollectHangingPass(player));
            chosen = manager.Choose(board.match, home, hexes.Select(hex => Offer(player, hex)).Append(End()).ToList(), ++situation);
            if (chosen.isForfeit) break;
            board.Place(player, chosen.targetHex);
            waiting.Remove(player);
        }
    }

    /// <summary>
    /// The ball is on one wing and both teams stand in their kick-off formation. Without a feeling for the team, the same
    /// good hexes draw everybody: full-backs and centre-backs ended up shoulder to shoulder.
    /// </summary>
    [Test]
    public void ATeamKeepsItsShapeWhileItMoves([Values(1, -1)] int side, [Values(true, false)] bool attacking)
    {
        board.Board(side);
        bool attackHome = board.attacker.isHomeTeam;
        // Depth in the own direction and side, for the shirts 2 to 11.
        var formation = new[] { (-10, -8), (-10, 8), (-10, 4), (-10, -4), (-4, -4), (-4, -8), (-4, 4), (-2, 3), (-2, -3), (-4, 8) };
        var teams = new Dictionary<bool, List<PlayerToken>> { [true] = new(), [false] = new() };
        foreach (bool attacks in new[] { true, false })
            for (int i = 0; i < formation.Length; i++)
            {
                int shirt = i + 2, forward = attacks ? side : -side;
                var token = i == 0 ? attacks ? board.attacker : board.defender : board.Token((attacks ? "A" : "D") + shirt, attacks == attackHome, false, shirt);
                token.jerseyNumber = shirt;
                token.pace = 5;
                board.Place(token, board.Hex(formation[i].Item1 * forward, formation[i].Item2 * forward));
                teams[attacks].Add(token);
            }
        var carrier = teams[true][9];
        board.ball.PlaceAtCell(carrier.GetCurrentHex());
        board.match.attackHasPossession = true;
        var moving = teams[attacking];
        for (int phase = 0; phase < 3; phase++) MovementPhase(new QuickManager(null, 1), moving.Where(p => p != carrier).ToArray());

        var ball = board.ball.GetCurrentHex();
        var crowded = (from one in moving from other in moving
            where one.jerseyNumber < other.jerseyNumber && TacticalBoard.Distance(one.GetCurrentHex(), other.GetCurrentHex()) < 2
                && (attacking || TacticalBoard.Distance(one.GetCurrentHex(), ball) > 2) select $"{one.jerseyNumber} and {other.jerseyNumber}").ToList();
        Assert.That(crowded, Is.Empty);
        var width = moving.Select(p => p.GetCurrentHex().coordinates.z).ToList();
        Assert.That(width.Max() - width.Min(), Is.GreaterThanOrEqualTo(attacking ? 14 : 9));
        var read = Read();
        int behind = moving.Count(p => (p.GetCurrentHex().coordinates.x - ball.coordinates.x) * (attacking ? side : -side) < 0);
        Assert.That(behind, Is.GreaterThanOrEqualTo(4), "the back four stay behind the ball");
    }

    [TestCase(1)]
    [TestCase(-1)]
    public void ASubstituteTakesTheFreePlaceInTheFormation(int side)
    {
        board.Board(side);
        board.attacker.jerseyNumber = 14;
        var others = new[] { 3, 4, 5, 6, 7, 8, 9, 10, 11 };
        for (int i = 0; i < others.Length; i++)
        {
            var mate = board.Token("Mate" + others[i], board.attacker.isHomeTeam, false, others[i]);
            mate.jerseyNumber = others[i];
            board.Place(mate, board.Hex(-(2 + i) * side, 5));
        }
        var read = Read();
        var place = read.SlotOf(read.Find(board.attacker)).Value;
        var rightBack = read.SlotOf(read.attackers.First(p => p.token.jerseyNumber == 3)).Value;
        Assert.That(place.x, Is.EqualTo(rightBack.x).Within(.01f), "2 and 3 play on the same line");
        Assert.That(place.y * rightBack.y, Is.LessThan(0f), "on opposite sides");
    }

    [TestCase(1)]
    [TestCase(-1)]
    public void ABallThatNobodyReachesIsPlayedTowardsATeamMate(int side)
    {
        board.Board(side);
        var thrower = board.Hex(-13 * side, 10);
        board.Place(board.attacker, thrower);
        board.ball.PlaceAtCell(thrower);
        board.match.attackHasPossession = true;
        board.match.MarkSetPieceTakerForNextTouchExclusion(board.attacker);
        var mate = board.Token("Mate", board.attacker.isHomeTeam, false, 6);
        mate.pace = 3;
        board.Place(mate, board.Hex(2 * side, 2));
        board.Place(board.defender, board.Hex(12 * side));
        var hexes = HexGridUtils.GetReachableHexes(board.match.hexGrid, thrower, 5).reachableHexes.Where(hex => hex != thrower)
            .OrderBy(hex => hex.coordinates.x * side).ToList(); // The first ones are next to the own goal line.
        int Away(HexCell hex) => TacticalBoard.Distance(hex, mate.GetCurrentHex());
        Assert.That(hexes.Min(Away), Is.GreaterThan(mate.pace));
        var chosen = new QuickManager(null, 1).Choose(board.match, board.attacker.isHomeTeam, hexes.Select(hex => new RoomActionCandidate
        {
            manager = nameof(GroundBallManager), actionType = RoomActionType.GroundPass, step = RoomDecisionStep.ChooseTarget, targetHex = hex, isExecutableNow = true
        }).ToList(), 1);
        Assert.That(Away(chosen.targetHex), Is.EqualTo(hexes.Min(Away)));
    }

    /// <summary>
    /// A free kick is set up in turns. Moving one player again and again lets the opponents answer with one marker, so every
    /// move brings another player.
    /// </summary>
    [Test]
    public void EachSetPieceMoveBringsAnotherPlayer([Values(1, -1)] int side, [Values(true, false)] bool attacking)
    {
        var team = SetPiece(side, attacking);
        var kick = board.match.freeKickManager;
        kick.isActivated = true;
        var manager = new QuickManager(null, 1);
        var moved = new List<PlayerToken>();
        int situation = 0;
        var states = attacking
            ? new[] { MatchManager.GameState.FreeKickAtt1, MatchManager.GameState.FreeKickAtt2, MatchManager.GameState.FreeKickAtt3 }
            : new[] { MatchManager.GameState.FreeKickDef1, MatchManager.GameState.FreeKickDef2, MatchManager.GameState.FreeKickDef3 };
        int furthest = 0;
        foreach (var state in states)
            for (int move = 0; move < 2; move++)
            {
                board.match.currentState = state;
                var chosen = manager.Choose(board.match, team[0].isHomeTeam, team.Select(p => SetUp(p, null)).Append(Skip()).ToList(), ++situation);
                if (chosen.isForfeit) break;
                var player = chosen.actor;
                var free = board.grid.cells.Cast<HexCell>().Where(hex => hex != null && !hex.isOutOfBounds && hex.GetOccupyingToken() == null
                    && (attacking || TacticalBoard.Distance(hex, board.ball.GetCurrentHex()) > 2));
                chosen = manager.Choose(board.match, team[0].isHomeTeam, free.Select(hex => SetUp(player, hex)).Append(Skip()).ToList(), ++situation);
                Assert.That(chosen.isForfeit, Is.False, "a chosen player also gets a place");
                furthest = System.Math.Max(furthest, TacticalBoard.Distance(player.GetCurrentHex(), chosen.targetHex));
                board.Place(player, chosen.targetHex);
                moved.Add(player);
            }
        Assert.That(moved.Count, Is.GreaterThanOrEqualTo(3));
        CollectionAssert.AllItemsAreUnique(moved.Select(p => p.name));
        if (attacking) Assert.That(furthest, Is.GreaterThan(6), "a set-up move may cross the pitch");

        // The next set piece starts with everybody again.
        board.match.currentState = MatchManager.GameState.StandardPass;
        kick.isActivated = false;
        manager.Choose(board.match, team[0].isHomeTeam, new List<RoomActionCandidate> { Key("P", RoomActionType.GroundPass) }, ++situation);
        kick.isActivated = true;
        board.match.currentState = states[0];
        var again = manager.Choose(board.match, team[0].isHomeTeam, new List<RoomActionCandidate> { SetUp(moved[0], null), Skip() }, ++situation);
        Assert.That(again, Is.Not.Null);
    }

    private static RoomActionCandidate SetUp(PlayerToken player, HexCell hex) => new() { manager = nameof(FreeKickManager), targetHex = hex,
        actionType = RoomActionType.FreeKick, step = hex == null ? RoomDecisionStep.ChooseActor : RoomDecisionStep.ChooseTarget,
        actor = player, targetToken = hex == null ? player : null, isExecutableNow = true };

    private static RoomActionCandidate Skip()
    {
        var skip = Key("X", RoomActionType.FreeKick);
        skip.step = RoomDecisionStep.Confirm;
        skip.isForfeit = true;
        return skip;
    }

    /// <summary>Both teams in their formation, and a free kick for the attack in the opposing half.</summary>
    private List<PlayerToken> SetPiece(int side, bool attacking)
    {
        var teams = Formation(side);
        var ball = board.Hex(7 * side, 2);
        board.Place(teams[true][7], ball);
        board.ball.PlaceAtCell(ball);
        board.match.attackHasPossession = true;
        return teams[attacking].Where(p => p != teams[true][7]).ToList();
    }

    private Dictionary<bool, List<PlayerToken>> Formation(int side)
    {
        board.Board(side);
        bool attackHome = board.attacker.isHomeTeam;
        var formation = new[] { (-10, -8), (-10, 8), (-10, 4), (-10, -4), (-4, -4), (-4, -8), (-4, 4), (-2, 3), (-2, -3), (-4, 8) };
        var teams = new Dictionary<bool, List<PlayerToken>> { [true] = new(), [false] = new() };
        foreach (bool attacks in new[] { true, false })
            for (int i = 0; i < formation.Length; i++)
            {
                int shirt = i + 2, forward = attacks ? side : -side;
                var token = i == 0 ? attacks ? board.attacker : board.defender : board.Token((attacks ? "A" : "D") + shirt, attacks == attackHome, false, shirt);
                token.jerseyNumber = shirt;
                token.pace = 5; token.dribbling = 4; token.tackling = 4; token.shooting = 4;
                board.Place(token, board.Hex(formation[i].Item1 * forward, formation[i].Item2 * forward));
                teams[attacks].Add(token);
            }
        return teams;
    }

    /// <summary>
    /// After a kick-off the ball goes to somebody no opponent can run up to and tackle, so that the team completes its
    /// Movement Phase. The best dribbler waits in the middle, in reach.
    /// </summary>
    [TestCase(1)]
    [TestCase(-1)]
    public void TheKickOffGoesToAPlayerOutOfReach(int side)
    {
        var teams = Formation(side);
        var taker = teams[true][7];
        board.Place(taker, board.Hex(0));
        board.ball.PlaceAtCell(board.Hex(0));
        board.match.attackHasPossession = true;
        var dribbler = teams[true][8];
        dribbler.dribbling = 6;
        var ground = board.match.groundBallManager;
        ground.isKickoffPass = true;
        var passes = teams[true].Where(p => p != taker).Select(p => new RoomActionCandidate { manager = nameof(GroundBallManager), actionType = RoomActionType.GroundPass,
            step = RoomDecisionStep.ChooseTarget, targetHex = p.GetCurrentHex(), targetToken = p, isExecutableNow = true }).ToList();
        PlayerToken Receiver() => new QuickManager(null, 1).Choose(board.match, taker.isHomeTeam, passes, 1).targetToken;
        var receiver = Receiver();
        ground.isKickoffPass = false;
        int nearest = teams[false].Min(d => TacticalBoard.Distance(d.GetCurrentHex(), receiver.GetCurrentHex()) - 1 - d.pace);
        Assert.That(nearest, Is.GreaterThan(0), $"{receiver.name} can be tackled");
        Assert.That(teams[false].Min(d => TacticalBoard.Distance(d.GetCurrentHex(), dribbler.GetCurrentHex()) - 1 - d.pace), Is.LessThanOrEqualTo(0));
    }

    /// <summary>In the box the snapshot costs one point of shooting. That is cheaper than a likely tackle.</summary>
    [Test]
    public void ADribblerInTheBoxShootsBeforeTheTackleComes([Values(1, -1)] int side, [Values(true, false)] bool defendersClose)
    {
        board.Board(side);
        GoalkeeperBoxEntryFixture.Invoke(board.grid, "LoadPrecomputedShootingPaths");
        var spot = board.Hex(13 * side, 0);
        board.Place(board.attacker, spot);
        board.ball.PlaceAtCell(spot);
        board.match.attackHasPossession = true;
        board.match.SetLastToken(board.attacker);
        board.attacker.shooting = 4; board.attacker.dribbling = 3; board.attacker.pace = 5;
        board.defender.pace = 5; board.defender.tackling = 6;
        board.Place(board.defender, defendersClose ? board.Hex(11 * side, 4) : board.Hex(-12 * side, 5));
        board.movement.isActivated = board.movement.isMovementPhaseAttack = true;
        board.movement.isDribblerRunning = false;
        board.movement.remainingDribblerPace = 0;
        var shoot = Key("S", RoomActionType.Shot);
        shoot.step = RoomDecisionStep.InterruptionChoice;
        var carryOn = Key("X", RoomActionType.ContinueWithoutShot);
        carryOn.step = RoomDecisionStep.InterruptionChoice;
        carryOn.isForfeit = true;
        var chosen = new QuickManager(null, 1).Choose(board.match, board.attacker.isHomeTeam, new List<RoomActionCandidate> { shoot, carryOn }, 1);
        Assert.That(chosen, Is.SameAs(defendersClose ? shoot : carryOn));
    }

    /// <summary>[X] ends the run, so a dribbler who does not shoot yet takes another step when that leads to a better place.</summary>
    [Test]
    public void ADribblerWhoDoesNotShootYetGoesOn([Values(1, -1)] int side, [Values(true, false)] bool inTheMiddle)
    {
        board.Board(side);
        GoalkeeperBoxEntryFixture.Invoke(board.grid, "LoadPrecomputedShootingPaths");
        var spot = board.Hex(13 * side);
        if (!inTheMiddle)
        {
            // From this place the angle costs a point, and one step further it does not.
            spot = board.Hex(16 * side, 6);
            foreach (var hex in board.grid.cells) if (hex != null) hex.isDifficultShotPosition = hex == spot;
        }
        board.Place(board.attacker, spot);
        board.ball.PlaceAtCell(spot);
        board.match.attackHasPossession = true;
        board.match.SetLastToken(board.attacker);
        board.attacker.shooting = 5; board.attacker.dribbling = 5; board.attacker.pace = 5;
        board.defender.pace = 5; board.defender.tackling = 6;
        board.Place(board.defender, inTheMiddle ? board.Hex(11 * side, 4) : board.Hex(-12 * side, 5));
        if (!inTheMiddle) board.attacker.shooting = 2;
        board.awayGK.saving = 3;
        board.Place(board.awayGK, board.Hex(18 * side, 2));
        board.movement.isActivated = board.movement.isMovementPhaseAttack = true;
        board.movement.isDribblerRunning = board.movement.isWaitingForSnapshotDecision = true;
        board.movement.selectedToken = board.attacker;
        board.movement.remainingDribblerPace = 4;
        var shoot = Key("S", RoomActionType.Shot);
        var end = Key("X", RoomActionType.ContinueWithoutShot);
        shoot.step = end.step = RoomDecisionStep.InterruptionChoice;
        end.isForfeit = true;
        var listed = spot.GetNeighbors(board.grid).Where(hex => hex != null && !hex.isOutOfBounds && hex.GetOccupyingToken() == null)
            .Select(hex => new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement,
                step = RoomDecisionStep.ChooseTarget, actor = board.attacker, targetHex = hex, isExecutableNow = true })
            .Append(shoot).Append(end).ToList();
        var manager = new QuickManager(null, 1);
        var chosen = manager.Choose(board.match, board.attacker.isHomeTeam, listed, 1);
        // A tackle is likely, so the run may only go on towards a snapshot that is worth more by the game's own numbers.
        if (inTheMiddle && chosen != shoot)
        {
            Assert.That(chosen.targetHex, Is.Not.Null, $"[{chosen.key}] {manager.Reason}");
            Assert.That(SafeRun(chosen.targetHex, 3).Where(hex => hex.isInPenaltyBox != 0).Max(hex => AfterTheBestAnswer(hex)), Is.GreaterThan(AfterTheBestAnswer(spot)), manager.Reason);
        }
        else if (inTheMiddle) Assert.That(chosen, Is.SameAs(shoot));
        else Assert.That(chosen.targetHex, Is.Not.Null, $"[{chosen.key}] {manager.Reason}");
    }

    /// <summary>A dribbler who can get into the box in this run goes there, for the snapshot.</summary>
    [Test]
    public void ADribblerRunsIntoTheBoxForTheSnapshot([Values(1, -1)] int side, [Values(4, 9)] int tackling)
    {
        board.Board(side);
        foreach (var hex in board.grid.cells)
            if (hex != null) hex.CanShootFrom = !hex.isOutOfBounds && System.Math.Abs(hex.coordinates.x) >= 10 && System.Math.Abs(hex.coordinates.z) <= 7;
        var spot = board.Hex(9 * side, 1);
        board.Place(board.attacker, spot);
        board.ball.PlaceAtCell(spot);
        board.match.attackHasPossession = true;
        board.attacker.shooting = 5; board.attacker.dribbling = 5; board.attacker.pace = 5;
        board.defender.pace = 5; board.defender.tackling = tackling;
        // The strong tackler waits in the box, so every place in it can be tackled in the next phase.
        board.Place(board.defender, tackling > 5 ? board.Hex(15 * side, 4) : board.Hex(8 * side, 6));
        board.movement.isActivated = board.movement.isMovementPhaseAttack = true;
        board.movement.isDribblerRunning = true;
        board.movement.selectedToken = board.attacker;
        var manager = new QuickManager(null, 1);
        for (int pace = 5; pace > 0 && board.ball.GetCurrentHex().isInPenaltyBox == 0; pace--)
        {
            board.movement.remainingDribblerPace = pace;
            var stop = Key("X", RoomActionType.Decline);
            stop.step = RoomDecisionStep.InterruptionChoice;
            stop.isForfeit = true;
            var steps = board.ball.GetCurrentHex().GetNeighbors(board.grid).Where(hex => hex != null && !hex.isOutOfBounds && hex.GetOccupyingToken() == null)
                .Select(hex => new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement,
                    step = RoomDecisionStep.ChooseTarget, actor = board.attacker, targetHex = hex, isExecutableNow = true });
            var chosen = manager.Choose(board.match, board.attacker.isHomeTeam, steps.Append(stop).ToList(), pace);
            Assert.That(chosen.isForfeit, Is.False, $"stopped with {pace} left");
            board.Place(board.attacker, chosen.targetHex);
            board.ball.PlaceAtCell(chosen.targetHex);
        }
        Assert.That(board.ball.GetCurrentHex().isInPenaltyBox, Is.Not.Zero);
    }

    // ---- The best angle, and the defence's answer ----

    /// <summary>A dribbler in the box, a goalkeeper and one defender, with the real shot lines.</summary>
    private void InTheBox(int side, HexCell spot, HexCell keeper, HexCell defender)
    {
        board.Board(side);
        GoalkeeperBoxEntryFixture.Invoke(board.grid, "LoadPrecomputedShootingPaths");
        // Everybody leaves the box first: a player who leaves a hex later would free it for the one who just came.
        board.Place(board.attacker, board.Hex(0));
        board.Place(board.awayGK, board.Hex(0, -8));
        board.Place(board.awayGK, keeper);
        board.Place(board.defender, defender);
        board.Place(board.attacker, spot);
        board.ball.PlaceAtCell(spot);
        board.match.attackHasPossession = true;
        board.match.SetLastToken(board.attacker);
        board.attacker.shooting = 5; board.attacker.dribbling = 5; board.attacker.pace = 5;
        board.defender.pace = 5; board.defender.tackling = 4; board.awayGK.saving = 4;
    }

    /// <summary>The game's own chance to score, once the defence has made the move that hurts the shooter most.</summary>
    private float AfterTheBestAnswer(HexCell from, bool answers = true)
    {
        var places = board.match.playerTokenManager.allTokens.Where(t => t != null && t.isPlaying && t.GetCurrentHex() != null)
            .ToDictionary(t => t, t => t == board.attacker ? from : t.GetCurrentHex());
        float Chance(PlayerToken moved) => board.match.shotManager.TryCalculateBestFutureExpectedGoalsPreview(board.attacker, from, "snapshot", places,
            out float chance, out _, out _, out _, moved) ? chance : 0f;
        float least = Chance(null);
        if (!answers) return least;
        foreach (var mover in places.Keys.Where(t => t.isHomeTeam != board.attacker.isHomeTeam).ToList())
        {
            var at = places[mover];
            foreach (var to in board.match.shotManager.GetValidSnapshotBlockerDestinationsForDecisionPreview(mover).Where(hex => hex != from))
            {
                places[mover] = to;
                least = System.Math.Min(least, Chance(mover));
            }
            places[mover] = at;
        }
        return least;
    }

    [Test]
    public void ASnapshotIsWorthWhatTheGameGivesAfterTheBestAnswer([Values(1, -1)] int side, [Values(1, 2, 3, 4)] int seed)
    {
        var random = new System.Random(seed);
        HexCell Free(int fromX, int toX) => board.Hex(random.Next(fromX, toX + 1) * side, random.Next(-6, 7));
        for (int turn = 0; turn < 12; turn++)
        {
            HexCell spot = Free(12, 17), keeper, defender;
            do keeper = board.Hex(random.Next(15, 19) * side, random.Next(-3, 4)); while (keeper == spot);
            do defender = Free(11, 17); while (defender == spot || defender == keeper);
            InTheBox(side, spot, keeper, defender);
            board.attacker.shooting = random.Next(1, 7); board.defender.tackling = random.Next(1, 7); board.awayGK.saving = random.Next(1, 7);
            if (spot.isInPenaltyBox == 0) continue;
            Assert.That(Read().Snapshot(board.attacker, spot), Is.EqualTo(AfterTheBestAnswer(spot)).Within(.0005f),
                $"{turn}: from {spot.coordinates}, keeper {keeper.coordinates}, defender {defender.coordinates}");
        }
    }

    /// <summary>A defender two hexes from the line can still step into it. One who is further away cannot.</summary>
    [Test]
    public void ADefenderWithinTwoHexesOfTheLineMakesTheSnapshotWorse([Values(1, -1)] int side)
    {
        var spot = board.Hex(13 * side);
        // The goalkeeper already stands in the middle, so the defender's move is the one that counts.
        InTheBox(side, spot, board.Hex(18 * side), board.Hex(15 * side, 2));
        board.defender.tackling = 6;
        float near = Read().Snapshot(board.attacker, spot), standing = AfterTheBestAnswer(spot, answers: false);
        board.Place(board.defender, board.Hex(-12 * side, 5));
        float far = Read().Snapshot(board.attacker, spot);
        Assert.That(near, Is.LessThan(far));
        Assert.That(near, Is.LessThan(standing), "the move into the way counts, not only where everybody stands");
    }

    /// <summary>A defender who lost a tackle may not make the move that answers a snapshot.</summary>
    [Test]
    public void AStunnedDefenderDoesNotAnswerTheSnapshot([Values(1, -1)] int side, [Values(true, false)] bool thisPhase)
    {
        var spot = board.Hex(13 * side);
        InTheBox(side, spot, board.Hex(18 * side), board.Hex(15 * side, 2));
        board.defender.tackling = 6;
        float ready = Read().Snapshot(board.attacker, spot);
        var stunned = thisPhase ? board.movement.stunnedTokens : board.movement.stunnedforNext;
        stunned.Add(board.defender);
        float beaten = Read().Snapshot(board.attacker, spot);
        stunned.Remove(board.defender);
        Assert.That(beaten, Is.GreaterThan(ready));
    }

    /// <summary>
    /// With good headers and against poor hands a dribbler with all the time in the world still shoots: a spilled save is
    /// likely to end in a corner. Against safe hands the same player waits for the full shot.
    /// </summary>
    [Test]
    public void ATeamWithGoodHeadersShootsOnSightAgainstPoorHands([Values(1, -1)] int side, [Values(2, 6)] int handling, [Values(6, 3)] int heading)
    {
        InTheBox(side, board.Hex(13 * side), board.Hex(16 * side), board.Hex(-12 * side, 5));
        board.attacker.shooting = 4;
        board.awayGK.handling = handling;
        for (int i = 0; i < 3; i++)
        {
            var mate = board.Token($"Header {i}", board.attacker.isHomeTeam, false, 30 + i);
            mate.heading = heading;
            board.Place(mate, board.Hex(-3 * side, 3 * i - 3));
        }
        board.movement.isActivated = board.movement.isMovementPhaseAttack = true;
        board.movement.isDribblerRunning = false;
        board.movement.remainingDribblerPace = 0;
        var shoot = Key("S", RoomActionType.Shot);
        var carryOn = Key("X", RoomActionType.ContinueWithoutShot);
        shoot.step = carryOn.step = RoomDecisionStep.InterruptionChoice;
        carryOn.isForfeit = true;
        var manager = new QuickManager(null, 1);
        var chosen = manager.Choose(board.match, board.attacker.isHomeTeam, new List<RoomActionCandidate> { shoot, carryOn }, 1);
        Assert.That(chosen, Is.SameAs(handling == 2 && heading == 6 ? shoot : carryOn), manager.Reason);
    }

    /// <summary>A won header goes to the better dribbler of two free team-mates.</summary>
    [Test]
    public void AHeaderGoesToTheBetterDribbler([Values(1, -1)] int side, [Values(true, false)] bool onTheLeft)
    {
        var (passer, left, right, markLeft, markRight) = TwoWays(side, 0);
        (onTheLeft ? left : right).dribbling = 6;
        (onTheLeft ? right : left).dribbling = 2;
        var headers = board.match.shotManager.headerManager;
        headers.isActivated = headers.isWaitingForHeaderTargetSelection = true;
        var listed = new[] { left, right }.Select(p => new RoomActionCandidate { manager = nameof(HeaderManager), actionType = RoomActionType.Header,
            step = RoomDecisionStep.ChooseTarget, targetHex = p.GetCurrentHex(), isExecutableNow = true }).ToList();
        var chosen = new QuickManager(null, 1).Choose(board.match, passer.isHomeTeam, listed, 1);
        headers.isActivated = headers.isWaitingForHeaderTargetSelection = false;
        Assert.That(chosen.targetHex, Is.SameAs((onTheLeft ? left : right).GetCurrentHex()));
    }

    // ---- The score and the clock ----

    /// <summary>A central defender against the odds in midfield: only a team that is behind near the end tackles.</summary>
    [Test]
    public void ATeamThatIsBehindNearTheEndTacklesWithEverybody([Values(1, -1)] int side, [Values(-1, 0, 1)] int lead, [Values(true, false)] bool late)
    {
        Beside(side, 0, 1, 6);
        board.defender.jerseyNumber = 5;
        Score(lead, late);
        Assert.That(Tackles(), Is.EqualTo(lead < 0 && late));
    }

    /// <summary>In front of the own goal the odds still count, whatever the score.</summary>
    [TestCase(1)]
    [TestCase(-1)]
    public void ATeamThatIsBehindStaysCarefulInFrontOfItsGoal(int side)
    {
        Beside(side, 13, 1, 6);
        board.defender.jerseyNumber = 5;
        Score(-1, true);
        Assert.That(Tackles(), Is.False);
    }

    /// <summary>The goals of the defending away team against the home team, early or ten minutes before the end.</summary>
    private void Score(int lead, bool late)
    {
        board.match.gameData.gameSettings.halfDuration = 45;
        board.match.gameData.gameSettings.numberOfHalfs = 1;
        GoalkeeperBoxEntryFixture.Set(board.match, "currentHalfRegulationSeconds", late ? 40f * 60f : 0f);
        board.match.gameData.stats.homeTeamStats.totalGoals = lead < 0 ? 1 : 0;
        board.match.gameData.stats.awayTeamStats.totalGoals = lead > 0 ? 1 : 0;
    }

    /// <summary>Every hex the dribbler can get to without a step next to an opponent, who could steal the ball.</summary>
    private HashSet<HexCell> SafeRun(HexCell from, int pace)
    {
        var opponents = board.match.playerTokenManager.allTokens.Where(t => t.isHomeTeam != board.attacker.isHomeTeam && t.isPlaying && t.GetCurrentHex() != null)
            .Select(t => t.GetCurrentHex()).ToList();
        var reached = new HashSet<HexCell> { from };
        for (int step = 0; step < pace; step++)
            foreach (var next in reached.SelectMany(hex => hex.GetNeighbors(board.grid)).Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0
                && opponents.All(at => TacticalBoard.Distance(at, hex) > 1)).ToList()) reached.Add(next);
        return reached;
    }

    /// <summary>The run goes on until no hex within the pace left gives a better chance, and then the snapshot is taken.</summary>
    [Test]
    public void ADribblerRunsToTheBestAngleAndShootsFromThere([Values(1, -1)] int side, [Values(-5, 5)] int wide, [Values(2, 4)] int pace)
    {
        InTheBox(side, board.Hex(16 * side, wide), board.Hex(18 * side), board.Hex(-12 * side, 5));
        board.movement.isActivated = board.movement.isMovementPhaseAttack = true;
        board.movement.isDribblerRunning = board.movement.isWaitingForSnapshotDecision = true;
        board.movement.selectedToken = board.attacker;
        float first = AfterTheBestAnswer(board.ball.GetCurrentHex());
        float best = SafeRun(board.ball.GetCurrentHex(), pace).Where(hex => hex.isInPenaltyBox != 0).Max(hex => AfterTheBestAnswer(hex));
        Assume.That(best, Is.GreaterThan(first + .01f));
        var manager = new QuickManager(null, 1);
        for (int left = pace; left >= 0; left--)
        {
            board.movement.remainingDribblerPace = left;
            var shoot = Key("S", RoomActionType.Shot);
            var end = Key("X", RoomActionType.ContinueWithoutShot);
            shoot.step = end.step = RoomDecisionStep.InterruptionChoice;
            end.isForfeit = true;
            var steps = left == 0 ? Enumerable.Empty<RoomActionCandidate>() : board.ball.GetCurrentHex().GetNeighbors(board.grid)
                .Where(hex => hex != null && !hex.isOutOfBounds && hex.GetOccupyingToken() == null)
                .Select(hex => new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement,
                    step = RoomDecisionStep.ChooseTarget, actor = board.attacker, targetHex = hex, isExecutableNow = true });
            var chosen = manager.Choose(board.match, board.attacker.isHomeTeam, steps.Append(shoot).Append(end).ToList(), pace - left + 1);
            if (chosen == shoot)
            {
                Assert.That(AfterTheBestAnswer(board.ball.GetCurrentHex()), Is.GreaterThanOrEqualTo(best - .0005f), manager.Reason);
                return;
            }
            Assert.That(chosen.targetHex, Is.Not.Null, $"stopped without a shot, {left} left: {manager.Reason}");
            board.Place(board.attacker, chosen.targetHex);
            board.ball.PlaceAtCell(chosen.targetHex);
        }
        Assert.Fail("no shot");
    }

    /// <summary>The defending CPU makes the move that costs the shooter most, with a defender or with the goalkeeper.</summary>
    [Test]
    public void TheDefenceAnswersASnapshotWithTheMoveThatCostsMost([Values(1, -1)] int side, [Values(3, -5)] int z)
    {
        var spot = board.Hex(13 * side, 1);
        InTheBox(side, spot, board.Hex(18 * side, 2), board.Hex(15 * side, z));
        float least = AfterTheBestAnswer(spot);
        var shots = board.match.shotManager;
        var manager = new QuickManager(null, 1);
        // As the game lists them: first the players, then the hexes of the chosen one together with the other players.
        RoomActionCandidate Player(PlayerToken token) => new() { manager = nameof(ShotManager), actionType = RoomActionType.Block,
            step = RoomDecisionStep.ChooseActor, actor = token, targetToken = token, isExecutableNow = true };
        var players = new List<RoomActionCandidate> { Player(board.defender), Player(board.awayGK) };
        var mover = manager.Choose(board.match, board.defender.isHomeTeam, players, 1).actor;
        shots.tokenMoveforDeflection = mover;
        var listed = shots.GetValidSnapshotBlockerDestinationsForDecisionPreview(mover).Select(hex => new RoomActionCandidate { manager = nameof(ShotManager),
            actionType = RoomActionType.Block, step = RoomDecisionStep.ChooseTarget, targetHex = hex, isExecutableNow = true })
            .Concat(players.Where(player => player.actor != mover)).ToList();
        var chosen = manager.Choose(board.match, board.defender.isHomeTeam, listed, 2);
        shots.tokenMoveforDeflection = null;
        Assert.That(chosen.targetHex, Is.Not.Null);
        var read = Read();
        Assert.That(read.SnapshotAfter(board.attacker, read.Find(mover), chosen.targetHex), Is.EqualTo(least).Within(.0005f));
    }

    // ---- Care in the build-up, courage near the goal ----

    /// <summary>
    /// The ball between two team-mates on the same line: one on each wing. Everybody else is out of the way, except one
    /// defender near each of them.
    /// </summary>
    private (PlayerToken passer, PlayerToken left, PlayerToken right, PlayerToken markLeft, PlayerToken markRight) TwoWays(int side, int x)
    {
        var teams = Formation(side);
        foreach (var other in teams[true].Concat(teams[false]))
            other.dribbling = other.tackling = other.shooting = other.pace = 4;
        int corner = 0;
        foreach (var other in teams[true].Skip(3).Concat(teams[false].Skip(2)))
        {
            board.Place(other, board.Hex((-17 + corner / 5) * side, -10 + corner % 5));
            corner++;
        }
        PlayerToken passer = teams[true][0], left = teams[true][1], right = teams[true][2], markLeft = teams[false][0], markRight = teams[false][1];
        board.Place(passer, board.Hex(x * side));
        board.Place(left, board.Hex(x * side, -6));
        board.Place(right, board.Hex(x * side, 6));
        board.Place(markLeft, board.Hex((x + 2) * side, -9));
        board.Place(markRight, board.Hex((x + 2) * side, 9));
        markLeft.pace = markRight.pace = 4;
        board.ball.PlaceAtCell(passer.GetCurrentHex());
        board.match.SetLastToken(passer);
        board.match.attackHasPossession = true;
        AllowShots();
        return (passer, left, right, markLeft, markRight);
    }

    private PlayerToken PassedTo(PlayerToken passer, params PlayerToken[] receivers) => PlayedTo(RoomActionType.GroundPass, passer, receivers);

    private PlayerToken PlayedTo(RoomActionType kind, PlayerToken passer, params PlayerToken[] receivers)
        => new QuickManager(null, 1).Choose(board.match, passer.isHomeTeam, receivers.Select(p => new RoomActionCandidate { manager = nameof(GroundBallManager),
            actionType = kind, step = RoomDecisionStep.ChooseTarget, targetHex = p.GetCurrentHex(), targetToken = p, isExecutableNow = true }).ToList(), 1).targetToken;

    [Test]
    public void NearTheGoalTheBallGoesToTheBetterDribbler([Values(1, -1)] int side, [Values(true, false)] bool onTheLeft)
    {
        var (passer, left, right, _, _) = TwoWays(side, 10);
        (onTheLeft ? left : right).dribbling = 6;
        (onTheLeft ? right : left).dribbling = 2;
        Assert.That(PassedTo(passer, left, right), Is.SameAs(onTheLeft ? left : right));
    }

    [Test]
    public void NearTheGoalTheBallGoesAwayFromTheBetterTackler([Values(1, -1)] int side, [Values(true, false)] bool onTheLeft)
    {
        var (passer, left, right, markLeft, markRight) = TwoWays(side, 10);
        (onTheLeft ? markLeft : markRight).tackling = 6;
        (onTheLeft ? markRight : markLeft).tackling = 1;
        Assert.That(PassedTo(passer, left, right), Is.SameAs(onTheLeft ? right : left));
    }

    /// <summary>
    /// The same choice in both halves: a free team-mate further back, or the best dribbler further forward with a defender
    /// in reach. In the own half the ball is kept. Near the goal the dribbler gets it.
    /// </summary>
    [Test]
    public void TheTeamKeepsTheBallInItsHalfAndTakesRisksNearTheGoal([Values(1, -1)] int side, [Values(true, false)] bool high,
        [Values(RoomActionType.GroundPass, RoomActionType.ThrowIn)] RoomActionType kind)
    {
        int x = high ? 8 : -10;
        var (passer, back, dribbler, markLeft, _) = TwoWays(side, x);
        // Free means free: the players who were put aside stand in the corner on this side.
        foreach (var aside in board.match.playerTokenManager.allTokens.Where(t => t.isHomeTeam != passer.isHomeTeam && t != markLeft && t.GetCurrentHex() != null
            && t.GetCurrentHex().coordinates.x * side <= -14)) aside.pace = 1;
        board.Place(back, board.Hex((x - 2) * side, -2));
        board.Place(dribbler, board.Hex((x + 1) * side, 5));
        board.Place(markLeft, board.Hex(17 * side, -9));
        markLeft.pace = 1;
        dribbler.dribbling = 6;
        Assert.That(PlayedTo(kind, passer, back, dribbler), Is.SameAs(high ? dribbler : back));
    }

    /// <summary>
    /// A team-mate a few hexes further forward, whom a defender can run up to and tackle at once, or a free one a little
    /// further back. In midfield the ball goes to the free one, unless the other is out of the defender's reach as well.
    /// </summary>
    [Test]
    public void InMidfieldTheBallGoesToTheFreePlayerInsteadOfOneWhoIsTackledAtOnce([Values(1, -1)] int side, [Values(true, false)] bool inReach,
        [Values(-4, 0)] int x, [Values(RoomActionType.GroundPass, RoomActionType.ThrowIn)] RoomActionType kind)
    {
        var (passer, free, forward, defender, _) = TwoWays(side, x);
        foreach (var aside in board.match.playerTokenManager.allTokens.Where(t => t.isHomeTeam != passer.isHomeTeam && t != defender && t.GetCurrentHex() != null
            && t.GetCurrentHex().coordinates.x * side <= -14)) aside.pace = 1;
        board.Place(free, board.Hex((x - 2) * side, -2));
        board.Place(forward, board.Hex((x + 4) * side, 4));
        board.Place(defender, board.Hex((x + 4 + (inReach ? 4 : 10)) * side, 4));
        Assert.That(PlayedTo(kind, passer, free, forward), Is.SameAs(inReach ? free : forward));
    }

    // ---- The plan of an attack ----

    /// <summary>Two equal receivers on halfway, and a third man near the box on one side or on both.</summary>
    private (PlayerToken passer, PlayerToken left, PlayerToken right, PlayerToken upLeft, PlayerToken upRight, PlayerToken marker) ThirdMen(int side, int depth)
    {
        var (passer, left, right, markLeft, markRight) = TwoWays(side, -2);
        var team = board.match.playerTokenManager.allTokens.Where(t => t.isHomeTeam == passer.isHomeTeam && !t.IsGoalKeeper
            && t != passer && t != left && t != right && t.isPlaying && t.GetCurrentHex() != null).ToList();
        // Close to the line of both receivers, out of the passer's own range, and onside with the last defenders behind them.
        board.Place(team[0], board.Hex(depth * side, -7));
        board.Place(team[1], board.Hex(depth * side, 7));
        board.Place(markLeft, board.Hex(14 * side, -1));
        board.Place(markRight, board.Hex(14 * side, 1));
        return (passer, left, right, team[0], team[1], markRight);
    }

    /// <summary>Both receivers are as far forward and as free. Only one of them has somebody to play on to.</summary>
    [Test]
    public void ThePassGoesToThePlayerWhoCanPlayOn([Values(1, -1)] int side, [Values(true, false)] bool onTheLeft)
    {
        var (passer, left, right, upLeft, upRight, _) = ThirdMen(side, 8);
        board.Place(onTheLeft ? upRight : upLeft, board.Hex(-17 * side, 9));
        Assert.That(PassedTo(passer, left, right), Is.SameAs(onTheLeft ? left : right));
    }

    /// <summary>The defence steps into the way of the plan. The next choice takes the other way.</summary>
    [Test]
    public void ThePlanChangesWhenTheDefenceClosesItsWay([Values(1, -1)] int side, [Values(true, false)] bool onTheLeft)
    {
        var (passer, left, right, upLeft, upRight, marker) = ThirdMen(side, 8);
        (onTheLeft ? upLeft : upRight).shooting = 6;
        var manager = new QuickManager(null, 1);
        PlayerToken Finisher(int situation)
        {
            manager.Choose(board.match, passer.isHomeTeam, new List<RoomActionCandidate> { Key("P", RoomActionType.GroundPass), Key("M", RoomActionType.StartMovement) }, situation);
            Assert.That(manager.Reason, Does.StartWith("plan: "));
            return manager.Finisher;
        }
        Assert.That(Finisher(1), Is.SameAs(onTheLeft ? upLeft : upRight), "the better shooter");
        // Next to the shooter, in the way of every pass to them.
        board.Place(marker, board.Hex(7 * side, onTheLeft ? -7 : 7));
        var second = board.match.playerTokenManager.allTokens.First(t => t.isHomeTeam != passer.isHomeTeam && !t.IsGoalKeeper && t != marker && t.isPlaying
            && t.GetCurrentHex() != null && t.GetCurrentHex().coordinates.x * side < -10);
        board.Place(second, board.Hex(7 * side, onTheLeft ? -6 : 6));
        Assert.That(Finisher(2), Is.SameAs(onTheLeft ? upRight : upLeft), "the way that is still open");
    }

    /// <summary>A small advantage does not turn the attack around, a clear one does.</summary>
    [Test]
    public void ThePlanIsKeptUntilAnotherIsClearlyBetter([Values(1, -1)] int side)
    {
        var (passer, _, _, upLeft, upRight, _) = ThirdMen(side, 8);
        var read = Read();
        read.Favour(upLeft);
        Assert.That(read.Route(out _).Last(), Is.SameAs(upLeft));
        read.Favour(upRight);
        Assert.That(read.Route(out _).Last(), Is.SameAs(upRight));
        upLeft.shooting = 6;
        upRight.shooting = 2;
        Assert.That(new[] { true, false }.Select(_ => { var again = Read(); again.Favour(upRight); return again.Route(out float _).Last(); }), Is.All.SameAs(upLeft));
    }

    /// <summary>Further forward but alone, with a defender on each side, or a step back to somebody who can play on.</summary>
    [Test]
    public void TheBallDoesNotGoForwardWhenNothingCanFollowThere([Values(1, -1)] int side)
    {
        var (passer, back, alone, upLeft, upRight, marker) = ThirdMen(side, 5);
        board.Place(upRight, board.Hex(-17 * side, 9));
        board.Place(back, board.Hex(-4 * side, -5));
        board.Place(alone, board.Hex(1 * side, 8));
        alone.pace = 2;
        board.Place(marker, board.Hex(3 * side, 8));
        Assert.That(PassedTo(passer, back, alone), Is.SameAs(back));
    }

    [Test]
    public void ADefendersMoveChangesThePlanAsIfTheBoardWereReadAgain([Values(1, -1)] int side, [Values(1, 2, 3)] int seed)
    {
        var pitch = board.FillWithRandomPlayers(new System.Random(seed), side);
        var read = Read();
        int compared = 0;
        foreach (var piece in read.defenders.Where(piece => !piece.keeper).ToList())
        {
            var from = piece.hex;
            foreach (var to in pitch.Where(hex => hex.GetOccupyingToken() == null && hex != read.ballHex && TacticalBoard.Distance(hex, from) is >= 1 and <= 2).Take(6).ToList())
            {
                float judged = read.Value(piece, to);
                board.Place(piece.token, to);
                var after = Read();
                float again = after.Value(null, null);
                board.Place(piece.token, from);
                compared++;
                Assert.That(judged, Is.EqualTo(again).Within(.0005f), $"{piece.token.name} to {to.coordinates}");
            }
        }
        Assert.That(compared, Is.GreaterThan(10));
    }

    // ---- The defensive line ----

    /// <summary>A forward two hexes from the box, the ball far behind them, and three defenders. Everybody else is out of the way.</summary>
    private (PlayerToken passer, PlayerToken forward, PlayerToken left, PlayerToken right, PlayerToken last) Line(int side)
    {
        var (passer, forward, left, right, marker) = (default(PlayerToken), default(PlayerToken), default(PlayerToken), default(PlayerToken), default(PlayerToken));
        (passer, forward, _, left, right) = TwoWays(side, 0);
        marker = board.match.playerTokenManager.allTokens.First(t => t.isHomeTeam != passer.isHomeTeam && !t.IsGoalKeeper && t != left && t != right
            && t.isPlaying && t.GetCurrentHex() != null);
        forward.pace = 5;
        board.Place(forward, board.Hex(9 * side, 1));
        board.Place(left, board.Hex(8 * side, -6));
        board.Place(right, board.Hex(8 * side, 7));
        board.Place(marker, board.Hex(10 * side, -3));
        return (passer, forward, left, right, marker);
    }

    private HexCell MovedTo(PlayerToken mover, ManagerTactics tactics, params HexCell[] targets)
        => new QuickManager(tactics, 1).Choose(board.match, mover.isHomeTeam, targets.Select(hex => new RoomActionCandidate { manager = nameof(MovementPhaseManager),
            actionType = RoomActionType.StartMovement, step = RoomDecisionStep.ChooseTarget, actor = mover, targetHex = hex, isExecutableNow = true }).ToList(), 1).targetHex;

    /// <summary>One defender stands behind the others and keeps the forward onside. A step up is better than a step towards the goal.</summary>
    [Test]
    public void TheLastDefenderStepsUpAndLeavesTheForwardOffside([Values(1, -1)] int side)
    {
        var (_, forward, _, _, last) = Line(side);
        Assert.That(Read().Find(forward).offside, Is.False, "kept onside");
        var chosen = MovedTo(last, null, board.Hex(11 * side, -2), board.Hex(8 * side, -3), board.Hex(10 * side, -1));
        Assert.That(chosen, Is.SameAs(board.Hex(8 * side, -3)));
        board.Place(last, chosen);
        Assert.That(Read().Find(forward).offside, Is.True);
    }

    /// <summary>Nobody drops back behind a line that leaves the forward offside, however near the goal that is.</summary>
    [Test]
    public void NobodyDropsBehindTheLineAndPlaysTheForwardOnside([Values(1, -1)] int side)
    {
        var (_, forward, _, _, last) = Line(side);
        board.Place(last, board.Hex(8 * side, -1));
        Assert.That(Read().Find(forward).offside, Is.True, "offside before the move");
        Assert.That(MovedTo(last, null, board.Hex(10 * side, 0), board.Hex(7 * side, -1)), Is.SameAs(board.Hex(7 * side, -1)));
    }

    /// <summary>
    /// The box behind the defence is empty and the forward reaches it in one run. A defender in the way of that ball and
    /// that shot makes the position worse for the attack than one at the same distance on the other side.
    /// </summary>
    [Test]
    public void AFreePlaceInTheBoxIsADangerThatADefenderCloses([Values(1, -1)] int side)
    {
        var (passer, forward, _, _, last) = Line(side);
        board.Place(passer, board.Hex(4 * side));
        board.ball.PlaceAtCell(passer.GetCurrentHex());
        board.Place(last, board.Hex(11 * side, -7));
        var only = new ManagerTactics();
        float Danger(HexCell to)
        {
            board.Place(last, to);
            only[Tactic.BoxRuns] = 2f;
            float with = Read(only).Value(null, null);
            only[Tactic.BoxRuns] = 1f;
            return with - Read(only).Value(null, null);
        }
        float open = Danger(board.Hex(11 * side, -7)), closed = Danger(board.Hex(14 * side, 1));
        Assert.That(open, Is.GreaterThan(.01f), "a run into an empty box");
        Assert.That(closed, Is.LessThan(.8f * open));
        // Nobody can run to a ball from an offside position.
        board.Place(last, board.Hex(8 * side, -3));
        Assert.That(Read().Find(forward).offside, Is.True);
        only[Tactic.BoxRuns] = 2f;
        float offside = Read(only).Value(null, null);
        only[Tactic.BoxRuns] = 1f;
        Assert.That(offside - Read(only).Value(null, null), Is.LessThan(.5f * open));
    }

    /// <summary>A manager who does not hold the line keeps half of the own half behind the back four at most, and it drops with the ball.</summary>
    [Test]
    public void TheBackFourLeavesLittleRoomBehindIt([Values(1, -1)] int side, [Values(2, 3, 4, 5)] int number)
    {
        var (passer, _, defender, _, _) = Line(side);
        defender.jerseyNumber = number;
        float Depth(int ballAt, float line)
        {
            board.Place(passer, board.Hex(ballAt * side));
            board.ball.PlaceAtCell(passer.GetCurrentHex());
            var tactics = new ManagerTactics();
            tactics[Tactic.LineDepth] = line;
            tactics[Tactic.HoldLine] = ManagerTactics.Lowest;
            var read = Read(tactics);
            return read.SlotOf(read.Find(defender)).Value.x * side / .8660254f;
        }
        Assert.That(Depth(-9, 1f), Is.InRange(8f, 11f));
        Assert.That(Depth(-9, .5f), Is.LessThan(Depth(-9, 1f)), "a manager may still play a high line");
        Assert.That(Depth(6, 1f), Is.GreaterThan(Depth(-9, 1f)), "drops with the ball");
    }

    /// <summary>
    /// The owner's rule: the back four holds the offside line the pace of the main shooter + 1 hexes in front of the box, so
    /// that this player does not reach the box in one run. A faster player who shoots worse does not change it. The line
    /// only drops when the ball comes close to it.
    /// </summary>
    [Test]
    public void TheBackFourHoldsTheLineWhereTheMainShooterCannotReachTheBoxInOneRun([Values(1, -1)] int side,
        [Values(2, 3, 4, 5)] int number, [Values(3, 4, 5, 6)] int pace)
    {
        var (passer, shooter, defender, _, _) = Line(side);
        defender.jerseyNumber = number;
        shooter.shooting = 6;
        shooter.pace = pace;
        passer.pace = 6;
        float InFrontOfTheBox(int ballAt)
        {
            board.Place(passer, board.Hex(ballAt * side));
            board.ball.PlaceAtCell(passer.GetCurrentHex());
            var read = Read();
            return 12f - read.SlotOf(read.Find(defender)).Value.x * side / .8660254f;
        }
        Assert.That(InFrontOfTheBox(-9), Is.EqualTo(pace + 1f).Within(.01f));
        Assert.That(InFrontOfTheBox(0), Is.EqualTo(pace + 1f).Within(.01f), "holds while the ball is in front of it");
        Assert.That(InFrontOfTheBox(10), Is.LessThan(pace + 1f), "drops when the ball gets there");
    }

    /// <summary>
    /// Two defenders stand too deep. A step up by one of them leaves nobody offside yet, and still each of them takes it.
    /// With the ball near the box the same defender gets between it and the goal instead.
    /// </summary>
    [Test]
    public void EachDefenderGoesUpToTheLineWhileTheOthersAreStillDeep([Values(1, -1)] int side, [Values(2, 3, 4, 5)] int number)
    {
        var (passer, shooter, deep, _, last) = Line(side);
        shooter.shooting = 6;
        last.jerseyNumber = number;
        board.Place(deep, board.Hex(10 * side, -6));
        HexCell line = board.Hex(6 * side, -1), between = board.Hex(12 * side, 0), stay = board.Hex(9 * side, -2);
        Assert.That(MovedTo(last, null, between, stay, line), Is.SameAs(line));
        var before = new ManagerTactics();
        before[Tactic.HoldLine] = ManagerTactics.Lowest;
        Assert.That(MovedTo(last, before, between, stay, line), Is.Not.SameAs(line), "nothing else sends the defender there");
        board.Place(passer, board.Hex(8 * side));
        board.ball.PlaceAtCell(passer.GetCurrentHex());
        Assert.That(MovedTo(last, null, between, line), Is.SameAs(between), "the ball is at the line");
    }

    /// <summary>
    /// The goalkeeper has the ball at the feet, a forward close by and only marked team-mates. Whoever starts a Movement Phase
    /// there is tackled in front of the goal, so the ball is played all the same.
    /// </summary>
    [Test]
    public void TheGoalkeeperPlaysTheBallBeforeAForwardCanTackle([Values(1, -1)] int side, [Values(2, 3, 5)] int away)
    {
        var teams = Formation(side);
        foreach (var other in teams[true].Concat(teams[false])) other.pace = other.dribbling = other.tackling = other.highPass = 4;
        PlayerToken keeper = board.Token("Keeper", teams[true][0].isHomeTeam, true, 1), forward = teams[false][9];
        keeper.dribbling = 1;
        keeper.highPass = 4;
        board.Place(keeper, board.Hex(-15 * side));
        board.Place(forward, board.Hex((-15 + away) * side));
        // Every team-mate is marked, so no pass is easy.
        for (int i = 0; i < 9; i++)
        {
            var beside = teams[true][i].GetCurrentHex().coordinates;
            board.Place(teams[false][i], board.Hex(beside.x, beside.z + (beside.z > 0 ? -2 : 2)));
        }
        board.ball.PlaceAtCell(keeper.GetCurrentHex());
        board.match.SetLastToken(keeper);
        board.match.attackHasPossession = true;
        var listed = new List<RoomActionCandidate> { Key("P", RoomActionType.GroundPass), Key("C", RoomActionType.HighPass),
            Key("L", RoomActionType.LongBall), Key("M", RoomActionType.StartMovement) };
        Assert.That(new QuickManager(null, 1).Choose(board.match, keeper.isHomeTeam, listed, 1).key, Is.Not.EqualTo("M"));
    }

    /// <summary>The same long ball is worth less from a player whose long balls rarely arrive.</summary>
    [Test]
    public void ALongBallIsLeftToAnAccuratePasser([Values(1, -1)] int side)
    {
        var (passer, forward, _, _, last) = Line(side);
        board.Place(passer, board.Hex(-9 * side));
        board.ball.PlaceAtCell(passer.GetCurrentHex());
        board.Place(last, board.Hex(9 * side, -9));
        board.Place(forward, board.Hex(6 * side, 5));
        forward.pace = 6;
        forward.shooting = 6;
        // How fond of long balls a manager has to be before this player plays one instead of moving on.
        float Fondness(int highPass)
        {
            passer.highPass = highPass;
            var tactics = new ManagerTactics();
            for (float fond = .1f; fond <= ManagerTactics.Highest; fond += .1f)
            {
                tactics[Tactic.LongBallUrge] = fond;
                if (new QuickManager(tactics, 1).Choose(board.match, passer.isHomeTeam,
                    new List<RoomActionCandidate> { Key("L", RoomActionType.LongBall), Key("M", RoomActionType.StartMovement) }, 1).key == "L") return fond;
            }
            return ManagerTactics.Highest;
        }
        float accurate = Fondness(6);
        Assert.That(accurate, Is.LessThan(ManagerTactics.Highest), "the long ball is there");
        Assert.That(Fondness(1), Is.GreaterThan(1.3f * accurate));
    }

    /// <summary>
    /// The player on the ball can run into the box and shoot. A defender between that player and the goal makes it less
    /// likely. One at the same distance behind the player does not.
    /// </summary>
    [Test]
    public void OnlyADefenderBetweenTheBallAndTheGoalStopsARunIntoTheBox([Values(1, -1)] int side)
    {
        var (passer, forward, left, right, last) = Line(side);
        board.Place(passer, board.Hex(9 * side));
        board.ball.PlaceAtCell(passer.GetCurrentHex());
        board.Place(forward, board.Hex(-12 * side, 11));
        board.Place(left, board.Hex(-12 * side, 9));
        board.Place(right, board.Hex(-12 * side, 7));
        passer.pace = 5;
        float Run(HexCell defender)
        {
            board.Place(last, defender);
            Read().Route(out float chance);
            return chance;
        }
        float behind = Run(board.Hex(6 * side)), between = Run(board.Hex(12 * side));
        Assert.That(behind, Is.GreaterThan(.05f));
        Assert.That(between, Is.LessThan(.9f * behind), "the way round one defender is still open, but worse");
        // So that is where the defender goes.
        board.Place(last, board.Hex(9 * side, -4));
        Assert.That(MovedTo(last, null, board.Hex(6 * side), board.Hex(12 * side)), Is.SameAs(board.Hex(12 * side)));
    }

    /// <summary>
    /// With the ball at the other end nobody can shoot, so the goalkeeper comes out and reaches long balls into the box.
    /// Once the ball is near, the goalkeeper goes back to the goal.
    /// </summary>
    [Test]
    public void TheGoalkeeperComesOutWhileTheBallIsFarAway([Values(1, -1)] int side, [Values(-10, 13)] int ballAt)
    {
        board.Board(side);
        board.Place(board.attacker, board.Hex(ballAt * side));
        board.ball.PlaceAtCell(board.Hex(ballAt * side));
        board.match.attackHasPossession = true;
        board.awayGK.pace = 5;
        var place = board.Hex(16 * side);
        for (int moves = 1; moves <= 4; moves++)
        {
            board.Place(board.awayGK, place);
            place = MovedTo(board.awayGK, null, place.GetNeighbors(board.match.hexGrid).Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0)
                .Append(place).ToArray());
        }
        if (ballAt < 0) Assert.That(place.coordinates.x * side, Is.InRange(13, 15));
        else Assert.That(place.coordinates.x * side, Is.InRange(16, 18));
        board.Place(board.awayGK, board.Hex(16 * side));
        int before = Claimed();
        board.Place(board.awayGK, place);
        if (ballAt < 0) Assert.That(Claimed(), Is.GreaterThan(before), "more of the front of the box is in reach, where long balls are dropped");

        int Claimed()
        {
            var read = Read();
            return board.match.hexGrid.cells.Cast<HexCell>().Count(hex => hex != null && hex.coordinates.x * side is >= 10 and <= 14 && read.KeeperReaches(null, hex));
        }
    }

    /// <summary>Two equal places for the forward to run to, one of them in reach of the goalkeeper.</summary>
    [Test]
    public void ALongBallIsNotPlayedToTheGoalkeeper([Values(1, -1)] int side)
    {
        var (passer, forward, _, _, last) = Line(side);
        board.Place(passer, board.Hex(-6 * side));
        board.ball.PlaceAtCell(passer.GetCurrentHex());
        board.Place(last, board.Hex(11 * side, 9));
        board.Place(forward, board.Hex(8 * side, 0));
        var keeper = Read().defendingKeeper.token;
        keeper.pace = 5;
        board.Place(keeper, board.Hex(16 * side, 5));
        HexCell claimed = board.Hex(14 * side, 4), free = board.Hex(14 * side, -7);
        Assert.That(Read().KeeperReaches(null, claimed) && !Read().KeeperReaches(null, free));
        var chosen = new QuickManager(null, 1).Choose(board.match, passer.isHomeTeam, new[] { claimed, free }.Select(hex => new RoomActionCandidate {
            manager = nameof(LongBallManager), actionType = RoomActionType.LongBall, step = RoomDecisionStep.ChooseTarget, targetHex = hex, isExecutableNow = true }).ToList(), 1);
        Assert.That(chosen.targetHex, Is.SameAs(free));
    }

    private static RoomActionCandidate Key(string key, RoomActionType type) => new()
    {
        manager = nameof(MatchManager), key = key, actionType = type, step = RoomDecisionStep.ChooseActionType, isExecutableNow = true
    };
}
