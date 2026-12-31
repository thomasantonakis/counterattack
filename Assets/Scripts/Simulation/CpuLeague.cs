using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

/// <summary>
/// A league of CPU managers, kept as files in one folder. Several copies of the game can play in the same
/// league: each one claims a match, writes its result, and whoever finds a season complete starts the next.
/// </summary>
public sealed class CpuLeague
{
    [Serializable]
    public sealed class Settings
    {
        public int seed = 1;
        public int managers = 16, promoted = 4, newcomers = 2;
        /// <summary>Opponents each manager meets in a season, twice each with the squads swapped. 15 is everyone.</summary>
        public int opponents = 15;
        public int halfMinutes = 45, halves = 2;
        /// <summary>1 when the clock runs as if people were choosing. See CpuMatchOptions. 0 for managers who take no time.</summary>
        public float humanPace;
        /// <summary>The most lenient of the game's referees, so that few matches are decided by red cards.</summary>
        public string referee = "Read - 5";
        /// <summary>
        /// Rank by points, or by the average of goal difference and expected-goal difference. A short match has
        /// few goals, so its points are mostly luck.
        /// </summary>
        public bool rankByPoints = true;
        /// <summary>Extra pairs in which last season's winner meets the starting manager, to measure progress.</summary>
        public int benchmarkPairs = 4;
        public int seasons = 1000;
        /// <summary>A claim this old belongs to a copy of the game that was closed.</summary>
        public int abandonedAfterMinutes = 120;
        /// <summary>JSON with the two squads. An absolute path.</summary>
        public string sourcePath;
    }

    [Serializable]
    public sealed class Fixture
    {
        public int number, seed;
        public string home, away;
        /// <summary>Benchmark matches do not count for the table.</summary>
        public bool benchmark;
    }

    [Serializable]
    public sealed class Season
    {
        public int number;
        public List<ManagerTactics> managers = new();
        public List<ManagerTactics> guests = new();
        public List<Fixture> fixtures = new();
        public ManagerTactics Find(string name) => managers.Concat(guests).First(m => m.name == name);
    }

    [Serializable]
    public sealed class Result
    {
        public Fixture fixture;
        /// <summary>False when the match stopped early. It then counts for nobody.</summary>
        public bool finished;
        public string stopReason;
        /// <summary>The side ("Home" or "Away") that had too few players left. It loses 0-3.</summary>
        public string abandonedBy;
        public int homeGoals, awayGoals, errors, actions;
        public float homeExpectedGoals, awayExpectedGoals;
        public double realSeconds;
        /// <summary>For a match that stopped early: who had to do what.</summary>
        public string waitingFor;
        public string playedUtc, gameVersion;
        public Side homeStats, awayStats;
        /// <summary>Moments a person should look at.</summary>
        public List<CpuMatchReview.Flag> flags;
    }

    /// <summary>One team's numbers from a match.</summary>
    [Serializable]
    public sealed class Side
    {
        public int shots, shotsOnTarget, passes, passesCompleted, duels, tacklesWon, yellowCards, redCards, injuries;

        public static Side From(MatchManager.TeamStats stats) => stats == null ? null : new Side
        {
            shots = stats.totalShots, shotsOnTarget = stats.totalShotsOnTarget,
            passes = stats.totalPassesAttempted + stats.totalAerialPassesAttempted,
            passesCompleted = stats.totalPassesCompleted + stats.totalAerialPassesCompleted, duels = stats.totalGroundDuelsInvolved,
            tacklesWon = stats.totalTacklesMade, yellowCards = stats.totalYellowCards, redCards = stats.totalRedCards, injuries = stats.totalInjuries
        };
    }

    [Serializable]
    public sealed class Row
    {
        public string manager;
        public int played, won, drawn, lost, goalsFor, goalsAgainst, points;
        public float expectedFor, expectedAgainst;
        /// <summary>Per match: half goal difference, half expected-goal difference.</summary>
        public float Superiority => played == 0 ? 0f : (goalsFor - goalsAgainst + expectedFor - expectedAgainst) / (2f * played);
        public float PointsPerMatch => played == 0 ? 0f : (float)points / played;
    }

    private const string StartingManager = "Baseline";
    private readonly string folder;
    public Settings Rules { get; }
    public string Folder => folder;

    public CpuLeague(string folder)
    {
        this.folder = Path.GetFullPath(folder);
        Rules = Read<Settings>(Path.Combine(this.folder, "league.json"));
        Rules.halfMinutes = new CpuMatchOptions { halfMinutes = Rules.halfMinutes }.halfMinutes;
        if (Rules.managers < 4 || Rules.managers % 2 != 0) throw new InvalidDataException("A league needs an even number of at least 4 managers");
        if (Rules.promoted < 2 || Rules.promoted + Rules.newcomers > Rules.managers) throw new InvalidDataException("At least 2 managers must be promoted, and promoted plus newcomers must fit");
        if (!File.Exists(Rules.sourcePath)) throw new FileNotFoundException("The league's squads are missing", Rules.sourcePath);
    }

