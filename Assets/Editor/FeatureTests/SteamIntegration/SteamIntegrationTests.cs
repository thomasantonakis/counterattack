using System;
using System.Collections.Generic;
using CounterAttack.SteamIntegration;
using CounterAttack.Online;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed class SteamIntegrationTests
{
    // Fixture IDs exercise parsing only. The native Steam client is never created.
    private const uint BaseApp = 900001;
    private const uint InternationalApp = 900002;
    private const uint CardsApp = 900003;
    private const uint KitsApp = 900004;
    private const string International = "international_teams";
    private const string Cards = "players_expansion";
    private const string Kits = "kits_expansion";
    private FakeSteam client;
    private SteamPlatform platform;
    private SteamEntitlementProvider provider;
    private EntitlementManager manager;
    private IReadOnlyDictionary<string, ContentEntitlement> catalog;
    private SteamProductMapping mapping;

    [SetUp]
    public void SetUp()
    {
        var issues = new List<string>();
        catalog = ContentEntitlementCatalog.Read(Resources.Load<TextAsset>("dlc-catalog").text, issues);
        Assert.That(issues, Is.Empty);
        mapping = SteamProductMapping.Parse(Configuration().ToString(), catalog, out string error);
        Assert.That(mapping, Is.Not.Null, error);
        client = new FakeSteam();
        platform = new SteamPlatform(client, BaseApp, restartThroughSteam: true);
        provider = new SteamEntitlementProvider(platform, mapping);
        manager = new EntitlementManager(provider, catalog);
    }

    [TearDown]
    public void TearDown()
    {
        platform.Dispose();
        provider.Dispose();
    }

    [TestCase("missing")]
    [TestCase("malformed")]
    [TestCase("missing-base")]
    [TestCase("base-placeholder")]
    [TestCase("duplicate-dlc-app")]
    [TestCase("duplicate-key")]
    [TestCase("dlc-matches-base")]
    [TestCase("dlc-placeholder")]
    [TestCase("unknown-product")]
    [TestCase("missing-dlc")]
    [TestCase("bad-eos-identity")]
    public void IncompleteOrConflictingConfigurationDoesNotConfirmOwnership(string scenario)
    {
        var config = Configuration();
        var dlc = (JObject)config["dlc"];
        switch (scenario)
        {
            case "missing-base": config.Remove("base_app_id"); break;
            case "base-placeholder": config["base_app_id"] = 480; break;
            case "duplicate-dlc-app": dlc[Kits] = CardsApp; break;
            case "dlc-matches-base": dlc[Kits] = BaseApp; break;
            case "dlc-placeholder": dlc[Kits] = 0; break;
            case "unknown-product": dlc.Remove(Kits); dlc["world_cup"] = KitsApp; break;
            case "missing-dlc": dlc.Remove(Kits); break;
            case "bad-eos-identity": config["eos_ticket_identity"] = "epic online services"; break;
        }
        string json = scenario switch
        {
            "missing" => null,
            "malformed" => "{",
            "duplicate-key" => config.ToString().Insert(1, "\"base_app_id\":900005,"),
            _ => config.ToString()
        };
        var invalid = SteamProductMapping.Parse(json, catalog, out string error);
        Assert.That(invalid, Is.Null);
        using var missingProvider = new SteamEntitlementProvider(null, invalid, error);
        var commercial = new EntitlementManager(missingProvider, catalog);
        Initialize(commercial);
        Assert.That(commercial.Status, Is.EqualTo(EntitlementAvailability.Failed));
        Assert.That(commercial.GetOwnership(EntitlementManager.BaseGame), Is.EqualTo(EntitlementOwnership.Unknown));
        Assert.That(commercial.GetOwnership(International), Is.EqualTo(EntitlementOwnership.Unknown));
        Assert.That(commercial.GetOwnedEntitlements(), Is.Empty);
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void PublishesCompleteSteamOwnershipThroughExistingManager(bool ownsInternational, bool ownsOtherPacks)
    {
        client.Grants.Add(BaseApp);
        if (ownsInternational) client.Grants.Add(InternationalApp);
        if (ownsOtherPacks) client.Grants.UnionWith(new[] { CardsApp, KitsApp });
        Initialize(manager);

        Assert.That(manager.GetOwnership(EntitlementManager.BaseGame), Is.EqualTo(EntitlementOwnership.Owned));
        Assert.That(manager.GetOwnership(International), Is.EqualTo(ownsInternational ? EntitlementOwnership.Owned : EntitlementOwnership.NotOwned));
        Assert.That(manager.IsOwned(Cards), Is.EqualTo(ownsOtherPacks));
        Assert.That(manager.IsOwned(Kits), Is.EqualTo(ownsOtherPacks));
        Assert.That(mapping.TryGetAppId("world_cup", out _), Is.False);
        Assert.That(mapping.TryGetAppId("argentina", out _), Is.False);
        Assert.That(client.InitCount, Is.EqualTo(1));
    }

    [TestCase("no-client")]
    [TestCase("init-failed")]
    [TestCase("wrong-app")]
    [TestCase("no-user")]
    [TestCase("relaunch")]
    public void NoSteamContextDoesNotLookLikeAConfirmedDenial(string scenario)
    {
        if (scenario == "no-client") client.IsInstalledAndRunning = false;
        if (scenario == "init-failed") client.CanInitialize = false;
        if (scenario == "wrong-app") client.AppId = BaseApp + 1;
        if (scenario == "no-user") client.SignedInUserId = 0;
        if (scenario == "relaunch") client.Relaunch = true;

        Initialize(manager);
        Assert.That(manager.Status, Is.EqualTo(EntitlementAvailability.Unavailable));
        Assert.That(manager.GetOwnership(EntitlementManager.BaseGame), Is.EqualTo(EntitlementOwnership.Unknown));
        Assert.That(manager.GetOwnership(Cards), Is.EqualTo(EntitlementOwnership.Unknown));
        Assert.That(manager.GetOwnedEntitlements(), Is.Empty);
        Assert.That(client.QueryCount, Is.Zero);
        if (scenario == "relaunch")
        {
            Assert.That(platform.RestartRequested, Is.True);
            Assert.That(client.InitCount, Is.Zero);
        }
        if (scenario == "wrong-app") Assert.That(client.ShutdownCount, Is.EqualTo(1));
    }

    [Test]
    public void SuccessfulInitializationStillRequiresTheBaseLicense()
    {
        Initialize(manager);
        Assert.That(platform.Initialized, Is.True);
        Assert.That(manager.GetOwnership(EntitlementManager.BaseGame), Is.EqualTo(EntitlementOwnership.NotOwned));
        Assert.That(manager.BaseGameAccessError(), Does.Contain("license"));
    }

    [Test]
    public void RefreshPublishesPurchasesRefundsAndOutageRecovery()
    {
        client.IsInstalledAndRunning = false;
        Initialize(manager);
        client.IsInstalledAndRunning = true;
        client.Grants.Add(BaseApp);
        manager.RefreshCommercialOwnership();
        int notifications = 0;
        manager.OwnershipChanged += () => notifications++;
        client.Grants.Add(InternationalApp);
        client.SignalChange();
        Assert.That(manager.IsOwned(International), Is.True);
        client.SignalChange();
        Assert.That(notifications, Is.EqualTo(1));

        client.Grants.Remove(InternationalApp);
        manager.RefreshCommercialOwnership();
        Assert.That(manager.GetOwnership(International), Is.EqualTo(EntitlementOwnership.NotOwned));
        client.SignedInUserId = 0;
        client.SignalChange();
        Assert.That(manager.GetOwnership(EntitlementManager.BaseGame), Is.EqualTo(EntitlementOwnership.Unknown));
        Assert.That(manager.GetOwnedEntitlements(), Is.Empty);
        client.SignedInUserId = 123;
        client.SignalChange();
        Assert.That(manager.IsOwned(EntitlementManager.BaseGame), Is.True);
        Assert.That(notifications, Is.EqualTo(4));
        Assert.That(client.InitCount, Is.EqualTo(1));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void FailedOrChangedUserMidQueryDoesNotPublishPartialGrants(bool queryThrows)
    {
        client.Grants.Add(BaseApp);
        client.Grants.Add(CardsApp);
        Initialize(manager);
        client.QueryHook = () =>
        {
            if (queryThrows) throw new InvalidOperationException();
            client.SignedInUserId++;
        };
        manager.RefreshCommercialOwnership();
        Assert.That(manager.GetOwnedEntitlements(), Is.Empty);
        Assert.That(manager.GetOwnership(EntitlementManager.BaseGame), Is.EqualTo(EntitlementOwnership.Unknown));
        Assert.That(manager.GetOwnership(Cards), Is.EqualTo(EntitlementOwnership.Unknown));
    }

    [Test]
    public void SteamGrantsFeedPhaseFourSharingAndAnOutageIsUnresolvedOnBothSeats()
    {
        client.Grants.UnionWith(new[] { BaseApp, InternationalApp, KitsApp });
        Initialize(manager);
        var otherClient = new FakeSteam { SignedInUserId = 123 };
        otherClient.Grants.Add(BaseApp);
        using var otherPlatform = new SteamPlatform(otherClient, BaseApp, restartThroughSteam: true);
        using var otherProvider = new SteamEntitlementProvider(otherPlatform, mapping);
        var otherManager = new EntitlementManager(otherProvider, catalog);
        Initialize(otherManager);
        var host = new OnlineSessionEntitlements(manager, () => true, "lobby", "host", "guest", OnlineTeam.Home, true);
        var guest = new OnlineSessionEntitlements(otherManager, () => true, "lobby", "host", "guest", OnlineTeam.Home, false);
        var hostReport = host.RefreshLocal(refreshProvider: true);
        Assert.That(host.AcceptReportedOwnership(guest.RefreshLocal(refreshProvider: true)), Is.True);
        Assert.That(guest.AcceptReportedOwnership(hostReport), Is.True);
        Assert.That(host.Current.Agreement, Is.EqualTo(guest.Current.Agreement));
        Assert.That(guest.Current.InternationalAvailable, Is.True);
        Assert.That(guest.Current.CanSelect(Kits, OnlineTeam.Away), Is.False);
        Assert.That(otherManager.IsOwned(International), Is.False);

        client.SignedInUserId = 0;
        Assert.That(guest.AcceptReportedOwnership(host.RefreshLocal(refreshProvider: true)), Is.True);
        Assert.That(host.Current.Agreement, Is.EqualTo(guest.Current.Agreement));
        Assert.That(guest.Current.BaseAuthorized, Is.False);
        Assert.That(guest.Current.Ownership(EntitlementManager.BaseGame, OnlineTeam.Home), Is.EqualTo(EntitlementOwnership.Unknown));
        Assert.That(guest.Current.Ownership(International, OnlineTeam.Away), Is.EqualTo(EntitlementOwnership.Unknown));
    }

    [Test]
    public void StoreNavigationUsesConfiguredIdsAndChecksOverlay()
    {
        var store = new SteamStoreNavigation(platform, mapping);
        Assert.That(store.Open(International), Is.EqualTo(SteamStoreResult.SteamUnavailable));
        Initialize(manager);
        Assert.That(store.Open("world_cup"), Is.EqualTo(SteamStoreResult.ProductUnconfigured));
        Assert.That(store.Open(International), Is.EqualTo(SteamStoreResult.OverlayUnavailable));
        Assert.That(client.StoreRequests, Is.Empty);
        client.OverlayAvailable = true;
        Assert.That(store.Open(EntitlementManager.BaseGame), Is.EqualTo(SteamStoreResult.Opened));
        Assert.That(store.Open(International, purchase: true), Is.EqualTo(SteamStoreResult.Opened));
        Assert.That(client.StoreRequests, Is.EqualTo(new[] { (BaseApp, false), (InternationalApp, true) }));
    }

    [Test]
    public void CallbackPumpAndShutdownAreProcessScoped()
    {
        platform.Tick();
        Assert.That(client.Ticks, Is.Zero);
        Initialize(manager);
        platform.Tick();
        manager.RefreshCommercialOwnership();
        platform.Tick();
        Assert.That(client.Ticks, Is.EqualTo(2));
        Assert.That(client.InitCount, Is.EqualTo(1));
        platform.Dispose();
        platform.Dispose();
        platform.Tick();
        Assert.That(client.ShutdownCount, Is.EqualTo(1));
        Assert.That(client.Ticks, Is.EqualTo(2));
        Assert.That(manager.GetOwnership(EntitlementManager.BaseGame), Is.EqualTo(EntitlementOwnership.Unknown));
    }

    [Test]
    public void EditorKeepsTheMockProviderAndLeavesSteamInactive()
    {
        Assert.That(EntitlementDistribution.Mode, Is.EqualTo(EntitlementBuildMode.EditorMock));
        Assert.That(SteamPlatformRuntime.Store, Is.Null);
        Assert.That(EntitlementManager.Instance.DevelopmentProvider, Is.Not.Null);
    }

    private static JObject Configuration() => new()
    {
        ["base_app_id"] = BaseApp,
        ["dlc"] = new JObject { [International] = InternationalApp, [Cards] = CardsApp, [Kits] = KitsApp }
    };

    private static void Initialize(EntitlementManager target) => target.InitializeAsync().GetAwaiter().GetResult();

    private sealed class FakeSteam : ISteamClient
    {
        public bool IsInstalledAndRunning { get; set; } = true;
        public bool CanInitialize { get; set; } = true;
        public bool Relaunch { get; set; }
        public uint AppId { get; set; } = BaseApp;
        public ulong SignedInUserId { get; set; } = 42;
        public bool OverlayAvailable { get; set; }
        public int InitCount, ShutdownCount, QueryCount, Ticks;
        public Action QueryHook;
        public readonly HashSet<uint> Grants = new();
        public readonly List<(uint appId, bool purchase)> StoreRequests = new();
        public event Action OwnershipMayHaveChanged;
        public bool RestartAppIfNecessary(uint appId) => Relaunch;
        public bool Initialize() { InitCount++; return CanInitialize; }
        public bool OwnsApp(uint appId) { QueryCount++; QueryHook?.Invoke(); return Grants.Contains(appId); }
        public void OpenStore(uint appId, bool purchase) => StoreRequests.Add((appId, purchase));
        public void RunCallbacks() => Ticks++;
        public void Shutdown() => ShutdownCount++;
        public void SignalChange() => OwnershipMayHaveChanged?.Invoke();
    }
}
