using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

[Serializable]
public sealed class CpuMatchOptions
{
    /// <summary>JSON with gameSettings and rosters. It is read, never written.</summary>
    public string sourcePath;
    /// <summary>The source is a saved match, which goes on from where it was saved. Played on a copy in the output directory.</summary>
    public bool continuesSave;
    public string outputDirectory;
    public int seed = 1;
    /// <summary>The game plays halves of 15 to 60 minutes. Another number would tell everyone the wrong time left.</summary>
    public int halfMinutes { get => half; set => half = Mathf.Clamp(value, ShortestHalf, 60); }
    public const int ShortestHalf = 15;
    private int half = ShortestHalf;
    public int halves = 1;
    public string tiebreaker = "None";
    /// <summary>One of the game's referees. The number is the leniency: a foul brings a card on that roll or higher.</summary>
    public string referee = "Read - 5";
    /// <summary>A manager who answers at once. Without one the team uses the normal CPU search.</summary>
    public ManagerTactics homeManager, awayManager;
    /// <summary>
    /// The match as it is against The Gaffer: the home team counts as a person's, although <see cref="homeManager"/> answers
    /// for it, and the away team is The Gaffer's.
    /// </summary>
    public bool againstTheGaffer;
    /// <summary>Which of <see cref="AIManager.Gaffers"/> that is.</summary>
    public string gaffer = AIManager.GafferPersona;
    /// <summary>
    /// Game time each frame advances. Frames run as fast as the machine allows, so movement,
    /// result panels and the match clock keep their normal durations without the waiting.
    /// </summary>
    public float gameSecondsPerFrame = 1f / 60f;
    /// <summary>
    /// 1 charges the match clock the time a person takes for each choice (<see cref="HumanPace"/>), 2 twice that.
    /// 0 leaves the clock with what the CPU really took, which is nearly nothing.
    /// </summary>
    public float humanPace;
    public bool hidePresentation = true;
    /// <summary>
    /// Keep the detailed event log. It costs a large part of the match. The same seed plays the same match,
    /// so a match without it can be played again with it.
    /// </summary>
    public bool recordEvents = true;
    /// <summary>Where to keep the replay. Without it: replay.js and a page to watch it, in the output directory.</summary>
    public string recordingPath;
    public CpuMatchWatchdog.Limits watchdog = new();
}

/// <summary>
/// Plays one CPU vs CPU match in Room through the game's own managers and input path, with
/// nobody at the controls, and reports how it ended and where the time went.
/// </summary>
public sealed class CpuMatchPlayer : MonoBehaviour
{
    public const string CpuPersona = "Codex Tactician Ultra Hard";
    private const int RecentDecisionLimit = 40, ErrorLimit = 20;
    private const float StartupRealSeconds = 120f;
    /// <summary>As in football, a team with fewer players cannot go on. The game itself has no such rule.</summary>
    private const int FewestPlayers = 7;

    private CpuMatchOptions options;
    private RoomDecisionManager decisions;
    private DecisionTimingService timing;
    private GameDebugMonitor turns;
    private readonly Stopwatch real = new();
    private readonly Queue<string> recent = new();
    private double decisionMilliseconds;
    private Action restoreGlobals;
    private CpuMatchRecording recording;

    /// <summary>The match is on the pitch and nobody has done anything yet.</summary>
    public event Action<MatchManager> Started;
    public CpuMatchReport Report { get; private set; }
    public bool IsDone { get; private set; }
    public string ReportPath => Path.Combine(options.outputDirectory, "report.json");

    public static CpuMatchPlayer Launch(CpuMatchOptions options)
    {
        if (options == null) throw new ArgumentNullException(nameof(options));
        if (!Path.IsPathRooted(options.outputDirectory ?? string.Empty))
            throw new ArgumentException("An absolute output directory is required", nameof(options));
        var player = new GameObject("CPU Match Player").AddComponent<CpuMatchPlayer>();
        DontDestroyOnLoad(player.gameObject);
        player.options = options;
        player.StartCoroutine(player.Run());
        return player;
    }