    /// <summary>Someone asked the running copies to stop after their current match.</summary>
    public bool StopRequested => File.Exists(Path.Combine(folder, "stop"));

    // ---- Playing a season ----

    public Season Current()
    {
        int number = 1;
        while (File.Exists(SeasonFile(number + 1))) number++;
        if (!File.Exists(SeasonFile(number))) WriteOnce(SeasonFile(number), FirstSeason(Rules));
        return Read<Season>(SeasonFile(number));
    }

    /// <summary>The next match for this copy of the game, or null when the others are still playing the last ones.</summary>
    public Fixture Claim(Season season)
    {
        Directory.CreateDirectory(MatchFolder(season.number));
        foreach (var fixture in season.fixtures)
        {
            if (File.Exists(ResultFile(season.number, fixture.number))) continue;
            string claim = ResultFile(season.number, fixture.number) + ".claim";
            if (File.Exists(claim))
            {
                if (DateTime.UtcNow - File.GetLastWriteTimeUtc(claim) < TimeSpan.FromMinutes(Rules.abandonedAfterMinutes)) continue;
                // Two copies may both take over an old claim. They then play the same match with the same result.
                File.Delete(claim);
            }
            try
            {
                using (new FileStream(claim, FileMode.CreateNew)) { }
                return fixture;
            }
            catch (IOException) { } // Another copy was faster.
        }
        return null;
    }

    public void Record(Season season, Result result)
    {
        string file = ResultFile(season.number, result.fixture.number);
        WriteOnce(file, result);
        File.Delete(file + ".claim");
    }

    public List<Result> Results(Season season) => season.fixtures.Select(f => ResultFile(season.number, f.number))
        .Where(File.Exists).Select(Read<Result>).ToList();

    /// <summary>Starts the next season when every match of this one has a result.</summary>
    public bool TryAdvance(Season season)
    {
        var results = Results(season);
        if (results.Count < season.fixtures.Count) return false;
        WriteOnce(Path.Combine(folder, $"season-{season.number:000}-table.json"), Table(season, results, Rules.rankByPoints));
        if (season.number >= Rules.seasons) return false;
        WriteOnce(SeasonFile(season.number + 1), NextSeason(Rules, season, results));
        return true;
    }

    public string MatchOutput(Season season, Fixture fixture) => Path.Combine(MatchFolder(season.number), $"{fixture.number:000}");
    public string ReplayFile(int season, int match) => Path.Combine(MatchFolder(season), $"{match:000}.replay.js");
    public bool HasSeason(int number) => File.Exists(SeasonFile(number));
    public Season ReadSeason(int number) => Read<Season>(SeasonFile(number));

    public Result ReadResult(int season, int match)
    {
        string file = ResultFile(season, match);
        return File.Exists(file) ? Read<Result>(file) : null;
    }

    /// <summary>When a copy of the game started this match, or null when nobody did.</summary>
    public DateTime? StartedUtc(int season, int match)
    {
        string claim = ResultFile(season, match) + ".claim";
        return File.Exists(claim) ? File.GetLastWriteTimeUtc(claim) : null;
    }

    private string MatchFolder(int season) => Path.Combine(folder, $"season-{season:000}-matches");
    private string ResultFile(int season, int match) => Path.Combine(MatchFolder(season), $"{match:000}.json");
    private string SeasonFile(int season) => Path.Combine(folder, $"season-{season:000}.json");

    private static T Read<T>(string path) => JsonConvert.DeserializeObject<T>(File.ReadAllText(path));

    /// <summary>The file appears complete or not at all, and the first writer wins.</summary>
    private static void WriteOnce(string path, object value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string draft = path + "." + Guid.NewGuid().ToString("N");
        File.WriteAllText(draft, JsonConvert.SerializeObject(value, Formatting.Indented));
        try { File.Move(draft, path); }
        catch (IOException) when (File.Exists(path)) { File.Delete(draft); }
    }

    // ---- Rules of the league ----

    public static List<Row> Table(Season season, IEnumerable<Result> results, bool byPoints)
    {
        var rows = season.managers.ToDictionary(m => m.name, m => new Row { manager = m.name });
        foreach (var result in results)
        {
            if (!result.finished || result.fixture.benchmark) continue;
            var (home, away) = result.abandonedBy switch { "Home" => (0, 3), "Away" => (3, 0), _ => (result.homeGoals, result.awayGoals) };
            bool abandoned = !string.IsNullOrEmpty(result.abandonedBy);
            float homeChances = abandoned ? home : result.homeExpectedGoals, awayChances = abandoned ? away : result.awayExpectedGoals;
            Add(rows[result.fixture.home], home, away, homeChances, awayChances);
            Add(rows[result.fixture.away], away, home, awayChances, homeChances);
        }
        // A match that did not finish gives nobody points, so managers can have played a different number.
        return rows.Values.OrderByDescending(r => byPoints ? r.PointsPerMatch : r.Superiority)
            .ThenByDescending(r => r.Superiority).ThenBy(r => r.manager, StringComparer.Ordinal).ToList();
    }

