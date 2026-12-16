using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CounterAttack.Online
{
    public sealed class OnlineRoomPointers : MonoBehaviour
    {
        public OnlineGroundPassBoard board;
        public TMP_Text localMarker, remoteMarker;
        public RawImage localIcon, remoteIcon;
        [SerializeField] private TMP_Text spectatorAwayMarker;
        [SerializeField] private RawImage spectatorAwayIcon;
        public Texture2D hoverIcon, grabIcon, cameraDragIcon;
        [SerializeField] private bool frontend;
        private RectTransform overlay;
        private CreateNewGameManager setup;
        private Rect pitch;
        private MatchManager roomMatch;
        private GameDebugMonitor roomInstructions;
        private bool roomBound, onlineRoom;
        private OnlineRoomPointer remote;
        private OnlineRoomPointer lastHomeHand, lastAwayHand;
        private bool hotseatHome = true;
        private long remoteSequence, remoteGeneration;
        private double remoteReceivedAt;
        private bool held, paused, ownsCursor, previousCursorVisible;

        private void Awake()
        {
            overlay = (RectTransform)localMarker.transform.parent;
            if (board != null) Bind(board);
        }

        private void Start()
        {
            if (frontend && OnlineFrontendSession.PointerStage == "setup")
                setup = FindAnyObjectByType<CreateNewGameManager>();
        }

        internal void BindRoom(MatchManager match, GameDebugMonitor instructions, bool online)
        {
            roomBound = true;
            roomMatch = match;
            roomInstructions = instructions;
            onlineRoom = online;
        }

        public static string ResolveOfflineKit(MatchManager.GameSettings settings, bool? instructionExpectsHome)
        {
            if (settings == null) return null;
            bool? home = instructionExpectsHome;
            if (string.Equals(settings.gameMode, ApplicationManager.SinglePlayerGameMode,
                System.StringComparison.OrdinalIgnoreCase))
            {
                bool homeHuman = !CoinTossDecision.IsCpuManager(settings.gameMode, true, settings.homeTeamControl, settings.homeRoomPersona);
                bool awayHuman = !CoinTossDecision.IsCpuManager(settings.gameMode, false, settings.awayTeamControl, settings.awayRoomPersona);
                if (homeHuman != awayHuman) home = homeHuman;
            }
            return home.HasValue ? (home.Value ? settings.homeKit : settings.awayKit) : null;
        }

        internal void Bind(OnlineGroundPassBoard source)
        {
            board = source;
            overlay = (RectTransform)localMarker.transform.parent;
            var cells = board.cells.Where(cell => !cell.isOutOfBounds).Select(cell => cell.GetHexCenter()).ToArray();
            pitch = Rect.MinMaxRect(cells.Min(point => point.x), cells.Min(point => point.z),
                cells.Max(point => point.x), cells.Max(point => point.z));
        }

        public OnlineRoomPointer CaptureLocal()
        {
            return CaptureHand(false);
        }

        private OnlineRoomPointer CaptureHand(bool localOnly)
        {
            var pointer = new OnlineRoomPointer();
            if (!Application.isFocused || (!frontend && board == null && !roomBound) || (!localOnly && held)) return pointer;
            bool spectator = frontend ? OnlineFrontendSession.Current?.IsSpectator == true : OnlineRoomSession.IsSpectator;
            Vector2 screen = Input.mousePosition;
            bool overUi = !frontend && GameInputManager.IsCameraPointerOverUi;
            int icon = !overUi && !held && !paused && !frontend && Input.GetMouseButton(1) ? 2
                : !spectator && Input.GetMouseButton(0) ? 1 : 0;
            if (!localOnly && board != null && !frontend && !overUi && !held && !paused) pointer = CaptureBoardPointer(screen, icon);
            pointer.icon = icon;
            pointer.CaptureScreen(screen, DisplaySize);
            return pointer;
        }

        private static Vector2 DisplaySize => new(Screen.width, Screen.height);

        internal OnlineRoomPointer CaptureBoardPointer(Vector2 screen, int icon)
        {
            var pointer = Project(board.boardCamera, pitch, screen);
            pointer.icon = icon;
            // Goal-line hexes are beyond the pitch bounds used to draw the cursor.
            if (icon != 2 && board.boardCamera != null && board.boardCamera.pixelRect.Contains(screen))
                board.boardInput?.CapturePointerHover(pointer);
            return pointer;
        }

        public static OnlineRoomPointer Project(Camera camera, Rect bounds, Vector2 screen)
        {
            if (camera == null || !camera.pixelRect.Contains(screen)) return new OnlineRoomPointer();
            var ray = camera.ScreenPointToRay(screen);
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance)) return new OnlineRoomPointer();
            var world = ray.GetPoint(distance);
            return bounds.Contains(new Vector2(world.x, world.z))
                ? new OnlineRoomPointer { visible = true, x = world.x, z = world.z }
                : new OnlineRoomPointer();
        }

        public void ShowRemote(OnlineRoomPointer pointer, long sequence, long generation = 0)
        {
            if (pointer == null || !pointer.Valid() || generation < remoteGeneration
                || generation == remoteGeneration && sequence <= remoteSequence) return;
            remoteGeneration = generation;
            remoteSequence = sequence;
            remote = pointer;
            remoteReceivedAt = Time.unscaledTimeAsDouble;
        }

        public void SetHold(bool blocked, bool sharedPaused = false)
        {
            held = blocked;
            paused = sharedPaused;
            if (blocked) remote = null;
        }

        internal OnlineRoomPointer RecentRemote =>
            !held && Time.unscaledTimeAsDouble - remoteReceivedAt <= 0.6 ? remote : null;

        private void LateUpdate()
        {
            var session = OnlineFrontendSession.Current;
            string stage = frontend ? OnlineFrontendSession.PointerStage : "room";
            bool onlineFrontend = ApplicationManager.Instance?.SelectedRoomGameMode == ApplicationManager.OnlineGameMode;
            bool active = frontend ? UsesFrontendHands(stage, onlineFrontend) : board != null || roomBound;
            UpdateNativeCursor(active);
            if (!active)
            {
                HideHands();
                return;
            }

            bool spectator = frontend ? session?.IsSpectator == true : OnlineRoomSession.IsSpectator;
            var settings = (board?.match ?? roomMatch)?.gameData?.gameSettings;
            var (homeKit, awayKit) = frontend ? session?.PointerKits ?? default : (settings?.homeKit, settings?.awayKit);
            if (frontend && setup != null && session?.Client == null && !spectator)
                (homeKit, awayKit) = setup.CaptureOnlinePointerKits();
            bool home = frontend ? (session?.PointerTeam ?? OnlineTeam.Home) == OnlineTeam.Home
                : (board?.localTeam ?? (OnlineRoomSession.IsGuest
                    ? OnlineFrontendSessionPolicy.GuestTeam : OnlineFrontendSessionPolicy.HostTeam)) == OnlineTeam.Home;
            var here = CaptureHand(true);
            if (frontend && !spectator) session?.PublishPointer(here);
            string localKit = spectator ? null : home ? homeKit : awayKit;
            if (roomBound && !onlineRoom)
            {
                if (settings?.gameMode == ApplicationManager.HotSeatGameMode)
                {
                    DrawHotseatHands(here, homeKit, awayKit);
                    return;
                }
                localKit = ResolveOfflineKit(settings, roomInstructions?.InstructionExpectsHomeTeam) ?? homeKit;
            }
            Draw(localMarker, localIcon, here, localKit, preferScreen: true);
            if (spectator)
            {
                var (homePointer, awayPointer) = session?.SpectatorPointers(stage) ?? default;
                Draw(remoteMarker, remoteIcon, homePointer, homeKit);
                if (spectatorAwayMarker != null) Draw(spectatorAwayMarker, spectatorAwayIcon, awayPointer, awayKit);
            }
            else
            {
                var other = frontend ? session?.PeerPointer : RecentRemote;
                Draw(remoteMarker, remoteIcon, other, home ? awayKit : homeKit);
                board?.boardInput?.PresentPeerHover(other);
                if (spectatorAwayMarker != null && spectatorAwayMarker.gameObject.activeSelf)
                    spectatorAwayMarker.gameObject.SetActive(false);
            }
        }

        private void DrawHotseatHands(OnlineRoomPointer pointer, string homeKit, string awayKit)
        {
            hotseatHome = roomInstructions?.InstructionExpectsHomeTeam ?? hotseatHome;
            if (pointer.screenX.HasValue)
            {
                var parkedPosition = new OnlineRoomPointer { screenX = pointer.screenX, screenY = pointer.screenY };
                if (hotseatHome) lastHomeHand = parkedPosition;
                else lastAwayHand = parkedPosition;
            }

            var parked = hotseatHome ? lastAwayHand : lastHomeHand;
            parked ??= new OnlineRoomPointer { screenX = hotseatHome ? 0.75f : 0.25f, screenY = 0.5f };
            Draw(localMarker, localIcon, pointer, hotseatHome ? homeKit : awayKit, preferScreen: true);
            Draw(remoteMarker, remoteIcon, parked, hotseatHome ? awayKit : homeKit, preferScreen: true);
        }

        public static bool UsesFrontendHands(string stage, bool online) =>
            online && (stage == "setup" || stage == "draft");

        private void UpdateNativeCursor(bool active)
        {
            if (!active)
            {
                RestoreCursor();
                return;
            }

            if (!ownsCursor)
            {
                previousCursorVisible = Cursor.visible;
                ownsCursor = true;
            }

            if (Cursor.visible) Cursor.visible = false;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused && ownsCursor) Cursor.visible = false;
        }

        private void Draw(TMP_Text marker, RawImage icon, OnlineRoomPointer pointer, string kit, bool preferScreen = false)
        {
            Vector2? screen = pointer?.ScreenPoint(DisplaySize);
            var camera = board?.boardCamera;
            if (!preferScreen && pointer?.visible == true && camera != null && pitch.Contains(new Vector2(pointer.x, pointer.z)))
            {
                var projected = camera.WorldToScreenPoint(new Vector3(pointer.x, 0f, pointer.z));
                if (projected.z > 0 && camera.pixelRect.Contains(projected)) screen = projected;
            }
            Vector2 local = default;
            bool visible = screen.HasValue
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay, screen.Value, null, out local);
            marker.gameObject.SetActive(visible);
            if (visible)
            {
                marker.color = kit == null ? Color.white
                    : TokenKitCatalog.ResolveInstructionPalette(kit, Color.white, Color.black).Primary;
                marker.rectTransform.anchoredPosition = local;
                if (icon != null)
                {
                    icon.color = marker.color;
                    icon.texture = pointer.icon == 2 ? cameraDragIcon : pointer.icon == 1 ? grabIcon : hoverIcon;
                    icon.rectTransform.localRotation = Quaternion.Euler(0, 0, pointer.icon == 2 ? -45 : 0);
                }
            }
        }

        private void OnDisable()
        {
            HideHands();
            if (board != null && board.boardInput != null) board.boardInput.PresentPeerHover(null);
            RestoreCursor();
        }

        private void HideHands()
        {
            if (localMarker != null) localMarker.gameObject.SetActive(false);
            if (remoteMarker != null) remoteMarker.gameObject.SetActive(false);
            if (spectatorAwayMarker != null) spectatorAwayMarker.gameObject.SetActive(false);
        }

        private void RestoreCursor()
        {
            if (!ownsCursor) return;
            Cursor.visible = previousCursorVisible;
            ownsCursor = false;
        }
    }
}
