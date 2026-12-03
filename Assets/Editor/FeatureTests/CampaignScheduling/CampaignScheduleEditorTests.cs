using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

[Category("CampaignScheduling")]
public sealed class CampaignScheduleEditorTests
{
    [TestCase(4, false)]
    [TestCase(5, false)]
    [TestCase(6, false)]
    [TestCase(7, true)]
    [TestCase(8, true)]
    [TestCase(31, true)]
    public void LeaguePairsEveryTeamAndRecordsOddByes(int count, bool doubleLeague)
    {
        var setup = Setup(CampaignFormat.League, count, doubleLeague);
        var days = Build(setup).MatchDays;
        int cycle = count % 2 == 0 ? count - 1 : count;
        Assert.That(days.Select(day => day.Number), Is.EqualTo(Enumerable.Range(1, cycle * (doubleLeague ? 2 : 1))));
        var fixtures = days.Take(cycle).SelectMany(day => day.Fixtures).ToArray();
        foreach (var day in days)
        {
            Assert.That(day.Stage, Is.EqualTo(CampaignStage.League));
            Assert.That(day.ByeTeams.Length, Is.EqualTo(count % 2));
            Assert.That(day.Fixtures.SelectMany(fixture => new[] { fixture.Home.Index, fixture.Away.Index })
                .Concat(day.ByeTeams), Is.EquivalentTo(Enumerable.Range(0, count)));
        }
        if (count % 2 != 0)
            Assert.That(days.Take(cycle).SelectMany(day => day.ByeTeams), Is.EquivalentTo(Enumerable.Range(0, count)));

        Assert.That(fixtures.Select(fixture => (Math.Min(fixture.Home.Index, fixture.Away.Index),
            Math.Max(fixture.Home.Index, fixture.Away.Index))).Distinct().Count(), Is.EqualTo(count * (count - 1) / 2));
        foreach (int team in Enumerable.Range(0, count))
        {
            int home = fixtures.Count(fixture => fixture.Home.Index == team);
            int away = fixtures.Count(fixture => fixture.Away.Index == team);
            Assert.That(Math.Abs(home - away), Is.LessThanOrEqualTo(1));
        }
        if (doubleLeague)
            for (int day = 0; day < cycle; day++)
                Assert.That(days[cycle + day].Fixtures.Select(fixture => (fixture.Home.Index, fixture.Away.Index)),
                    Is.EquivalentTo(days[day].Fixtures.Select(fixture => (fixture.Away.Index, fixture.Home.Index))));
    }

    [TestCase(8, false, 0, CampaignStage.QuarterFinal)]
    [TestCase(11, true, 3, CampaignStage.QuarterFinal)]
    [TestCase(16, true, 0, CampaignStage.RoundOf16)]
    [TestCase(32, true, 0, CampaignStage.RoundOf32)]
    public void CupUsesByesAndStableWinnerReferences(int count, bool twoLegs, int qualifiers, CampaignStage firstMain)
    {
        var days = Build(Setup(CampaignFormat.KnockoutCup, count, twoLegs: twoLegs)).MatchDays;
        var firstRounds = days.Where(day => day.Leg == 1).ToArray();
        Assert.That(firstRounds.Last().Stage, Is.EqualTo(CampaignStage.Final));
        Assert.That(firstRounds.SelectMany(day => day.Fixtures).Count(), Is.EqualTo(count - 1));
        var qualifying = firstRounds.SingleOrDefault(day => day.Stage == CampaignStage.QualifyingRound);
        Assert.That(qualifying?.Fixtures.Length ?? 0, Is.EqualTo(qualifiers));
        var main = firstRounds.Single(day => day.Stage == firstMain);
        var earlyEntrants = Entrants(main).Where(slot => slot.Kind == CampaignEntrantKind.Team);
        var qualifyingEntrants = qualifying == null ? Array.Empty<CampaignEntrant>() : Entrants(qualifying).ToArray();
        Assert.That(earlyEntrants.Concat(qualifyingEntrants).Select(slot => slot.Index),
            Is.EquivalentTo(Enumerable.Range(0, count)));
        Assert.That(Entrants(main).Count(slot => slot.Kind == CampaignEntrantKind.Winner), Is.EqualTo(qualifiers));
        if (qualifying != null)
            Assert.That(qualifying.ByeTeams, Is.EquivalentTo(earlyEntrants.Select(slot => slot.Index)));
        AssertBracketReferences(days);
        AssertLegs(days, twoLegs);
    }