    private static void Add(Row row, int scored, int conceded, float expectedFor, float expectedAgainst)
    {
        row.played++;
        row.goalsFor += scored;
        row.goalsAgainst += conceded;
        row.expectedFor += expectedFor;
        row.expectedAgainst += expectedAgainst;
        if (scored > conceded) { row.won++; row.points += 3; }
        else if (scored == conceded) { row.drawn++; row.points++; }
        else row.lost++;
    }

    public static Season FirstSeason(Settings rules)
    {
        var random = new Random(rules.seed);
        var season = new Season { number = 1 };
        var baseline = new ManagerTactics { name = StartingManager };
        season.managers.Add(baseline);
        // Half start close to a manager who already plays sensibly, half start anywhere.
        while (season.managers.Count < rules.managers)
        {
            string name = $"S1-{season.managers.Count:00}";
            season.managers.Add(season.managers.Count <= rules.managers / 2 ? Child(name, baseline, baseline, random) : Newcomer(name, random));
        }
        season.fixtures = Fixtures(rules, season, null, random);
        return season;
    }

    /// <summary>The best stay, most places go to their children and a few to newcomers.</summary>
    public static Season NextSeason(Settings rules, Season season, IReadOnlyCollection<Result> results)
    {
        var random = new Random(unchecked(rules.seed * 7919 + season.number));
        var parents = Table(season, results, rules.rankByPoints).Take(rules.promoted).Select(r => season.Find(r.manager)).ToList();
        var next = new Season { number = season.number + 1 };
        next.managers.AddRange(parents);
        int children = 0;
        while (next.managers.Count < rules.managers)
        {
            string name = $"S{next.number}-{next.managers.Count:00}";
            if (next.managers.Count >= rules.managers - rules.newcomers) next.managers.Add(Newcomer(name, random));
            else
            {
                // Every parent gets its turn, with a partner drawn from the others.
                int first = children++ % parents.Count, second = random.Next(parents.Count - 1);
                next.managers.Add(Child(name, parents[first], parents[second >= first ? second + 1 : second], random));
            }
        }
        if (parents[0].name != StartingManager && next.managers.All(m => m.name != StartingManager))
            next.guests.Add(new ManagerTactics { name = StartingManager });
        next.fixtures = Fixtures(rules, next, parents[0].name, random);
        return next;
    }

    private static List<Fixture> Fixtures(Settings rules, Season season, string champion, Random random)
    {
        var fixtures = new List<Fixture>();
        void Pair(string one, string other, bool benchmark)
        {
            // Both take each squad once, under the same coin toss.
            int seed = random.Next(1, 1000000);
            fixtures.Add(new Fixture { number = fixtures.Count + 1, seed = seed, home = one, away = other, benchmark = benchmark });
            fixtures.Add(new Fixture { number = fixtures.Count + 1, seed = seed, home = other, away = one, benchmark = benchmark });
        }
        // The usual way to draw up a league: one manager stays in place and the others move round.
        var order = season.managers.Select(m => m.name).OrderBy(_ => random.Next()).ToList();
        int count = order.Count;
        for (int round = 0; round < Math.Min(rules.opponents, count - 1); round++)
        {
            for (int i = 0; i < count / 2; i++) Pair(order[i], order[count - 1 - i], false);
            order.Insert(1, order[count - 1]);
            order.RemoveAt(count);
        }
        if (champion != null && champion != StartingManager)
            for (int i = 0; i < rules.benchmarkPairs; i++) Pair(champion, StartingManager, true);
        return fixtures;
    }

    // ---- New managers ----

    public const int FewestChanges = 4;

    /// <summary>Takes each tactic from one parent or in between, and changes some of them a little.</summary>
    public static ManagerTactics Child(string name, ManagerTactics one, ManagerTactics other, Random random)
    {
        var child = new ManagerTactics { name = name, generation = Math.Max(one.generation, other.generation) };
        var same = Enumerable.Range(0, ManagerTactics.Count).Select(i => (Tactic)i).ToList();
        for (int i = 0; i < ManagerTactics.Count; i++)
        {
            var tactic = (Tactic)i;
            double part = random.Next(3) * .5;
            double value = Math.Log(one[tactic]) * part + Math.Log(other[tactic]) * (1 - part);
            if (random.NextDouble() < .35) { value += .35 * Normal(random); same.Remove(tactic); }
            child[tactic] = (float)Math.Exp(value);
        }
        // A copy of its parent would take a place in the league and teach nothing.
        while (same.Count > ManagerTactics.Count - FewestChanges)
        {
            var tactic = same[random.Next(same.Count)];
            same.Remove(tactic);
            child[tactic] *= (float)Math.Exp(.35 * Normal(random));
        }
        return child;
    }

    public static ManagerTactics Newcomer(string name, Random random)
    {
        var manager = new ManagerTactics { name = name };
        for (int i = 0; i < ManagerTactics.Count; i++) manager[(Tactic)i] = (float)Math.Exp((random.NextDouble() * 2 - 1) * Math.Log(3));
        return manager;
    }

    private static double Normal(Random random)
        => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
}
