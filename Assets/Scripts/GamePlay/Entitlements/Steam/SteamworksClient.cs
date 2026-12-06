#if UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_EDITOR_WIN || UNITY_EDITOR_OSX
using System;
using System.Collections.Generic;
using Steamworks;

namespace CounterAttack.SteamIntegration
{
    internal sealed class SteamworksClient : ISteamClient
    {
        private readonly List<IDisposable> callbacks = new();
        private readonly HashSet<HAuthTicket> tickets = new();

        public bool IsInstalledAndRunning => SteamAPI.IsSteamRunning();
        public uint AppId => SteamUtils.GetAppID().m_AppId;
        public ulong SignedInUserId => SteamUser.BLoggedOn() ? SteamUser.GetSteamID().m_SteamID : 0;
        public bool OverlayAvailable => SteamUtils.IsOverlayEnabled();
        public event Action OwnershipMayHaveChanged;
        internal event Action<GetTicketForWebApiResponse_t> WebTicketReceived;

        public bool RestartAppIfNecessary(uint appId) => SteamAPI.RestartAppIfNecessary(new AppId_t(appId));

        public bool Initialize()
        {
            if (!SteamAPI.Init()) return false;
            try
            {
                callbacks.Add(Callback<DlcInstalled_t>.Create(_ => OwnershipMayHaveChanged?.Invoke()));
                callbacks.Add(Callback<GameOverlayActivated_t>.Create(frame =>
                {
                    if (frame.m_bActive == 0) OwnershipMayHaveChanged?.Invoke();
                }));
                callbacks.Add(Callback<SteamServersConnected_t>.Create(_ => OwnershipMayHaveChanged?.Invoke()));
                callbacks.Add(Callback<SteamServersDisconnected_t>.Create(_ => OwnershipMayHaveChanged?.Invoke()));
                callbacks.Add(Callback<SteamServerConnectFailure_t>.Create(_ => OwnershipMayHaveChanged?.Invoke()));
                callbacks.Add(Callback<GetTicketForWebApiResponse_t>.Create(reply => WebTicketReceived?.Invoke(reply)));
                return true;
            }
            catch
            {
                Shutdown();
                throw;
            }
        }

        public bool OwnsApp(uint appId) => SteamApps.BIsSubscribedApp(new AppId_t(appId));

        public void OpenStore(uint appId, bool purchase) => SteamFriends.ActivateGameOverlayToStore(new AppId_t(appId),
            purchase ? EOverlayToStoreFlag.k_EOverlayToStoreFlag_AddToCart : EOverlayToStoreFlag.k_EOverlayToStoreFlag_None);

        public void RunCallbacks() => SteamAPI.RunCallbacks();

        internal HAuthTicket RequestWebTicket(string identity)
        {
            var handle = SteamUser.GetAuthTicketForWebApi(identity);
            if (handle != HAuthTicket.Invalid) tickets.Add(handle);
            return handle;
        }

        internal void CancelWebTicket(HAuthTicket handle)
        {
            if (tickets.Remove(handle)) SteamUser.CancelAuthTicket(handle);
        }

        public void Shutdown()
        {
            try
            {
                foreach (var handle in tickets) SteamUser.CancelAuthTicket(handle);
            }
            finally
            {
                tickets.Clear();
                foreach (var callback in callbacks) callback.Dispose();
                callbacks.Clear();
                SteamAPI.Shutdown();
            }
        }
    }
}
#endif
