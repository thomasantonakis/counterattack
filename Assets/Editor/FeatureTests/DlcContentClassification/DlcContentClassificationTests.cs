using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CounterAttack.Online;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;

public sealed class DlcContentClassificationTests
{
    [Test]
    public void BundledCardsKeepTheirDraftTypesAndHaveTheExpectedCommercialPackages()
    {
        var cards = OnlineDraftCatalog.Load();
        Assert.That(cards.Count(card => card.EntitlementId == "base" && !card.goalkeeper), Is.EqualTo(96));
        Assert.That(cards.Count(card => card.EntitlementId == "base" && card.goalkeeper), Is.EqualTo(14));
        Assert.That(cards.Count(card => card.EntitlementId == "players_expansion" && !card.goalkeeper), Is.EqualTo(85));
        Assert.That(cards.Count(card => card.EntitlementId == "players_expansion" && card.goalkeeper), Is.EqualTo(2));
        Assert.That(cards.Count(card => card.EntitlementId == "international_teams" && !card.goalkeeper), Is.EqualTo(288));
        Assert.That(cards.Count(card => card.EntitlementId == "international_teams" && card.goalkeeper), Is.EqualTo(36));
        Assert.That(cards.Length, Is.EqualTo(521));
        Assert.That(cards.Where(card => card.EntitlementId == "players_expansion").Select(card => card.type).Distinct(),
            Is.EqualTo(new[] { "Not TableTopia" }));
    }

    [Test]
    public void NationalSquadsAndBothKitsResolveWithoutAnAdditionalTeamMapping()
    {
        var issues = new List<string>();
        var catalog = ContentEntitlementCatalog.Read(Resources.Load<TextAsset>("dlc-catalog").text, issues);
        Assert.That(issues, Is.Empty);

        var cards = OnlineDraftCatalog.Load();
        var kits = TokenKitCatalog.GetAllPresets();
        var teams = CreateNewGameManager.LoadWorldCupNationalities().Distinct().ToArray();
        Assert.That(teams.Length, Is.EqualTo(18));
        Assert.That(kits.Count, Is.EqualTo(114));
        Assert.That(kits.Count(kit => kit.EntitlementId == "international_teams"), Is.EqualTo(36));
        var inspection = ContentEntitlementCatalog.Inspect(catalog, cards, kits);
        Assert.That(inspection.InternationalTeams.Keys, Is.EquivalentTo(teams));
        Assert.That(inspection.InternationalTeams.Values.Distinct(), Is.EqualTo(new[] { "international_teams" }));
        Assert.That(inspection.Issues, Is.Empty);

        var nonNational = kits.Where(kit => kit.EntitlementId != "international_teams").ToArray();
        // Base membership is curated independently of shirt pattern.
        var baseIds = new[] { "Everton", "Liverpool", "Villarreal", "Ajax", "Betis", "Juventus",
            "gk1", "gk2", "gk3", "gk4", "gk5", "gk6" };
        Assert.That(nonNational.Where(kit => kit.EntitlementId == "base").Select(kit => kit.Id),
            Is.EquivalentTo(baseIds));
        Assert.That(nonNational.Count(kit => kit.EntitlementId == "kits_expansion"), Is.EqualTo(66));
    }

    [Test]
    public void ValidationReportsDuplicateProductsDanglingReferencesAndMixedSquads()
    {
        var issues = new List<string>();
        var catalog = ContentEntitlementCatalog.Read(
            "[{\"entitlement_id\":\"base\",\"display_name\":\"Base\",\"description\":\"Base cards\",\"content_type\":\"base\"}," +
            "{\"entitlement_id\":\"base\",\"display_name\":\"Duplicate\",\"description\":\"Duplicate\",\"content_type\":\"base\"}]", issues);
        Assert.That(issues, Is.EqualTo(new[] { "Duplicate DLC entitlement 'base'." }));

        var cards = new[] { OnlineDraftCatalog.Load().First(card => card.type == "World Cup") };
        var findings = ContentEntitlementCatalog.Inspect(catalog, cards, System.Array.Empty<TokenKitPreset>()).Issues;
        Assert.That(findings, Has.Some.Contains("no DLC catalog entry"));
        Assert.That(findings, Has.Some.Contains("inconsistent World Cup"));
        Assert.That(findings, Has.Some.Contains("requires 16 international outfielders"));
        Assert.That(findings, Has.Some.Contains("must reference one international entitlement"));
    }

    [Test]
    [Category("CpuOnlyKit")]
    public void EntitlementMetadataStaysOutOfTheWireAndLegacyFingerprintInput()
    {
        var card = OnlineDraftCatalog.Load().First();
        var serialized = JsonConvert.SerializeObject(card);
        Assert.That(serialized, Does.Not.Contain("EntitlementId").And.Not.Contain("entitlement_id"));
        var received = JsonConvert.DeserializeObject<OnlineDraftCard>(serialized);
        Assert.That(received.id, Is.EqualTo(card.id));
        Assert.That(received.EntitlementId, Is.Null);

        const string csv = "Name,Type\nTest,World Cup\n";
        Assert.That(WithoutMetadata("outfield_players",
            "Name,Type,entitlement_id\r\nTest,World Cup,international_teams\r\n"), Is.EqualTo(csv));
        Assert.That(WithoutMetadata("outfield_players", csv), Is.EqualTo(csv));
        const string kit = "{\n  \"test\": {\n    \"pattern\": \"Plain\"\n  }\n}";
        Assert.That(WithoutMetadata("Kits/test",
            kit.Replace("    \"pattern\"", "    \"entitlement_id\": \"international_teams\",\n    \"pattern\"")), Is.EqualTo(kit));
        Assert.That(WithoutMetadata("Kits/test",
            kit.Replace("    \"pattern\"", "    \"cpu_only\": true,\n    \"pattern\"")), Is.EqualTo(kit));
        Assert.That(WithoutMetadata("Kits/test",
            kit.Replace("Plain", "Sleeved")), Is.Not.EqualTo(kit));
    }

    private static string WithoutMetadata(string resource, string text) =>
        (string)typeof(ContentEntitlementCatalog).GetMethod("WithoutMetadata", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { resource, text });

    [Test]
    public void CampaignDraftRetainsMetadataAndTournamentStillDrawsSixteenCountries()
    {
        bool originalEnforcement = OfflineContentAccess.Enabled;
        CampaignDraft draft;
        try
        {
            OfflineContentAccess.Enabled = false;
            draft = CampaignDraft.FromCatalog(new CampaignSetup { TeamName = "Test FC", TeamCount = 4 },
                new System.Random(5));
        }
        finally { OfflineContentAccess.Enabled = originalEnforcement; }
        Assert.That(draft.Available.Count, Is.EqualTo(469));
        Assert.That(draft.Available.Any(card => card.EntitlementId == "players_expansion"), Is.True);
        Assert.That(draft.Teams.All(team => !string.IsNullOrEmpty(team.GoalkeeperAt(1).EntitlementId)), Is.True);

        var countries = CreateNewGameManager.LoadWorldCupNationalities().Distinct().ToArray();
        var setup = new CampaignSetup { Format = CampaignFormat.WorldCup, TeamCount = 16, InternationalTeam = "Argentina" };
        var calendar = CampaignScheduleBuilder.Build(setup, countries, new System.Random(7));
        Assert.That(calendar.Teams, Has.Length.EqualTo(16));
        Assert.That(calendar.Teams, Does.Contain("Argentina"));
        Assert.That(calendar.ExcludedCountries, Has.Length.EqualTo(2));
    }
}
