using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
namespace CounterAttack.Online
{
    // Identity here is supplied by the authenticated transport, never by packet data.
    public abstract class OnlineSessionChannel
    {
        public event Action<byte[]> Outgoing;
        public string Fault {get;protected set;}
        public string Nonce {get;protected set;}
        public bool PeerLeft {get;private set;}
        public bool PeerResumeFailed {get;private set;}
        public abstract OnlineSetupClient Client {get;}
        public OnlineSessionEntitlements Entitlements { get; private set; }
        protected OnlineDraftCard[] EntitlementCatalog { get; private set; }
        private double nextOwnershipCheck;
        protected virtual bool SamplingOwnership => ResumeData == null;

        public virtual void EnableEntitlements(OnlineSessionEntitlements entitlements, OnlineDraftCard[] catalog)
        {
            Entitlements = entitlements;
            EntitlementCatalog = catalog;
            Client.Entitlements = entitlements;
            Client.EntitlementCatalog = catalog;
        }

        protected void RefreshOwnership(bool refreshProvider = false)
        {
            var report = Entitlements?.RefreshLocal(refreshProvider);
            if (report == null) return;
            Send(new OnlineSessionMessage { kind = "ownership", ownership = report });
            SendOwnershipAcknowledgement();
            OwnershipChanged();
        }

        private void SendOwnershipAcknowledgement()
        {
            if (Entitlements.Current != null)
                Send(new OnlineSessionMessage { kind = "ownership-ack", entitlementAgreement = Entitlements.Current.Agreement });
        }

        private bool ReceiveOwnership(OnlineSessionMessage message)
        {
            // The guest can receive the report before the first connected setup snapshot.
            // Receive has already checked the authenticated sender, match and nonce.
            if (Entitlements == null || Entitlements.Frozen != null) return false;
            if (message.kind == "ownership-ack")
            {
                if (!Entitlements.Acknowledge(message.entitlementAgreement)) return false;
                Client.NotifyEntitlementsChanged();
                return true;
            }
            if (!Entitlements.AcceptReportedOwnership(message.ownership)) return false;
            SendOwnershipAcknowledgement();
            OwnershipChanged();
            return true;
        }

        protected virtual void OwnershipChanged() => Client.NotifyEntitlementsChanged();

        public OnlineDraftClient Draft {get;protected set;}
        public MatchManager.GameData ResumeData {get;protected set;}
        public OnlineRoundTripStatistics Latency {get;}
        protected readonly string matchId,remoteAccount;
        protected readonly OnlineCompatibility compatibility;
        protected readonly Func<double> clock;
        protected OnlineSessionWire wire=new();
        private long ping;
        private double nextHeartbeat;
        private long pointerSequence, peerPointerSequence;
        private double peerPointerReceivedAt;
        private string peerPointerStage;
        private OnlineRoomPointer peerPointer;
        public double LastReceived {get;private set;}
        protected OnlineSessionChannel(string matchId,string remoteAccount,OnlineCompatibility compatibility,Func<double> monotonicSeconds)
        {
            OnlineProtocolIds.Require(matchId,nameof(matchId));OnlineProtocolIds.Require(remoteAccount,nameof(remoteAccount));
            this.matchId=matchId;this.remoteAccount=remoteAccount;this.compatibility=compatibility??throw new ArgumentNullException(nameof(compatibility));
            clock=monotonicSeconds??throw new ArgumentNullException(nameof(monotonicSeconds));Latency=new(clock);LastReceived=clock();
        }
        protected void Send(OnlineSessionMessage message)
        {
            message.matchId=matchId;message.nonce=Nonce;
            foreach(var packet in OnlineSessionWire.Encode(message))Outgoing?.Invoke(packet);
        }
        protected OnlineSessionMessage Hello(OnlineSetupState state=null)=>new(){kind="hello",protocol=compatibility.Protocol,rules=compatibility.Rules,catalog=compatibility.Catalog,state=state};
        protected bool Compatible(OnlineSessionMessage message)=>message.protocol==compatibility.Protocol && message.rules==compatibility.Rules && message.catalog==compatibility.Catalog;
        protected static bool ValidNonce(string nonce)=>Guid.TryParseExact(nonce,"N",out var guid) && guid!=Guid.Empty;
        internal void PublishPointer(string stage, OnlineRoomPointer pointer)
        {
            if (Ready && !PeerLeft)
                Send(new OnlineSessionMessage { kind = "pointer", status = stage, sequence = ++pointerSequence, pointer = pointer });
        }

