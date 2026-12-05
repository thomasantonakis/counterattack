using System;

namespace CounterAttack.SteamIntegration
{
    public enum SteamStoreResult { Opened, ProductUnconfigured, SteamUnavailable, OverlayUnavailable }

    public sealed class SteamStoreNavigation
    {
        private readonly SteamPlatform platform;
        private readonly SteamProductMapping mapping;

        public SteamStoreNavigation(SteamPlatform platform, SteamProductMapping mapping)
        {
            this.platform = platform;
            this.mapping = mapping;
        }

        public SteamStoreResult Open(string entitlementId, bool purchase = false)
        {
            if (mapping == null || !mapping.TryGetAppId(entitlementId, out uint appId))
                return SteamStoreResult.ProductUnconfigured;
            try
            {
                if (platform == null || !platform.TryGetUser(out _)) return SteamStoreResult.SteamUnavailable;
                return platform.TryOpenStore(appId, purchase) ? SteamStoreResult.Opened : SteamStoreResult.OverlayUnavailable;
            }
            catch (Exception)
            {
                return SteamStoreResult.SteamUnavailable;
            }
        }
    }
}
