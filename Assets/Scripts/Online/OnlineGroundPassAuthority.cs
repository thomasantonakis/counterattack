using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CounterAttack.Online
{
    [Serializable]
    public sealed class OnlineGroundPassTokenState
    {
        public string id;
        public int x, z;
        public bool onBoard;
        public RoomTokenSnapshot runtime;
        public MatchManager.PlayerStats playerStats;
        public bool hasRecordedPlayerStats;
        public bool visible;
        public float inactiveX,inactiveY,inactiveZ;
        public int passesAttempted, passesCompleted, interceptionsAttempted, interceptionsMade, possessionWon, possessionLost;
        public int aerialPassesAttempted, aerialPassesTargeted, aerialPassesCompleted;
    }

    /// <summary>Detached values for the first authority slice, not a Room restore/save format.</summary>
    [Serializable]
    public sealed class OnlineGroundPassState
    {
        // Unity's inline serializer materializes null nested objects. Optional
        // protocol state must preserve absence across replica/view copies.
        public static OnlineGroundPassState Copy(OnlineGroundPassState value)=>value==null?null:
            Newtonsoft.Json.JsonConvert.DeserializeObject<OnlineGroundPassState>(Newtonsoft.Json.JsonConvert.SerializeObject(value));
        public string matchId, decisionId, stage, owner, gameState, possessionTeam, lastTouch, pauseRequester, catalogId;
        public string homeDirection,awayDirection,substitutionsReason;
        public bool substitutionsAvailable;
        public bool extraTimeSubstitutionCredit;
        public bool keeperActionBlocked,homeKeeperReplacement,awayKeeperReplacement,homeForcedKeeperSubstitution,awayForcedKeeperSubstitution,homeEmergencyKeeper,awayEmergencyKeeper;
        public string keeperActionReason;
        public long revision, publicationSequence, rollSequence, sharedPauseRevision;
        public long homeAcceptedSequence, awayAcceptedSequence, homePauseSequence, awayPauseSequence;
        public bool isSharedPaused, connectionHeld;
        public bool settingsOpen;
        public bool ballOnBoard, ballMoving, attackHasPossession, passActive, awaitingTarget, awaitingRoll;
        [Newtonsoft.Json.JsonProperty(DefaultValueHandling = Newtonsoft.Json.DefaultValueHandling.Ignore)]
        public bool kickoffGroundPass;
        public bool movementAvailable, firstTimePassAvailable, groundPassAvailable;
        public bool movementActive, playerMoving, goalMotion;
        public OnlineMovementPanelFrame movementPanel;
        public OnlineMovementTokenStatusFrame movementTokenStatus;
        public bool introPending,homeIntroReady,awayIntroReady;
        public bool resumePending,homeResumeReady,awayResumeReady;
        public bool ShouldStreamPresentation() => ballMoving || playerMoving || goalMotion;
        public string selectedPlayer;
        public int ballX, ballZ, selectedX, selectedZ, interceptorX, interceptorZ;
        public bool hasSelectedTarget, hasInterceptor;
        public string[] legalActions;
        public OnlineGroundPassTokenState[] tokens;
        public int endHalfSeconds;
        public DecisionTimingSnapshot timing;
        public float regulationSeconds;
        public int half;
        public bool clockRunning,matchComplete;
        public bool halfExpired,stoppageAwaitingRoll,stoppageDetermined;
        public int stoppageTotal,stoppageRemaining;
        public MatchManager.TeamStats homeStats, awayStats;
        public MatchManager.GoalEvent[] homeScorers, awayScorers;
        public OnlineRoomBannerPublication banners;
        public OnlineRollPanelFrame rollPanel;
        public string[] roomSettings;
        public OnlineSubstitutionReview substitutionReview;
        public int finalThirdLabelSide;
        public bool finalThirdLabelHome;
        public OnlineRollPublication[] rolls;
        public OnlineHeaderObservation header;
        public OnlineGroundPassPresentation roomPose;
        public OnlineShootoutSnapshot shootout;
        public OnlineCoinTossSnapshot coin;
        public OnlineInstructionObservation instruction;
        public OnlineHexPreview[] hexPreviews;
        [Newtonsoft.Json.JsonProperty("movementAvailableHexes", NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
        public OnlineMovementAvailableHex[] MovementAvailableHexes { get; set; }
        public MatchOpeningSetup extraTimeOpening;
    }

    /// <summary>
    /// Isolated authority adapter for ordinary ground passes. The caller authenticates
    /// connections before binding the protocol and calls this on Unity's main thread.
    /// Gameplay commands use authenticated decisions and semantic action IDs.
    /// </summary>
    public sealed partial class OnlineGroundPassAuthority
    {
        public const string StartAction = "ground.start";
        public const string RollAction = "ground.roll";
        private readonly MatchManager match;
        private readonly GroundBallManager ground;
        private readonly OnlineMatchProtocol protocol;
        private readonly Dictionary<string, HexCell> targetActions = new(StringComparer.Ordinal);
        private string fingerprint, decisionId;
        private int? publishedCoinRollSeconds;
        private long decisionSequence, publicationSequence;
        private bool executing, faulted;
        private OnlineSharedPause sharedPause;
        private string boundaryFingerprint;

        [Serializable] private sealed class Boundary
        {
            public string stage, owner, gameState, possession, lastTouch;
            public string homeDirection,awayDirection;
            public bool ballOnBoard, ballMoving, selected, interceptor, paused, connectionHeld;
            public bool movementActive, playerMoving;
            public string selectedPlayer;
            public int ballX, ballZ, selectedX, selectedZ, interceptorX, interceptorZ;
            public long pauseRevision;
            public string[] actions;
            public OnlineGroundPassTokenState[] tokens;
            public OnlineHeaderObservation header;
        }

        public OnlineGroundPassAuthority(MatchManager match, OnlineMatchProtocol protocol)
        {
            this.match = match != null ? match : throw new ArgumentNullException(nameof(match));
            this.protocol = protocol ?? throw new ArgumentNullException(nameof(protocol));
            ground = match.groundBallManager != null ? match.groundBallManager
                : throw new ArgumentException("Ground pass manager is required", nameof(match));
            if (match.hexGrid == null || match.ball == null || match.playerTokenManager == null)
                throw new ArgumentException("A fully wired authority board is required", nameof(match));
        }

        public static string TargetAction(int x, int z) => "ground.target:" + x + ":" + z;
        private static string TokenId(PlayerToken token) => OnlineRollPublication.ActorId(token);

        internal OnlineGroundPassState Capture(OnlineSharedPause pause)
        { sharedPause = pause; return Capture(); }

        public OnlineGroundPassState Capture()
        {
            var state = ReadState();
            var next = JsonUtility.ToJson(state);
            if (state.hexPreviews != null)
                next += string.Concat(state.hexPreviews.Where(preview => preview.RiskyShotPath)
                    .Select(preview => $"|{preview.x}:{preview.z}"));
            if (state.MovementAvailableHexes != null)
                next += string.Concat(state.MovementAvailableHexes.Select(hex => $"|move:{hex.x}:{hex.z}"));
            // The wire serializes the nullable countdown, which JsonUtility omits.
            var coinRollSeconds = state.coin?.rollSeconds;
            var boundary = JsonUtility.ToJson(new Boundary { stage=state.stage, owner=state.owner, gameState=state.gameState,
                possession=state.possessionTeam, lastTouch=state.lastTouch, ballOnBoard=state.ballOnBoard, ballMoving=state.ballMoving,
                homeDirection=state.homeDirection,awayDirection=state.awayDirection,
                ballX=state.ballX, ballZ=state.ballZ, selected=state.hasSelectedTarget, selectedX=state.selectedX, selectedZ=state.selectedZ,
                interceptor=state.hasInterceptor, interceptorX=state.interceptorX, interceptorZ=state.interceptorZ,
                paused=state.isSharedPaused, pauseRevision=state.sharedPauseRevision, connectionHeld=state.connectionHeld,
                movementActive=state.movementActive,playerMoving=state.playerMoving,selectedPlayer=state.selectedPlayer,
                actions=state.legalActions, tokens=state.tokens, header=state.header });
            bool boundaryChanged = boundary != boundaryFingerprint
                || decisionId != null && !protocol.HasPendingDecision && state.legalActions.Length > 0;
            if (next != fingerprint || coinRollSeconds != publishedCoinRollSeconds || boundaryChanged)
            {
                publicationSequence = checked(publicationSequence + 1);
                fingerprint = next;
                publishedCoinRollSeconds = coinRollSeconds;
            }
            // Clock/budget publications must not revoke an otherwise unchanged
            // legal command merely because it spent time in transit.
            if (boundaryChanged)
            {
                protocol.WithdrawDecision();
                decisionId = null;
                if (!faulted && state.legalActions.Length > 0)
                {
                    decisionId = "ground-" + checked(++decisionSequence);
                    protocol.PublishDecision(decisionId, state.owner == "Home" ? OnlineTeam.Home : OnlineTeam.Away, state.legalActions);
                }
                boundaryFingerprint = boundary;
            }
            state.matchId = protocol.MatchId;
            state.decisionId = decisionId;
            state.revision = protocol.Revision;
            // Coroutine outcomes can change with no pending command decision.
            // Order publications independently of command admission revisions.
            state.publicationSequence = publicationSequence;
            return state;
        }

        public OnlineCommandReply Submit(string authenticatedConnection, OnlineMatchCommand command)
        {
            if (executing || faulted) return new OnlineCommandReply(OnlineCommandStatus.NotReady, protocol.Revision);
            var state = Capture(); // Revalidate live target legality and pending roll before admission.
            if (command != null && command.TestRoll != 0
                && (!match.IsOnlineAuthorityControlled
                    || command.ActionId != OnlineBoardActionPicker.Key(state, KeyCode.R)))
                return new OnlineCommandReply(OnlineCommandStatus.IllegalAction, protocol.Revision);
            var reply = protocol.Admit(authenticatedConnection, command);
            if (reply.Status != OnlineCommandStatus.Accepted) return reply;
            executing = true;
            try
            {
                if (command.TestRoll != 0)
                {
                    match.OnlineCommandRollOverride = new RollInputOverride
                    {
                        hasOverride = true,
                        roll = command.TestRoll == 8 ? 6 : command.TestRoll,
                        isJackpot = command.TestRoll == 8
                    };
                }
                if (command.ActionId == StartAction) match.TriggerStandardPass();
                else if (command.ActionId == RollAction) ground.PerformGroundInterceptionDiceRoll();
                else if (additionalActions.TryGetValue(command.ActionId,out var execute)) execute();
                else ground.HandleGroundBallPath(targetActions[command.ActionId]);
            }
            catch
            {
                // Accepted commands must never be retried after partial mutation.
                faulted = true;
                throw;
            }
            finally
            {
                match.OnlineCommandRollOverride = null;
                executing = false;
                fingerprint = null;
                Capture();
            }
            return reply;
        }

        private OnlineGroundPassState ReadState()
        {
            match.ball.RefreshGoalTargetPresentation();
            match.coinTossPanel?.TickOnline(sharedPause?.ConnectionHeld==true);
            targetActions.Clear();
            additionalActions.Clear();
            var ballHex = match.ball.GetCurrentHex();
            var selected = match.highPassManager?.isActivated == true ? match.highPassManager.currentTargetHex
                : match.longBallManager?.isActivated == true ? match.longBallManager.currentTargetHex : ground.currentTargetHex;
            var interceptor = ground.PendingOnlineInterceptionHex;
            var attacking = match.teamInAttack == MatchManager.TeamInAttack.Home ? "Home" : "Away";
            var state = new OnlineGroundPassState
            {
                catalogId = protocol.Compatibility.Catalog,
                homeDirection=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog?match.homeTeamDirection.ToString():null,
                awayDirection=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog?match.awayTeamDirection.ToString():null,
                substitutionsAvailable=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog && match.AreSubstitutionsAvailable,
                extraTimeSubstitutionCredit=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog && match.OnlineExtraTimeSubstitutionCredit,
                keeperActionBlocked=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog && match.HasGoalkeeperActionBlockingResume(),
                keeperActionReason=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog?match.GetGoalkeeperActionBlockReason():null,
                homeKeeperReplacement=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog && match.IsGoalkeeperReplacementRequired(true),
                awayKeeperReplacement=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog && match.IsGoalkeeperReplacementRequired(false),
                homeForcedKeeperSubstitution=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog && match.IsForcedGoalkeeperSubstitutionRequired(true),
                awayForcedKeeperSubstitution=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog && match.IsForcedGoalkeeperSubstitutionRequired(false),
                homeEmergencyKeeper=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog && match.IsEmergencyGoalkeeperNominationRequiredForTeam(true),
                awayEmergencyKeeper=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog && match.IsEmergencyGoalkeeperNominationRequiredForTeam(false),
                substitutionsReason=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog?match.SubstitutionsAvailabilityReason:null,
                extraTimeOpening=match.gameData.extraTimeOpeningSetup==null?null:new MatchOpeningSetup{coinTossWinnerIsHome=match.gameData.extraTimeOpeningSetup.coinTossWinnerIsHome,homeHasFirstHalfKickoff=match.gameData.extraTimeOpeningSetup.homeHasFirstHalfKickoff,homeAttacksLeftToRight=match.gameData.extraTimeOpeningSetup.homeAttacksLeftToRight},
                coin=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog?match.coinTossPanel?.CaptureOnline():null,
                shootout=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog?match.OnlineShootoutManager?.CaptureOnlineShootout():null,
                rolls = match.CaptureOnlineRolls(),
                header = CaptureHeaderObservation(),
                homeAcceptedSequence = protocol.LastAcceptedSequence(OnlineTeam.Home),
                awayAcceptedSequence = protocol.LastAcceptedSequence(OnlineTeam.Away),
                homePauseSequence = sharedPause?.LastAcceptedSequence(OnlineTeam.Home) ?? 0,
                awayPauseSequence = sharedPause?.LastAcceptedSequence(OnlineTeam.Away) ?? 0,
                timing = match.CaptureOnlineDecisionTiming(), regulationSeconds = match.OnlineRegulationSeconds,
                half = match.currentHalf, clockRunning = match.isClockRunning,matchComplete=match.OnlineMatchComplete,
                halfExpired=match.isHalfExpired,stoppageAwaitingRoll=match.IsWaitingForExtraActionsRoll,
                stoppageDetermined=match.extraActionsDetermined,stoppageTotal=match.extraActionsTotal,stoppageRemaining=match.extraActionsRemaining,
                homeStats = JsonUtility.FromJson<MatchManager.TeamStats>(JsonUtility.ToJson(match.gameData.stats.homeTeamStats)),
                awayStats = JsonUtility.FromJson<MatchManager.TeamStats>(JsonUtility.ToJson(match.gameData.stats.awayTeamStats)),
                stage = "continuation", owner = attacking, gameState = match.currentState.ToString(),
                possessionTeam = attacking, lastTouch = TokenId(match.LastTokenToTouchTheBallOnPurpose),
                rollSequence = match.TimingRollSequence,
                sharedPauseRevision = sharedPause?.Revision ?? 0,
                isSharedPaused = sharedPause?.IsPaused == true,
                settingsOpen = sharedPause?.SettingsOpen == true,
                pauseRequester = sharedPause?.Requester?.ToString(),
                connectionHeld = sharedPause?.ConnectionHeld == true,
                ballOnBoard = ballHex != null, ballX = ballHex == null ? 0 : ballHex.coordinates.x,
                ballZ = ballHex == null ? 0 : ballHex.coordinates.z,
                ballMoving = match.ball.isMoving || match.ball.IsCellMoveInProgress || match.longBallManager?.OnlineFlightInProgress == true || match.highPassManager?.OnlineFlightInProgress==true || match.shotManager?.OnlineBallPresentationMoving==true,
                attackHasPossession = match.attackHasPossession,
                passActive = ground.isActivated || match.longBallManager?.isActivated == true || match.highPassManager?.isActivated==true
                    || HeaderRules?.isActivated==true || match.looseBallManager?.isActivated==true || match.shotManager?.isActivated==true
                    || match.firstTimePassManager?.isActivated==true, awaitingTarget = ground.isAwaitingTargetSelection,
                awaitingRoll = ground.isWaitingForDiceRoll,
                hasSelectedTarget = selected != null, selectedX = selected == null ? 0 : selected.coordinates.x,
                selectedZ = selected == null ? 0 : selected.coordinates.z,
                hasInterceptor = interceptor != null, interceptorX = interceptor == null ? 0 : interceptor.coordinates.x,
                interceptorZ = interceptor == null ? 0 : interceptor.coordinates.z,
                movementAvailable = match.movementPhaseManager?.isAvailable == true,
                movementActive = match.movementPhaseManager?.isActivated == true,
                playerMoving = match.OnlineBetweenHalves && match.coinTossPanel?.IsOpen!=true || match.OnlineShootoutManager?.OnlinePresentationMoving==true
                    || match.movementPhaseManager?.isPlayerMoving == true
                    || match.movementPhaseManager?.IsResolvingReposition == true
                    || match.goalFlowManager?.isActivated == true || match.kickoffManager?.IsWaitingForMovementToComplete() == true
                    || KeeperRules?.IsResolvingMove == true || match.freeKickManager?.IsResolvingSetup == true || match.penaltyKickManager?.OnlinePenaltyMoving == true || ThrowInRules?.OnlineThrowInMoving == true,
                selectedPlayer = TokenId(match.movementPhaseManager?.selectedToken),
                firstTimePassAvailable = match.firstTimePassManager?.isAvailable == true,
                groundPassAvailable = ground.isAvailable,
                tokens = RosterForPublication().Where(t => t != null).Distinct().Select(ReadToken)
                    .OrderBy(t => t.id, StringComparer.Ordinal).ToArray()
            };
            if(protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog && (state.ballMoving || state.playerMoving))
            {
                var position=match.ball.transform.position;
                state.roomPose=new OnlineGroundPassPresentation{matchId=protocol.MatchId,ballX=position.x,ballY=position.y,ballZ=position.z,
                    players=RosterForPublication().Where(t=>t!=null).Distinct().Select(t=>new OnlinePlayerPresentation{id=TokenId(t),
                        x=t.transform.position.x,y=t.transform.position.y,z=t.transform.position.z}).OrderBy(t=>t.id,StringComparer.Ordinal).ToArray()};
            }
            var actions = new List<string>();
            if (faulted) state.stage = "faulted";
            // Pause/intro need their own shared authority adapter. Never bypass them
            // by accepting a command in this initial, unwired proof slice.
            else if(state.coin!=null)ReadCoinDecision(state,actions);
            else if(match.OnlineBetweenHalves){state.stage="match.transition";state.owner="None";state.awaitingRoll=state.awaitingTarget=false;}
            else if(state.matchComplete && state.gameState==MatchManager.GameState.MatchEnded.ToString()){state.stage="match.complete";state.owner="None";state.awaitingRoll=state.awaitingTarget=false;}
            else if (match.EndHalfPending)
            {
                state.stage = "stoppage.answer";
                state.owner = match.EndHalfHomeAttacks ? "Away" : "Home";
                state.awaitingRoll = state.awaitingTarget = false;
                state.endHalfSeconds = Mathf.CeilToInt(match.EndHalfSeconds);
                state.timing = null;
                AddAdditional(actions, "stoppage.accept", () => match.AnswerEndHalf(true));
                AddAdditional(actions, "stoppage.refuse", () => match.AnswerEndHalf(false));
            }
            else if (match.IsGameplayInputBlocked) state.stage = "blocked";
            else if(match.IsWaitingForExtraActionsRoll)
            {
                state.stage="stoppage.roll";state.owner=attacking;state.awaitingTarget=false;state.awaitingRoll=true;
                if(match.OnlineCanRollStoppage)AddAdditional(actions,"stoppage.roll",()=>{if(!match.TryRollOnlineStoppage())throw new InvalidOperationException("Accepted stoppage roll became unavailable");});
            }
            else if(state.shootout!=null)
            {
                state.awaitingRoll=state.awaitingTarget=false;
                if(state.shootout.selecting){state.stage="shootout.order";state.owner="Both";}
                else if(state.shootout.complete){state.stage="shootout.complete";state.owner="None";}
                else if(match.looseBallManager?.isActivated==true)ReadLooseBallDecision(state,actions);
                else if(match.currentState==MatchManager.GameState.PenaltyShootoutKickExecution && match.shotManager?.isActivated==true)ReadShotDecision(state,actions);
                else{state.stage="shootout.resolving";state.owner="None";}
            }
            else if (match.goalFlowManager?.isActivated == true)
            { state.stage="goal.resolving";state.owner="None";state.awaitingRoll=false;state.awaitingTarget=false; }
            else if (match.kickoffManager?.OnlineActive == true) ReadKickoffDecision(state,actions);
            else if (KeeperRules?.isActivated == true || KeeperRules?.IsWaitingForPickupChoice == true || KeeperRules?.IsResolvingMove == true)
                ReadGoalkeeperDecision(state,actions);
            else if (match.longBallManager != null && match.longBallManager.isActivated)
                ReadLongPassDecision(state, actions, attacking);
            else if(match.highPassManager?.isActivated==true) ReadHighPassDecision(state,actions);
            else if (state.ballMoving) state.stage = "resolving";
            else if(match.looseBallManager?.isActivated==true)ReadLooseBallDecision(state,actions);
            else if(match.shotManager?.OnlineLooseSnapshotChoice==true)ReadCollectedSnapshotDecision(state,actions);
            else if(match.shotManager?.isWaitingForSaveandHoldScenario==true)ReadKeeperDistribution(state,actions);
            else if (match.finalThirdManager?.isActivated == true) ReadFinalThirdDecision(state,actions);
            else if(match.penaltyKickManager?.isActivated==true)ReadPenaltyDecision(state,actions);
            else if(match.shotManager?.isActivated==true)ReadShotDecision(state,actions);
            else if(match.freeKickManager?.isWaitingForExecution==true && match.shotManager?.isWaitingForShotCommitConfirmation==true)ReadSetPieceDecision(state,actions);
            else if(match.shotManager?.isWaitingForShotCommitConfirmation==true)ReadShotDecision(state,actions);
            else if(HeaderRules?.isActivated==true) ReadHeaderDecision(state,actions,HeaderRules);
            else if(match.firstTimePassManager?.isActivated==true)ReadFirstTimePassDecision(state,actions);
            else if(match.freeKickManager?.OnlineSetPieceStage!=null)ReadSetPieceDecision(state,actions);
            else if(ThrowInRules?.OnlineThrowInStage!=null)ReadThrowInDecision(state,actions);
            else if (state.movementActive) ReadMovementDecision(state,actions);
            else if (ground.isActivated && ground.isWaitingForDiceRoll && interceptor != null)
            {
                state.stage = "interception";
                state.owner = attacking == "Home" ? "Away" : "Home";
                actions.Add(RollAction);
            }
            else if (ground.isActivated && ground.isAwaitingTargetSelection)
            {
                state.stage = "target";
                state.kickoffGroundPass = ground.isKickoffPass;
                foreach (var hex in ground.GetLegalGroundPassTargetsForDecisionPreview())
                {
                    var id = TargetAction(hex.coordinates.x, hex.coordinates.z);
                    targetActions.Add(id, hex);
                    actions.Add(id);
                }
            }
            else if (ground.isActivated) state.stage = "resolving";
            else if (ground.isAvailable || match.movementPhaseManager?.isAvailable==true || match.longBallManager?.isAvailable==true
                || match.shotManager?.OnlineCanSelectShot==true || match.firstTimePassManager?.isAvailable==true
                || match.highPassManager?.isAvailable==true && match.currentState!=MatchManager.GameState.GoalKick)
            {
                state.stage = "action";
                if(ground.isAvailable && match.currentState==MatchManager.GameState.QuickThrow)
                    AddAdditional(actions,KeeperQuickStartAction,()=>match.TriggerQuickThrowPass());
                else if(ground.isAvailable)actions.Add(StartAction);
            }
            if ((state.stage == "action" || state.stage == "target" || state.stage == "long.target" || state.stage=="high.target") && match.longBallManager?.isAvailable == true)
                AddAdditional(actions, LongStartAction, () => match.TriggerLongPass());
            if ((state.stage == "long.target" || state.stage=="high.target") && ground.isAvailable) actions.Add(StartAction);
            if ((state.stage is "action" or "target") && match.OnlineCanStartGoalkeeperKick)
                AddAdditional(actions, FinalThirdKickAction, () => match.TriggerGoalkeeperKick());
            bool preview = state.stage == "action" || state.stage == "target" || state.stage == "long.target" || state.stage=="high.target";
            if(preview && match.shotManager?.OnlineCanSelectShot==true)AddShotCommand(actions,ShotStartAction,OnlineShotIntent.Select);
            bool canHigh=match.highPassManager?.isAvailable==true && match.currentState!=MatchManager.GameState.GoalKick;
            if(preview && canHigh)AddAdditional(actions,HighStartAction,()=>match.TriggerHighPass());
            if(preview && match.firstTimePassManager?.isAvailable==true)AddAdditional(actions,"ftp.start",()=>match.TriggerFTP());
            // FTP target selection remains reversible until its commitment disables movement.
            bool movementPreview = preview || state.stage == "ftp.target";
            if(movementPreview && match.movementPhaseManager?.isAvailable == true && !state.movementActive)
                AddAdditional(actions,MovementStartAction,()=>match.TriggerMovement());
            if(state.movementActive && !match.movementPhaseManager.isCommitted && match.movementPhaseManager.OnlineBasicMovementAvailable)
            {
                if(ground.isAvailable) actions.Add(StartAction);
                if(match.longBallManager?.isAvailable == true) AddAdditional(actions,LongStartAction,()=>match.TriggerLongPass());
                if(canHigh)AddAdditional(actions,HighStartAction,()=>match.TriggerHighPass());
            }
            // Action-switch offers are appended after the primary phase decision.
            // Every lane must still obey a Room pause, intro or transport hold.
            if (actions.Count > 0 && match.CanOfferEndHalf() && state.owner == (match.EndHalfHomeAttacks ? "Home" : "Away"))
                AddAdditional(actions, "stoppage.offer", () => match.OfferEndHalf());
            if ((match.IsGameplayInputBlocked && !match.EndHalfPending) || state.isSharedPaused || state.connectionHeld)
                actions.Clear();
            if (state.catalogId == OnlineFullRoomBootstrap.Catalog)
            {
                bool finalThirdActive = state.stage.StartsWith("final-third.", StringComparison.Ordinal);
                if ((state.movementActive || finalThirdActive) && !state.isSharedPaused && !state.connectionHeld && !match.IsGameplayInputBlocked)
                {
                    var eligibleHexes = finalThirdActive ? match.finalThirdManager.GetMovementAvailabilityHexes()
                        : match.movementPhaseManager.GetMovementAvailabilityHexes();
                    var available = eligibleHexes.Distinct()
                        .OrderBy(hex => hex.coordinates.x).ThenBy(hex => hex.coordinates.z)
                        .Select(hex => new OnlineMovementAvailableHex { x = hex.coordinates.x, z = hex.coordinates.z }).ToArray();
                    if (available.Length > 0) state.MovementAvailableHexes = available;
                }
                state.instruction = OnlineInstructionObservation.Capture(match.OnlineInstructionMonitor, state.owner);
                var roomSession=OnlineRoomSession.Current;
                state.introPending=roomSession?.IntroPending==true;
                state.homeIntroReady=roomSession?.HomeIntroReady==true;
                state.awayIntroReady=roomSession?.AwayIntroReady==true;
                state.resumePending=roomSession?.ResumePending==true;
                state.homeResumeReady=roomSession?.HomeResumeReady==true;
                state.awayResumeReady=roomSession?.AwayResumeReady==true;
                state.movementPanel=MovementPhaseMovedTokensPanel.CaptureOnline(match.movementPhaseManager);
                state.movementTokenStatus=MovementPhaseTokenStatusPanel.CaptureOnline(match.movementPhaseManager,HeaderRules);
                if(state.movementActive && match.movementPhaseManager is { } movement)
                {
                    string section=movement.isMovementPhaseDef?"Defensive movement":movement.isMovementPhase2f2?"Two-for-two movement":"Attacking movement";
                    int remaining=movement.isMovementPhaseDef?movement.DefendingMoveLimit-movement.defendersMoved
                        :movement.isMovementPhase2f2?movement.TwoForTwoMoveLimit-movement.attackersMovedIn2f2
                        :movement.AttackingMoveLimit-movement.attackersMoved;
                    state.instruction??=new OnlineInstructionObservation{owner=state.owner is "Home" or "Away"?state.owner:"Neutral"};
                    string summary=$"{section} · {Math.Max(0,remaining)} moves remaining";
                    string detail=state.instruction.text;
                    state.instruction.text=string.IsNullOrEmpty(detail)?summary
                        :summary+"\n"+detail.Substring(0,Math.Min(detail.Length,OnlineInstructionObservation.TextLimit-summary.Length-1));
                }
                state.homeScorers = OnlineScorerPublication.Capture(match.homeScorers);
                state.awayScorers = OnlineScorerPublication.Capture(match.awayScorers);
                var banner = match.OnlineEventBanner;
                banner?.SetTimingStatus(match.DecisionTiming);
                state.banners = banner?.CaptureOnlinePublication();
                state.roomSettings = OnlineRoomSettings.Capture(match.gameData.gameSettings);
                state.substitutionReview = sharedPause?.CaptureSubstitutionReview();
                state.goalMotion = match.goalFlowManager?.isActivated == true;
                state.rollPanel = match.OnlineRollPanels?.Capture(state.rollSequence);
                if (state.rollPanel?.resultId > 0)
                {
                    actions.Clear();
                    state.awaitingRoll = state.awaitingTarget = false;
                }
                if (match.finalThirdManager != null && match.finalThirdManager.TryGetPitchActionLabelState(out int side, out bool home))
                {
                    state.finalThirdLabelSide = side;
                    state.finalThirdLabelHome = home;
                }
            }
            if (state.catalogId == OnlineFullRoomBootstrap.Catalog)
            {
                Func<HexCell, bool> shotPathRisk = state.stage == "shot.target" && match.difficulty_level == 1
                    ? match.shotManager.OnlineShotTargetHasPreviewRisk : null;
                var target = match.ball.CommittedGoalTarget ?? (state.hasSelectedTarget
                    ? match.hexGrid.GetHexCellAt(new Vector3Int(state.selectedX, 0, state.selectedZ)) : null);
                state.hexPreviews = OnlineHexPreview.Capture(match.hexGrid, target,
                    HeaderRules?.PublishedHeaderAtGoalTargets, shotPathRisk);
            }
            if (match.EndHalfPending)
                state.instruction = new OnlineInstructionObservation { text = match.EndHalfQuestion, owner = state.owner };
            state.legalActions = actions.OrderBy(a => a, StringComparer.Ordinal).ToArray();
            return state;
        }

        private IEnumerable<PlayerToken> RosterForPublication()
        {
            if(protocol.Compatibility.Catalog!=OnlineFullRoomBootstrap.Catalog)return match.playerTokenManager.allTokens;
            return match.playerTokenManager.AuthoredOnlineRoster!=null?match.playerTokenManager.AuthoredOnlineRoster
                :match.playerTokenManager.allTokens.Concat(match.playerTokenManager.benchTokens);
        }
        private OnlineGroundPassTokenState ReadToken(PlayerToken token)
        {
            var hex = token.GetCurrentHex();
            // Reading a publication must not lazily create or rewrite live stats.
            var stats = match.gameData.stats.playerStats.FirstOrDefault(
                entry => entry.playerKey == MatchManager.GetStableTokenKey(token))?.stats;
            return new OnlineGroundPassTokenState
            {
                id = TokenId(token), onBoard = hex != null, x = hex == null ? 0 : hex.coordinates.x,
                z = hex == null ? 0 : hex.coordinates.z,
                runtime=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog?match.CaptureOnlineRosterToken(token):null,
                hasRecordedPlayerStats = stats != null,
                playerStats=protocol.Compatibility.Catalog==OnlineFullRoomBootstrap.Catalog?JsonUtility.FromJson<MatchManager.PlayerStats>(JsonUtility.ToJson(stats??new MatchManager.PlayerStats())):null,
                visible=token.gameObject.activeSelf,
                inactiveX=hex==null?token.transform.position.x:0,inactiveY=hex==null?token.transform.position.y:0,inactiveZ=hex==null?token.transform.position.z:0,
                passesAttempted = stats?.passesAttempted ?? 0, passesCompleted = stats?.passesCompleted ?? 0,
                interceptionsAttempted = stats?.interceptionsAttempted ?? 0, interceptionsMade = stats?.interceptionsMade ?? 0,
                possessionWon = stats?.possessionWon ?? 0, possessionLost = stats?.possessionLost ?? 0
                , aerialPassesAttempted = stats?.aerialPassesAttempted ?? 0, aerialPassesTargeted = stats?.aerialPassesTargeted ?? 0,
                aerialPassesCompleted = stats?.aerialPassesCompleted ?? 0
            };
        }
    }
}
