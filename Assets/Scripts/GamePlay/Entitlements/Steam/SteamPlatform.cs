using System;

namespace CounterAttack.SteamIntegration
{
    public interface ISteamClient
    {
        bool IsInstalledAndRunning { get; }
        bool RestartAppIfNecessary(uint appId);
        bool Initialize();
        uint AppId { get; }
        ulong SignedInUserId { get; }
        bool OwnsApp(uint appId);
        bool OverlayAvailable { get; }
        void OpenStore(uint appId, bool purchase);
        void RunCallbacks();
        void Shutdown();
        event Action OwnershipMayHaveChanged;
    }

    // One instance per Steam process. Calls and events stay on the Unity main thread.
    public sealed class SteamPlatform : IDisposable
    {
        private readonly ISteamClient client;
        private readonly uint appId;
        private readonly bool restartThroughSteam;
        private bool didCheckRestart;
        private bool disposed;

        public bool Initialized { get; private set; }
        public bool RestartRequested { get; private set; }
        public string LastError { get; private set; }
        public event Action OwnershipMayHaveChanged;

        public SteamPlatform(ISteamClient client, uint appId, bool restartThroughSteam)
        {
            this.client = client ?? throw new ArgumentNullException(nameof(client));
            if (appId is 0 or 480 or uint.MaxValue) throw new ArgumentOutOfRangeException(nameof(appId));
            this.appId = appId;
            this.restartThroughSteam = restartThroughSteam;
            client.OwnershipMayHaveChanged += RequestRefresh;
        }

        public bool TryInitialize()
        {
            if (disposed || RestartRequested) return false;
            if (Initialized) return true;
            LastError = null;
            try
            {
                if (!didCheckRestart && restartThroughSteam)
                {
                    RestartRequested = client.RestartAppIfNecessary(appId);
                    didCheckRestart = true;
                    if (RestartRequested) return Unavailable("Steam is relaunching Counter Attack.");
                }
                if (!client.IsInstalledAndRunning)
                    return Unavailable("The Steam client is not running.");
                if (!client.Initialize())
                    return Unavailable("Steam could not initialize Counter Attack. Check the signed-in account, license and launch context.");

                Initialized = true;
                if (client.AppId == appId) return true;
                CloseClient();
                return Unavailable("Steam returned a different application context.");
            }
            catch (Exception exception)
            {
                CloseClient();
                return Unavailable($"Steam initialization failed ({exception.GetType().Name}).");
            }
        }

        public bool TryGetUser(out ulong userId)
        {
            userId = 0;
            if (!Initialized || client.AppId != appId) return false;
            userId = client.SignedInUserId;
            return userId != 0;
        }

        internal bool OwnsApp(uint productAppId)
        {
            if (!Initialized) throw new InvalidOperationException("Steam is unavailable.");
            return client.OwnsApp(productAppId);
        }

        internal bool TryOpenStore(uint productAppId, bool purchase)
        {
            if (!Initialized || !client.OverlayAvailable) return false;
            client.OpenStore(productAppId, purchase);
            return true;
        }

        public void Tick()
        {
            if (!Initialized) return;
            try { client.RunCallbacks(); }
            catch (Exception exception)
            {
                CloseClient();
                Unavailable($"Steam callbacks became unavailable ({exception.GetType().Name}).");
                RequestRefresh();
            }
        }

        public void RequestRefresh()
        {
            if (!disposed) OwnershipMayHaveChanged?.Invoke();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            client.OwnershipMayHaveChanged -= RequestRefresh;
            CloseClient();
            Unavailable("Steam has shut down.");
            OwnershipMayHaveChanged?.Invoke();
        }

        private bool Unavailable(string error)
        {
            LastError = error;
            return false;
        }

        private void CloseClient()
        {
            if (!Initialized) return;
            Initialized = false;
            client.Shutdown();
        }
    }
}
