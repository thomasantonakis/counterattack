using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

[Category("TheGaffer")]
public sealed class TheGafferTests
{
    private static MatchManager.GameSettings Settings(string home, string away) => new()
    {
        gameMode = ApplicationManager.SinglePlayerGameMode, homeRoomPersona = home, awayRoomPersona = away, defaultRoomPersona = "AskHuman"
    };

    [TestCase("AskHuman", "Mike Bassett", false, true)]
    [TestCase("Mike Bassett", "AskHuman", true, false)]
    [TestCase("AskHuman", "The Gaffer", false, true, TestName = "A match saved under the earlier name")]
    [TestCase("Mike Bassett", "Codex Tactician Ultra Hard", true, false)]
    [TestCase("AskHuman", "Ted Lasso", false, true)]
    [TestCase("Ted Lasso", "AskHuman", true, false)]
    [TestCase("AskHuman", "Codex Tactician Ultra Hard", false, false)]
    public void OnlyTheTeamThatWasGivenToTheGafferIsPlayedByIt(string home, string away, bool homeIs, bool awayIs)
    {
        var settings = Settings(home, away);
        Assert.That(AIManager.IsGaffer(settings, "Home"), Is.EqualTo(homeIs));
        Assert.That(AIManager.IsGaffer(settings, "Away"), Is.EqualTo(awayIs));
        foreach (var (persona, team) in new[] { (home, "Home"), (away, "Away") })
            Assert.That(AIManager.ResolveRoomPersona(settings, team), Is.EqualTo(persona == "AskHuman" ? AIManager.RoomPersona.AskHuman : AIManager.RoomPersona.CodexTactician));
        Assert.That(CoinTossDecision.IsCpuManager(new GameSettings { gameMode = settings.gameMode, homeRoomPersona = home }, true), Is.EqualTo(home != "AskHuman"), "the toss is answered by the CPU too");
    }

    [Test]
    public void NobodyPlaysForThePeopleInAHotSeatMatch()
    {
        var settings = Settings("Mike Bassett", "Mike Bassett");
        settings.gameMode = ApplicationManager.HotSeatGameMode;
        Assert.That(AIManager.IsGaffer(settings, "Home") || AIManager.IsGaffer(settings, "Away"), Is.False);
    }

    [TestCase("Mike Bassett", "Mike Bassett")]
    [TestCase("The Gaffer", "Mike Bassett")]
    [TestCase("Ted Lasso", "Ted Lasso")]
    [TestCase("Ultra Hard", "Codex Tactician Ultra Hard")]
    [TestCase(null, "Codex Tactician Ultra Hard")]
    public void TheListOfOpponentsChoosesTheCpu(string option, string persona)
        => Assert.That(CreateNewGameManager.ResolveCpuPersona(option), Is.EqualTo(persona));

    /// <summary>Every name plays its own way, and Mike Bassett stays when a better one comes. His saved matches go on against him.</summary>
    [TestCase("Mike Bassett", ManagerTactics.MikeBassett, "Mike Bassett")]
    [TestCase("The Gaffer", ManagerTactics.MikeBassett, "Mike Bassett")]
    [TestCase(" ted lasso ", ManagerTactics.TedLasso, "Ted Lasso")]
    [TestCase("Codex Tactician Ultra Hard", 0, null)]
    [TestCase("AskHuman", 0, null)]
    public void EveryManagerPlaysHisOwnWay(string persona, int generation, string name)
    {
        Assert.That(AIManager.GafferGeneration(persona), Is.EqualTo(generation));
        Assert.That(AIManager.GafferOf(Settings("AskHuman", persona), "Away"), Is.EqualTo(name));
        Assert.That(AIManager.GafferOf(Settings("AskHuman", persona), "Home"), Is.Null);
    }

    /// <summary>The explanation is for the person who watches. It must not make another player of The Gaffer.</summary>
    [Test]
    public void ExplainingAChoiceDoesNotChangeIt([Values(1, -1)] int side)
    {
        using var board = new GoalkeeperBoxEntryFixture();
        board.Board(side);
        var hexes = new[] { board.Hex(9 * side), board.Hex(12 * side), board.Hex(5 * side, 4), board.Hex(2 * side, -3) };
        List<RoomActionCandidate> Listed() => hexes.Select(hex => new RoomActionCandidate
        {
            manager = nameof(MovementPhaseManager), actionType = RoomActionType.StartMovement, step = RoomDecisionStep.ChooseTarget,
            actor = board.defender, targetHex = hex, isExecutableNow = true
        }).ToList();
        QuickManager silent = new(null, 1), explaining = new(null, 1) { explains = true };
        var chosen = silent.Choose(board.match, board.defender.isHomeTeam, Listed(), 1);
        var same = explaining.Choose(board.match, board.defender.isHomeTeam, Listed(), 1);
        Assert.That(same.targetHex, Is.SameAs(chosen.targetHex));
        Assert.That(silent.Weighed, Is.Null);
        Assert.That(explaining.Weighed, Does.StartWith(board.defender.playerName).And.Contain("best of 4. Then:"));
        explaining.Choose(board.match, board.defender.isHomeTeam, Listed().Take(1).ToList(), 2);
        Assert.That(explaining.Weighed, Is.Null, "there was nothing to choose");
    }

    /// <summary>A substitute gets the token of the player who went off. The record keeps both.</summary>
    [Test]
    public void ASubstituteIsANewPlayerInTheRecord()
    {
        using var board = new GoalkeeperBoxEntryFixture();
        board.Board(1);
        var record = new CpuMatchRecording();
        record.Look(board.match, 0);
        int players = record.players.Count;
        string before = board.attacker.playerName;
        board.attacker.playerName = "Fresh Legs";
        record.Look(board.match, 1);
        record.Look(board.match, 2);
        Assert.That(record.players.Count, Is.EqualTo(players + 1));
        int left = record.players.FindIndex(player => player.name == before), came = players;
        Assert.That(record.players[came].name, Is.EqualTo("Fresh Legs"));
        var last = new Dictionary<int, int>();
        foreach (var step in record.steps) for (int i = 0; step.m != null && i < step.m.Count; i += 3) last[step.m[i]] = step.m[i + 1];
        Assert.That(last[left], Is.EqualTo(CpuMatchRecording.Off));
        Assert.That(last[came], Is.EqualTo(board.attacker.GetCurrentHex().coordinates.x));
    }
}
