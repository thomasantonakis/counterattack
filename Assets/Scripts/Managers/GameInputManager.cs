using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Collections.Generic;
using System.Text;
using System.Collections;
using TMPro;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public struct RollInputOverride
{
    public bool hasOverride;
    public int roll;
    public bool isJackpot;

    public static bool TryParse(KeyPressData keyData, out RollInputOverride rollOverride)
    {
        rollOverride = default;
        if (keyData == null || !keyData.ctrl || !keyData.shift)
        {
            return false;
        }

        if (TryGetNumericRoll(keyData.key, out int roll))
        {
            rollOverride = new RollInputOverride
            {
                hasOverride = true,
                roll = roll,
                isJackpot = false
            };
            return true;
        }

        if (keyData.key == KeyCode.KeypadMultiply || keyData.key == KeyCode.Alpha8)
        {
            rollOverride = new RollInputOverride
            {
                hasOverride = true,
                roll = 6,
                isJackpot = true
            };
            return true;
        }

        return false;
    }

    private static bool TryGetNumericRoll(KeyCode key, out int roll)
    {
        roll = 0;
        if (key >= KeyCode.Alpha1 && key <= KeyCode.Alpha6)
        {
            roll = key - KeyCode.Alpha0;
            return true;
        }

        if (key >= KeyCode.Keypad1 && key <= KeyCode.Keypad6)
        {
            roll = key - KeyCode.Keypad0;
            return true;
        }

        return false;
    }
}

public class KeyPressData
    {
        public KeyCode key;
        public bool shift;
        public bool ctrl;
        public bool alt;
        public bool isConsumed;
        public string consumedBy;
        public bool? consumedByHomeTeam;
        internal bool? expectedByHomeTeam;

        public KeyPressData(KeyCode key, bool shift, bool ctrl, bool alt)
        {
            this.key = key;
            this.shift = shift;
            this.ctrl = ctrl;
            this.alt = alt;
            this.isConsumed = false; // set default here
            this.consumedBy = string.Empty;
            this.consumedByHomeTeam = null;
        }

        public void Consume(string consumer, bool? consumedByHomeTeam = null)
        {
            isConsumed = true;
            if (string.IsNullOrWhiteSpace(consumedBy))
            {
                consumedBy = consumer ?? string.Empty;
            }

            if (!this.consumedByHomeTeam.HasValue)
            {
                this.consumedByHomeTeam = expectedByHomeTeam ?? consumedByHomeTeam;
            }
        }

        public void SetConsumedTeamIfMissing(bool? isHomeTeam)
        {
            if (!consumedByHomeTeam.HasValue)
            {
                consumedByHomeTeam = isHomeTeam;
            }
        }

        public override string ToString()
        {
            return $"{(ctrl ? "Ctrl+" : "")}{(alt ? "Alt+" : "")}{(shift ? "Shift+" : "")}{key}, Consumed: {isConsumed}, ConsumedBy: {consumedBy}";
        }
    }

public class ClickInputData
{
    public PlayerToken token;
    public HexCell hex;
    public bool isOutOfBounds;
    public bool isConsumed;
    public string consumedBy;
    public bool? consumedByHomeTeam;
        internal bool? expectedByHomeTeam;
    public string action;
    public string outcome;
    public Dictionary<string, string> details;
    public GameplayActionPreview actionPreview;

    public ClickInputData(PlayerToken token, HexCell hex, bool isOutOfBounds)
    {
        this.token = token;
        this.hex = hex;
        this.isOutOfBounds = isOutOfBounds;
        isConsumed = false;
        consumedBy = string.Empty;
        consumedByHomeTeam = null;
        action = "click";
        outcome = isOutOfBounds ? "out_of_bounds" : "dispatched";
        details = new Dictionary<string, string>();
    }

    public void Consume(
        string consumer,
        string actionName,
        string outcomeName,
        Dictionary<string, string> resultDetails = null,
        GameplayActionPreview preview = null,
        bool? consumedByHomeTeam = null)
    {
        isConsumed = true;
        if (string.IsNullOrWhiteSpace(consumedBy))
        {
            consumedBy = consumer ?? string.Empty;
        }

        if (!this.consumedByHomeTeam.HasValue)
        {
            this.consumedByHomeTeam = expectedByHomeTeam ?? consumedByHomeTeam;
        }

        if (!string.IsNullOrWhiteSpace(actionName))
        {
            action = actionName;
        }

        if (!string.IsNullOrWhiteSpace(outcomeName))
        {
            outcome = outcomeName;
        }

        if (resultDetails != null)
        {
            foreach (KeyValuePair<string, string> detail in resultDetails)
            {
                if (!string.IsNullOrWhiteSpace(detail.Key) && detail.Value != null)
                {
                    details[detail.Key] = detail.Value;
                }
            }
        }

        if (preview != null)
        {
            actionPreview = preview;
        }
    }

    public void SetConsumedTeamIfMissing(bool? isHomeTeam)
    {
        if (!consumedByHomeTeam.HasValue)
        {
            consumedByHomeTeam = isHomeTeam;
        }
    }
}

public class GameInputManager : MonoBehaviour
{
    private static readonly Color HoverNameDefaultColor = Color.white;
    private static readonly Color HoverNameBookedColor = new(1f, 0.92f, 0.35f, 1f);
    private static readonly Color HoverNameInjuredColor = new(1f, 0.6f, 0.2f, 1f);
    private const string HoverNameCanvasName = "HoveredTokenNameCanvas";
    private static readonly HashSet<string> ModalUiRootNames = new()
    {
        "PausePanel",
        "SaveAsOverlay",
        "OverwriteConfirm",
        "EditSettingsPanel",
        "EndGamePanel",
        "SubstitutionPanel",
        "PenaltyShootoutOrderPanel"
    };
    private static readonly Dictionary<string, GameObject> ModalUiRoots = new();
    private static Scene modalUiRootsScene;
    private static readonly List<RaycastResult> UiRaycastResults = new();
    private static readonly RaycastHit[] GameplayRaycastHits = new RaycastHit[128];

