using System.IO;
using NUnit.Framework;

[Category("CpuMatchPlayer")]
public sealed class CpuMatchPlayerEditorTests
{
    private const string Roster = "Assets/Tests/Fixtures/LegacyMatchRoster.json";

    private static CpuMatchWatchdog Watchdog() => new(new CpuMatchWatchdog.Limits
    {
        stalledGameSeconds = 10, loopingGameSeconds = 30, thinkingRealSeconds = 5, matchRealSeconds = 100
    });

    [Test]
    public void StopsWhenNothingChanges()
    {
        var watchdog = Watchdog();
        Assert.That(watchdog.Observe(1, 1, false, 0, 0), Is.Null);
        Assert.That(watchdog.Observe(1, 1, false, 9.9, 1), Is.Null);
        Assert.That(watchdog.Observe(1, 1, false, 10, 1), Does.StartWith("Soft lock"));
    }

    [Test]
    public void ProgressRestartsTheStallLimit()
    {
        var watchdog = Watchdog();
        watchdog.Observe(1, 1, false, 0, 0);
        Assert.That(watchdog.Observe(2, 1, false, 9, 1), Is.Null);
        Assert.That(watchdog.Observe(2, 1, false, 18, 2), Is.Null);
        Assert.That(watchdog.Observe(2, 1, false, 19, 2), Does.StartWith("Soft lock"));
    }

    [Test]
    public void RepeatedDecisionsWithoutBoardProgressAreALoop()
    {
        var watchdog = Watchdog();
        for (int second = 0; second < 30; second++)
            Assert.That(watchdog.Observe(second, 1, false, second, 0), Is.Null, $"at {second}s");
        Assert.That(watchdog.Observe(30, 1, false, 30, 0), Does.StartWith("Loop"));
    }

    [Test]
    public void SlowThinkingIsHealthyUntilItsOwnLimit()
    {
        var watchdog = Watchdog();
        watchdog.Observe(1, 1, true, 0, 0);
        Assert.That(watchdog.Observe(1, 1, true, 20, 4.9), Is.Null, "Thinking is not a stall");
        Assert.That(watchdog.Observe(1, 1, true, 21, 5), Does.StartWith("CPU analysis"));
    }

    [Test]
    public void ANewDecisionRestartsTheThinkingLimit()
    {
        var watchdog = Watchdog();
        watchdog.Observe(1, 1, true, 0, 0);
        Assert.That(watchdog.Observe(2, 1, true, 1, 4), Is.Null);
        Assert.That(watchdog.Observe(2, 1, true, 2, 8.5), Is.Null);
    }

    [Test]
    public void AHealthyMatchStillHasAnOverallLimit()
    {
        var watchdog = Watchdog();
        Assert.That(watchdog.Observe(1, 1, false, 1, 99), Is.Null);
        Assert.That(watchdog.Observe(2, 2, false, 2, 100), Does.StartWith("Match exceeded"));
    }

    /// <summary>Phases complete actions and players shuffle about, so only the ball shows that play goes on.</summary>
    [Test]
    public void StopsWhenManagersChooseAndTheBallNeverMoves()
    {
        var watchdog = new CpuMatchWatchdog(new CpuMatchWatchdog.Limits { choicesWithTheBallAtRest = 50 });
        Assert.That(watchdog.ObserveChoices(1, 10), Is.Null);
        Assert.That(watchdog.ObserveChoices(1, 59), Is.Null);
        Assert.That(watchdog.ObserveChoices(2, 60), Is.Null, "The ball moved");
        Assert.That(watchdog.ObserveChoices(2, 109), Is.Null);
        Assert.That(watchdog.ObserveChoices(2, 110), Does.StartWith("Loop"));
    }

