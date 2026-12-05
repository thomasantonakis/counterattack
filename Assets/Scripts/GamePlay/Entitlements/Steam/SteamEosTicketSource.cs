#if UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_EDITOR_WIN || UNITY_EDITOR_OSX
using System;
using System.Threading;
using System.Threading.Tasks;
using Epic.OnlineServices;
using Epic.OnlineServices.Connect;
using Steamworks;

namespace CounterAttack.SteamIntegration
{
    // Phase 5B can supply this credential to EOS Connect after the portal and account-linking checks.
    // Request and dispose tickets on the Unity main thread.
    public sealed class SteamEosTicketSource
    {
        private readonly SteamPlatform platform;
        private readonly SteamworksClient client;
        private readonly string identity;

        internal SteamEosTicketSource(SteamPlatform platform, SteamworksClient client, string identity)
        {
            this.platform = platform;
            this.client = client;
            this.identity = identity;
        }

        public async Task<SteamEosTicket> RequestAsync(CancellationToken cancellation = default)
        {
            cancellation.ThrowIfCancellationRequested();
            if (!platform.TryGetUser(out ulong user))
                throw new InvalidOperationException("A signed-in Steam account is required for EOS.");

            var reply = new TaskCompletionSource<GetTicketForWebApiResponse_t>(TaskCreationOptions.RunContinuationsAsynchronously);
            var handle = HAuthTicket.Invalid;
            void Receive(GetTicketForWebApiResponse_t data)
            {
                if (data.m_hAuthTicket == handle) reply.TrySetResult(data);
            }

            client.WebTicketReceived += Receive;
            bool transferred = false;
            try
            {
                handle = client.RequestWebTicket(identity);
                if (handle == HAuthTicket.Invalid) throw new InvalidOperationException("Steam could not start the EOS ticket request.");

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                var deadline = Task.Delay(TimeSpan.FromSeconds(15), timeout.Token);
                if (await Task.WhenAny(reply.Task, deadline) != reply.Task)
                {
                    cancellation.ThrowIfCancellationRequested();
                    throw new TimeoutException("Steam did not return an EOS ticket in time.");
                }
                timeout.Cancel();
                cancellation.ThrowIfCancellationRequested();
                var result = await reply.Task;
                if (result.m_eResult != EResult.k_EResultOK || result.m_rgubTicket == null ||
                    result.m_cubTicket <= 0 || result.m_cubTicket > result.m_rgubTicket.Length ||
                    !platform.TryGetUser(out ulong currentUser) || user != currentUser)
                    throw new InvalidOperationException("Steam could not issue a ticket for the current EOS login.");

                var ticket = new SteamEosTicket(client, handle, ToEosToken(result.m_rgubTicket, result.m_cubTicket));
                transferred = true;
                return ticket;
            }
            finally
            {
                client.WebTicketReceived -= Receive;
                if (!transferred && handle != HAuthTicket.Invalid) client.CancelWebTicket(handle);
            }
        }

        internal static string ToEosToken(byte[] bytes, int length) =>
            BitConverter.ToString(bytes, 0, length).Replace("-", "");
    }

    public sealed class SteamEosTicket : IDisposable
    {
        private readonly SteamworksClient client;
        private readonly HAuthTicket handle;
        private string token;

        internal SteamEosTicket(SteamworksClient client, HAuthTicket handle, string token)
        {
            this.client = client;
            this.handle = handle;
            this.token = token;
        }

        public Credentials CreateConnectCredentials() => new()
        {
            Type = ExternalCredentialType.SteamSessionTicket,
            Token = token ?? throw new ObjectDisposedException(nameof(SteamEosTicket))
        };

        public void Dispose()
        {
            if (token == null) return;
            token = null;
            client.CancelWebTicket(handle);
        }
    }
}
#endif
