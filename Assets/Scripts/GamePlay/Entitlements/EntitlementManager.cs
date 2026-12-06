using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CounterAttack.Online;
using CounterAttack.SteamIntegration;
using UnityEngine;

public sealed class EntitlementManager
{
    public const string BaseGame = "base";
    private static EntitlementManager instance;
    public static EntitlementManager Instance => instance ??= CreateBundledManager();

    private readonly IEntitlementProvider provider;
    private readonly EntitlementOwnership developmentBaseOwnership;
    private EntitlementOwnership baseOwnership;
    private readonly IReadOnlyDictionary<string, string> internationalTeams;
    private readonly SemaphoreSlim operations = new(1, 1);
    private readonly HashSet<string> reportedMissingIds = new(StringComparer.Ordinal);
    private HashSet<string> owned;
    private IReadOnlyCollection<string> snapshot;
    private bool providerCalled;
    private bool loading;

    public IReadOnlyDictionary<string, ContentEntitlement> Catalog { get; }
    public EntitlementAvailability Status { get; private set; }
    public bool IsReady => Status == EntitlementAvailability.Ready;
    public string LastError { get; private set; }
    public string ProviderName => provider?.GetType().Name ?? "None";
#if UNITY_EDITOR
    public MockEntitlementProvider DevelopmentProvider => provider as MockEntitlementProvider;
#endif
    public event Action OwnershipChanged;
    public event Action StatusChanged;

