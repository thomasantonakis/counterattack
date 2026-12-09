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
}
