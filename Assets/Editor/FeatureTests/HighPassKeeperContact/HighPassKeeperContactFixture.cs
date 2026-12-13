using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunHighPassKeeperContact(int side, string scenario)
    {
        Board(side);
        bool outside = scenario == "outside";
        bool empty = scenario == "empty";
        bool surrounded = scenario == "surrounded";
        var landing = Hex((outside ? 11 : 13) * side);
        var keeperOrigin = Hex((outside ? 13 : 11) * side);
        Place(attacker, Hex(0));
        Place(awayGK, keeperOrigin);
        awayGK.aerial = 4;
        var receiver = empty ? null : Token("Cross receiver", true, false, 10);
        if (receiver != null) Place(receiver, landing);

        var neighbors = landing.GetNeighbors(grid);
        var intervening = neighbors.First(hex => HexGridUtils.GetHexStepDistance(keeperOrigin, hex) == 1);
        Place(defender, empty ? Hex(0, 10) : intervening);
        if (surrounded)
        {
            foreach (var hex in neighbors.Where(hex => hex != intervening))
                Place(Token($"Landing neighbor {hex.coordinates}", false, false, match.playerTokenManager.allTokens.Count + 2), hex);
        }
        var nearbyOccupants = neighbors.ToDictionary(hex => hex, hex => hex.GetOccupyingToken());
        ball.PlaceAtCell(landing);
        var header = match.shotManager.headerManager;
        AttachAuthoredPanels();
        EnableForAuthoredPresentation(header);
        yield return header.FindEligibleHeaderTokens(landing);

        if (empty)
        {
            Assert.That(header.isWaitingForControlOrHeaderDecisionDef, Is.True);
            LegacyKey("H");
        }
        else
        {
            yield return Until(() => header.isWaitingForDefenderSelection, "keeper can challenge the landing");
            header.HandleDefenderHeaderSelection(awayGK);
            LegacyKey("Return");
            yield return Until(() => header.isWaitingForHeaderRoll && header.tokenRolling == receiver, "receiver rolls first");
            input.SimulateKeyDataPress(KeyCode.Alpha1, shift: true, ctrl: true);
            yield return Until(() => header.isWaitingForHeaderRoll && header.tokenRolling == awayGK, "keeper rolls second");
            Assert.That(header.headerChallengePanel.defenders[2].attribute.text,
                Does.Contain(outside ? "Heading: 0" : "Aerial: 4-1 = 3"));
            input.SimulateKeyDataPress(KeyCode.Alpha6, shift: true, ctrl: true);
            Assert.That(header.tokenScores[awayGK].totalScore, Is.EqualTo(outside ? 6 : 9));
            yield return Until(() => header.headerChallengePanel.outcome.text.Length > 0, "header result");
            LegacyKey("Escape");
        }

        Assert.That(ball.GetCurrentHex(), Is.SameAs(landing));
        if (outside)
        {
            yield return Until(() => header.isWaitingForHeaderTargetSelection, "outside winner plays a headed pass");
            Assert.That(header.challengeWinner, Is.SameAs(awayGK));
            Assert.That(awayGK.currentHex, Is.SameAs(keeperOrigin));
            Assert.That(receiver.currentHex, Is.SameAs(landing));
            Assert.That(match.shotManager.isWaitingForSaveandHoldScenario, Is.False);
        }
        else
        {
            yield return Until(() => match.shotManager.isWaitingForSaveandHoldScenario, "keeper catches and holds");
            Assert.That(awayGK.currentHex, Is.SameAs(landing));
            Assert.That(landing.GetOccupyingToken(), Is.SameAs(awayGK));
            Assert.That(keeperOrigin.GetOccupyingToken(), Is.Null);
            Assert.That(match.attackHasPossession && match.CanGoalkeeperHandle(awayGK), Is.True);
            if (receiver != null)
            {
                Assert.That(receiver.currentHex.GetOccupyingToken(), Is.SameAs(receiver));
                Assert.That(receiver.currentHex.isOutOfBounds, Is.False);
                Assert.That(receiver.currentHex.isInGoal, Is.Zero);
                Assert.That(HexGridUtils.GetHexStepDistance(landing, receiver.currentHex), Is.EqualTo(surrounded ? 2 : 1));
                if (!surrounded) Assert.That(receiver.currentHex.coordinates.x * side, Is.GreaterThan(landing.coordinates.x * side));
            }
        }

        foreach (var pair in nearbyOccupants.Where(pair => pair.Value != null))
            Assert.That(pair.Key.GetOccupyingToken(), Is.SameAs(pair.Value));
        Assert.That(match.teamInAttack, Is.EqualTo(MatchManager.TeamInAttack.Away));
    }
}
