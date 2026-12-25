using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using UnityEngine;

/// <summary>
/// Keeps a page (index.html) and a list (matches.csv) in the league folder: every match, the ones that froze, the
/// tables, and a replay of each recorded match.
/// </summary>
public sealed class CpuLeagueReport
{
    [Serializable]
    public sealed class Match
    {
        public int season, number, seed;
        public string home, away;
        public bool benchmark;
        /// <summary>"played", "abandoned", "froze" or "running".</summary>
        public string state;
        public int homeGoals, awayGoals, errors;
        public float homeChances, awayChances;
        public CpuLeague.Side homeStats, awayStats;
        public string stopReason, waitingFor, abandonedBy;
        public double realSeconds;
        public string playedUtc, gameVersion;
        /// <summary>From the league folder. Null for matches played before recordings existed.</summary>
        public string replay;
        public List<CpuMatchReview.Flag> flags;
    }

    [Serializable]
    public sealed class SeasonPage
    {
        public int number, planned;
        public List<CpuLeague.Row> table;
        public List<Match> matches;
        /// <summary>How the manager at the top plays.</summary>
        public ManagerTactics leader;
    }

    private readonly CpuLeague league;
    // Seasons and results never change once they are written.
    private readonly Dictionary<int, CpuLeague.Season> seasons = new();
    private readonly Dictionary<(int, int), CpuLeague.Result> results = new();

    public CpuLeagueReport(CpuLeague league) => this.league = league;

    public List<SeasonPage> Read()
    {
        var pages = new List<SeasonPage>();
        for (int number = 1; seasons.ContainsKey(number) || league.HasSeason(number); number++)
        {
            if (!seasons.TryGetValue(number, out var season)) seasons[number] = season = league.ReadSeason(number);
            var page = new SeasonPage { number = number, planned = season.fixtures.Count, matches = new List<Match>() };
            var played = new List<CpuLeague.Result>();
            foreach (var fixture in season.fixtures)
            {
                if (!results.TryGetValue((number, fixture.number), out var result))
                {
                    result = league.ReadResult(number, fixture.number);
                    if (result != null) results[(number, fixture.number)] = result;
                }
                if (result != null) played.Add(result);
                var started = result == null ? league.StartedUtc(number, fixture.number) : null;
                if (result != null || started != null) page.matches.Add(Describe(number, fixture, result, started));
            }
            page.table = CpuLeague.Table(season, played, league.Rules.rankByPoints);
            if (played.Count > 0) page.leader = season.Find(page.table[0].manager);
            pages.Add(page);
        }
        return pages;
    }

    private Match Describe(int season, CpuLeague.Fixture fixture, CpuLeague.Result result, DateTime? started)
    {
        var match = new Match { season = season, number = fixture.number, seed = fixture.seed, home = fixture.home, away = fixture.away,
            benchmark = fixture.benchmark, state = "running", playedUtc = started?.ToString("s", CultureInfo.InvariantCulture) + "Z" };
        if (result == null) return match;
        match.state = !result.finished ? "froze" : string.IsNullOrEmpty(result.abandonedBy) ? "played" : "abandoned";
        match.homeGoals = result.homeGoals;
        match.awayGoals = result.awayGoals;
        match.homeChances = result.homeExpectedGoals;
        match.awayChances = result.awayExpectedGoals;
        match.homeStats = result.homeStats;
        match.awayStats = result.awayStats;
        match.errors = result.errors;
        match.stopReason = result.stopReason;
        match.waitingFor = result.waitingFor;
        match.abandonedBy = result.abandonedBy;
        match.realSeconds = Math.Round(result.realSeconds, 1);
        match.playedUtc = result.playedUtc;
        match.gameVersion = result.gameVersion;
        match.flags = result.flags;
        string replay = league.ReplayFile(season, fixture.number);
        if (File.Exists(replay)) match.replay = Path.GetRelativePath(league.Folder, replay).Replace('\\', '/');
        return match;
    }

    public void Write()
    {
        var pages = Read();
        var rules = league.Rules;
        Replace(Path.Combine(league.Folder, "matches.js"), "showLeague(" + JsonConvert.SerializeObject(new
        {
            writtenUtc = DateTime.UtcNow.ToString("s", CultureInfo.InvariantCulture) + "Z", folder = league.Folder,
            rules = new { rules.managers, rules.promoted, rules.newcomers, rules.opponents, rules.halfMinutes, rules.halves, rules.rankByPoints, rules.seasons, rules.humanPace },
            seasons = pages
        }, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }) + ")");
        Replace(Path.Combine(league.Folder, "matches.csv"), Csv(pages.SelectMany(page => page.matches)));
        WriteViewer(league.Folder);
    }

    /// <summary>The page also shows a single match, from a file named replay.js beside it.</summary>
    public static void WriteViewer(string folder)
    {
        string path = Path.Combine(folder, "index.html");
#if UNITY_EDITOR
        // The file itself, so that a page improved during a long league is used from the next match.
        string page = File.ReadAllText(Path.Combine(Application.dataPath, "Resources/CpuLeague/viewer.html"));
#else
        string page = Resources.Load<TextAsset>("CpuLeague/viewer")?.text;
#endif
        if (page == null || File.Exists(path) && File.ReadAllText(path) == page) return;
        Replace(path, page);
    }

    public static string Csv(IEnumerable<Match> matches)
    {
        var text = new StringBuilder("season,match,home,away,state,home_goals,away_goals,home_chances,away_chances,home_yellow,away_yellow,"
            + "home_red,away_red,benchmark,abandoned_by,stop_reason,waiting_for,flags,errors,real_seconds,played_utc,game_version,seed,replay\n");
        foreach (var match in matches)
        {
            var cells = new object[] { match.season, match.number, match.home, match.away, match.state, match.homeGoals, match.awayGoals,
                match.homeChances, match.awayChances, match.homeStats?.yellowCards, match.awayStats?.yellowCards, match.homeStats?.redCards,
                match.awayStats?.redCards, match.benchmark, match.abandonedBy, match.stopReason, match.waitingFor,
                match.flags == null ? null : string.Join("; ", match.flags.Select(flag => $"{flag.half}:{(int)flag.clock / 60:00}:{(int)flag.clock % 60:00} {flag.kind}")), match.errors,
                match.realSeconds, match.playedUtc, match.gameVersion, match.seed, match.replay };
            text.AppendLine(string.Join(",", cells.Select(Cell)));
        }
        return text.ToString();
    }

    private static string Cell(object value)
    {
        string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        return text.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0 ? text : "\"" + text.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";
    }

    /// <summary>Several copies of the game may write at once. Each file is complete, and the last one stays.</summary>
    private static void Replace(string path, string text)
    {
        string draft = path + "." + Guid.NewGuid().ToString("N");
        File.WriteAllText(draft, text);
        try
        {
            if (File.Exists(path)) File.Replace(draft, path, null);
            else File.Move(draft, path);
        }
        catch (IOException)
        {
            // Another copy was writing. The page is written again after the next match.
            if (File.Exists(draft)) File.Delete(draft);
        }
    }
}
