using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

[Category("CampaignDraft")]
public sealed class CampaignDraftEditorTests
{
    [Test]
    public void DealIsUniqueAndUsesTheExistingKeeperPriority()
    {
        var draft = CreateDraft();
        var dealt = draft.Teams.SelectMany(team => new[] { team.GoalkeeperAt(1), team.GoalkeeperAt(12) }).ToArray();
        Assert.That(dealt.Distinct().Count(), Is.EqualTo(8));
        Assert.That(draft.Teams.All(team => team.GoalkeeperAt(1).Saving > team.GoalkeeperAt(12).Saving), Is.True);
        Assert.That(draft.Teams.Select(team => team.Name), Is.EqualTo(new[] { "My Club", "Team 1", "Team 2", "Team 3" }));
        Assert.That(draft.Teams.All(team => team.Picks == 0), Is.True);
    }

    [Test]
    public void DraftRotatesEachRoundAndRemovesEverySelection()
    {
        var draft = CreateDraft();
        var order = new int[4];
        for (int round = 0; round < CampaignDraft.Rounds; round++)
        {
            for (int pick = 0; pick < order.Length; pick++)
            {
                int team = draft.CurrentTeamIndex;
                if (round == 0) order[pick] = team;
                Assert.That(team, Is.EqualTo(order[(round + pick) % order.Length]));
                Assert.That(draft.Round, Is.EqualTo(round + 1));
                var card = draft.Available.Last();
                if (team == CampaignDraft.HumanTeamIndex)
                {
                    Assert.That(draft.TryHumanPick(card, 12), Is.False);
                    Assert.That(draft.TryHumanPick(card), Is.True);
                }
                else
                {
                    Assert.That(draft.TryHumanPick(card), Is.False);
                    Assert.That(draft.TryCpuPick(team, card), Is.True);
                }
                Assert.That(draft.Available, Has.No.Member(card));
                Assert.That(draft.Teams[team].Picks, Is.EqualTo(round + 1));
            }
        }

        Assert.That(order, Is.EquivalentTo(new[] { 0, 1, 2, 3 }));
        Assert.That(draft.FirstRoundOrder, Is.EqualTo(order));
        Assert.That(draft.IsComplete, Is.True);
        Assert.That(draft.Available, Is.Empty);

        var human = draft.Teams[CampaignDraft.HumanTeamIndex];
        var first = human.OutfielderAt(2);
        Assert.That(draft.SwapHumanJerseys(1, 2), Is.False);
        Assert.That(draft.SwapHumanJerseys(2, 4), Is.True);
        Assert.That(human.OutfielderAt(4), Is.SameAs(first));
        Assert.That(draft.Confirm(), Is.True);
        Assert.That(draft.SwapHumanJerseys(4, 2), Is.False);
    }

    [Test]
    public void CpuScoresTheEntireRemainingPoolAndRejectsStalePicks()
    {
        var draft = CreateDraft();
        if (draft.CurrentTeamIndex == 0)
            Assert.That(draft.TryHumanPick(draft.Available[0]), Is.True);
        int cpu = draft.CurrentTeamIndex;
        var context = draft.GetCpuPickContext();
        Assert.That(context.VisiblePlayers, Is.EquivalentTo(draft.Available));
        var player = CampaignDraft.ChooseCpuPlayer(context);
        Assert.That(draft.TryCpuPick((cpu % 3) + 1, player), Is.False);
        Assert.That(draft.TryCpuPick(cpu, player), Is.True);
        Assert.That(draft.Teams[cpu].Outfielders.Single(), Is.SameAs(player));
        Assert.That(draft.TryCpuPick(draft.CurrentTeamIndex, player), Is.False);
    }

    [Test]
    public void HumanCanMoveAnOutfielderToAnEmptyJerseyWhileDrafting()
    {
        var draft = CreateDraft();
        while (draft.CurrentTeamIndex != CampaignDraft.HumanTeamIndex)
            Assert.That(draft.TryCpuPick(draft.CurrentTeamIndex, draft.Available[0]), Is.True);

        var card = draft.Available[0];
        Assert.That(draft.TryHumanPick(card, 2), Is.True);
        Assert.That(draft.SwapHumanJerseys(2, 1), Is.False);
        Assert.That(draft.SwapHumanJerseys(2, 18), Is.True);
        Assert.That(draft.Teams[0].OutfielderAt(2), Is.Null);
        Assert.That(draft.Teams[0].OutfielderAt(18), Is.SameAs(card));
        Assert.That(draft.Teams[0].Picks, Is.EqualTo(1));
    }

    [Test]
    public void FullPoolEvaluatorMatchesSinglePlayerSelectionAndTieBreaking()
    {
        var setup = new CampaignSetup { TeamName = "My Club", TeamCount = 4 };
        var catalog = CampaignDraft.FromCatalog(setup, new Random(11)).Available;
        foreach (int picks in new[] { 0, 5, 10, 15 })
        {
            var context = new DraftDecisions.DraftContext(catalog.Skip(20).Take(12), catalog.Take(picks),
                "Away", picks + 1, 16, 1, 0);
            var expected = DraftDecisions.ChooseOutfielder(DraftDecisions.DraftProfile.Sophisticated, context).SelectedPlayer;
            Assert.That(CampaignDraft.ChooseCpuPlayer(context), Is.SameAs(expected), $"with {picks} roster picks");
        }
    }

    [Test]
    public void OnlyWorldCupSkipsDraft()
    {
        foreach (CampaignFormat format in Enum.GetValues(typeof(CampaignFormat)))
            Assert.That(CampaignDraft.NeedsDraft(format), Is.EqualTo(format != CampaignFormat.WorldCup));
    }

    private static CampaignDraft CreateDraft()
    {
        Dictionary<string, string> Fields(string name, int rating) => new Dictionary<string, string>
        {
            ["Name"] = name, ["Nationality"] = "England", ["Type"] = "TableTopia",
            ["Pace"] = "4", ["Dribbling"] = "4", ["Heading"] = "4", ["Aerial"] = "4",
            ["HighPass"] = "4", ["Resilience"] = "4", ["Shooting"] = "4", ["Tackling"] = "4",
            ["Saving"] = rating.ToString(), ["Handling"] = "4"
        };
        return new CampaignDraft("My Club", 4,
            Enumerable.Range(1, 64).Select(index => new Player(Fields($"Player {index}", 4))),
            Enumerable.Range(1, 8).Select(index => new Goalkeeper(Fields($"Goalkeeper {index}", index))),
            new Random(394));
    }
}
