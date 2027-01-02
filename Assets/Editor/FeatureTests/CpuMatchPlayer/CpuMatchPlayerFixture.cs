using System;
using System.Collections;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

/// <summary>Runs the match player inside the test framework and restores the Editor's save context.</summary>
public sealed class CpuMatchPlayerFixture
{
    private ApplicationManager app;
    private CpuMatchPlayer player;
    private GoalkeeperBoxEntryFixture board;
    private string previousSave, previousMode;
    private bool createdApp, previousExplicit;
    private UnityEngine.Random.State random;

    public IEnumerator RunFixedStepCoversEveryTimer()
    {
        GameClock.StartStepping(0.05f);
        yield return null;
        float scaled = Time.time, panels = GameClock.Now;
        double clock = 0;
        for (int frame = 0; frame < 40; frame++)
        {
            yield return null;
            clock += GameClock.DeltaTime;
        }
        Assert.That(Time.time - scaled, Is.EqualTo(2f).Within(0.02f), "movement");
        Assert.That(GameClock.Now - panels, Is.EqualTo(2f).Within(0.02f), "result panels");
        Assert.That(clock, Is.EqualTo(2f).Within(0.02f), "match clock");

        // Three normal frames of thinking are computed in one frame and still cost three frames.
        int steps = 0;
        float before = GameClock.Now;
        bool unfinished = GameClock.ThinkAhead(() => { System.Threading.Thread.Sleep(2); return ++steps < 3; }, 1f, 100f);
        yield return null;
        Assert.That((unfinished, steps), Is.EqualTo((false, 3)));
        Assert.That(GameClock.Now - before, Is.EqualTo(0.15f).Within(0.002f), "thinking charge");
        Assert.That(GameClock.DeltaTime, Is.EqualTo(0.15f).Within(0.002f));
        GameClock.NextFrameTakesOneStep();
        yield return null;
        Assert.That(GameClock.DeltaTime, Is.EqualTo(0.05f).Within(0.0005f));

        // A wait is covered in one frame, rounded up to whole steps; the shortest wait decides.
        before = GameClock.Now;
        GameClock.SkipAhead(0.22f);
        GameClock.SkipAhead(0.12f);
        GameClock.NextFrameTakesOneStep();
        yield return null;
        Assert.That(GameClock.Now - before, Is.EqualTo(0.15f).Within(0.0005f), "planned wait");

        GameClock.StopStepping();
        Assert.That(Time.captureDeltaTime, Is.Zero);
        GameClock.SkipAhead(0.2f);
        Assert.That(Time.captureDeltaTime, Is.Zero, "A normal game never skips");
        Assert.That(GameClock.Now, Is.EqualTo(Time.unscaledTime));
        Assert.That(GameClock.DeltaTime, Is.EqualTo(Time.unscaledDeltaTime));
    }

    /// <summary>The ball must cost the same game time in fast mode as it does at normal speed.</summary>
    public IEnumerator RunBallMovementKeepsItsDuration(int distance)
    {
        board = new GoalkeeperBoxEntryFixture();
        var target = board.Hex(distance);
        float expected = board.ball.CalculateMoveDuration(target);
        GameClock.StartStepping(new CpuMatchOptions().gameSecondsPerFrame);
        yield return null;
        float started = GameClock.Now, realStarted = Time.realtimeSinceStartup;
        int frame = Time.frameCount;
        bool done = false;
        board.ground.StartCoroutine(Observe(board.ball.MoveToCell(target, allowGKBoxMove: false), () => done = true));
        while (!done) { GameClock.NextFrameTakesOneStep(); yield return null; }
        Assert.That(board.ball.GetCurrentHex(), Is.SameAs(target));
        Assert.That(GameClock.Now - started, Is.EqualTo(expected).Within(3f / 60f));
        Assert.That(Time.frameCount - frame, Is.LessThan(expected * 60f / 3f), "Long waits take few frames");
        TestContext.WriteLine($"Ball moved {distance} hexes: game {expected:0.00}s, real {Time.realtimeSinceStartup - realStarted:0.00}s");
    }

