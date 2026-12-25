using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    /// <summary>
    /// A foul ends the action in a final third as regulation time runs out. The added actions are rolled first,
    /// then the Final Third moves are made, and only then does the free kick start.
    /// </summary>
    public IEnumerator RunFreeKickAfterStoppageRoll(int side)
    {
        Board(side);
        Place(attacker, Hex(12 * side, 3));
        ball.PlaceAtCell(attacker.currentHex);
        Place(defender, Hex(-12 * side));
        Subscribe(match.finalThirdManager);
        var panel = CreateStoppagePanel();
        match.gameObject.SetActive(true);
        movement.ActivateMovementPhase();
        movement.CommitToAction();
        match.isHalfExpired = true;
        match.extraActionsDetermined = false;
        Set(movement, "pendingFreeKickRestartSpot", attacker.currentHex);

        Invoke(movement, "TakeFreeKick");
        Assert.That(match.IsWaitingForExtraActionsRoll, Is.True);
        yield return Until(() => panel.IsAwaitingRoll, "the added actions are rolled first");
        LegacyKey("R");
        Assert.That(match.IsWaitingForExtraActionsRoll, Is.False);
        yield return Until(() =>
        {
            Assert.That(match.freeKickManager.isActivated, Is.False, "the free kick must wait for the Final Third moves");
            return match.finalThirdManager.isActivated;
        }, "the Final Third moves start once the result closes");

        yield return Until(() =>
        {
            if (match.finalThirdManager.isActivated)
            {
                Assert.That(match.freeKickManager.isActivated, Is.False, "the free kick must wait for the Final Third moves");
                // Each team in turn gives up its Final Third moves; between turns nobody takes the key.
                input.TryExecuteSyntheticKeyPress("Return", "Stoppage free kick", out _);
            }
            return match.freeKickManager.isActivated;
        }, "the free kick starts after the Final Third moves");
        Assert.That(match.finalThirdManager.isActivated, Is.False);
        Assert.That(match.freeKickManager.isWaitingForKickerSelection, Is.True);
        Assert.That(ball.GetCurrentHex(), Is.SameAs(attacker.currentHex));
    }

    /// <summary>The panel's own code with plain objects: this rule does not depend on the authored layout.</summary>
    private StoppageActionsPanelController CreateStoppagePanel()
    {
        TMP_Text Text(string name) => Child(name).AddComponent<TextMeshProUGUI>();
        var panel = Child("Stoppage panel").AddComponent<StoppageActionsPanelController>();
        panel.visuals = Child("Stoppage visuals");
        panel.panel = panel.visuals.AddComponent<RectTransform>();
        panel.title = Text("Title");
        panel.situation = Text("Situation");
        panel.rollingTeam = Text("Team");
        panel.rule = Text("Rule");
        panel.result = Text("Result");
        panel.footer = Text("Footer");
        panel.die = Child("Die").AddComponent<DuelDieView>();
        panel.resultSeconds = .3f;
        panel.match = match;
        match.stoppageActionsPanel = panel;
        panel.gameObject.SetActive(true);
        return panel;
    }
}
