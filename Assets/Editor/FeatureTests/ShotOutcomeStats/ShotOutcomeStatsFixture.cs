using System.Collections;
using System.Linq;
using NUnit.Framework;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunGroundShotOutcomeStats(int branch, int onTarget, int blocked, int goals, int saves)
    {
        yield return RunNativeShootingBranch(branch);
        AssertShotOutcomeStats(match.gameData.stats.GetPlayerStats("Yaneva"),
            match.gameData.stats.GetPlayerStats("Kuzmic"), onTarget, blocked, 0, saves);
        Assert.That(match.gameData.stats.homeTeamStats.totalGoals, Is.EqualTo(goals));
        if (goals > 0) AssertKeeperOwnGoal("Kuzmic");
    }

    public IEnumerator RunOffTargetShotOutcomeStats()
    {
        yield return RunNativeFreeKickShotBranch(0);
        AssertShotOutcomeStats(match.gameData.stats.GetPlayerStats(nativeShotShooter),
            match.gameData.stats.GetPlayerStats("Kuzmic"), 0, 0, 0, 0);
        Assert.That(match.gameData.stats.GetPlayerStats(nativeShotShooter).shotsOffTarget, Is.EqualTo(1));
        Assert.That(match.gameData.stats.GetPlayerStats("Kuzmic").attemptsFaced, Is.Zero);
    }

    public IEnumerator RunDirectHeaderGoalOutcomeStats()
    {
        yield return RunNativeHeaderGoalBranch(0);
        AssertShotOutcomeStats(match.gameData.stats.GetPlayerStats("Yaneva"),
            match.gameData.stats.GetPlayerStats("Kuzmic"), 1, 0, 1, 0);
    }

    public IEnumerator RunHeaderTieOutcomeStats(int side, bool scores)
    {
        Board(side);
        Invoke(grid, "LoadPrecomputedShootingPaths");
        Place(attacker, Hex(13 * side));
        Place(awayGK, Hex(16 * side));
        awayGK.saving = 4;
        ball.PlaceAtCell(attacker.currentHex);
        match.SetLastToken(attacker);
        AttachAuthoredPanels();
        EnableForAuthoredPresentation(match.shotManager);
        EnableForAuthoredPresentation(loose);
        Subscribe(movement);
        Subscribe(match.finalThirdManager);
        if (scores) yield return AttachLegacyGoalFlow();

        var shot = match.shotManager;
        match.gameData.gameLog.LogEvent(attacker, MatchManager.ActionType.ShotAttempt, shotType: "header");
        shot.ProcessHeaderAtGoal(attacker, 10, Hex(19 * side), attackerHeaderRoll: 6);
        yield return ResolveNativeHeaderSave(6);
        var shooterStats = match.gameData.stats.GetPlayerStats(attacker);
        var keeperStats = match.gameData.stats.GetPlayerStats(awayGK);
        AssertShotOutcomeStats(shooterStats, keeperStats, 1, 0, 0, 0);
        Assert.That(keeperStats.attemptsFaced, Is.EqualTo(1));

        var saveHex = awayGK.currentHex;
        int distance = scores ? 3 : 1;
        int direction = Enumerable.Range(1, 6).First(roll =>
        {
            var landing = loose.CalculateDirectionalTarget(saveHex, roll - 1, distance);
            return scores ? landing?.isInGoal == side
                : landing != null && !landing.isOutOfBounds && landing.isInGoal == 0;
        });
        yield return RollNativeHeaderScatter(direction, distance);
        var timeout = System.Diagnostics.Stopwatch.StartNew();
        while (shot.isActivated || loose.isActivated)
        {
            Assert.That(timeout.Elapsed.TotalSeconds, Is.LessThan(12));
            if (loose.isWaitingForInterceptionRoll) loose.PerformInterceptionRoll(1);
            yield return null;
        }
        AssertShotOutcomeStats(shooterStats, keeperStats, 1, 0, 0, scores ? 0 : 1);
        Assert.That(match.gameData.stats.homeTeamStats.totalGoals, Is.EqualTo(scores ? 1 : 0));
        if (scores) AssertKeeperOwnGoal(awayGK.playerName);
    }

    private void AssertKeeperOwnGoal(string keeperName)
    {
        Assert.That(match.homeScorers.Select(goal => goal.scorer), Is.EqualTo(new[] { keeperName + " (OG)" }));
    }

    private void AssertShotOutcomeStats(MatchManager.PlayerStats shooterStats, MatchManager.PlayerStats keeperStats,
        int onTarget, int blocked, int goals, int saves)
    {
        Assert.That(shooterStats.shotsAttempted, Is.EqualTo(1));
        Assert.That(shooterStats.shotsOnTarget, Is.EqualTo(onTarget));
        Assert.That(shooterStats.shotsBlocked, Is.EqualTo(blocked));
        Assert.That(shooterStats.goals, Is.EqualTo(goals));
        Assert.That(keeperStats.attemptsSaved, Is.EqualTo(saves));
        Assert.That(match.gameData.stats.homeTeamStats.totalShotsOnTarget, Is.EqualTo(onTarget));
        Assert.That(match.gameData.stats.homeTeamStats.totalShotsBlocked, Is.EqualTo(blocked));
    }
}
