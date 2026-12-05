using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class EntitlementEngineTests
{
    private const string International = "international_teams";
    private const string ExtraPlayers = "players_expansion";
    private const string KitsExpansion = "kits_expansion";
    private const string BaseGame = EntitlementManager.BaseGame;

    private static IReadOnlyDictionary<string, ContentEntitlement> Catalog()
    {
        var issues = new List<string>();
        var catalog = ContentEntitlementCatalog.Read(Resources.Load<TextAsset>("dlc-catalog").text, issues);
        Assert.That(issues, Is.Empty);
        return catalog;
    }

    [Test]
    public void BaseGameOnlyStartsWithKnownBaseAndUnknownDlc()
    {
        var catalog = Catalog();
        var mock = new MockEntitlementProvider(catalog.Keys);
        var manager = new EntitlementManager(mock, catalog);
        Assert.That(manager.Status, Is.EqualTo(EntitlementAvailability.Uninitialized));
        Assert.That(manager.GetOwnership(BaseGame), Is.EqualTo(EntitlementOwnership.Owned));
        Assert.That(manager.GetOwnership(International), Is.EqualTo(EntitlementOwnership.Unknown));

        manager.InitializeAsync().GetAwaiter().GetResult();

        Assert.That(manager.IsReady, Is.True);
        Assert.That(manager.GetOwnership(International), Is.EqualTo(EntitlementOwnership.NotOwned));
        Assert.That(manager.GetOwnedEntitlements(), Is.EqualTo(new[] { BaseGame }));
    }

    [Test]
    public void PresetsGrantAndRevokeWithReadOnlySnapshotsAndChangeNotifications()
    {
        var catalog = Catalog();
        var mock = new MockEntitlementProvider(catalog.Keys);
        var manager = new EntitlementManager(mock, catalog);
        manager.InitializeAsync().GetAwaiter().GetResult();
        var baseOnly = manager.GetOwnedEntitlements();
        var observed = new List<IReadOnlyCollection<string>>();
        manager.OwnershipChanged += () => observed.Add(manager.GetOwnedEntitlements());

        mock.SetAllOwned(true);
        Assert.That(manager.GetOwnedEntitlements(), Is.EquivalentTo(catalog.Keys));
        mock.SetAllOwned(true);
        mock.SetOwned(ExtraPlayers, false);
        Assert.That(manager.GetOwnership(ExtraPlayers), Is.EqualTo(EntitlementOwnership.NotOwned));
        Assert.That(manager.IsOwned(International), Is.True);
        mock.SetOwned(ExtraPlayers, true);
        mock.SetAllOwned(false);

        Assert.That(observed.Count, Is.EqualTo(4));
        Assert.That(observed[0], Is.EquivalentTo(catalog.Keys));
        Assert.That(observed[1], Is.EquivalentTo(new[] { BaseGame, International, KitsExpansion }));
        Assert.That(observed[3], Is.EqualTo(baseOnly));
        Assert.That(baseOnly, Is.EqualTo(new[] { BaseGame }));
        Assert.That(((ICollection<string>)baseOnly).IsReadOnly, Is.True);
    }

    [Test]
    public void FailedInitializationAndUnavailableRefreshRecoverWithoutStaleOwnership()
    {
        var catalog = Catalog();
        var mock = new MockEntitlementProvider(catalog.Keys) { FailInitialization = true };
        mock.SetOwned(International, true);
        var manager = new EntitlementManager(mock, catalog);
        var statuses = new List<EntitlementAvailability>();
        manager.StatusChanged += () => statuses.Add(manager.Status);

        manager.InitializeAsync().GetAwaiter().GetResult();
        Assert.That(manager.Status, Is.EqualTo(EntitlementAvailability.Failed));
        Assert.That(manager.LastError, Does.Contain("initialization failure"));
        Assert.That(manager.GetOwnership(International), Is.EqualTo(EntitlementOwnership.Unknown));

        mock.FailInitialization = false;
        manager.InitializeAsync().GetAwaiter().GetResult();
        Assert.That(manager.IsOwned(International), Is.True);

        mock.SimulateUnavailable = true;
        manager.RefreshEntitlementsAsync().GetAwaiter().GetResult();
        Assert.That(manager.Status, Is.EqualTo(EntitlementAvailability.Unavailable));
        Assert.That(manager.GetOwnership(International), Is.EqualTo(EntitlementOwnership.Unknown));
        Assert.That(manager.GetOwnedEntitlements(), Is.EqualTo(new[] { BaseGame }));

        mock.SetOwned(International, false);
        mock.SetOwned(ExtraPlayers, true);
        mock.SimulateUnavailable = false;
        manager.RefreshEntitlementsAsync().GetAwaiter().GetResult();
        Assert.That(manager.GetOwnedEntitlements(), Is.EquivalentTo(new[] { BaseGame, ExtraPlayers }));
        Assert.That(statuses, Is.EqualTo(new[] { EntitlementAvailability.Initializing, EntitlementAvailability.Failed,
            EntitlementAvailability.Initializing, EntitlementAvailability.Ready, EntitlementAvailability.Unavailable,
            EntitlementAvailability.Ready }));
    }

    [UnityTest]
    public IEnumerator DelayedInitializationKeepsOwnershipUnknownAndSharesTheReadySnapshot()
    {
        var catalog = Catalog();
        var mock = new MockEntitlementProvider(catalog.Keys) { InitializationDelayMilliseconds = 100 };
        var manager = new EntitlementManager(mock, catalog);
        mock.SetOwned(International, true);
        int notifications = 0;
        manager.OwnershipChanged += () => notifications++;

        var first = manager.InitializeAsync();
        var second = manager.InitializeAsync();
        Assert.That(manager.Status, Is.EqualTo(EntitlementAvailability.Initializing));
        Assert.That(manager.GetOwnership(International), Is.EqualTo(EntitlementOwnership.Unknown));

        var timeout = Stopwatch.StartNew();
        while ((!first.IsCompleted || !second.IsCompleted) && timeout.ElapsedMilliseconds < 5000) yield return null;
        Assert.That(first.IsCompleted && second.IsCompleted, Is.True);
        first.GetAwaiter().GetResult();
        second.GetAwaiter().GetResult();
        Assert.That(manager.IsOwned(International), Is.True);
        Assert.That(notifications, Is.EqualTo(1));
    }

    [Test]
    public void MissingUnknownAndMalformedIdsStayUnknown()
    {
        var catalog = Catalog();
        var manager = new EntitlementManager(new MockEntitlementProvider(catalog.Keys), catalog);
        manager.InitializeAsync().GetAwaiter().GetResult();

        LogAssert.Expect(LogType.Warning, "[Entitlements] Missing entitlement_id.");
        Assert.That(manager.GetKitOwnership(new TokenKitPreset("unclassified", "Unclassified", null)), Is.EqualTo(EntitlementOwnership.Unknown));
        Assert.That(manager.GetPlayerOwnership(null), Is.EqualTo(EntitlementOwnership.Unknown));
        LogAssert.Expect(LogType.Warning, "[Entitlements] Unknown entitlement_id 'nonexistent'.");
        Assert.That(manager.IsOwned("nonexistent"), Is.False);
        LogAssert.Expect(LogType.Warning, "[Entitlements] Unknown entitlement_id ' International teams '.");
        Assert.That(manager.GetOwnership(" International teams "), Is.EqualTo(EntitlementOwnership.Unknown));

        var issues = new List<string>();
        ContentEntitlementCatalog.Read("[{\"entitlement_id\":\"Malformed ID\"}]", issues);
        Assert.That(issues, Has.Some.Contains("Invalid DLC entitlement identifier"));
    }

    [Test]
    public void NoProviderCannotAuthorizeDlcAndProviderCannotAuthorizeTheBaseGame()
    {
        var catalog = Catalog();
        var manager = new EntitlementManager(null, catalog);
        manager.InitializeAsync().GetAwaiter().GetResult();
        Assert.That(manager.ProviderName, Is.EqualTo("None"));
        Assert.That(manager.Status, Is.EqualTo(EntitlementAvailability.Unavailable));
        Assert.That(manager.GetOwnership(International), Is.EqualTo(EntitlementOwnership.Unknown));
        Assert.That(manager.GetOwnedEntitlements(), Is.EqualTo(new[] { BaseGame }));

        var mock = new MockEntitlementProvider(catalog.Keys);
        mock.SetAllOwned(true);
        var unauthorized = new EntitlementManager(mock, catalog, baseGameAuthorized: false);
        unauthorized.InitializeAsync().GetAwaiter().GetResult();
        Assert.That(unauthorized.GetOwnership(BaseGame), Is.EqualTo(EntitlementOwnership.NotOwned));
    }

    [Test]
    public void CardKitAndTeamQueriesReuseTheValidatedPhaseOneAssociations()
    {
        var catalog = Catalog();
        var cards = OnlineDraftCatalog.Load();
        var kits = TokenKitCatalog.GetAllPresets();
        var inspection = ContentEntitlementCatalog.Inspect(catalog, cards, kits);
        var mock = new MockEntitlementProvider(catalog.Keys);
        var manager = new EntitlementManager(mock, catalog, inspection.InternationalTeams);
        mock.SetOwned(International, true);
        manager.InitializeAsync().GetAwaiter().GetResult();

        var card = cards.First(item => item.country == "Argentina" && item.EntitlementId == International);
        var kit = kits.Single(item => item.Id == "arg");
        Assert.That(manager.GetDraftCardOwnership(card), Is.EqualTo(EntitlementOwnership.Owned));
        Assert.That(manager.GetKitOwnership(kit), Is.EqualTo(EntitlementOwnership.Owned));
        Assert.That(manager.TryGetInternationalTeamEntitlement("argentina", out var entitlement), Is.True);
        Assert.That(entitlement, Is.EqualTo(International));
        Assert.That(manager.GetInternationalTeamOwnership("Argentina"), Is.EqualTo(EntitlementOwnership.Owned));
        Assert.That(manager.GetInternationalTeamOwnership("Unlisted country"), Is.EqualTo(EntitlementOwnership.Unknown));

        var incomplete = ContentEntitlementCatalog.Inspect(catalog, cards, kits.Where(item => item.Id != "args").ToArray());
        var incompleteManager = new EntitlementManager(mock, catalog, incomplete.InternationalTeams);
        incompleteManager.InitializeAsync().GetAwaiter().GetResult();
        Assert.That(incompleteManager.GetDraftCardOwnership(card), Is.EqualTo(EntitlementOwnership.Owned));
        Assert.That(incompleteManager.GetInternationalTeamOwnership("Argentina"), Is.EqualTo(EntitlementOwnership.Unknown));
    }

    [Test]
    public void KitPackGrantAndRefundLeaveBaseKitsOwned()
    {
        var catalog = Catalog();
        var mock = new MockEntitlementProvider(catalog.Keys);
        var manager = new EntitlementManager(mock, catalog);
        var kits = TokenKitCatalog.GetAllPresets();
        var baseKit = kits.Single(kit => kit.Id == "gk1");
        var expansionKit = kits.First(kit => kit.EntitlementId == KitsExpansion);
        manager.InitializeAsync().GetAwaiter().GetResult();

        Assert.That(manager.GetKitOwnership(baseKit), Is.EqualTo(EntitlementOwnership.Owned));
        Assert.That(manager.GetKitOwnership(expansionKit), Is.EqualTo(EntitlementOwnership.NotOwned));
        mock.SetOwned(KitsExpansion, true);
        Assert.That(manager.GetKitOwnership(expansionKit), Is.EqualTo(EntitlementOwnership.Owned));
        Assert.That(manager.GetOwnership(International), Is.EqualTo(EntitlementOwnership.NotOwned));
        mock.SetOwned(KitsExpansion, false);
        Assert.That(manager.GetKitOwnership(expansionKit), Is.EqualTo(EntitlementOwnership.NotOwned));
        Assert.That(manager.GetKitOwnership(baseKit), Is.EqualTo(EntitlementOwnership.Owned));
    }

    [Test]
    public void SharedManagerSurvivesSceneChangesWithoutRecreation()
    {
        var original = SceneManager.GetActiveScene();
        Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
        Assert.That(original.isDirty, Is.False);
        var manager = EntitlementManager.Instance;
        var snapshot = manager.GetOwnedEntitlements();
        try
        {
            string target = original.name == "MainMenu" ? "CampaignSetup" : "MainMenu";
            EditorSceneManager.OpenScene($"Assets/Scenes/{target}.unity", OpenSceneMode.Single);
            Assert.That(EntitlementManager.Instance, Is.SameAs(manager));
            Assert.That(EntitlementManager.Instance.GetOwnedEntitlements(), Is.SameAs(snapshot));
        }
        finally
        {
            if (string.IsNullOrEmpty(original.path))
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            else
                EditorSceneManager.OpenScene(original.path, OpenSceneMode.Single);
        }
    }
}