        internal OnlineRoomPointer ReadPeerPointer(string stage) =>
            Ready && !PeerLeft && stage == peerPointerStage && clock() - peerPointerReceivedAt <= 0.6 ? peerPointer : null;

        private bool ReceivePointer(OnlineSessionMessage message)
        {
            if (!Ready || message.sequence <= peerPointerSequence) return false;
            peerPointerSequence = message.sequence;
            peerPointerStage = message.status;
            peerPointer = message.pointer;
            peerPointerReceivedAt = clock();
            return true;
        }
        protected void BindDraftDrag()
        {
            var draft=Draft;
            draft.DragPublished+=frame=>
            {
                if(Ready && ReferenceEquals(Draft,draft))Send(new OnlineSessionMessage{kind="draft-drag",draftDrag=frame});
            };
        }
        public bool Receive(string authenticatedAccount,byte[] packet,int length)
        {
            if(authenticatedAccount!=remoteAccount || PeerLeft)return false;
            OnlineSessionMessage message;
            try{message=wire.Receive(packet,length,true);}catch(InvalidDataException){return false;}
            if(message==null)return true;
            if(message.matchId!=matchId)return false;
            bool accepted;
            if(message.kind=="hello")accepted=ReceiveHello(message);
            else
            {
                if(message.nonce!=Nonce || !ValidNonce(Nonce))return false;
                if(message.kind=="leave"){MarkPeerLeft(message.status=="resume-failed");accepted=true;}
                else if(message.kind=="heartbeat")
                {
                    accepted=message.sequence>0 && (message.status=="ping" || message.status=="pong");
                    if(accepted && message.status=="ping")Send(new OnlineSessionMessage{kind="heartbeat",status="pong",sequence=message.sequence});
                    else if(accepted)Latency.Replied(message.sequence);
                }
                else if(message.kind=="draft-drag")accepted=Ready && Draft?.ReceiveDrag(message.draftDrag)==true;
                else if(message.kind=="pointer")accepted=ReceivePointer(message);
                else if (message.kind is "ownership" or "ownership-ack") accepted = ReceiveOwnership(message);
                else accepted=Dispatch(message);
            }
            if(accepted)LastReceived=clock();return accepted;
        }
        public virtual void Tick()
        {
            if (!Ready) return;
            if (SamplingOwnership && Entitlements != null && Entitlements.Frozen == null && clock() >= nextOwnershipCheck)
            {
                nextOwnershipCheck = clock() + 0.25;
                RefreshOwnership();
            }
            if(clock()<nextHeartbeat)return;
            nextHeartbeat=clock()+1;long sequence=checked(++ping);Latency.Sent(sequence);
            Send(new OnlineSessionMessage{kind="heartbeat",status="ping",sequence=sequence});
        }
        public void Leave(bool resumeFailed=false)
        {
            if (ValidNonce(Nonce)) Send(new OnlineSessionMessage { kind = "leave", status = resumeFailed ? "resume-failed" : null });
            Entitlements?.ResetSetup();
            TransportLost();
        }
        internal void MarkPeerLeft(bool resumeFailed=false)
        {
            if(PeerLeft)return;
            PeerLeft=true;
            PeerResumeFailed=resumeFailed;
            Entitlements?.ResetSetup();
            TransportLost();
        }
        public void TransportLost(){peerPointer=null;Client.SetTransportAvailable(false);Draft?.SetTransportAvailable(false);Lost();}
        protected void ResetPeerPointer(){peerPointer=null;peerPointerSequence=0;}
        protected virtual void Lost(){}
        protected void RestartLiveness(){PeerLeft=false;LastReceived=clock();Client.SetTransportAvailable(true);Draft?.SetTransportAvailable(true);}
        public abstract bool Ready {get;}
        protected abstract bool ReceiveHello(OnlineSessionMessage message);
        protected abstract bool Dispatch(OnlineSessionMessage message);
    }
    public sealed class OnlineSetupHostChannel:OnlineSessionChannel
    {
        public override OnlineSetupClient Client {get;}
        public OnlineSetupAuthority Authority {get;}
        private readonly OnlineMatchProtocol protocol;
        private readonly string localConnection;
        private string remoteConnection;
        public OnlineDraftAuthority DraftAuthority {get;private set;}
        private Func<GameSettings,OnlineDraftAuthority> draftFactory;
        private MatchManager.GameData resumeBootstrap;
        private string resumeToken;
        private OnlineSetupRequest pendingStart;
        private string pendingStartAgreement;
        private double startDeadline;
        private bool resumeSent;
        public bool ResumeAcknowledged {get;private set;}
        protected override bool SamplingOwnership => !ResumeAcknowledged;
        public override bool Ready=>protocol.BothConnected && Fault==null;
        public OnlineSetupHostChannel(OnlineMatchProtocol protocol,string localConnection,string peerAccount,GameSettings settings,Func<double> clock)
            :base(protocol.MatchId,peerAccount,protocol.Compatibility,clock)
        {
            this.protocol=protocol;this.localConnection=localConnection;
            if(!protocol.TryGetTeam(localConnection,out var team) || team!=protocol.HostTeam)throw new ArgumentException("Host connection is not authenticated");
            Authority=new(protocol,settings);Client=new(protocol.MatchId,protocol.HostTeam);Client.Apply(Authority.Capture());
            Client.Requested+=Local;
        }
        public void Begin()
        {
            CancelStart();
            if (Entitlements?.Frozen == null) Entitlements?.ResetSetup();
            resumeSent = false;
            if(remoteConnection!=null)protocol.Disconnect(remoteConnection);
            remoteConnection=null;Nonce=Guid.NewGuid().ToString("N");wire=new();Fault=null;Latency.ResetConnection();RestartLiveness();
            ResetPeerPointer();
            Client.Apply(Authority.Capture());Send(Hello(Authority.Capture()));
            if(DraftAuthority!=null)Draft.Apply(DraftAuthority.Capture());
        }
        public void EnableDraft(Func<GameSettings,OnlineDraftAuthority> factory)=>draftFactory=factory??throw new ArgumentNullException(nameof(factory));
        internal void EnableResume(MatchManager.GameData bootstrap)
        {
            resumeBootstrap = bootstrap ?? throw new ArgumentNullException(nameof(bootstrap));
            resumeToken = Guid.NewGuid().ToString("N");
        }
        public override void Tick()
        {
            base.Tick();
            if (pendingStart != null && clock() >= startDeadline) CancelStart();
            if (resumeBootstrap != null && Ready && !resumeSent &&
                (Entitlements == null || Entitlements.Agreed && Entitlements.Current.BaseAuthorized))
                SendResume();
            if(DraftAuthority==null)return;
            if(DraftAuthority.AdvanceRollResult() || DraftAuthority.AdvanceAutomaticRoll())PublishDraft();
        }
        private void PublishDraft()
        {
            var setup=Authority.Capture();
            if(DraftAuthority==null && setup.phase=="draft-ready" && draftFactory!=null)
            {
                DraftAuthority=draftFactory(setup.settings);
                if(DraftAuthority==null)return;
                Draft=new OnlineDraftClient(matchId,protocol.HostTeam);Draft.Requested+=LocalDraft;BindDraftDrag();
            }
            if(DraftAuthority==null)return;
            var snapshot=DraftAuthority.Capture();
            if(Ready)Send(new OnlineSessionMessage{kind="draft-state",draftState=snapshot});Draft.Apply(snapshot);
        }
        private void LocalDraft(OnlineDraftRequest request)
        {
            var reply=DraftAuthority.Submit(localConnection,request);var snapshot=DraftAuthority.Capture();
            if(Ready)Send(new OnlineSessionMessage{kind="draft-state",draftState=snapshot});
            Draft.Receive(request.sequence,reply.Status,snapshot);
        }
        public void ResendHello()
        {if(!Ready && ValidNonce(Nonce) && Fault==null && !PeerLeft)Send(Hello(Authority.Capture()));}
        protected override bool ReceiveHello(OnlineSessionMessage message)
        {
            if(message.nonce!=Nonce || !ValidNonce(Nonce))return false;
            if(!Compatible(message)){Fault="Both games must use the same version and player catalog.";return false;}
            string connection="frontend-peer-"+Nonce;
            if(!protocol.BindAuthenticatedAccount(remoteAccount,connection,compatibility))return false;
            remoteConnection=connection;
            RefreshOwnership(refreshProvider: true);
            if (resumeBootstrap != null)
            {
                if (Entitlements == null) SendResume();
                return true;
            }
            var state=Authority.Capture();Send(new OnlineSessionMessage{kind="setup-state",state=state});Client.Apply(state);PublishDraft();return true;
        }
        private void SendResume()
        {
            resumeSent = true;
            Send(new OnlineSessionMessage { kind = "setup-state", state = Authority.Capture() });
            Send(new OnlineSessionMessage { kind = "resume-bootstrap", resumeData = resumeBootstrap, resumeToken = resumeToken });
        }

