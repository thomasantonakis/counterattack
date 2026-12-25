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
    public void TheBallIsKickedAfterManyMovementPhasesInARow()
    {
        board.Board(1);
        var manager = new QuickManager(null, 1);
        var listed = new List<RoomActionCandidate> { Key("M", RoomActionType.StartMovement), Key("L", RoomActionType.LongBall) };
        var chosen = new List<string>();
        for (int turn = 1; turn <= 40; turn++) chosen.Add(manager.Choose(board.match, true, listed, turn).key);
        CollectionAssert.Contains(chosen, "L");
    }

    private static RoomActionCandidate Key(string key, RoomActionType type) => new()
    {
        manager = nameof(MatchManager), key = key, actionType = type, step = RoomDecisionStep.ChooseActionType, isExecutableNow = true
    };
}
