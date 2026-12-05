using System;
using System.Collections.Generic;
using System.Threading.Tasks;

public enum EntitlementAvailability { Uninitialized, Initializing, Ready, Unavailable, Failed }
public enum EntitlementOwnership { Unknown, Owned, NotOwned }

// Use the Unity main thread for calls, task continuations and change notifications.
public interface IEntitlementProvider
{
    EntitlementAvailability Status { get; }
    string LastError { get; }
    event Action Changed;

    Task InitializeAsync();
    Task RefreshAsync();
    EntitlementOwnership GetOwnership(string entitlementId);
    IReadOnlyCollection<string> GetOwnedEntitlements();
}

// Providers that establish a commercial base-game license expose its current state.
public interface IBaseGameAuthorizationProvider
{
    EntitlementOwnership BaseGameOwnership { get; }
}
