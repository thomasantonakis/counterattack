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
            var stay = Stop();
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
        var stop = Stop();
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
        eager[Tactic.KeepBall] = ManagerTactics.Lowest;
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
    private void MovementPhase(QuickManager manager, params PlayerToken[] players) => MovementPhase(manager, int.MaxValue, players);

    private void MovementPhase(QuickManager manager, int moves, params PlayerToken[] players)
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
            var end = Stop();
            end.isForfeit = true;
            return end;
        }
        while (waiting.Count > 0 && moves-- > 0)
        {
            var chosen = manager.Choose(board.match, home, waiting.Select(p => Offer(p, null)).Append(End()).ToList(), ++situation);
            if (chosen.isForfeit) break;
            var player = chosen.actor;
            board.movement.selectedToken = player;
            string weighed = manager.Weighed;
            var hexes = HexGridUtils.GetReachableHexes(board.match.hexGrid, player.GetCurrentHex(), player.pace).reachableHexes
                .Where(hex => hex != ball || board.match.CanTokenCollectHangingPass(player));
            chosen = manager.Choose(board.match, home, hexes.Select(hex => Offer(player, hex)).Append(End()).ToList(), ++situation);
            if (chosen.isForfeit) break;
            TestContext.WriteLine($"{player.jerseyNumber}: {player.GetCurrentHex().coordinates} to {chosen.targetHex.coordinates}, {weighed}");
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
            var stop = Stop();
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
    /// in reach. In the own half the ball is kept. Near the goal the dribbler gets it. In the own half the
    /// dribbler is too slow to run away first.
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
        if (!high) dribbler.pace = 1;
        Assert.That(PlayedTo(kind, passer, back, dribbler), Is.SameAs(high ? dribbler : back));
    }

    /// <summary>
    /// A team-mate a few hexes further forward, whom a defender can run up to and tackle at once, or a free one a little
    /// further back. In midfield the ball goes to the free one, unless the other is out of the defender's reach as well, or
    /// (the owner's rule of 28 December) can run away before the defence moves.
    /// </summary>
    [Test]
    public void InMidfieldTheBallGoesToTheFreePlayerInsteadOfOneWhoIsTackledAtOnce([Values(1, -1)] int side, [Values(true, false)] bool inReach,
        [Values(-4, 0)] int x, [Values(RoomActionType.GroundPass, RoomActionType.ThrowIn)] RoomActionType kind, [Values(true, false)] bool slow)
    {
        var (passer, free, forward, defender, _) = TwoWays(side, x);
        foreach (var aside in board.match.playerTokenManager.allTokens.Where(t => t.isHomeTeam != passer.isHomeTeam && t != defender && t.GetCurrentHex() != null
            && t.GetCurrentHex().coordinates.x * side <= -14)) aside.pace = 1;
        board.Place(free, board.Hex((x - 2) * side, -2));
        board.Place(forward, board.Hex((x + 4) * side, 4));
        board.Place(defender, board.Hex((x + 4 + (inReach ? 4 : 10)) * side, 4));
        forward.pace = slow ? 1 : 5;
        Assert.That(PlayedTo(kind, passer, free, forward), Is.SameAs(inReach && slow ? free : forward));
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

    // ---- From the notes on the matches of 27 December ----

    /// <summary>Before a kick-off the players go anywhere for free, so none of that is left for the first movement phase.</summary>
    [Test, Category("LiveMatch")]
    public void BothTeamsStandWhereTheyAreNeededBeforeAKickOff([Values(1, -1)] int side, [Values(true, false)] bool afterAGoal)
    {
        var (passer, _, _, _, _) = Line(side);
        board.match.currentState = afterAGoal ? MatchManager.GameState.PostGoalKickOffSetup : MatchManager.GameState.KickOffSetup;
        var teams = board.match.playerTokenManager.allTokens.Where(t => t.isPlaying && !t.IsGoalKeeper && t.GetCurrentHex() != null)
            .GroupBy(t => t.isHomeTeam).ToDictionary(team => team.Key, team => team.Take(10).ToList());
        foreach (var team in teams.Values) for (int i = 0; i < team.Count; i++) team[i].jerseyNumber = i + 2;
        foreach (var (home, team) in teams.Select(team => (team.Key, team.Value)))
        {
            bool kicks = home == passer.isHomeTeam;
            int forward = kicks ? side : -side;
            var places = new QuickManager(null, 1).KickoffPlaces(board.match, home);
            Assert.That(places.Values, Is.Unique.And.No.Null);
            foreach (var token in team)
            {
                var hex = places[token];
                int depth = hex.coordinates.x * forward;
                Assert.That(depth, Is.LessThanOrEqualTo(0), "own half");
                if (!kicks) Assert.That(hex.isInCircle, Is.Not.EqualTo(5), "the circle is for the team that kicks off");
                if (QuickManager.IsForwardNumber(token.jerseyNumber)) Assert.That(depth, Is.GreaterThanOrEqualTo(-1), $"number {token.jerseyNumber} is on the halfway line");
                else Assert.That(depth, Is.GreaterThanOrEqualTo(-8), $"number {token.jerseyNumber} is not too deep");
            }
            if (!kicks) continue;
            var taker = places.Values.OrderBy(hex => TacticalBoard.Distance(hex, board.Hex(0))).First();
            Assert.That(TacticalBoard.Distance(taker, board.Hex(0)), Is.EqualTo(afterAGoal ? 1 : 0), "somebody waits at the ball");
        }
    }

    /// <summary>
    /// From the match of 28 December: the first pass went back to an empty hex and the best dribbler used a move to fetch it.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void TheBestDribblerWaitsBehindTheBallAtTheKickOff([Values(1, -1)] int side, [Values(6, 8, 10)] int best)
    {
        var (passer, _, _, _, _) = Line(side);
        board.match.currentState = MatchManager.GameState.PostGoalKickOffSetup;
        var team = board.match.playerTokenManager.allTokens.Where(t => t.isHomeTeam == passer.isHomeTeam && t.isPlaying && !t.IsGoalKeeper
            && t.GetCurrentHex() != null).Take(10).ToList();
        Assert.That(team.Count, Is.EqualTo(10), "a full team");
        for (int i = 0; i < team.Count; i++) (team[i].jerseyNumber, team[i].dribbling) = (i + 2, i + 2 == best ? 5 : 2);
        var places = new QuickManager(null, 1).KickoffPlaces(board.match, passer.isHomeTeam);
        Assert.That(places[team[best - 2]], Is.SameAs(board.Hex(-4 * side, 0)));
        Assert.That(places.Values, Is.Unique.And.No.Null);
        Assert.That(places.Values.Min(hex => TacticalBoard.Distance(hex, board.Hex(0))), Is.EqualTo(1), "somebody waits at the ball");
    }

    /// <summary>One step away and one back leaves the player where the run began, with less pace.</summary>
    [Test, Category("LiveMatch")]
    public void ARunWithTheBallDoesNotComeBackToWhereItWas([Values(1, -1)] int side)
    {
        var (runner, _, _, _, _) = Line(side);
        HexCell start = runner.GetCurrentHex(), away = board.Hex(start.coordinates.x - side, start.coordinates.z);
        board.movement.isActivated = board.movement.isMovementPhaseAttack = true;
        var manager = new QuickManager(null, 1);
        RoomActionCandidate Step(HexCell hex) => new() { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement,
            step = RoomDecisionStep.ChooseTarget, actor = runner, targetHex = hex, isExecutableNow = true };
        var stop = Stop();
        stop.isForfeit = true;
        Assert.That(manager.Choose(board.match, runner.isHomeTeam, new[] { Step(away), Step(board.Hex(start.coordinates.x - 2 * side, start.coordinates.z)) }, 1).targetHex, Is.Not.Null);
        board.Place(runner, away);
        board.ball.PlaceAtCell(away);
        board.movement.isDribblerRunning = true;
        var back = new[] { Step(start), stop };
        Assert.That(new QuickManager(null, 1).Choose(board.match, runner.isHomeTeam, back, 2).targetHex, Is.SameAs(start), "a run that starts here would go there");
        Assert.That(manager.Choose(board.match, runner.isHomeTeam, back, 2), Is.SameAs(stop));
    }

    /// <summary>A team that attacks has four moves. The goalkeeper takes none of them for a slightly better place.</summary>
    [Test, Category("LiveMatch")]
    public void TheGoalkeeperTakesNoMoveFromTheAttack([Values(1, -1)] int side)
    {
        var (passer, _, _, _, _) = Line(side);
        var keeper = board.match.playerTokenManager.allTokens.First(t => t.IsGoalKeeper && t.isHomeTeam == passer.isHomeTeam && t.GetCurrentHex() != null);
        board.Place(keeper, board.Hex(-18 * side, 2));
        board.movement.isActivated = board.movement.isMovementPhaseAttack = true;
        var stop = Stop();
        stop.isForfeit = true;
        var move = new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement,
            step = RoomDecisionStep.ChooseActor, actor = keeper, targetToken = keeper, isExecutableNow = true };
        Assert.That(new QuickManager(null, 1).Choose(board.match, passer.isHomeTeam, new[] { move, stop }, 1), Is.SameAs(stop));
    }

    /// <summary>
    /// From the match of 28 December: a ball six hexes from a goalkeeper of pace 5. Next to it the goalkeeper has a roll of
    /// 50%. Selected for that run, the goalkeeper makes it and does not go back to the goal line.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void TheGoalkeeperRunsNextToALooseBallAndDoesNotTurnBack([Values(1, -1)] int side)
    {
        board.Board(side);
        var keeper = board.match.playerTokenManager.allTokens.First(t => t.IsGoalKeeper && t.isHomeTeam == board.defender.isHomeTeam);
        (keeper.pace, keeper.saving) = (5, 6);
        board.Place(keeper, board.Hex(15 * side, side > 0 ? -4 : 3));
        board.Place(board.attacker, board.Hex(11 * side, side > 0 ? -9 : 9));
        board.Place(board.defender, board.Hex(0));
        board.ball.PlaceAtCell(board.Hex(13 * side, side > 0 ? -9 : 8));
        board.movement.isActivated = board.movement.isMovementPhaseDef = true;
        board.movement.isMovementPhaseAttack = false;
        Assert.That(TacticalBoard.Distance(keeper.GetCurrentHex(), board.ball.GetCurrentHex()), Is.EqualTo(6), "one hex too far to pick it up");
        MovementPhase(new QuickManager(null, 1), keeper);
        Assert.That(TacticalBoard.Distance(keeper.GetCurrentHex(), board.ball.GetCurrentHex()), Is.EqualTo(1));
    }

    /// <summary>
    /// From the match of 28 December: a loose ball thirteen hexes from the goalkeeper, who already stands well. The move
    /// belongs to somebody who can help to win the ball.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void TheGoalkeeperStaysWhileALooseBallFarAwayIsContested([Values(1, -1)] int side)
    {
        HexCell At(int x, int z) => side < 0 ? board.Hex(x, z) : board.Hex(-x, x % 2 == 0 ? -z : -z - 1);
        var (_, forward, near, _, _) = Line(side);
        var keeper = board.match.playerTokenManager.allTokens.First(t => t.IsGoalKeeper && t.isHomeTeam == near.isHomeTeam && t.GetCurrentHex() != null);
        (keeper.pace, near.pace) = (5, 5);
        board.Place(keeper, At(-16, 0));
        board.Place(forward, At(-2, -6));
        board.Place(near, At(3, -8));
        board.ball.PlaceAtCell(At(-3, -7));
        board.movement.isActivated = board.movement.isMovementPhaseDef = true;
        board.movement.isMovementPhaseAttack = false;
        var stop = Stop();
        stop.isForfeit = true;
        RoomActionCandidate Move(PlayerToken player) => new() { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement,
            step = RoomDecisionStep.ChooseActor, actor = player, targetToken = player, isExecutableNow = true };
        Assert.That(new QuickManager(null, 1).Choose(board.match, near.isHomeTeam, new[] { Move(keeper), stop }, 1), Is.SameAs(stop));
        Assert.That(new QuickManager(null, 1).Choose(board.match, near.isHomeTeam, new[] { Move(keeper), Move(near), stop }, 2).actor, Is.SameAs(near));
    }

    /// <summary>
    /// From the match of 28 December: one defender next to a loose ball has already rolled in vain. Another one can get next to
    /// it with a full run of five hexes, and rolls too. One hex short of it that run would bring nothing.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void ASecondDefenderAlsoRunsNextToALooseBall([Values(1, -1)] int side)
    {
        HexCell At(int x, int z) => side < 0 ? board.Hex(x, z) : board.Hex(-x, x % 2 == 0 ? -z : -z - 1);
        var (passer, forward, first, second, last) = Line(side);
        (first.tackling, second.tackling, second.pace) = (3, 3, 5);
        board.Place(passer, At(5, -3));
        board.Place(forward, At(-2, -6));
        board.Place(first, At(-4, -6));
        board.Place(second, At(3, -8));
        board.Place(last, At(-8, 2));
        board.ball.PlaceAtCell(At(-3, -7));
        board.movement.isActivated = board.movement.isMovementPhaseDef = true;
        board.movement.isMovementPhaseAttack = false;
        Assert.That(TacticalBoard.Distance(second.GetCurrentHex(), board.ball.GetCurrentHex()), Is.EqualTo(6), "one hex too far to pick it up");
        MovementPhase(new QuickManager(null, 1), second);
        Assert.That(TacticalBoard.Distance(second.GetCurrentHex(), board.ball.GetCurrentHex()), Is.EqualTo(1));
    }

    /// <summary>
    /// From the match of 28 December: a pass into space, six hexes from a goalkeeper of pace 5 who has one free step. If the
    /// runner cannot reach the ball, that step is enough to pick it up. Against a faster runner the goalkeeper stays.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void TheFreeStepOfTheGoalkeeperCountsWhoReachesThePassFirst([Values(1, -1)] int side, [Values(6, 7)] int pace)
    {
        HexCell At(int x, int z) => side < 0 ? board.Hex(x, z) : board.Hex(-x, x % 2 == 0 ? -z : -z - 1);
        board.Board(side);
        var keeper = board.match.playerTokenManager.allTokens.First(t => t.IsGoalKeeper && t.isHomeTeam == board.defender.isHomeTeam);
        (keeper.pace, keeper.saving, board.attacker.pace) = (5, 6, pace);
        var target = At(-13, -8);
        board.Place(keeper, At(-15, -3));
        board.Place(board.attacker, At(-6, -10));
        board.Place(board.defender, board.Hex(0));
        board.ball.PlaceAtCell(At(-4, -9));
        (board.ground.isActivated, board.ground.currentTargetHex, board.keeper.isActivated) = (true, target, true);
        var stay = Stop();
        stay.actor = keeper;
        stay.manager = nameof(GoalKeeperManager);
        var steps = HexGridUtils.GetReachableHexes(board.grid, keeper.GetCurrentHex(), 1).reachableHexes.Where(hex => hex != keeper.GetCurrentHex())
            .Select(hex => new RoomActionCandidate { manager = nameof(GoalKeeperManager), actionType = RoomActionType.GoalkeeperSave,
                step = RoomDecisionStep.ChooseTarget, actor = keeper, targetHex = hex, isExecutableNow = true });
        var chosen = new QuickManager(null, 1).Choose(board.match, keeper.isHomeTeam, steps.Append(stay).ToList(), 1);
        if (pace == 7) Assert.That(chosen, Is.SameAs(stay));
        else Assert.That(TacticalBoard.Distance(chosen.targetHex, target), Is.EqualTo(5));
    }

    /// <summary>
    /// From the match of 28 December: the runner needs two movement phases to a long ball. The goalkeeper gets a free run first
    /// and is there after one, so the place that is closer to the runner is the wrong one.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void ALongBallIsNotGivenToAGoalkeeperWhoRunsTwice([Values(1, -1)] int side)
    {
        HexCell At(int x, int z) => side > 0 ? board.Hex(x, z) : board.Hex(-x, x % 2 == 0 ? -z : -z - 1);
        var (passer, runner, left, right, last) = Line(side);
        var keeper = Read().defendingKeeper.token;
        (keeper.pace, runner.pace) = (6, 4);
        board.Place(passer, At(-12, 0));
        board.ball.PlaceAtCell(passer.GetCurrentHex());
        board.Place(keeper, At(13, 5));
        board.Place(runner, At(-2, 3));
        board.Place(left, At(16, -4));
        board.Place(right, At(16, -9));
        board.Place(last, At(16, -7));
        HexCell swept = At(6, 8), open = At(6, -6);
        int To(PlayerToken token, HexCell hex) => TacticalBoard.Distance(token.GetCurrentHex(), hex);
        Assert.That(To(keeper, swept), Is.InRange(7, 12), "out of reach in one run, but not in two");
        Assert.That(To(keeper, open), Is.GreaterThan(12));
        Assert.That(To(runner, swept), Is.GreaterThan(runner.pace).And.LessThan(To(runner, open)));
        var chosen = new QuickManager(null, 1).Choose(board.match, passer.isHomeTeam, new[] { swept, open }.Select(hex => new RoomActionCandidate {
            manager = nameof(LongBallManager), actionType = RoomActionType.LongBall, step = RoomDecisionStep.ChooseTarget, targetHex = hex, isExecutableNow = true }).ToList(), 1);
        Assert.That(chosen.targetHex, Is.SameAs(open));
    }

    /// <summary>
    /// From the match of 28 December: the line was planned at 7 and the others had stepped up to 6. The full back who moves
    /// inside goes level with them, and not to the planned hex, where one player alone keeps the forward onside.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void TheLastOfTheFourGoesLevelWithTheOthers([Values(1, -1)] int side, [Values(2, 3)] int number)
    {
        var (_, forward, left, right, last) = Line(side);
        foreach (var token in board.match.playerTokenManager.allTokens.Where(t => t.isHomeTeam == forward.isHomeTeam && !t.IsGoalKeeper)) token.pace = 4;
        (left.jerseyNumber, right.jerseyNumber, last.jerseyNumber) = (4, 5, number);
        board.Place(forward, board.Hex(4 * side, 1));
        board.Place(left, board.Hex(6 * side, 2));
        board.Place(right, board.Hex(6 * side, -2));
        int wing = (number == 2 ? 6 : -6) * side;
        board.Place(last, board.Hex(8 * side, wing));
        Assert.That(MovedTo(last, null, board.Hex(7 * side, wing), board.Hex(6 * side, wing)), Is.SameAs(board.Hex(6 * side, wing)));
        var read = Read();
        var piece = read.Find(last);
        Assert.That(read.ShapeCost(piece, board.Hex(7 * side, wing)), Is.GreaterThan(read.ShapeCost(piece, board.Hex(6 * side, wing))));
    }

    /// <summary>
    /// From the match of 28 December: a long ball lands nine hexes from the goalkeeper, who may run five of them at once. If a
    /// forward gets there first, the goalkeeper goes between the ball and the goal. If nobody does, the goalkeeper goes for it.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void TheGoalkeeperUsesTheRunAtALongBall([Values(1, -1)] int side, [Values(true, false)] bool forwardIsThereFirst)
    {
        HexCell At(int x, int z) => side < 0 ? board.Hex(x, z) : board.Hex(-x, x % 2 == 0 ? -z : -z - 1);
        board.Board(side);
        var keeper = Read().defendingKeeper.token;
        (keeper.pace, board.attacker.pace) = (5, 6);
        var landing = At(-13, -7);
        board.Place(keeper, At(-15, 1));
        board.Place(board.attacker, forwardIsThereFirst ? At(-7, -6) : At(-3, -6));
        board.Place(board.defender, board.Hex(0));
        board.match.attackHasPossession = false;
        board.ball.PlaceAtCell(landing);
        (board.longBall.isActivated, board.longBall.isWaitingForDefLBMove) = (true, true);
        var stay = Stop();
        (stay.manager, stay.isForfeit) = (nameof(LongBallManager), true);
        // As the game lists them: the hexes do not say who runs.
        var listed = HexGridUtils.GetReachableHexes(board.grid, keeper.GetCurrentHex(), keeper.pace).reachableHexes
            .Where(hex => !hex.isAttackOccupied && !hex.isDefenseOccupied && !hex.isOutOfBounds)
            .Select(hex => new RoomActionCandidate { manager = nameof(LongBallManager), actionType = RoomActionType.SetupMove,
                step = RoomDecisionStep.ChooseTarget, targetHex = hex, isExecutableNow = true }).Prepend(stay).ToList();
        var chosen = new QuickManager(null, 1).Choose(board.match, keeper.isHomeTeam, listed, 1);
        Assert.That(chosen.targetHex, Is.Not.Null, "the run is used");
        int before = TacticalBoard.Distance(keeper.GetCurrentHex(), landing), after = TacticalBoard.Distance(chosen.targetHex, landing);
        Assert.That(after, Is.LessThan(before));
        if (!forwardIsThereFirst) Assert.That(after, Is.EqualTo(before - keeper.pace));
        else Assert.That(TacticalBoard.Distance(chosen.targetHex, At(-18, 0)), Is.LessThan(TacticalBoard.Distance(landing, At(-18, 0))), "goal side of the ball");
    }

    /// <summary>
    /// From the match of 28 December: with the ball at a centre back, the full back ran next to the goalkeeper. The goalkeeper
    /// is already the way back. The full back stays up and wide and takes a forward along.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void TheFullBackStaysUpWhenTheBallIsDeep([Values(1, -1)] int side, [Values(2, 3)] int number)
    {
        var (passer, forward, _, _, _) = Line(side);
        int wing = (number == 2 ? -1 : 1) * side;
        board.Place(passer, board.Hex(-10 * side, 0));
        board.ball.PlaceAtCell(passer.GetCurrentHex());
        forward.jerseyNumber = number;
        board.Place(forward, board.Hex(-10 * side, 8 * wing));
        var read = Read();
        var piece = read.Find(forward);
        float stays = read.ShapeCost(piece, board.Hex(-10 * side, 8 * wing));
        // The run back was worth .006 to the team.
        Assert.That(read.ShapeCost(piece, board.Hex(-14 * side, 5 * wing)), Is.GreaterThan(stays + .006f));
        Assert.That(read.ShapeCost(piece, board.Hex(-6 * side, 9 * wing)), Is.LessThanOrEqualTo(stays));
    }

    /// <summary>The defence does not follow a player who stands offside, and nobody can pass to one.</summary>
    [Test, Category("LiveMatch")]
    public void AForwardDoesNotWaitOffside([Values(1, -1)] int side, [Values(9, 11)] int number)
    {
        var (_, forward, _, _, last) = Line(side);
        board.Place(last, board.Hex(8 * side, -3));
        forward.jerseyNumber = number;
        board.Place(forward, board.Hex(6 * side, 1));
        var read = Read();
        var piece = read.Find(forward);
        Assert.That(piece.offside, Is.False);
        Assert.That(read.ShapeCost(piece, board.Hex(12 * side, 1)), Is.GreaterThan(read.ShapeCost(piece, board.Hex(8 * side, 1)) + .02f));
        Assert.That(MovedTo(forward, null, board.Hex(11 * side, 1), board.Hex(8 * side, 1)), Is.SameAs(board.Hex(8 * side, 1)));
    }

    // ---- Positions from the match of 28 December, with all 22 players ----

    // Shirt: pace, dribbling, tackling, heading, high pass, shooting, saving. H is the person's team, A The Gaffer's.
    private const string Squads = "H1:6,2,5,0,6,4,5 H2:6,4,2,1,5,4,0 H3:6,4,4,3,6,4,0 H4:4,2,6,4,5,2,0 H5:5,2,4,4,5,2,0 H6:4,2,3,5,4,4,0 "
        + "H7:4,6,1,3,5,4,0 H8:5,3,2,3,4,4,0 H9:4,2,1,4,4,6,0 H10:4,3,1,6,4,5,0 H11:6,2,2,2,4,5,0 A1:5,1,6,0,4,4,6 A2:6,1,3,5,4,1,0 "
        + "A3:6,2,4,4,4,3,0 A4:4,1,5,6,4,2,0 A5:4,2,6,6,3,2,0 A6:4,3,4,5,6,1,0 A7:5,4,3,3,5,4,0 A8:4,4,1,6,5,4,0 A9:4,3,1,5,5,5,0 "
        + "A10:4,5,2,4,5,5,0 A11:5,3,1,2,6,4,0";

    /// <summary>The whole board as it was. The Gaffer's team attacks to the right, or to the left with side -1.</summary>
    private Dictionary<string, PlayerToken> Match(int side, bool gafferAttacks, (int x, int z) ball, string places)
    {
        HexCell At(int x, int z) => side > 0 ? board.Hex(x, z) : board.Hex(-x, x % 2 == 0 ? -z : -z - 1);
        board.Board(-side);
        board.match.playerTokenManager.allTokens.Clear();
        foreach (var hex in board.grid.cells) { hex.occupyingToken = null; hex.isAttackOccupied = hex.isDefenseOccupied = false; }
        board.match.teamInAttack = gafferAttacks ? MatchManager.TeamInAttack.Away : MatchManager.TeamInAttack.Home;
        var players = new Dictionary<string, PlayerToken>();
        foreach (var entry in Squads.Split(' '))
        {
            var (shirt, numbers) = (entry.Split(':')[0], entry.Split(':')[1].Split(',').Select(int.Parse).ToArray());
            int number = int.Parse(shirt.Substring(1));
            var token = players[shirt] = board.Token(shirt, shirt[0] == 'H', number == 1, number);
            token.isAttacker = shirt[0] == 'A' == gafferAttacks;
            (token.pace, token.dribbling, token.tackling, token.heading) = (numbers[0], numbers[1], numbers[2], numbers[3]);
            (token.highPass, token.shooting, token.saving) = (numbers[4], numbers[5], numbers[6]);
        }
        foreach (var entry in places.Split(' '))
        {
            var at = entry.Split(':')[1].Split(',').Select(int.Parse).ToArray();
            board.Place(players[entry.Split(':')[0]], At(at[0], at[1]));
        }
        var ballHex = At(ball.x, ball.z);
        board.ball.PlaceAtCell(ballHex);
        board.match.attackHasPossession = ballHex.GetOccupyingToken() is { } holder && holder.isAttacker;
        if (board.match.attackHasPossession) board.match.SetLastToken(ballHex.GetOccupyingToken());
        return players;
    }

    /// <summary>[X] as the game offers it while players move: an answer to a question, and not a kind of action.</summary>
    private static RoomActionCandidate Stop()
    {
        var stop = Key("X", RoomActionType.Decline);
        stop.step = RoomDecisionStep.InterruptionChoice;
        return stop;
    }

    private RoomActionCandidate MoveOf(PlayerToken player) => new() { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement,
        step = RoomDecisionStep.ChooseActor, actor = player, targetToken = player, isExecutableNow = true };

    /// <summary>The best dribbler has the ball in midfield after a won header. A long ball only gives it away.</summary>
    [Test, Category("LiveMatch")]
    public void TheBestDribblerKeepsTheBallInMidfield([Values(1, -1)] int side)
    {
        Match(side, true, (-4, 0), "H1:14,0 H2:4,7 H3:6,-8 H4:6,-1 H5:6,3 H6:-1,0 H7:-4,7 H8:2,2 H9:-9,5 H10:-9,1 H11:-9,-1 A1:-16,0 A2:-8,-2 "
            + "A3:-4,6 A4:-8,2 A5:-6,-2 A6:-1,-3 A7:-2,-10 A8:-3,3 A9:5,5 A10:-4,0 A11:-2,11");
        var offered = new[] { Key("L", RoomActionType.LongBall), Key("M", RoomActionType.StartMovement), Key("F", RoomActionType.FirstTimePass) };
        Assert.That(new QuickManager(null, 1).Choose(board.match, false, offered, 1).key, Is.Not.EqualTo("L"));
        // This is what decided it in the match.
        var careless = new ManagerTactics { [Tactic.KeepBall] = ManagerTactics.Lowest };
        TestContext.WriteLine("without a value for the ball: " + new QuickManager(careless, 1).Choose(board.match, false, offered, 1).key);
    }

    /// <summary>From the notes on 28 December: a pass two hexes back that the passer then had to fetch.</summary>
    [Test, Category("LiveMatch")]
    public void NobodyPassesToAHexThatOnlyThePasserReachesFirst([Values(1, -1)] int side)
    {
        HexCell At(int x, int z) => side > 0 ? board.Hex(x, z) : board.Hex(-x, x % 2 == 0 ? -z : -z - 1);
        Match(side, true, (-4, 0), "H1:14,0 H2:4,7 H3:6,-8 H4:6,-1 H5:6,3 H6:4,0 H7:4,5 H8:2,-6 H9:-9,5 H10:9,1 H11:9,-1 A1:-16,0 A2:-8,-2 "
            + "A3:-4,6 A4:-8,2 A5:-9,-2 A6:-1,-9 A7:-2,-10 A8:-3,7 A9:5,5 A10:-4,0 A11:-2,11");
        RoomActionCandidate Pass(HexCell hex) => new() { manager = nameof(GroundBallManager), actionType = RoomActionType.GroundPass,
            step = RoomDecisionStep.ChooseTarget, targetHex = hex, targetToken = hex.GetOccupyingToken(), isExecutableNow = true };
        var fetched = At(-5, 0);
        var toFeet = board.match.playerTokenManager.allTokens.First(t => t.playerName == "A4").GetCurrentHex();
        Assert.That(new QuickManager(null, 1).Choose(board.match, false, new[] { Pass(fetched), Pass(toFeet) }, 1).targetHex, Is.SameAs(toFeet));
    }

    /// <summary>From the notes on 28 December: a fast forward on the halfway line ran five hexes back while the team attacked.</summary>
    [Test, Category("LiveMatch")]
    public void AForwardDoesNotRunBackWhileTheTeamAttacks([Values(1, -1)] int side)
    {
        // The match had the attack going to the left, so everything is turned round here.
        (int, int) Turned(int x, int z) => (-x, x % 2 == 0 ? -z : -z - 1);
        string Place(string shirt, int x, int z) => $"{shirt}:{Turned(x, z).Item1},{Turned(x, z).Item2}";
        var players = Match(side, true, Turned(6, 11), string.Join(" ", Place("A1", 15, 1), Place("A2", 10, 8), Place("A3", 10, -8), Place("A4", 10, -4),
            Place("A5", 10, 4), Place("A6", 6, 3), Place("A7", 6, 11), Place("A8", 0, 0), Place("A9", -8, 2), Place("A10", 2, 3), Place("A11", 4, -8),
            Place("H1", -16, 0), Place("H2", -10, -8), Place("H3", -10, 8), Place("H4", -10, 4), Place("H5", -10, -4), Place("H6", -3, -1),
            Place("H7", 1, -6), Place("H8", -4, 4), Place("H9", 3, 5), Place("H10", 3, -1), Place("H11", 0, 9)));
        players["A8"].pace = 6;
        board.movement.isActivated = board.movement.isMovementPhaseAttack = true;
        int before = players["A8"].GetCurrentHex().coordinates.x * side;
        MovementPhase(new QuickManager(null, 1), players["A8"]);
        Assert.That(players["A8"].GetCurrentHex().coordinates.x * side, Is.GreaterThanOrEqualTo(before - 1));
    }

    private RoomActionCandidate StepTo(HexCell hex, PlayerToken player) => new() { manager = nameof(MovementPhaseManager),
        actionType = RoomActionType.SetupMove, step = RoomDecisionStep.ChooseTarget, actor = player, targetHex = hex, isExecutableNow = true };

    /// <summary>
    /// From the notes on 28 December: a midfielder won the tackle, declined the free step and stayed shut in between two
    /// opponents. The step goes where a pass forward is open.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void TheFreeStepAfterATackleOpensAPass([Values(1, -1)] int side)
    {
        var players = Match(side, true, (-7, 5), "H1:14,1 H2:4,8 H3:5,-12 H4:3,-3 H5:6,1 H6:1,7 H7:-2,9 H8:-1,0 H9:-7,4 H10:-6,5 H11:4,-8 A1:-17,0 "
            + "A2:-10,-8 A3:-10,8 A4:-9,3 A5:-10,-4 A6:-3,-1 A7:1,-6 A8:-7,5 A9:7,7 A10:3,0 A11:0,11");
        var holder = players["A8"];
        board.movement.isActivated = board.movement.isWaitingForReposition = true;
        var steps = holder.GetCurrentHex().GetNeighbors(board.grid).Where(hex => hex != null && hex.GetOccupyingToken() == null)
            .Select(hex => StepTo(hex, holder)).Append(Stop()).ToList();
        steps[^1].isForfeit = true;
        var chosen = new QuickManager(null, 1).Choose(board.match, false, steps, 1).targetHex;
        Assert.That(chosen, Is.Not.Null);
        var read = Read();
        Assert.That(read.Openings(chosen), Is.GreaterThan(read.Openings(holder.GetCurrentHex())));
    }

    /// <summary>A long ball needs nine or more, and ten from one final third into the other. The Gaffer has to know its odds.</summary>
    [Test, Category("LiveMatch")]
    public void ALongBallFromOneFinalThirdIntoTheOtherIsHarder([Values(1, -1)] int side, [Values(3, 5, 6)] int highPass)
    {
        board.Board(side);
        HexCell deep = board.Hex(-14 * side), middle = board.Hex(0), high = board.Hex(12 * side);
        Assert.That(deep.isInFinalThird * high.isInFinalThird, Is.EqualTo(-1));
        // Every face is one in six. Half of the sixes are a star, which always arrives.
        float Chance(int needed) => Enumerable.Range(1, 5).Count(roll => roll + highPass >= needed) / 6f + (6 + highPass >= needed ? 1f / 6f : 1f / 12f);
        Assert.That(TacticalBoard.LongBallArrives(highPass, deep, high), Is.EqualTo(Chance(10)).Within(.001f));
        Assert.That(TacticalBoard.LongBallArrives(highPass, middle, high), Is.EqualTo(Chance(9)).Within(.001f));
    }

    private const string MurphyWonIt = "H1:15,-3 H2:8,7 H3:7,-8 H4:6,-2 H5:8,2 H6:4,4 H7:-1,8 H8:-4,-5 H9:-4,1 H10:-5,-3 H11:-1,-10 A1:-14,-2 A2:-5,-6 A3:-5,4 "
        + "A4:-5,-1 A5:-4,-4 A6:4,-8 A7:5,6 A8:1,-6 A9:1,0 A10:2,-3 A11:3,8";
    private const string AbrahamWonIt = "H1:14,0 H2:10,8 H3:4,-7 H4:2,-2 H5:3,1 H6:4,7 H7:-2,10 H8:-6,0 H9:-7,-5 H10:-9,5 H11:-7,-9 A1:-16,-2 A2:-7,-8 A3:-2,8 "
        + "A4:-5,4 A5:-5,1 A6:0,-2 A7:4,-8 A8:1,5 A9:10,3 A10:10,-2 A11:10,9";
    private const string YanevaWonIt = "H1:15,1 H2:-1,6 H3:3,-7 H4:6,-3 H5:10,4 H6:-3,2 H7:-8,10 H8:0,-4 H9:-8,1 H10:-8,5 H11:-3,-7 A1:-15,2 A2:-4,-6 A3:-1,8 "
        + "A4:-2,8 A5:-4,1 A6:0,1 A7:2,-9 A8:-8,9 A9:7,4 A10:9,0 A11:-3,6";

    /// <summary>
    /// The owner on 28 December: after a tackle nobody steps to a more advanced or safer hex. Three moments from matches where the
    /// winner stayed next to the beaten player, although a free hex was further forward and further from the next opponent.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void TheWinnerOfATackleTakesTheFreeStep([Values(1, -1)] int side, [Values(MurphyWonIt, AbrahamWonIt, YanevaWonIt)] string places)
    {
        var (winner, beaten, x, z) = places == MurphyWonIt ? ("A5", "H8", -4, -4) : places == AbrahamWonIt ? ("A2", "H11", -7, -8) : ("A8", "H7", -8, 9);
        var players = Match(side, true, (x, z), places);
        PlayerToken won = players[winner], lost = players[beaten];
        board.movement.isActivated = board.movement.isWaitingForReposition = true;
        (board.movement.repositionWinner, board.movement.repositionLoser) = (won, lost);
        typeof(MovementPhaseManager).GetField("isSuccessfulTackleRepositionPending", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .SetValue(board.movement, true);
        var steps = lost.GetCurrentHex().GetNeighbors(board.grid).Where(hex => hex != null && !hex.isOutOfBounds && hex.GetOccupyingToken() == null)
            .Select(hex => StepTo(hex, won)).Append(Stop()).ToList();
        steps[^1].isForfeit = true;
        int Clear(HexCell hex) => players.Values.Where(t => t.isHomeTeam && t != lost).Min(t => TacticalBoard.Distance(t.GetCurrentHex(), hex));
        var from = won.GetCurrentHex();
        var chosen = new QuickManager(null, 1).Choose(board.match, false, steps, 1).targetHex;
        Assert.That(chosen, Is.Not.Null, "the winner takes the free step");
        Assert.That(chosen.coordinates.x * side > x || Clear(chosen) > Clear(from), Is.True, $"further forward or safer: {from.coordinates} to {chosen.coordinates}");
        Assert.That(Clear(chosen), Is.GreaterThan(1), "nobody gets a steal");
    }

    /// <summary>
    /// Rule confirmed on 28 December: whoever stays after a won tackle keeps the ball, and a step next to another opponent
    /// gives that opponent a steal. The same step is right when that opponent is not there.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void TheFreeStepStaysAwayFromAStrongTackler([Values(1, -1)] int side, [Values(true, false)] bool guarded)
    {
        HexCell At(int x, int z) => side > 0 ? board.Hex(x, z) : board.Hex(-x, x % 2 == 0 ? -z : -z - 1);
        var players = Match(side, true, (-7, 5), "H1:14,1 H2:4,8 H3:5,-12 H4:3,-3 H5:6,1 H6:1,7 H7:-2,9 H8:-1,0 H9:-7,4 H10:-6,5 H11:" + (guarded ? "-9,4" : "4,-8")
            + " A1:-17,0 A2:-10,-8 A3:-10,8 A4:-10,1 A5:-10,-4 A6:-3,-1 A7:1,-6 A8:-7,5 A9:7,7 A10:3,0 A11:0,11");
        players["H11"].tackling = 6;
        board.movement.isActivated = board.movement.isWaitingForReposition = true;
        (board.movement.repositionWinner, board.movement.repositionLoser) = (players["A8"], players["H9"]);
        var step = At(-8, 4);
        Assert.That(TacticalBoard.Distance(step, players["H11"].GetCurrentHex()) == 1, Is.EqualTo(guarded));
        var stay = Stop();
        stay.isForfeit = true;
        var chosen = new QuickManager(null, 1).Choose(board.match, false, new[] { StepTo(step, players["A8"]), stay }, 1);
        Assert.That(chosen.targetHex, guarded ? Is.Null : (NUnit.Framework.Constraints.IResolveConstraint)Is.SameAs(step));
    }

    /// <summary>The owner's rule of 29 December: whoever nutmegs somebody on the goal line may step into the goal, and that scores.</summary>
    [Test, Category("LiveMatch")]
    public void ANutmegOnTheGoalLineEndsInTheGoal([Values(1, -1)] int side, [Values("H1", "H9")] string victim)
    {
        HexCell At(int x, int z) => side > 0 ? board.Hex(x, z) : board.Hex(-x, x % 2 == 0 ? -z : -z - 1);
        var players = Match(side, true, (17, 3), (victim == "H1" ? "H1:18,3 H9:-7,4" : "H1:16,0 H9:18,3") + " H2:4,8 H3:5,-12 H4:3,-3 H5:6,1 H6:1,7 H7:-2,9 "
            + "H8:-1,0 H10:-6,5 H11:4,-8 A1:-17,0 A2:-10,-8 A3:-10,8 A4:-10,1 A5:-10,-4 A6:-3,-1 A7:1,-6 A8:17,3 A9:7,7 A10:3,0 A11:0,11");
        board.movement.isActivated = board.movement.isWaitingForReposition = board.movement.isNutmegInProgress = true;
        (board.movement.repositionWinner, board.movement.repositionLoser) = (players["A8"], players[victim]);
        var steps = new[] { At(18, 2), At(19, 2), At(19, 3) }.Select(hex => StepTo(hex, players["A8"])).ToList();
        var chosen = new QuickManager(null, 1).Choose(board.match, false, steps, 1).targetHex;
        Assert.That(chosen.isInGoal, Is.EqualTo(side), $"went to {chosen.coordinates}");
    }

    /// <summary>
    /// From the notes on 28 December: a foul in the opposing half, one weak tackler in reach and a team-mate near the box. In
    /// the own half between tacklers the free kick is right.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void TheAttackPlaysOnAfterAFoulWhenNobodyCanTackle([Values(1, -1)] int side, [Values(true, false)] bool free)
    {
        var players = Match(side, true, free ? (5, 4) : (-7, 5), "H1:14,1 H2:4,8 H3:5,-12 H4:3,-3 H5:" + (free ? "5,3" : "-8,4") + " H6:1,7 H7:-2,9 H8:-1,0 H9:-7,4 "
            + "H10:-6,5 H11:-1,-6 A1:-17,0 A2:-10,-8 A3:-10,8 A4:-9,3 A5:-10,-4 A6:-3,-2 A7:6,-6 A8:-1,4 A9:6,6 A10:" + (free ? "5,4" : "-7,5") + " A11:0,11");
        // The one who made the foul is out of it.
        foreach (var token in players.Values.Where(t => t.isHomeTeam)) token.tackling = free ? 1 : 6;
        var foul = Key("F", RoomActionType.Foul);
        var advantage = Key("A", RoomActionType.FoulAdvantage);
        Assert.That(new QuickManager(null, 1).Choose(board.match, false, new[] { foul, advantage }, 1).key, Is.EqualTo(free ? "A" : "F"));
    }

    /// <summary>
    /// A foul in front of the box, with two strong tacklers near who have already moved in this phase. In 53 of 97 such fouls nobody
    /// was left who could tackle, and the attack still took the free kick.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void AfterAFoulOnlyDefendersWhoCanStillMoveCount([Values(1, -1)] int side, [Values(true, false)] bool moved)
    {
        var players = Match(side, true, (9, 4), "H1:15,1 H2:8,8 H3:5,-12 H4:3,-3 H5:9,2 H6:1,7 H7:-2,9 H8:-1,0 H9:-7,4 "
            + "H10:-6,5 H11:-1,-6 A1:-17,0 A2:-10,-8 A3:-10,8 A4:-9,3 A5:-10,-4 A6:-3,-2 A7:6,-6 A8:-1,4 A9:6,6 A10:9,4 A11:0,11");
        foreach (var token in players.Values.Where(t => t.isHomeTeam)) token.tackling = 6;
        board.movement.isActivated = board.movement.isMovementPhaseDef = true;
        board.movement.movedTokens.Clear();
        if (moved) board.movement.movedTokens.AddRange(new[] { "H2", "H4", "H5", "H6", "H8" }.Select(shirt => players[shirt]));
        var foul = Key("F", RoomActionType.Foul);
        var advantage = Key("A", RoomActionType.FoulAdvantage);
        Assert.That(new QuickManager(null, 1).Choose(board.match, false, new[] { foul, advantage }, 1).key, Is.EqualTo(moved ? "A" : "F"));
    }

    /// <summary>From the notes on 28 December: a high pass to a good header with nobody near him brings nothing, even if he wins it.</summary>
    [Test, Category("LiveMatch")]
    public void AHighPassNeedsSomebodyForTheNextBall([Values(1, -1)] int side)
    {
        HexCell At(int x, int z) => side > 0 ? board.Hex(x, z) : board.Hex(-x, x % 2 == 0 ? -z : -z - 1);
        var players = Match(side, true, (-6, 0), "H1:16,0 H2:12,-10 H3:12,-9 H4:12,9 H5:12,10 H6:-9,-9 H7:-9,-8 H8:-9,8 H9:-9,9 H10:-12,9 H11:-12,-9 A1:-16,0 "
            + "A2:-14,-9 A3:-14,9 A4:-14,3 A5:-14,-3 A6:-6,0 A7:-14,6 A8:5,-8 A9:5,8 A10:2,5 A11:-14,-6");
        (players["A8"].heading, players["A9"].heading) = (5, 5);
        RoomActionCandidate High(string shirt) => new() { manager = nameof(HighPassManager), actionType = RoomActionType.HighPass,
            step = RoomDecisionStep.ChooseTarget, targetHex = players[shirt].GetCurrentHex(), targetToken = players[shirt], isExecutableNow = true };
        Assert.That(new QuickManager(null, 1).Choose(board.match, false, new[] { High("A8"), High("A9") }, 1).targetToken, Is.SameAs(players["A9"]));
    }

    /// <summary>
    /// From the matches on 28 December: half the high passes were lost to a defender who ran three hexes while the ball was in
    /// the air and then jumped. Five hexes away is near enough for that.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void AHighPassGoesWhereNoDefenderCanRunAndJump([Values(1, -1)] int side)
    {
        // Both have somebody free for the next ball. The one further forward has a defender five hexes away.
        var players = Match(side, true, (-6, 0), "H1:16,0 H2:10,8 H3:12,-8 H4:14,3 H5:14,-3 H6:-9,-9 H7:-9,-8 H8:-9,8 H9:-9,9 H10:-12,9 H11:-12,-9 A1:-16,0 "
            + "A2:-14,-9 A3:-14,9 A4:5,5 A5:2,-5 A6:-6,0 A7:-14,6 A8:5,8 A9:2,-8 A10:-14,3 A11:-14,-6");
        foreach (var token in players.Values) token.heading = 4;
        int Away(string rival, string shirt) => TacticalBoard.Distance(players[rival].GetCurrentHex(), players[shirt].GetCurrentHex());
        Assert.That(Away("H2", "A8"), Is.EqualTo(5));
        Assert.That(players.Where(p => p.Key[0] == 'H').Min(p => Away(p.Key, "A9")), Is.GreaterThan(5));
        RoomActionCandidate High(string shirt) => new() { manager = nameof(HighPassManager), actionType = RoomActionType.HighPass,
            step = RoomDecisionStep.ChooseTarget, targetHex = players[shirt].GetCurrentHex(), targetToken = players[shirt], isExecutableNow = true };
        Assert.That(new QuickManager(null, 1).Choose(board.match, false, new[] { High("A8"), High("A9") }, 1).targetToken, Is.SameAs(players["A9"]));
    }

    /// <summary>
    /// From the notes on 28 December: shut in at the corner of the own half, with a defender free five hexes away, the ball went
    /// long to nobody. "To what end?"
    /// </summary>
    [Test, Category("LiveMatch")]
    public void WhoIsShutInFindsTheFreeDefenderAndNotALongBall([Values(1, -1)] int side)
    {
        Match(side, true, (-13, 12), "A1:-17,2 A2:-6,-6 A3:-11,8 A4:-5,1 A5:-10,1 A6:4,3 A7:0,-1 A8:-13,12 A9:4,11 A10:2,6 A11:-5,11 "
            + "H1:14,2 H2:5,12 H3:6,-4 H4:6,0 H5:6,8 H6:1,3 H7:-8,12 H8:0,0 H9:-13,3 H10:-13,7 H11:1,-6");
        var offered = new[] { Key("M", RoomActionType.StartMovement), Key("P", RoomActionType.GroundPass), Key("C", RoomActionType.HighPass),
            Key("L", RoomActionType.LongBall) };
        Assert.That(new QuickManager(null, 1).Choose(board.match, false, offered, 1).actionType,
            Is.EqualTo(RoomActionType.StartMovement).Or.EqualTo(RoomActionType.GroundPass));
    }

    /// <summary>
    /// From the matches on 28 December: three times the same pass after the kick-off went next to a tackler, who won the ball.
    /// Somebody nobody can reach is the better receiver.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void APassGoesToWhoeverKeepsTheBall([Values(1, -1)] int side)
    {
        HexCell At(int x, int z) => side > 0 ? board.Hex(x, z) : board.Hex(-x, x % 2 == 0 ? -z : -z - 1);
        var players = Match(side, true, (-4, -2), "A1:-16,0 A2:-8,-8 A3:-5,8 A4:-8,3 A5:-8,-3 A6:0,-4 A7:2,-10 A8:-1,1 A9:5,2 A10:-4,-2 A11:-1,7 "
            + "H1:16,0 H2:6,6 H3:6,-6 H4:5,-2 H5:5,1 H6:4,4 H7:4,8 H8:4,-4 H9:2,3 H10:-2,-1 H11:4,-8");
        RoomActionCandidate Pass(HexCell hex) => new() { manager = nameof(GroundBallManager), actionType = RoomActionType.GroundPass,
            step = RoomDecisionStep.ChooseTarget, targetHex = hex, targetToken = hex.GetOccupyingToken(), isExecutableNow = true };
        // Good things could follow from there: a good shot against a weak goalkeeper.
        (players["A7"].shooting, players["H1"].saving) = (6, 1);
        var nextToTheTackler = At(7, -8);
        var safe = players["A5"].GetCurrentHex();
        Assert.That(Read().TackleRisk(players["A7"], nextToTheTackler), Is.GreaterThan(.5f));
        Assert.That(new QuickManager(null, 1).Choose(board.match, false, new[] { Pass(nextToTheTackler), Pass(safe) }, 1).targetHex, Is.SameAs(safe));
    }

    private static RoomActionCandidate PassTo(HexCell hex) => new() { manager = nameof(GroundBallManager), actionType = RoomActionType.GroundPass,
        step = RoomDecisionStep.ChooseTarget, targetHex = hex, targetToken = hex.GetOccupyingToken(), isExecutableNow = true };

    /// <summary>
    /// The owner's rule of 28 December: a pass counts for the whole attack, so the chance that it arrives, times the chance to
    /// keep the ball, times the chance to score. The same risky pass is right with an open shot behind it and wrong without.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void ARiskyPassIsRightWhenAGreatChanceIsBehindIt([Values(1, -1)] int side, [Values(true, false)] bool chance)
    {
        var players = Match(side, true, chance ? (6, -2) : (-4, -2), "A1:-16,0 A2:-8,-8 A3:-5,8 A4:-8,3 A5:" + (chance ? "2,-3" : "-8,-3") + " A6:-9,-4 A7:" + (chance ? "15,-2" : "5,-8")
            + " A8:-10,1 A9:-9,2 A10:" + (chance ? "6,-2" : "-4,-2") + " A11:-10,7 H1:17,0 H2:12,6 H3:" + (chance ? "15,-4" : "4,-6") + " H4:" + (chance ? "10,-1" : "5,-2")
            + " H5:16,3 H6:4,4 H7:4,8 H8:" + (chance ? "10,-6" : "4,-4") + (chance ? " H9:-12,3 H10:-12,-1" : " H9:3,4 H10:4,0") + " H11:" + (chance ? "4,-8" : "2,-8"));
        AllowShots();
        // Without the chance: far from goal, a poor finisher and dribbler, and a good goalkeeper.
        (players["A7"].shooting, players["H1"].saving) = chance ? (6, 1) : (1, 6);
        if (!chance) players["A7"].dribbling = 1;
        var risky = players["A7"].GetCurrentHex();
        var safe = players["A5"].GetCurrentHex();
        var read = Read();
        Assert.That(read.IsOffside(risky), Is.False);
        Assert.That(read.PassChance(risky), Is.InRange(.5f, .95f), "a defender may cut it out");
        Assert.That(read.TackleRisk(players["A7"], risky), Is.GreaterThan(.5f), "and tacklers are near");
        // Who has an open shot takes it before the tackle. Everybody else has to keep the ball first.
        float Whole(PlayerToken player, HexCell hex) => read.PassChance(hex)
            * System.Math.Max(read.OpenShot(player, hex), (1f - read.Tackled(player, hex)) * read.PlanFrom(player, hex));
        float whole = Whole(players["A7"], risky), sure = Whole(players["A5"], safe);
        if (!chance) Assert.That(read.Tackled(players["A5"], safe), Is.LessThan(.05f), "the other pass is safe");
        Assert.That(whole, chance ? Is.GreaterThan(sure) : Is.LessThan(sure), "the pass, keeping the ball and what follows, multiplied");
        Assert.That(new QuickManager(null, 1).Choose(board.match, false, new[] { PassTo(risky), PassTo(safe) }, 1).targetHex, Is.SameAs(chance ? risky : safe));
    }

    /// <summary>
    /// The attack moves before the defence. Two receivers have the same two tacklers in reach, but one of them can run away
    /// from both and the other has one on each side.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void TheBetterReceiverIsTheOneWhoCanRunAwayFromTheTackle([Values(1, -1)] int side)
    {
        var players = Match(side, true, (-6, 0), "A1:-16,0 A2:-14,-9 A3:-14,9 A4:-14,3 A5:-14,-3 A6:-6,0 A7:-15,6 A8:-2,8 A9:-2,-8 A10:-15,3 A11:-15,-6 "
            + "H1:17,0 H2:2,8 H3:2,7 H4:2,-8 H5:-6,-8 H6:14,3 H7:14,-3 H8:14,6 H9:14,-6 H10:13,0 H11:14,1");
        foreach (var token in players.Values) (token.pace, token.dribbling, token.tackling, token.shooting) = (token.isHomeTeam ? 6 : 4, 3, 4, 3);
        var (free, shutIn) = (players["A8"], players["A9"]);
        var read = Read();
        Assert.That(read.TackleRisk(free, free.GetCurrentHex()), Is.EqualTo(read.TackleRisk(shutIn, shutIn.GetCurrentHex())).Within(.001f).And.GreaterThan(.3f));
        Assert.That(new QuickManager(null, 1).Choose(board.match, false, new[] { PassTo(shutIn.GetCurrentHex()), PassTo(free.GetCurrentHex()) }, 1).targetHex,
            Is.SameAs(free.GetCurrentHex()));
    }

    /// <summary>From the notes on 28 December: a forward waited offside for a free kick.</summary>
    [Test, Category("LiveMatch")]
    public void NobodyWaitsOffsideForAFreeKick([Values(1, -1)] int side)
    {
        HexCell At(int x, int z) => side > 0 ? board.Hex(x, z) : board.Hex(-x, x % 2 == 0 ? -z : -z - 1);
        var players = Match(side, true, (3, 0), "H1:17,0 H2:8,-8 H3:8,8 H4:8,4 H5:8,-4 H6:6,2 H7:6,-2 H8:6,6 H9:2,5 H10:2,-5 H11:0,0 A1:-16,0 "
            + "A2:-6,-8 A3:-6,8 A4:-9,3 A5:-9,-3 A6:-2,0 A7:3,-8 A8:3,0 A9:12,2 A10:7,1 A11:3,8");
        board.match.freeKickManager.isActivated = true;
        board.match.currentState = MatchManager.GameState.FreeKickAtt1;
        Assert.That(Read().IsOffside(players["A9"].GetCurrentHex()), Is.True);
        Assert.That(MovedTo(players["A9"], null, At(13, 1), At(11, 1), At(7, 3)), Is.SameAs(At(7, 3)));
    }

    private static string TurnedSquads(string places) => string.Join(" ", places.Split(' ').Select(place =>
    {
        var parts = place.Split(':');
        var at = parts[1].Split(',').Select(int.Parse).ToArray();
        return $"{parts[0]}:{-at[0]},{(at[0] % 2 == 0 ? -at[1] : -at[1] - 1)}";
    }));

    /// <summary>
    /// From the notes on 28 December: the taker of a free kick waits next to the ball. The taker cannot be played to, so a
    /// defender on the far side of the ball marks nobody. A team-mate a few hexes away is free.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void NobodyMarksTheTakerOfAFreeKick([Values(1, -1)] int side)
    {
        var players = Match(side, true, (9, 8), TurnedSquads("A1:14,-1 A2:4,8 A3:2,-7 A4:3,-3 A5:7,3 A6:2,1 A7:-2,9 A8:-9,-5 A9:-8,-8 A10:-2,3 A11:-13,-5 "
            + "H1:-17,-2 H2:-9,-12 H3:2,10 H4:-9,3 H5:-8,-6 H6:-2,-1 H7:0,-7 H8:-1,4 H9:9,-1 H10:5,4 H11:6,7"));
        board.match.freeKickManager.isActivated = true;
        board.match.currentState = MatchManager.GameState.FreeKickDef1;
        Assert.That(TacticalBoard.Distance(players["A9"].GetCurrentHex(), board.ball.GetCurrentHex()), Is.EqualTo(1), "the taker");
        // Every hex that the game offers: anywhere on the pitch, but not within two hexes of the ball.
        var ballHex = board.ball.GetCurrentHex();
        var offered = board.grid.cells.Cast<HexCell>().Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.GetOccupyingToken() == null
            && TacticalBoard.Distance(hex, ballHex) is > 2 and <= 15).ToArray();
        var chosen = MovedTo(players["H10"], null, offered);
        TestContext.WriteLine($"chosen {chosen.coordinates}");
        Assert.That(chosen.coordinates.x * side >= ballHex.coordinates.x * side || TacticalBoard.Distance(chosen, ballHex) > 4, Is.True, $"chosen {chosen.coordinates}");
    }

    /// <summary>From the notes on 28 December: a winger who got to a free ball ran two hexes with it and ended level with where it lay.</summary>
    [Test, Category("LiveMatch")]
    public void ARunWithTheBallGoesForwardWhenTheWayIsFree([Values(1, -1)] int side)
    {
        var players = Match(side, true, (9, 9), TurnedSquads("A1:14,-1 A2:4,8 A3:2,-7 A4:3,-3 A5:13,6 A6:2,1 A7:-2,9 A8:-4,-3 A9:-2,1 A10:2,5 A11:-9,-10 "
            + "H1:-17,-2 H2:-5,-5 H3:2,10 H4:-9,3 H5:1,-2 H6:-2,-1 H7:0,-7 H8:-1,4 H9:15,-1 H10:5,4 H11:12,7"));
        var runner = players["A11"];
        (runner.dribbling, runner.shooting, runner.tackling) = (3, 5, 2);
        board.movement.isActivated = board.movement.isMovementPhaseAttack = board.movement.isDribblerRunning = true;
        var manager = new QuickManager(null, 1);
        int before = runner.GetCurrentHex().coordinates.x * side;
        for (int pace = 2; pace > 0; pace--)
        {
            board.movement.remainingDribblerPace = pace;
            var stop = Stop();
            stop.isForfeit = true;
            var steps = runner.GetCurrentHex().GetNeighbors(board.grid).Where(hex => hex != null && !hex.isOutOfBounds && hex.GetOccupyingToken() == null)
                .Select(hex => new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement,
                    step = RoomDecisionStep.ChooseTarget, actor = runner, targetHex = hex, isExecutableNow = true }).Append(stop).ToList();
            var to = manager.Choose(board.match, false, steps, pace).targetHex;
            TestContext.WriteLine($"{runner.GetCurrentHex().coordinates} to {(to == null ? "stop" : to.coordinates.ToString())}");
            if (to == null) break;
            board.Place(runner, to);
            board.ball.PlaceAtCell(to);
        }
        Assert.That(runner.GetCurrentHex().coordinates.x * side, Is.GreaterThanOrEqualTo(before + 2));
    }

    /// <summary>
    /// Four moments from matches: a defender on the ball stood still, or took a step that did not help, and was tackled in front
    /// of the own goal. One step alone does not get out of the tackler's reach, but the whole run does.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void InTheOwnHalfAPlayerRunsOutOfReachOfTheTacklers([Values(1, -1)] int side, [Values(0, 1, 2, 3)] int moment)
    {
        var (x, z, who, dribbling, places, tacklers) = new[]
        {
            (-8, -9, "A2", 1, "A1:-10,-9 A2:-8,-9 A3:-6,8 A4:-6,3 A5:-6,-3 A6:0,-6 A7:7,-10 A8:1,-1 A9:3,-4 A10:2,-11 A11:4,6 "
                + "H1:14,-2 H2:5,6 H3:3,-9 H4:4,-4 H5:5,-2 H6:6,4 H7:3,9 H8:-1,-5 H9:-7,-7 H10:-8,0 H11:-3,-13", "H9:5 H11:4 H8:5 H10:4"),
            (-7, -8, "A2", 1, "A1:-16,-1 A2:-7,-8 A3:-7,4 A4:-8,1 A5:-7,-4 A6:1,-6 A7:2,-11 A8:1,-1 A9:6,3 A10:5,-4 A11:2,7 "
                + "H1:14,0 H2:4,7 H3:6,-7 H4:2,-7 H5:6,-1 H6:0,3 H7:-5,6 H8:-2,-3 H9:-8,-4 H10:-10,3 H11:1,-10", "H8:5 H9:5 H10:4 H11:5"),
            (-11, -7, "A5", 1, "A1:-13,-1 A2:-7,-13 A3:-6,8 A4:-10,1 A5:-11,-7 A6:-3,-5 A7:4,-10 A8:-1,-1 A9:4,0 A10:1,-6 A11:5,6 "
                + "H1:14,-1 H2:5,1 H3:3,-10 H4:4,-7 H5:6,-1 H6:2,2 H7:-2,7 H8:0,-6 H9:-6,-9 H10:-5,0 H11:-3,-13", "H9:5 H8:5 H10:4 H11:4"),
            (-10, 2, "A5", 4, "A1:-18,2 A2:-7,-8 A3:-18,9 A4:-6,4 A5:-10,2 A6:-2,-1 A7:2,-7 A8:-5,9 A9:6,5 A10:5,0 A11:1,10 "
                + "H1:14,1 H2:6,8 H3:5,-5 H4:6,-1 H5:6,4 H6:3,5 H7:-5,8 H8:2,-1 H9:-7,0 H10:-14,9 H11:-3,-7", "H7:4 H9:4 H10:4 H11:5")
        }[moment];
        var players = Match(side, true, (x, z), places);
        var runner = players[who];
        (runner.dribbling, runner.pace) = (dribbling, 5);
        foreach (var pair in tacklers.Split(' ')) players[pair.Split(':')[0]].pace = int.Parse(pair.Split(':')[1]);
        board.movement.isActivated = board.movement.isMovementPhaseAttack = board.movement.isDribblerRunning = true;
        float before = Read().TackleRisk(runner, runner.GetCurrentHex());
        Assert.That(before, Is.GreaterThan(0f), "somebody can tackle");
        var manager = new QuickManager(null, 1);
        for (int pace = 5; pace > 0; pace--)
        {
            board.movement.remainingDribblerPace = pace;
            var stop = Stop();
            stop.isForfeit = true;
            var steps = runner.GetCurrentHex().GetNeighbors(board.grid).Where(hex => hex != null && !hex.isOutOfBounds && hex.GetOccupyingToken() == null)
                .Select(hex => new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement,
                    step = RoomDecisionStep.ChooseTarget, actor = runner, targetHex = hex, isExecutableNow = true }).Append(stop).ToList();
            var to = manager.Choose(board.match, false, steps, pace).targetHex;
            TestContext.WriteLine($"{runner.GetCurrentHex().coordinates} to {(to == null ? "stop" : to.coordinates.ToString())}, tackled {Read().TackleRisk(runner, runner.GetCurrentHex()):0.00}");
            if (to == null) break;
            Assert.That(Read().DribbleDanger(to), Is.EqualTo(0f), "not past a defender");
            board.Place(runner, to);
            board.ball.PlaceAtCell(to);
        }
        Assert.That(Read().TackleRisk(runner, runner.GetCurrentHex()), Is.EqualTo(0f));
    }

    /// <summary>
    /// Four goals from matches. The goalkeeper ran out of the box and tackled with the feet, which counts as tackling 0, and the
    /// goal stood empty. The first number is where the goalkeeper stood before, the second where the tackle was.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void TheGoalkeeperDoesNotLeaveTheBoxToTackle([Values(1, -1)] int side, [Values(0, 1, 2, 3)] int moment, [Values(true, false)] bool alreadyThere)
    {
        var (ball, home, there, places) = new[]
        {
            ((10, 7), "14,2", "10,6", "A1:-16,0 A2:-6,-11 A3:-3,9 A4:-8,5 A5:-5,-4 A6:1,0 A7:-2,-7 A8:1,5 A9:8,4 A10:7,-3 A11:10,7 "
                + "H2:5,11 H3:5,-6 H4:5,-1 H5:-1,8 H6:2,3 H7:-3,6 H8:-1,0 H9:-7,5 H10:-8,3 H11:-7,-7"),
            ((10, 2), "16,-2", "10,1", "A1:-14,0 A2:-2,-10 A3:-3,4 A4:-2,-1 A5:-3,-7 A6:1,-6 A8:8,7 A9:10,-2 A10:10,2 A11:10,4 A7:10,-6 "
                + "H2:5,4 H3:7,-6 H4:3,-7 H5:6,-2 H6:4,-4 H7:2,2 H8:2,-8 H9:2,-7 H10:1,-2 H11:2,-10"),
            ((10, -2), "14,-2", "10,-1", "A1:-14,0 A2:-4,-11 A3:-6,6 A4:-5,1 A5:-6,-7 A6:2,-4 A7:0,-8 A8:10,-2 A9:10,2 A10:10,-6 A11:10,5 "
                + "H2:4,2 H3:1,-6 H4:4,-8 H5:3,-2 H6:0,4 H7:0,9 H8:-2,-10 H9:-2,-6 H10:1,-4 H11:2,-10"),
            ((11, -7), "14,-1", "12,-6", "A1:-17,-1 A2:-2,-12 A3:-6,10 A4:-11,7 A5:-8,-2 A6:11,-2 A7:1,-8 A8:2,5 A9:9,3 A10:11,-7 A11:-2,11 "
                + "H2:2,11 H3:11,-6 H4:6,-3 H5:8,3 H6:-5,2 H7:-8,9 H8:1,-6 H9:-8,-5 H10:-8,1 H11:-3,-11")
        }[moment];
        var players = Match(side, true, ball, $"{places} H1:{(alreadyThere ? there : home)}");
        var keeper = players["H1"];
        // The game starts a goalkeeper's tackling at the saving.
        (keeper.pace, keeper.saving, keeper.tackling) = (6, 5, 5);
        var holder = board.ball.GetCurrentHex().GetOccupyingToken();
        (holder.dribbling, holder.shooting) = moment is 1 or 3 ? (6, 4) : (3, 4);
        board.movement.isActivated = board.movement.isMovementPhaseDef = true;
        board.movement.isMovementPhaseAttack = false;
        if (alreadyThere)
        {
            board.movement.selectedDefender = keeper;
            Assert.That(TacticalBoard.Distance(keeper.GetCurrentHex(), board.ball.GetCurrentHex()), Is.EqualTo(1));
            var tackle = Key("T", RoomActionType.Tackle);
            var stay = Key("N", RoomActionType.Tackle);
            stay.isForfeit = true;
            Assert.That(new QuickManager(null, 1).Choose(board.match, true, new List<RoomActionCandidate> { tackle, stay }, 1), Is.SameAs(stay));
            return;
        }
        MovementPhase(new QuickManager(null, 1), keeper);
        TestContext.WriteLine($"to {keeper.GetCurrentHex().coordinates}");
        Assert.That(TacticalBoard.Distance(keeper.GetCurrentHex(), board.ball.GetCurrentHex()), Is.GreaterThan(1));
    }

    /// <summary>In the own penalty box the goalkeeper's hands count, so a tackle there is as good as the saving.</summary>
    [Test, Category("LiveMatch")]
    public void TheGoalkeeperStillTacklesInTheOwnBox([Values(1, -1)] int side)
    {
        var players = Match(side, true, (14, 2), "A1:-16,0 A2:-6,-11 A3:-3,9 A4:-8,5 A5:-5,-4 A6:1,0 A7:-2,-7 A8:1,5 A9:8,4 A10:14,2 A11:10,7 H1:15,1 "
            + "H2:5,11 H3:5,-6 H4:5,-1 H5:-1,8 H6:2,3 H7:-3,6 H8:-1,0 H9:-7,5 H10:-8,3 H11:-7,-7");
        var keeper = players["H1"];
        (keeper.saving, keeper.tackling) = (6, 6);
        players["A10"].dribbling = 1;
        board.movement.isActivated = board.movement.isMovementPhaseDef = true;
        board.movement.selectedDefender = keeper;
        Assert.That(TacticalBoard.Distance(keeper.GetCurrentHex(), board.ball.GetCurrentHex()), Is.EqualTo(1));
        Assert.That(board.ball.GetCurrentHex().isInPenaltyBox, Is.Not.EqualTo(0));
        var tackle = Key("T", RoomActionType.Tackle);
        var stay = Key("N", RoomActionType.Tackle);
        stay.isForfeit = true;
        Assert.That(new QuickManager(null, 1).Choose(board.match, true, new List<RoomActionCandidate> { tackle, stay }, 1), Is.SameAs(tackle));
    }

    /// <summary>
    /// Four moments from matches: the ball is in front of the box and nobody but the goalkeeper stands behind it. The five moves
    /// went to other attackers, and the player on the ball ran on alone for a snapshot. With nobody in the way half of such
    /// moments ended in a shot, and with one or more a fifth.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void DefendersGetBackBetweenTheBallAndTheGoal([Values(1, -1)] int side, [Values(0, 1, 2, 3)] int moment)
    {
        var (ball, places, paces) = new[]
        {
            ((7, 8), "A1:-16,0 A2:-6,-6 A3:-3,9 A4:-7,5 A5:-9,-4 A6:-2,-4 A7:6,-7 A8:7,5 A9:7,4 A10:7,1 A11:7,8 H1:14,0 H2:6,9 H3:7,-9 H4:7,-1 "
                + "H5:5,2 H6:-2,2 H7:-3,10 H8:-4,-6 H9:-9,-5 H10:-9,4 H11:-11,-8", "H1:6 H2:5 H3:5 H4:4 H5:5 H6:4 H7:5 H8:5 H9:5 H10:5 H11:4"),
            ((8, -8), "A1:-15,-2 A2:-10,-8 A3:-10,8 A4:-10,4 A5:-12,-5 A6:4,-2 A7:8,-8 A8:-5,4 A9:8,1 A10:8,-5 A11:0,9 H1:13,1 H2:7,8 H3:3,-7 H4:7,-3 "
                + "H5:7,3 H6:4,3 H7:-4,7 H8:4,-6 H10:-4,2 H11:-3,-8 H9:-7,-2", "H1:6 H2:5 H3:5 H4:4 H5:5 H6:4 H7:5 H8:5 H10:5 H11:4 H9:5"),
            ((8, 12), "A1:-14,2 A2:-6,-5 A3:-2,10 A4:-6,0 A5:-6,-2 A6:2,0 A7:2,-9 A8:1,5 A9:8,8 A10:8,-4 A11:8,12 H1:9,6 H2:6,5 H3:7,-8 H4:5,-5 "
                + "H5:4,-1 H6:4,3 H7:-4,7 H8:-1,-10 H9:-7,3 H10:-2,2 H11:-6,-9", "H1:6 H2:5 H3:5 H4:4 H5:5 H6:4 H7:5 H8:5 H9:5 H10:5 H11:4"),
            ((7, -6), "A1:-12,-4 A2:-3,-5 A3:-6,7 A4:-2,7 A5:-6,-2 A6:0,-2 A7:5,-10 A8:-3,0 A9:7,-2 A10:7,-6 A11:3,7 H1:14,-1 H2:7,7 H3:5,-6 H4:4,0 "
                + "H5:7,2 H6:0,5 H7:-2,11 H8:-3,-3 H9:-9,-3 H10:-6,0 H11:-6,-4", "H1:5 H2:5 H3:5 H4:5 H5:5 H6:5 H7:4 H8:6 H9:4 H10:4 H11:5")
        }[moment];
        var players = Match(side, true, ball, places);
        foreach (var pair in paces.Split(' ')) players[pair.Split(':')[0]].pace = int.Parse(pair.Split(':')[1]);
        var holder = board.ball.GetCurrentHex().GetOccupyingToken();
        (holder.pace, holder.dribbling, holder.shooting) = (5, 4, 5);
        board.movement.isActivated = board.movement.isMovementPhaseDef = true;
        board.movement.isMovementPhaseAttack = false;
        var defence = players.Where(p => p.Key[0] == 'H').Select(p => p.Value).ToArray();
        int BehindTheBall() => defence.Count(p => !p.IsGoalKeeper && p.GetCurrentHex().coordinates.x * side > board.ball.GetCurrentHex().coordinates.x * side);
        Assert.That(BehindTheBall(), Is.EqualTo(0));
        MovementPhase(new QuickManager(null, 1) { explains = true }, 5, defence);
        foreach (var pair in players) if (pair.Key[0] == 'H') TestContext.WriteLine($"{pair.Key} {pair.Value.GetCurrentHex().coordinates}");
        Assert.That(BehindTheBall(), Is.GreaterThanOrEqualTo(1));
    }

    private const string FreeKickOnTheWing = "A1:14,2 A2:-6,9 A3:-2,-4 A4:3,-3 A5:5,4 A6:-8,5 A7:-12,10 A8:-1,0 A9:-12,-3 A10:-12,7 A11:-8,-1 "
        + "H1:-16,2 H2:-12,-5 H3:-12,3 H4:-9,3 H5:-8,-6 H6:-11,-3 H7:0,-7 H8:-7,8 H9:-7,0 H10:-7,6 H11:-9,9";

    /// <summary>From the notes on 28 December: before a free kick a centre back dropped onto the goal line and played everybody onside.</summary>
    [Test, Category("LiveMatch")]
    public void NobodyDropsBehindTheLineBeforeAFreeKick([Values(1, -1)] int side)
    {
        var players = Match(side, true, (6, -9), TurnedSquads(FreeKickOnTheWing));
        board.match.freeKickManager.isActivated = true;
        board.match.currentState = MatchManager.GameState.FreeKickDef2;
        board.match.attackHasPossession = false;
        var ballHex = board.ball.GetCurrentHex();
        var offered = board.grid.cells.Cast<HexCell>().Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.GetOccupyingToken() == null
            && TacticalBoard.Distance(hex, ballHex) is > 2 and <= 15).ToArray();
        var chosen = MovedTo(players["H5"], null, offered);
        TestContext.WriteLine($"chosen {chosen.coordinates}");
        Assert.That(chosen.coordinates.x * side, Is.LessThanOrEqualTo(12), "the deepest of the others stands at 12");
    }

    /// <summary>From the notes on 28 December: a free kick was passed into the box, to a hex the goalkeeper stood next to after a free step.</summary>
    [Test, Category("LiveMatch")]
    public void APassIntoTheBoxStaysAwayFromTheGoalkeeper([Values(1, -1)] int side)
    {
        HexCell At(int x, int z) => side > 0 ? board.Hex(-x, x % 2 == 0 ? -z : -z - 1) : board.Hex(x, z);
        var players = Match(side, true, (6, -9), TurnedSquads("A1:14,2 A2:-6,9 A3:-2,-4 A4:3,-3 A5:5,4 A6:-4,3 A7:-9,12 A8:-1,0 A9:-12,-3 A10:-16,7 A11:-8,-1 "
            + "H1:-16,2 H2:-12,-5 H3:-15,6 H4:-9,3 H5:-17,-1 H6:-11,-3 H7:0,-7 H8:-9,8 H9:-7,0 H10:-7,6 H11:-9,9"));
        players["A10"].pace = 5;
        RoomActionCandidate Pass(HexCell hex) => new() { manager = nameof(GroundBallManager), actionType = RoomActionType.GroundPass,
            step = RoomDecisionStep.ChooseTarget, targetHex = hex, targetToken = hex.GetOccupyingToken(), isExecutableNow = true };
        var winger = players["A7"].GetCurrentHex();
        Assert.That(new QuickManager(null, 1).Choose(board.match, false, new[] { Pass(At(-17, 3)), Pass(winger) }, 1).targetHex, Is.SameAs(winger));
    }

    /// <summary>
    /// From the notes on 28 December: a forward won the ball in the air with nobody near, tried to bring it down and lost it.
    /// The best dribbler stood free three hexes away. With nobody there the forward heads it to a hex where only they can get to it:
    /// the owner's rule for headers counts the winner too, and bringing the ball down needs a roll.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void AFreeHeaderIsHeadedOnInsteadOfBroughtDown([Values(1, -1)] int side, [Values(true, false)] bool free)
    {
        var players = Match(side, true, (1, -3), "H1:16,-1 H2:9,8 H3:8,-9 H4:15,-11 H5:9,4 H6:-4,7 H7:-4,7 H8:6,-8 H9:-11,1 H10:-5,4 H11:-6,-4 A1:-14,-1 A2:-9,-4 "
            + "A3:-10,6 A4:-7,1 A5:-10,-1 A6:-8,-5 A7:10,-9 A8:-7,3 A9:1,-3 A10:" + (free ? "4,-3" : "12,6") + " A11:-9,8");
        var headers = board.match.shotManager.headerManager;
        headers.isActivated = headers.isWaitingForControlOrHeaderDecision = true;
        var down = Key("B", RoomActionType.Header);
        var head = Key("H", RoomActionType.Header);
        Assert.That(new QuickManager(null, 1).Choose(board.match, false, new[] { down, head }, 1), Is.SameAs(head));
    }

    private const string TrappedOnTheGoalLine = "A1:-16,-2 A2:-2,-2 A3:-7,8 A4:-14,3 A5:-17,-2 A6:-9,-3 A7:-6,-5 A8:-6,5 A9:6,4 A10:3,-3 A11:-2,8 "
        + "H1:14,0 H2:-7,12 H3:2,-7 H4:6,3 H5:NEAR H6:-5,4 H7:-9,5 H8:-4,-1 H9:NEAR H10:NEAR H11:NEAR";

    /// <summary>
    /// Two moments from a match: the goalkeeper, then the defender the ball went to, with four opponents around. There a short pass or a movement phase
    /// was followed by a shot of the opponents in one of four and two of five moments, a long or high ball in one of fifteen. With
    /// nobody near the team builds up.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void TrappedAtTheOwnBoxTheBallIsCleared([Values(1, -1)] int side, [Values(true, false)] bool keeper, [Values(true, false)] bool trapped)
    {
        string places = TrappedOnTheGoalLine;
        var near = new Queue<string>(trapped ? new[] { "-12,9", "-15,-1", "-12,1", "-13,-3" } : new[] { "8,9", "8,-9", "9,0", "10,5" });
        for (int at = places.IndexOf("NEAR"); at >= 0; at = places.IndexOf("NEAR")) places = places.Remove(at, 4).Insert(at, near.Dequeue());
        Match(side, true, keeper ? (-16, -2) : (-17, -2), places);
        var manager = new QuickManager(null, 1) { explains = true };
        var chosen = manager.Choose(board.match, false, new List<RoomActionCandidate> { Key("P", RoomActionType.GroundPass),
            Key("C", RoomActionType.HighPass), Key("L", RoomActionType.LongBall), Key("M", RoomActionType.StartMovement) }, 1);
        Assert.That(chosen.key, trapped ? Is.EqualTo("L").Or.EqualTo("C") : Is.EqualTo("P").Or.EqualTo("M"), $"{manager.Reason} {manager.Weighed}");
    }

    private const string PassedPastJansen = "A1:-14,2 A2:-4,-5 A3:-5,12 A4:-8,7 A5:-5,0 A6:-1,-3 A7:0,-9 A8:-2,5 A9:3,8 A10:3,1 A11:-1,8 "
        + "H1:14,1 H2:3,7 H3:6,-6 H4:5,-2 H5:-1,3 H6:-6,7 H7:-8,9 H8:-8,-4 H9:-8,1 H10:-5,1 H11:-3,-5";
    private const string PassedPastSoares = "A1:-17,-1 A2:-8,-12 A3:-6,8 A4:-15,-1 A5:-8,-5 A6:-9,-9 A7:-3,-12 A8:-9,5 A9:-4,3 A10:3,-7 A11:2,9 "
        + "H1:14,0 H2:1,8 H3:3,-11 H4:4,-6 H5:4,1 H6:-8,-3 H7:-9,4 H8:-7,-6 H9:-11,-6 H10:-11,-1 H11:-5,-8";

    /// <summary>
    /// Two moments from matches: a pass out of the own third went next to an opponent, was cut out and became a shot, although the
    /// goalkeeper was free. In 599 lost balls that happened to two of three in the own third and to almost none beyond halfway.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void InTheOwnThirdNoPassGoesNextToAnOpponent([Values(1, -1)] int side, [Values(PassedPastJansen, PassedPastSoares)] string places)
    {
        bool jansen = places == PassedPastJansen;
        HexCell At(int x, int z) => side > 0 ? board.Hex(x, z) : board.Hex(-x, x % 2 == 0 ? -z : -z - 1);
        var players = Match(side, true, jansen ? (-8, 7) : (-15, -1), places);
        RoomActionCandidate Pass(HexCell hex) => new() { manager = nameof(GroundBallManager), actionType = RoomActionType.GroundPass,
            step = RoomDecisionStep.ChooseTarget, targetHex = hex, targetToken = hex.GetOccupyingToken(), isExecutableNow = true };
        var passes = players.Values.Where(token => !token.isHomeTeam && token != players["A4"]
                && TacticalBoard.Distance(token.GetCurrentHex(), players["A4"].GetCurrentHex()) <= 11)
            .Select(token => Pass(token.GetCurrentHex())).Append(Pass(jansen ? At(-1, 11) : At(-4, 3))).ToList();
        var seen = new TacticalBoard(board.match, new ManagerTactics());
        Assert.That(passes.Any(pass => seen.PassChance(pass.targetHex) > .99f), Is.True, "there is a safe pass");
        var chosen = new QuickManager(null, 1).Choose(board.match, false, passes, 1).targetHex;
        Assert.That(seen.PassChance(chosen), Is.GreaterThan(.99f), $"passed to {chosen.coordinates}");
    }

    private const string HeadedNextToAnOpponent = "A1:-16,0 A2:-8,-9 A3:-10,8 A4:-10,0 A5:-11,-4 A6:-4,-4 A7:2,-10 A8:-6,1 A9:-3,-1 A10:2,-4 A11:-4,8 "
        + "H1:16,0 H2:6,4 H3:4,-9 H4:1,-5 H5:4,1 H6:1,0 H7:4,8 H8:-8,-4 H9:-6,-7 H10:-6,0 H11:-6,-10";
    private const string HeadedBackToNobody = "A1:-16,0 A2:-15,-12 A3:-10,8 A4:-10,4 A5:-13,-7 A6:-10,-9 A7:-2,-12 A8:-12,-4 A9:3,-4 A10:-1,-6 A11:0,6 "
        + "H1:16,0 H2:5,5 H3:3,-10 H4:1,-7 H5:4,-3 H6:-1,0 H7:-2,7 H8:-15,-7 H9:-15,-3 H10:-15,-2 H11:-15,-13";
    private const string HeadedWideToNobody = "A1:-16,0 A2:-4,-8 A3:-5,4 A4:-4,1 A5:-7,-2 A6:-6,-5 A7:-6,-11 A8:2,-4 A9:9,-4 A10:-2,-3 A11:-4,8 "
        + "H1:16,0 H2:7,4 H3:10,-8 H4:9,-3 H5:5,1 H6:4,4 H7:-1,5 H8:4,-4 H9:-5,-10 H10:-7,-3 H11:-4,-11";
    private const string NobodyElseInReach = "A1:-16,0 A2:-15,-12 A3:-14,8 A4:-14,4 A5:-13,-7 A6:-14,-9 A7:-15,-10 A8:-13,-4 A9:0,-6 A10:-15,2 A11:-15,6 "
        + "H1:16,0 H2:9,5 H3:9,-10 H4:0,-7 H5:9,-3 H6:-9,10 H7:-9,7 H8:-15,-7 H9:-15,-3 H10:-15,-2 H11:-15,-13";

    /// <summary>
    /// The owner on 28 December: a header that has to be a pass goes where a team-mate, or the one who won it, surely has the ball
    /// first. Three moments from matches in which it went to nobody or next to an opponent, and one with no team-mate near.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void AHeadedPassGoesWhereTheTeamIsSurelyFirst([Values(1, -1)] int side,
        [Values(HeadedNextToAnOpponent, HeadedBackToNobody, HeadedWideToNobody, NobodyElseInReach)] string places)
    {
        var (winner, beaten, x, z) = places == HeadedNextToAnOpponent ? ("A7", "H3", 2, -10) : places == HeadedBackToNobody ? ("A10", "H4", -1, -6)
            : places == HeadedWideToNobody ? ("A9", "H4", 9, -4) : ("A9", "H4", 0, -6);
        var players = Match(side, true, (x, z), places);
        var headers = board.match.shotManager.headerManager;
        headers.isActivated = headers.isWaitingForHeaderTargetSelection = true;
        headers.challengeWinner = players[winner];
        headers.attackerWillJump.Add(players[winner]);
        headers.defenderWillJump.Add(players[beaten]);
        var mine = players.Values.Where(token => !token.isHomeTeam).ToList();
        var theirs = players.Values.Where(token => token.isHomeTeam && token != players[beaten]).ToList();
        var ball = board.ball.GetCurrentHex();
        var targets = HexGrid.GetHexesInRange(board.grid, ball, 6).Where(hex => hex != null && hex != ball && !hex.isOutOfBounds && hex.isInGoal == 0
                && hex.GetOccupyingToken()?.isHomeTeam != true)
            .Select(hex => new RoomActionCandidate { manager = nameof(HeaderManager), actionType = RoomActionType.Header, step = RoomDecisionStep.ChooseTarget,
                targetHex = hex, isExecutableNow = true }).ToList();
        try
        {
            var chosen = new QuickManager(null, 1).Choose(board.match, false, targets, 1).targetHex;
            bool atFeet = chosen.GetOccupyingToken() != null;
            bool reached = mine.Any(token => !token.IsGoalKeeper
                && HexGridUtils.GetReachableHexes(board.grid, token.GetCurrentHex(), token.pace).reachableHexes.Contains(chosen));
            bool cutOut = theirs.Any(token => TacticalBoard.Distance(token.GetCurrentHex(), chosen) == 1);
            Assert.That(atFeet || reached && !cutOut, Is.True, $"headed to {chosen.coordinates}, reached {reached}, next to an opponent {cutOut}");
        }
        finally
        {
            headers.isActivated = headers.isWaitingForHeaderTargetSelection = false;
            headers.challengeWinner = null;
            headers.attackerWillJump.Clear();
            headers.defenderWillJump.Clear();
        }
    }

    /// <summary>
    /// From the notes on 28 December: after a long free kick the forward, seven hexes from the ball, came one hex closer, and
    /// the taker, who may not touch it, ran there instead.
    /// </summary>
    [Test, Category("LiveMatch")]
    public void TheForwardRunsAllTheWayToALooseBall([Values(1, -1)] int side)
    {
        var players = Match(side, true, (13, -13), TurnedSquads("A1:14,2 A2:5,12 A3:6,-4 A4:6,0 A5:10,4 A6:1,3 A7:2,9 A8:0,0 A9:-6,-2 A10:-6,10 A11:1,-6 "
            + "H1:-14,2 H2:-6,-6 H3:-6,6 H4:-5,1 H5:-5,-2 H6:4,3 H7:0,-1 H8:-1,6 H9:4,11 H10:2,6 H11:-1,9"));
        var forward = players["A10"];
        forward.pace = 5;
        Assert.That(TacticalBoard.Distance(forward.GetCurrentHex(), board.ball.GetCurrentHex()), Is.EqualTo(7));
        board.movement.isActivated = board.movement.isMovementPhaseAttack = true;
        var reach = HexGridUtils.GetReachableHexes(board.grid, forward.GetCurrentHex(), 5).reachableHexes
            .Where(hex => hex.GetOccupyingToken() == null && hex.isInGoal == 0 && !hex.isOutOfBounds).ToArray();
        Assert.That(TacticalBoard.Distance(MovedTo(forward, null, reach), board.ball.GetCurrentHex()), Is.EqualTo(2));
        // The taker of the free kick is as close as anybody could be, and still has nothing to do there.
        board.match.setPieceTakerExcludedFromNextTouch = forward;
        Assert.That(TacticalBoard.Distance(MovedTo(forward, null, reach), board.ball.GetCurrentHex()), Is.GreaterThan(2));
    }

    /// <summary>A centre back has the ball. The full back stays up, because the goalkeeper is already the way back.</summary>
    [Test, Category("LiveMatch")]
    public void TheFullBackDoesNotJoinTheGoalkeeper([Values(1, -1)] int side)
    {
        var players = Match(side, true, (-10, 4), "H1:16,0 H2:6,7 H3:6,-8 H4:6,-1 H5:6,3 H6:3,0 H7:-4,7 H8:4,-2 H9:-4,3 H10:-4,-3 H11:-6,-8 A1:-16,0 "
            + "A2:-10,-8 A3:-10,8 A4:-10,4 A5:-10,-4 A6:-1,-3 A7:-2,-10 A8:-2,5 A9:6,2 A10:-4,0 A11:-2,11");
        board.movement.isActivated = board.movement.isMovementPhaseAttack = true;
        var back = players["A2"];
        int before = back.GetCurrentHex().coordinates.x * side;
        MovementPhase(new QuickManager(null, 1), back);
        Assert.That(back.GetCurrentHex().coordinates.x * side, Is.GreaterThanOrEqualTo(before - 1));
    }

    /// <summary>After a quick throw the defence stands deep and uneven. The first moves bring the back four out together.</summary>
    [Test, Category("LiveMatch")]
    public void TheBackFourStepsOutAfterAQuickThrow([Values(1, -1)] int side)
    {
        var players = Match(side, false, (6, 7), "H1:16,4 H2:6,7 H3:6,-8 H4:6,-1 H5:6,3 H6:-1,0 H7:-4,7 H8:2,2 H9:-8,4 H10:-6,0 H11:-9,-1 A1:-16,0 "
            + "A2:-14,-5 A3:-10,8 A4:-12,3 A5:-10,-4 A6:-1,-3 A7:-2,-10 A8:-3,3 A9:6,2 A10:-4,0 A11:-2,11");
        board.movement.isActivated = board.movement.isMovementPhaseDef = true;
        board.movement.isMovementPhaseAttack = false;
        var four = new[] { "A2", "A3", "A4", "A5" }.Select(shirt => players[shirt]).ToArray();
        MovementPhase(new QuickManager(null, 1), four);
        var depths = four.Select(player => player.GetCurrentHex().coordinates.x * side).ToArray();
        TestContext.WriteLine(string.Join(", ", depths));
        Assert.That(depths.Min(), Is.GreaterThanOrEqualTo(-8), "nobody keeps the forward at -9 onside");
    }

    /// <summary>A tackle at 30% is right when standing off lets the winger run on towards the box.</summary>
    [Test, Category("LiveMatch")]
    public void TheFullBackRunsBackToTackleTheWinger([Values(1, -1)] int side)
    {
        var players = Match(side, false, (-8, -9), "H1:15,6 H2:4,7 H3:-8,-9 H4:5,-3 H5:4,3 H6:2,-2 H7:-4,7 H8:2,2 H9:-9,1 H10:-8,-3 H11:-5,-6 A1:-15,-2 "
            + "A2:-4,-6 A3:-4,6 A4:-8,2 A5:-4,-5 A6:1,-5 A7:-2,-5 A8:-3,3 A9:5,2 A10:0,0 A11:2,8");
        board.movement.isActivated = board.movement.isMovementPhaseDef = true;
        board.movement.isMovementPhaseAttack = false;
        var chosen = new QuickManager(null, 1).Choose(board.match, false, players.Where(p => p.Key[0] == 'A').Select(p => MoveOf(p.Value)).ToList(), 1).actor;
        Assert.That(chosen, Is.SameAs(players["A2"]).Or.SameAs(players["A5"]), "one of the two who reach the winger");
        MovementPhase(new QuickManager(null, 1), players["A2"]);
        Assert.That(TacticalBoard.Distance(players["A2"].GetCurrentHex(), board.ball.GetCurrentHex()), Is.EqualTo(1));
    }

    private static RoomActionCandidate Key(string key, RoomActionType type) => new()
    {
        manager = nameof(MatchManager), key = key, actionType = type, step = RoomDecisionStep.ChooseActionType, isExecutableNow = true
    };
}
