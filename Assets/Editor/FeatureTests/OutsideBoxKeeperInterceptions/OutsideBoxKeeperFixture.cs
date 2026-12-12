using System.Collections;
using NUnit.Framework;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunOutsideBoxKeeperInterception(string scenario, int side, int roll)
    {
        Board(side);
        AttachAuthoredPanels();
        EnableForAuthoredPresentation(ground);
        EnableForAuthoredPresentation(ftp);
        match.difficulty_level = 2;

        bool quickThrow = scenario.StartsWith("throw");
        bool firstTime = scenario.StartsWith("ftp");
        HexCell origin = quickThrow ? Hex(-14 * side) : Hex(0);
        HexCell target = quickThrow ? Hex(-4 * side) : Hex(0, 5);
        var passer = quickThrow ? homeGK : attacker;
        Place(passer, origin);
        if (quickThrow) Place(attacker, Hex(0, 8));
        ball.PlaceAtCell(origin);
        match.SetLastToken(passer);

        HexCell interceptHex = scenario switch
        {
            "ground" => Hex(1, 3),
            "ftp_path" => Hex(0, 3),
            "ftp_target" => target,
            "throw_path" => Hex(-8 * side),
            "throw_approach" => Hex(-5 * side),
            _ => target
        };
        bool onFtpTarget = scenario == "ftp_target";
        Place(awayGK, firstTime ? Hex(1, interceptHex.coordinates.z) : interceptHex);
        Assert.That(keeper.IsGoalkeeperOwnPenaltyHex(awayGK, awayGK.currentHex), Is.False);
        awayGK.tackling = awayGK.saving = 8; // Saving mirrored into the token's Tackling field by roster loading.

        if (quickThrow) match.TriggerQuickThrowPass();
        else if (firstTime) match.TriggerFTP();
        else match.TriggerStandardPass();

        if (scenario == "throw_target")
        {
            Assert.That(ground.GetLegalGroundPassTargetsForDecisionPreview(), Has.No.Member(target));
            Assert.That(input.TryExecuteSyntheticHexClick(target, "Outside-box keeper test", out _), Is.False);
            Assert.That(ground.currentTargetHex, Is.Null);
            yield break;
        }

        if (firstTime)
        {
            FtpClick(target);
            FtpClick(target);
            LegacyKey("X");
            yield return Until(() => ftp.isWaitingForDefenderSelection, "FTP defender movement");
            FtpClick(awayGK.currentHex);
            FtpClick(interceptHex);
        }
        else
        {
            ClickPass(target);
            ClickPass(target);
        }

        if (scenario == "throw_path" || onFtpTarget)
        {
            yield return Until(() => !ground.isActivated && !ftp.isActivated, "no interception roll required");
            Assert.That(duelPanel.IsOpen, Is.False);
            Assert.That(ball.GetCurrentHex(), Is.SameAs(target));
            Assert.That(match.LastTokenToTouchTheBallOnPurpose, Is.SameAs(onFtpTarget ? awayGK : passer));
            yield break;
        }

        yield return Until(() => firstTime ? ftp.isWaitingForDiceRoll : ground.isWaitingForDiceRoll,
            "outside-box keeper is prompted to roll");
        Assert.That(duelPanel.IsOpen, Is.True);
        Assert.That(duelPanel.title.text, Does.Contain("Interception"));
        Assert.That(duelPanel.singlePlayer.attribute.text, Is.EqualTo("Tackling 0"));
        Assert.That(duelPanel.singlePlayer.guidance.text,
            Is.EqualTo(firstTime ? "Success: roll 5–6" : "Success: roll 6"));

        if (firstTime)
            typeof(FirstTimePassManager).GetMethod("PerformFTPInterceptionRolls", Private, null,
                new[] { typeof(int?) }, null).Invoke(ftp, new object[] { (int?)roll });
        else
            ground.PerformGroundInterceptionDiceRoll(roll);

        bool success = roll >= (firstTime ? 5 : 6);
        yield return Until(() => !ground.isActivated && !ftp.isActivated, "interception resolves");
        Assert.That(ball.GetCurrentHex(), Is.SameAs(success ? interceptHex : target));
        Assert.That(match.LastTokenToTouchTheBallOnPurpose, Is.SameAs(success ? awayGK : passer));
        Assert.That(duelPanel.IsOpen, Is.False);
    }
}
