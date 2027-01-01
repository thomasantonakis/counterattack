using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CounterAttack.Online
{
    /// <summary>Both managers use the same published choices and authenticated command lane.</summary>
    public sealed partial class OnlineBoardInput:MonoBehaviour
    {
        public OnlineGroundPassBoard board;
        public bool samplePhysicalInput=true;
        private OnlineGroundPassState state;
        private GameInputManager roomPresentation;
        private Vector2 pressPosition;
        private bool pressArmed;
        private PlayerToken pressedPreview;
        private Vector2 previewPressPosition;
        private PlayerToken lastClickedPreview;
        private float lastPreviewClickTime;
        private const float PreviewDoubleClickSeconds = 0.5f;
        private HexCell localGoalHover;
        private HexCell remoteGoalHover;
        private HexCell localHoveredHex;
        private OnlineRoomPointer peerPointer;
        private static readonly KeyCode[] TestRollKeys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3,
            KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha8, KeyCode.Keypad1, KeyCode.Keypad2,
            KeyCode.Keypad3, KeyCode.Keypad4, KeyCode.Keypad5, KeyCode.Keypad6, KeyCode.KeypadMultiply };
        private static readonly KeyCode[] CameraPresets = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4,
            KeyCode.Keypad1, KeyCode.Keypad2, KeyCode.Keypad3, KeyCode.Keypad4 };
        private static readonly KeyCode[] Keys={KeyCode.O,KeyCode.P,KeyCode.L,KeyCode.C,KeyCode.F,KeyCode.M,KeyCode.S,KeyCode.R,KeyCode.D,KeyCode.B,KeyCode.N,KeyCode.T,KeyCode.X,
            KeyCode.Q,KeyCode.K,KeyCode.H,KeyCode.G,KeyCode.V,KeyCode.A,KeyCode.Return,KeyCode.KeypadEnter};
        public void Display(OnlineGroundPassState publication)
        {
            state = publication;
            if (publication?.stage == "stoppage.answer")
            {
                bool responder = !OnlineRoomSession.IsSpectator && board.localTeam.ToString() == publication.owner;
                EndHalfPanel.Show(publication.instruction.text, publication.homeStats?.totalGoals ?? 0,
                    publication.awayStats?.totalGoals ?? 0, publication.stoppageRemaining, responder,
                    publication.endHalfSeconds, accept => Submit(accept ? "stoppage.accept" : "stoppage.refuse"));
            }
            else EndHalfPanel.Hide();
            RefreshPublishedHighlights(publication);
            if (OnlineRoomSession.IsSpectator) return;
            PresentTargetHover(localHoveredHex);
            PresentPeerHover(publication is { connectionHeld: false, isSharedPaused: false } ? peerPointer : null);
        }
        private bool Submit(string action)=>action!=null && board!=null && board.controls!=null && board.controls.TrySubmitAction(action);
        public bool TryToken(PlayerToken token)
        {
            if(token==null || board?.tokens==null || !board.tokens.Contains(token))return false;
            return Submit(OnlineBoardActionPicker.Actor(state,(token.isHomeTeam?"home:":"away:")+token.jerseyNumber));
        }
        public bool TryHex(HexCell cell)
        {
            if(cell==null || board?.cells==null || !board.cells.Contains(cell))return false;
            return Submit(OnlineBoardActionPicker.Hex(state,cell.coordinates.x,cell.coordinates.z));
        }
        public bool TryRay(Ray ray)
        {
            if(board==null)return false;
            foreach(var hit in Physics.RaycastAll(ray,1000f,~0,QueryTriggerInteraction.Ignore).OrderBy(hit=>hit.distance))
            {
                var token=hit.collider.GetComponentInParent<PlayerToken>();
                if(token!=null && board.tokens.Contains(token))return TryToken(token)||TryHex(token.currentHex);
                var hex=hit.collider.GetComponentInParent<HexCell>();
                if(hex!=null && board.cells.Contains(hex))return TryToken(hex.occupyingToken)||TryHex(hex);
            }
            return false;
        }
        public bool TryKey(KeyCode key) => TryKey(key, Input.mousePosition);

        public bool TryKey(KeyCode key, Vector2 pointerPosition)
        {
            if (OnlineRoomSession.IsSpectator && key != KeyCode.Space) return false;
            if (KeyboardOwnedByUI(key) && !CanRollCoinFromBoard(key)) return false;
            if (key != KeyCode.Space) return Submit(OnlineBoardActionPicker.Key(state,key));
            if (!RoomInspectionCard.CanInspectOnline) return false;
            var card = RoomInspectionCard.Instance;
            if (card == null) return false;
            if (card.TryToggleHoveredReferee(pointerPosition)) return true;
            if (card.IsOpen)
            {
                card.Close();
                return true;
            }
            var token = PreviewAtPointer(pointerPosition) ?? roomPresentation?.InspectionHoverToken;
            return card.InspectOnlinePreview(token);
        }
        private PlayerToken PreviewAtPointer(Vector2 position)
        {
            var events = EventSystem.current;
            if (events == null) return null;
            var hits = new List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = position }, hits);
            if (hits.Count > 0 && hits[0].gameObject.GetComponentInParent<MatchStatsUI>() == null)
                return null;
            return board?.match?.matchStatsUI?.PreviewAtScreenPoint(position);
        }

        public bool TryPreviewClick(Vector2 position, float unscaledTime)
        {
            var token = RoomInspectionCard.CanInspectOnline ? PreviewAtPointer(position) : null;
            bool doubleClick = token != null && token == lastClickedPreview
                && unscaledTime - lastPreviewClickTime <= PreviewDoubleClickSeconds;
            lastClickedPreview = doubleClick ? null : token;
            lastPreviewClickTime = unscaledTime;
            return doubleClick && RoomInspectionCard.Instance?.InspectOnlinePreview(token) == true;
        }

        private void SamplePreviewClick(Vector2 position)
        {
            if (Input.GetMouseButtonDown(0))
            {
                pressedPreview = PreviewAtPointer(position);
                previewPressPosition = position;
                if (pressedPreview == null) lastClickedPreview = null;
            }

            if (Input.GetMouseButton(1) || pressedPreview != null && (previewPressPosition - position).sqrMagnitude
                > Mathf.Pow(roomPresentation != null ? roomPresentation.dragThreshold : 10f, 2))
            {
                pressedPreview = null;
                lastClickedPreview = null;
            }

            if (!Input.GetMouseButtonUp(0)) return;
            if (pressedPreview != null && pressedPreview == PreviewAtPointer(position))
                TryPreviewClick(position, Time.unscaledTime);
            pressedPreview = null;
        }

        public static bool KeyboardOwnedByUI(KeyCode key)
        {
            var selected=EventSystem.current?.currentSelectedGameObject;
            return selected!=null && (selected.GetComponentInParent<InputField>()!=null
                || selected.GetComponentInParent<TMP_InputField>()!=null
                || selected.GetComponentInParent<Dropdown>()!=null || selected.GetComponentInParent<TMP_Dropdown>()!=null
                || selected.GetComponentInParent<Toggle>()!=null || selected.GetComponentInParent<Slider>()!=null
                || (key==KeyCode.Return || key==KeyCode.KeypadEnter) && selected.GetComponentInParent<Selectable>()!=null);
        }
        private static bool PointerOwnedByUI()
        {
            if(EventSystem.current==null)return false;
            var hits=new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=Input.mousePosition},hits);
            return hits.Any(hit=>hit.gameObject.GetComponentInParent<Selectable>()!=null
                || GameplayInputConsumer.FindConsumer(hit.gameObject)?.ConsumesPointerOverSelf==true
                || hit.gameObject.GetComponentInParent<MatchStatsUI>()!=null);
        }
        private void Update()
        {
            if(!samplePhysicalInput || board==null || !board.liveFullRoom)return;
            if (EndHalfPanel.BlocksInput || state?.stage == "stoppage.answer")
            {
                pressArmed = false;
                return;
            }
            if(RoomInputOwnership.CardOpen && Input.GetKeyDown(KeyCode.Space) && TryKey(KeyCode.Space)) return;
            if(RoomInputOwnership.BlocksHover)
            {
                pressArmed = false;
                pressedPreview = lastClickedPreview = null;
                PresentHover(default, false);
                return;
            }
            bool control = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)
                || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (control && shift)
            {
                foreach (var key in TestRollKeys)
                {
                    if (Input.GetKeyDown(key) && TryTestRollKey(key))
                        break;
                }
            }
            if(control
                || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))
            { pressArmed=false;PresentHover(default,false);return; }
            if (board.boardCamera != null && board.boardCamera.TryGetComponent<CameraController>(out var camera))
            {
                foreach (var key in CameraPresets)
                    if (Input.GetKeyDown(key) && !KeyboardOwnedByUI(key))
                        camera.TryHandlePresetKey(new KeyPressData(key, shift, ctrl: false, alt: false));
            }
            bool spectator = OnlineRoomSession.IsSpectator;
            if (!spectator)
                foreach(var key in Keys)if(Input.GetKeyDown(key)){TryKey(key);break;}
            if(board.boardCamera==null)return;
            bool overUi=PointerOwnedByUI() || board.match?.matchStatsUI?.PreviewAtScreenPoint(Input.mousePosition) != null;
            var ray=board.boardCamera.ScreenPointToRay(Input.mousePosition);
            PresentHover(ray,!overUi && (spectator || !GameInputManager.IsPresentationModalActive));
            if (Input.GetKeyDown(KeyCode.Space) && TryKey(KeyCode.Space))
            { pressArmed=false;return; }
            SamplePreviewClick(Input.mousePosition);
            if (spectator) return;
            if(Input.GetMouseButtonDown(0))
            { pressArmed=!overUi && !Input.GetMouseButton(1);pressPosition=Input.mousePosition; }
            float threshold=roomPresentation!=null?roomPresentation.dragThreshold:10f;
            if(overUi || Input.GetMouseButton(1) || (pressPosition-(Vector2)Input.mousePosition).sqrMagnitude>threshold*threshold)
                pressArmed=false;
            if(Input.GetMouseButtonUp(0))
            { if(pressArmed)TryRay(ray);pressArmed=false; }
        }

        private bool TryTestRollKey(KeyCode key)
        {
            if (OnlineRoomSession.IsSpectator || KeyboardOwnedByUI(key)
                || !RollInputOverride.TryParse(new KeyPressData(key, shift: true, ctrl: true, alt: false), out var roll))
                return false;

            string action = OnlineBoardActionPicker.Key(state, KeyCode.R);
            return action != null && board?.controls?.TrySubmitTestRoll(action, roll.isJackpot ? 8 : roll.roll) == true;
        }

        public PlayerToken PresentHover(Ray ray,bool allow)
        {
            if(roomPresentation==null)
                roomPresentation=FindAnyObjectByType<GameInputManager>(FindObjectsInactive.Include);
            PlayerToken token=null;
            HexCell hex=null;
            if(allow && board!=null)
            {
                foreach(var hit in Physics.RaycastAll(ray,1000f,~0,QueryTriggerInteraction.Ignore).OrderBy(hit=>hit.distance))
                {
                    token=hit.collider.GetComponentInParent<PlayerToken>();
                    if(token!=null && board.tokens.Contains(token)){hex=token.currentHex;break;}
                    token=null;
                    hex=hit.collider.GetComponentInParent<HexCell>();
                    if(hex==null || !board.cells.Contains(hex)){hex=null;continue;}
                    token=hex.occupyingToken;
                    break;
                }
            }
            if(token!=null && token.IsMoving)token=null;
            roomPresentation?.PresentOnlineHover(token,hex);
            PresentTargetHover(hex);
            return token;
        }

        private string GoalHoverAction(HexCell hex)
        {
            if (hex == null || hex.isInGoal == 0 || hex.IsCommittedGoalTarget) return null;
            var action = OnlineBoardActionPicker.Hex(state, hex.coordinates.x, hex.coordinates.z);
            if (action != null && (action.StartsWith("shot.target:", System.StringComparison.Ordinal)
                || action.StartsWith("header.goal:", System.StringComparison.Ordinal)
                || action.StartsWith("movement.target:", System.StringComparison.Ordinal)
                || action.StartsWith("duel.target:", System.StringComparison.Ordinal))) return action;
            var declaration = state?.stage switch
            {
                "shot.confirm" => OnlineGroundPassAuthority.ShotConfirmAction,
                "set-piece.execution" => "set-piece.shot",
                _ => null
            };
            return declaration != null && state.legalActions?.Contains(declaration) == true
                && state.hexPreviews?.Any(preview => preview.x == hex.coordinates.x && preview.z == hex.coordinates.z
                    && preview.reason == "CanShootFrom") == true ? declaration : null;
        }

        internal void CapturePointerHover(OnlineRoomPointer pointer)
        {
            if (roomPresentation?.hoveredToken is { } token && token.GetCurrentHex() != null)
                pointer.hoveredToken = OnlineRollPublication.ActorId(token);
            var goalAction = GoalHoverAction(localGoalHover);
            if (goalAction != null && board.controls?.CanSubmitAction(goalAction) == true)
            {
                pointer.goalX = localGoalHover.coordinates.x;
                pointer.goalZ = localGoalHover.coordinates.z;
            }
            var targetAction = AssistedHoverAction(localHoveredHex, out bool passPath);
            if (targetAction == null || board.controls?.CanSubmitAction(targetAction) != true) return;
            pointer.targetX = localHoveredHex.coordinates.x;
            pointer.targetZ = localHoveredHex.coordinates.z;
            pointer.targetRevision = state.revision;
            if (passPath && passHoverTarget == localHoveredHex) pointer.targetPathDangerous = passHoverDangerous;
        }

        internal void PresentPeerHover(OnlineRoomPointer pointer)
        {
            peerPointer = pointer;
            bool canShow = isActiveAndEnabled && board != null && pointer != null && pointer.icon != 2
                && !RoomInputOwnership.BlocksHover && !GameInputManager.IsPresentationModalActive;
            PlayerToken token = null;
            HexCell goal = null;
            HexCell pass = null;
            if (canShow)
            {
                if (pointer.hoveredToken != null)
                    token = board.tokens.FirstOrDefault(candidate => candidate.GetCurrentHex() != null && !candidate.IsMoving
                        && OnlineRollPublication.ActorId(candidate) == pointer.hoveredToken);
                if (state?.owner == (board.localTeam == OnlineTeam.Home ? "Away" : "Home")
                    && !state.connectionHeld && !state.isSharedPaused)
                {
                    if (pointer.goalX is int x && pointer.goalZ is int z)
                    {
                        var hex = board.grid.GetHexCellAt(new Vector3Int(x, 0, z));
                        if (GoalHoverAction(hex) != null) goal = hex;
                    }
                    if (pointer.targetRevision == state.revision && pointer.targetX is int tx && pointer.targetZ is int tz)
                    {
                        var hex = board.grid.GetHexCellAt(new Vector3Int(tx, 0, tz));
                        if (AssistedHoverAction(hex, out bool passPath) != null)
                        {
                            if (passPath) pass = hex;
                            else goal ??= hex;
                        }
                    }
                }
            }
            if (roomPresentation == null)
                roomPresentation = FindAnyObjectByType<GameInputManager>(FindObjectsInactive.Include);
            if (roomPresentation != null) roomPresentation.PresentOnlinePeerHover(token);
            SetRemoteGoalHover(goal);
            if (state?.owner != board?.localTeam.ToString()) PresentGroundPassHover(pass, pointer?.targetPathDangerous);
            RefreshShotHoverPath();
        }

        internal Vector3Int? CaptureSpectatorGoalHover()
        {
            var hex = state?.owner == board.localTeam.ToString() ? localGoalHover : remoteGoalHover;
            return GoalHoverAction(hex) != null && hex.IsRaisedGoalTarget ? hex.coordinates : null;
        }

        internal void DisplaySpectatorHover(JObject publication)
        {
            bool live = state is { connectionHeld: false, isSharedPaused: false };
            var goal = live ? ReadPoint(publication["goalHover"]) : null;
            if (goal != null && !goal.IsRaisedGoalTarget) goal = null;
            var target = live ? ReadPoint(publication["targetHover"]) : null;
            var dangerous = (bool?)publication["targetHover"]?["dangerous"];
            PresentGroundPassHover(dangerous.HasValue ? target : null, dangerous);
            SetRemoteGoalHover(goal ?? (dangerous.HasValue ? null : target));
            var shotTarget = (bool?)publication["shotPath"] == true && board.match.difficulty_level == 1 ? goal : null;
            PresentShotHoverPath(shotTarget != null ? board.match.ball.GetCurrentHex() : null, shotTarget);

            HexCell ReadPoint(JToken value) => value is JObject point
                && int.TryParse(point["x"]?.ToString(), out int x) && int.TryParse(point["z"]?.ToString(), out int z)
                ? board.grid.GetHexCellAt(new Vector3Int(x, 0, z), logErrorIfOutOfBounds: false) : null;
        }

        private void SetRemoteGoalHover(HexCell hex)
        {
            if (remoteGoalHover == hex) return;
            if (remoteGoalHover != null) remoteGoalHover.SetRemoteGoalHover(false);
            remoteGoalHover = hex;
            if (remoteGoalHover != null) remoteGoalHover.SetRemoteGoalHover(true);
        }

        private bool CanRollCoinFromBoard(KeyCode key) => key == KeyCode.R
            && board?.controls?.CanSubmitAction("coin.roll") == true;

        private void SetLocalGoalHover(HexCell hex)
        {
            if(localGoalHover==hex)return;
            if(localGoalHover!=null)localGoalHover.SetLocalGoalHover(false);
            localGoalHover=hex;
            if(localGoalHover!=null)localGoalHover.SetLocalGoalHover(true);
        }
    }
}