    [Header("Dependencies")]
    public CameraController cameraController;  
    public GroundBallManager groundBallManager;
    public FirstTimePassManager firstTimePassManager;
    public LongBallManager longBallManager;
    public HighPassManager highPassManager;
    public MovementPhaseManager movementPhaseManager;
    public LooseBallManager looseBallManager;
    public HeaderManager headerManager;
    public FreeKickManager freeKickManager;
    public ShotManager shotManager;
    public FinalThirdManager finalThirdManager;
    public KickoffManager kickoffManager;
    public GoalKeeperManager goalKeeperManager;
    public Ball ball;  
    public HexGrid hexGrid; 
    public MatchManager matchManager;
    public static event Action<PlayerToken, HexCell> OnClick;
    public static event Action<PlayerToken, HexCell> OnHover;
    public static event Action<PlayerToken, HexCell> OnTokenPreviewHover;
    private bool lastHoverWasPreviewOnly;
    // public static event Action<KeyCode> OnKeyPress;
    public static event Action<KeyPressData> OnKeyPress;
    /// <summary>
    /// Raised only for real mouse/keyboard input after the gameplay manager has
    /// had an opportunity to consume it. Synthetic AI/test input deliberately
    /// does not raise these events, which lets Human Shadow mode observe the
    /// player's choice without mistaking an automated action for a human one.
    /// </summary>
    /// <summary>Raised before the game sees the click, while the choices it can answer are still open.</summary>
    public static event Action OnPhysicalClickStarting;
    public static event Action<ClickInputData> OnPhysicalClickCompleted;
    public static event Action<KeyPressData> OnPhysicalKeyPressCompleted;

    [Header("Layers")]
    public LayerMask tokenLayerMask;  // Layer for player tokens
    public LayerMask hexLayerMask;    // Layer for hex grid

    [Header("Hovers")]
    public PlayerToken hoveredToken = null;
    public HexCell hoveredHex = null;
    [Header("Hover Name Label")]
    [SerializeField] private float hoverNameScale = 1.3f;
    [SerializeField] private float hoverNameFontToTokenHeightRatio = 0.26f;
    [SerializeField] private float hoverNameOffsetToTokenHeightRatio = 0.08f;
    [SerializeField] private float hoverNameMinFontSize = 8f;
    [SerializeField] private float hoverNameMaxFontSize = 28f;
    [SerializeField] private float hoverNameMinOffsetPixels = 3f;
    [SerializeField] private float hoverNameMinWidthPixels = 52f;
    [SerializeField] private float hoverNameWidthToTokenRatio = 1.9f;
    [SerializeField] private float hoverNameHorizontalPaddingPixels = 8f;
    [SerializeField] private float hoverNameVerticalPaddingPixels = 2f;
    [SerializeField] private float hoverNameHeightToFontRatio = 1.05f;
    [Header("Clicks")]
    public PlayerToken clickedToken = null;
    public HexCell clickedHex = null;
    private Vector3 mouseDownPosition;  
    public bool isDragging = false;    
    [SerializeField]
    private bool logIsOn = false;    
    public float dragThreshold = 10f;
    [SerializeField] private Canvas hoverNameCanvas;
    [SerializeField] private RectTransform hoverNameRect;
    [SerializeField] private TextMeshProUGUI hoverNameLabel;
    [SerializeField] private TextMeshProUGUI peerHoverNameLabel;
    private PlayerToken lineupHoverToken;
    private PlayerToken peerHoverToken;
    private static ClickInputData currentClick;
    private bool suppressMouseClickUntilReleased;

    private void Start()
    {
        if (ApplicationManager.Instance?.GuidedRoom == true)
            Instantiate(Resources.Load<TutorialRoom>("TutorialRoom")).Bind(this);
    }

    internal bool TutorialClick(PlayerToken token, HexCell hex) =>
        DispatchSyntheticClick(token, hex, "Tutorial", guided: true);

    internal bool TutorialKey(KeyCode key, int face, bool jackpot)
    {
        // Use the same forced-roll path as the recorder, after validating the learner's R.
        var data = face == 0 ? new KeyPressData(key, false, false, false)
            : new KeyPressData((KeyCode)((int)KeyCode.Alpha0 + (jackpot ? 8 : face)), true, true, false);
        return DispatchSyntheticKeyPress(data, "Tutorial", guided: true);
    }

    internal void TutorialPointer(Vector2 position)
    {
        if (!TryRaycastGameplay(Camera.main.ScreenPointToRay(position), out var hit)) return;
        var (token, hex, outside) = DetectTokenOrHexClicked(hit);
        if (!outside) TutorialRoom.Active?.TryClick(token, hex);
    }

    void Update()
    {
        if (TutorialRoom.Active != null) return;
        if (CounterAttack.Online.OnlineRoomSession.Current?.HasInitialData == true) return;
        if (EndHalfPanel.BlocksInput) return;
        if (Input.GetKeyDown(KeyCode.O) && !RoomInputOwnership.BlocksHover && !IsPresentationModalActive && MatchManager.Instance?.OfferEndHalf() == true) return;
        // cameraController.HandleCameraInput();
        ProcessInputs();
    }

    private MonoBehaviour experiencedPassHoverOwner;
    private HexCell experiencedPassHoverCandidate;
    private HexCell experiencedPassHoverTarget;

    private void LateUpdate()
    {
        RefreshExperiencedPassHover();
        UpdateHoverNameLabel();
    }

    private void RefreshExperiencedPassHover()
    {
        var match = MatchManager.Instance;
        MonoBehaviour owner = null;
        if (match?.difficulty_level == 3 && !match.IsGameplayInputBlocked && !lastHoverWasPreviewOnly
            && CounterAttack.Online.OnlineRoomSession.Current?.HasInitialData != true && hoveredHex != null)
        {
            if (match.groundBallManager is { isActivated: true, isAwaitingTargetSelection: true }) owner = match.groundBallManager;
            else if (match.firstTimePassManager is { isActivated: true, isAwaitingTargetSelection: true }) owner = match.firstTimePassManager;
            else if (match.highPassManager is { isActivated: true, isWaitingForConfirmation: true }) owner = match.highPassManager;
            else if (match.longBallManager is { isActivated: true, isAwaitingTargetSelection: true }) owner = match.longBallManager;
        }

        var candidate = owner != null ? hoveredHex : null;
        if (owner == experiencedPassHoverOwner && candidate == experiencedPassHoverCandidate) return;
        ClearExperiencedPassHover();
        experiencedPassHoverOwner = owner;
        experiencedPassHoverCandidate = candidate;
        bool legal = owner switch
        {
            GroundBallManager ground => ground.IsGroundPassTargetLegalForDecision(candidate),
            FirstTimePassManager firstTime => firstTime.IsFirstTimePassTargetLegalForHover(candidate),
            HighPassManager high => high.IsHighPassTargetAvailableForPreview(candidate),
            LongBallManager longBall => longBall.ValidateLongBallTargetForPreview(candidate).isValid,
            _ => false
        };
        if (!legal) return;
        experiencedPassHoverTarget = candidate;
        experiencedPassHoverTarget.SetLocalGoalHover(true);
    }