        protected override void OwnershipChanged()
        {
            CancelStart();
            if (resumeBootstrap != null)
            {
                if (!ResumeAcknowledged) resumeSent = false;
            }
            else
            {
                Authority.EntitlementsChanged();
                var state = Authority.Capture();
                Send(new OnlineSessionMessage { kind = "setup-state", state = state });
                Client.Apply(state);
            }
            base.OwnershipChanged();
        }

        protected override void Lost()
        {
            CancelStart();
            if(remoteConnection!=null)protocol.Disconnect(remoteConnection);
            Client.Apply(Authority.Capture());
            if(DraftAuthority!=null)Draft.Apply(DraftAuthority.Capture());
        }
        private void Local(OnlineSetupRequest request)
        {
            if (resumeBootstrap != null) return;
            if (Entitlements != null && request.intent == OnlineSetupIntent.Start)
            {
                ProposeStart(request);
                return;
            }
            CommitLocal(request);
        }

        private void CommitLocal(OnlineSetupRequest request)
        {
            var reply=SubmitSetup(localConnection,request);var state=Authority.Capture();
            Client.Receive(request.sequence,reply.Status,state);
            if(RetireDraft(request,reply))return;
            if(Ready)Send(new OnlineSessionMessage{kind="setup-state",state=Authority.Capture()});
            PublishDraft();
        }
        private OnlineCommandReply SubmitSetup(string connection,OnlineSetupRequest request)
        {
            if(request.intent==OnlineSetupIntent.BackToSetup && (DraftAuthority==null || DraftAuthority.Capture().phase=="room-ready"))
                return new OnlineCommandReply(OnlineCommandStatus.NotReady,Authority.Capture().revision);
            return Authority.Submit(connection,request);
        }
        public override void EnableEntitlements(OnlineSessionEntitlements entitlements, OnlineDraftCard[] catalog)
        {
            base.EnableEntitlements(entitlements, catalog);
            Authority.RestrictDraftSources = settings => entitlements.Current?.RestrictDraftSources(settings) == true;
            Authority.ValidateEntitlements = (settings, team) => Client.EntitlementError(settings, team);
        }