    public EntitlementManager(IEntitlementProvider provider, IReadOnlyDictionary<string, ContentEntitlement> catalog,
        IReadOnlyDictionary<string, string> internationalTeams = null, bool baseGameAuthorized = true)
    {
        this.provider = provider;
        developmentBaseOwnership = baseGameAuthorized ? EntitlementOwnership.Owned : EntitlementOwnership.NotOwned;
        baseOwnership = provider is IBaseGameAuthorizationProvider ? EntitlementOwnership.Unknown : developmentBaseOwnership;
        Catalog = new ReadOnlyDictionary<string, ContentEntitlement>(
            catalog.ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal));
        var teams = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (internationalTeams != null)
            foreach (var team in internationalTeams) teams.Add(team.Key, team.Value);
        this.internationalTeams = new ReadOnlyDictionary<string, string>(teams);
        owned = BaseOwnership(baseOwnership);
        snapshot = Array.AsReadOnly(owned.ToArray());
        if (provider != null) provider.Changed += OnProviderChanged;
    }

    public bool IsOwned(string entitlementId) => GetOwnership(entitlementId) == EntitlementOwnership.Owned;
    public IReadOnlyCollection<string> GetOwnedEntitlements() => snapshot;

    public EntitlementOwnership GetOwnership(string entitlementId)
    {
        if (string.IsNullOrWhiteSpace(entitlementId) || !Catalog.ContainsKey(entitlementId))
        {
            string key = string.IsNullOrWhiteSpace(entitlementId) ? "" : entitlementId;
            if (reportedMissingIds.Add(key))
                Debug.LogWarning(key.Length == 0 ? "[Entitlements] Missing entitlement_id."
                    : $"[Entitlements] Unknown entitlement_id '{key}'.");
            return EntitlementOwnership.Unknown;
        }

        if (entitlementId == BaseGame) return baseOwnership;
        if (owned.Contains(entitlementId)) return EntitlementOwnership.Owned;
        return IsReady ? EntitlementOwnership.NotOwned : EntitlementOwnership.Unknown;
    }

    public EntitlementOwnership GetPlayerOwnership(Player player) => GetOwnership(player?.EntitlementId);
    public EntitlementOwnership GetGoalkeeperOwnership(Goalkeeper keeper) => GetOwnership(keeper?.EntitlementId);
    public EntitlementOwnership GetDraftCardOwnership(OnlineDraftCard card) => GetOwnership(card?.EntitlementId);
    public EntitlementOwnership GetKitOwnership(TokenKitPreset kit) => GetOwnership(kit?.EntitlementId);

    public bool TryGetInternationalTeamEntitlement(string team, out string entitlementId) =>
        internationalTeams.TryGetValue(team ?? "", out entitlementId);

    public EntitlementOwnership GetInternationalTeamOwnership(string team) =>
        TryGetInternationalTeamEntitlement(team, out string id) ? GetOwnership(id) : EntitlementOwnership.Unknown;

    public Task InitializeAsync() => ReadProviderAsync(refresh: false);
    public Task RefreshEntitlementsAsync() => ReadProviderAsync(refresh: true);

    public bool RequiresCommercialAuthorization => provider is IBaseGameAuthorizationProvider;

    public void RefreshCommercialOwnership()
    {
        if (RequiresCommercialAuthorization) _ = RefreshEntitlementsAsync();
    }

    public string BaseGameAccessError() => !RequiresCommercialAuthorization ? string.Empty : GetOwnership(BaseGame) switch
    {
        EntitlementOwnership.Owned => string.Empty,
        EntitlementOwnership.NotOwned => "This account does not have a Counter Attack license.",
        _ => LastError ?? "Counter Attack could not verify your game license."
    };

    private async Task ReadProviderAsync(bool refresh)
    {
        await operations.WaitAsync();
        try
        {
            if (!refresh && IsReady) return;
            if (Catalog.Count == 0)
            {
                PublishWithoutProviderSnapshot(EntitlementAvailability.Failed, "The bundled entitlement catalog is missing or invalid.");
                return;
            }
            if (provider == null)
            {
                PublishWithoutProviderSnapshot(EntitlementAvailability.Unavailable, "No commercial entitlement provider is configured.");
                return;
            }

            loading = true;
            bool refreshProvider = refresh && providerCalled;
            if (!refreshProvider) PublishWithoutProviderSnapshot(EntitlementAvailability.Initializing, null);
            try
            {
                if (refreshProvider) await provider.RefreshAsync();
                else
                {
                    providerCalled = true;
                    await provider.InitializeAsync();
                }
                ReadProviderSnapshot();
            }
            catch (Exception exception)
            {
                PublishWithoutProviderSnapshot(EntitlementAvailability.Failed, exception.Message);
            }
        }
        finally
        {
            loading = false;
            operations.Release();
        }
    }

    private void OnProviderChanged()
    {
        if (!providerCalled || loading) return;
        try
        {
            ReadProviderSnapshot();
        }
        catch (Exception exception)
        {
            PublishWithoutProviderSnapshot(EntitlementAvailability.Failed, exception.Message);
        }
    }

    private void PublishWithoutProviderSnapshot(EntitlementAvailability status, string error)
    {
        var authorization = provider is IBaseGameAuthorizationProvider ? EntitlementOwnership.Unknown : developmentBaseOwnership;
        Publish(status, error, authorization, BaseOwnership(authorization));
    }

    private HashSet<string> BaseOwnership(EntitlementOwnership authorization)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (authorization == EntitlementOwnership.Owned && Catalog.ContainsKey(BaseGame)) result.Add(BaseGame);
        return result;
    }

    private void ReadProviderSnapshot()
    {
        var authorization = provider is IBaseGameAuthorizationProvider commercial
            ? commercial.BaseGameOwnership : developmentBaseOwnership;
        var next = BaseOwnership(authorization);
        var status = provider.Status;
        if (status == EntitlementAvailability.Ready)
        {
            foreach (string id in provider.GetOwnedEntitlements())
            {
                if (id == BaseGame) continue;
                if (id != null && Catalog.ContainsKey(id)) next.Add(id);
                else GetOwnership(id);
            }
        }

        Publish(status, provider.LastError, authorization, next);
    }

    private void Publish(EntitlementAvailability status, string error, EntitlementOwnership authorization, HashSet<string> next)
    {
        bool statusChanged = Status != status || LastError != error || baseOwnership != authorization;
        baseOwnership = authorization;
        bool ownershipChanged = !owned.SetEquals(next);
        Status = status;
        LastError = error;
        if (ownershipChanged)
        {
            owned = next;
            snapshot = Array.AsReadOnly(next.OrderBy(id => id, StringComparer.Ordinal).ToArray());
        }

        if (statusChanged) StatusChanged?.Invoke();
        if (ownershipChanged) OwnershipChanged?.Invoke();
    }

    private static EntitlementManager CreateBundledManager()
    {
        var issues = new List<string>();
        var catalog = ContentEntitlementCatalog.LoadBundled(issues);
        var teams = ContentEntitlementCatalog.InspectBundled(catalog, issues);
        if (issues.Count > 0) Debug.LogWarning("[Content entitlements]\n" + string.Join("\n", issues));

        IEntitlementProvider provider = null;
#if UNITY_EDITOR
        provider = new MockEntitlementProvider(catalog.Keys);
#endif
        if (EntitlementDistribution.IsSteam) provider = SteamPlatformRuntime.CreateProvider(catalog);
        return new EntitlementManager(provider, catalog, teams);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        if (instance?.provider != null) instance.provider.Changed -= instance.OnProviderChanged;
        (instance?.provider as IDisposable)?.Dispose();
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static async void InitializeSession()
    {
        var manager = Instance;
        await manager.InitializeAsync();
        if (!EntitlementDistribution.IsSteam) return;
        string error = manager.BaseGameAccessError();
        if (error.Length == 0) return;
        if (!SteamPlatformRuntime.RestartRequested) Debug.LogError("[Steam] " + error);
        Application.Quit();
    }
}
