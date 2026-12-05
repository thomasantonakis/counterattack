#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public sealed class MockEntitlementProvider : IEntitlementProvider
{
    private readonly HashSet<string> products;
    private readonly HashSet<string> selected = new(StringComparer.Ordinal);
    private IReadOnlyCollection<string> snapshot = Array.Empty<string>();

    public EntitlementAvailability Status { get; private set; }
    public string LastError { get; private set; }
    public bool FailInitialization { get; set; }
    public bool SimulateUnavailable { get; set; }
    public int InitializationDelayMilliseconds { get; set; }
    public event Action Changed;

    public MockEntitlementProvider(IEnumerable<string> catalogIds)
    {
        products = new HashSet<string>(catalogIds, StringComparer.Ordinal);
        products.Remove(EntitlementManager.BaseGame);
    }

    public async Task InitializeAsync()
    {
        Status = EntitlementAvailability.Initializing;
        LastError = null;
        if (InitializationDelayMilliseconds > 0) await Task.Delay(InitializationDelayMilliseconds);
        if (FailInitialization)
        {
            Publish(EntitlementAvailability.Failed, "Simulated entitlement initialization failure.");
            return;
        }

        await RefreshAsync();
    }

    public void ResetInitialization() => Publish(EntitlementAvailability.Uninitialized, null);

    public Task RefreshAsync()
    {
        Publish(SimulateUnavailable ? EntitlementAvailability.Unavailable : EntitlementAvailability.Ready,
            SimulateUnavailable ? "Simulated ownership service unavailable." : null);
        return Task.CompletedTask;
    }

    public EntitlementOwnership GetOwnership(string entitlementId)
    {
        if (Status != EntitlementAvailability.Ready || !products.Contains(entitlementId))
            return EntitlementOwnership.Unknown;
        return selected.Contains(entitlementId) ? EntitlementOwnership.Owned : EntitlementOwnership.NotOwned;
    }

    public IReadOnlyCollection<string> GetOwnedEntitlements() => snapshot;

    public bool IsSelected(string entitlementId) => selected.Contains(entitlementId);

    public void SetOwned(string entitlementId, bool owned)
    {
        if (!products.Contains(entitlementId))
            throw new ArgumentException($"Unknown or non-DLC entitlement '{entitlementId}'.", nameof(entitlementId));

        bool changed = owned ? selected.Add(entitlementId) : selected.Remove(entitlementId);
        if (changed && Status == EntitlementAvailability.Ready) Publish(Status, LastError);
    }

    public void SetAllOwned(bool owned)
    {
        bool changed = owned ? !selected.SetEquals(products) : selected.Count != 0;
        if (!changed) return;
        selected.Clear();
        if (owned) selected.UnionWith(products);
        if (Status == EntitlementAvailability.Ready) Publish(Status, LastError);
    }

    private void Publish(EntitlementAvailability status, string error)
    {
        Status = status;
        LastError = error;
        snapshot = status == EntitlementAvailability.Ready
            ? Array.AsReadOnly(selected.OrderBy(id => id, StringComparer.Ordinal).ToArray())
            : Array.Empty<string>();
        Changed?.Invoke();
    }
}
#endif