    private void ClearExperiencedPassHover()
    {
        if (experiencedPassHoverTarget != null) experiencedPassHoverTarget.SetLocalGoalHover(false);
        experiencedPassHoverOwner = null;
        experiencedPassHoverCandidate = null;
        experiencedPassHoverTarget = null;
    }

    public void SetLineupHoverToken(PlayerToken token) => lineupHoverToken = EndGamePanelManager.IsVisible ? null : token;
    public PlayerToken InspectionHoverToken => EndGamePanelManager.IsVisible ? null : lineupHoverToken ?? hoveredToken;
    public static bool IsPresentationModalActive => IsModalUiActive() || IsDiceRollModalVisible;
    public static bool IsCameraPointerOverUi => IsPointerOverUi(previewOnlyForResolution: IsDiceRollModalVisible);

    internal void PresentOnlineHover(PlayerToken token, HexCell hex)
    {
        ApplyHoverTarget(token, hex, previewOnly: true);
        UpdateHoverNameLabel();
    }

    internal void PresentOnlinePeerHover(PlayerToken token) => peerHoverToken = token;

    private void OnDisable()
    {
        ClearExperiencedPassHover();
        lineupHoverToken = null;
        peerHoverToken = null;
        HideHoverNameLabel();
    }

    private void ProcessInputs()
    {
        if (EndGamePanelManager.IsVisible)
        {
            ClearHover(); lineupHoverToken = null;
            isDragging = false; suppressMouseClickUntilReleased = true;
            return;
        }
        if (RoomLoadingScreen.IsVisible || RoomInputOwnership.IntroActive || RoomMatchIntro.Instance?.IsConsumingSkipRelease == true)
        {
            ClearHover(); isDragging = false; suppressMouseClickUntilReleased = true;
            HandleKeyPresses(); return;
        }
        if (IsDiceRollModalVisible)
        {
            // Read-only token inspection remains available; selection and gameplay hover stay blocked.
            HandleMouseHover(previewOnlyForResolution: true);
            isDragging = false;
            suppressMouseClickUntilReleased = true;
            HandleKeyPresses();
            return;
        }
        if (IsGameplayInputBlocked() && !IsEmergencyGoalkeeperNominationInputActive())
        {
            // Observing a token is independent of issuing a gameplay action.
            // HandleMouseHover respects UI hit testing before raycasting the pitch.
            HandleMouseHover();
            isDragging = false;
            suppressMouseClickUntilReleased = true;
            return;
        }

        if (IsModalUiActive())
        {
            ClearHover();
            isDragging = false;
            suppressMouseClickUntilReleased = true;
            return;
        }

        if (RoomInputOwnership.CardOpen)
        {
            DetectInspectionDrag();
            HandleKeyPresses(); return;
        }

        if (ShouldSuppressMouseInput())
        {
            ClearHover();
            isDragging = false;
            HandleKeyPresses();
            return;
        }

        HandleMouseHover();
        DetectMouseDrag();     // Drag overrides click
        HandleKeyPresses();
    }

    private void DetectInspectionDrag()
    {
        if (Input.GetMouseButtonDown(0)) mouseDownPosition = Input.mousePosition;
        if (Input.GetMouseButton(0) && Vector3.Distance(mouseDownPosition, Input.mousePosition) > dragThreshold) isDragging = true;
        if (Input.GetMouseButtonUp(0)) isDragging = false;
        suppressMouseClickUntilReleased = true;
    }

    private bool ShouldSuppressMouseInput()
    {
        if (suppressMouseClickUntilReleased)
        {
            if (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0))
            {
                return true;
            }

            suppressMouseClickUntilReleased = false;
        }

        if (IsModalUiActive())
        {
            suppressMouseClickUntilReleased = Input.GetMouseButton(0) || Input.GetMouseButtonDown(0);
            return true;
        }

        if (IsPointerOverUi())
        {
            suppressMouseClickUntilReleased = Input.GetMouseButton(0) || Input.GetMouseButtonDown(0);
            return true;
        }

