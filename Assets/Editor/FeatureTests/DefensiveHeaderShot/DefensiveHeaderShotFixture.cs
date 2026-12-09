using System.Collections;
using System.Linq;
using CounterAttack.Online;
using NUnit.Framework;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunDefensiveHeaderShot(int side, string outcome)
    {
        Board(side);
        Invoke(grid, "LoadPrecomputedShootingPaths");
        var header = match.shotManager.headerManager;
        var shot = match.shotManager;
        bool atOriginalAttackingEnd = outcome is "wrong-end" or "catch";
        int goalSide = atOriginalAttackingEnd ? side : -side;
        var landing = Hex(13 * goalSide);
        Place(attacker, landing);
        Place(defender, outcome == "catch" ? Hex(0, 10) : Hex(13 * goalSide, 1));
        Place(awayGK, outcome == "catch" ? Hex(14 * goalSide) : Hex(5 * side, 7));
        Place(homeGK, outcome == "keeper-jumped" ? Hex(14 * goalSide) : Hex(-16 * side, 3));
        var passer = Token("High passer", true, false, 2);
        Place(passer, Hex(0));
        attacker.heading = 2;
        defender.heading = 6;
        awayGK.aerial = 6;
        PlayerToken secondAttacker = null;
        PlayerToken secondDefender = null;
        if (outcome == "four-player")
        {
            secondAttacker = Token("Second attacker", true, false, 3);
            Place(secondAttacker, Hex(13 * goalSide, -1));
            secondDefender = Token("Second defender", false, false, 4);
            Place(secondDefender, Hex(14 * goalSide));
            homeGK.handling = 4;
            homeGK.saving = 8;
            EnableForAuthoredPresentation(shot);
        }
        ball.PlaceAtCell(landing);
        match.SetLastToken(passer);
        match.SetHangingPass("aerial");
        match.ClearLiveActionAvailabilityForStopPlay();
        Subscribe(header);

        var statsHost = Child("Inactive scorer display dependency");
        match.matchStatsUI = statsHost.AddComponent<MatchStatsUI>();
        match.matchStatsUI.enabled = false;
        var goal = Add<GoalFlowManager>();
        goal.hexGrid = grid;
        goal.playerTokenManager = match.playerTokenManager;
        goal.movementPhaseManager = movement;
        match.goalFlowManager = goal;
        header.goalFlowManager = goal;
        shot.goalFlowManager = goal;
        Invoke(goal, "BindPitchPositions");

        var oob = Add<OutOfBoundsManager>();
        oob.hexGrid = grid;
        oob.ball = ball;
        oob.finalThirdManager = match.finalThirdManager;
        oob.playerTokenManager = match.playerTokenManager;
        header.outOfBoundsManager = oob;

        yield return header.StartCoroutine(header.FindEligibleHeaderTokens(landing));
        if (outcome == "keeper-jumped")
        {
            yield return Until(() => header.isWaitingForAttackerSelection, "original attack can nominate its keeper");
            Assert.That(header.attEligibleToHead, Is.EquivalentTo(new[] { attacker, homeGK }));
            LegacyKey("A");
        }
        else if (secondAttacker != null)
        {
            yield return Until(() => header.isWaitingForAttackerSelection, "both original attackers may jump");
            Assert.That(header.attEligibleToHead, Is.EquivalentTo(new[] { attacker, secondAttacker }));
            LegacyKey("A");
        }
        else if (atOriginalAttackingEnd)
        {
            yield return Until(() => header.isWaitingForHeaderAtGoal, "original attack can declare a shot");
            input.TryExecuteSyntheticHexClick(Hex(19 * side), "Original attacking header", out _);
        }

        yield return Until(() => header.isWaitingForDefenderSelection, "defense can nominate");
        var winner = outcome == "catch" ? awayGK : defender;
        input.TryExecuteSyntheticHexClick(winner.currentHex, "Defensive header", out _);
        if (secondDefender != null)
            input.TryExecuteSyntheticHexClick(secondDefender.currentHex, "Second defender jumps", out _);
        LegacyKey("Return");
        yield return Until(() => header.isWaitingForHeaderRoll && header.tokenRolling == attacker, "original attacker rolls");
        header.PerformHeaderRoll(1);
        if (outcome == "keeper-jumped")
        {
            yield return Until(() => header.isWaitingForHeaderRoll && header.tokenRolling == homeGK, "original keeper jumps");
            header.PerformHeaderRoll(2);
        }
        if (secondAttacker != null)
        {
            yield return Until(() => header.isWaitingForHeaderRoll && header.tokenRolling == secondAttacker, "second attacker rolls");
            header.PerformHeaderRoll(2);
        }
        yield return Until(() => header.isWaitingForHeaderRoll && header.tokenRolling == winner, "defender rolls");
        int winningRoll = outcome == "miss" ? 1 : 4;
        header.PerformHeaderRoll(winningRoll);
        if (secondDefender != null)
        {
            yield return Until(() => header.isWaitingForHeaderRoll && header.tokenRolling == secondDefender, "second defender rolls");
            header.PerformHeaderRoll(2);
        }

        yield return Until(() => header.isWaitingForHeaderAtGoal || header.isWaitingForHeaderTargetSelection
            || shot.isWaitingForSaveandHoldScenario, "winning header advances");
        Assert.That(match.teamInAttack, Is.EqualTo(MatchManager.TeamInAttack.Away));
        Assert.That(match.LastTokenToTouchTheBallOnPurpose, Is.SameAs(winner));
        Assert.That(match.gameData.stats.awayTeamStats.totalPossessionWon, Is.EqualTo(1));
        var winnerStats = match.gameData.stats.GetPlayerStats(winner);
        Assert.That(winnerStats.aerialChallengesInvolved, Is.EqualTo(1));
        Assert.That(winnerStats.aerialChallengesWon, Is.EqualTo(1));
        if (outcome == "catch")
        {
            Assert.That(shot.isWaitingForSaveandHoldScenario, Is.True);
            Assert.That(ball.GetCurrentHex(), Is.SameAs(winner.currentHex));
            yield break;
        }

        Assert.That(header.isWaitingForHeaderAtGoal, Is.EqualTo(!atOriginalAttackingEnd));
        if (!atOriginalAttackingEnd)
        {
            Assert.That(header.IsInstructionExpectingHomeTeam(), Is.False);
            Assert.That(header.OnlineHeaderTargets, Is.EquivalentTo(landing.HeadingPaths.Keys));
            Assert.That(header.OnlineHeaderTargets.All(target => target.isInGoal == goalSide), Is.True);
            var raisedTarget = typeof(HexCell).GetProperty("IsRaisedGoalTarget", Private);
            Assert.That(header.OnlineHeaderTargets.All(target => (bool)raisedTarget.GetValue(target)), Is.True);

            if (outcome == "pass")
                LegacyKey("H");
            else
                input.TryExecuteSyntheticHexClick(Hex(19 * goalSide), "Defensive winner shoots", out _);
        }

        if (outcome is "pass" or "wrong-end")
        {
            yield return Until(() => header.isWaitingForHeaderTargetSelection, "headed clearance opens");
            Assert.That(header.challengeWinner, Is.SameAs(winner));
            Assert.That(match.gameData.stats.awayTeamStats.totalShots, Is.Zero);
        }
        else if (outcome is "save" or "four-player")
        {
            yield return Until(() => shot.isWaitingForGKDiceRoll, "keeper who stayed back can save");
            Assert.That(shot.totalShotPower, Is.EqualTo(defender.heading + winningRoll));
            Assert.That(match.gameData.stats.awayTeamStats.totalShotsOnTarget, Is.EqualTo(1));
            Assert.That(goal.isActivated, Is.False);
            Assert.That(winnerStats.shotsAttempted, Is.EqualTo(1));
            Assert.That(winnerStats.shotsOnTarget, Is.EqualTo(1));
            if (secondDefender != null)
            {
                Assert.That(match.gameData.stats.GetPlayerStats(secondDefender).shotsAttempted, Is.Zero);
                shot.PerformGKHeaderSave(5);
                yield return Until(() => shot.isWaitingforHandlingTest, "the keeper beats the winning header");
                shot.StartCoroutine(shot.ResolveHandlingTest(1));
                yield return Until(() => shot.isWaitingForSaveandHoldScenario, "keeper holds the saved header");
                Assert.That(match.gameData.stats.GetPlayerStats(homeGK).attemptsSaved, Is.EqualTo(1));
                Assert.That(winnerStats.shotsOnTarget, Is.EqualTo(1));
                Assert.That(winnerStats.shotsBlocked, Is.Zero);
                Assert.That(winnerStats.goals, Is.Zero);
            }
        }
        else if (outcome == "keeper-jumped")
        {
            yield return Until(() => goal.isActivated, "on-target header scores after keeper jumped");
            Assert.That(shot.isWaitingForGKDiceRoll, Is.False);
            Assert.That(goal.LastCompletedGoalHex, Is.SameAs(Hex(19 * goalSide)));
            Assert.That(match.gameData.stats.GetPlayerStats(defender).goals, Is.EqualTo(1));
            Assert.That(match.gameData.stats.awayTeamStats.totalShotsOnTarget, Is.EqualTo(1));
        }
        else
        {
            yield return Until(() => match.currentState == MatchManager.GameState.WaitingForGoalKickFinalThirds,
                "a natural one gives the original attack a goal kick");
            Assert.That(shot.isWaitingForGKDiceRoll || goal.isActivated, Is.False);
            Assert.That(match.gameData.stats.awayTeamStats.totalShotsOffTarget, Is.EqualTo(1));
        }
    }

    public IEnumerator RunOnlineDefensiveHeaderShot(int side)
    {
        var authority = OnlineGroundBoard(side, true, false, out var protocol, out _);
        Invoke(grid, "LoadPrecomputedShootingPaths");
        var header = match.shotManager.headerManager;
        var landing = Hex(-13 * side);
        Place(attacker, landing);
        Place(defender, Hex(-13 * side, 1));
        Place(homeGK, Hex(-16 * side, 3));
        ball.PlaceAtCell(landing);
        match.SetLastToken(attacker);
        attacker.heading = 2;
        defender.heading = 6;
        match.ClearLiveActionAvailabilityForStopPlay();

        void Submit(string connection, string action) => OnlineAccepted(authority, connection,
            protocol.LastAcceptedSequence(connection == "home" ? OnlineTeam.Home : OnlineTeam.Away) + 1, action);

        header.StartCoroutine(header.FindEligibleHeaderTokens(landing));
        yield return Until(() => authority.Capture().stage == "header.defenders", "away nominates its challenger");
        Submit("away", OnlineGroundPassAuthority.HeaderPlayerAction(OnlineRollPublication.ActorId(defender)));
        Submit("away", OnlineGroundPassAuthority.HeaderConfirmAction);

        yield return Until(() => header.isWaitingForHeaderRoll && header.tokenRolling == attacker, "original attack rolls");
        RigOnlineLongRoll(1);
        Submit("home", OnlineGroundPassAuthority.HeaderRollAction);
        yield return Until(() => header.isWaitingForHeaderRoll && header.tokenRolling == defender, "original defense rolls");
        RigOnlineLongRoll(4);
        Submit("away", OnlineGroundPassAuthority.HeaderRollAction);

        yield return Until(() => authority.Capture().stage == "header.goal-choice", "defensive winner gets the shot choice");
        var state = authority.Capture();
        var goalAction = OnlineGroundPassAuthority.HeaderGoalAction(-19 * side, 0);
        Assert.That(state.owner, Is.EqualTo("Away"));
        Assert.That(state.legalActions, Does.Contain(OnlineGroundPassAuthority.HeaderPassAction));
        Assert.That(state.legalActions, Does.Contain(goalAction));
        Assert.That(authority.Submit("home", OnlineGroundCommand(state,
            protocol.LastAcceptedSequence(OnlineTeam.Home) + 1, goalAction)).Status, Is.EqualTo(OnlineCommandStatus.WrongTeam));

        Submit("away", goalAction);
        yield return Until(() => authority.Capture().stage == "shot.header.save", "original attack now owns the keeper save");
        Assert.That(authority.Capture().owner, Is.EqualTo("Home"));
        Assert.That(match.shotManager.totalShotPower, Is.EqualTo(10));
    }
}
