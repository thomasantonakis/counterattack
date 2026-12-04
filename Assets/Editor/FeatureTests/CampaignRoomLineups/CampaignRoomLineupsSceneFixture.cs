using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;

public static partial class CampaignMatchResumeSceneFixture
{
    public static IEnumerator DraftJerseysSurviveFixtureLaunchResetAndResume() =>
        Run(verifyPrematch: false, verifyDraftJerseys: true);

    private static CampaignDraft CreateSeasonDraft(CampaignSetup setup)
    {
        var random = new System.Random(17);
        typeof(CampaignSetup).GetProperty(nameof(CampaignSetup.CupDraw))
            .SetValue(setup, SeasonCupQualification.ForTeams(setup.TeamCount).Draw(random));
        var draft = CampaignDraft.FromCatalog(setup, random);
        while (!draft.IsComplete)
        {
            var player = draft.Available[0];
            Assert.That(draft.CurrentTeamIndex == CampaignDraft.HumanTeamIndex
                ? draft.TryHumanPick(player) : draft.TryCpuPick(draft.CurrentTeamIndex, player), Is.True);
        }
        Assert.That(draft.Confirm(), Is.True);
        return draft;
    }

    private static void SelectDraftJerseyStarters(CampaignHubMenu hub, bool humanHome)
    {
        var panel = Field<CampaignPrematchPanel>(hub, "prematch");
        var swap = typeof(CampaignPrematchPanel).GetMethod("Swap", BindingFlags.Instance | BindingFlags.NonPublic);
        swap.Invoke(panel, new object[] { humanHome, 0, 11 });
        swap.Invoke(panel, new object[] { humanHome, 3, 13 });
    }

    private static void AssertDraftJerseyLineup(CampaignSave campaign, bool humanHome, bool checkFormation = true)
    {
        var match = MatchManager.Instance;
        var roster = humanHome ? match.gameData.rosters.home : match.gameData.rosters.away;
        Assert.That(roster.Count, Is.EqualTo(CampaignDraft.SquadSize));
        var tokens = match.playerTokenManager.GetPlayingTokens(humanHome);
        var keeper = tokens.Single(t => t.jerseyNumber == 12);
        var outfielder = tokens.Single(t => t.jerseyNumber == 14);
        var shirt12 = campaign.Rosters[0].Players[12];
        var shirt14 = campaign.Rosters[0].Players[14];
        Assert.That(keeper.IsGoalKeeper, Is.True);
        Assert.That(keeper.playerName, Is.EqualTo(shirt12.name));
        Assert.That(keeper.saving, Is.EqualTo(shirt12.saving));
        Assert.That(keeper.handling, Is.EqualTo(shirt12.handling));
        Assert.That(outfielder.IsGoalKeeper, Is.False);
        Assert.That(outfielder.playerName, Is.EqualTo(shirt14.name));
        Assert.That(outfielder.tackling, Is.EqualTo(shirt14.tackling));
        Assert.That(outfielder.shooting, Is.EqualTo(shirt14.shooting));
        Assert.That(match.playerTokenManager.GetAvailableBenchTokens(humanHome).Select(t => t.jerseyNumber),
            Is.EquivalentTo(new[] { 1, 4, 13, 15, 16, 17, 18 }));
        if (checkFormation)
        {
            var direction = humanHome ? match.homeTeamDirection : match.awayTeamDirection;
            var formation = GoalFlowManager.GetResetFormationCoordinatesForDirection(direction);
            Assert.That(keeper.GetCurrentHex().coordinates, Is.EqualTo(formation[0]));
            Assert.That(outfielder.GetCurrentHex().coordinates, Is.EqualTo(formation[3]));
        }

        var stats = UnityEngine.Object.FindAnyObjectByType<MatchStatsUI>(FindObjectsInactive.Include);
        typeof(MatchStatsUI).GetMethod("UpdateDesignerLineupRowFields", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(stats, null);
        var home = Texts("campaignHomeNumberTexts");
        var away = Texts("campaignAwayNumberTexts");
        Assert.That(home.Concat(away).All(text =>
            text.transform.parent.GetComponent<UnityEngine.UI.LayoutElement>().preferredWidth == 60f), Is.True);
        var human = humanHome ? home : away;
        Assert.That(human.Select(text => text.text), Is.EqualTo(new[]
        {
            "12", "2", "3", "14", "8", "6", "7", "5", "9", "10", "11",
            "1", "13", "4", "15", "16", "17", "18"
        }));
        Assert.That(home.Zip(away, (h, a) => h.text != a.text).Any(differ => differ), Is.True);
        var names = Texts(humanHome ? "homeLineupTexts" : "awayLineupTexts");
        Assert.That(names[0].text, Does.Contain(shirt12.name).And.Contain("(GK)"));
        Assert.That(names[3].text, Does.Contain(shirt14.name));

        TMP_Text[] Texts(string field) => (TMP_Text[])typeof(MatchStatsUI)
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(stats);
    }
}
