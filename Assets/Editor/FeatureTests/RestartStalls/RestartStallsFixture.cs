using System.Collections;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    /// <summary>A goalkeeper holds the ball and everybody on that side jumped for the last header, so nobody there may move.</summary>
    public IEnumerator RunKeeperHoldsWhereNobodyMayMove(int side, bool othersCanMove)
    {
        Board(side);
        match.ChangePossession();
        Place(attacker, Hex(14 * side, -4));
        Place(defender, othersCanMove ? Hex(-12 * side, 2) : Hex(0, 10));
        Place(homeGK, othersCanMove ? Hex(-16 * side) : Hex(0, -10));
        ball.PlaceAtCell(awayGK.currentHex);
        match.SetLastToken(awayGK);
        var finalThirds = match.finalThirdManager;
        finalThirds.headerManager.attackerWillJump.Add(attacker);
        finalThirds.headerManager.defenderWillJump.Add(awayGK);
        Subscribe(finalThirds);

        finalThirds.TriggerSaveAndHoldFinalThirds();
        Assert.That(finalThirds.isActivated, Is.True, "the phase goes on");
        if (othersCanMove)
        {
            Assert.That(finalThirds.isWaitingForWhatToDo, Is.False, "the other side moves first");
            for (int team = 0; team < 2; team++)
            {
                yield return null;
                Invoke(finalThirds, "OnKeyReceived", new KeyPressData(KeyCode.Return, false, false, false));
            }
        }
        yield return Until(() => finalThirds.isWaitingForWhatToDo, "the goalkeeper chooses what to do with the ball");
        Assert.That(finalThirds.isActivated, Is.True);
    }

    /// <summary>The goalkeeper holds the shot that was the last added action, so the whistle goes.</summary>
    public IEnumerator RunKeeperHoldsTheLastShotOfTheHalf(int side, bool snapshot)
    {
        yield return KeeperSavesTheLastShotOfTheHalf(side, snapshot);
        var shot = match.shotManager;
        shot.StartCoroutine(shot.ResolveHandlingTest(2));
        yield return PastResults(() => shot.isWaitingForSaveandHoldScenario || match.currentState == MatchManager.GameState.MatchEnded, "the goalkeeper holds the ball");
        Assert.That(shot.isWaitingForSaveandHoldScenario, Is.False, "nobody chooses anything after the whistle");
        yield return NothingIsLeftOpenAfterTheWhistle();
    }

    /// <summary>The goalkeeper spills the shot that was the last added action, so the whistle goes wherever the ball ends.</summary>
    public IEnumerator RunKeeperSpillsTheLastShotOfTheHalf(int side, string end)
    {
        yield return KeeperSavesTheLastShotOfTheHalf(side, false);
        var shot = match.shotManager;
        PrepareForBallsThatGoOut();
        shot.StartCoroutine(shot.ResolveHandlingTest(6));
        yield return PastResults(() => loose.isWaitingForDirectionRoll, "the goalkeeper spills the ball");
        bool corner = end == "corner";
        int direction = corner == (side == 1) ? 4 : 1; // Towards the goal it is a corner, the other way it stays in play.
        loose.PerformDirectionRoll(direction + 1);
        if (!corner)
        {
            yield return PastResults(() => loose.isWaitingForDistanceRoll, "the distance roll");
            var landing = loose.outOfBoundsManager.CalculateInaccurateTarget(awayGK.currentHex, direction, 2);
            Assert.That(landing.isOutOfBounds, Is.False);
            if (end == "attacker") Place(Token("Team-mate", true, false, 9), landing);
            if (end == "defender") Place(defender, landing);
            loose.PerformDistanceRoll(2);
        }
        yield return PastResults(() => match.currentState == MatchManager.GameState.MatchEnded, "the whistle goes");
        yield return NothingIsLeftOpenAfterTheWhistle();
    }

    /// <summary>A snapshot goes wide. It also ends its Movement Phase, which was the last added action, so the whistle goes.</summary>
    public IEnumerator RunLastSnapshotGoesWide(int side)
    {
        yield return AimTheLastShotOfTheHalf(side, true);
        var shot = match.shotManager;
        PrepareForBallsThatGoOut();
        int seed = 0;
        do Random.InitState(++seed); while (Random.Range(1, 7) == 3);
        Random.InitState(seed); // 3 hits the camera, and this board has none.
        shot.StartCoroutine(shot.StartShotRoll(1));
        yield return PastResults(() => match.currentState == MatchManager.GameState.MatchEnded, "the whistle goes");
        yield return NothingIsLeftOpenAfterTheWhistle();
    }

    /// <summary>
    /// A dribbler's snapshot is blocked and the loose ball reaches a team-mate outside the penalty area. That dribbler's move is
    /// spent and the side goes on with its next player.
    /// </summary>
    public IEnumerator RunBlockedSnapshotReachesTeammateOutsideTheBox(int side, bool twoForTwo)
    {
        Board(side);
        Invoke(grid, "LoadPrecomputedShootingPaths");
        AttachAuthoredPanels();
        PrepareForBallsThatGoOut();
        var shot = match.shotManager;
        EnableForAuthoredPresentation(shot);
        Subscribe(movement);
        Subscribe(match.finalThirdManager);
        var teammate = Token("Team-mate", true, false, 10);
        var blocker = Token("Blocker", false, false, 4);
        blocker.tackling = 5;
        Place(attacker, Hex(13 * side, 8));
        Place(teammate, Hex(11 * side, 7));
        Place(defender, Hex(-10 * side, 8));
        Place(blocker, Hex(-10 * side, -8));
        Place(awayGK, Hex(17 * side, 1));
        Assert.That(teammate.currentHex.isInPenaltyBox, Is.Zero);
        ball.PlaceAtCell(attacker.currentHex);

        movement.ActivateMovementPhase();
        movement.CommitToAction();
        movement.isMovementPhaseAttack = !twoForTwo;
        movement.isMovementPhase2f2 = twoForTwo;
        movement.isAwaitingTokenSelection = false;
        movement.selectedToken = attacker;
        movement.isDribblerRunning = true;
        movement.remainingDribblerPace = 2;
        movement.StartCoroutine(movement.MoveTokenToHex(Hex(13 * side, 7), attacker));
        yield return PastResults(() => movement.isWaitingForSnapshotDecision, "the snapshot is offered");
        Place(blocker, Hex(13 * side, 6));
        Invoke(movement, "OnKeyReceived", new KeyPressData(KeyCode.S, false, false, false));

        yield return Until(() => shot.isWaitingforBlockerSelection, "the defence may move one player");
        input.TryExecuteSyntheticHexClick(defender.currentHex, "A player far from the ball", out _);
        yield return Until(() => shot.isWaitingforBlockerMovement, "that player is chosen");
        input.TryExecuteSyntheticHexClick(Hex(-9 * side, 8), "Move that player", out _);
        yield return Until(() => shot.isWaitingForTargetSelection, "the shooter aims");
        input.TryExecuteSyntheticHexClick(Hex(19 * side, -1), "Aim", out _);
        yield return PastResults(() => shot.isWaitingForBlockDiceRoll, "the block roll");
        shot.StartCoroutine(InvokeLegacyShotRoll("StartShotBlockRoll", 6));
        yield return PastResults(() => loose.isWaitingForDirectionRoll, "the shot is blocked");
        int direction = 0;
        while (direction < 6 && loose.outOfBoundsManager.CalculateInaccurateTarget(blocker.currentHex, direction, 2) != teammate.currentHex) direction++;
        Assert.That(direction, Is.LessThan(6), "the team-mate stands in one of the six directions");
        loose.PerformDirectionRoll(direction + 1);
        yield return PastResults(() => loose.isWaitingForDistanceRoll, "the distance roll");
        loose.PerformDistanceRoll(4);
        yield return PastResults(() => !loose.isActivated && !shot.isActivated, "the loose ball is settled");

        Assert.That(ball.GetCurrentHex(), Is.SameAs(teammate.currentHex));
        Assert.That(movement.isActivated && movement.isAwaitingTokenSelection, Is.True, "the side chooses its next player: " + movement.GetDebugStatus());
        Assert.That(twoForTwo ? movement.attackersMovedIn2f2 : movement.attackersMoved, Is.EqualTo(1), "the shot cost one move");
        input.TryExecuteSyntheticHexClick(attacker.currentHex, "The shooter has moved already", out _);
        Assert.That(movement.selectedToken, Is.Not.SameAs(attacker));
        input.TryExecuteSyntheticHexClick(teammate.currentHex, "The team-mate goes on", out _);
        Assert.That(movement.selectedToken, Is.SameAs(teammate));
    }

    private void PrepareForBallsThatGoOut()
    {
        var throwIn = CreateLegacyThrowInManager();
        var oob = Add<OutOfBoundsManager>();
        oob.hexGrid = grid; oob.ball = ball; oob.finalThirdManager = match.finalThirdManager; oob.freeKickManager = match.freeKickManager;
        oob.throwInManager = throwIn; oob.outOfBoundsPushManager = throwIn.outOfBoundsPushManager; oob.playerTokenManager = match.playerTokenManager;
        loose.outOfBoundsManager = match.shotManager.outOfBoundsManager = oob;
    }

    private IEnumerator NothingIsLeftOpenAfterTheWhistle()
    {
        for (int frame = 0; frame < 30; frame++) yield return null;
        Assert.That(match.currentState, Is.EqualTo(MatchManager.GameState.MatchEnded));
        Assert.That(match.extraActionsRemaining, Is.Zero);
        Assert.That(match.shotManager.isActivated || match.shotManager.isWaitingForSaveandHoldScenario, Is.False, "no choice is left open");
        Assert.That(loose.isActivated || movement.isActivated || match.finalThirdManager.isActivated, Is.False, "nobody moves any more");
        Assert.That(match.freeKickManager.isWaitingForKickerSelection || match.freeKickManager.isCornerKick, Is.False, "no corner is set up");
    }

    private IEnumerator KeeperSavesTheLastShotOfTheHalf(int side, bool snapshot)
    {
        yield return AimTheLastShotOfTheHalf(side, snapshot);
        var shot = match.shotManager;
        shot.StartCoroutine(shot.StartShotRoll(3));
        yield return PastResults(() => shot.isWaitingForGKDiceRoll, "the save roll");
        shot.StartCoroutine(InvokeLegacyShotRoll("ResolveGKSavingAttempt", 6, CurrentLegacyShotInteraction()));
        yield return PastResults(() => shot.isWaitingforHandlingTest, "the handling roll");
    }

    private IEnumerator AimTheLastShotOfTheHalf(int side, bool snapshot)
    {
        Board(side);
        Place(attacker, Hex(12 * side));
        Place(defender, Hex(-10 * side, 8));
        Place(awayGK, Hex(16 * side));
        attacker.shooting = 6; awayGK.saving = 10; awayGK.handling = 5;
        ball.PlaceAtCell(attacker.currentHex);
        match.SetLastToken(attacker);
        Invoke(grid, "LoadPrecomputedShootingPaths");
        AttachAuthoredPanels();
        var shot = match.shotManager;
        EnableForAuthoredPresentation(shot);
        Subscribe(match.finalThirdManager);
        match.gameData.gameSettings.numberOfHalfs = 1; // The test board has no live match object, so there is no half-time to walk through.
        match.isHalfExpired = match.extraActionsDetermined = true;
        match.isClockRunning = false;
        match.extraActionsTotal = 3;
        match.extraActionsRemaining = snapshot ? 2 : 1; // The snapshot also ends the Movement Phase that it came from.
        if (snapshot)
        {
            movement.ActivateMovementPhase();
            movement.CommitToAction();
        }
        shot.StartShotProcess(attacker, snapshot ? "snapshot" : "fullPower");
        yield return Until(() => shot.isWaitingforBlockerSelection || shot.isWaitingForTargetSelection, "the shot starts");
        if (shot.isWaitingforBlockerSelection)
        {
            input.TryExecuteSyntheticHexClick(defender.currentHex, "A blocker far from the ball", out _);
            yield return Until(() => shot.isWaitingforBlockerMovement, "the blocker is chosen");
            input.TryExecuteSyntheticHexClick(Hex(-9 * side, 8), "Move the blocker", out _);
        }
        yield return Until(() => shot.isWaitingForTargetSelection, "the shooter aims");
        input.TryExecuteSyntheticHexClick(Hex(19 * side), "Aim", out _);
        yield return Until(() => keeper.isActivated || shot.isWaitingForShotRoll, "the shot is on its way");
        if (keeper.isActivated) LegacyKey("X");
        yield return Until(() => shot.isWaitingForShotRoll, "the shot roll");
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("EndGamePanel")); // Not in this board.
    }

    /// <summary>Regulation time runs out during a high pass, so the added-time roll comes before what happens to the ball.</summary>
    public IEnumerator RunHighPassAtTheEndOfRegulation(int side, bool out_)
    {
        Board(side);
        var throwIn = CreateLegacyThrowInManager();
        var header = match.shotManager.headerManager;
        var oob = Add<OutOfBoundsManager>();
        oob.hexGrid = grid; oob.ball = ball; oob.finalThirdManager = match.finalThirdManager;
        oob.throwInManager = throwIn; oob.outOfBoundsPushManager = throwIn.outOfBoundsPushManager; oob.playerTokenManager = match.playerTokenManager;
        high.outOfBoundsManager = oob;
        Place(attacker, Hex(0, 8)); Place(defender, Hex(2 * side, 8));
        if (!out_) Place(Token("Team-mate", true, false, 9), Hex(-4 * side, -7)); // The passer may not head the ball.
        var aim = Hex(-4 * side, -8);
        int direction = 0;
        while (direction < 5 && oob.CalculateInaccurateTarget(aim, direction, 1).coordinates.z >= aim.coordinates.z) direction++;
        var landing = out_ ? oob.CalculateInaccurateTarget(aim, direction, 6) : aim;
        Assert.That(landing.isOutOfBounds, Is.EqualTo(out_));
        ball.PlaceAtCell(landing);
        match.isHalfExpired = true; match.isClockRunning = false;
        match.extraActionsDetermined = false;
        high.isActivated = true;
        high.currentTargetHex = high.intendedTargetHex = aim;
        high.finalTargetHex = landing;
        high.directionIndex = direction;

        high.StartCoroutine((IEnumerator)Invoke(high, "PostBallMovementHandling"));
        yield return Until(() => match.IsWaitingForExtraActionsRoll, "the added time is rolled first");
        Assert.That(high.isActivated, Is.False);
        Invoke(match, "DetermineExtraActions", (RollInputOverride?)new RollInputOverride { hasOverride = true, roll = 4 });
        yield return Until(() => out_ ? throwIn.isActivated : header.isActivated || movement.isActivated, "play goes on");
        if (!out_) Assert.That(header.hasEligibleAttackers, Is.True, "the player under the ball may still head it");
    }

    /// <summary>Regulation time runs out during a high pass, so the added-time roll comes before what happens to the ball.</summary>
    public IEnumerator RunHighPassAtTheEndOfRegulation(int side, bool out_)
    {
        Board(side);
        var throwIn = CreateLegacyThrowInManager();
        var header = match.shotManager.headerManager;
        var oob = Add<OutOfBoundsManager>();
        oob.hexGrid = grid; oob.ball = ball; oob.finalThirdManager = match.finalThirdManager;
        oob.throwInManager = throwIn; oob.outOfBoundsPushManager = throwIn.outOfBoundsPushManager; oob.playerTokenManager = match.playerTokenManager;
        high.outOfBoundsManager = oob;
        Place(attacker, Hex(0, 8)); Place(defender, Hex(2 * side, 8));
        if (!out_) Place(Token("Team-mate", true, false, 9), Hex(-4 * side, -7)); // The passer may not head the ball.
        var aim = Hex(-4 * side, -8);
        int direction = 0;
        while (direction < 5 && oob.CalculateInaccurateTarget(aim, direction, 1).coordinates.z >= aim.coordinates.z) direction++;
        var landing = out_ ? oob.CalculateInaccurateTarget(aim, direction, 6) : aim;
        Assert.That(landing.isOutOfBounds, Is.EqualTo(out_));
        ball.PlaceAtCell(landing);
        match.isHalfExpired = true; match.isClockRunning = false;
        match.extraActionsDetermined = false;
        high.isActivated = true;
        high.currentTargetHex = high.intendedTargetHex = aim;
        high.finalTargetHex = landing;
        high.directionIndex = direction;

        high.StartCoroutine((IEnumerator)Invoke(high, "PostBallMovementHandling"));
        yield return Until(() => match.IsWaitingForExtraActionsRoll, "the added time is rolled first");
        Assert.That(high.isActivated, Is.False);
        Invoke(match, "DetermineExtraActions", (RollInputOverride?)new RollInputOverride { hasOverride = true, roll = 4 });
        yield return Until(() => out_ ? throwIn.isActivated : header.isActivated || movement.isActivated, "play goes on");
        if (!out_) Assert.That(header.hasEligibleAttackers, Is.True, "the player under the ball may still head it");
    }

    private IEnumerator PastResults(System.Func<bool> condition, string state) => Until(() =>
    {
        if (duelPanel != null && duelPanel.IsComplete) LegacyKey("Escape");
        if (keeper.isActivated) LegacyKey("X");
        return condition();
    }, state);
}
