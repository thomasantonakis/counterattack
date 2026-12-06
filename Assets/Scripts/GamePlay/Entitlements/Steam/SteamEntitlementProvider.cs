using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace CounterAttack.SteamIntegration
{
    public sealed class SteamEntitlementProvider : IEntitlementProvider, IBaseGameAuthorizationProvider, IDisposable
    {
        private readonly SteamPlatform platform;
        private readonly SteamProductMapping mapping;
        private readonly string mappingError;
        private IReadOnlyCollection<string> owned = Array.Empty<string>();
        private ulong snapshotUser;
        private bool active;

        public EntitlementAvailability Status { get; private set; }
        public string LastError { get; private set; }
        public EntitlementOwnership BaseGameOwnership { get; private set; }
        public event Action Changed;

        public SteamEntitlementProvider(SteamPlatform platform, SteamProductMapping mapping, string mappingError = null)
        {
            this.platform = platform;
            this.mapping = mapping;
            this.mappingError = mappingError;
        }

        public Task InitializeAsync() => RefreshAsync();

        public Task RefreshAsync()
        {
            if (!active && platform != null)
            {
                active = true;
                platform.OwnershipMayHaveChanged += RefreshFromPlatform;
            }
            RefreshFromPlatform();
            return Task.CompletedTask;
        }

        public EntitlementOwnership GetOwnership(string entitlementId)
        {
            if (entitlementId == EntitlementManager.BaseGame) return BaseGameOwnership;
            if (Status != EntitlementAvailability.Ready || !mapping.TryGetAppId(entitlementId, out _))
                return EntitlementOwnership.Unknown;
            return owned.Contains(entitlementId) ? EntitlementOwnership.Owned : EntitlementOwnership.NotOwned;
        }

        public IReadOnlyCollection<string> GetOwnedEntitlements() => owned;

        private void RefreshFromPlatform()
        {
            if (mapping == null || platform == null)
            {
                Publish(EntitlementAvailability.Failed, mappingError ?? "Steam product mapping is unavailable.");
                return;
            }

            try
            {
                if (!platform.TryInitialize() || !platform.TryGetUser(out ulong user))
                {
                    Publish(EntitlementAvailability.Unavailable, platform.LastError ?? "Steam ownership is unavailable. Sign in to Steam.");
                    return;
                }

                var next = new List<string>();
                bool baseOwned = platform.OwnsApp(mapping.BaseAppId);
                if (baseOwned) next.Add(EntitlementManager.BaseGame);
                foreach (var entry in mapping.Dlc)
                    if (platform.OwnsApp(entry.Value)) next.Add(entry.Key);

                if (!platform.TryGetUser(out ulong currentUser) || user != currentUser)
                {
                    Publish(EntitlementAvailability.Unavailable, "The Steam account changed during the ownership check.");
                    return;
                }

                Publish(EntitlementAvailability.Ready, null, user,
                    baseOwned ? EntitlementOwnership.Owned : EntitlementOwnership.NotOwned,
                    next.OrderBy(id => id, StringComparer.Ordinal).ToArray());
            }
            catch (Exception exception)
            {
                Publish(EntitlementAvailability.Failed, $"Steam ownership query failed ({exception.GetType().Name}).");
            }
        }

        private void Publish(EntitlementAvailability status, string error, ulong user = 0,
            EntitlementOwnership baseOwnership = EntitlementOwnership.Unknown, string[] ids = null)
        {
            ids ??= Array.Empty<string>();
            if (Status == status && LastError == error && snapshotUser == user && BaseGameOwnership == baseOwnership &&
                owned.SequenceEqual(ids)) return;
            Status = status;
            LastError = error;
            snapshotUser = user;
            BaseGameOwnership = baseOwnership;
            owned = Array.AsReadOnly(ids);
            Changed?.Invoke();
        }

        public void Dispose()
        {
            if (active) platform.OwnershipMayHaveChanged -= RefreshFromPlatform;
            active = false;
        }
    }
}
