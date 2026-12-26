using System.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed class TutorialDraftInspectorTests
{
    private TutorialDraftScenario scenario;

    [SetUp]
    public void SetUp() => scenario = Object.Instantiate(Resources.Load<TutorialDraftScenario>("TutorialDraftScenario"));

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(scenario);

    [Test]
    public void DestinationMenuShowsEveryOutfieldJerseyWithoutShortcutMarkers()
    {
        var labels = scenario.rounds.SelectMany(r => r.picks)
            .Select(TutorialDraftScenarioEditor.DestinationLabel).ToArray();
        var expected = from team in new[] { "Home", "Away" }
                       from shirt in Enumerable.Range(2, 15)
                       where shirt != 12
                       select $"{team} · Jersey {shirt}";
        CollectionAssert.AreEquivalent(expected, labels);
    }

    [Test]
    public void MoveDealAndPickIndependently()
    {
        var picks = scenario.rounds[0].picks;
        var first = picks[0];
        var second = picks[1];
        var firstPosition = first.displayPosition;
        var secondPosition = second.displayPosition;
        Assert.AreNotEqual(firstPosition, secondPosition);
        TutorialDraftScenarioEditor.SwapDisplay(first, second);
        Assert.AreEqual(secondPosition, first.displayPosition);
        Assert.AreSame(first, picks[0]);
        Assert.AreEqual(firstPosition, second.displayPosition);
        TutorialDraftScenarioEditor.MovePick(picks, 1, 2);
        Assert.AreSame(second, picks[2]);
        Assert.AreEqual(firstPosition, second.displayPosition);
        scenario.ValidateScenario();
    }

    [Test]
    public void ReplaceOrExchangePlayersAndShirtsAcrossRounds()
    {
        var picks = scenario.rounds.SelectMany(r => r.picks).ToArray();
        var a = picks[1];
        var b = picks[5];
        var original = a.player;
        var replacement = b.player;
        TutorialDraftScenarioEditor.ReplacePlayer(picks, a, replacement);
        Assert.AreEqual(original, b.player);
        Assert.AreEqual(replacement, a.player);
        TutorialDraftScenarioEditor.ReplacePlayer(picks, b, "Aguayo");
        Assert.AreEqual("Aguayo", b.player);
        var destination = (b.team, b.shirt);
        TutorialDraftScenarioEditor.SwapAssignments(a, b);
        Assert.AreEqual(destination, (a.team, a.shirt));
        scenario.ValidateScenario();
    }
}
