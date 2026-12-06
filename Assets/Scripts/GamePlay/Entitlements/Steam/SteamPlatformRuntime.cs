using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CounterAttack.SteamIntegration
{
    public enum EntitlementBuildMode { EditorMock, NonCommercial, Steam }

    public static class EntitlementDistribution
    {
        public const string SteamDefine = "COUNTERATTACK_STEAM";

        public static EntitlementBuildMode Mode
        {
            get
            {
#if UNITY_EDITOR
                return EntitlementBuildMode.EditorMock;
#elif COUNTERATTACK_STEAM
                return EntitlementBuildMode.Steam;
#else
                return EntitlementBuildMode.NonCommercial;
#endif
            }
        }

        public static bool IsSteam => Mode == EntitlementBuildMode.Steam;
    }

    // Only the explicit Steam player configuration instantiates this callback pump.
    public sealed class SteamPlatformRuntime : MonoBehaviour
    {
        private SteamPlatform platform;
        private SteamEntitlementProvider provider;
        private static SteamPlatformRuntime instance;
        public static SteamStoreNavigation Store { get; private set; }
        internal static bool RestartRequested => instance != null && instance.platform.RestartRequested;
#if UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_EDITOR_WIN || UNITY_EDITOR_OSX
        public static SteamEosTicketSource EosTickets { get; private set; }
#endif

        internal static IEntitlementProvider CreateProvider(IReadOnlyDictionary<string, ContentEntitlement> catalog)
        {
            var mapping = SteamProductMapping.Load(catalog, out string error);
            if (mapping == null) return new SteamEntitlementProvider(null, null, error);
#if UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_EDITOR_WIN || UNITY_EDITOR_OSX
            if (instance != null) return instance.provider;

            var host = new GameObject(nameof(SteamPlatformRuntime));
            DontDestroyOnLoad(host);
            instance = host.AddComponent<SteamPlatformRuntime>();
            var client = new SteamworksClient();
            instance.platform = new SteamPlatform(client, mapping.BaseAppId, restartThroughSteam: true);
            instance.provider = new SteamEntitlementProvider(instance.platform, mapping);
            Store = new SteamStoreNavigation(instance.platform, mapping);
            EosTickets = new SteamEosTicketSource(instance.platform, client, mapping.EosTicketIdentity);
            Application.focusChanged += instance.OnFocusChanged;
            SceneManager.sceneLoaded += instance.OnSceneLoaded;
            return instance.provider;
#else
            return new SteamEntitlementProvider(null, null, "This platform does not support the Counter Attack Steam build.");
#endif
        }

        private void Update() => platform?.Tick();
        private void OnFocusChanged(bool focused)
        {
            if (focused) platform.RequestRefresh();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name is "CreateNewGameScene" or "CampaignSetup" or "CampaignDraft" or "OnlineModeMenu")
                platform.RequestRefresh();
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Application.focusChanged -= OnFocusChanged;
            platform?.Dispose();
            provider?.Dispose();
            instance = null;
            Store = null;
#if UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_EDITOR_WIN || UNITY_EDITOR_OSX
            EosTickets = null;
#endif
        }
    }
}
