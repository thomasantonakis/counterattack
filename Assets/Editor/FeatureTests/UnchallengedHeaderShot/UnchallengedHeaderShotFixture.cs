using System.Collections;
using System.Linq;
using NUnit.Framework;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunUnchallengedHeaderShot(int side, string outcome)
    {
        Board(side);
        Invoke(grid, "LoadPrecomputedShootingPaths");
        var header = match.shotManager.headerManager;
        int landingX = outcome == "out-of-range" ? 0 : 13 * side;
        var landing = Hex(landingX);
        Place(attacker, landing);
        var selected = Token("Selected attacker", true, false, 3);
        Place(selected, Hex(landingX, 1));
        attacker.heading = selected.heading = 4;
        var eligible = new[] { attacker, selected };
        PlayerToken third = null;
        if (outcome == "shot-two")
        {
            third = Token("Third eligible attacker", true, false, 4);
            Place(third, Hex(landingX, -1));
            eligible = new[] { attacker, selected, third };
        }
        var passer = Token("Passer", true, false, 2);
        Place(passer, Hex(9 * side, 6));
        Place(awayGK, Hex(16 * side, 3));
        ball.PlaceAtCell(landing);
        match.SetLastToken(passer);
        match.SetHangingPass("aerial");
        match.ClearLiveActionAvailabilityForStopPlay();
        Subscribe(header);

        yield return header.StartCoroutine(header.FindEligibleHeaderTokens(landing));
        Assert.That(header.isWaitingForControlOrHeaderDecision, Is.True);
        Assert.That(header.defEligibleToHead, Is.Empty);
        Assert.That(header.attEligibleToHead, Is.EquivalentTo(eligible));

        if (outcome == "control")
        {
            LegacyKey("B");
            yield return Until(() => header.iswaitingForChallengeWinnerSelection, "choose one attacker to control");
            Assert.That(header.isWaitingForControlRoll || header.isWaitingForHeaderAtGoal, Is.False);
            input.TryExecuteSyntheticHexClick(selected.currentHex, "Unchallenged ball control", out _);
            yield return Until(() => header.isWaitingForControlRoll, "the selected attacker rolls for control");
            Assert.That(header.challengeWinner, Is.SameAs(selected));
            Assert.That(header.attackerWillJump, Is.Empty);
            Assert.That(header.iswaitingForChallengeWinnerSelection, Is.False);
            yield break;
        }

        LegacyKey("H");
        yield return Until(() => header.isWaitingForHeaderAtGoal || header.iswaitingForChallengeWinnerSelection,
            "free header opens the appropriate decision");
        bool inRange = outcome != "out-of-range";
        Assert.That(landing.CanHeadFrom, Is.EqualTo(inRange));
        Assert.That(header.isWaitingForHeaderAtGoal, Is.EqualTo(inRange),
            "A free header from a shooting hex must offer a shot before beginning pass selection.");
        if (inRange)
        {
            var targets = header.OnlineHeaderTargets;
            var raisedTarget = typeof(HexCell).GetProperty("IsRaisedGoalTarget", Private);
            bool IsRaised(HexCell target) => (bool)raisedTarget.GetValue(target);
            Assert.That(targets, Is.EquivalentTo(landing.HeadingPaths.Keys));
            Assert.That(targets, Is.Not.Empty);
            Assert.That(targets.All(target => target.isInGoal != 0 && IsRaised(target)), Is.True);

            if (outcome == "cancel")
            {
                header.CleanUpHeader();
                yield return null;
                yield return null;
                Assert.That(targets.All(target => !IsRaised(target)), Is.True);
                Assert.That(header.isWaitingForHeaderAtGoal || header.isWaitingForAttackerSelection
                    || header.iswaitingForChallengeWinnerSelection || header.isWaitingForHeaderTargetSelection, Is.False);
                yield break;
            }

            if (outcome == "pass")
            {
                LegacyKey("H");
                Assert.That(targets.All(target => !IsRaised(target)), Is.True);
            }
            else
            {
                input.TryExecuteSyntheticHexClick(Hex(19 * side), "Unchallenged header", out _);
                yield return Until(() => header.isWaitingForAttackerSelection, "declared shot opens attacker nominations");
                if (third != null)
                    input.TryExecuteSyntheticHexClick(attacker.currentHex, "Unchallenged header", out _);
                input.TryExecuteSyntheticHexClick(selected.currentHex, "Unchallenged header", out _);
                if (third != null)
                    input.TryExecuteSyntheticHexClick(third.currentHex, "Unchallenged header", out _);
                Assert.That(header.attackerWillJump, Is.EquivalentTo(third == null
                    ? new[] { selected } : new[] { attacker, selected }));

                LegacyKey("Return");
                if (third != null)
                {
                    yield return Until(() => header.isWaitingForHeaderRoll && header.tokenRolling == attacker,
                        "first attacker rolls");
                    header.PerformHeaderRoll(new RollInputOverride { hasOverride = true, roll = 2 });
                }
                yield return Until(() => header.isWaitingForHeaderRoll && header.tokenRolling == selected,
                    "selected attacker rolls");
                header.PerformHeaderRoll(new RollInputOverride { hasOverride = true, roll = 5 });
                yield return Until(() => match.shotManager.isWaitingForGKDiceRoll,
                    "highest-scoring header reaches the goalkeeper save");
                Assert.That(match.LastTokenToTouchTheBallOnPurpose, Is.SameAs(selected));
                Assert.That(match.shotManager.totalShotPower, Is.EqualTo(9));
                Assert.That(match.gameData.stats.homeTeamStats.totalShotsOnTarget, Is.EqualTo(1));
                Assert.That(targets.All(target => !IsRaised(target)), Is.True);
                yield break;
            }
        }

        yield return Until(() => header.iswaitingForChallengeWinnerSelection, "free pass asks for one eligible attacker");
        input.TryExecuteSyntheticHexClick(selected.currentHex, "Unchallenged header", out _);
        yield return Until(() => header.isWaitingForHeaderTargetSelection, "headed-pass targets are available");
        Assert.That(header.attackerWillJump, Is.EqualTo(new[] { selected }));
        Assert.That(header.challengeWinner, Is.SameAs(selected));
        Assert.That(header.isWaitingForHeaderRoll, Is.False);
    }

    public IEnumerator RunFailedControlScatterGoal(int side, bool ownGoal)
    {
        Board(side);
        var header = match.shotManager.headerManager;
        int goalSide = ownGoal ? -side : side;
        var controllerHex = Hex(18 * goalSide);
        var goalHex = Hex(19 * goalSide);
        Place(attacker, controllerHex);
        Place(homeGK, Hex(-5 * side, 6));
        Place(awayGK, Hex(5 * side, 6));
        var passer = Token("High passer", true, false, 2);
        Place(passer, Hex(10 * goalSide));
        ball.PlaceAtCell(controllerHex);
        match.SetLastToken(passer);
        match.SetHangingPass("aerial");
        match.ClearLiveActionAvailabilityForStopPlay();
        EnableForAuthoredPresentation(header);

        var statsHost = Child("Inactive scorer display dependency");
        match.matchStatsUI = statsHost.AddComponent<MatchStatsUI>();
        match.matchStatsUI.enabled = false;
        var goal = Add<GoalFlowManager>();
        goal.hexGrid = grid;
        goal.playerTokenManager = match.playerTokenManager;
        goal.movementPhaseManager = movement;
        loose.goalFlowManager = goal;
        match.goalFlowManager = goal;
        Invoke(goal, "BindPitchPositions");

        yield return header.StartCoroutine(header.FindEligibleHeaderTokens(controllerHex));
        Assert.That(header.isWaitingForControlOrHeaderDecision, Is.True);
        LegacyKey("B");
        yield return Until(() => header.isWaitingForControlRoll, "the only eligible attacker controls");
        Assert.That(header.challengeWinner, Is.SameAs(attacker));
        Assert.That(match.LastTokenToTouchTheBallOnPurpose, Is.SameAs(passer), "Selection alone is not a touch.");

        _ = header.PerformControlRoll(1);
        yield return Until(() => loose.isWaitingForDirectionRoll, "failed control starts the scatter");
        Assert.That(match.LastTokenToTouchTheBallOnPurpose, Is.SameAs(attacker));
        int direction = Enumerable.Range(0, 6)
            .Single(index => loose.CalculateDirectionalTarget(controllerHex, index, 1) == goalHex);
        loose.PerformDirectionRoll(direction + 1);
        yield return Until(() => loose.isWaitingForDistanceRoll, "scatter is ready for distance");
        loose.PerformDistanceRoll(1);
        yield return Until(() => !loose.isActivated, "scatter enters the goal and completes");

        Assert.That(goal.LastCompletedGoalHex, Is.SameAs(goalHex));
        Assert.That(match.gameData.stats.homeTeamStats.totalGoals, Is.EqualTo(ownGoal ? 0 : 1));
        Assert.That(match.gameData.stats.awayTeamStats.totalGoals, Is.EqualTo(ownGoal ? 1 : 0));
        Assert.That(match.gameData.stats.GetPlayerStats(passer).goals, Is.Zero);
        Assert.That(match.gameData.stats.GetPlayerStats(attacker).goals, Is.EqualTo(ownGoal ? 0 : 1));
        var goalEvent = (ownGoal ? match.awayScorers : match.homeScorers).Single();
        Assert.That(goalEvent.scorerKey, Is.EqualTo(MatchManager.GetStableTokenKey(attacker)));
        if (ownGoal) Assert.That(goalEvent.scorer, Does.EndWith("(OG)"));
    }
}