    /// <summary>A dribble into the box: same duration and the same goalkeeper offer as at 60 fps.</summary>
    public IEnumerator RunMovementMatchesNormalSpeed(int side)
    {
        float[] duration = new float[2], offeredAt = new float[2];
        for (int run = 0; run < 2; run++)
        {
            board = new GoalkeeperBoxEntryFixture();
            board.Board(side);
            bool done = false;
            // As in a match, every frame starts with one step planned.
            // The first run has no step, so nothing is skipped and every frame lasts 1/60 s.
            if (run == 1) GameClock.StartStepping(1f / 60f);
            else Time.captureDeltaTime = 1f / 60f;
            yield return null;
            float started = Time.time;
            // From two hexes outside the box, so the crossing happens during the flight.
            board.ball.PlaceAtCell(board.Hex(8 * side));
            board.ground.StartCoroutine(Observe(board.ball.MoveToCell(board.Hex(14 * side)), () => done = true));
            while (!board.keeper.isActivated && !done) { GameClock.NextFrameTakesOneStep(); yield return null; }
            Assert.That(done, Is.False, "The ball must stop for the goalkeeper at the box line");
            offeredAt[run] = Time.time - started;
            Invoke(board.keeper, "OnKeyReceived", new KeyPressData(KeyCode.X, false, false, false));
            while (!done) { GameClock.NextFrameTakesOneStep(); yield return null; }
            Assert.That(board.ball.GetCurrentHex(), Is.SameAs(board.Hex(14 * side)));
            duration[run] = Time.time - started;
            GameClock.StopStepping();
            Time.captureDeltaTime = 0f;
            yield return board.Cleanup();
            board = null;
        }
        Assert.That(offeredAt[1], Is.EqualTo(offeredAt[0]).Within(1.5f / 60f), "box line");
        Assert.That(duration[1], Is.EqualTo(duration[0]).Within(2.5f / 60f), "whole flight");
    }

    /// <summary>A run and a dribble take the same time whether or not an unattended match skips frames.</summary>
    public IEnumerator RunTokenMovementKeepsItsDuration(int hexes, bool dribbles)
    {
        float[] duration = new float[2];
        int[] frames = new int[2];
        for (int run = 0; run < 2; run++)
        {
            board = new GoalkeeperBoxEntryFixture();
            board.Board(1);
            if (dribbles) board.Place(board.attacker, board.Hex(-6));
            else board.ball.PlaceAtCell(board.Hex(0, 6));
            if (dribbles) board.ball.PlaceAtCell(board.Hex(-6));
            var from = board.attacker.GetCurrentHex();
            var target = board.Hex(from.coordinates.x - hexes);
            bool done = false;
            if (run == 1) GameClock.StartStepping(1f / 60f);
            else Time.captureDeltaTime = 1f / 60f;
            yield return null;
            float started = Time.time;
            int first = Time.frameCount;
            board.movement.StartCoroutine(Observe(board.movement.MoveTokenToHex(target, board.attacker, false, false), () => done = true));
            while (!done) { GameClock.NextFrameTakesOneStep(); yield return null; }
            duration[run] = Time.time - started;
            frames[run] = Time.frameCount - first;
            Assert.That(board.attacker.GetCurrentHex(), Is.SameAs(target));
            Assert.That(board.ball.GetCurrentHex() == target, Is.EqualTo(dribbles));
            GameClock.StopStepping();
            Time.captureDeltaTime = 0f;
            yield return board.Cleanup();
            board = null;
        }
        TestContext.WriteLine($"{hexes} hexes: {duration[0]:0.000} s in {frames[0]} frames, {duration[1]:0.000} s in {frames[1]} frames");
        Assert.That(duration[1], Is.EqualTo(duration[0]).Within(dribbles ? (hexes + .5f) / 60f : 1.5f / 60f));
        Assert.That(frames[1], Is.LessThanOrEqualTo(frames[0] / 5));
    }

