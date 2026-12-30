using System.Collections;
using System.Linq;
using CounterAttack.Online;
using NUnit.Framework;

public sealed partial class GoalkeeperBoxEntryFixture
{
    private const string OrangeTarget = "passTargetCommitted";
    private int OrangeTargets => grid.cells.Cast<HexCell>().Count(hex => hex.HighlightReason == OrangeTarget);

    private void OnlyTheTargetIsOrange(HexCell target, string when)
    {
        Assert.That(target.HighlightReason, Is.EqualTo(OrangeTarget), when);
        Assert.That(OrangeTargets, Is.EqualTo(1), when);
    }

    /// <summary>
    /// Confirms a ground pass with one click in Experienced and two in the other levels, then waits a frame for the pitch.
    /// </summary>
    private IEnumerator ConfirmPass(HexCell origin, HexCell target, int level)
    {
        match.difficulty_level = level;
        Place(attacker, origin); ball.PlaceAtCell(origin); match.SetLastToken(attacker);
        EnableForAuthoredPresentation(ground); Subscribe(match.finalThirdManager);
        match.BroadcastSafeEndofMovementPhase(countMovementAction: false, triggerFinalThird: false);
        LegacyKey("P");
        ClickPass(target);
        if (level != 3) ClickPass(target);
        Assert.That(ground.isAwaitingTargetSelection, Is.False, "the pass is confirmed");
        yield return null;
        yield return null;
    }

    private IEnumerator OrangeUntilTheBallArrives(HexCell target)
    {
        yield return Until(() =>
        {
            if (ground.isActivated && ball.GetCurrentHex() != target) OnlyTheTargetIsOrange(target, "the ball is on its way");
            return ball.GetCurrentHex() == target && !ground.isActivated;
        }, "the pass arrives");
        yield return null;
        Assert.That(OrangeTargets, Is.Zero, "nothing is left behind");
    }

    /// <summary>
    /// The short corner of the owner's match. The goalkeeper gets a free move while the pass is on its way, and both managers
    /// have to see where the ball goes.
    /// </summary>
    public IEnumerator RunShortCornerTarget(int side, int level, string goalkeeper)
    {
        Board(side);
        var target = Hex(17 * side, 7);
        Assert.That(target.isInPenaltyBox, Is.Not.Zero);
        bool near = goalkeeper == "goes there";
        if (near) Place(awayGK, target.GetNeighbors(grid).First(hex => hex != null && hex.isInPenaltyBox != 0 && hex.coordinates.z < 7));
        else Place(Token("Receiver", true, false, 7), target);
        yield return ConfirmPass(Hex(18 * side, 12), target, level);
        yield return Until(() => keeper.isActivated, "the goalkeeper gets the free move");
        yield return null;
        OnlyTheTargetIsOrange(target, "the goalkeeper chooses");
        Assert.That(OnlineHexPreview.Capture(grid, ground.currentTargetHex)
            .Any(shown => shown.reason == OrangeTarget && shown.x == target.coordinates.x && shown.z == target.coordinates.z), Is.True,
            "the other manager online gets the same hex");
        Assert.That(grid.highlightedHexes.Contains(target), Is.EqualTo(near), "the colour does not make it a legal move");
        if (near)
        {
            ClickPass(target);
            yield return Until(() => !keeper.isActivated, "the goalkeeper goes to the target");
            Assert.That(awayGK.GetCurrentHex(), Is.SameAs(target));
            yield break;
        }

        input.TryExecuteSyntheticHexClick(target, "Pass target", out _);
        Assert.That(keeper.isActivated && !keeper.IsResolvingMove, Is.True, "the goalkeeper cannot go there");
        if (goalkeeper == "stays") LegacyKey("X");
        else ClickPass(grid.highlightedHexes.First());
        yield return OrangeUntilTheBallArrives(target);
    }

    /// <summary>A pass in open play: nobody near it, or a defender who fails or wins the interception.</summary>
    public IEnumerator RunOpenPlayTarget(int side, int level, string interception)
    {
        Board(side);
        var target = Hex(0, 6);
        if (interception == "nobody") Place(defender, Hex(10 * side, -8));
        else Place(defender, Hex(-side, 3));
        yield return ConfirmPass(Hex(0), target, level);
        if (interception == "nobody")
        {
            OnlyTheTargetIsOrange(target, "the ball leaves");
            yield return OrangeUntilTheBallArrives(target);
            yield break;
        }

        yield return Until(() => ground.isWaitingForDiceRoll, "the defender tries to intercept");
        yield return null;
        OnlyTheTargetIsOrange(target, "the defender rolls");
        ground.PerformGroundInterceptionDiceRoll(interception == "won" ? 6 : 1);
        if (interception == "failed") yield return OrangeUntilTheBallArrives(target);
        else
        {
            yield return Until(() => match.teamInAttack == MatchManager.TeamInAttack.Away, "the interception is won");
            yield return null;
            Assert.That(OrangeTargets, Is.Zero, "the ball does not go there any more");
            yield return Until(() => ball.GetCurrentHex() == defender.currentHex && !ground.isActivated, "the defender has the ball");
            Assert.That(OrangeTargets, Is.Zero);
        }
    }
}