        private void ProposeStart(OnlineSetupRequest request)
        {
            RefreshOwnership(refreshProvider: true);
            var state = Authority.Capture();
            if (request.revision != state.revision || !state.homeReady || !state.awayReady
                || Client.EntitlementError(state.settings) != null)
            {
                Client.Receive(request.sequence, OnlineCommandStatus.NotReady, state);
                return;
            }
            pendingStart = request;
            pendingStartAgreement = Entitlements.Current.Agreement;
            startDeadline = clock() + 10;
            Send(new OnlineSessionMessage { kind = "entitlement-start", sequence = request.sequence,
                entitlementAgreement = pendingStartAgreement, state = state });
        }

        private void CancelStart()
        {
            if (pendingStart == null) return;
            var request = pendingStart;
            pendingStart = null;
            Client.Receive(request.sequence, OnlineCommandStatus.NotReady, Authority.Capture());
        }

        private bool AcknowledgeStart(OnlineSessionMessage message)
        {
            if (!Ready || pendingStart == null || message.sequence != pendingStart.sequence) return false;
            RefreshOwnership(refreshProvider: true);
            if (pendingStart == null) return false;
            var state = Authority.Capture();
            if (message.entitlementAgreement != pendingStartAgreement || pendingStart.revision != state.revision
                || Client.EntitlementError(state.settings) != null)
            {
                CancelStart();
                return false;
            }
            var request = pendingStart;
            pendingStart = null;
            var permissions = Entitlements.Current;
            Authority.EntitlementAgreement = permissions.Agreement;
            Authority.EntitlementStartSequence = request.sequence;
            var reply = SubmitSetup(localConnection, request);
            if (reply.Status == OnlineCommandStatus.Accepted) Entitlements.Freeze(permissions);
            state = Authority.Capture();
            Send(new OnlineSessionMessage { kind = "setup-state", state = state });
            Client.Receive(request.sequence, reply.Status, state);
            PublishDraft();
            return true;
        }

