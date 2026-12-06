using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CounterAttack.Online
{
    [DefaultExecutionOrder(-500)]
    public sealed partial class OnlineDraftView:MonoBehaviour
    {
        public DraftManager source;
        public DraftUIManager sourceUi;
        public GameObject[] onlineRoots,offlineRoots;
        public PlayerSlotDropHandler[] homeSlots,awaySlots;
        public PlayerCard[] cards;
        public Button actionButton,leaveButton;
        public Button backToMatchSetupButton;
        public TMP_InputField sessionLobbyCode;
        public Button rollPanelButton;
        private float rollPanelHeight;
        private double rollPromptDeadline;
        private bool openingControlsBound;
        public Button previousPageButton,nextPageButton;
        public Button kickoffChoiceButton,leftChoiceButton,rightChoiceButton;
        private OnlineDraftClient client;
        private OnlineFrontendSession session;
        private bool online;
        private bool watching;
        private JObject displayedPublication;
        private string selected;
        private int selectedSlot;
        private int page;
        private string poolSelection;
        private Dictionary<string,OnlineDraftCard> localCatalog;
        public OnlineDraftClient Client=>client;
        private void Awake()
        {
            watching = OnlineFrontendSession.Current?.IsSpectator == true;
            online=watching || ApplicationManager.Instance?.SelectedRoomGameMode==ApplicationManager.OnlineGameMode;
            OwnScene();
        }
        private void OwnScene()
        {
            foreach(var root in onlineRoots)if(root!=null)root.SetActive(online);
            if(backToMatchSetupButton!=null)backToMatchSetupButton.gameObject.SetActive(online && !watching);
            if(!online)
            {
                foreach(var button in new[]{rollPanelButton,kickoffChoiceButton,leftChoiceButton,rightChoiceButton})
                    if(button!=null)button.gameObject.SetActive(false);
                return;
            }
            source.enabled=false;sourceUi.enabled=false;
            if(source.draftOrderPanel!=null){source.draftOrderPanel.externalInput=true;source.draftOrderPanel.enabled=false;}
            if (sourceUi.coinTossPanel != null && !watching && !openingControlsBound)
            {
                var coin = sourceUi.coinTossPanel;
                coin.kickoffButton.onClick.AddListener(() => Choose(CoinTossChoice.Kickoff));
                coin.leftToRightButton.onClick.AddListener(() => Choose(CoinTossChoice.LeftToRight));
                coin.rightToLeftButton.onClick.AddListener(() => Choose(CoinTossChoice.RightToLeft));
                openingControlsBound = true;
            }
            foreach (var root in offlineRoots)
                if (root != null && root != source.homeAveragePanel && root != source.awayAveragePanel)
                    root.SetActive(false);
        }
        private void Start()
        {
            if(!online)return;
            session = OnlineFrontendSession.Current;
            if (watching)
            {
                StartSpectating();
                return;
            }
            actionButton.onClick.AddListener(Act);leaveButton.onClick.AddListener(Leave);
            if(backToMatchSetupButton!=null)backToMatchSetupButton.onClick.AddListener(BackToMatchSetup);
            if(rollPanelButton!=null)rollPanelButton.onClick.AddListener(Act);
            if(previousPageButton!=null)previousPageButton.onClick.AddListener(()=>ChangePage(-1));
            if(nextPageButton!=null)nextPageButton.onClick.AddListener(()=>ChangePage(1));
            if(session!=null){session.DraftAvailable+=Configure;if(session.Draft!=null)Configure(session.Draft);}
            Render();
        }
        public void Configure(OnlineDraftClient owner)
        {
            if(client!=owner){InvalidateLocalDrag();ResetPool();selectedSlot=0;StopRollWiggle();lastAudibleRollState=null;}
            if(client!=null){client.Changed-=Render;client.DragReceived-=RenderRemoteDrag;}
            ClearRemoteDrag();
            online=true;OwnScene();client=owner??throw new ArgumentNullException(nameof(owner));client.Changed+=Render;client.DragReceived+=RenderRemoteDrag;Render();
        }
        public void SelectCard(int index,bool quickPick=false)
        {
            var s=rendered;if(activeDrag!=null || !CanPick(s) || s.freeSelection)return;
            var displayed=s.cards;if(index<0 || index>=displayed.Length || displayed[index]==null)return;
            var offer=displayed[index];
            selected=offer.id;selectedSlot=0;
            if(quickPick)
            {
                var roster=client.Team==OnlineTeam.Home?s.home:s.away;
                for(int slot=0;slot<roster.Length;slot++)
                {
                    if(roster[slot]!=null || GoalkeeperSlot(slot+1)!=offer.goalkeeper)continue;
                    if(client.Request(OnlineDraftIntent.Pick,offer.id,slot+1))return;
                    break;
                }
            }
            Render();
        }
        public void ChangePage(int delta)
        {
            if(!CanBrowsePool())return;
            int previousPage = page;
            page=Mathf.Clamp(page+delta,0,PoolPageCount-1);
            selected=null;
            if(poolScroll!=null)poolScroll.verticalNormalizedPosition=1;
            RefreshPoolPage();
            if (page != previousPage)
                MenuAudioPlayer.Play(page > previousPage ? GameplayAudioPool.MenuAdvance : GameplayAudioPool.MenuBack);
        }

        private void RefreshPoolPage()
        {
            if (!watching) { Render(); return; }
            RenderPool(rendered);
            RenderPageButtons();
            UpdateSpectatorBatchLabel(rendered);
        }

        public void SelectSlot(OnlineTeam team,int slot)
        {
            if(activeDrag!=null || client==null || team!=client.Team || !client.Connected || client.Pending)return;
            var s=rendered;if(s==null || s.phase is not ("pick" or "review"))return;
            if(slot<1 || slot>OwnRoster(s).Length)return;
            if(selected!=null)
            {
                if(!CanPick(s) || s.freeSelection && !CanPlacePoolCard(s,team,slot,selected))return;
                string id=selected;
                selected=null;
                if(client.Request(OnlineDraftIntent.Pick,id,slot))return;
            }
            else if(selectedSlot==0)selectedSlot=slot;
            else{int previous=selectedSlot;selectedSlot=0;client.Request(OnlineDraftIntent.Swap,null,previous,slot);}
            Render();
        }
        public void Act()
        {
            var s=client?.Capture();if(s==null)return;
            if (s.phase is "roll" or "opening-roll" && s.turn == client.Team)
            {
                if (client.Request(OnlineDraftIntent.Roll)) MenuAudioPlayer.Play(GameplayAudioPool.MenuSelect);
            }
            else if(s.phase=="review")
            {
                bool ready=client.Team==OnlineTeam.Home?s.homeReady:s.awayReady;
                if (!ready && client.Request(OnlineDraftIntent.Ready)) MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
                else if (ready && client.IsHost && s.homeReady && s.awayReady && client.Request(OnlineDraftIntent.Start))
                    MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
            }
        }
        public void Choose(CoinTossChoice choice)
        {
            var state = client?.Capture();
            if (state?.phase == "opening-choice" && state.turn == client.Team
                && client.Request(OnlineDraftIntent.Choose, choice: choice))
                MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        }
        public void Leave()
        {
            if (watching) { session.LeaveSpectating(); return; }
            MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
            OnlineFrontendSession.Current?.Close();
            SceneManager.LoadScene("MainMenu");
        }
        private void BackToMatchSetup()
        {
            if(session?.ReturnToMatchSetup()==true)MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
        }
        private void LateUpdate()
        {
            if(!online)return;
            OnlineLobbyCodeTitle.Show(sessionLobbyCode, session?.LobbyCode);
            TickRollWiggle();
            if (watching)
            {
                RenderSpectating();
                return;
            }
            if(backToMatchSetupButton!=null)backToMatchSetupButton.interactable=session?.CanReturnToMatchSetup==true;
            if(Input.GetKeyDown(KeyCode.R) && client?.Capture()?.phase is "roll" or "opening-roll")Act();
            var dice = rendered?.phase switch
            {
                "roll" => source.draftOrderPanel,
                "opening-roll" => sourceUi.coinTossPanel?.dicePanel,
                _ => null
            };
            if (dice == null) return;
            int remaining = Mathf.Max(0, Mathf.CeilToInt((float)(rollPromptDeadline - Time.realtimeSinceStartupAsDouble)));
            string team = rendered.turn == OnlineTeam.Home ? rendered.settings.homeTeamName : rendered.settings.awayTeamName;
            dice.footer.text = !client.Connected ? "Reconnecting"
                : $"{team} manager · {(rendered.turn == client.Team ? "Press [R] to roll" : "Waiting for roll")} · Auto-roll in {remaining}s";
        }
        private void Render()
        {
            if(!online)return;
            var s=client?.Capture();
            if(s!=null && (rendered==null || s.phase!=rendered.phase || s.turn!=rendered.turn
                || s.rollRound!=rendered.rollRound || s.connectionRevision!=rendered.connectionRevision))
                rollPromptDeadline=Time.realtimeSinceStartupAsDouble+DecisionTimingConfig.AutomaticRollSeconds;
            PresentRollAudio(s,client?.Connected==true);
            rendered=s;
            if(s==null || !client.Connected || s.revision!=remoteDrag.revision)ClearRemoteDrag();
            if(activeDrag!=null && !DragIsCurrent(activeDrag))InvalidateLocalDrag();
            actionButton.interactable=false;
            if(s==null){sourceUi.draftTurnText.text="Connecting to Draft...";sourceUi.draftMetaText.text="Waiting for the shared draft state.";return;}
            if(poolSelection!=s.selection){poolSelection=s.selection;ResetPool();selectedSlot=0;}
            if(!CanPick(s) || s.freeSelection && !s.available.Contains(selected))selected=null;
            RenderRosters(s);
            RenderPool(s);
            RenderOffers(s);
            RenderPageButtons();
            foreach(var button in new[]{kickoffChoiceButton,leftChoiceButton,rightChoiceButton})
            {
                if(button!=null)button.gameObject.SetActive(false);
            }
            RenderRolls(s, client.Connected && !client.Pending && s.turn == client.Team);
            string team=s.turn==OnlineTeam.Home?s.settings.homeTeamName:s.settings.awayTeamName;
            sourceUi.draftTurnText.text=s.phase is "roll" or "opening-roll"?team+" rolls":s.phase=="opening-choice"?team+" chooses"
                :s.phase is "roll-result" or "opening-result"?"Roll results":s.phase=="pick"?s.repeatable?"Choose your "+s.selection:team+" picks"
                :s.phase=="review" && s.selection=="goalkeepers"?"Review keepers":"Draft complete";
            sourceUi.draftBatchText.text=IsPoolOpen(s) && poolTable!=null
                ? $"{s.selection} · {poolCount} available · Page {page+1} / {PoolPageCount}"
                : s.freeSelection ? s.selection : "Batch "+s.batch+" / "+s.totalBatches+" · Home roll "+s.homeRoll+" · Away roll "+s.awayRoll;
            bool localReady=client.Team==OnlineTeam.Home?s.homeReady:s.awayReady;
            string label=s.phase is "roll" or "opening-roll"?"Roll":client.IsHost && s.homeReady && s.awayReady?"Start match":localReady?"Waiting for player":s.selection=="goalkeepers"?"Confirm keepers":"Confirm roster";
            actionButton.GetComponentInChildren<TMP_Text>(true).text=label;
            actionButton.interactable=client.Connected && !client.Pending && ((s.phase is "roll" or "opening-roll") && s.turn==client.Team || s.phase=="review" && (!localReady || client.IsHost && s.homeReady && s.awayReady));
            if(rollPanelButton!=null)
            {
                rollPanelButton.gameObject.SetActive(s.phase == "roll" && actionButton.interactable);
                actionButton.gameObject.SetActive(s.phase=="review");
            }
            sourceUi.draftMetaText.text=!client.Connected?"Connection interrupted. Draft is held.":s.phase=="room-ready"?"Opening choices agreed. Preparing match...":client.Pending?"Sending selection...":s.phase=="opening-choice"?s.turn==client.Team?"Choose kickoff or your attacking direction.":"Waiting for the other manager's opening choice."
                :activeDrag!=null?s.repeatable && !activeDrag.card && IsPoolOpen(s) && activeDrag.goalkeeper==(s.selection=="goalkeepers")?"Drop onto the pool or another eligible slot.":"Drop onto one of your own roster slots.":selected!=null?"Select a destination slot in your roster.":selectedSlot>0?"Select another own slot to swap with number "+selectedSlot+"."
                :s.phase=="pick" && s.freeSelection?CanPick(s)?"Drag to an empty roster slot or double-click to fill the next slot.":s.repeatable?"Waiting for the other manager to finish.":$"Waiting for {team} to pick."
                :s.phase=="pick"?"Select a card, then your preferred slot. Select two own slots to swap.":s.phase=="review"?"Review your roster and confirm. Changes clear both confirmations.":"Each manager rolls for their own team.";
        }
        private void RenderOffers(OnlineDraftState s)
        {
            var displayedCards = s.cards ?? Array.Empty<OnlineDraftCard>();
            for(int i=0;i<cards.Length;i++)
            {
                var offer=i<displayedCards.Length?displayedCards[i]:null;
                var card=cards[i];
                var visibility=card.GetComponent<CanvasGroup>();
                card.gameObject.SetActive(!s.freeSelection && s.phase=="pick" && (offer!=null || visibility!=null));
                if(visibility!=null && (activeDrag==null || !activeDrag.card || activeDrag.fromPool || activeDrag.index!=i))
                {
                    visibility.alpha=offer==null?0:1;
                    visibility.blocksRaycasts=!watching && offer!=null;
                }
                if(offer==null)continue;
                card.UpdatePlayerCard(Player(offer));
                if(offer.goalkeeper)card.playerNameText.text="GK · "+offer.name;
            }
        }

        private void RenderPageButtons()
        {
            bool showPages=poolTable!=null && poolTable.activeSelf && (PoolPageCount>1 || page>0);
            if(previousPageButton!=null){previousPageButton.gameObject.SetActive(showPages);previousPageButton.interactable=CanBrowsePool() && page>0;}
            if(nextPageButton!=null){nextPageButton.gameObject.SetActive(showPages);nextPageButton.interactable=CanBrowsePool() && page+1<PoolPageCount;}
        }

        private void StartSpectating()
        {
            if (poolTable != null) poolTable.SetActive(false);
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (var control in root.GetComponentsInChildren<Selectable>(true))
                    control.interactable = control == leaveButton || control == sessionLobbyCode;
                foreach (var drag in root.GetComponentsInChildren<PlayerSlotDragHandler>(true)) drag.enabled = false;
                foreach (var drag in root.GetComponentsInChildren<PlayerCardDragHandler>(true)) drag.enabled = false;
                foreach (var target in root.GetComponentsInChildren<OnlineDraftClickTarget>(true)) target.enabled = false;
                foreach (var scroll in root.GetComponentsInChildren<ScrollRect>(true)) scroll.enabled = scroll == poolScroll;
            }
            foreach (var button in new[] { actionButton, rollPanelButton, previousPageButton, nextPageButton,
                kickoffChoiceButton, leftChoiceButton, rightChoiceButton })
                if (button != null) button.gameObject.SetActive(false);
            foreach (var card in cards) card.gameObject.SetActive(false);
            OnlineModeMenu.LabelSpectatorBackButton(leaveButton);
            leaveButton.onClick.AddListener(Leave);
            if (previousPageButton != null) previousPageButton.onClick.AddListener(() => ChangePage(-1));
            if (nextPageButton != null) nextPageButton.onClick.AddListener(() => ChangePage(1));
            RenderSpectating();
        }

        private void RenderSpectating()
        {
            sourceUi.draftMetaText.text = session.Error ?? "Spectating Draft";
            var publication = session.SpectatorPublication;
            if (publication == displayedPublication || (string)publication?["stage"] != "draft") return;
            var previous = displayedPublication;
            displayedPublication = publication;
            if (JToken.DeepEquals(previous?["draft"], publication["draft"])
                && JToken.DeepEquals(previous?["settings"], publication["settings"])
                && JToken.DeepEquals(previous?["teams"], publication["teams"]))
            {
                RenderSpectatorDrags(publication);
                return;
            }

            var state = publication["draft"]?.ToObject<OnlineDraftState>();
            if (state?.home == null || state.away == null) return;
            state.settings = OnlineSpectatorPregameWire.ReadSettings(publication);
            if (state.settings == null) return;
            state.available ??= Array.Empty<string>();
            state.cards ??= Array.Empty<OnlineDraftCard>();
            ClearDrag(homeSpectatorDrag, localPoolDragPreview);
            ClearDrag(remoteDrag, freeDraftDragPreview);
            rendered = state;
            if (poolSelection != state.selection)
            {
                poolSelection = state.selection;
                ResetPool();
            }
            RenderRosters(state);
            RenderPool(state);
            RenderOffers(state);
            RenderPageButtons();
            RenderSpectatorDrags(publication);
            PresentRollAudio(state, connected: true);
            RenderRolls(state, ownsRoll: false);

            string team = state.turn == OnlineTeam.Home ? state.settings.homeTeamName : state.settings.awayTeamName;
            sourceUi.draftTurnText.text = state.phase switch
            {
                "roll" or "opening-roll" => team + " rolls",
                "opening-choice" => team + " chooses",
                "roll-result" or "opening-result" => "Roll results",
                "pick" when state.repeatable => "Managers choose " + state.selection,
                "pick" => team + " picks",
                _ => "Draft complete"
            };
            UpdateSpectatorBatchLabel(state);
        }

        private void UpdateSpectatorBatchLabel(OnlineDraftState state)
        {
            sourceUi.draftBatchText.text = poolTable != null && poolTable.activeSelf
                ? $"{state.selection} · {poolCount} available · Page {page+1} / {PoolPageCount}"
                : state.phase is "pick" or "roll" or "roll-result"
                ? state.batch > 0 ? $"Batch {state.batch} / {state.totalBatches}" : state.selection ?? string.Empty
                : string.Empty;
        }

        private void RenderRosters(OnlineDraftState s)
        {
            source.currentSettings=OnlineSetupRules.Copy(s.settings);
            source.homeTeamName.text=s.settings.homeTeamName;source.awayTeamName.text=s.settings.awayTeamName;source.refereeText.text=s.settings.referee;
            void Roster(PlayerSlotDropHandler[] slots,OnlineDraftCard[] roster)
            {
                for(int i=0;i<slots.Length;i++)
                {
                    slots[i].gameObject.SetActive(i<roster.Length);if(i>=roster.Length)continue;
                    var c=roster[i];if(c==null)slots[i].ClearSlot();
                    else if(c.goalkeeper)slots[i].UpdateGoalkeeperSlot(Goalkeeper(c));else slots[i].UpdatePlayerSlot(Player(c));
                }
            }
            Roster(homeSlots,s.home);Roster(awaySlots,s.away);
            source.UpdateTeamAverages(homeSlots[0].transform.parent, source.homeAveragePanel.transform, s.home.Length, showEmptyBadges: true);
            source.UpdateTeamAverages(awaySlots[0].transform.parent, source.awayAveragePanel.transform, s.away.Length, showEmptyBadges: true);
        }

        private void RenderRolls(OnlineDraftState s, bool ownsRoll)
        {
            bool rolling=s.phase=="roll";
            bool rollResult=s.phase=="roll-result";
            bool opening=s.phase is "opening-roll" or "opening-result" or "opening-choice";
            var coin = sourceUi.coinTossPanel;
            if (opening && coin != null)
                coin.PresentPublishedToss(s.settings.homeTeamName, s.settings.awayTeamName, s.settings.homeKit, s.settings.awayKit,
                    new OnlineCoinTossSnapshot
                    {
                        purpose = nameof(CoinTossPurpose.FirstHalf),
                        stage = s.phase == "opening-choice" ? "choice" : s.phase == "opening-result" ? "result"
                            : s.turn == OnlineTeam.Home ? "home" : "away",
                        homeRoll = s.homeRoll, awayRoll = s.awayRoll, winnerHome = s.openingWinnerIsHome,
                        choosingHome = s.turn == OnlineTeam.Home, canChooseKickoff = s.openingCanChooseKickoff
                    }, ownsRoll, viewOnly: watching, draftPresentation: true);
            else coin?.HidePublishedToss();
            var dice=source.draftOrderPanel;
            if(dice!=null)
            {
                bool show = rolling || rollResult;
                if (show && !dice.visuals.activeSelf) dice.visuals.transform.SetAsLastSibling();
                dice.visuals.SetActive(show);
                if(rolling || rollResult)
                {
                    if(rollPanelHeight<=0)rollPanelHeight=dice.panel.rect.height;
                    dice.panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,rollPanelHeight);
                    dice.title.text="ROLL FOR FIRST DRAFT PICK";
                    dice.homeTeam.text=s.settings.homeTeamName;dice.awayTeam.text=s.settings.awayTeamName;
                    var homePalette=TokenKitCatalog.GetInstructionPalette(TokenKitCatalog.ResolveStyle(s.settings.homeKit));
                    var awayPalette=TokenKitCatalog.GetInstructionPalette(TokenKitCatalog.ResolveStyle(s.settings.awayKit));
                    dice.homeDie.SetTeamColors(homePalette.Primary,homePalette.Secondary);
                    dice.awayDie.SetTeamColors(awayPalette.Primary,awayPalette.Secondary);
                    dice.homeResult.text=s.homeRoll==0?string.Empty:"Roll "+s.homeRoll;
                    dice.awayResult.text=s.awayRoll==0?(s.turn==OnlineTeam.Home?"Waiting for roll":string.Empty):"Roll "+s.awayRoll;
                    bool tied=s.homeRoll==s.awayRoll;
                    string winner=tied?"TIE · Both managers roll again":(s.homeRoll>s.awayRoll?s.settings.homeTeamName:s.settings.awayTeamName)+" drafts first";
                    dice.outcome.text=rollResult?winner:"Highest roll drafts first";
                    dice.footer.text=rollResult?(tied?"New rolls in 2 seconds":"Draft begins in 2 seconds"):string.Empty;
                    CoinTossPanelController.PresentDie(dice.homeDie, s.homeRoll, rolling && s.turn == OnlineTeam.Home);
                    CoinTossPanelController.PresentDie(dice.awayDie, s.awayRoll, rolling && s.turn == OnlineTeam.Away);
                    dice.Fit();
                }
            }
        }

        private static Dictionary<string,string> Fields(OnlineDraftCard c)=>new()
        {{"Name",c.name},{"Nationality",c.country},{"Type",c.type},{"sqno",c.squadNumber.ToString()},{"Pace",c.pace.ToString()},{"Dribbling",c.dribbling.ToString()},{"Heading",(c.goalkeeper?c.aerial:c.heading).ToString()},
            {"HighPass",c.highPass.ToString()},{"Resilience",c.resilience.ToString()},{"Shooting",(c.goalkeeper?c.saving:c.shooting).ToString()},{"Tackling",(c.goalkeeper?c.handling:c.tackling).ToString()},{"Aerial",c.aerial.ToString()},{"Saving",c.saving.ToString()},{"Handling",c.handling.ToString()}};
        private static Player Player(OnlineDraftCard c)=>new(Fields(c));
        private static Goalkeeper Goalkeeper(OnlineDraftCard c)=>new(Fields(c));
        private void OnDestroy(){if(client!=null){client.Changed-=Render;client.DragReceived-=RenderRemoteDrag;}if(session!=null)session.DraftAvailable-=Configure;}
    }
}
