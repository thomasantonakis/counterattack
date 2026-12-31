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
    public void NoChildIsACopyOfItsParent()
    {
        // With one parent used twice, anything that differs was changed for the child.
        var parent = new ManagerTactics { name = "Parent" };
        var random = new System.Random(1);
        for (int child = 0; child < 5000; child++)
        {
            var tactics = CpuLeague.Child("Child", parent, parent, random);
            int changed = Enumerable.Range(0, ManagerTactics.Count).Count(i => System.Math.Abs(tactics[(Tactic)i] / parent[(Tactic)i] - 1) > 1e-5f);
            Assert.That(changed, Is.GreaterThanOrEqualTo(CpuLeague.FewestChanges), $"child {child}");
        }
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
    public void TheReportListsEveryMatchAndSaysWhyOneFroze()
    {
        var league = Open(Rules(r => r.managers = 4));
        var season = league.Current();
        var report = new CpuLeagueReport(league);
        report.Write();
        Assert.That(report.Read().Single().matches, Is.Empty);
        var won = Score(league.Claim(season), 2, 1);
        won.homeStats = new CpuLeague.Side { yellowCards = 3 };
        league.Record(season, won);
        File.WriteAllText(league.ReplayFile(1, won.fixture.number), "showMatch({})");
        var frozen = Score(league.Claim(season), 0, 0);
        frozen.finished = false;
        frozen.stopReason = "Soft lock: nothing changed for 60 game seconds";
        frozen.waitingFor = "Home in MovementPhaseManager: Press [T] to tackle, or \"wait\"";
        league.Record(season, frozen);
        var left = Score(league.Claim(season), 1, 0);
        left.abandonedBy = "Away";
        league.Record(season, left);
        var running = league.Claim(season);

        report.Write();
        var page = report.Read().Single();
        CollectionAssert.AreEqual(new[] { "played", "froze", "abandoned", "running" }, page.matches.Select(m => m.state));
        CollectionAssert.AreEqual(new[] { won, frozen, left }.Select(r => r.fixture.number).Append(running.number), page.matches.Select(m => m.number));
        Assert.That(page.matches[0].replay, Is.EqualTo($"season-001-matches/{won.fixture.number:000}.replay.js"));
        Assert.That(page.matches[1].replay, Is.Null);
        Assert.That(page.matches[1].waitingFor, Is.EqualTo(frozen.waitingFor));
        Assert.That(page.planned, Is.EqualTo(season.fixtures.Count));

        var lines = File.ReadAllLines(Path.Combine(folder, "matches.csv"));
        Assert.That(lines.Length, Is.EqualTo(5));
        Assert.That(lines[2], Does.Contain("froze").And.Contain("\"Home in MovementPhaseManager: Press [T] to tackle, or \"\"wait\"\"\""));
        string list = File.ReadAllText(Path.Combine(folder, "matches.js"));
        Assert.That(list, Does.StartWith("showLeague({").And.EndsWith("})"));
        Assert.That(File.ReadAllText(Path.Combine(folder, "index.html")), Does.Contain("showLeague").And.Contain("showMatch"));
        Assert.That(new CpuLeagueReport(new CpuLeague(folder)).Read().Single().matches.Count, Is.EqualTo(4), "another copy sees the same");
        Assert.That(league.Current().number, Is.EqualTo(1));
    }

    [Test]
    public void ARecordingKeepsOnlyWhatChanged()
    {
        using var board = new GoalkeeperBoxEntryFixture();
        board.Board(1);
        var recording = new CpuMatchRecording { homeTeam = "One" };
        recording.Look(board.match, 1);
        recording.Look(board.match, 2);
        Assert.That(recording.players.Count, Is.EqualTo(4));
        Assert.That(recording.steps.Count, Is.EqualTo(1), "nothing changed on the second look");
        Assert.That(recording.steps[0].m.Count, Is.EqualTo(12));
        var there = board.Hex(12, 3);
        board.Place(board.attacker, there);
        board.ball.PlaceAtCell(there);
        board.match.gameData.stats.homeTeamStats.totalGoals = 1;
        recording.Note('H', "Move");
        recording.Look(board.match, 3.456);
        var step = recording.steps[1];
        CollectionAssert.AreEqual(new[] { recording.players.FindIndex(p => p.name == board.attacker.playerName), 12, 3 }, step.m);
        CollectionAssert.AreEqual(new[] { 12, 3 }, step.b);
        CollectionAssert.AreEqual(new[] { 1, 0 }, step.s);
        CollectionAssert.AreEqual(new[] { "HMove" }, step.e);
        Assert.That(step.t, Is.EqualTo(3.46).Within(.001));

        string path = Path.Combine(folder, "replay.js");
        recording.Write(path);
        string text = File.ReadAllText(path);
        Assert.That(text, Does.StartWith("showMatch({").And.EndsWith("})"));
        var read = JsonConvert.DeserializeObject<CpuMatchRecording>(text.Substring(10, text.Length - 11));
        Assert.That((read.steps.Count, read.players.Count, read.homeTeam), Is.EqualTo((2, 4, "One")));
    }

    [TestCase(10, 15)]
    [TestCase(45, 45)]
    public void ALeagueKnowsHowLongAHalfReallyLasts(int asked, int played)
    {
        File.WriteAllText(Path.Combine(folder, "league.json"), JsonConvert.SerializeObject(new { halfMinutes = asked,
            sourcePath = Path.GetFullPath("Assets/Tests/Fixtures/LegacyMatchRoster.json") }));
        Assert.That(new CpuLeague(folder).Rules.halfMinutes, Is.EqualTo(played));
    }

    [Test]
    public void TheReviewFlagsWhatAPersonShouldSee()
    {
        var match = new CpuMatchRecording { homeTeam = "One", awayTeam = "Two", homeManager = "Ann", awayManager = "Bob", halves = 1, halfMinutes = 10, finished = true };
        match.players.Add(new CpuMatchRecording.Player { name = "Keeper", home = true, keeper = true });
        match.players.Add(new CpuMatchRecording.Player { name = "Forward", number = 9, home = true });
        void Step(double clock, int[] ball, params string[] notes) => match.steps.Add(new CpuMatchRecording.Step { t = clock, c = clock, h = 1,
            m = match.steps.Count == 0 ? new List<int> { 0, -16, 0, 1, 11, 0 } : null, b = ball, e = notes.ToList() });
        Step(0, new[] { 0, 0 });
        Step(8, new[] { 12, 0 }, "GTwo");                                       // Nothing odd: a normal pause and an ordinary goal.
        Step(10, null, "HPress [N] to stand there without tackling (Forward on Back, wins 20%)"); // The home team attacks to the right.
        Step(11, null, "HPress [N] to stand there without tackling (Keeper on Back, wins 20%)");  // Only forwards must tackle there.
        Step(12, null, "APress [N] to stand there without tackling");            // In front of the own goal it may be wise.
        Step(20, null, "Dmovement tackle defender: 5 (Forward)");
        Step(30, new[] { 17, 0 }, "GOne");
        Step(50, new[] { 0, 0 });
        Step(60, null, "APress [X] to wait"); Step(61, null, "APress [X] to wait"); Step(62, null, "APress [X] to wait"); Step(63, null, "APress [X] to wait");
        // Three opponents next to one pass roll one after the other.
        for (int i = 0; i < 4; i++) Step(64 + i, null, "HPress [R] to roll for the ground-pass interaction", "Dpass interception: 2 (Back)");
        Step(75, null, "ESECOND YELLOW · RED CARD: Forward");
        Step(88, null); Step(100, null); Step(112, new[] { 1, 0 });
        var flags = CpuMatchReview.Find(match);
        CollectionAssert.AreEqual(new[] { "stood off", "won high", "pause", "repeats", "red card" }, flags.Select(f => f.kind));
        CollectionAssert.AreEqual(new[] { 2, 5, 6, 8, 16 }, flags.Select(f => f.step));
        Assert.That(flags.All(f => f.level < CpuMatchReview.Broken), Is.True);

        match.finished = false;
        match.stopReason = "Soft lock";
        match.waitingFor = "Home: Press [T]";
        flags = CpuMatchReview.Find(match, 2);
        CollectionAssert.AreEqual(new[] { "errors", "froze" }, flags.Where(f => f.level == CpuMatchReview.Broken).Select(f => f.kind));
        Assert.That(flags[^1].step, Is.EqualTo(match.steps.Count - 1));
        Assert.That(flags[^1].text, Does.Contain("Home: Press [T]"));
        Assert.That(CpuMatchReview.Find(new CpuMatchRecording()), Is.Empty);
    }

    /// <summary>Both managers go on choosing, phases come and go, players shuffle about, and the ball lies still until the end.</summary>
    [TestCase(160, false)]
    [TestCase(300, false)]
    [TestCase(500, true)]
    public void TheReviewFindsAMatchThatGoesInCircles(int choices, bool circles)
    {
        var match = new CpuMatchRecording { homeTeam = "One", awayTeam = "Two", halves = 1, halfMinutes = 15, finished = true };
        match.players.Add(new CpuMatchRecording.Player { name = "Keeper", home = true, keeper = true });
        match.steps.Add(new CpuMatchRecording.Step { h = 1, m = new List<int> { 0, -16, 0 }, b = new[] { 0, 0 } });
        for (int i = 1; i <= choices; i++)
            match.steps.Add(new CpuMatchRecording.Step { t = i * .3, c = i * .3, h = 1, m = i % 9 == 0 ? new List<int> { 0, -16, i % 2 } : null, e = new List<string> { i % 2 == 0 ? "HSelect One" : "APress [X] to end" } });
        var flags = CpuMatchReview.Find(match);
        if (choices < 170)
        {
            Assert.That(flags, Is.Empty, "a long spell of play around a resting ball is normal");
            return;
        }
        CollectionAssert.AreEqual(circles ? new[] { "circles", "ball at rest" } : new[] { "ball at rest" }, flags.Select(f => f.kind));
        Assert.That(flags.All(f => f.step == 0), Is.True);
        Assert.That(flags[0].level == CpuMatchReview.Broken, Is.EqualTo(circles));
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
