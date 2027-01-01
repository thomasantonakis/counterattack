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
