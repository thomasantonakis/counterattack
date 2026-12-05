using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CounterAttack.Online;
using UnityEngine;

public sealed class EntitlementManager
{
    public const string BaseGame = "base";
    private static EntitlementManager instance;
    public static EntitlementManager Instance => instance ??= CreateBundledManager();

    private readonly IEntitlementProvider provider;
    private readonly bool baseGameAuthorized;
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
        this.baseGameAuthorized = baseGameAuthorized;
        Catalog = new ReadOnlyDictionary<string, ContentEntitlement>(
            catalog.ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal));
        var teams = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (internationalTeams != null)
            foreach (var team in internationalTeams) teams.Add(team.Key, team.Value);
        this.internationalTeams = new ReadOnlyDictionary<string, string>(teams);
        owned = BaseOwnership();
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

        if (owned.Contains(entitlementId)) return EntitlementOwnership.Owned;
        return IsReady || entitlementId == BaseGame ? EntitlementOwnership.NotOwned : EntitlementOwnership.Unknown;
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

    private async Task ReadProviderAsync(bool refresh)
    {
        await operations.WaitAsync();
        try
        {
            if (!refresh && IsReady) return;
            if (Catalog.Count == 0)
            {
                Publish(EntitlementAvailability.Failed, "The bundled entitlement catalog is missing or invalid.", BaseOwnership());
                return;
            }
            if (provider == null)
            {
                Publish(EntitlementAvailability.Unavailable, "No commercial entitlement provider is configured.", BaseOwnership());
                return;
            }

            loading = true;
            bool refreshProvider = refresh && providerCalled;
            if (!refreshProvider) Publish(EntitlementAvailability.Initializing, null, BaseOwnership());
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
                Publish(EntitlementAvailability.Failed, exception.Message, BaseOwnership());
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
            Publish(EntitlementAvailability.Failed, exception.Message, BaseOwnership());
        }
    }

    private HashSet<string> BaseOwnership()
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (baseGameAuthorized && Catalog.ContainsKey(BaseGame)) result.Add(BaseGame);
        return result;
    }

    private void ReadProviderSnapshot()
    {
        var next = BaseOwnership();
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

        Publish(status, provider.LastError, next);
    }

    private void Publish(EntitlementAvailability status, string error, HashSet<string> next)
    {
        bool statusChanged = Status != status || LastError != error;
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
        return new EntitlementManager(provider, catalog, teams);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        if (instance?.provider != null) instance.provider.Changed -= instance.OnProviderChanged;
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitializeSession() => _ = Instance.InitializeAsync();
}