    /// <summary>An unattended match gets the same aerial targets, without spreading the calculation over frames.</summary>
    public IEnumerator RunAerialTargetsAreReadyAtOnce(int seed)
    {
        board = new GoalkeeperBoxEntryFixture();
        board.FillWithRandomPlayers(new System.Random(seed), 1);
        board.match.difficulty_level = 1;
        var longTargets = typeof(LongBallManager).GetField("availableLongBallTargetHexes",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var targets = new HexCell[2][];
        for (int run = 0; run < 2; run++)
        {
            if (run == 1) GameClock.StartStepping(1f / 60f);
            board.high.ResetAvailableTargetPrecompute();
            board.longBall.ResetAvailableTargetPrecompute();
            board.high.isAvailable = board.longBall.isAvailable = true;
            int first = Time.frameCount;
            board.high.BeginAvailableTargetPrecompute();
            board.longBall.BeginAvailableTargetPrecompute();
            while (board.high.IsWaitingForAvailableDecisionTargetOptions() || board.longBall.IsWaitingForAvailableDecisionTargetOptions())
            {
                Assert.That(run == 0 && Time.frameCount - first < 200, Is.True, "Targets are not ready");
                yield return null;
            }
            targets[run] = board.high.GetEvaluatedDecisionTargets().Concat((System.Collections.Generic.IEnumerable<HexCell>)longTargets.GetValue(board.longBall)).ToArray();
            if (run == 0) Assert.That(Time.frameCount, Is.GreaterThan(first), "The board must need several frames normally");
        }
        Assert.That(targets[0], Is.Not.Empty);
        CollectionAssert.AreEqual(targets[0], targets[1]);

        // On demand, high passes are listed when the action is chosen, and nobody waits for long balls.
        board.high.ResetAvailableTargetPrecompute();
        board.longBall.ResetAvailableTargetPrecompute();
        board.match.AerialTargetsOnDemand = true;
        Assert.That(board.high.GetEvaluatedDecisionTargets(), Is.Empty);
        board.high.PopulateRoomDecisionContext(new RoomDecisionContext());
        Assert.That(board.high.IsWaitingForAvailableDecisionTargetOptions(), Is.False);
        Assert.That(board.high.GetEvaluatedDecisionTargets(), Is.Not.Empty);
        CollectionAssert.AreEqual(targets[0].Take(board.high.GetEvaluatedDecisionTargets().Count), board.high.GetEvaluatedDecisionTargets());
        Assert.That(board.longBall.IsWaitingForAvailableDecisionTargetOptions(), Is.False);
        Assert.That(board.longBall.isAvailableTargetsReady, Is.False);
        var choice = new RoomDecisionContext();
        board.longBall.isAvailable = false;
        board.longBall.isActivated = board.longBall.isAwaitingTargetSelection = true;
        board.longBall.PopulateRoomDecisionContext(choice);
        Assert.That(choice.actions.Count(a => a.isExecutableNow && a.step == RoomDecisionStep.ChooseTarget), Is.GreaterThan(0), "The first look at an open long ball lists its targets");
    }

    /// <summary>Dialogs block input whether they came with the scene or were added later.</summary>
    public IEnumerator RunOpenDialogsBlockInput(bool withScene)
    {
        Scene before = SceneManager.GetActiveScene(), scene = SceneManager.CreateScene("Dialogs");
        try
        {
            if (withScene) MakeDialog(scene);
            SceneManager.SetActiveScene(scene);
            Assert.That(GameInputManager.IsPresentationModalActive, Is.False, "closed");
            var dialog = withScene ? scene.GetRootGameObjects()[0] : MakeDialog(scene);
            for (int i = 0; i < 2; i++)
            {
                dialog.SetActive(true);
                Assert.That(GameInputManager.IsPresentationModalActive, Is.True, "open");
                dialog.SetActive(false);
                Assert.That(GameInputManager.IsPresentationModalActive, Is.False, "closed again");
            }
            dialog.SetActive(true);
            Object.DestroyImmediate(dialog);
            Assert.That(GameInputManager.IsPresentationModalActive, Is.False, "removed");
        }
        finally { SceneManager.SetActiveScene(before); }
        yield return SceneManager.UnloadSceneAsync(scene);
    }

    private static GameObject MakeDialog(Scene scene)
    {
        var dialog = new GameObject("PausePanel", typeof(RectTransform));
        dialog.SetActive(false);
        SceneManager.MoveGameObjectToScene(dialog, scene);
        return dialog;
    }

    private static IEnumerator Observe(IEnumerator flow, Action done) { yield return flow; done(); }
    private static void Invoke(object owner, string method, params object[] arguments)
        => GoalkeeperBoxEntryFixture.Invoke(owner, method, arguments);

    public IEnumerator RunQuickMatch(int halfMinutes, int halves, int seed)
        => RunMatch(halfMinutes, halves, seed, new ManagerTactics { name = "Home" }, new ManagerTactics { name = "Away" });

    /// <summary>A whole match in which the clock runs as if people were choosing.</summary>
    public IEnumerator RunHumanPacedMatch(int seed)
        => RunMatch(45, 2, seed, new ManagerTactics { name = "Home" }, new ManagerTactics { name = "Away" }, 1f);

    /// <summary>A whole match between two managers from the list, with the events kept for the review page.</summary>
    public IEnumerator RunManagers(int seed, string home, string away)
    {
        recordsEvents = true;
        ManagerTactics Manager(string name) => new() { name = name, generation = AIManager.GafferGeneration(name) };
        return RunMatch(45, 2, seed, Manager(home), Manager(away), 1f);
    }

    /// <summary>
    /// A match as a person plays it: the home team counts as a person's and The Gaffer was chosen as its opponent. Another
    /// manager answers for the person, through the same input as a click. The live record has to have all of it.
    /// </summary>
    public IEnumerator RunAgainstTheGaffer(int halfMinutes, int halves, int seed, string name = AIManager.GafferPersona)
    {
        string root = Path.GetFullPath(Path.Combine("TestResults", "CpuMatches", $"{DateTime.UtcNow:yyyyMMddTHHmmssZ}-gaffer-seed{seed}"));
        LiveMatchFeed.Root = root;
        int asked = 0, found = 0;
        double slowest = 0;
        var missed = new List<string>();
        void AsIfClicked(string team, string told, double milliseconds, RoomActionCandidate choice)
        {
            // Before a kick-off a CPU puts a player in place in one step. A person clicks the player and then the hex.
            if (choice.actionType == RoomActionType.SetupMove) return;
            if (team != "Home" || !string.IsNullOrEmpty(choice.key) || choice.targetHex == null && choice.targetToken == null && choice.actor == null) return;
            asked++;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var listed = GameDebugMonitor.Instance.ListForPerson();
            slowest = Math.Max(slowest, watch.Elapsed.TotalMilliseconds);
            var token = choice.targetToken != null ? choice.targetToken : choice.targetHex != null ? choice.targetHex.GetOccupyingToken() : choice.actor;
            var match = RoomDecisionManager.MatchClick(listed, token, choice.targetHex != null ? choice.targetHex : token.GetCurrentHex());
            if (match != null && RoomDecisionManager.FormatActionCandidate(match) == RoomDecisionManager.FormatActionCandidate(choice)) found++;
            else if (missed.Count < 12) missed.Add($"{RoomDecisionManager.FormatActionCandidate(choice)} -> {(match == null ? "nothing" : RoomDecisionManager.FormatActionCandidate(match))}");
        }
        RoomDecisionManager.AutomatedDecisionExecuting += AsIfClicked;
        againstTheGaffer = true;
        gaffer = name;
        try { yield return RunMatch(halfMinutes, halves, seed, new ManagerTactics { name = "Person" }, null, 1f); }
        finally
        {
            RoomDecisionManager.AutomatedDecisionExecuting -= AsIfClicked;
            againstTheGaffer = false;
        }
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
        LiveMatchFeed.Root = null;
        TestContext.WriteLine($"Clicks recognised: {found} of {asked}, slowest {slowest:0.0} ms\n" + string.Join("\n", missed));
        var folders = Directory.GetDirectories(root);
        Assert.That(folders.Length, Is.EqualTo(1), "one record per match");
        var steps = File.ReadAllLines(Path.Combine(folders[0], "steps.jsonl")).Select(JsonConvert.DeserializeObject<CpuMatchRecording.Step>).ToList();
        var notes = steps.Where(step => step.e != null).SelectMany(step => step.e).ToList();
        TestContext.WriteLine(string.Join(", ", notes.GroupBy(note => note[0]).Select(group => $"{group.Key} {group.Count()}")));
        TestContext.WriteLine(string.Join("\n", notes.Where(note => note[0] is 'W' or 'X').Take(25)));
        Assert.That(notes.Count(note => note[0] == 'A'), Is.EqualTo(player.Report.awayDecisions), "every choice of The Gaffer");
        Assert.That(notes.Count(note => note[0] == 'H'), Is.EqualTo(player.Report.homeDecisions), "every choice of the person");
        Assert.That(notes.Count(note => note[0] == 'W'), Is.GreaterThan(player.Report.awayDecisions / 10), "what The Gaffer weighed");
        Assert.That(File.ReadAllText(Path.Combine(folders[0], "match.json")), Does.Contain($"\"awayManager\":\"{name}\"").And.Contain("\"homeManager\":\"Human\""));
        Assert.That(File.ReadAllText(Path.Combine(folders[0], "now.json")), Does.Contain("\"finished\":true"));
        Assert.That(found, Is.GreaterThan(asked * 9 / 10), "a person's clicks are written in the same words as a CPU's");
    }

    /// <summary>
    /// Goes on with every saved match in TestResults/CpuMatches/Saved, against the manager it was saved with. A quick manager
    /// answers for the person. The match has to come back as it was saved, and to end.
    /// </summary>
    public IEnumerator RunSavedMatches(int seed)
    {
        string folder = Path.GetFullPath(Path.Combine("TestResults", "CpuMatches", "Saved"));
        var saves = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.json") : new string[0];
        if (saves.Length == 0) Assert.Ignore($"No copies of saved matches in {folder}");
        LogAssert.ignoreFailingMessages = true;
        random = UnityEngine.Random.state;
        createdApp = ApplicationManager.Instance == null;
        ApplicationManager.EnsureInstanceExists();
        app = ApplicationManager.Instance;
        previousSave = app.LastSavedFileName;
        previousMode = app.SelectedRoomGameMode;
        previousExplicit = app.HasExplicitSaveContext;
        foreach (string save in saves)
        {
            string output = Path.GetFullPath(Path.Combine("TestResults", "CpuMatches",
                $"{DateTime.UtcNow:yyyyMMddTHHmmssZ}-saved-{Path.GetFileNameWithoutExtension(save).Replace(' ', '-')}-seed{seed}"));
            LiveMatchFeed.Root = Path.Combine(output, "live");
            var saved = JsonConvert.DeserializeObject<MatchManager.GameData>(File.ReadAllText(save));
            var wrong = new List<string>();
            bool started = false;
            int throwIns = 0, takers = 0;
            void AsSaved(MatchManager match)
            {
                started = true;
                var snapshot = saved.runtimeSnapshot;
                void Same(string what, object now, object then) { if (!Equals(now, then)) wrong.Add($"{what}: {now}, saved {then}"); }
                Same("half", match.CurrentHalf, snapshot.clock.currentHalf);
                Same("home goals", match.gameData.stats.homeTeamStats.totalGoals, saved.stats.homeTeamStats.totalGoals);
                Same("away goals", match.gameData.stats.awayTeamStats.totalGoals, saved.stats.awayTeamStats.totalGoals);
                Same("state", match.currentState.ToString(), snapshot.currentState.ToString());
                Same("ball", match.ball.GetCurrentHex().coordinates, new Vector3Int(snapshot.ball.x, 0, snapshot.ball.z));
                foreach (var seat in snapshot.tokens.Where(token => token.isPlaying))
                {
                    var token = match.playerTokenManager.allTokens.FirstOrDefault(other => other.isPlaying && other.isHomeTeam == (seat.teamSide == "Home")
                        && other.jerseyNumber == seat.jerseyNumber);
                    if (token == null) { wrong.Add($"{seat.playerName} is missing"); continue; }
                    Same(seat.playerName, token.GetCurrentHex().coordinates, new Vector3Int(seat.currentHex.x, 0, seat.currentHex.z));
                    Same(seat.playerName + " injured", token.isInjured, seat.isInjured);
                    Same(seat.playerName + " booked", token.isBooked, seat.isBooked);
                }
            }
            void CountTakers(string team, string told, double milliseconds, RoomActionCandidate choice)
            {
                if (choice.manager != nameof(ThrowInManager)) return;
                if (choice.step == RoomDecisionStep.ChooseActor) takers++;
                else if (choice.step == RoomDecisionStep.ChooseActionType && choice.key is "T" or "M") throwIns++;
            }
            RoomDecisionManager.AutomatedDecisionExecuting += CountTakers;
            try
            {
                player = CpuMatchPlayer.Launch(new CpuMatchOptions
                {
                    sourcePath = save, continuesSave = true, outputDirectory = output, seed = seed, humanPace = 1f,
                    homeManager = new ManagerTactics { name = "Person" }, recordEvents = false
                });
                player.Started += AsSaved;
                while (!player.IsDone) yield return null;
            }
            finally { RoomDecisionManager.AutomatedDecisionExecuting -= CountTakers; }
            TestContext.WriteLine(player.Report.Summary);
            TestContext.WriteLine($"{takers} takers chosen, {throwIns} throw-ins thrown or prepared further\n{player.ReportPath}");
            Assert.That(started, Is.True, player.Report.Summary);
            Assert.That(wrong, Is.Empty, "the match comes back as it was saved");
            Assert.That(player.Report.finished, Is.True, player.Report.Summary);
            Assert.That(player.Report.awayDecisions, Is.GreaterThan(0));
            Assert.That(player.Report.errorCount, Is.Zero, string.Join("\n", player.Report.firstErrors));
            Assert.That(takers - throwIns, Is.InRange(0, 1), "one taker for a throw-in; the match can end before the last throw");
            Object.Destroy(player.gameObject);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            LiveMatchFeed.Root = null;
        }
    }

    public IEnumerator RunMatch(int halfMinutes, int halves, int seed) => RunMatch(halfMinutes, halves, seed, null, null);

    /// <summary>Keep the event log in a quick match too.</summary>
    public bool recordsEvents;
    public Action<MatchManager> whenStarted;
    private bool againstTheGaffer;
    private string gaffer = AIManager.GafferPersona;

    private IEnumerator RunMatch(int halfMinutes, int halves, int seed, ManagerTactics home, ManagerTactics away, float humanPace = 0f)
    {
        // The report collects gameplay errors, so one error must not cut the match short.
        LogAssert.ignoreFailingMessages = true;
        random = UnityEngine.Random.state;
        createdApp = ApplicationManager.Instance == null;
        ApplicationManager.EnsureInstanceExists();
        app = ApplicationManager.Instance;
        previousSave = app.LastSavedFileName;
        previousMode = app.SelectedRoomGameMode;
        previousExplicit = app.HasExplicitSaveContext;

        player = CpuMatchPlayer.Launch(new CpuMatchOptions
        {
            sourcePath = Path.GetFullPath("Assets/Tests/Fixtures/LegacyMatchRoster.json"),
            outputDirectory = Path.GetFullPath(Path.Combine("TestResults", "CpuMatches",
                $"{DateTime.UtcNow:yyyyMMddTHHmmssZ}-{halves}x{halfMinutes}-seed{seed}")),
            halfMinutes = halfMinutes, halves = halves, seed = seed, homeManager = home, awayManager = away, humanPace = humanPace,
            recordEvents = home == null || recordsEvents, againstTheGaffer = againstTheGaffer, gaffer = gaffer
        });
        if (whenStarted != null) player.Started += whenStarted;
        while (!player.IsDone) yield return null;
        TestContext.WriteLine(player.Report.Summary);
        TestContext.WriteLine(player.ReportPath);
        Assert.That(player.Report.finished, Is.True, player.Report.Summary);
        Assert.That(player.Report.homeDecisions, Is.GreaterThan(0));
        Assert.That(player.Report.awayDecisions, Is.GreaterThan(0));
        Assert.That(player.Report.automaticFallbacks, Is.Zero, "The game made a choice for a CPU");
        Assert.That(player.Report.errorCount, Is.Zero, string.Join("\n", player.Report.firstErrors));
    }

    /// <summary>
    /// Continues the league in TestResults/CpuMatches/League until its last season, or until the given number of
    /// minutes has passed. A file named "stop" in that folder ends it after the current match.
    /// </summary>
    public IEnumerator RunLeague(double minutes)
    {
        LogAssert.ignoreFailingMessages = true;
        random = UnityEngine.Random.state;
        createdApp = ApplicationManager.Instance == null;
        ApplicationManager.EnsureInstanceExists();
        app = ApplicationManager.Instance;
        previousSave = app.LastSavedFileName;
        previousMode = app.SelectedRoomGameMode;
        previousExplicit = app.HasExplicitSaveContext;
        // RunCpuLeagueMac.sh names another folder in this file.
        const string choice = "TestResults/CpuMatches/editor-league.txt";
        string folder = File.Exists(choice) ? File.ReadAllText(choice).Trim() : "TestResults/CpuMatches/League";
        var league = CpuLeagueRunner.Launch(Path.GetFullPath(folder), DateTime.UtcNow.AddMinutes(minutes));
        while (!league.IsDone) yield return null;
        TestContext.WriteLine($"{league.Played} matches, {league.Unfinished} unfinished");
        int played = league.Played, unfinished = league.Unfinished;
        Object.Destroy(league.gameObject);
        Assert.That(played, Is.GreaterThan(0));
        Assert.That(unfinished, Is.Zero);
    }

    public IEnumerator Cleanup()
    {
        if (board != null) yield return board.Cleanup();
        board = null;
        if (player != null)
        {
            Object.Destroy(player.gameObject);
            yield return null;
            // Leave Room while its own temporary save is still active: it writes on close.
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            player = null;
        }
        if (app != null)
        {
            if (previousExplicit) app.SetActiveSaveFilePath(previousSave);
            else
            {
                app.ClearActiveSaveContext();
                app.LastSavedFileName = previousSave;
            }
            app.SetSelectedRoomGameMode(previousMode);
            app.ConsumeRegularFormationRoomLaunch();
            if (createdApp) Object.Destroy(app.gameObject);
            UnityEngine.Random.state = random;
            app = null;
        }
        GameClock.StopStepping();
        LogAssert.ignoreFailingMessages = false;
        yield return null;
    }
}