        private bool RetireDraft(OnlineSetupRequest request,OnlineCommandReply reply)
        {
            if(request.intent!=OnlineSetupIntent.BackToSetup || reply.Status!=OnlineCommandStatus.Accepted)return false;
            Draft.Requested-=LocalDraft;
            Draft.SetTransportAvailable(false);
            Draft=null;
            DraftAuthority=null;
            Entitlements?.ResetSetup();
            // Give the next draft a fresh packet namespace, including in-flight drag frames.
            Begin();
            return true;
        }
        protected override bool Dispatch(OnlineSessionMessage message)
        {
            if (message.kind == "entitlement-start-ack") return AcknowledgeStart(message);
            if (resumeBootstrap != null)
            {
                if (!Ready || !resumeSent || message.kind != "resume-ack" || message.resumeToken != resumeToken || ResumeAcknowledged)
                    return false;
                ResumeAcknowledged = true;
                return true;
            }
            if(Ready && DraftAuthority!=null && message.kind=="draft-request" && message.draftRequest!=null)
            {
                var draftReply=DraftAuthority.Submit(remoteConnection,message.draftRequest);var snapshot=DraftAuthority.Capture();
                Send(new OnlineSessionMessage{kind="draft-reply",sequence=message.draftRequest.sequence,status=draftReply.Status.ToString(),draftState=snapshot});Draft.Apply(snapshot);return true;
            }
            if(!Ready || message.kind!="setup-request" || message.request==null || message.request.matchId!=matchId)return false;
            RefreshOwnership();
            var reply=SubmitSetup(remoteConnection,message.request);var state=Authority.Capture();
            // Queue acknowledgement before a local view can react with another edit.
            Send(new OnlineSessionMessage{kind="setup-reply",sequence=message.request.sequence,status=reply.Status.ToString(),state=state});
            Client.Apply(state);if(!RetireDraft(message.request,reply))PublishDraft();return true;
        }
    }
    public sealed class OnlineSetupGuestChannel:OnlineSessionChannel
    {
        public override OnlineSetupClient Client {get;}
        public override bool Ready=>Client.Connected && Fault==null;
        private readonly OnlineTeam expectedHost;
        private readonly HashSet<string> retired=new(StringComparer.Ordinal);
        private readonly Queue<string> order=new();
        private string resumeToken;
        // Keep the accepted proposal across a same-match transport reconnect.
        // Subsequent ownership notifications cannot retroactively revoke that reservation.
        private OnlineSessionPermissions reservedPermissions;
        private OnlineSetupState reservedSetup;
        private long reservedSequence;
        private HashSet<string> eligibleDraftIds;
        public OnlineSetupGuestChannel(string matchId,string hostAccount,OnlineCompatibility compatibility,OnlineTeam expectedHost,Func<double> clock)
            :base(matchId,hostAccount,compatibility,clock)
        {
            this.expectedHost=expectedHost;Client=new(matchId,expectedHost==OnlineTeam.Home?OnlineTeam.Away:OnlineTeam.Home);
            Client.Requested+=r=>Send(new OnlineSessionMessage{kind="setup-request",request=r});
        }
        protected override bool ReceiveHello(OnlineSessionMessage message)
        {
            if(!ValidNonce(message.nonce) || retired.Contains(message.nonce) || message.state==null || message.state.hostTeam!=expectedHost)return false;
            if(!Compatible(message)){Fault="Both games must use the same version and player catalog.";return false;}
            bool newConnection = Nonce != message.nonce;
            if (!Client.CanApply(message.state) || !AcceptSetup(message.state)) return false;
            if (newConnection) Client.SetTransportAvailable(false);
            if (newConnection && message.state.phase == "setup")
            {
                Entitlements?.ResetSetup();
                reservedSetup = null;
                reservedPermissions = null;
                eligibleDraftIds = null;
            }
            Client.Apply(message.state);
            RetireDraftInSetup();
            if (Nonce != message.nonce) { Latency.ResetConnection(); ResetPeerPointer(); }
            if(Nonce!=null && Nonce!=message.nonce)
            {retired.Add(Nonce);order.Enqueue(Nonce);while(order.Count>64)retired.Remove(order.Dequeue());wire=new();}
            Nonce=message.nonce;Fault=null;RestartLiveness();Send(Hello());RefreshOwnership(refreshProvider: true);return true;
        }
        private bool AcceptSetup(OnlineSetupState state)
        {
            if (Entitlements == null || state?.phase != "draft-ready") return true;
            if (!Client.CanApply(state) || reservedSetup == null || state.entitlementStartSequence != reservedSequence
                || state.entitlementAgreement != reservedPermissions.Agreement
                || JsonConvert.SerializeObject(reservedSetup.settings) != JsonConvert.SerializeObject(state.settings))
                return false;
            if (Entitlements.Frozen == null)
            {
                Entitlements.Freeze(reservedPermissions);
                eligibleDraftIds = new HashSet<string>(reservedPermissions.EligibleCards(EntitlementCatalog)
                    .Where(card => state.settings.matchType == "International"
                        ? card.type == "World Cup" && (card.country == state.settings.homeTeamName || card.country == state.settings.awayTeamName)
                        : OnlineDraftAuthority.AllowsSource(state.settings, card)).Select(card => card.id), StringComparer.Ordinal);
            }
            return true;
        }

