using System;
using System.Collections;
using System.Linq;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class TutorialRoom : MonoBehaviour, IPointerClickHandler
{
    private sealed class Step
    {
        public int id, x, z, face, seconds, moveX, moveZ;
        public int? ballX, ballZ;
        public string mover;
        public string kind, team, text, state, outcome, key, context, actor, token, name;
        public bool jackpot;
        public bool Next => team == "Away" || kind == "Coaching";
        public KeyCode Key => key == "Enter" ? KeyCode.Return : Enum.Parse<KeyCode>(key);
    }

    public TextAsset script;
    public RectTransform panel, marker;
    public TMP_Text heading, instruction, pauseLabel;
    public Button next, pause, exit;
    public static TutorialRoom Active { get; private set; }
    public bool Ready { get; private set; }
    public string Error { get; private set; }
    public int EventId => Current?.id ?? 0;
    public int Index { get; private set; }
    public bool Finished { get; private set; }
    private Step[] steps;
    private Step Current => steps != null && Index < steps.Length ? steps[Index] : null;
    private GameInputManager input;
    private MatchManager match;
    private HexCell target;
    private PlayerToken token;
    private bool celebrated, paused, navigation;
    private float scale, unlock;
    private EventSystem system;

    internal void Bind(GameInputManager manager)
    {
        Active = this;
        input = manager;
        system = EventSystem.current;
        if (system != null)
        {
            navigation = system.sendNavigationEvents;
            system.sendNavigationEvents = false;
            system.SetSelectedGameObject(null);
        }
        next.onClick.AddListener(Next);
        pause.onClick.AddListener(TogglePause);
        exit.onClick.AddListener(Leave);
        marker.gameObject.SetActive(false);
        next.gameObject.SetActive(false);
        panel.gameObject.SetActive(false);
        steps = JsonConvert.DeserializeObject<Step[]>(script.text);
        StartCoroutine(Begin());
    }

    private IEnumerator Begin()
    {
        float limit = Time.realtimeSinceStartup + 90;
        while (true)
        {
            match = MatchManager.Instance;
            if (match != null && match.ShouldRecordGameplayEvents && !RoomLoadingScreen.IsVisible
                && match.playerTokenManager != null && match.playerTokenManager.allTokens.Count(t => t.IsCurrentPlayingToken) >= 22
                && match.hexGrid.IsGridInitialized()) break;
            if (Time.realtimeSinceStartup > limit) { Fail("Room did not finish loading."); yield break; }
            yield return null;
        }
        foreach (var row in steps.Where(s => s.token != null))
        {
            var player = match.playerTokenManager.allTokens.FirstOrDefault(t => Identity(t) == row.token);
            if (player == null || player.playerName != row.name)
            {
                Fail($"Expected {row.token} {row.name} for event {row.id}, found {player?.playerName}.");
                yield break;
            }
        }
        Show();
    }

    private static string Identity(PlayerToken t) => t == null ? null :
        (t.isHomeTeam ? "Home:" : "Away:") + t.jerseyNumber;

    private void Show()
    {
        var row = Current;
        if (row == null) { Finished = true; Leave(); return; }
        token = null;
        target = null;
        if (row.kind is "Hex" or "Token")
        {
            target = match.hexGrid.GetHexCellAt(new Vector3Int(row.x, 0, row.z));
            token = target?.GetOccupyingToken();
            if (target == null || Identity(token) != row.token)
            {
                Fail($"Expected {row.token ?? "empty hex"} at ({row.x}, {row.z}), found {Identity(token) ?? "empty hex"}.");
                return;
            }
        }
        match.SetTutorialClock(row.seconds);
        panel.gameObject.SetActive(true);
        var label = row.kind == "Coaching" ? "FULL TIME" : row.Next ? "OPPONENT" : "YOUR MOVE";
        heading.text = $"{label}   /   {Index + 1} OF {steps.Length}";
        int cue = row.text.LastIndexOf('[');
        instruction.text = row.text.Insert(cue, "<color=#FFDF75>") + "</color>";
        next.gameObject.SetActive(row.Next);
        next.interactable = false;
        unlock = Time.unscaledTime + 0.32f;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) TogglePause();
        if (paused || Error != null || !panel.gameObject.activeSelf || Finished) return;
        if (!Ready && Time.unscaledTime >= unlock && !Input.GetMouseButton(0))
        {
            Ready = true;
            next.interactable = Current.Next;
        }
        if (!Ready || Current.Next || Current.kind != "Key") return;
        if (Input.GetKeyDown(Current.Key))
            TryKey(Current.Key, Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)
                || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)
                || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)
                || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand));
    }

    private void LateUpdate()
    {
        bool point = !paused && Error == null && target != null && Current?.Next == false && panel.gameObject.activeSelf;
        marker.gameObject.SetActive(point);
        bool bottom = false;
        if (point)
        {
            var screen = Camera.main.WorldToScreenPoint(target.GetHexCenter());
            marker.position = new Vector3(screen.x, screen.y, 0);
            marker.localScale = Vector3.one * (1 + 0.08f * Mathf.Sin(Time.unscaledTime * 5));
            bottom = screen.y > Camera.main.pixelHeight * 0.72f;
        }
        float edge = bottom ? 0 : 1;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, edge);
        panel.anchoredPosition = new Vector2(0, bottom ? 16 : -16);
    }

    public void OnPointerClick(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || !Ready || paused || Current.Next
            || target == null || RectTransformUtility.RectangleContainsScreenPoint(panel, data.position)) return;
        if (token != null)
        {
            input.TutorialPointer(data.position);
            return;
        }

        // Near the touchline a foreground collider can hide the intended tile.
        // Intersect the actual six edges on the pitch, never the larger marker.
        var ray = Camera.main.ScreenPointToRay(data.position);
        var plane = new Plane(Vector3.up, target.GetHexCenter());
        if (!plane.Raycast(ray, out float distance)) return;
        var point = ray.GetPoint(distance);
        var corners = target.GetHexCorners();
        for (int i = 0; i < corners.Length; i++)
        {
            var edge = corners[(i + 1) % corners.Length] - corners[i];
            var inside = Vector3.Cross(edge, target.GetHexCenter() - corners[i]).y;
            if (inside * Vector3.Cross(edge, point - corners[i]).y < 0) return;
        }
        TryClick(target.GetOccupyingToken(), target);
    }

    public void TryKey(KeyCode key, bool modified)
    {
        if (Ready && !paused && !modified && !Current.Next && Current.kind == "Key" && key == Current.Key)
            Submit();
    }

    public void TryClick(PlayerToken clicked, HexCell hex)
    {
        if (Ready && !paused && !Current.Next && target != null && target == hex && token == clicked)
            Submit();
    }

    private void Next()
    {
        if (Ready && !paused && Current.Next) Submit();
    }

    private void Submit()
    {
        Ready = false;
        next.interactable = false;
        panel.gameObject.SetActive(false);
        marker.gameObject.SetActive(false);
        var row = Current;
        if (row.kind == "Coaching") { Advance(); return; }
        int start = match.gameData.events.Count;
        bool accepted = row.kind == "Key" ? input.TutorialKey(row.Key, row.face, row.jackpot)
            : input.TutorialClick(token, target);
        if (!accepted && row.outcome != "dispatched") { Fail("Gameplay rejected the input."); return; }
        StartCoroutine(WaitForCompletion(row, start));
    }

    private bool Accepted(Step row)
    {
        if (row.outcome != "dispatched") return true;
        if (row.id < 91 && row.kind == "Token") return match.kickoffManager.selectedToken == token;
        return row.id switch
        {
            221 or 222 => input.firstTimePassManager.currentTargetHex == target,
            228 or 235 => input.firstTimePassManager.selectedToken == token,
            493 or 494 => input.headerManager.defenderWillJump.Contains(token),
            604 or 700 => input.shotManager.targetHex == target && input.shotManager.isWaitingForShotRoll,
            _ => true // Verified by a move or a state transition below.
        };
    }

    private IEnumerator WaitForCompletion(Step row, int start)
    {
        var history = match.gameData.events;
        float limit = Time.time + 60;
        var following = steps[Index + 1];
        bool moved = row.mover == null, rolled = row.face == 0, ballMoved = !row.ballX.HasValue;
        int cursor = start;
        do
        {
            yield return null;
            while (cursor < history.Count)
            {
                var ev = history[cursor++];
                if (ev.kind == "dice.roll")
                {
                    if (rolled || ev.dice.roll != row.face || ev.dice.context != row.context ||
                        ev.dice.isJackpot != row.jackpot || ev.actorTokenKey != row.actor)
                    { Fail($"Unexpected roll: {ev.actorTokenKey} {ev.dice.context} {ev.dice.roll}."); yield break; }
                    rolled = true;
                }
                if (ev.kind == "token.move" && row.mover == ev.actorTokenKey && row.mover != null)
                    moved = ev.targetHex?.x == row.moveX && ev.targetHex.z == row.moveZ;
                if (ev.kind == "ball.move" && row.ballX.HasValue)
                    ballMoved = ev.targetHex?.x == row.ballX && ev.targetHex.z == row.ballZ;
            }
            if (Time.time > limit)
            {
                Fail($"Waiting for {following.state ?? "celebration"} in {match.currentState}. Move {moved}, ball {ballMoved}, roll {rolled}.");
                yield break;
            }
            if (paused || !Accepted(row) || !moved || !rolled || !ballMoved) continue;
            if (following.kind == "Coaching")
            {
                if (!celebrated) continue;
                if (match.homeScorers.Count != 1 || match.awayScorers.Count != 0)
                { Fail("Expected a 1–0 Home win."); yield break; }
            }
            else if (match.currentState.ToString() != following.state || match.ball.isMoving
                || match.kickoffManager.IsWaitingForMovementToComplete() || !PromptAvailable(following)
                || MovementPending(following) || input.shotManager.IsMovingSnapshotBlocker
                || HeaderChallengePanelController.IsHoldingContinuation || DuelResolutionPanelController.IsHoldingContinuation
                || StoppageActionsPanelController.IsHoldingContinuation) continue;
            Advance();
            yield break;
        } while (true);
    }

    private bool MovementPending(Step following)
    {
        // Entering the box suspends the dribbler's move until the keeper responds.
        if (following.id == 587)
        {
            var keeper = input.goalKeeperManager;
            var destination = match.hexGrid.GetHexCellAt(new Vector3Int(following.x, 0, following.z));
            return !keeper.isActivated || keeper.IsResolvingMove
                || !match.hexGrid.highlightedHexes.Contains(destination);
        }
        return input.movementPhaseManager.isPlayerMoving || match.playerTokenManager.allTokens.Any(t => t.IsMoving);
    }

    private bool PromptAvailable(Step row) => row.id switch
    {
        593 or 689 => input.movementPhaseManager.isWaitingForSnapshotDecision,
        597 or 693 => input.shotManager.isWaitingforBlockerSelection,
        604 or 700 => input.shotManager.isWaitingForTargetSelection,
        606 or 702 => input.shotManager.isWaitingForShotRoll,
        610 or 706 => input.shotManager.isWaitingForGKDiceRoll,
        619 => input.looseBallManager.isWaitingForDirectionRoll,
        621 => input.looseBallManager.isWaitingForDistanceRoll,
        325 or 351 => input.movementPhaseManager.isWaitingForReposition,
        515 => input.headerManager.isWaitingForHeaderTargetSelection,
        _ => true
    };

    private void Advance()
    {
        Index++;
        Show();
    }

    internal void CelebrationFinished() => celebrated = true;

    private void Fail(string reason)
    {
        Error = $"Tutorial event {EventId}: {reason}";
        Debug.LogError(Error);
        Ready = false;
        panel.gameObject.SetActive(true);
        next.gameObject.SetActive(false);
        heading.text = "TUTORIAL STOPPED";
        instruction.text = Error;
    }

    private void TogglePause()
    {
        if (paused) Time.timeScale = scale;
        else { scale = Time.timeScale; Time.timeScale = 0; }
        paused = !paused;
        pauseLabel.text = paused ? "Resume" : "Pause";
        next.interactable = Ready && !paused;
    }

    private void Leave()
    {
        Ready = false;
        if (paused) TogglePause();
        SceneManager.LoadScene("MainMenu");
    }

    private void OnDestroy()
    {
        if (Active != this) return;
        if (system != null) system.sendNavigationEvents = navigation;
        if (paused) Time.timeScale = scale;
        Active = null;
    }
}
