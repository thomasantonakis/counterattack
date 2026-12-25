using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Plays the matches of a <see cref="CpuLeague"/> one after the other. Start the game with
/// <c>-cpuLeague "/path/to/league"</c>, once per match that should run at the same time.
/// </summary>
public sealed class CpuLeagueRunner : MonoBehaviour
{
    private const string Argument = "-cpuLeague";

    private CpuLeague league;
    private CpuLeagueReport page;
    private DateTime stopAt;
    public bool IsDone { get; private set; }
    public int Played { get; private set; }
    public int Unfinished { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartFromCommandLine()
    {
        var arguments = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(arguments, Argument);
        if (index < 0 || index + 1 >= arguments.Length || Application.isEditor) return;
        Launch(arguments[index + 1], DateTime.MaxValue).quitsWhenDone = true;
    }

    private bool quitsWhenDone;

    /// <param name="stopAt">No match starts after this moment (UTC).</param>
    public static CpuLeagueRunner Launch(string folder, DateTime stopAt)
    {
        var league = new CpuLeague(folder);
        var runner = new GameObject("CPU League").AddComponent<CpuLeagueRunner>();
        DontDestroyOnLoad(runner.gameObject);
        runner.league = league;
        runner.page = new CpuLeagueReport(league);
        runner.stopAt = stopAt;
        runner.StartCoroutine(runner.Run());
        return runner;
    }

    private IEnumerator Run()
    {
        while (!league.StopRequested && DateTime.UtcNow < stopAt)
        {
            var season = league.Current();
            var fixture = league.Claim(season);
            if (fixture != null) yield return Play(season, fixture);
            else if (!league.TryAdvance(season))
            {
                if (season.number >= league.Rules.seasons && league.Results(season).Count == season.fixtures.Count) break;
                yield return new WaitForSecondsRealtime(5f); // Another copy is playing the last match.
            }
        }
        IsDone = true;
        if (quitsWhenDone) Application.Quit();
    }

    private IEnumerator Play(CpuLeague.Season season, CpuLeague.Fixture fixture)
    {
        page.Write(); // Shows the match that starts now.
        string output = league.MatchOutput(season, fixture);
        var player = CpuMatchPlayer.Launch(new CpuMatchOptions
        {
            sourcePath = league.Rules.sourcePath, outputDirectory = output, seed = fixture.seed,
            halfMinutes = league.Rules.halfMinutes, halves = league.Rules.halves, referee = league.Rules.referee, humanPace = league.Rules.humanPace,
            homeManager = season.Find(fixture.home), awayManager = season.Find(fixture.away), recordEvents = false,
            recordingPath = league.ReplayFile(season.number, fixture.number)
        });
        while (!player.IsDone) yield return null;
        var report = player.Report;
        Destroy(player.gameObject);
        // Room writes its save while closing, so it closes before the next match sets another save.
        yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
        league.Record(season, new CpuLeague.Result
        {
            fixture = fixture, finished = report.finished, stopReason = report.stopReason,
            homeGoals = report.homeGoals, awayGoals = report.awayGoals, errors = report.errorCount, actions = report.completedActions,
            homeExpectedGoals = report.homeStats?.totalXGoals ?? 0f, awayExpectedGoals = report.awayStats?.totalXGoals ?? 0f, abandonedBy = report.abandonedBy, realSeconds = report.realSeconds,
            waitingFor = report.WaitingFor, playedUtc = DateTime.UtcNow.ToString("s") + "Z", gameVersion = Application.version,
            homeStats = CpuLeague.Side.From(report.homeStats), awayStats = CpuLeague.Side.From(report.awayStats),
            flags = report.flags
        });
        page.Write();
        Played++;
        if (!report.finished) Unfinished++;
        // Only matches that went wrong are worth keeping; the others can be played again from their seed.
        else if (report.errorCount == 0) Directory.Delete(output, true);
    }
}