    /// <summary>Copies the source teams into a fresh match that both CPUs control.</summary>
    public static MatchManager.GameData BuildMatch(string sourceJson, CpuMatchOptions options)
    {
        var source = JsonConvert.DeserializeObject<MatchManager.GameData>(sourceJson);
        if (source?.gameSettings == null || !(source.rosters?.home?.Count > 10) || !(source.rosters.away?.Count > 10))
            throw new InvalidDataException("The source needs gameSettings and two rosters of at least 11 players");
        var settings = source.gameSettings;
        settings.gameMode = ApplicationManager.SinglePlayerGameMode;
        settings.homeTeamControl = settings.awayTeamControl = "CPU";
        settings.homeRoomPersona = settings.awayRoomPersona = CpuPersona;
        if (options.againstTheGaffer)
        {
            settings.homeTeamControl = "Human";
            settings.homeRoomPersona = settings.defaultRoomPersona = "AskHuman";
            settings.awayRoomPersona = options.gaffer;
        }
        settings.halfDuration = options.halfMinutes;
        settings.numberOfHalfs = options.halves;
        settings.tiebreaker = options.tiebreaker;
        if (!string.IsNullOrEmpty(options.referee)) settings.referee = options.referee;
        // Experienced assistance plays a move when a decision times out, which would hide a
        // CPU that cannot answer. Novice has no such fallback.
        settings.playerAssistance = 1;
        if (string.IsNullOrWhiteSpace(settings.weatherConditions)) settings.weatherConditions = "Clear";
        var random = new System.Random(options.seed);
        bool homeWonToss = random.Next(2) == 0;
        return new MatchManager.GameData
        {
            gameSettings = settings,
            rosters = source.rosters,
            openingSetup = new MatchOpeningSetup
            {
                coinTossWinnerIsHome = homeWonToss,
                homeHasFirstHalfKickoff = random.Next(2) == 0,
                homeAttacksLeftToRight = random.Next(2) == 0
            }
        };
    }