    [Test]
    public void ThinkingTimeIsChargedOnlyWhileTheClockRunsAndNeverEndsTheHalf()
    {
        var board = new GoalkeeperBoxEntryFixture();
        try
        {
            board.Board(1);
            var match = board.match;
            match.gameData ??= new MatchManager.GameData();
            match.gameData.gameSettings ??= new MatchManager.GameSettings();
            match.gameData.gameSettings.halfDuration = 15;
            match.currentState = MatchManager.GameState.MovementPhase;
            match.isClockRunning = true;
            double before = match.OnlineRegulationSeconds;
            match.LetClockRunWhileThinking(6f);
            Assert.That(match.OnlineRegulationSeconds - before, Is.EqualTo(6).Within(.01));
            match.isClockRunning = false;
            match.LetClockRunWhileThinking(6f);
            Assert.That(match.OnlineRegulationSeconds - before, Is.EqualTo(6).Within(.01), "a stopped clock stays where it is");
            match.isClockRunning = true;
            for (int i = 0; i < 200; i++) match.LetClockRunWhileThinking(6f);
            Assert.That(match.isHalfExpired, Is.False, "play itself has to reach the end of the half");
            Assert.That(match.OnlineRegulationSeconds, Is.EqualTo(900).Within(.2));
        }
        finally { board.Dispose(); }
    }

    /// <summary>The allowances are those of the least experienced players, for the choice itself.</summary>
    [TestCase(RoomDecisionStep.ChooseActionType, 30f)]
    [TestCase(RoomDecisionStep.ChooseActor, 20f)]
    [TestCase(RoomDecisionStep.ChooseTarget, 20f)]
    [TestCase(RoomDecisionStep.Confirm, 20f)]
    [TestCase(RoomDecisionStep.InterruptionChoice, 15f)]
    [TestCase(RoomDecisionStep.Roll, 5f)]
    public void APersonTakesAMomentForEveryChoiceButLessThanTheGameAllows(RoomDecisionStep step, float allowed)
    {
        float seconds = HumanPace.Seconds(new RoomActionCandidate { actionType = RoomActionType.GroundPass, step = step });
        Assert.That(seconds, Is.GreaterThan(0f).And.LessThan(allowed));
        Assert.That(HumanPace.Seconds(null), Is.Zero);
    }

    [Test]
    public void BothTeamsBelongToTheCpuWithoutTimeoutHelp()
    {
        Assert.That(new CpuMatchOptions { halfMinutes = 10 }.halfMinutes, Is.EqualTo(15), "The game never plays a shorter half");
        var options = new CpuMatchOptions { halfMinutes = 45, halves = 2, seed = 7 };
        var match = CpuMatchPlayer.BuildMatch(File.ReadAllText(Roster), options);
        Assert.That(match.gameSettings.referee, Is.EqualTo("Read - 5"));
        var settings = match.gameSettings;
        Assert.That(AIManager.ResolveRoomPersona(settings, "Home"), Is.EqualTo(AIManager.RoomPersona.CodexTactician));
        Assert.That(AIManager.ResolveRoomPersona(settings, "Away"), Is.EqualTo(AIManager.RoomPersona.CodexTactician));
        Assert.That(settings.gameMode, Is.EqualTo(ApplicationManager.SinglePlayerGameMode));
        Assert.That(settings.playerAssistance, Is.LessThan(3), "Experienced timeouts would hide a soft lock");
        Assert.That((settings.halfDuration, settings.numberOfHalfs), Is.EqualTo((45, 2)));
        Assert.That(match.rosters.home, Has.Count.EqualTo(16));
        Assert.That(match.rosters.away, Has.Count.EqualTo(16));
        Assert.That(match.runtimeSnapshot, Is.Null);
        Assert.That(match.openingSetup, Is.Not.Null);
    }

    [Test]
    public void ASourceWithoutTwoTeamsIsRejected() =>
        Assert.That(() => CpuMatchPlayer.BuildMatch("{\"gameSettings\":{}}", new CpuMatchOptions()),
            Throws.TypeOf<InvalidDataException>());
}
