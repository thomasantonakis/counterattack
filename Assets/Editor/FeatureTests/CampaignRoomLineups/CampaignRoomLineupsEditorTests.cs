using System.Reflection;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;

public sealed class CampaignRoomLineupsEditorTests
{
    [TestCase(1, true, 6)]
    [TestCase(12, true, 6)]
    [TestCase(14, false, 3)]
    public void LegacyRosterKeepsJerseyBasedRolesAndSlots(int jersey, bool goalkeeper, int tackling)
    {
        var player = new GameObject("Legacy Room token");
        try
        {
            var token = player.AddComponent<PlayerToken>();
            token.InitializeAttributesFromRoster(new MatchManager.RosterPlayer { saving = 6, tackling = 3 }, jersey);
            Assert.That(token.IsGoalKeeper, Is.EqualTo(goalkeeper));
            Assert.That(token.tackling, Is.EqualTo(tackling));
            Assert.That(token.jerseyNumber, Is.EqualTo(jersey));
            Assert.That(typeof(PlayerToken).GetProperty("FormationSlot", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(token), Is.EqualTo(jersey));
        }
        finally
        {
            Object.DestroyImmediate(player);
        }
    }

    [Test]
    public void LegacyCampaignCheckpointDoesNotInterpretPositionKeysAsDraftJerseys()
    {
        var checkpoint = JsonConvert.DeserializeObject<CampaignMatchCheckpoint>(
            "{\"homeLineup\":[12,2,3,14,5,6,7,8,9,10,11,1,13,4,15,16,17,18]}");
        Assert.That(typeof(CampaignMatchCheckpoint).GetProperty("UsesDraftJerseys", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(checkpoint), Is.False);
    }
}
