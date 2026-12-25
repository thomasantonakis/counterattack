using System;
using System.Linq;
using System.Reflection;
using CounterAttack.Online;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;

public sealed class PlayerAppearanceTests
{
    [TestCase("outfield_players", false)]
    [TestCase("goalkeepers", true)]
    public void EveryCardKeepsItsDlcAndResolvesAllFiveFields(string resource, bool keeper)
    {
        var rows = Resources.Load<TextAsset>(resource).text.TrimStart('\uFEFF')
            .Split(new[]{'\r','\n'}, StringSplitOptions.RemoveEmptyEntries);
        var headers = rows[0].Split(',');
        var cards = OnlineDraftCatalog.Load().Where(c => c.goalkeeper == keeper).ToArray();
        Assert.AreEqual(rows.Length - 1, cards.Length);
        for (int i = 0; i < cards.Length; i++)
        {
            var cells = rows[i + 1].Split(',');
            Assert.AreEqual(headers.Length, cells.Length);
            string Field(string key) => cells[Array.IndexOf(headers, key)];
            var card = cards[i];
            Assert.AreEqual(Field("Name").Trim(), card.name);
            Assert.AreEqual(Field("entitlement_id"), card.EntitlementId);
            var look = PlayerAppearance.Find(card.name, keeper);
            Assert.NotNull(look, card.name);
            Assert.AreEqual(Field("hair_type"), look.HairType.ToString());
            Assert.AreEqual(Field("facial_type"), look.FacialType.ToString());
            Assert.AreEqual(Field("skincolor").ToUpperInvariant(), "#" + ColorUtility.ToHtmlStringRGB(look.SkinColor));
            Assert.AreEqual(Field("hair_color").ToUpperInvariant(), "#" + ColorUtility.ToHtmlStringRGB(look.HairColor));
            Assert.AreEqual(Field("facial_color").ToUpperInvariant(), "#" + ColorUtility.ToHtmlStringRGB(look.FacialColor));
            Assert.That(JsonConvert.SerializeObject(card), Does.Not.Contain("Appearance").And.Not.Contain("EntitlementId"));
        }
    }

    [TestCase("Baez", 2, false)]
    [TestCase("Kuzmic", 1, true)]
    public void LegacyRosterResolvesLocallyWithoutChangingSaveShape(string name, int jersey, bool goalkeeper)
    {
        var roster = JsonConvert.DeserializeObject<MatchManager.RosterPlayer>("{\"name\":\"" + name + "\"}");
        var go = new GameObject("Appearance lookup");
        go.SetActive(false);
        try
        {
            var token = go.AddComponent<PlayerToken>();
            token.InitializeAttributesFromRoster(roster, jersey);
            Assert.AreEqual(goalkeeper, token.isGk);
            Assert.NotNull(token.Appearance);
            Assert.AreSame(PlayerAppearance.Find(name, goalkeeper), token.Appearance);
            Assert.That(JsonConvert.SerializeObject(roster), Does.Not.Contain("Appearance"));
            Assert.IsNull(PlayerAppearance.Find("Unknown custom player", false));
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    [Test]
    public void CompatibilityIgnoresOnlyCosmeticsAndKeepsLiveOwnership()
    {
        const string data = "Name,Pace,skincolor,facial_type,facial_color,hair_type,hair_color,entitlement_id\r\n" +
            "Test,6,#AB8855,None,#221100,Bald,#111111,players_expansion\r\n";
        string Strip(string method, string text) => (string)typeof(ContentEntitlementCatalog)
            .GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, new object[] { "goalkeepers", text });
        const string live = "Name,Pace,entitlement_id\nTest,6,players_expansion\n";
        Assert.AreEqual(live, Strip("WithoutAppearance", data));
        Assert.AreEqual(live, Strip("WithoutAppearance", live));
        Assert.AreEqual("Name,Pace\nTest,6\n", Strip("WithoutMetadata", data));
        Assert.AreNotEqual(live, Strip("WithoutAppearance", data.Replace("players_expansion", "base")));
        Assert.AreNotEqual(live, Strip("WithoutAppearance", data.Replace("Test,6", "Test,5")));
    }
}
