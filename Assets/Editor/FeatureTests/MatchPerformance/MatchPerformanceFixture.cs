using System;
using System.Collections;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Times the work that every click, roll, move and idle second costs in a real Room.</summary>
public sealed class MatchPerformanceFixture
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly CpuMatchPlayerFixture matches = new();
    private readonly StringBuilder numbers = new();

    /// <summary>
    /// The same seed plays the same match, so the event logs of two versions can be compared line by line.
    /// The costs are taken at the kick-off and again when the log is long.
    /// </summary>
    public IEnumerator RunMeasuredMatch(int seed, bool withLog)
    {
        matches.recordsEvents = withLog;
        matches.whenStarted = match => Measure("kick-off", match);
        yield return matches.RunQuickMatch(15, 1, seed);
        Measure("full time", MatchManager.Instance);
        TestContext.WriteLine(numbers.ToString());
    }

    /// <summary>The remembered players are always the ones a search finds, and are only searched for after a change.</summary>
    public IEnumerator RunRememberedPlayers()
    {
        void Same(string when) => Assert.That(PlayerToken.InLoadedScenes(),
            Is.EquivalentTo(Object.FindObjectsByType<PlayerToken>(FindObjectsInactive.Include)), when);
        Scene before = SceneManager.GetActiveScene(), scene = SceneManager.CreateScene("Players");
        try
        {
            GameObject Make(string name, bool active = true)
            {
                var item = new GameObject(name);
                item.SetActive(active);
                SceneManager.MoveGameObjectToScene(item, scene);
                return item;
            }
            Same("before anyone");
            var first = Make("first").AddComponent<PlayerToken>();
            Same("a new player");
            Assert.That(PlayerToken.InLoadedScenes(), Contains.Item(first));
            Assert.That(PlayerToken.InLoadedScenes(), Is.SameAs(PlayerToken.InLoadedScenes()), "nothing changed, so no search");
            first.gameObject.SetActive(false);
            Same("on the bench");
            // A player made under a hidden parent never wakes up. The roster gives him his name.
            var hidden = Make("hidden", false).AddComponent<PlayerToken>();
            hidden.InitializeAttributesFromRoster(new MatchManager.RosterPlayer { name = "Hidden" }, 12);
            Same("made while hidden");
            var copy = Object.Instantiate(first.gameObject, first.transform.parent);
            SceneManager.MoveGameObjectToScene(copy, scene);
            copy.SetActive(true);
            Same("a copy of a benched player");
            Object.Destroy(first.gameObject);
            Same("marked for removal");
            yield return null;
            Same("removed");
            Object.DestroyImmediate(hidden.gameObject);
            Same("removed at once, never awake");
            Object.Destroy(copy.GetComponent<PlayerToken>());
            yield return null;
            Same("only the component removed");
            Make("last").AddComponent<PlayerToken>();
            Same("before the scene closes");
        }
        finally { SceneManager.SetActiveScene(before); }
        yield return SceneManager.UnloadSceneAsync(scene);
        Same("after the scene closed");
    }

    public IEnumerator Cleanup() => matches.Cleanup();

    private void Measure(string moment, MatchManager match)
    {
        numbers.AppendLine($"== {moment}, {match.gameData.events?.Count ?? 0} events");
        Time("state hash", 40, () => Call(match, "ComputeGameplayStateHash"));
        Time("highest sequence", 40, () => match.EnsureGameplayEventLogInitialized());
        Time("instruction", 40, () => Call(match, "CaptureInstructionSnapshotForEvent"));
        Time("find tokens", 40, () => Object.FindObjectsByType<PlayerToken>(FindObjectsInactive.Include));
        var stats = Object.FindAnyObjectByType<MatchStatsUI>(FindObjectsInactive.Include);
        Time("stats panel", 20, () => Call(stats, "UpdateStatsUI"));
        Time("  bind stats", 20, () => Call(stats, "AutoBindDesignerStatsFields"));
        Time("  stat colours", 20, () => Call(stats, "ApplyDesignerStatsTeamColors"));
        var (data, homeStats, awayStats) = (match.gameData.gameSettings, match.gameData.stats.homeTeamStats, match.gameData.stats.awayTeamStats);
        Time("  stat values", 20, () => Call(stats, "UpdateDesignerStatsFields", data.homeTeamName, data.awayTeamName, homeStats, awayStats));
        Time("  bind lineups", 20, () => Call(stats, "AutoBindDesignerLineupFields"));
        Time("  lineup rows", 20, () => Call(stats, "UpdateDesignerLineupRowFields"));
        Time("  both rosters", 20, () => { Call(stats, "BuildLineupRows", true); Call(stats, "BuildLineupRows", false); });
        Time("  scorers", 20, () => stats.UpdateScorersDisplay());
        Time("  hover cards", 20, () => Call(stats, "RefreshHoverCards"));
        Time("debug text", 20, () => Call(GameDebugMonitor.Instance, "UpdateDebugDisplay"));
        if (moment != "kick-off") return;
        var settings = match.gameData.gameSettings;
        (string control, string persona) = (settings.homeTeamControl, settings.homeRoomPersona);
        (settings.homeTeamControl, settings.homeRoomPersona) = ("Human", "AskHuman");
        try
        {
            for (int written = 0; written < 300; written += 100)
                Time($"trace of a person's clicks {written + 1}-{written + 100}", 100,
                    () => RoomAIDecisionTraceService.RecordHumanInput(true, "measured", "MatchPerformance", "consumed"), warm: false);
            Time("  runtime snapshot", 20, () => match.CreateRuntimeSnapshot());
        }
        finally { (settings.homeTeamControl, settings.homeRoomPersona) = (control, persona); }
    }

    private void Time(string what, int times, Action work, bool warm = true)
    {
        if (warm) work();
        var each = new double[times];
        for (int i = 0; i < times; i++)
        {
            var watch = Stopwatch.StartNew();
            work();
            each[i] = watch.Elapsed.TotalMilliseconds;
        }
        Array.Sort(each);
        numbers.AppendLine($"{what,-40} median {each[times / 2],8:0.000} ms   slowest {each[times - 1],8:0.000} ms");
    }

    private static object Call(object owner, string method, params object[] arguments)
        => owner.GetType().GetMethods(Hidden).Single(m => m.Name == method && m.GetParameters().Length == arguments.Length).Invoke(owner, arguments);
}