    /// <summary>
    /// Loads a saved match as the game does, but from a copy that knows nothing of the original's place. The original and
    /// everything next to it stay as they are.
    /// </summary>
    public static string CopySavedMatch(string source, string folder, out int halfMinutes, out int halves)
    {
        string copy = Path.Combine(folder, "saved.json");
        var root = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(source));
        root["manualSavePath"] = copy;
        root["saveKind"] = null;
        File.WriteAllText(copy, root.ToString(Formatting.None));
        halfMinutes = (int)root["gameSettings"]["halfDuration"];
        halves = (int)root["gameSettings"]["numberOfHalfs"];
        if (!RoomSaveService.CreateLoadedRunCopy(copy, out string run, out string message)) throw new InvalidDataException(message);
        if (!Path.GetFullPath(run).StartsWith(Path.GetFullPath(folder), StringComparison.Ordinal))
            throw new InvalidDataException($"The copy would be played outside its folder: {run}");
        return run;
    }

    private IEnumerator Run()
    {
        Report = new CpuMatchReport
        {
            seed = options.seed, halfMinutes = options.halfMinutes, halves = options.halves,
            gameSecondsPerFrame = options.gameSecondsPerFrame
        };
        CaptureGlobals();
        Application.logMessageReceived += OnLog;
        RoomDecisionManager.AutomatedDecisionExecuting += OnDecision;

        Directory.CreateDirectory(options.outputDirectory);
        string save = Path.Combine(options.outputDirectory, "match.json");
        if (options.continuesSave)
        {
            save = CopySavedMatch(options.sourcePath, options.outputDirectory, out int halfMinutes, out int halves);
            (Report.halfMinutes, Report.halves) = (options.halfMinutes, options.halves) = (halfMinutes, halves);
        }
        else File.WriteAllText(save, JsonConvert.SerializeObject(BuildMatch(File.ReadAllText(options.sourcePath), options)));
        Report.savePath = save;
        UnityEngine.Random.InitState(options.seed);
        ApplicationManager.EnsureInstanceExists();
        var app = ApplicationManager.Instance;
        app.SetSelectedRoomGameMode(ApplicationManager.SinglePlayerGameMode);
        app.SetActiveSaveFilePath(save);
        app.PrepareRoomLaunchWithRegularFormation();
        yield return SceneManager.LoadSceneAsync("Room", LoadSceneMode.Single);

        float deadline = Time.realtimeSinceStartup + StartupRealSeconds;
        while (!RoomReady())
        {
            if (Time.realtimeSinceStartup >= deadline)
            {
                Finish("Room did not become ready");
                yield break;
            }
            yield return null;
        }

        var match = MatchManager.Instance;
        Started?.Invoke(match);
        decisions = FindAnyObjectByType<RoomDecisionManager>();
        // The monitor's debug text, instruction panel and instruction log are off during a match.
        turns = GameDebugMonitor.Instance;
        turns.enabled = false;
        turns.debugText.gameObject.SetActive(false);
        if (options.homeManager != null) decisions.quickManagers["Home"] = new QuickManager(options.homeManager, options.seed * 2);
        if (options.awayManager != null) decisions.quickManagers["Away"] = new QuickManager(options.awayManager, options.seed * 2 + 1);
        match.AerialTargetsOnDemand = options.homeManager != null && options.awayManager != null;
        timing = match.DecisionTiming;
        timing.Recorded += OnTiming;
        Report.homeTeam = match.gameData.gameSettings.homeTeamName;
        Report.awayTeam = match.gameData.gameSettings.awayTeamName;
        recording = new CpuMatchRecording
        {
            homeTeam = Report.homeTeam, awayTeam = Report.awayTeam, homeManager = options.homeManager?.name, awayManager = options.awayManager?.name,
            gameVersion = Application.version, seed = options.seed, halfMinutes = options.halfMinutes, halves = options.halves
        };
        recording.Listen();
        StartFastTime();
        if (!options.recordEvents) match.BeginGameplayEventLoggingSuppression();
        yield return PlayToTheEnd(match);
    }

    private static bool RoomReady()
    {
        var match = MatchManager.Instance;
        return match != null && match.RoomInitializationFinished && !match.IsGameplayInputBlocked
            && !RoomLoadingScreen.IsVisible && match.playerTokenManager?.allTokens.Count >= 22
            && match.ball != null && match.ball.GetCurrentHex() != null
            && GameDebugMonitor.Instance != null && FindAnyObjectByType<RoomDecisionManager>() != null;
    }

    private void Update()
    {
        if (IsDone || turns == null || MatchManager.Instance == null) return;
        GameClock.NextFrameTakesOneStep();
        turns.AdvanceCpuTurn();
    }

    private IEnumerator PlayToTheEnd(MatchManager match)
    {
        var watchdog = new CpuMatchWatchdog(options.watchdog);
        real.Restart();
        double lastReal = 0, clock = match.OnlineRegulationSeconds;
        int half = match.CurrentHalf;
        // A frame's time belongs to what was going on when it started.
        bool thinking = false, moving = false;
        string state = string.Empty;
        while (true)
        {
            yield return null;
            if (match == null)
            {
                Finish("Room was closed before the match ended");
                yield break;
            }
            double now = real.Elapsed.TotalSeconds, frameReal = now - lastReal, frameGame = GameClock.DeltaTime;
            lastReal = now;
            double newClock = match.OnlineRegulationSeconds;
            double charged = match.CurrentHalf == half ? Math.Max(0, newClock - clock) : 0;
            clock = newClock;
            half = match.CurrentHalf;

            (thinking ? Report.thinking : moving ? Report.movement : Report.other).Add(charged, frameGame, frameReal);
            if (!thinking && !moving)
            {
                if (!Report.otherByState.TryGetValue(state, out var part)) Report.otherByState[state] = part = new();
                part.Add(charged, frameGame, frameReal);
            }
            thinking = decisions != null && decisions.IsThinking;
            moving = IsMoving(match);
            state = DuelResolutionPanelController.IsVisible ? "duel panel" : HeaderChallengePanelController.IsVisible ? "header panel"
                : StoppageActionsPanelController.IsVisible ? "stoppage panel" : match.currentState.ToString();
            if (charged > 0) Report.slowFrameSecondsNotCharged += Math.Max(0, frameReal - frameGame);
            Report.gameSeconds += frameGame;
            Report.realSeconds = now;
            recording.Look(match, Report.gameSeconds);

            if (match.OnlineMatchComplete)
            {
                Finish(string.Empty);
                yield break;
            }
            Report.abandonedBy = PlayersLeft(match, true) < FewestPlayers ? "Home" : PlayersLeft(match, false) < FewestPlayers ? "Away" : null;
            if (Report.abandonedBy != null)
            {
                Finish(string.Empty);
                yield break;
            }
            long ball = BallFingerprint(match);
            long board = BoardFingerprint(match, ball);
            long activity = ActivityFingerprint(match, board);
            string stop = watchdog.Observe(activity, board, thinking, Report.gameSeconds, now)
                ?? watchdog.ObserveChoices(ball, Report.homeDecisions + Report.awayDecisions + Report.otherDecisions);
            if (stop == null) continue;
            DescribeStop(match);
            Finish(stop);
            yield break;
        }
    }

    private static int PlayersLeft(MatchManager match, bool home)
    {
        int players = 0;
        foreach (var token in match.playerTokenManager.allTokens)
            if (token != null && token.isPlaying && !token.isSentOff && token.isHomeTeam == home) players++;
        return players;
    }

    private static bool IsMoving(MatchManager match)
    {
        if (match.ball.isMoving || match.movementPhaseManager?.isPlayerMoving == true) return true;
        foreach (var token in match.playerTokenManager.allTokens)
            if (token != null && token.IsMoving) return true;
        return false;
    }

    private static long BallFingerprint(MatchManager match)
    {
        unchecked
        {
            var stats = match.gameData.stats;
            long hash = 17 * 1000003 + match.CurrentHalf;
            hash = hash * 1000003 + stats.homeTeamStats.totalGoals;
            hash = hash * 1000003 + stats.awayTeamStats.totalGoals;
            return hash * 1000003 + Position(match.ball.GetCurrentHex());
        }
    }

    private static long BoardFingerprint(MatchManager match, long ball)
    {
        unchecked
        {
            long hash = (ball * 1000003 + (int)match.currentState) * 1000003 + match.totalCompletedActions;
            foreach (var token in match.playerTokenManager.allTokens)
                hash = hash * 1000003 + (token == null ? -1 : Position(token.GetCurrentHex()));
            return hash;
        }
    }

    private long ActivityFingerprint(MatchManager match, long board)
    {
        unchecked
        {
            long hash = board * 1000003 + (match.gameData.events?.Count ?? 0);
            hash = hash * 1000003 + Report.homeDecisions + Report.awayDecisions + Report.otherDecisions;
            // Movement within a hex is healthy even though no hex has changed yet.
            return hash * 1000003 + (match.ball.isMoving ? match.ball.transform.position.GetHashCode() : 0);
        }
    }

    private static long Position(HexCell hex) => hex == null ? -1 : hex.coordinates.x * 1000L + hex.coordinates.z;

    private void StartFastTime()
    {
        // The match clock and movement advance together by this step, whatever the frame really
        // cost, so the clock charges normal movement durations.
        GameClock.StartStepping(options.gameSecondsPerFrame);
        // Nothing in Room uses physics steps, and a long frame would run many of them.
        Time.fixedDeltaTime = 1f;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        Application.runInBackground = true;
        // Routine logs build stack traces thousands of times per match. Warnings and errors stay.
        Debug.unityLogger.filterLogType = LogType.Warning;
        Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
        AudioListener.volume = 0f;
        RoomAIDecisionTraceService.RecordsAutomatedDecisions = false;
        if (!options.hidePresentation) return;
        // These only poll the mouse and keyboard or refresh what a viewer sees.
        Disable<GameInputManager>();
        Disable<CameraController>();
        Disable<RoomInspectionCard>();
        Disable<RoomHexEligibilityOverlay>();
        Disable<MatchStatsUI>();
        Disable<HexCell>();
        Disable<ScoreboardManager>();
        Disable<MainRefereeToken>();
        Disable<MovementPhaseMovedTokensPanel>();
        // Cameras and panels stay active because gameplay waits on some of them; they stop drawing.
        foreach (var view in FindObjectsByType<Camera>(FindObjectsInactive.Include)) view.cullingMask = 0;
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include)) if (canvas.isRootCanvas) canvas.enabled = false;
        foreach (var crowd in FindObjectsByType<StadiumCrowdController>(FindObjectsInactive.Include)) crowd.gameObject.SetActive(false);
    }

    private static void Disable<T>() where T : MonoBehaviour
    {
        foreach (var component in FindObjectsByType<T>(FindObjectsInactive.Include))
        {
            component.enabled = false;
            component.CancelInvoke(); // Repeating refreshes go on after a component is disabled.
        }
    }

    private void CaptureGlobals()
    {
        float volume = AudioListener.volume, physicsStep = Time.fixedDeltaTime;
        int vSync = QualitySettings.vSyncCount, frameRate = Application.targetFrameRate;
        bool background = Application.runInBackground;
        var filter = Debug.unityLogger.filterLogType;
        var warningTrace = Application.GetStackTraceLogType(LogType.Warning);
        restoreGlobals = () =>
        {
            GameClock.StopStepping();
            RoomAIDecisionTraceService.RecordsAutomatedDecisions = true;
            Time.fixedDeltaTime = physicsStep;
            QualitySettings.vSyncCount = vSync;
            Application.targetFrameRate = frameRate;
            Application.runInBackground = background;
            Debug.unityLogger.filterLogType = filter;
            Application.SetStackTraceLogType(LogType.Warning, warningTrace);
            AudioListener.volume = volume;
        };
    }

    private void OnDecision(string team, string action, double milliseconds, RoomActionCandidate choice)
    {
        if (options.humanPace > 0f && MatchManager.Instance != null)
            MatchManager.Instance.LetClockRunWhileThinking(options.humanPace * HumanPace.Seconds(choice));
        if (team == "Home") Report.homeDecisions++;
        else if (team == "Away") Report.awayDecisions++;
        else Report.otherDecisions++;
        decisionMilliseconds += milliseconds;
        Report.longestDecisionRealMilliseconds = Math.Max(Report.longestDecisionRealMilliseconds, milliseconds);
        recent.Enqueue($"{Report.gameSeconds:0.0}s {team}: {action}");
        if (recent.Count > RecentDecisionLimit) recent.Dequeue();
        recording?.Note(team == "Away" ? 'A' : 'H', action);
    }

    private void OnTiming(string eventName, string owner, string id)
    {
        if (eventName == "automatic_roll") Report.automaticRolls++;
        else if (eventName == "automatic_fallback") Report.automaticFallbacks++;
    }

    private void OnLog(string message, string stackTrace, LogType type)
    {
        if (type == LogType.Warning && message.StartsWith("Room AI could not execute", StringComparison.Ordinal))
            Report.rejectedInputs++;
        if (type == LogType.Log || type == LogType.Warning) return;
        Report.errorCount++;
        if (Report.firstErrors.Count < ErrorLimit)
            Report.firstErrors.Add($"{Report.gameSeconds:0.0}s {type}: {message}\n{stackTrace}");
    }

    private void DescribeStop(MatchManager match)
    {
        var instruction = GameDebugMonitor.Instance != null
            ? GameDebugMonitor.Instance.GetCurrentInstructionSnapshotForLog() : null;
        Report.stuckManager = instruction?.manager ?? "none";
        Report.stuckTeam = instruction?.expectedTeam ?? "none";
        Report.stuckInstruction = instruction?.instructionText ?? "no instruction shown";
        Report.stuckState = match.currentState.ToString();
        Report.stuckDecisionText = decisions != null && decisions.decisionText != null ? decisions.decisionText.text : string.Empty;
        Report.stuckStatus = match.GetDebugStatus() + "\n" + match.movementPhaseManager?.GetDebugStatus();
    }

    private void Finish(string stopReason)
    {
        if (IsDone) return;
        real.Stop();
        Report.finished = string.IsNullOrEmpty(stopReason);
        Report.stopReason = stopReason;
        var match = MatchManager.Instance;
        if (match != null)
        {
            Report.homeGoals = match.gameData?.stats?.homeTeamStats?.totalGoals ?? 0;
            Report.awayGoals = match.gameData?.stats?.awayTeamStats?.totalGoals ?? 0;
            Report.completedActions = match.totalCompletedActions;
            Report.homeStats = match.gameData?.stats?.homeTeamStats;
            Report.awayStats = match.gameData?.stats?.awayTeamStats;
            match.FlushLiveLogNow();
        }
        int total = Report.homeDecisions + Report.awayDecisions + Report.otherDecisions;
        Report.averageDecisionRealMilliseconds = total == 0 ? 0 : decisionMilliseconds / total;
        Report.recentDecisions = new List<string>(recent);
        Release();
        SaveRecording(match);
        Report.Write(ReportPath);
        IsDone = true;
        Debug.Log("[CPU match] " + Report.Summary + "\n" + ReportPath);
    }

    private void SaveRecording(MatchManager match)
    {
        if (recording == null) return;
        if (match != null) recording.Look(match, Report.gameSeconds);
        recording.finished = Report.finished;
        recording.stopReason = Report.stopReason;
        recording.waitingFor = Report.WaitingFor;
        recording.abandonedBy = Report.abandonedBy;
        recording.flags = Report.flags = CpuMatchReview.Find(recording, Report.errorCount);
        recording.Write(string.IsNullOrEmpty(options.recordingPath) ? Path.Combine(options.outputDirectory, "replay.js") : options.recordingPath);
        if (string.IsNullOrEmpty(options.recordingPath)) CpuLeagueReport.WriteViewer(options.outputDirectory);
        recording.StopListening();
        recording = null;
    }

    private void Release()
    {
        Application.logMessageReceived -= OnLog;
        RoomDecisionManager.AutomatedDecisionExecuting -= OnDecision;
        if (timing != null) timing.Recorded -= OnTiming;
        timing = null;
        restoreGlobals?.Invoke();
        restoreGlobals = null;
    }

    private void OnDestroy()
    {
        recording?.StopListening();
        Release();
    }
}