    [TestCase(4, false, false, false)]
    [TestCase(5, false, false, false)]
    [TestCase(6, false, false, false)]
    [TestCase(7, false, false, true)]
    [TestCase(12, false, true, false)]
    [TestCase(4, true, true, true)]
    [TestCase(5, true, true, true)]
    [TestCase(16, true, true, true)]
    [TestCase(24, true, true, true)]
    public void SeasonEnforcesCalendarSpacing(int count, bool doubles, bool twoLegs, bool fits)
    {
        var setup = Setup(CampaignFormat.Season, count, doubles, twoLegs);
        if (!fits)
        {
            Assert.That(CampaignScheduleBuilder.SeasonCalendarError(setup), Is.Not.Empty);
            Assert.Throws<InvalidDataException>(() => Build(setup));
            return;
        }

        Assert.That(CampaignScheduleBuilder.SeasonCalendarError(setup), Is.Empty);
        var days = Build(setup).MatchDays;
        Assert.That(days[0].Stage, Is.EqualTo(CampaignStage.League));
        Assert.That(days[days.Length - 2].Stage, Is.EqualTo(CampaignStage.Final));
        Assert.That(days.Last().Stage, Is.EqualTo(CampaignStage.League));
        int cycles = doubles ? 2 : 1;
        Assert.That(days.Where(day => day.Stage == CampaignStage.League).Select(day => day.Number),
            Is.EqualTo(Enumerable.Range(1, cycles * (count % 2 == 0 ? count - 1 : count))));

        int lastCup = -1;
        for (int day = 0; day < days.Length; day++)
        {
            if (days[day].Stage == CampaignStage.League) continue;
            if (lastCup >= 0)
            {
                int gap = day - lastCup - 1;
                if (days[day].Stage == days[lastCup].Stage) Assert.That(gap, Is.EqualTo(1));
                else Assert.That(gap, Is.GreaterThanOrEqualTo(2));
            }
            lastCup = day;
        }
        AssertLegs(days, twoLegs);
    }

    [TestCase(26, true, true, new[] { 10, 20, 30, 40, 49 })]
    [TestCase(26, false, false, new[] { 5, 10, 15, 20, 24 })]
    [TestCase(7, false, false, new[] { 2, 4, 6 })]
    public void SeasonSpreadsCupRoundStartsAcrossTheLeague(int count, bool doubles, bool twoLegs, int[] expected)
    {
        var days = Build(Setup(CampaignFormat.Season, count, doubles, twoLegs)).MatchDays;
        int playedLeagueDays = 0;
        var roundStarts = new List<int>();
        foreach (var day in days)
        {
            if (day.Stage == CampaignStage.League) playedLeagueDays++;
            else if (day.Leg == 1) roundStarts.Add(playedLeagueDays);
        }
        Assert.That(roundStarts, Is.EqualTo(expected));
    }

    [TestCase(8, false, true)]
    [TestCase(16, true, false)]
    [TestCase(32, true, true)]
    public void GroupCupsSeedOppositeHalvesAndGiveGroupWinnersTheReturnLeg(int count, bool doubles, bool twoLegs)
    {
        var calendar = Build(Setup(CampaignFormat.GroupAndKnockoutCup, count, doubles, twoLegs));
        AssertGroups(calendar, doubles);
        AssertGroupBracket(calendar, twoLegs);
    }

    [Test]
    public void WorldCupKeepsPlayerCountryAndDrawsOutTwoOtherCountries()
    {
        var nations = CreateNewGameManager.LoadWorldCupNationalities().Distinct().ToArray();
        Assert.That(nations.Length, Is.EqualTo(18));
        var setup = Setup(CampaignFormat.WorldCup, 16);
        setup.InternationalTeam = "Greece";
        var calendar = CampaignScheduleBuilder.Build(setup, nations, new Random(9));
        Assert.That(calendar.Teams[0], Is.EqualTo("Greece"));
        Assert.That(calendar.ExcludedCountries.Length, Is.EqualTo(2));
        Assert.That(calendar.Teams.Concat(calendar.ExcludedCountries), Is.EquivalentTo(nations));
        AssertGroups(calendar, false);
        AssertGroupBracket(calendar, false);
        var playoff = calendar.MatchDays.Single(day => day.Stage == CampaignStage.ThirdPlace);
        var semifinals = calendar.MatchDays.Single(day => day.Stage == CampaignStage.Semifinal);
        Assert.That(Entrants(playoff).Select(slot => (slot.Kind, slot.Index)), Is.EquivalentTo(
            semifinals.Fixtures.Select(tie => (CampaignEntrantKind.Loser, tie.TieId.Value))));
    }

