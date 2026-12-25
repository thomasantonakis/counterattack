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
                // The offside line is read once per choice, so a defender's step may change who is offside.
                if (piece.attacks) Assert.That(judged, Is.EqualTo(after).Within(.0005f), $"seed {seed} {piece.token.name}");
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

    [Test]
    public void ABookedPlayerAvoidsATackleThatAnotherPlayerMakes([Values(1, -1)] int side, [Values(true, false)] bool booked)
    {
        board.Board(side);
        board.Place(board.attacker, board.Hex(-2 * side));
        board.ball.PlaceAtCell(board.Hex(-2 * side));
        board.match.attackHasPossession = true;
        board.match.refereeLeniency = 3;
        board.Place(board.defender, board.Hex(-2 * side + side)); // In front of the player on the ball.
        board.movement.selectedDefender = board.defender;
        if (booked) board.defender.ReceiveYellowCard();
        var tackle = Key("T", RoomActionType.Tackle);
        var stay = Key("N", RoomActionType.Tackle);
        stay.isForfeit = true;
        var chosen = new QuickManager(null, 1).Choose(board.match, false, new List<RoomActionCandidate> { tackle, stay }, 1);
        Assert.That(chosen, Is.SameAs(booked ? stay : tackle));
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

    private static RoomActionCandidate Key(string key, RoomActionType type) => new()
    {
        manager = nameof(MatchManager), key = key, actionType = type, step = RoomDecisionStep.ChooseActionType, isExecutableNow = true
    };
}