        private bool RespondToStart(OnlineSessionMessage message)
        {
            if (!Ready || Entitlements == null || Entitlements.Frozen != null || message.sequence <= 0) return false;
            RefreshOwnership(refreshProvider: true);
            var state = Client.Capture();
            bool accepted = state?.phase == "setup" && state.homeReady && state.awayReady
                && message.state?.revision == state.revision && message.entitlementAgreement == Entitlements.Current?.Agreement
                && Client.EntitlementError(state.settings) == null && !Client.Pending && !Client.Dirty;
            if (accepted)
            {
                reservedSequence = message.sequence;
                reservedPermissions = Entitlements.Current;
                reservedSetup = state;
            }
            Send(new OnlineSessionMessage { kind = "entitlement-start-ack", sequence = message.sequence,
                entitlementAgreement = accepted ? message.entitlementAgreement : null });
            return true;
        }

        private bool ValidateDraftEntitlements(OnlineDraftState draft)
        {
            if (Entitlements == null || Entitlements.Frozen?.Enforce == false) return true;
            return eligibleDraftIds != null && draft?.settings != null
                && Entitlements.Frozen.Validate(draft.settings) == null
                && new[] { draft.cards, draft.home, draft.away }.All(cards => cards != null &&
                    cards.All(card => card == null || eligibleDraftIds.Contains(card.id)))
                && (draft.available == null || draft.available.All(eligibleDraftIds.Contains));
        }

        protected override bool Dispatch(OnlineSessionMessage message)
        {
            if (message.kind == "entitlement-start") return RespondToStart(message);
            if (message.kind == "resume-bootstrap")
            {
                if (!Ready || Entitlements != null && (!Entitlements.Agreed || !Entitlements.Current.BaseAuthorized) || !ValidNonce(message.resumeToken) || !OnlineRoomLaunchData.IsResumeBootstrap(message.resumeData)
                    || resumeToken != null && resumeToken != message.resumeToken)
                    return false;
                resumeToken = message.resumeToken;
                ResumeData ??= message.resumeData;
                Send(new OnlineSessionMessage {kind="resume-ack",resumeToken=message.resumeToken});
                return true;
            }
            if (ResumeData != null)
                return message.kind == "setup-state" && message.state?.phase == "setup" && Client.Apply(message.state);
            if(message.kind is "draft-state" or "draft-reply")
            {
                if(Client.Capture()?.phase!="draft-ready" || message.draftState?.hostTeam!=expectedHost || !ValidateDraftEntitlements(message.draftState))return false;
                if(Draft==null)
                {
                    var candidate=new OnlineDraftClient(matchId,Client.Team);if(!candidate.Apply(message.draftState))return false;
                    Draft=candidate;
                    candidate.Requested+=r=>
                    {
                        if(ReferenceEquals(Draft,candidate))Send(new OnlineSessionMessage{kind="draft-request",draftRequest=r});
                    };
                    BindDraftDrag();
                }
                if(message.kind=="draft-state")return Draft.Apply(message.draftState);
                return Enum.TryParse<OnlineCommandStatus>(message.status,out var draftStatus) && Draft.Receive(message.sequence,draftStatus,message.draftState);
            }
            if(message.kind=="setup-state" && AcceptSetup(message.state) && Client.Apply(message.state))
            {RetireDraftInSetup();return true;}
            if(message.kind=="setup-reply" && Enum.TryParse<OnlineCommandStatus>(message.status,out var status)
                && AcceptSetup(message.state) && Client.Receive(message.sequence,status,message.state))
            {RetireDraftInSetup();return true;}
            return false;
        }
        private void RetireDraftInSetup()
        {
            if(Client.Phase!="setup" || Draft==null)return;
            Draft.SetTransportAvailable(false);
            Draft=null;
        }
    }
}
