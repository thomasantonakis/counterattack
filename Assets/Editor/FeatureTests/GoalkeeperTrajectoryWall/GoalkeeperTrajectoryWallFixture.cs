using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunTrajectoryWallPass(int side, bool firstTime, bool inside, bool success)
    {
        Board(side);
        AttachAuthoredPanels();
        duelPanel.resultSeconds = 0.1f;
        EnableForAuthoredPresentation(ground);
        EnableForAuthoredPresentation(ftp);

        HexCell origin = inside ? Hex(14 * side, 5) : Hex(0, 3);
        HexCell target = inside ? Hex(10 * side, 5) : Hex(6 * side, 3);
        HexCell contact = inside ? Hex(12 * side, 5) : Hex(4 * side, 3);
        HexCell keeperStart = inside ? Hex(12 * side, 8) : Hex(4 * side, 6);
        HexCell pushedTo = inside ? Hex(12 * side, 4) : Hex(4 * side, 2);
        var occupant = Token("Wall contact occupant", true, false, 10);
        Place(attacker, origin);
        Place(occupant, contact);
        Place(awayGK, keeperStart);
        awayGK.saving = 8;
        ball.PlaceAtCell(origin);
        match.SetLastToken(attacker);
        Assert.That(keeper.IsGoalkeeperOwnPenaltyHex(awayGK, keeperStart), Is.False);

        if (firstTime)
        {
            match.TriggerFTP();
            FtpClick(target);
            FtpClick(target);
            LegacyKey("X");
            yield return Until(() => ftp.isWaitingForDefenderSelection, "FTP defender movement");
            LegacyKey("X");
        }
        else
        {
            match.TriggerStandardPass();
            ClickPass(target);
            ClickPass(target);
        }

        yield return Until(() => firstTime ? ftp.isWaitingForDiceRoll : ground.isWaitingForDiceRoll, "keeper wall roll");
        Assert.That(duelPanel.IsOpen, Is.True);
        Assert.That(duelPanel.singlePlayer.attribute.text, Is.EqualTo(inside
            ? "Saving 8 -1 = 7 (Distance Penalty)" : "Tackling 0"));
        Assert.That(duelPanel.singlePlayer.guidance.text, Is.EqualTo(inside ? "Success: roll 3–6" : "Success: roll 6"));

        int roll = inside ? (success ? 3 : 2) : (success ? 6 : 5);
        if (firstTime)
            typeof(FirstTimePassManager).GetMethod("PerformFTPInterceptionRolls", Private, null,
                new[] { typeof(int?) }, null).Invoke(ftp, new object[] { (int?)roll });
        else
            ground.PerformGroundInterceptionDiceRoll(roll);

        yield return Until(() => !ftp.isActivated && !ground.isActivated && !ball.IsCellMoveInProgress, "wall pass resolves");
        Assert.That(awayGK.currentHex, Is.SameAs(success ? contact : keeperStart));
        Assert.That(occupant.currentHex, Is.SameAs(success ? pushedTo : contact));
        Assert.That(ball.GetCurrentHex(), Is.SameAs(success ? contact : target));
        Assert.That(match.LastTokenToTouchTheBallOnPurpose, Is.SameAs(success ? awayGK : attacker));
        if (success)
        {
            var expected = inside ? MatchManager.GameState.ActivateFinalThirdsAfterSave : MatchManager.GameState.AnyOtherScenario;
            Assert.That(match.currentState, Is.EqualTo(expected));
            Assert.That(match.shotManager.isWaitingForSaveandHoldScenario, Is.EqualTo(inside));
            Assert.That(match.finalThirdManager.isActivated, Is.False);
            if (!inside) Assert.That(movement.isAvailable && ground.isAvailable && longBall.isAvailable, Is.True);
        }
    }

    public IEnumerator RunTrajectoryZoiPass(int side, bool keeperInside)
    {
        Board(side);
        AttachAuthoredPanels();
        duelPanel.resultSeconds = 0.1f;
        EnableForAuthoredPresentation(ground);
        HexCell origin = Hex(12 * side, 1);
        HexCell target = Hex(12 * side, 6);
        HexCell keeperHex = Hex((keeperInside ? 13 : 11) * side, 3);
        Place(attacker, origin);
        Place(awayGK, keeperHex);
        awayGK.saving = 7;
        awayGK.tackling = 0;
        ball.PlaceAtCell(origin);
        match.SetLastToken(attacker);

        match.TriggerStandardPass();
        ClickPass(target);
        ClickPass(target);
        yield return Until(() => ground.isWaitingForDiceRoll, "keeper's ordinary ZOI roll");
        Assert.That(duelPanel.title.text, Is.EqualTo("Ground Pass Interception"));
        Assert.That(duelPanel.singlePlayer.attribute.text, Is.EqualTo(keeperInside ? "Saving 7" : "Tackling 0"));
        ground.PerformGroundInterceptionDiceRoll(keeperInside ? 3 : 6);

        yield return Until(() => !ground.isActivated && !ball.IsCellMoveInProgress, "ball travels to keeper's feet");
        Assert.That(awayGK.currentHex, Is.SameAs(keeperHex));
        Assert.That(ball.GetCurrentHex(), Is.SameAs(keeperHex));
        Assert.That(match.LastTokenToTouchTheBallOnPurpose, Is.SameAs(awayGK));
        Assert.That(match.shotManager.isWaitingForSaveandHoldScenario, Is.EqualTo(keeperInside));
        Assert.That(match.currentState, Is.EqualTo(keeperInside
            ? MatchManager.GameState.ActivateFinalThirdsAfterSave : MatchManager.GameState.AnyOtherScenario));
    }

    public IEnumerator RunTrajectoryZoiShot(int side, bool freeKick)
    {
        Board(side);
        AttachAuthoredPanels();
        duelPanel.resultSeconds = 0.1f;
        var shot = match.shotManager;
        EnableForAuthoredPresentation(shot);
        var origin = Hex(8 * side, 10);
        var keeperHex = Hex(12 * side, 9);
        var path = new List<HexCell> { Hex(13 * side, 9) };
        Place(attacker, origin);
        Place(awayGK, keeperHex);
        attacker.shooting = 6;
        ball.PlaceAtCell(origin);
        match.SetLastToken(attacker);

        Invoke(shot, "ResetShotProcess");
        shot.shooter = attacker;
        shot.isActivated = true;
        shot.shotType = freeKick ? "freeKick" : "fullPower";
        shot.targetHex = Hex(19 * side);
        Set(shot, "trajectoryPath", path);
        if (freeKick) shot.StartCoroutine(shot.StartShotRoll(4));
        else shot.StartCoroutine((IEnumerator)Invoke(shot, "StartInterceptionPhase"));

        yield return Until(() => shot.isWaitingForBlockDiceRoll, "ZOI-only shot block");
        Assert.That(shot.isWaitingForOutsideBoxGKShotDecision, Is.False);
        Assert.That(shot.GetInstructions(), Does.Contain("Tackling: 0"));
        var block = typeof(ShotManager).GetMethod("StartShotBlockRoll", Private, null,
            new[] { typeof(RollInputOverride?) }, null);
        var jackpot = new RollInputOverride { hasOverride = true, roll = 6, isJackpot = true };
        shot.StartCoroutine((IEnumerator)block.Invoke(shot, new object[] { jackpot }));
        yield return Until(() => loose.isWaitingForDirectionRoll, "successful shot block produces scatter");
        Assert.That(awayGK.currentHex, Is.SameAs(keeperHex));
        Assert.That(awayGK.isSentOff, Is.False);
    }

    public IEnumerator RunTrajectoryShotSave(int side, bool header)
    {
        Board(side);
        AttachAuthoredPanels();
        duelPanel.resultSeconds = 0.1f;
        var shot = match.shotManager;
        EnableForAuthoredPresentation(shot);
        var origin = Hex(14 * side, 7);
        var target = Hex(19 * side);
        var contact = Hex(12 * side, 7);
        var occupant = Token("Shot contact occupant", true, false, 10);
        Place(attacker, origin);
        Place(occupant, contact);
        Place(awayGK, Hex(12 * side, 9));
        attacker.shooting = 4;
        awayGK.saving = 7;
        awayGK.handling = 6;
        ball.PlaceAtCell(origin);
        match.SetLastToken(attacker);
        var path = new List<HexCell> { Hex(12 * side, 8), Hex(12 * side, 6), contact, target };

        if (header)
        {
            origin.HeadingPaths = new Dictionary<HexCell, List<HexCell>> { [target] = path };
            shot.ProcessHeaderAtGoal(attacker, 8, target);
            Assert.That(shot.isWaitingForGKDiceRoll, Is.True);
            shot.PerformGKHeaderSave(4);
        }
        else
        {
            Invoke(shot, "ResetShotProcess");
            shot.shooter = attacker;
            shot.shotType = "fullPower";
            shot.isActivated = true;
            shot.targetHex = target;
            Set(shot, "trajectoryPath", path);
            shot.StartCoroutine((IEnumerator)Invoke(shot, "StartInterceptionPhase"));
            yield return Until(() => shot.isWaitingForShotRoll, "legal wall save lets the shooter roll");
            Assert.That(shot.isWaitingForOutsideBoxGKShotDecision, Is.False);
            shot.StartCoroutine(shot.StartShotRoll(4));
            yield return Until(() => shot.isWaitingForGKDiceRoll, "legal wall save prompts keeper");
            shot.StartCoroutine(InvokeLegacyShotRoll("ResolveGKSavingAttempt", 4, CurrentLegacyShotInteraction()));
        }

        yield return Until(() => shot.isWaitingforHandlingTest, "legal wall save asks for handling");
        Assert.That(ball.GetCurrentHex(), Is.SameAs(contact));
        Assert.That(awayGK.currentHex, Is.SameAs(contact));
        Assert.That(occupant.currentHex, Is.SameAs(Hex(12 * side, 6)));
        Assert.That(awayGK.isSentOff, Is.False);
        shot.StartCoroutine(shot.ResolveHandlingTest(1));
        yield return Until(() => shot.isWaitingForSaveandHoldScenario, "keeper holds the legal save");
        Assert.That(match.LastTokenToTouchTheBallOnPurpose, Is.SameAs(awayGK));
    }
}
