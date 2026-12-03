using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public static class CampaignScheduleBuilder
{
    public static int RoundRobinDays(int teamCount) => teamCount - 1 + teamCount % 2;

    public static string SeasonCalendarError(CampaignSetup setup)
    {
        if (setup.Format != CampaignFormat.Season) return string.Empty;
        if (setup.TeamCount < 4) return "Choose at least four teams.";
        bool doubleLeague = setup.LeagueSchedule == CampaignLeagueSchedule.DoubleRoundRobin;
        bool twoLegs = setup.KnockoutSchedule == CampaignKnockoutSchedule.HomeAndAway;
        if (twoLegs && !doubleLeague) return "Home & Away cup ties require a Double Round Robin league.";
        var entry = SeasonCupQualification.ForTeams(setup.TeamCount);
        int roundsBeforeFinal = entry.QualifyingMatchCount > 0 ? 1 : 0;
        for (int size = entry.MainRoundSize; size > 2; size /= 2) roundsBeforeFinal++;
        int requiredDays = 2 + roundsBeforeFinal * (twoLegs ? 3 : 2);
        int leagueDays = RoundRobinDays(setup.TeamCount) * (doubleLeague ? 2 : 1);
        return leagueDays >= requiredDays ? string.Empty
            : $"This cup needs {requiredDays} league matchdays. Choose more teams or Double Round Robin.";
    }

    public static CampaignCalendar Build(CampaignSetup setup, IReadOnlyList<string> teams, Random random)
    {
        string error = SeasonCalendarError(setup);
        if (error.Length > 0) throw new InvalidDataException(error);

        var calendar = new CampaignCalendar();
        bool worldCup = setup.Format == CampaignFormat.WorldCup;
        if (worldCup)
        {
            if (setup.TeamCount != 16 || string.IsNullOrWhiteSpace(setup.InternationalTeam)
                || !teams.Contains(setup.InternationalTeam) || teams.Count < 16)
                throw new InvalidDataException("The World Cup needs 16 eligible countries including the selected country.");
            var otherCountries = Shuffled(teams.Where(team => team != setup.InternationalTeam), random);
            calendar.Teams = new[] { setup.InternationalTeam }.Concat(otherCountries.Take(15)).ToArray();
            calendar.ExcludedCountries = otherCountries.Skip(15).ToArray();
        }
        else
        {
            if (teams.Count != setup.TeamCount || teams.Count < 4)
                throw new InvalidDataException("The campaign teams do not match setup.");
            calendar.Teams = teams.ToArray();
        }

        bool doubleLeague = !worldCup && setup.LeagueSchedule == CampaignLeagueSchedule.DoubleRoundRobin;
        bool twoLegs = !worldCup && setup.KnockoutSchedule == CampaignKnockoutSchedule.HomeAndAway;
        int[] slots = Enumerable.Range(0, calendar.Teams.Length).ToArray();
        switch (setup.Format)
        {
            case CampaignFormat.League:
                calendar.MatchDays = RoundRobin(Shuffled(slots, random), doubleLeague, CampaignStage.League);
                break;
            case CampaignFormat.KnockoutCup:
                var standalone = SeasonCupQualification.ForTeams(slots.Length).Draw(random);
                calendar.MatchDays = Cup(standalone, twoLegs, random);
                break;
            case CampaignFormat.Season:
                var league = RoundRobin(Shuffled(slots, random), doubleLeague, CampaignStage.League);
                var draw = setup.CupDraw ?? SeasonCupQualification.ForTeams(slots.Length).Draw(random);
                calendar.MatchDays = MergeSeason(league, Cup(draw, twoLegs, random));
                break;
            case CampaignFormat.GroupAndKnockoutCup:
            case CampaignFormat.WorldCup:
                if (slots.Length < 8 || (slots.Length & (slots.Length - 1)) != 0)
                    throw new InvalidDataException("Group cups need a power-of-two field of at least eight teams.");
                var groupSlots = Shuffled(slots, random);
                calendar.Groups = Enumerable.Range(0, slots.Length / 4)
                    .Select(index => groupSlots.Skip(index * 4).Take(4).ToArray()).ToArray();
                var groups = calendar.Groups.Select(group => RoundRobin(group, doubleLeague, CampaignStage.GroupStage)).ToArray();
                var groupDays = groups[0].Select((day, index) => Day(CampaignStage.GroupStage, day.Number,
                    groups.SelectMany(group => group[index].Fixtures)));
                var seeds = GroupSeeds(calendar.Groups.Length);
                var bracket = new List<CampaignMatchDay>();
                int nextTie = 1;
                AddBracket(bracket, seeds, twoLegs, worldCup, ref nextTie);
                calendar.MatchDays = groupDays.Concat(bracket).ToArray();
                break;
            default:
                throw new InvalidDataException("Unknown campaign format.");
        }

        CampaignFixtureConditions.Assign(calendar, random);
        return calendar;
    }

    // Fix one slot and rotate the remaining slots. A dummy entrant provides one bye per odd round.
    private static CampaignMatchDay[] RoundRobin(int[] slots, bool doubleLeague, CampaignStage stage)
    {
        var rotation = slots.ToList();
        if (rotation.Count % 2 != 0) rotation.Insert(0, -1);
        int rounds = rotation.Count - 1;
        var days = new List<CampaignMatchDay>();
        for (int round = 0; round < rounds; round++)
        {
            var fixtures = new List<CampaignFixture>();
            var byes = new List<int>();
            for (int pair = 0; pair < rotation.Count / 2; pair++)
            {
                int first = rotation[pair], second = rotation[rotation.Count - 1 - pair];
                if (first < 0 || second < 0)
                {
                    byes.Add(Math.Max(first, second));
                    continue;
                }

                bool swap = pair == 0 ? round % 2 != 0 : pair % 2 == 0;
                fixtures.Add(Fixture(Team(swap ? second : first), Team(swap ? first : second)));
            }
            var day = Day(stage, round + 1, fixtures);
            day.ByeTeams = byes.ToArray();
            days.Add(day);
            int last = rotation[rotation.Count - 1];
            rotation.RemoveAt(rotation.Count - 1);
            rotation.Insert(1, last);
        }
        if (doubleLeague)
        {
            foreach (var first in days.ToArray())
            {
                var reverse = Day(stage, first.Number + rounds, first.Fixtures.Select(Reverse));
                reverse.ByeTeams = first.ByeTeams;
                days.Add(reverse);
            }
        }
        return days.ToArray();
    }

    private static CampaignMatchDay[] Cup(SeasonCupDraw draw, bool twoLegs, Random random)
    {
        var days = new List<CampaignMatchDay>();
        int nextTie = 1;
        var qualifying = draw.QualifyingMatches.Select(pair => Fixture(Team(pair.First), Team(pair.Second), nextTie++)).ToArray();
        if (qualifying.Length > 0)
        {
            AddRound(days, CampaignStage.QualifyingRound, qualifying, twoLegs);
            foreach (var day in days) day.ByeTeams = draw.DirectEntries.ToArray();
        }
        var entrants = draw.DirectEntries.Select(Team).Concat(qualifying.Select(Winner));
        AddBracket(days, Shuffled(entrants, random), twoLegs, false, ref nextTie);
        return days.ToArray();
    }

    private static CampaignEntrant[] GroupSeeds(int groupCount)
    {
        var left = new List<CampaignEntrant>();
        var right = new List<CampaignEntrant>();
        for (int first = 0; first < groupCount; first += 2)
        {
            left.Add(GroupPlace(first, 1));
            left.Add(GroupPlace(first + 1, 2));
            right.Add(GroupPlace(first + 1, 1));
            right.Add(GroupPlace(first, 2));
        }
        return left.Concat(right).ToArray();
    }

    private static void AddBracket(List<CampaignMatchDay> days, CampaignEntrant[] entrants,
        bool twoLegs, bool thirdPlace, ref int nextTie)
    {
        while (entrants.Length >= 2)
        {
            var stage = entrants.Length switch
            {
                32 => CampaignStage.RoundOf32,
                16 => CampaignStage.RoundOf16,
                8 => CampaignStage.QuarterFinal,
                4 => CampaignStage.Semifinal,
                2 => CampaignStage.Final,
                _ => throw new InvalidDataException("Unsupported cup bracket size.")
            };
            bool playTwoLegs = twoLegs && stage != CampaignStage.Final;
            var ties = new CampaignFixture[entrants.Length / 2];
            for (int tie = 0; tie < ties.Length; tie++)
            {
                var first = entrants[2 * tie];
                var second = entrants[2 * tie + 1];
                // Group winners host the return leg of the seeded opening round.
                ties[tie] = playTwoLegs && first.Kind == CampaignEntrantKind.GroupPlace
                    ? Fixture(second, first, nextTie++) : Fixture(first, second, nextTie++);
            }
            AddRound(days, stage, ties, playTwoLegs);
            if (thirdPlace && stage == CampaignStage.Semifinal)
                AddRound(days, CampaignStage.ThirdPlace,
                    new[] { Fixture(Loser(ties[0]), Loser(ties[1]), nextTie++) }, false);
            entrants = ties.Select(Winner).ToArray();
        }
    }

    private static CampaignMatchDay[] MergeSeason(CampaignMatchDay[] league, CampaignMatchDay[] cup)
    {
        var rounds = cup.Take(cup.Length - 1).GroupBy(day => day.Stage).ToArray();
        var leagueGaps = new[] { 1 }.Concat(rounds.Select(round => round.Count() + 1)).ToArray();
        int remaining = league.Length - 1 - leagueGaps.Sum();
        // Allocate spare matchdays to the shortest interval between cup round starts.
        while (remaining-- > 0)
        {
            int shortest = Array.IndexOf(leagueGaps, leagueGaps.Min());
            leagueGaps[shortest]++;
        }

        int nextLeague = leagueGaps[0];
        var calendar = league.Take(nextLeague).ToList();
        for (int index = 0; index < rounds.Length; index++)
        {
            int remainingGap = leagueGaps[index + 1];
            foreach (var leg in rounds[index])
            {
                if (leg.Leg == 2)
                {
                    calendar.Add(league[nextLeague++]);
                    remainingGap--;
                }
                calendar.Add(leg);
            }

            calendar.AddRange(league.Skip(nextLeague).Take(remainingGap));
            nextLeague += remainingGap;
        }
        calendar.Add(cup[cup.Length - 1]);
        calendar.Add(league[nextLeague]);
        return calendar.ToArray();
    }

    private static void AddRound(List<CampaignMatchDay> days, CampaignStage stage,
        CampaignFixture[] fixtures, bool twoLegs)
    {
        var first = Day(stage, 1, fixtures);
        first.Leg = 1;
        days.Add(first);
        if (!twoLegs) return;
        var second = Day(stage, 2, fixtures.Select(Reverse));
        second.Leg = 2;
        days.Add(second);
    }

    private static CampaignMatchDay Day(CampaignStage stage, int number, IEnumerable<CampaignFixture> fixtures) =>
        new() { Stage = stage, Number = number, Fixtures = fixtures.ToArray() };
    private static CampaignFixture Fixture(CampaignEntrant home, CampaignEntrant away, int? tieId = null) =>
        new() { Home = home, Away = away, TieId = tieId };
    private static CampaignFixture Reverse(CampaignFixture fixture) => Fixture(fixture.Away, fixture.Home, fixture.TieId);
    private static CampaignEntrant Team(int index) => new() { Kind = CampaignEntrantKind.Team, Index = index };
    private static CampaignEntrant GroupPlace(int index, int place) =>
        new() { Kind = CampaignEntrantKind.GroupPlace, Index = index, Place = place };
    private static CampaignEntrant Winner(CampaignFixture tie) =>
        new() { Kind = CampaignEntrantKind.Winner, Index = tie.TieId.Value };
    private static CampaignEntrant Loser(CampaignFixture tie) =>
        new() { Kind = CampaignEntrantKind.Loser, Index = tie.TieId.Value };

    private static T[] Shuffled<T>(IEnumerable<T> values, Random random)
    {
        var array = values.ToArray();
        for (int index = array.Length - 1; index > 0; index--)
        {
            int other = random.Next(index + 1);
            (array[index], array[other]) = (array[other], array[index]);
        }
        return array;
    }
}
