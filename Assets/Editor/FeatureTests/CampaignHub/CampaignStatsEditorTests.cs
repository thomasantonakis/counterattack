using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

[Category("CampaignHub")]
public sealed class CampaignStatsEditorTests
{
    [Test]
    public void StatsDefaultAndThreeClickSortRespectAllTieBreakers()
    {
        CampaignPlayerStatRow Row(string name, int goals, int assists, int apps) =>
            new(1, name, "Club", new CampaignPlayerStatistics { Goals = goals, Assists = assists, Appearances = apps });
        var rows = new[] { Row("A", 4, 1, 8), Row("B", 3, 2, 4), Row("C", 4, 1, 3), Row("D", 1, 5, 6), Row("E", 0, 0, 1) };
        var order = new CampaignStatsSort();
        string Names() => string.Concat(order.Order(rows).Select(row => row.Player));
        Assert.That(Names(), Is.EqualTo("DCABE"));
        order.Click(CampaignStatsColumn.Goals);
        Assert.That(Names(), Is.EqualTo("CABDE"));
        order.Click(CampaignStatsColumn.Goals);
        Assert.That(Names(), Is.EqualTo("EDBCA"));
        order.Click(CampaignStatsColumn.Goals);
        Assert.That(Names(), Is.EqualTo("DCABE"));
        order.Click(CampaignStatsColumn.Appearances);
        Assert.That(Names(), Is.EqualTo("ADBCE"));
    }

    [Test]
    public void WorkingCopyDoesNotChangeTheManualSaveAndBothIncludeStatistics()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var store = new CampaignSaveStore(folder);
        try
        {
            var setup = new CampaignSetup
            {
                Format = CampaignFormat.WorldCup, TeamCount = 16, TeamName = "Greece", InternationalTeam = "Greece"
            };
            var slot = store.Create(setup, null, out var saved);
            saved.PlayerStats[0] = new() { [2] = new() { Goals = 2, RedCards = 1 } };
            store.SaveWorkingCopy(slot, saved);

            var copy = Path.Combine(folder, "Working", slot.ToString("N") + ".json");
            var snapshot = JObject.Parse(File.ReadAllText(copy));
            Assert.That((int)snapshot["playerStats"]["0"]["2"]["goals"], Is.EqualTo(2));
            Assert.That(store.Load(slot).PlayerStats, Is.Empty);
            Assert.That(store.Browse(out _).Count, Is.EqualTo(1));

            store.Save(slot, saved);
            var loaded = store.Load(slot);
            Assert.That(loaded.PlayerStats[0][2].Goals, Is.EqualTo(2));
            Assert.That(loaded.PlayerStats[0][2].RedCards, Is.EqualTo(1));
            Assert.That(new CampaignHubData(loaded).PlayerStats(0).Single(row => row.Jersey == 2).Stats.Goals, Is.EqualTo(2));
            Assert.That(new CampaignHubData(loaded).PlayerStats(1).All(row => row.Stats.Goals == 0), Is.True);

            saved.PlayerStats[0][2].Goals = 7;
            store.SaveWorkingCopy(slot, saved);
            Assert.That((int)JObject.Parse(File.ReadAllText(copy))["playerStats"]["0"]["2"]["goals"], Is.EqualTo(7));
            Assert.That(store.Load(slot).PlayerStats[0][2].Goals, Is.EqualTo(2));

            store.Delete(slot);
            Assert.That(File.Exists(copy), Is.False);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }
}
