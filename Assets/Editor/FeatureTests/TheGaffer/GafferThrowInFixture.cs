using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    /// <summary>
    /// At a person's pace a manager looks again while the taker is still in the air. The board has not changed by then, and
    /// against the owner Ted Lasso sent two players to the ball.
    /// </summary>
    public IEnumerator RunGafferChoosesOneThrowInTaker(int side, string name)
    {
        Board(side);
        match.difficulty_level = 3;
        var spot = Hex(0, 12 * side);
        Place(attacker, Hex(-4 * side, 8 * side));
        Place(Token("Second", true, false, 2), Hex(4 * side, 8 * side));
        Place(Token("Third", true, false, 3), Hex(0, 6 * side));
        Place(defender, Hex(0, -8 * side));
        ball.PlaceAtCell(spot);
        var throwIn = CreateLegacyThrowInManager();
        var manager = new QuickManager(new ManagerTactics { name = name, generation = AIManager.GafferGeneration(name) }, 1) { explains = true };
        yield return OfferThrowIn(throwIn, spot);

        var chosen = new List<PlayerToken>();
        const System.Reflection.BindingFlags Constant = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        float pause = (float)typeof(RoomDecisionManager).GetField("GafferPause", Constant).GetValue(null);
        var describe = typeof(RoomDecisionManager).GetMethod("DescribeSituation", Constant);
        var snapshot = new GameplayInstructionSnapshot { manager = nameof(ThrowInManager), expectedTeam = "Home", expectedInput = "Click" };
        float next = 0, end = Time.time + 4f;
        // The turns of a manager in Room: a look every frame, but not during the pause after a choice.
        while (Time.time < end && !movement.isActivated)
        {
            var context = new RoomDecisionContext();
            throwIn.PopulateRoomDecisionContext(context);
            if (Time.time >= next && context.actions.Count > 0)
            {
                long situation = (long)describe.Invoke(null, new object[] { match, snapshot, context.actions.Count });
                var choice = manager.Choose(match, true, context.actions, situation);
                if (choice != null)
                {
                    var taker = choice.actor != null ? choice.actor : choice.targetToken;
                    chosen.Add(taker);
                    next = Time.time + pause;
                    input.TryExecuteSyntheticTokenClick(taker, "Gaffer throw-in test", out _);
                }
            }
            if (match.finalThirdManager.isActivated) yield return ForfeitLegacyFinalThirds();
            yield return null;
        }
        Assert.That(chosen.Count, Is.EqualTo(1), string.Join(", ", chosen.Select(token => token?.name)));
        // A second taker would land up to a second later.
        float later = Time.time + 1.2f;
        yield return Until(() => Time.time > later, "time for a second taker to arrive");
        Assert.That(throwIn.selectedThrower, Is.SameAs(chosen[0]));
        Assert.That(match.playerTokenManager.allTokens.Count(token => token.currentHex == spot), Is.EqualTo(1), "one player on the throw-in");
        Assert.That(MandatoryThrowInMovements(), Is.EqualTo(1));
    }
}
