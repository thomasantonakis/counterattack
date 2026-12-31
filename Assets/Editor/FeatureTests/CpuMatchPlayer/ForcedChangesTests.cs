using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>Nobody can click the substitution menu in an unattended match, so the teams settle forced changes themselves.</summary>
[Category("CpuMatchPlayer")]
public sealed class ForcedChangesTests
{
    private GoalkeeperBoxEntryFixture board;
    private MatchManager Match => board.match;

    [SetUp]
    public void SetUp()
    {
        board = new GoalkeeperBoxEntryFixture();
        Match.gameData.gameSettings.playerAssistance = 1;
    }

    [TearDown]
    public void TearDown() => board.Dispose();

    [TestCase(1)]
    [TestCase(-1)]
    public void ASecondInjuryBringsOnTheBestSubstituteAndPlayResumes(int side)
    {
        board.Board(side);
        var weak = Bench("Weak", true, false, 12, 2);
        var strong = Bench("Strong", true, false, 13, 5);
        var keeper = Bench("Spare keeper", true, true, 14, 6);
        HexCell hex = board.attacker.GetCurrentHex();
        board.attacker.ReceiveInjury();
        Assert.That(Match.IsPauseMenuOpen, Is.False);
        board.attacker.ReceiveInjury();
        Assert.That(Match.IsPauseMenuOpen, Is.True, "the second injury opens the menu");

        Match.SettleForcedChanges();

        Assert.That(Match.IsPauseMenuOpen, Is.False);
        Assert.That(hex.GetOccupyingToken(), Is.SameAs(strong));
        Assert.That(strong.isAttacker && strong.isPlaying, Is.True);
        Assert.That(board.ball.GetCurrentHex(), Is.SameAs(hex), "the ball stays with the player who came on");
        Assert.That(board.attacker.wasSubbedOff, Is.True);
        Assert.That(weak.isPlaying || keeper.isPlaying, Is.False);
        Assert.That(Match.GetSubstitutionsUsed(true), Is.EqualTo(1));
        Assert.That(Match.GetSubstitutionsUsed(false), Is.Zero);
    }

    [Test]
    public void AnInjuredGoalkeeperIsReplacedByTheOneOnTheBench()
    {
        board.Board(1);
        Bench("Outfielder", false, false, 12, 9);
        var keeper = Bench("Spare keeper", false, true, 13, 2);
        HexCell hex = board.awayGK.GetCurrentHex();
        board.awayGK.ReceiveInjury();
        board.awayGK.ReceiveInjury();
        Match.SettleForcedChanges();
        Assert.That(Match.IsPauseMenuOpen, Is.False);
        Assert.That(hex.GetOccupyingToken(), Is.SameAs(keeper));
    }

    [Test]
    public void ASentOffGoalkeeperCostsTheWeakestOutfielder()
    {
        board.Board(1);
        var keeper = Bench("Spare keeper", false, true, 13, 2);
        var weakest = Playing("Weakest", false, 14, 1, board.Hex(5, 5));
        HexCell goal = board.awayGK.GetCurrentHex();
        Match.HandleSentOff(board.awayGK, goal);
        Assert.That(Match.IsPauseMenuOpen, Is.True);
        Match.SettleForcedChanges();
        Assert.That(Match.IsPauseMenuOpen, Is.False);
        Assert.That(goal.GetOccupyingToken(), Is.SameAs(keeper));
        Assert.That(weakest.wasSubbedOff, Is.True);
        Assert.That(board.defender.isPlaying, Is.True);
        Assert.That(Match.HasActiveGoalkeeper(false), Is.True);
    }

    [Test]
    public void WithoutASpareGoalkeeperAnOutfielderTakesOver()
    {
        board.Board(1);
        // The goalkeeper kit replaces a decal with Destroy, which Unity only accepts in Play Mode.
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Destroy may not be called from edit mode"));
        Match.HandleSentOff(board.awayGK, board.awayGK.GetCurrentHex());
        Assert.That(Match.IsEmergencyGoalkeeperNominationRequired, Is.True);
        Match.SettleForcedChanges();
        Assert.That(Match.IsPauseMenuOpen, Is.False);
        Assert.That(board.defender.IsGoalKeeper, Is.True);
    }

    [Test]
    public void AnOrdinaryPauseIsLeftAlone()
    {
        board.Board(1);
        Bench("Spare", true, false, 12, 5);
        Match.SetPauseMenuOpen(true);
        Match.SettleForcedChanges();
        Assert.That(Match.IsPauseMenuOpen, Is.True);
        Assert.That(Match.GetSubstitutionsUsed(true), Is.Zero);
    }

    private PlayerToken Playing(string name, bool home, int jersey, int skill, HexCell hex)
    {
        var token = Bench(name, home, false, jersey, skill);
        Match.playerTokenManager.MoveBenchTokenToActive(token);
        token.isAttacker = board.defender.isAttacker;
        board.Place(token, hex);
        return token;
    }

    private PlayerToken Bench(string name, bool home, bool keeper, int jersey, int skill)
    {
        var token = Object.Instantiate(home ? board.attacker : board.defender, board.attacker.transform.parent);
        token.name = token.playerName = name;
        token.jerseyNumber = jersey;
        token.isHomeTeam = home;
        token.pace = token.dribbling = token.tackling = token.shooting = token.heading = token.highPass = token.resilience = skill;
        GoalkeeperBoxEntryFixture.Set(token, "_isGk", keeper);
        GoalkeeperBoxEntryFixture.Set(token, "<isPlaying>k__BackingField", false);
        Match.playerTokenManager.benchTokens.Add(token);
        return token;
    }
}