    [Test]
    public void CalendarSurvivesDiskRoundTripAndLegacyWorldCupKeepsItsDraw()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var store = new CampaignSaveStore(folder);
        var setup = Setup(CampaignFormat.WorldCup, 16);
        setup.InternationalTeam = "Greece";
        try
        {
            var slot = store.Create(setup, null, out var saved);
            string calendar = JsonConvert.SerializeObject(saved.Calendar);
            Assert.That(JsonConvert.SerializeObject(store.Load(slot).Calendar), Is.EqualTo(calendar));

            string path = Path.Combine(folder, slot.ToString("N") + ".json");
            var legacy = JObject.Parse(File.ReadAllText(path));
            legacy["version"] = 1;
            legacy.Remove("calendar");
            File.WriteAllText(path, legacy.ToString());
            var first = store.Load(slot).Calendar;
            Assert.That(first.Teams[0], Is.EqualTo("Greece"));
            Assert.That(JsonConvert.SerializeObject(store.Load(slot).Calendar),
                Is.EqualTo(JsonConvert.SerializeObject(first)));
            Assert.That(JObject.Parse(File.ReadAllText(path))["calendar"], Is.Null);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    private static void AssertGroups(CampaignCalendar calendar, bool doubles)
    {
        Assert.That(calendar.Groups.All(group => group.Length == 4), Is.True);
        Assert.That(calendar.Groups.SelectMany(group => group), Is.EquivalentTo(Enumerable.Range(0, calendar.Teams.Length)));
        var days = calendar.MatchDays.Where(day => day.Stage == CampaignStage.GroupStage).ToArray();
        Assert.That(days.Length, Is.EqualTo(doubles ? 6 : 3));
        foreach (var day in days)
        {
            Assert.That(Entrants(day).Select(slot => slot.Index), Is.EquivalentTo(Enumerable.Range(0, calendar.Teams.Length)));
            Assert.That(day.Fixtures.All(fixture => calendar.Groups.Any(group =>
                group.Contains(fixture.Home.Index) && group.Contains(fixture.Away.Index))), Is.True);
        }
    }

    private static void AssertGroupBracket(CampaignCalendar calendar, bool twoLegs)
    {
        var knockout = calendar.MatchDays.Where(day => day.Leg > 0).ToArray();
        var opening = knockout[0];
        int half = opening.Fixtures.Length / 2;
        for (int pair = 0; pair < half; pair++)
        {
            var left = opening.Fixtures[pair];
            var right = opening.Fixtures[pair + half];
            Assert.That(new[] { left.Home, left.Away }.Select(slot => (slot.Index, slot.Place)),
                Is.EquivalentTo(new[] { (2 * pair, 1), (2 * pair + 1, 2) }));
            Assert.That(new[] { right.Home, right.Away }.Select(slot => (slot.Index, slot.Place)),
                Is.EquivalentTo(new[] { (2 * pair + 1, 1), (2 * pair, 2) }));
        }
        var firstLegs = knockout.Where(day => day.Leg == 1 && day.Stage != CampaignStage.ThirdPlace).ToArray();
        for (int round = 1; round < firstLegs.Length; round++)
        {
            Assert.That(Entrants(firstLegs[round]).Select(slot => slot.Index),
                Is.EqualTo(firstLegs[round - 1].Fixtures.Select(tie => tie.TieId.Value)));
        }
        if (twoLegs)
            Assert.That(knockout[1].Fixtures.Select(fixture => fixture.Home.Place), Is.All.EqualTo(1));
        AssertBracketReferences(knockout);
        AssertLegs(knockout, twoLegs);
    }

    private static void AssertBracketReferences(IEnumerable<CampaignMatchDay> days)
    {
        var earlier = new HashSet<int>();
        foreach (var day in days.Where(day => day.Leg == 1))
        {
            foreach (var incoming in Entrants(day).Where(slot => slot.Kind is CampaignEntrantKind.Winner or CampaignEntrantKind.Loser))
                Assert.That(earlier, Does.Contain(incoming.Index));
            foreach (var fixture in day.Fixtures)
                Assert.That(earlier.Add(fixture.TieId.Value), Is.True);
        }
    }

    private static void AssertLegs(IEnumerable<CampaignMatchDay> days, bool twoLegs)
    {
        var rounds = days.Where(day => day.Leg > 0).GroupBy(day => day.Stage);
        foreach (var round in rounds)
        {
            bool hasReturn = twoLegs && round.Key != CampaignStage.Final;
            Assert.That(round.Select(day => day.Leg), Is.EqualTo(hasReturn ? new[] { 1, 2 } : new[] { 1 }));
            if (!hasReturn) continue;
            var first = round.First().Fixtures;
            var second = round.Last().Fixtures;
            Assert.That(second.Select(match => (match.TieId, match.Home, match.Away)),
                Is.EqualTo(first.Select(match => (match.TieId, match.Away, match.Home))));
        }
    }

    private static IEnumerable<CampaignEntrant> Entrants(CampaignMatchDay day) =>
        day.Fixtures.SelectMany(fixture => new[] { fixture.Home, fixture.Away });

    private static CampaignSetup Setup(CampaignFormat format, int count, bool doubles = false, bool twoLegs = false) => new()
    {
        Format = format,
        TeamCount = count,
        TeamName = "Team 0",
        LeagueSchedule = doubles ? CampaignLeagueSchedule.DoubleRoundRobin : CampaignLeagueSchedule.SingleRoundRobin,
        KnockoutSchedule = twoLegs ? CampaignKnockoutSchedule.HomeAndAway : CampaignKnockoutSchedule.Knockout
    };

    private static CampaignCalendar Build(CampaignSetup setup) => CampaignScheduleBuilder.Build(setup,
        Enumerable.Range(0, setup.TeamCount).Select(index => $"Team {index}").ToArray(), new Random(9));
}
