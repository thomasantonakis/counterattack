using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Epic.OnlineServices;
using Epic.OnlineServices.P2P;
using Epic.OnlineServices.Lobby;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace CounterAttack.Online
{
    // Nonvisual authored prefab instance owns transport across scene transitions.
    public sealed class OnlineFrontendSession:MonoBehaviour
    {
        public static OnlineFrontendSession Current {get;private set;}
        public event Action<OnlineSetupClient> ClientAvailable;
        public event Action<GameSettings> DraftAgreed;
        public event Action<OnlineDraftClient> DraftAvailable;
        public OnlineDraftClient Draft=>channel?.Draft;
        internal bool CanReturnToMatchSetup => !IsSpectator && !stop && roomLaunch == null
            && Draft is { Connected: true, Pending: false } && Draft.Phase != "room-ready"
            && Client?.CanReturnToSetup == true;
        internal bool ReturnToMatchSetup() => CanReturnToMatchSetup && Client.ReturnToSetup();
        public event Action<MatchManager.GameData> RoomPrepared;
        private MatchManager.GameData roomLaunch;
        private OnlineRoomLaunchLifetime roomLifetime;
        private OnlineRoomSession spectatorRoom;
        private OnlineCheckpoint resumeCheckpoint;
        private Guid? resumeSlot;
        private MatchManager.GameData resumeRun;
        private double roomStartupDeadline;
        internal bool LaunchingRoom => roomLifetime != null;
        internal bool HostingResume => resumeCheckpoint != null;
        private IEnumerator gameplay;
        private EOSGroundPassExchange spectatorRoomSource;
        private OnlineSpectatorAdmission spectatorAdmission;
        private EosLiveSpectators viewerLobby;
        private bool viewerJoined;
        internal Func<GameSettings> CaptureEarlySetup { private get; set; }
        private GameSettings lastValidEarlySetup;
        private GameSettings SampleEarlySetup()
        {
            if (CaptureEarlySetup != null)
            {
                var candidate = OnlineSetupRules.Normalize(CaptureEarlySetup());
                if (string.IsNullOrEmpty(OnlineSetupRules.Validate(candidate, allowUnnamedTeams: true)))
                    lastValidEarlySetup = candidate;
            }
            return lastValidEarlySetup ?? initial;
        }
        internal bool IsSpectator { get; private set; }
        internal string SpectatorScene { get; private set; }
        public JObject SpectatorPublication { get; private set; }
        public event Action<JObject> SpectatorUpdated;
        public int SpectatorCount => spectatorAdmission?.ViewerCount ?? 0;
        public string SpectatorError { get; private set; }
        internal bool TryEncodeSpectatorPublication(long sequence, out byte[] payload)
        {
            payload = null;
            if (!Hosting || stop || disposed || lobbyId == null)
                return false;
            string spectatorMatchId = OnlineSpectatorAdmission.MatchIdentity(spectatorAdmission.MatchCode);
            if (roomLifetime != null)
                return spectatorRoomSource != null && spectatorRoomSource.TryEncodeSpectatorRoom(spectatorMatchId, sequence, out payload);
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            var setup = scene is "CreateNewGameScene" or "Draft" ? Client?.Capture() : null;
            if (setup == null && scene == "CreateNewGameScene" && initial != null)
                setup = new OnlineSetupState { settings = SampleEarlySetup() };
            var draft = scene == "Draft" ? Draft : null;
            return OnlineSpectatorPregameWire.TryEncode(spectatorMatchId, sequence, initial,
                setup, draft?.Capture(), out payload, localPointerStage == PointerStage ? localPointer : null,
                PeerPointer, draft?.ReadDrag(OnlineTeam.Home), draft?.ReadDrag(OnlineTeam.Away));
        }
        private OnlineGroundPassBoard roomBoard;
        public MatchManager.GameData CaptureRoomLaunch()=>OnlineRoomLaunchData.Copy(roomLaunch);
        private OnlineDraftClient announcedDraft;
        public OnlineSetupClient Client=>channel?.Client;
        internal OnlineTeam PointerTeam => Client?.Team ?? OnlineTeam.Home;
        internal (string home, string away) PointerKits
        {
            get
            {
                if (IsSpectator)
                    return ((string)SpectatorPublication?["teams"]?["home"]?["kit"],
                        (string)SpectatorPublication?["teams"]?["away"]?["kit"]);
                var (home, away) = Client?.PointerKits ?? default;
                var settings = agreedSettings ?? lastValidEarlySetup ?? initial;
                return (home ?? settings?.homeKit, away ?? settings?.awayKit);
            }
        }
        private double nextPointer;
        private string localPointerStage;
        private OnlineRoomPointer localPointer;
        private JObject lastPointerPublication;
        private (OnlineRoomPointer home, OnlineRoomPointer away) spectatorPointers;
        private double spectatorPointerReceivedAt;
        internal static string PointerStage => SceneManager.GetActiveScene().name switch
        {
            "CreateNewGameScene" => "setup",
            "Draft" => "draft",
            _ => null
        };
        internal OnlineRoomPointer PeerPointer => channel?.ReadPeerPointer(PointerStage);
        internal (OnlineRoomPointer home, OnlineRoomPointer away) SpectatorPointers(string stage)
        {
            var publication = SpectatorPublication;
            if ((string)publication?["stage"] != stage) return default;
            if (!ReferenceEquals(lastPointerPublication, publication))
            {
                lastPointerPublication = publication;
                spectatorPointers = (OnlineRoomPointer.ReadPublic(publication?["homePointer"]),
                    OnlineRoomPointer.ReadPublic(publication?["awayPointer"]));
                spectatorPointerReceivedAt = Time.realtimeSinceStartupAsDouble;
            }
            return Time.realtimeSinceStartupAsDouble - spectatorPointerReceivedAt <= 0.6 ? spectatorPointers : default;
        }
        internal void PublishPointer(OnlineRoomPointer pointer)
        {
            var stage = PointerStage;
            localPointerStage = stage;
            localPointer = pointer;
            double now = Time.realtimeSinceStartupAsDouble;
            if (stage == null || now < nextPointer || stop || roomLifetime != null
                || channel?.Ready != true || recovery?.Recovering == true || outgoing.Count != 0) return;
            channel.PublishPointer(stage, pointer);
            nextPointer = now + 0.08;
        }
        public string LobbyCode {get;private set;}
        private string pendingHostedCode;
        private string lobbyId;
        public string Status {get;private set;}="Not connected";
        public string RunDirectory {get;private set;}
        public string Error {get;private set;}
        public bool Busy {get;private set;}
        public bool Hosting {get;private set;}
        public GameSettings AgreedSettings=>OnlineSetupRules.Copy(agreedSettings);
        internal GameSettings CaptureHostedSetup() => Hosting && !HostingResume ? OnlineSetupRules.Copy(lastValidEarlySetup ?? initial) : null;
        public OnlineLatencySummary Latency=>channel?.Latency.Capture()??new OnlineLatencySummary();
        internal OnlineConnectionQuality ConnectionState
        {
            get
            {
                if (stop || disposed || !Busy || channel?.PeerLeft == true || Error != null)
                    return OnlineConnectionQuality.Disconnected;
                if (connectionLost || recovery?.Recovering == true)
                    return OnlineConnectionQuality.Reconnecting;
                return channel?.Ready == true ? OnlineConnectionQuality.Measuring : OnlineConnectionQuality.Waiting;
            }
        }

        internal double? RecoverySecondsRemaining => recovery?.SecondsRemaining;
        internal OnlineConnectionReading CaptureConnection() => channel.Latency.CaptureConnection();
        internal bool PeerLeftPregame => roomLaunch == null && PeerDeparted;
        internal bool PeerDeparted => !stop && channel?.PeerLeft == true;
        public int QueuedPackets=>outgoing.Count;
        private OnlineSessionChannel channel;
        private OnlineFrontendRecovery recovery;
        private ulong requestNotification,closedNotification;
        private IDisposable connectionNotifications;
        private bool connectionLost, peerClosedConnection;
        private readonly Queue<byte[]> outgoing=new();
        private readonly byte[] receiveBuffer=new byte[1170];
        private IEnumerator probe;
        private Coroutine running;
        private EOSStandaloneSession native;
        private ProductUserId peer;
        private SocketId socket;
        private bool stop,disposed,relayOnly;
        private GameSettings initial,agreedSettings;
        private string startedUtc;
        private bool ownsBackground,previousBackground;
        private ulong bytesSent,bytesReceived;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterShutdown()
        {
#if !UNITY_EDITOR
            Application.quitting -= ShutdownOnQuit;
            Application.quitting += ShutdownOnQuit;
#endif
        }

#if !UNITY_EDITOR
        private static void ShutdownOnQuit()
        {
            try { RetireActiveSession(); }
            finally { EOSStandaloneSession.Shutdown(); }
        }
#endif

        internal static void RetireActiveSession()
        {
            if (Current != null) Current.OnDestroy();
        }

        private void Awake()
        {
            if(Current!=null && Current!=this){Destroy(gameObject);return;}
            Current=this;DontDestroyOnLoad(gameObject);
        }
        public void Host(GameSettings settings,bool forceRelay=false)
        {
            if(Busy || running!=null)throw new InvalidOperationException("An online session is already running");
            initial=OnlineSetupRules.Normalize(settings);var invalid=OnlineSetupRules.Validate(initial,allowUnnamedTeams:true);
            if(!string.IsNullOrEmpty(invalid))throw new ArgumentException(invalid,nameof(settings));
            lastValidEarlySetup = initial;
            spectatorAdmission = new OnlineSpectatorAdmission();
            Begin(true,null,forceRelay);
        }
        public void Join(string lobbyCode,bool forceRelay=false)
        {
            if (!OnlineFrontendSessionPolicy.TryNormalizeLobbyCode(lobbyCode, out var code))
                throw new ArgumentException(OnlineFrontendSessionPolicy.LobbyCodePrompt, nameof(lobbyCode));
            if(Busy || running!=null)throw new InvalidOperationException("An online session is already running");
            Begin(false,code,forceRelay);
        }
        public void Watch(string matchCode, bool forceRelay = false)
        {
            if (!OnlineFrontendSessionPolicy.TryNormalizeLobbyCode(matchCode, out var code))
                throw new ArgumentException("Enter a Match Code that supports spectating.", nameof(matchCode));
            if (Busy || running != null) throw new InvalidOperationException("An online session is already running");
            Begin(false, code, forceRelay, watching: true);
        }

        public void CloseViewing()
        {
            spectatorAdmission?.CloseViewing();
            var closing = viewerLobby;
            viewerLobby = null;
            try { closing?.Dispose(); }
            catch (Exception error) { SpectatorError ??= error.Message; }
        }

        private void OpenViewing(EOSStandaloneSession session, string _)
        {
            if (spectatorAdmission?.ViewingEnabled != true) return;
            try { viewerLobby = new EosLiveSpectators(session, spectatorAdmission, TryEncodeSpectatorPublication, Time.realtimeSinceStartupAsDouble); }
            catch (Exception error) { SpectatorError = error.Message; CloseViewing(); }
        }

        private IEnumerator WatchExchange(EOSStandaloneSession session, ProductUserId host, SocketId watchSocket, string _)
        {
            viewerJoined = true;
            using var link = new EosSpectatorRoomLink(session, host, watchSocket,
                OnlineSpectatorAdmission.MatchIdentity(LobbyCode));
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!stop && !disposed)
            {
                session.Tick();
                double now = Time.realtimeSinceStartupAsDouble;
                if (link.PollHost() > 0)
                {
                    deadline = now + 20;
                    Status = "Spectating";
                    SpectatorPublication = link.Stream.Latest;
                    FollowSpectatorStage();
                    SpectatorUpdated?.Invoke(SpectatorPublication);
                }
                if (now >= deadline) throw new TimeoutException("The host stopped sending spectator updates.");
                yield return null;
            }
        }

        private void FollowSpectatorStage()
        {
            string stage = (string)SpectatorPublication["stage"];
            string nextScene = stage == "room" ? OnlineRoomStartup.SceneName : OnlineSpectatorPregameWire.SceneForStage(stage);
            if (nextScene == null || nextScene == SpectatorScene) return;
            if (stage == "room")
            {
                var bootstrap = OnlineSpectatorRoomProjection.Bootstrap(SpectatorPublication);
                if (bootstrap == null) return;
                spectatorRoom = new OnlineRoomSession((string)SpectatorPublication["matchId"], guestReplica: true,
                    bootstrap, spectator: true);
            }
            ApplicationManager.EnsureInstanceExists();
            ApplicationManager.Instance.SetSelectedRoomGameMode(ApplicationManager.OnlineGameMode);
            SpectatorScene = nextScene;
            if (stage == "room") RoomLoadingScreen.OpenRoom();
            else SceneManager.LoadScene(nextScene);
        }

        internal void LeaveSpectating()
        {
            MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
            Close();
            SceneManager.LoadScene(OnlineModeMenu.SceneName);
        }

        public void HostCheckpoint(Guid slot)
        {
            if (Busy || running != null) throw new InvalidOperationException("An online session is already running.");
            var store = new OnlineCheckpointStore();
            resumeCheckpoint = store.Load(slot);
            resumeSlot = slot;
            resumeRun = store.CreateRun(resumeCheckpoint);
            initial = OnlineSetupRules.Normalize(Newtonsoft.Json.Linq.JObject.FromObject(resumeRun.gameSettings).ToObject<GameSettings>());
            var invalid = OnlineSetupRules.Validate(initial);
            if (!string.IsNullOrEmpty(invalid)) throw new InvalidOperationException("The saved match settings are unsupported.");
            spectatorAdmission = new OnlineSpectatorAdmission(resumeCheckpoint.guestAccount);
            Begin(true, null, false);
        }
        private void Begin(bool hosting,string code,bool forceRelay,bool watching=false)
        {
            var entitlements = EntitlementManager.Instance;
            entitlements.RefreshCommercialOwnership();
            string authorization = entitlements.BaseGameAccessError();
            if (authorization.Length > 0) throw new InvalidOperationException(authorization);
            previousBackground=Application.runInBackground;ownsBackground=true;Application.runInBackground=true;
            Hosting=hosting;LobbyCode=code;relayOnly=forceRelay;stop=false;Busy=true;Error=null;
            IsSpectator = watching;
            viewerJoined = false;
            startedUtc=DateTime.UtcNow.ToString("O");
            RunDirectory=Path.Combine(Application.persistentDataPath,"OnlineSessions",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(RunDirectory);
            Status=hosting?"Creating an online session...":watching?"Opening the spectator connection...":"Joining the online session...";
            var route=OnlineFrontendSessionPolicy.Route(forceRelay);
            probe = hosting
                ? EOSStandalonePacketProbe.HostProbe(RunDirectory, Exchange, route, OnLobbyCodePublished,
                    onLobbyCreated: id => lobbyId = id, liveAdmission: spectatorAdmission,
                    openViewing: OpenViewing, closeViewing: CloseViewing,
                    requiredHost: resumeCheckpoint?.hostAccount, requiredGuest: resumeCheckpoint?.guestAccount,
                    hostIsLeaving: () => stop)
                : EOSStandalonePacketProbe.GuestProbe(code, watching ? WatchExchange : Exchange, route,
                    searchByCode: true, watchLobby: watching);
            running=StartCoroutine(Run());
        }
        private IEnumerator Run()
        {
            Exception failure=null;
            while(!disposed && probe!=null)
            {
                bool next=false;
                try
                {
                    if(stop && channel==null && !viewerJoined)break;
                    next=probe.MoveNext();
                }
                catch(Exception error){failure=error;}
                if(!next || failure!=null)break;
                try { viewerLobby?.Tick(Time.realtimeSinceStartupAsDouble); }
                catch (Exception error)
                {
                    SpectatorError = error.Message;
                    CloseViewing();
                }
                ExposeHostedCode();
                yield return probe.Current;
            }
            try{StopRoom();}catch(Exception error){failure??=error;}
            try{(probe as IDisposable)?.Dispose();}catch(Exception error){failure??=error;}
            probe=null;native=null;channel?.TransportLost();
            channel?.Entitlements?.ResetSetup();
            Busy=false;running=null;
            if(failure!=null && !stop)
            {
                Error=failure.Message;
                Status="Online connection failed. Leave the session to try again.";
                var startup = FindAnyObjectByType<OnlineRoomStartup>();
                if (!IsSpectator && startup?.Board != null)
                    startup.Board.PresentSessionDeparture(failure.Message + " Return to the main menu.");
                else if (startup != null && roomLaunch != null)
                {
                    OnlineModeMenu.ReturnFromFailedRoom(failure.Message);
                    Destroy(gameObject);
                }
                Debug.LogWarning("Online session failed: "+failure.Message);
            }
            else Status="Online session closed";
            Retain(failure);
            if(stop && !disposed)Destroy(gameObject);
        }
        private OnlineSetupHostChannel CreateHostSetupChannel(OnlineMatchProtocol protocol, string peerAccount, Func<double> clock)
        {
            // EOS has admitted the Away identity. Publish the waiting-room defaults in the
            // first setup snapshot and stop sampling the host's Away controls at this point.
            var settings = HostingResume ? initial : SampleEarlySetup();
            CaptureEarlySetup = null;
            return new OnlineSetupHostChannel(protocol, "frontend-host", peerAccount, settings, clock);
        }

        private IEnumerator Exchange(EOSStandaloneSession session,ProductUserId remote,SocketId socketId,string lobby)
        {
            native=session;peer=remote;socket=socketId;lobbyId=lobby;
            var compatibility=OnlineFrontendSessionPolicy.Compatibility();string match="online-"+lobby;
            string localAccount = session.UserId.ToString(), remoteAccount = remote.ToString();
            var entitlements = new OnlineSessionEntitlements(EntitlementManager.Instance, () => OnlineEntitlementDevelopment.Enforce,
                match, Hosting ? localAccount : remoteAccount, Hosting ? remoteAccount : localAccount,
                OnlineFrontendSessionPolicy.HostTeam, Hosting);
            var draftCatalog = OnlineDraftCatalog.Load();
            if(Hosting)
            {
                var protocol=OnlineFrontendSessionPolicy.CreateMatchProtocol(match,session.UserId.ToString(),remote.ToString(),compatibility);
                protocol.BindAuthenticatedAccount(session.UserId.ToString(),"frontend-host",compatibility);
                var hostChannel=CreateHostSetupChannel(protocol,remote.ToString(),()=>Time.realtimeSinceStartupAsDouble);
                if (HostingResume)
                {
                    if (!resumeCheckpoint.IsHost(session.UserId.ToString()) || !resumeCheckpoint.IsGuest(remote.ToString()))
                        throw new InvalidOperationException("Only the original managers can resume this match.");
                    hostChannel.EnableResume(OnlineRoomLaunchData.ResumeBootstrap(resumeRun));
                }
                else hostChannel.EnableDraft(s => new OnlineDraftAuthority(protocol, s,
                    entitlements.Frozen.EligibleCards(draftCatalog), rollClock: () => Time.realtimeSinceStartupAsDouble));
                channel=hostChannel;
            }
            else channel=new OnlineSetupGuestChannel(match,remote.ToString(),compatibility,OnlineFrontendSessionPolicy.HostTeam,()=>Time.realtimeSinceStartupAsDouble);
            channel.EnableEntitlements(entitlements, draftCatalog);
            channel.Outgoing+=Queue;
            channel.Client.DraftAgreed+=OnAgreed;
            ClientAvailable?.Invoke(channel.Client);
            if(channel is OnlineSetupHostChannel host)host.Begin();
            recovery=new OnlineFrontendRecovery(channel,()=>Time.realtimeSinceStartupAsDouble,()=>outgoing.Clear(),()=>outgoing.Count==0);
            RegisterConnectionNotifications();
            Status="Checking game versions and settings...";
            double handshakeDeadline = Time.realtimeSinceStartupAsDouble + 35;
            bool exchangedHello = false;
            try
            {
                while(!disposed)
                {
                    session.Tick();
                    // Drain an explicit leave before a close callback can rotate the nonce.
                    Poll();
                    if(peerClosedConnection)channel.MarkPeerLeft();
                    if(channel.Fault!=null)throw new InvalidOperationException(channel.Fault);
                    if(channel.PeerLeft)
                    {
                        if (channel.PeerResumeFailed) throw new InvalidOperationException("The other manager could not restore the saved match.");
                        if (roomLifetime?.Session.IsResuming == true && roomBoard == null)
                            throw new InvalidOperationException("The other manager cancelled the resume.");
                        Status="The other manager left the session.";
                        if (roomBoard != null)
                        {
                            roomBoard.controls?.SetConnected(false);
                            roomBoard.PresentSessionDeparture("The other manager left the match.", allowCheckpoint: Hosting);
                            // Hold the authority and its checkpoint binding until the remaining manager exits.
                            while (!disposed && !stop) yield return null;
                        }
                        break;
                    }
                    if(stop)break;
                    if(connectionLost){connectionLost=false;recovery.ConnectionLost();}
                    Flush();PollReturningGuest();recovery.Tick();channel.Tick();Flush();
                    exchangedHello |= channel.Ready;
                    if ((!exchangedHello || HostingResume && roomLaunch == null)
                        && Time.realtimeSinceStartupAsDouble > handshakeDeadline)
                        throw new TimeoutException("The online handshake did not finish. Check that both games use the same version.");
                    if(recovery.Expired)throw new TimeoutException("The other manager did not reconnect within five minutes.");
                    if (roomLaunch == null && channel.Ready)
                    {
                        var restored = Hosting
                            ? (channel as OnlineSetupHostChannel)?.ResumeAcknowledged == true ? resumeRun : null
                            : channel.ResumeData;
                        if (restored != null)
                        {
                            try { LaunchRoom(restored, resume: true); }
                            catch
                            {
                                channel.Leave(resumeFailed: true);
                                Flush();
                                throw;
                            }
                        }
                    }
                    if(roomLifetime!=null)
                    {
                        if(gameplay==null)
                        {
                            var startup=FindAnyObjectByType<OnlineRoomStartup>();
                            if (startup?.Failure != null || Time.realtimeSinceStartupAsDouble > roomStartupDeadline)
                            {
                                if (roomLifetime.Session.IsResuming)
                                {
                                    channel.Leave(resumeFailed: true);
                                    Flush();
                                }
                                throw new InvalidOperationException(startup?.Failure ?? "Room initialization timed out.");
                            }
                            if(startup?.Board!=null)
                            {
                                roomBoard=startup.Board;
                                var exchange=new EOSGroundPassExchange(roomBoard,RunDirectory);
                                if (Hosting) spectatorRoomSource = exchange;
                                gameplay=Hosting?exchange.Host(native,peer,socket,lobbyId):exchange.Guest(native,peer,socket,lobbyId);
                            }
                        }
                        if (gameplay != null && !gameplay.MoveNext())
                        {
                            Status = "Online match finished.";
                            // Keep the final publication available to viewers until the host leaves.
                            while (Hosting && viewerLobby != null && !stop && !disposed)
                            {
                                session.Tick();
                                yield return null;
                            }
                            break;
                        }
                        Status=recovery.Recovering?"Connection interrupted. Waiting for the other manager...":"Online match connected";
                    }
                    else if(recovery.Recovering)Status="Connection interrupted. Waiting for the other manager to reconnect...";
                    else if(HostingResume)Status="Waiting for the original guest.";
                    else if(channel.Ready)Status=agreedSettings==null?"Connected. Review your selections.":"Both managers agreed. Preparing Draft...";
                    yield return null;
                }
            }
            finally
            {
                try{StopRoom();}
                finally{RemoveConnectionNotifications();}
            }
            channel.TransportLost();
        }
        private bool SamePeer(ProductUserId remote,SocketId? remoteSocket)=>remote?.ToString()==peer?.ToString() && remoteSocket?.SocketName==socket.SocketName;
        private bool ReservedPeerIsMember()
        {
            var lobby=native.Platform.GetLobbyInterface();var copy=new CopyLobbyDetailsHandleOptions{LocalUserId=native.UserId,LobbyId=lobbyId};
            if(lobby.CopyLobbyDetailsHandle(ref copy,out var details)!=Result.Success || details==null)return false;
            try
            {
                var countOptions=new LobbyDetailsGetMemberCountOptions();uint count=details.GetMemberCount(ref countOptions);
                for(uint i=0;i<count;i++){var index=new LobbyDetailsGetMemberByIndexOptions{MemberIndex=i};if(details.GetMemberByIndex(ref index)?.ToString()==peer.ToString())return true;}
                return false;
            }
            finally{details.Release();}
        }
        private void RegisterConnectionNotifications()
        {
            var p2p=native.Platform.GetP2PInterface();
            var request=new AddNotifyPeerConnectionRequestOptions{LocalUserId=native.UserId,SocketId=socket};
            requestNotification=p2p.AddNotifyPeerConnectionRequest(ref request,null,(ref OnIncomingConnectionRequestInfo info)=>
            {
                if(!SamePeer(info.RemoteUserId,info.SocketId) || !ReservedPeerIsMember())return;
                var accept=new AcceptConnectionOptions{LocalUserId=native.UserId,RemoteUserId=peer,SocketId=socket};p2p.AcceptConnection(ref accept);
            });
            var closed=new AddNotifyPeerConnectionClosedOptions{LocalUserId=native.UserId,SocketId=socket};
            closedNotification=p2p.AddNotifyPeerConnectionClosed(ref closed,null,(ref OnRemoteConnectionClosedInfo info)=>
            {
                if(!SamePeer(info.RemoteUserId,info.SocketId))return;
                if(info.Reason==ConnectionClosedReason.ClosedByPeer)peerClosedConnection=true;
                else connectionLost=true;
            });
            var lobby=native.Platform.GetLobbyInterface();
            var memberOptions=new AddNotifyLobbyMemberStatusReceivedOptions();
            ulong membership=lobby.AddNotifyLobbyMemberStatusReceived(ref memberOptions,null,(ref LobbyMemberStatusReceivedCallbackInfo info)=>
            {
                if(info.LobbyId!=lobbyId)return;
                if(info.CurrentStatus==LobbyMemberStatus.Closed || (info.CurrentStatus is LobbyMemberStatus.Left or LobbyMemberStatus.Kicked
                    && info.TargetUserId?.ToString()==peer?.ToString()))peerClosedConnection=true;
            });
            ulong requestId=requestNotification,closedId=closedNotification;
            connectionNotifications=native.OwnNativeSubscription(()=>
            {
                if(requestId!=0)p2p.RemoveNotifyPeerConnectionRequest(requestId);
                if(closedId!=0)p2p.RemoveNotifyPeerConnectionClosed(closedId);
                if(membership!=0)lobby.RemoveNotifyLobbyMemberStatusReceived(membership);
            });
            if(requestId==0 || closedId==0 || membership==0){RemoveConnectionNotifications();throw new InvalidOperationException("Could not observe online connection recovery");}
        }
        private void RemoveConnectionNotifications()
        {
            var owned=connectionNotifications;connectionNotifications=null;
            requestNotification=closedNotification=0;owned?.Dispose();
        }
        private void PollReturningGuest()
        {
            if(!Hosting)return;
            var p2p=native.Platform.GetP2PInterface();var receive=new ReceivePacketOptions{LocalUserId=native.UserId,MaxDataSizeBytes=(uint)receiveBuffer.Length,RequestedChannel=7};
            for(int i=0;i<8;i++)
            {
                ProductUserId sender=null;var receivedSocket=new SocketId();
                var result=p2p.ReceivePacket(ref receive,ref sender,ref receivedSocket,out var channelId,new ArraySegment<byte>(receiveBuffer),out var size);
                if(result==Result.NotFound)return;
                if(result!=Result.Success)throw new IOException("Receiving reconnect handshake failed: "+result);
                if(!SamePeer(sender,receivedSocket) || channelId!=7 || !ReservedPeerIsMember())continue;
                string hello=System.Text.Encoding.ASCII.GetString(receiveBuffer,0,(int)size);
                string expected="ca-m0-hello:"+lobbyId;
                if(hello.Length!=expected.Length+OnlineSpectatorAdmission.CodeLength || !hello.StartsWith(expected,StringComparison.Ordinal)
                    || spectatorAdmission?.TryAdmitAway(sender.ToString(),hello.Substring(expected.Length))!=true)continue;
                recovery.ConnectionLost();var ack=System.Text.Encoding.ASCII.GetBytes("ca-m0-ack:"+lobbyId);
                var send=new SendPacketOptions{LocalUserId=native.UserId,RemoteUserId=peer,SocketId=socket,Channel=7,Data=new ArraySegment<byte>(ack),AllowDelayedDelivery=false,Reliability=PacketReliability.ReliableOrdered};
                p2p.SendPacket(ref send);
            }
        }
        private void Queue(byte[] packet)
        {
            if(outgoing.Count>=OnlineFrontendSessionPolicy.MaxQueuedPackets)throw new InvalidOperationException("Online control queue exceeded its limit");
            outgoing.Enqueue(packet);
        }
        private void Flush()
        {
            var p2p=native.Platform.GetP2PInterface();
            for(int i=0;i<128 && outgoing.Count>0;i++)
            {
                var packet=outgoing.Peek();var options=new SendPacketOptions{LocalUserId=native.UserId,RemoteUserId=peer,SocketId=socket,
                    Channel=OnlineFrontendSessionPolicy.Channel,Data=new ArraySegment<byte>(packet),AllowDelayedDelivery=false,Reliability=PacketReliability.ReliableOrdered};
                var result=p2p.SendPacket(ref options);
                if(result==Result.LimitExceeded || result==Result.NoConnection || result==Result.TimedOut)return;
                if(result!=Result.Success)throw new IOException("Sending online session data failed: "+result);
                outgoing.Dequeue();bytesSent+=(ulong)packet.Length;
            }
        }
        private void Poll()
        {
            if(channel.PeerLeft)return;
            var p2p=native.Platform.GetP2PInterface();var options=new ReceivePacketOptions{LocalUserId=native.UserId,MaxDataSizeBytes=(uint)receiveBuffer.Length,RequestedChannel=OnlineFrontendSessionPolicy.Channel};
            for(int i=0;i<128;i++)
            {
                ProductUserId sender=null;var receivedSocket=new SocketId();
                var result=p2p.ReceivePacket(ref options,ref sender,ref receivedSocket,out var channelId,new ArraySegment<byte>(receiveBuffer),out var size);
                if(result==Result.NotFound || peerClosedConnection && result==Result.NoConnection)return;
                if(result!=Result.Success)throw new IOException("Receiving online session data failed: "+result);
                if(sender?.ToString()!=peer.ToString() || channelId!=OnlineFrontendSessionPolicy.Channel || receivedSocket.SocketName!=socket.SocketName)continue;
                bytesReceived+=size;channel.Receive(sender.ToString(),receiveBuffer,(int)size);
                if(channel.PeerLeft)return;
            }
        }
        private void Update()
        {
            if (Hosting && channel == null && !stop && CaptureEarlySetup != null)
                SampleEarlySetup();
            if(!IsSpectator && !stop && roomLaunch==null && announcedDraft!=null && Draft==null && Client?.Phase=="setup"
                && SceneManager.GetActiveScene().name=="Draft")
            {
                announcedDraft=null;
                agreedSettings=null;
                SceneManager.LoadScene("CreateNewGameScene");
                return;
            }
            if(Draft!=null && !ReferenceEquals(announcedDraft,Draft))
            {
                announcedDraft=Draft;DraftAvailable?.Invoke(Draft);
                if(agreedSettings!=null && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="CreateNewGameScene")UnityEngine.SceneManagement.SceneManager.LoadScene("Draft");
            }
            if(roomLaunch==null && Draft?.Connected==true && Draft.Phase=="room-ready")
            {
                LaunchRoom(OnlineRoomLaunchData.Create(Draft.Capture()), resume: false);
            }
        }

        private void LaunchRoom(MatchManager.GameData data, bool resume)
        {
            ApplicationManager.EnsureInstanceExists();
            roomLaunch = data;
            if (!resume)
                File.WriteAllText(Path.Combine(RunDirectory,"room-bootstrap.json"),
                    Newtonsoft.Json.JsonConvert.SerializeObject(data, Newtonsoft.Json.Formatting.Indented));
            string match = "ground-" + lobbyId;
            roomLifetime = resume
                ? OnlineRoomLaunchLifetime.Resume(match, !Hosting, roomLaunch, RunDirectory, resumeCheckpoint, resumeSlot)
                : new OnlineRoomLaunchLifetime(match, !Hosting, roomLaunch, RunDirectory);
            roomStartupDeadline = Time.realtimeSinceStartupAsDouble + 40;
            RoomPrepared?.Invoke(OnlineRoomLaunchData.Copy(roomLaunch));
            RoomLoadingScreen.OpenRoom();
        }

        private void OnLobbyCodePublished(string code)
        {
            pendingHostedCode = code;
            Status = "Opening the spectator lobby…";
        }

        private void ExposeHostedCode()
        {
            if (pendingHostedCode == null || !OnlineFrontendSessionPolicy.IsMatchCodeReady(
                    spectatorAdmission?.ViewingEnabled == true, viewerLobby?.Ready == true))
                return;
            LobbyCode = pendingHostedCode;
            pendingHostedCode = null;
            Status = SpectatorError == null ? "Share the Match Code." : "Share the Match Code to join as Away.";
        }

        private void OnAgreed(GameSettings settings)
        {
            agreedSettings=OnlineSetupRules.Copy(settings);Status="Both managers agreed. Preparing Draft...";
            DraftAgreed?.Invoke(OnlineSetupRules.Copy(settings));
        }
        public void Close()
        {
            if(stop)return;stop=true;Status="Closing the online session...";
            CloseViewing();
            try{channel?.Leave();if(native?.Platform!=null && outgoing.Count>0)Flush();}catch(Exception error){Debug.LogWarning("Online leave: "+error.Message);}
            // A menu may unload Room in this same call stack. Release subscriptions,
            // holds and coroutines before any scene-owned controls are destroyed.
            try{StopRoom();}catch(Exception error){Debug.LogWarning("Online Room cleanup: "+error.Message);}
            if(!Busy)Destroy(gameObject);
        }
        [Serializable] private sealed class Report
        {
            public string role,status,message,platform,startedUtc,completedUtc,routingPolicy;
            public ulong bytesSent,bytesReceived;public OnlineLatencySummary latency;public bool setupAgreed;
        }
        private void Retain(Exception failure)
        {
            if(RunDirectory==null)return;
            try{File.WriteAllText(Path.Combine(RunDirectory,"frontend-session-report.json"),JsonUtility.ToJson(new Report{role=IsSpectator?"spectator":Hosting?"host":"guest",status=failure==null?"closed":"failed",
                message=failure?.Message,platform=Application.platform.ToString(),startedUtc=startedUtc,completedUtc=DateTime.UtcNow.ToString("O"),
                routingPolicy=OnlineFrontendSessionPolicy.Route(relayOnly).ToString(),bytesSent=bytesSent,bytesReceived=bytesReceived,latency=Latency,setupAgreed=agreedSettings!=null},true));}
            catch(IOException error){Debug.LogWarning("Could not retain the online session report: "+error.Message);}
        }
        private void OnDestroy()
        {
            if(disposed)return;disposed=true;
            channel?.Entitlements?.ResetSetup();
            spectatorRoom?.Dispose();
            spectatorRoom = null;
            try{StopRoom();}catch(Exception error){Debug.LogWarning("Online Room cleanup: "+error.Message);}
            try{(probe as IDisposable)?.Dispose();}catch(Exception error){Debug.LogWarning("Online session cleanup: "+error.Message);}
            probe=null;if(ownsBackground)Application.runInBackground=previousBackground;
            if(Current==this)Current=null;
        }
        private void StopRoom()
        {
            try{(gameplay as IDisposable)?.Dispose();}
            finally
            {
                gameplay=null;
                spectatorRoomSource=null;
                try
                {
                    if(roomBoard!=null)
                    {
                        if(roomBoard.controls!=null)roomBoard.controls.SetConnected(false);
                        // Rules coroutines cannot outlive their authenticated transport.
                        if (roomBoard.usesNativeRoom)
                            roomBoard.GetComponent<OnlineRoomStartup>().StopRules();
                        else
                        {
                            foreach(var component in roomBoard.authorityRoot.GetComponentsInChildren<MonoBehaviour>(true))
                                if(component!=null)component.StopAllCoroutines();
                            roomBoard.authorityRoot.SetActive(false);
                        }
                    }
                }
                finally{roomBoard=null;roomLifetime?.Dispose();roomLifetime=null;}
            }
        }
    }
}
