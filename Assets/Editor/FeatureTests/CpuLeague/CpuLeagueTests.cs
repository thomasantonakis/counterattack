using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;

public sealed class CpuLeagueTests
{
    private string folder;

    [SetUp]
    public void SetUp()
    {
        folder = Path.Combine(Path.GetTempPath(), "cpu-league-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
    }

    [TearDown] public void TearDown() => Directory.Delete(folder, true);

    private CpuLeague.Settings Rules(Action<CpuLeague.Settings> change = null)
    {
        var rules = new CpuLeague.Settings { managers = 6, promoted = 2, newcomers = 1, opponents = 5, benchmarkPairs = 1,
            sourcePath = Path.GetFullPath("Assets/Tests/Fixtures/LegacyMatchRoster.json") };
        change?.Invoke(rules);
        return rules;
    }

    private CpuLeague Open(CpuLeague.Settings rules)
    {
        File.WriteAllText(Path.Combine(folder, "league.json"), JsonConvert.SerializeObject(rules));
        return new CpuLeague(folder);
    }

    private static CpuLeague.Result Score(CpuLeague.Fixture fixture, int home, int away, float homeChances = 0, float awayChances = 0)
        => new() { fixture = fixture, finished = true, homeGoals = home, awayGoals = away, homeExpectedGoals = homeChances, awayExpectedGoals = awayChances };

    [Test]
    public void EveryoneMeetsEveryoneWithBothSquads([Values(4, 16)] int managers)
    {
        var season = CpuLeague.FirstSeason(Rules(r => { r.managers = managers; r.opponents = managers - 1; }));
        Assert.That(season.managers.Select(m => m.name).Distinct().Count(), Is.EqualTo(managers));
        Assert.That(season.fixtures.Count, Is.EqualTo(managers * (managers - 1)));
        Assert.That(season.fixtures.Select(f => (f.home, f.away)).Distinct().Count(), Is.EqualTo(season.fixtures.Count));
        Assert.That(season.fixtures.All(f => f.home != f.away));
        foreach (var pair in season.fixtures.GroupBy(f => string.CompareOrdinal(f.home, f.away) < 0 ? (f.home, f.away) : (f.away, f.home)))
            Assert.That(pair.Select(f => f.seed).Distinct().Count(), Is.EqualTo(1), "Both legs share the coin toss");
    }

    [Test]
    public void ShorterSeasonGivesEveryoneTheSameNumberOfMatches()
    {
        var season = CpuLeague.FirstSeason(Rules(r => { r.managers = 16; r.opponents = 4; }));
        foreach (var manager in season.managers)
            Assert.That(season.fixtures.Count(f => f.home == manager.name || f.away == manager.name), Is.EqualTo(8));
    }

    [Test]
    public void TableUsesPointsOrChancesAndIgnoresUnfinishedMatches()
    {
        var season = CpuLeague.FirstSeason(Rules(r => { r.managers = 4; r.opponents = 3; }));
        string a = season.managers[0].name, b = season.managers[1].name, c = season.managers[2].name;
        CpuLeague.Fixture Match(string home, string away, bool benchmark = false) => new() { home = home, away = away, benchmark = benchmark };
        var results = new List<CpuLeague.Result>
        {
            Score(Match(a, b), 1, 0, .2f, 2f), Score(Match(c, a), 0, 0, 1f, .1f),
            Score(Match(b, a, true), 9, 0), new() { fixture = Match(b, a), finished = false, homeGoals = 9 }
        };
        var points = CpuLeague.Table(season, results, true);
        Assert.That(points[0].manager, Is.EqualTo(a));
        Assert.That((points[0].played, points[0].won, points[0].drawn, points[0].points, points[0].goalsFor), Is.EqualTo((2, 1, 1, 4, 1)));
        var chances = CpuLeague.Table(season, results, false);
        Assert.That(chances[0].manager, Is.EqualTo(c), "Better chances than its opponent");
        Assert.That(chances.Single(r => r.manager == b).goalsFor, Is.Zero);
        var walkover = Score(Match(b, c), 5, 0, 3f, 0f);
        walkover.abandonedBy = "Home";
        var table = CpuLeague.Table(season, new[] { walkover }, true);
        Assert.That((table[0].manager, table[0].goalsFor, table[0].goalsAgainst), Is.EqualTo((c, 3, 0)), "Too few players left loses");
    }

    [Test]
    public void BestManagersStayAndTheRestIsReplaced()
    {
        var rules = Rules(r => { r.managers = 16; r.promoted = 4; r.newcomers = 2; r.opponents = 15; });
        var season = CpuLeague.FirstSeason(rules);
        // The later a manager is in the list, the more it wins.
        int Rank(string name) => season.managers.FindIndex(m => m.name == name);
        var results = season.fixtures.Select(f => Score(f, Rank(f.home), Rank(f.away))).ToList();
        var next = CpuLeague.NextSeason(rules, season, results);
        CollectionAssert.AreEqual(season.managers.Skip(12).Reverse().Select(m => m.name), next.managers.Take(4).Select(m => m.name));
        Assert.That(next.managers.Count, Is.EqualTo(16));
        Assert.That(next.managers.Select(m => m.name).Distinct().Count(), Is.EqualTo(16));
        // Children take each tactic from between their parents, apart from small changes.
        var parents = next.managers.Take(4).ToList();
        int inside = 0, all = 0;
        foreach (var child in next.managers.Skip(4).Take(10))
            for (int i = 0; i < ManagerTactics.Count; i++, all++)
                if (child[(Tactic)i] >= parents.Min(p => p[(Tactic)i]) * .999f && child[(Tactic)i] <= parents.Max(p => p[(Tactic)i]) * 1.001f) inside++;
        Assert.That((float)inside / all, Is.InRange(.6f, .99f));
        Assert.That(next.fixtures.Count(f => f.benchmark), Is.EqualTo(rules.benchmarkPairs * 2));
        Assert.That(next.Find("Baseline")[Tactic.Press], Is.EqualTo(1f));
        Assert.That(JsonConvert.SerializeObject(CpuLeague.NextSeason(rules, season, results)), Is.EqualTo(JsonConvert.SerializeObject(next)),
            "Two copies of the game must draw up the same season");
    }

    [Test]
    public void TwoCopiesShareASeasonWithoutPlayingAMatchTwice()
    {
        var one = Open(Rules(r => r.managers = 4));
        var other = new CpuLeague(folder);
        var season = one.Current();
        Assert.That(JsonConvert.SerializeObject(other.Current()), Is.EqualTo(JsonConvert.SerializeObject(season)));
        var played = new List<int>();
        for (int i = 0; i < season.fixtures.Count; i++)
        {
            Assert.That(one.TryAdvance(season), Is.False);
            var copy = i % 2 == 0 ? one : other;
            var fixture = copy.Claim(season);
            var alsoClaimed = i + 1 < season.fixtures.Count ? (i % 2 == 0 ? other : one).Claim(season) : null;
            if (alsoClaimed != null)
            {
                Assert.That(alsoClaimed.number, Is.Not.EqualTo(fixture.number));
                played.Add(alsoClaimed.number);
                other.Record(season, Score(alsoClaimed, 1, 0));
                i++;
            }
            played.Add(fixture.number);
            copy.Record(season, Score(fixture, 1, 0));
        }
        Assert.That(played.Distinct().Count(), Is.EqualTo(season.fixtures.Count));
        Assert.That(one.Claim(season), Is.Null);
        Assert.That(one.TryAdvance(season), Is.True);
        other.TryAdvance(season);
        Assert.That(other.Current().number, Is.EqualTo(2));
        Assert.That(Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(Path.GetExtension).Distinct(), Is.EqualTo(new[] { ".json" }),
            "No drafts or claims are left");
    }

    [Test]
    public void AMatchLeftByAClosedCopyIsPlayedAfterAll()
    {
        var league = Open(Rules(r => { r.managers = 4; r.abandonedAfterMinutes = 30; }));
        var season = league.Current();
        var left = league.Claim(season);
        Assert.That(league.Claim(season).number, Is.Not.EqualTo(left.number));
        string claim = Directory.GetFiles(folder, $"{left.number:000}.json.claim", SearchOption.AllDirectories).Single();
        File.SetLastWriteTimeUtc(claim, DateTime.UtcNow.AddMinutes(-31));
        Assert.That(league.Claim(season).number, Is.EqualTo(left.number));
    }
}
