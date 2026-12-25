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

    private static RoomActionCandidate Key(string key, RoomActionType type) => new()
    {
        manager = nameof(MatchManager), key = key, actionType = type, step = RoomDecisionStep.ChooseActionType, isExecutableNow = true
    };
}
