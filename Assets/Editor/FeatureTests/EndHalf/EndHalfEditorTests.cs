using NUnit.Framework;

public sealed class EndHalfEditorTests
{
    private static MatchManager Prepare(GoalkeeperBoxEntryFixture board)
    {
        board.Board(1);
        var match = board.match;
        match.teamInAttack = MatchManager.TeamInAttack.Home;
        match.currentState = MatchManager.GameState.BallControl;
        match.gameData.gameSettings.gameMode = ApplicationManager.SinglePlayerGameMode;
        match.gameData.gameSettings.homeRoomPersona = "AskHuman";
        match.isHalfExpired = true;
        var forced = new RollInputOverride { hasOverride = true, roll = 3 };
        GoalkeeperBoxEntryFixture.Invoke(match, "DetermineExtraActions", (RollInputOverride?)forced);
        board.ground.isAvailable = true;
        return match;
    }

    [Test]
    public void InstructionsFollowEachAddedAction([Values(1, 2, 3, 4)] int half, [Values(true, false)] bool home)
    {
        using var board = new GoalkeeperBoxEntryFixture();
        board.Board(home ? 1 : -1);
        var match = board.match;
        match.currentHalf = half;
        match.currentState = MatchManager.GameState.BallControl;
        match.teamInAttack = home ? MatchManager.TeamInAttack.Home : MatchManager.TeamInAttack.Away;
        var settings = match.gameData.gameSettings;
        settings.halfDuration = 45;
        settings.numberOfHalfs = 2;
        settings.tiebreaker = "Extra Time";
        settings.gameMode = ApplicationManager.SinglePlayerGameMode;
        settings.homeRoomPersona = home ? "AskHuman" : "Ted Lasso";
        settings.awayRoomPersona = home ? "Ted Lasso" : "AskHuman";
        board.ground.isAvailable = true;
        var monitor = match.gameObject.AddComponent<GameDebugMonitor>();
        monitor.matchManager = match;
        monitor.groundBallManager = board.ground;
        string Text() => monitor.GetCurrentInstructionSnapshotForLog()?.instructionText ?? "";
        const string hint = "Press [O] to ask to end the half";
        Assert.That(Text(), Does.Not.Contain(hint));
        match.isHalfExpired = true;
        Assert.That(Text(), Does.Not.Contain(hint));

        match.refereeLeniency = 1;
        var forced = new RollInputOverride { hasOverride = true, roll = 1 };
        GoalkeeperBoxEntryFixture.Invoke(match, "DetermineExtraActions", (RollInputOverride?)forced);
        Assert.That(match.extraActionsRemaining, Is.EqualTo(2));
        Assert.That(Text(), Does.Contain(hint).And.Contain("[P]"));
        Assert.That(match.OfferEndHalf(), Is.True);
        Assert.That(Text(), Does.Not.Contain(hint).And.Contain("[P]"));
        match.RecordResolvedAction(MatchManager.MatchActionKind.StandardPass);
        Assert.That(Text(), Does.Contain(hint).And.Contain("[P]"));
        match.RecordResolvedAction(MatchManager.MatchActionKind.StandardPass);
        Assert.That(Text(), Does.Not.Contain(hint));
    }

    [TestCase("Mike Bassett")]
    [TestCase("Ted Lasso")]
    public void CpuPlaysOnAndRefuses(string manager)
    {
        using var board = new GoalkeeperBoxEntryFixture();
        var match = Prepare(board);
        match.gameData.gameSettings.awayRoomPersona = manager;
        int remaining = match.extraActionsRemaining;
        Assert.That(match.OfferEndHalf(), Is.True);
        Assert.That(match.EndHalfPending, Is.False);
        Assert.That(match.extraActionsRemaining, Is.EqualTo(remaining));
        Assert.That(match.OfferEndHalf(), Is.False);
        match.RecordResolvedAction(MatchManager.MatchActionKind.StandardPass);
        Assert.That(match.CanOfferEndHalf(), Is.True);
        match.teamInAttack = MatchManager.TeamInAttack.Away;
        Assert.That(match.OfferEndHalf(), Is.False);
    }

    [TestCase(1, 0, true)]
    [TestCase(0, 0, false)]
    public void CarlettoAcceptsWhenHeWinsWithTheWhistle(int goals, int against, bool ends)
    {
        using var board = new GoalkeeperBoxEntryFixture();
        var match = Prepare(board);
        match.gameData.gameSettings.awayRoomPersona = "Carletto";
        match.gameData.gameSettings.numberOfHalfs = 2;
        match.currentHalf = 2;
        match.extraActionsRemaining = 5;
        (match.gameData.stats.awayTeamStats.totalGoals, match.gameData.stats.homeTeamStats.totalGoals) = (goals, against);
        GoalkeeperBoxEntryFixture.Invoke(board.grid, "LoadPrecomputedShootingPaths");
        board.ball.PlaceAtCell(board.Hex(0, 0));
        // The match ends for real, and this board has no panel for the result.
        if (ends) UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Error, new System.Text.RegularExpressions.Regex("EndGamePanel"));
        Assert.That(match.OfferEndHalf(), Is.True);
        Assert.That(match.EndHalfPending, Is.False);
        // After an agreed end nobody can offer again, whatever happens next.
        match.RecordResolvedAction(MatchManager.MatchActionKind.StandardPass);
        Assert.That(match.CanOfferEndHalf(), Is.EqualTo(!ends));
    }

    [Test]
    public void WaitForResolutionBeforeOffering()
    {
        using var board = new GoalkeeperBoxEntryFixture();
        var match = Prepare(board);
        Assert.That(match.CanOfferEndHalf(), Is.True);
        foreach (var flag in new (object manager, string field)[] {
            (board.ground, "isActivated"), (board.loose, "isActivated"),
            (board.high, "isActivated"), (match.shotManager, "isActivated"),
            (board.movement.headerManager, "isActivated"), (match.finalThirdManager, "isActivated"),
            (board.movement, "isWaitingForFoulDecision") })
        {
            var field = flag.manager.GetType().GetField(flag.field);
            field.SetValue(flag.manager, true);
            Assert.That(match.CanOfferEndHalf(), Is.False, flag.manager.GetType().Name);
            field.SetValue(flag.manager, false);
        }
        Assert.That(match.CanOfferEndHalf(), Is.True);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void CornerOrFreeKickCanOfferAtExecution(bool corner)
    {
        using var board = new GoalkeeperBoxEntryFixture();
        var match = Prepare(board);
        board.ground.isAvailable = false;
        match.freeKickManager.isActivated = true;
        match.freeKickManager.isCornerKick = corner;
        match.freeKickManager.isWaitingForExecution = true;
        Assert.That(match.CanOfferEndHalf(), Is.True);
        match.freeKickManager.isWaitingForExecution = false;
        match.freeKickManager.isWaitingForSetupPhase = true;
        Assert.That(match.CanOfferEndHalf(), Is.False);
    }
}
