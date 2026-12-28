using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

/// <summary>
/// Writes a match against The Gaffer to disk while it is played, for the page of Documentation/Setup/LiveMatch: every move of
/// both sides, and what The Gaffer weighed before each of its own. It only looks. Nothing in the match waits for it.
/// </summary>
public sealed class LiveMatchFeed : MonoBehaviour
{
    private const float WriteEverySeconds = .5f;
    private static readonly JsonSerializerSettings Short = new() { NullValueHandling = NullValueHandling.Ignore };

    /// <summary>One folder per match. A saved match that is loaded again starts a new one.</summary>
    public static string Root { get => root ?? Path.Combine(Application.persistentDataPath, "LiveMatch"); set => root = value; }
    private static string root;

    private MatchManager match;
    private RoomDecisionManager decisions;
    private CpuMatchRecording recording;
    private List<RoomActionCandidate> open;
    private int written, playersWritten;
    private double seconds;
    private float nextWrite;
    private bool closed;

    public string Folder { get; private set; }

    public static LiveMatchFeed Begin(MatchManager match, RoomDecisionManager decisions)
    {
        var feed = new GameObject("Live Match Feed").AddComponent<LiveMatchFeed>();
        feed.match = match;
        feed.decisions = decisions;
        var settings = match.gameData.gameSettings;
        string Manager(string team) => AIManager.IsGaffer(settings, team) ? AIManager.GafferPersona
            : AIManager.ResolveRoomPersona(settings, team) == AIManager.RoomPersona.AskHuman ? "Human" : "Ultra Hard";
        feed.recording = new CpuMatchRecording
        {
            homeTeam = settings.homeTeamName, awayTeam = settings.awayTeamName, homeManager = Manager("Home"), awayManager = Manager("Away"),
            gameVersion = Application.version, halfMinutes = settings.halfDuration, halves = settings.numberOfHalfs
        };
        feed.Folder = Path.Combine(Root, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        feed.recording.Listen();
        GameInputManager.OnPhysicalClickStarting += feed.OnClickStarting;
        GameInputManager.OnPhysicalClickCompleted += feed.OnClick;
        GameInputManager.OnPhysicalKeyPressCompleted += feed.OnKey;
        RoomDecisionManager.AutomatedDecisionExecuting += feed.OnDecision;
        Application.logMessageReceived += feed.OnLog;
        return feed;
    }

    private void OnDestroy()
    {
        recording?.StopListening();
        GameInputManager.OnPhysicalClickStarting -= OnClickStarting;
        GameInputManager.OnPhysicalClickCompleted -= OnClick;
        GameInputManager.OnPhysicalKeyPressCompleted -= OnKey;
        RoomDecisionManager.AutomatedDecisionExecuting -= OnDecision;
        Application.logMessageReceived -= OnLog;
        closed = true;
        if (recording != null) Write();
    }

    private void LateUpdate()
    {
        if (recording == null || match == null || match.ball == null || match.playerTokenManager == null) return;
        seconds += GameClock.DeltaTime;
        recording.Look(match, seconds);
        recording.finished = match.OnlineMatchComplete;
        if (Time.unscaledTime < nextWrite) return;
        nextWrite = Time.unscaledTime + WriteEverySeconds;
        Write();
    }

    private void OnDecision(string team, string action, double milliseconds, RoomActionCandidate choice)
    {
        if (decisions != null && decisions.quickManagers.TryGetValue(team, out var manager) && manager.Weighed != null) recording.Note('W', manager.Weighed);
        recording.Note(team == "Away" ? 'A' : 'H', action);
    }

    // The game answers a click at once, so what it could mean has to be asked before.
    private void OnClickStarting() => Guard(() => open = GameDebugMonitor.Instance != null ? GameDebugMonitor.Instance.ListForPerson() : null);

    private void OnClick(ClickInputData click) => Guard(() =>
    {
        if (click == null || !click.isConsumed) return;
        var choice = RoomDecisionManager.MatchClick(open, click.token, click.hex);
        string place = click.hex != null ? $"hex {click.hex.coordinates}" : "the pitch";
        recording.Note(Side(click.consumedByHomeTeam), choice != null ? RoomDecisionManager.FormatActionCandidate(choice)
            : $"Click {(click.token != null ? click.token.playerName : place)} ({click.consumedBy})");
    });

    private void OnKey(KeyPressData key) => Guard(() =>
    {
        if (key == null || !key.isConsumed || key.consumedBy == nameof(CameraController)) return;
        recording.Note(Side(key.consumedByHomeTeam), $"Press [{key.key}] ({key.consumedBy})");
    });

    private char Side(bool? home) => home ?? !AIManager.IsGaffer(match.gameData.gameSettings, "Home") ? 'H' : 'A';

    private void OnLog(string message, string stackTrace, LogType type)
    {
        if (type is LogType.Error or LogType.Exception or LogType.Assert) recording.Note('X', $"{type}: {message}");
    }

    /// <summary>A mistake in the record must not cost the match.</summary>
    private static void Guard(Action work)
    {
        try { work(); }
        catch (Exception problem) { Debug.LogWarning($"[Live match] {problem}"); }
    }

    private void Write() => Guard(() =>
    {
        Directory.CreateDirectory(Folder);
        if (recording.steps.Count > written)
        {
            using var lines = new StreamWriter(Path.Combine(Folder, "steps.jsonl"), append: true);
            for (; written < recording.steps.Count; written++) lines.WriteLine(JsonConvert.SerializeObject(recording.steps[written], Formatting.None, Short));
        }
        if (recording.players.Count > playersWritten)
        {
            playersWritten = recording.players.Count;
            var steps = recording.steps;
            recording.steps = null;
            try { Replace("match.json", recording); }
            finally { recording.steps = steps; }
        }
        // What the game waits for. If a match stops, this is where.
        var asked = match != null && GameDebugMonitor.Instance != null ? GameDebugMonitor.Instance.GetCurrentInstructionSnapshotForLog() : null;
        Replace("now.json", new
        {
            finished = recording.finished, open = !closed, clock = match != null ? Math.Round(match.OnlineRegulationSeconds, 1) : 0,
            half = match != null ? match.CurrentHalf : 0, state = match != null ? match.currentState.ToString() : null,
            team = asked?.expectedTeam, waiting = asked?.isAwaitingInput ?? false, manager = asked?.manager, instruction = asked?.instructionText
        });
    });

    /// <summary>In one step, so that the page never reads half a file.</summary>
    private void Replace(string name, object content)
    {
        string path = Path.Combine(Folder, name), fresh = path + ".new";
        File.WriteAllText(fresh, JsonConvert.SerializeObject(content, Formatting.None, Short));
        if (File.Exists(path)) File.Replace(fresh, path, null);
        else File.Move(fresh, path);
    }
}