        return false;
    }

    private static bool IsDiceRollModalVisible => HeaderChallengePanelController.IsVisible
        || DuelResolutionPanelController.IsVisible || StoppageActionsPanelController.IsVisible || CoinTossPanelController.IsRoomVisible;

    private static bool IsDiceResolutionUi(GameObject gameObject)
        => gameObject.GetComponentInParent<HeaderChallengePanelController>() != null
            || gameObject.GetComponentInParent<DuelResolutionPanelController>() != null
            || gameObject.GetComponentInParent<StoppageActionsPanelController>() != null;

    private static bool IsPointerOverUi(bool previewOnlyForResolution = false)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            return false;
        }

        UiRaycastResults.Clear();
        PointerEventData pointerEventData = new(eventSystem)
        {
            position = Input.mousePosition
        };
        eventSystem.RaycastAll(pointerEventData, UiRaycastResults);

        foreach (RaycastResult result in UiRaycastResults)
        {
            if (result.gameObject == null || IsHoverNameRaycast(result.gameObject))
            {
                continue;
            }

            if (previewOnlyForResolution && IsDiceResolutionUi(result.gameObject))
            {
                // Ignore the full-screen click blocker for observation, while respecting the visible panel.
                if (result.gameObject.name == "InputBlocker") continue;
                return true;
            }

            if (DoesUiRaycastConsumeGameplayInput(result.gameObject))
            {
                return true;
            }
        }

        return false;
    }

    private static bool DoesUiRaycastConsumeGameplayInput(GameObject gameObject)
    {
        GameplayInputConsumer consumer = GameplayInputConsumer.FindConsumer(gameObject);
        if (consumer != null)
        {
            return consumer.ConsumesPointerOverSelf;
        }

        Selectable selectable = gameObject.GetComponentInParent<Selectable>();
        if (selectable != null && selectable.isActiveAndEnabled)
        {
            return true;
        }

        ScrollRect scrollRect = gameObject.GetComponentInParent<ScrollRect>();
        if (scrollRect != null && scrollRect.isActiveAndEnabled)
        {
            return true;
        }

        return IsUnderActiveModalUiRoot(gameObject);
    }

    private static bool IsModalUiActive()
    {
        return GameplayInputConsumer.IsAnyModalConsumerActive || IsAnyNamedModalUiRootActive();
    }

    private static bool IsAnyNamedModalUiRootActive()
    {
        for (int i = 0; i < UiRaycastResults.Count; i++)
        {
            GameObject resultObject = UiRaycastResults[i].gameObject;
            if (resultObject != null && IsUnderActiveModalUiRoot(resultObject))
            {
                return true;
            }
        }

        RememberModalUiRoots();
        foreach (string rootName in ModalUiRootNames)
        {
            // Finding an object by name searches the whole scene, so it is only for panels the scene did not start with.
            if (!ModalUiRoots.TryGetValue(rootName, out GameObject root) || root == null) root = GameObject.Find(rootName);
            if (root != null && root.activeInHierarchy)
            {
                return true;
            }
        }

        return false;
    }

    private static void RememberModalUiRoots()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene == modalUiRootsScene || !scene.isLoaded) return;
        modalUiRootsScene = scene;
        ModalUiRoots.Clear();
        foreach (GameObject sceneRoot in scene.GetRootGameObjects())
            foreach (RectTransform panel in sceneRoot.GetComponentsInChildren<RectTransform>(true))
                if (ModalUiRootNames.Contains(panel.name)) ModalUiRoots.TryAdd(panel.name, panel.gameObject);
    }

    private static bool IsUnderActiveModalUiRoot(GameObject gameObject)
    {
        Transform current = gameObject != null ? gameObject.transform : null;
        while (current != null)
        {
            if (ModalUiRootNames.Contains(current.name) && current.gameObject.activeInHierarchy)
            {
                return true;
            }

            current = current.parent;
        }

        return false;
    }

    private static bool IsHoverNameRaycast(GameObject gameObject)
    {
        Transform current = gameObject.transform;
        while (current != null)
        {
            if (current.name == HoverNameCanvasName)
            {
                return true;
            }

            current = current.parent;
        }

        return false;
    }

    private void HandleMouseHover(bool previewOnlyForResolution = false)
    {
        // Token cards remain observable while the CPU searches, but gameplay
        // hover handlers must not mutate its target/preview/instruction state.
        bool previewOnly = previewOnlyForResolution || IsGameplayInputBlocked() || GameDebugMonitor.Instance?.IsAIThinking == true;
        bool pointerOverUi = IsPointerOverUi(previewOnlyForResolution);
        bool pointerOverControl = UiRaycastResults.Exists(result => result.gameObject != null
            && result.gameObject.GetComponentInParent<Selectable>()?.isActiveAndEnabled == true);
        if (pointerOverUi && (previewOnlyForResolution || !previewOnly || pointerOverControl)) { ClearHover(); return; }
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (!TryRaycastGameplay(ray, out RaycastHit hover))
        {
            ClearHover();
            return;
        }
        
        var (newHoveredToken, newHoveredHex, isOOBClick) = DetectTokenOrHexClicked(hover);

        if (isOOBClick)
        {
            ClearHover();
            return;
        }

        ApplyHoverTarget(newHoveredToken, newHoveredHex, previewOnly);
    }

    private void ApplyHoverTarget(PlayerToken newHoveredToken, HexCell newHoveredHex, bool previewOnly)
    {
        // Suppress both reach/path previews and token-card/name hover. Do not
        // reinterpret the moving token's intermediate hex as an empty-hex hover.
        if (newHoveredToken != null && newHoveredToken.IsMoving)
        {
            ClearHover();
            return;
        }

        // ✅ Only update hover state when it changes
        if (newHoveredToken != hoveredToken || newHoveredHex != hoveredHex || lastHoverWasPreviewOnly && !previewOnly)
        {
            hoveredToken = newHoveredToken;
            hoveredHex = newHoveredHex;
            // HandleHover(hoveredToken, hoveredHex);
            OnTokenPreviewHover?.Invoke(hoveredToken, hoveredHex);
            if (!previewOnly) OnHover?.Invoke(hoveredToken, hoveredHex);
        }
        lastHoverWasPreviewOnly = previewOnly;
    }

    private void DetectMouseDrag()
    {
        if (Input.GetMouseButtonDown(0))
        {
            mouseDownPosition = Input.mousePosition;
            isDragging = false;
        }
        if (Input.GetMouseButton(0))
        {
            if (!isDragging && Vector3.Distance(mouseDownPosition, Input.mousePosition) > dragThreshold)
            {
                isDragging = true;
            }

            if (isDragging)
            {
                // CameraController polls its own drag/move/zoom inputs each frame.
                // Keep GameInputManager responsible only for classifying click vs drag.
            }
        }
        if (Input.GetMouseButtonUp(0))
        {
            if (!isDragging)
            {
                if (logIsOn) Debug.Log("🖱️ No drag → treat as click.");
                HandleMouseClick();
            }
            else
            {
                if (logIsOn) Debug.Log("🖱️ Drag ended.");
            }
            isDragging = false;
        }
    }

    private void HandleMouseClick()
    {
        if (logIsOn) Debug.Log("HandleMouseClick called!");
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (!TryRaycastGameplay(ray, out RaycastHit click))
        {
            return;
        }
        else
        {
            if (logIsOn) Debug.Log("Raycast was successful");
            var (newClickedToken, newClickedHex, isOOBClick) = DetectTokenOrHexClicked(click);
            if (isOOBClick)
            {
                clickedToken = null;
                clickedHex = null;
                Debug.LogWarning("Out Of Bounds Plane hit, Sending empty Notification");
            }
            else
            {
                if (newClickedToken != null && !newClickedToken.isPlaying)
                {
                    clickedToken = null;
                    clickedHex = null;
                    return;
                }

                if (logIsOn) Debug.Log("Updating Clicked Items");
                // ✅ Only update clicked items when they change
                if (newClickedToken != clickedToken || newClickedHex != clickedHex)
                {
                    clickedToken = newClickedToken;
                    clickedHex = newClickedHex;
                }
            }

            if (TryHandleEmergencyGoalkeeperNomination(clickedToken))
            {
                ClickInputData emergencyClickData = new ClickInputData(clickedToken, clickedHex, isOOBClick);
                GameplayEvent emergencyClickEvent = MatchManager.Instance?.BeginInputClick(emergencyClickData);
                emergencyClickData.Consume(
                    nameof(MatchManager),
                    "emergency_goalkeeper_nomination",
                    "selected");
                MatchManager.Instance?.CompleteInputClick(emergencyClickEvent, emergencyClickData);
                return;
            }

            ClickInputData clickData = new ClickInputData(clickedToken, clickedHex, isOOBClick);
            bool? inputTeam = ResolveInputTeamBeforeDispatch();
            GameplayEvent clickEvent = MatchManager.Instance?.BeginInputClick(clickData);
            currentClick = clickData;
            try
            {
                clickData.expectedByHomeTeam = inputTeam;
                OnPhysicalClickStarting?.Invoke();
                OnClick?.Invoke(clickedToken, clickedHex);  // 📣 Broadcast the click event
            }
            finally
            {
                currentClick = null;
                clickData.SetConsumedTeamIfMissing(inputTeam ?? ResolveInputTeamForConsumer(clickData.consumedBy));
                MatchManager.Instance?.CompleteInputClick(clickEvent, clickData);
                OnPhysicalClickCompleted?.Invoke(clickData);
            }
        }
    }

    public static void ConsumeCurrentClick(
        string consumer,
        string actionName,
        string outcomeName,
        Dictionary<string, string> resultDetails = null,
        GameplayActionPreview preview = null,
        bool? consumedByHomeTeam = null)
    {
        currentClick?.Consume(consumer, actionName, outcomeName, resultDetails, preview, consumedByHomeTeam);
    }

    private bool TryHandleEmergencyGoalkeeperNomination(PlayerToken token)
    {
        MatchManager activeMatchManager = MatchManager.Instance;
        if (activeMatchManager == null || !activeMatchManager.IsEmergencyGoalkeeperNominationRequired)
        {
            return false;
        }

        if (token == null)
        {
            Debug.LogWarning("Select a playing outfield player to nominate as emergency goalkeeper.");
            return true;
        }

        if (!activeMatchManager.NominateEmergencyGoalkeeper(token, out string error))
        {
            Debug.LogWarning(error);
        }

        return true;
    }
    
    private void ClearHover()
    {
        bool hadHover = hoveredToken != null || hoveredHex != null;
        if (hadHover)
        {
            Debug.Log("🏁 Hover cleared.");
        }
        hoveredToken = null;
        hoveredHex = null;
        if (hadHover && !lastHoverWasPreviewOnly) OnHover?.Invoke(null, null);
        HideHoverNameLabel();
    }
    
    private bool TryHandleModalCameraPreset(KeyPressData keyData)
        => IsDiceRollModalVisible && cameraController != null && cameraController.isActiveAndEnabled
            && cameraController.TryHandlePresetKey(keyData);

    private void HandleKeyPresses()
    {
        if (!Input.anyKeyDown) return;
        foreach (KeyCode kcode in Enum.GetValues(typeof(KeyCode)))
        {
            if (!Input.GetKeyDown(kcode)) continue;
            if (IsMouseButtonKeyCode(kcode)) continue;
            if (kcode is
                KeyCode.LeftShift or KeyCode.RightShift or 
                KeyCode.LeftControl or KeyCode.RightControl or 
                KeyCode.LeftAlt or KeyCode.RightAlt or
                KeyCode.LeftCommand or KeyCode.RightCommand
            )
            {
                if (logIsOn) Debug.Log($"🔒 Modifier key ignored: {kcode}");
                continue;
            }
            KeyPressData data = new KeyPressData
            (
                kcode,
                Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
                Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand),
                Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)
            );
            if (logIsOn) Debug.Log($"📢 KeyPress: {data}");
            bool? inputTeam = ResolveInputTeamBeforeDispatch();
            GameplayEvent inputEvent = MatchManager.Instance?.BeginInputKey(data);
            try
            {
                data.expectedByHomeTeam = inputTeam;
                if (RoomInputOwnership.IntroActive || RoomMatchIntro.Instance?.IsConsumingSkipRelease == true) RoomInputOwnership.ConsumeKey(data, true, InspectionHoverToken);
                else if (!CoinTossPanelController.ConsumeRoomKey(data) && !TryHandleModalCameraPreset(data) && !HeaderChallengePanelController.ConsumeKey(data) && !StoppageActionsPanelController.ConsumeKey(data) && !DuelResolutionPanelController.ConsumeKey(data)
                    && !RoomInputOwnership.ConsumeKey(data, true, InspectionHoverToken)) OnKeyPress?.Invoke(data);
            }
            finally
            {
                data.SetConsumedTeamIfMissing(inputTeam ?? ResolveInputTeamForConsumer(data.consumedBy));
                MatchManager.Instance?.CompleteInputKey(inputEvent, data);
                OnPhysicalKeyPressCompleted?.Invoke(data);
            }
            break; // Stop after first match
        }
    }

    private bool? ResolveInputTeamForConsumer(string consumer)
    {
        if (string.IsNullOrWhiteSpace(consumer))
        {
            return null;
        }

        return consumer switch
        {
            nameof(GroundBallManager) => groundBallManager != null ? groundBallManager.IsInstructionExpectingHomeTeam() : null,
            nameof(FirstTimePassManager) => firstTimePassManager != null ? firstTimePassManager.IsInstructionExpectingHomeTeam() : null,
            nameof(LongBallManager) => longBallManager != null ? longBallManager.IsInstructionExpectingHomeTeam() : null,
            nameof(HighPassManager) => highPassManager != null ? highPassManager.IsInstructionExpectingHomeTeam() : null,
            nameof(MovementPhaseManager) => movementPhaseManager != null ? movementPhaseManager.IsInstructionExpectingHomeTeam() : null,
            nameof(LooseBallManager) => looseBallManager != null ? looseBallManager.IsInstructionExpectingHomeTeam() : null,
            nameof(HeaderManager) => headerManager != null ? headerManager.IsInstructionExpectingHomeTeam() : null,
            nameof(FreeKickManager) => freeKickManager != null ? freeKickManager.IsInstructionExpectingHomeTeam() : null,
            nameof(ShotManager) => shotManager != null ? shotManager.IsInstructionExpectingHomeTeam() : null,
            nameof(FinalThirdManager) => finalThirdManager != null ? finalThirdManager.IsInstructionExpectingHomeTeam() : null,
            nameof(KickoffManager) => kickoffManager != null ? kickoffManager.IsInstructionExpectingHomeTeam() : null,
            nameof(GoalKeeperManager) => goalKeeperManager != null ? goalKeeperManager.IsInstructionExpectingHomeTeam() : null,
            nameof(ThrowInManager) => FindAnyObjectByType<ThrowInManager>()?.IsInstructionExpectingHomeTeam(),
            nameof(PenaltyKickManager) => FindAnyObjectByType<PenaltyKickManager>()?.IsInstructionExpectingHomeTeam(),
            nameof(GoalFlowManager) => FindAnyObjectByType<GoalFlowManager>()?.IsInstructionExpectingHomeTeam(),
            nameof(MatchManager) => matchManager != null ? matchManager.IsInstructionExpectingHomeTeam() : null,
            _ => null
        };
    }

    private static bool IsMouseButtonKeyCode(KeyCode key)
    {
        return key is KeyCode.Mouse0
            or KeyCode.Mouse1
            or KeyCode.Mouse2
            or KeyCode.Mouse3
            or KeyCode.Mouse4
            or KeyCode.Mouse5
            or KeyCode.Mouse6;
    }

    private void HandleHexClick(HexCell hex)
    {
        if (MatchManager.Instance.currentState == MatchManager.GameState.QuickThrow)
        {
            groundBallManager.HandleGroundBallPath(hex, true); // QuickThrow
        }
        else if (ball.IsBallSelected() && MatchManager.Instance.currentState == MatchManager.GameState.GoalKick)
        {
            highPassManager.HandleHighPassProcess(hex, true);
        }
    }

    private static bool TryRaycastGameplay(Ray ray, out RaycastHit gameplayHit)
    {
        int hitCount = Physics.RaycastNonAlloc(ray, GameplayRaycastHits, Mathf.Infinity);
        if (hitCount <= 0)
        {
            gameplayHit = default;
            return false;
        }

        Array.Sort(GameplayRaycastHits, 0, hitCount, RaycastHitDistanceComparer.Instance);
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = GameplayRaycastHits[i];
            if (hit.collider == null)
            {
                continue;
            }

            if (IsPitchVisualRaycast(hit.collider.gameObject))
            {
                continue;
            }

            gameplayHit = hit;
            return true;
        }

        gameplayHit = default;
        return false;
    }

    private static bool IsPitchVisualRaycast(GameObject hitObject)
    {
        Transform current = hitObject != null ? hitObject.transform : null;
        while (current != null)
        {
            if (current.name == "PitchMarkings"
                || current.name == "PitchDots"
                || current.name == "GoalNets"
                || current.name == "PitchActionLabels"
                || current.gameObject.layer == LayerMask.NameToLayer("Ignore Raycast"))
            {
                return true;
            }

            current = current.parent;
        }

        return false;
    }

    private sealed class RaycastHitDistanceComparer : IComparer<RaycastHit>
    {
        public static readonly RaycastHitDistanceComparer Instance = new();

        public int Compare(RaycastHit x, RaycastHit y)
        {
            return x.distance.CompareTo(y.distance);
        }
    }
    
    public (PlayerToken inferredTokenFromClick, HexCell inferredHexCellFromClick, bool isOutOfBoundsClick) DetectTokenOrHexClicked(RaycastHit hit)
    {
        // Scene-owned blockers explicitly mark out-of-bounds click catchers.
        if (hit.collider.GetComponentInParent<OutOfBoundsClickBlocker>() != null)
        {
            if (logIsOn) Debug.Log($"🚫 Clicked on {hit.collider.name} - Out of Bounds area.");
            return (null, null, true);  // ✅ Indicate this was an OOB click
        }
        Ball clickedBall = hit.collider.GetComponent<Ball>();
        HexCell clickedBallHex = null;
        PlayerToken clickedBallToken = null;
        if (clickedBall != null)
        {
            clickedBallHex = clickedBall.GetCurrentHex(); 
            clickedBallToken = clickedBallHex?.GetOccupyingToken();
            if (logIsOn)
            {
                if (clickedBallToken != null) {Debug.Log($"Raycast hit the Ball, and {clickedBallToken.name} controls it, on {clickedBallHex.name}");}
                else {Debug.Log($"Raycast hit the Ball, on {clickedBallHex?.name ?? "no hex"}");}
            }
        }
        PlayerToken clickedToken = hit.collider.GetComponent<PlayerToken>();
        HexCell clickedTokenHex = null;
        if (clickedToken != null)
        {
            clickedTokenHex = clickedToken.GetCurrentHex();
            if (logIsOn) Debug.Log($"Raycast hit {clickedToken.name} on {clickedTokenHex?.name ?? "no hex"}.");
        }
        HexCell clickedHex = hit.collider.GetComponent<HexCell>();
        PlayerToken tokenOnClickedHex = null;
        if (clickedHex != null)
        {
            tokenOnClickedHex = clickedHex.GetOccupyingToken();
            if (logIsOn)
            {
                if (tokenOnClickedHex != null)
                {
                    Debug.Log($"Raycast hit {clickedHex.name}, where {tokenOnClickedHex.name} is on");
                }
                else 
                {
                    Debug.Log($"Raycast hit {clickedHex.name}, which is not occupied ");
                }
            }
        }
        PlayerToken inferredToken = clickedBallToken ?? clickedToken ?? tokenOnClickedHex ?? null;
        HexCell inferredHexCell = clickedBallHex ?? clickedTokenHex ?? clickedHex ?? null;
        if (logIsOn)
        {
            Debug.Log($"Inferred Clicked Token: {inferredToken?.name}");
            Debug.Log($"Inferred Clicked Hex: {inferredHexCell?.name ?? "none"}");
        }
        return (inferredToken, inferredHexCell, false);      
    }

    private void UpdateHoverNameLabel()
    {
        if (EndGamePanelManager.IsVisible)
        {
            HideHoverNameLabel();
            return;
        }
        PlayerToken localToken = lineupHoverToken != null ? lineupHoverToken : hoveredToken;
        PlayerToken remoteToken = peerHoverToken != localToken ? peerHoverToken : null;
        var referee = MainRefereeToken.Instance;
        string refereeName = null;
        bool refereeHovered = localToken == null && !RoomInputOwnership.BlocksHover
            && referee != null && referee.IsHovered(Input.mousePosition)
            && RefereePreviewPanel.TryReadReferee(MatchManager.Instance?.gameData?.gameSettings?.referee,
                out refereeName, out _, out _);
        if (localToken == null && remoteToken == null && !refereeHovered)
        {
            HideHoverNameLabel();
            return;
        }

        if (hoverNameLabel == null || hoverNameCanvas == null || hoverNameRect == null)
        {
            return;
        }

        hoverNameCanvas.gameObject.SetActive(true);
        Camera activeCamera = Camera.main;
        UpdateHoverName(hoverNameLabel, hoverNameRect, localToken, activeCamera,
            refereeHovered ? referee.TokenRenderer : null, refereeName);
        if (peerHoverNameLabel != null)
            UpdateHoverName(peerHoverNameLabel, peerHoverNameLabel.rectTransform, remoteToken, activeCamera);
    }

    private void UpdateHoverName(TextMeshProUGUI label, RectTransform rect, PlayerToken token, Camera camera,
        Renderer officialRenderer = null, string officialName = null)
    {
        Vector3 screenPoint = default;
        float tokenWidth = 0f, tokenHeight = 0f;
        Transform anchor = token != null ? token.transform : officialRenderer?.transform;
        Renderer renderer = token != null ? token.GetComponent<Renderer>() : officialRenderer;
        bool visible = TryGetHoverNameScreenMetrics(camera, anchor, renderer, out screenPoint, out tokenWidth, out tokenHeight);
        label.gameObject.SetActive(visible);
        if (!visible) return;

        label.text = token != null ? token.playerName : officialName;
        label.color = GetHoverNameLabelColor(token);
        float fontSize = Mathf.Clamp(tokenHeight * hoverNameFontToTokenHeightRatio, hoverNameMinFontSize, hoverNameMaxFontSize) * hoverNameScale;
        label.fontSize = fontSize;
        Vector2 preferredSize = label.GetPreferredValues(label.text);
        float width = Mathf.Max(hoverNameMinWidthPixels, preferredSize.x + hoverNameHorizontalPaddingPixels, tokenWidth * hoverNameWidthToTokenRatio);
        float height = Mathf.Max(preferredSize.y + hoverNameVerticalPaddingPixels, fontSize * hoverNameHeightToFontRatio);
        rect.sizeDelta = new Vector2(width, height);
        float offset = Mathf.Max(hoverNameMinOffsetPixels, tokenHeight * hoverNameOffsetToTokenHeightRatio);
        rect.position = screenPoint + new Vector3(0f, offset, 0f);
    }

    private void HideHoverNameLabel()
    {
        if (hoverNameCanvas != null)
        {
            hoverNameCanvas.gameObject.SetActive(false);
        }
    }

    private static Color GetHoverNameLabelColor(PlayerToken token)
    {
        if (token == null)
        {
            return HoverNameDefaultColor;
        }

        if (token.isInjured)
        {
            return HoverNameInjuredColor;
        }

        if (token.isBooked)
        {
            return HoverNameBookedColor;
        }

        return HoverNameDefaultColor;
    }

    private static bool TryGetHoverNameScreenMetrics(
        Camera activeCamera,
        Transform anchor,
        Renderer tokenRenderer,
        out Vector3 screenPoint,
        out float tokenScreenWidth,
        out float tokenScreenHeight)
    {
        screenPoint = Vector3.zero;
        tokenScreenWidth = 0f;
        tokenScreenHeight = 0f;

        if (activeCamera == null || anchor == null)
        {
            return false;
        }

        if (tokenRenderer != null)
        {
            Bounds bounds = tokenRenderer.bounds;
            Vector3[] corners =
            {
                new(bounds.min.x, bounds.min.y, bounds.min.z),
                new(bounds.min.x, bounds.min.y, bounds.max.z),
                new(bounds.min.x, bounds.max.y, bounds.min.z),
                new(bounds.min.x, bounds.max.y, bounds.max.z),
                new(bounds.max.x, bounds.min.y, bounds.min.z),
                new(bounds.max.x, bounds.min.y, bounds.max.z),
                new(bounds.max.x, bounds.max.y, bounds.min.z),
                new(bounds.max.x, bounds.max.y, bounds.max.z),
            };

            bool foundVisiblePoint = false;
            float minX = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity;
            float maxY = float.NegativeInfinity;

            foreach (Vector3 corner in corners)
            {
                Vector3 projectedCorner = activeCamera.WorldToScreenPoint(corner);
                if (projectedCorner.z <= 0f)
                {
                    continue;
                }

                foundVisiblePoint = true;
                minX = Mathf.Min(minX, projectedCorner.x);
                maxX = Mathf.Max(maxX, projectedCorner.x);
                minY = Mathf.Min(minY, projectedCorner.y);
                maxY = Mathf.Max(maxY, projectedCorner.y);
            }

            if (foundVisiblePoint)
            {
                tokenScreenWidth = Mathf.Max(1f, maxX - minX);
                tokenScreenHeight = Mathf.Max(1f, maxY - minY);
                screenPoint = new Vector3((minX + maxX) * 0.5f, maxY, 0f);
                return true;
            }
        }

        Vector3 fallbackPoint = activeCamera.WorldToScreenPoint(anchor.position + Vector3.up);
        if (fallbackPoint.z <= 0f)
        {
            return false;
        }

        screenPoint = fallbackPoint;
        tokenScreenWidth = 32f;
        tokenScreenHeight = 32f;
        return true;
    }

    public void SimulateClickAt(Vector2Int hexCoords)
    {
        if (IsGameplayInputBlocked() && !IsEmergencyGoalkeeperNominationInputActive())
        {
            return;
        }

        Vector3Int coords = new Vector3Int(hexCoords.x, 0, hexCoords.y);
        HexCell hex = hexGrid.GetHexCellAt(coords);
        if (hex == null)
        {
            Debug.LogWarning($"No HexCell found at {coords}");
            return;
        }

        PlayerToken token = hex.GetOccupyingToken();
        DispatchSyntheticClick(token, hex, "🧪 Simulated");
    }

    public bool TryExecuteSyntheticTokenClick(PlayerToken token, string source, out string error)
    {
        error = string.Empty;
        if (token == null)
        {
            error = "Token candidate is null.";
            return false;
        }

        if (!token.isPlaying)
        {
            error = $"Token {token.name} is not playing.";
            return false;
        }

        HexCell hex = token.GetCurrentHex();
        if (hex == null)
        {
            error = $"Token {token.name} has no current hex.";
            return false;
        }

        if (IsGameplayInputBlocked() && !IsEmergencyGoalkeeperNominationInputActive())
        {
            error = "Gameplay input is blocked.";
            return false;
        }

        bool consumed = DispatchSyntheticClick(token, hex, source);
        if (!consumed) error = "The active gameplay manager did not accept the token click.";
        return consumed;
    }

    public bool TryExecuteSyntheticHexClick(HexCell hex, string source, out string error)
    {
        error = string.Empty;
        if (hex == null)
        {
            error = "Hex candidate is null.";
            return false;
        }

        if (IsGameplayInputBlocked() && !IsEmergencyGoalkeeperNominationInputActive())
        {
            error = "Gameplay input is blocked.";
            return false;
        }

        bool consumed = DispatchSyntheticClick(hex.GetOccupyingToken(), hex, source);
        if (!consumed) error = "The active gameplay manager did not accept the hex click.";
        return consumed;
    }

    private bool DispatchSyntheticClick(PlayerToken token, HexCell hex, string source, bool guided = false)
    {
        if (TutorialRoom.Active != null && !guided) return false;
        if (IsDiceRollModalVisible) return false;
        if (IsGameplayInputBlocked()) return false;
        bool? inputTeam = ResolveInputTeamBeforeDispatch();
        Vector3Int coords = hex != null ? hex.coordinates : default;
        Debug.Log($"{source} click -> hex: {(hex != null ? hex.name : "None")} @ {coords}, token: {(token != null ? token.name : "None")}");
        if (TryHandleEmergencyGoalkeeperNomination(token))
        {
            return true;
        }

        ClickInputData clickData = new ClickInputData(token, hex, isOutOfBounds: false);
        GameplayEvent clickEvent = MatchManager.Instance?.BeginInputClick(clickData);
        currentClick = clickData;
        try
        {
            clickData.expectedByHomeTeam = inputTeam;
            OnClick?.Invoke(token, hex);
        }
        finally
        {
            currentClick = null;
            clickData.SetConsumedTeamIfMissing(inputTeam ?? ResolveInputTeamForConsumer(clickData.consumedBy));
            MatchManager.Instance?.CompleteInputClick(clickEvent, clickData);
        }
        return WasSyntheticClickAccepted(clickData);
    }

    private static bool WasSyntheticClickAccepted(ClickInputData input)
    {
        // A manager can consume a click to explain why its target is invalid.
        // That must not be recorded as successful automated execution.
        return input != null && input.isConsumed && input.outcome is not
            ("invalid_target" or "out_of_bounds" or "ignored" or "rejected" or "blocked");
    }

    public void SimulateKeyDataPress(KeyCode key, bool shift = false, bool ctrl = false, bool alt = false)
    {
        if (IsGameplayInputBlocked())
        {
            return;
        }

        var keyData = new KeyPressData(key,shift,ctrl,alt);
        DispatchSyntheticKeyPress(keyData, "🧪 Simulated");
    }

    public bool TryExecuteSyntheticKeyPress(string keyName, string source, out string error)
    {
        error = string.Empty;
        if (!TryParseSyntheticKeyCode(keyName, out KeyCode keyCode))
        {
            error = $"Unknown key candidate: {keyName}";
            return false;
        }

        if (IsGameplayInputBlocked())
        {
            error = "Gameplay input is blocked.";
            return false;
        }

        bool consumed = DispatchSyntheticKeyPress(new KeyPressData(keyCode, shift: false, ctrl: false, alt: false), source);
        if (!consumed) error = "No gameplay manager consumed the key press.";
        return consumed;
    }

    private bool DispatchSyntheticKeyPress(KeyPressData keyData, string source, bool guided = false)
    {
        if (TutorialRoom.Active != null && !guided) return false;
        if (IsGameplayInputBlocked()) return false;
        bool? inputTeam = ResolveInputTeamBeforeDispatch();
        Debug.Log($"{source} key press -> {FormatKeyChord(keyData)}");
        GameplayEvent inputEvent = MatchManager.Instance?.BeginInputKey(keyData);
        try
        {
            keyData.expectedByHomeTeam = inputTeam;
            if (!CoinTossPanelController.ConsumeRoomKey(keyData) && !TryHandleModalCameraPreset(keyData) && !HeaderChallengePanelController.ConsumeKey(keyData) && !StoppageActionsPanelController.ConsumeKey(keyData) && !DuelResolutionPanelController.ConsumeKey(keyData)
                && !RoomInputOwnership.ConsumeKey(keyData, false, InspectionHoverToken)) OnKeyPress?.Invoke(keyData);
        }
        finally
        {
            keyData.SetConsumedTeamIfMissing(inputTeam ?? ResolveInputTeamForConsumer(keyData.consumedBy));
            MatchManager.Instance?.CompleteInputKey(inputEvent, keyData);
        }
        return keyData.isConsumed;
    }

    private static bool? ResolveInputTeamBeforeDispatch()
    {
        if (CoinTossPanelController.IsRoomVisible) return CoinTossPanelController.RoomInputIsHome;
        string team = GameDebugMonitor.Instance?.GetCurrentInstructionSnapshotForLog()?.expectedTeam;
        return team == "Home" ? true : team == "Away" ? false : null;
    }

    private static bool TryParseSyntheticKeyCode(string keyName, out KeyCode keyCode)
    {
        keyCode = KeyCode.None;
        if (string.IsNullOrWhiteSpace(keyName))
        {
            return false;
        }

        string normalized = keyName.Trim();
        if (normalized.StartsWith("KeyCode.", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized.Substring("KeyCode.".Length);
        }

        switch (normalized.ToLowerInvariant())
        {
            case "enter":
            case "return":
                keyCode = KeyCode.Return;
                return true;
            case "space":
            case "spacebar":
                keyCode = KeyCode.Space;
                return true;
            case "esc":
                keyCode = KeyCode.Escape;
                return true;
        }

        if (normalized.Length == 1)
        {
            char character = normalized[0];
            if (char.IsLetter(character))
            {
                return Enum.TryParse(char.ToUpperInvariant(character).ToString(), out keyCode);
            }

            if (char.IsDigit(character))
            {
                return Enum.TryParse($"Alpha{character}", out keyCode);
            }
        }

        return Enum.TryParse(normalized, ignoreCase: true, out keyCode);
    }

    public IEnumerator DelayedClick(Vector2Int pos, float delay)
    {
        Debug.Log($"🧪 Queue click after {delay:0.00}s -> ({pos.x}, {pos.y})");
        yield return new WaitForSeconds(delay);
        SimulateClickAt(pos);
    }

    public IEnumerator DelayedKeyDataPress(KeyCode key, float delay, bool shift = false, bool ctrl = false, bool alt = false)
    {
        Debug.Log($"🧪 Queue key press after {delay:0.00}s -> {FormatKeyChord(new KeyPressData(key, shift, ctrl, alt))}");
        yield return new WaitForSeconds(delay);
        SimulateKeyDataPress(key);
    }

    private static string FormatKeyChord(KeyPressData keyData)
    {
        if (keyData == null)
        {
            return "None";
        }

        StringBuilder builder = new();
        if (keyData.ctrl) builder.Append("Ctrl+");
        if (keyData.alt) builder.Append("Alt+");
        if (keyData.shift) builder.Append("Shift+");
        builder.Append(keyData.key);
        return builder.ToString();
    }

    private static bool IsGameplayInputBlocked()
    {
        if (CounterAttack.Online.OnlineRoomSession.IsGuest) return true;
        return (MatchManager.Instance != null && MatchManager.Instance.IsGameplayInputBlocked)
            || IsModalUiActive()
            || PenaltyShootoutOrderPanelController.IsAnyPanelActive;
    }

    private static bool IsEmergencyGoalkeeperNominationInputActive()
    {
        return MatchManager.Instance != null && MatchManager.Instance.IsEmergencyGoalkeeperNominationRequired;
    }

    public string GetDebugStatus()
    {
        StringBuilder sb = new();
        sb.Append("GIM: ");

        if (clickedToken != null) sb.Append($"clickedToken: {clickedToken.name}, ");
        if (clickedHex != null) sb.Append($"clickedHex: {clickedHex.name}, ");
        if (hoveredToken != null) sb.Append($"hoveredToken: {hoveredToken.name}, ");
        if (hoveredHex != null) sb.Append($"hoveredHex: {hoveredHex.name}, ");

        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2; // Trim trailing comma
        return sb.ToString();
    }
}
