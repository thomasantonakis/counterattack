using System;
using System.Linq;

internal static class CampaignFixtureConditions
{
    internal static void Assign(CampaignCalendar calendar, Random random, int throughMatchDay = -1)
    {
        var days = calendar.MatchDays;
        var lastLeagueDays = days.Where(day => day.Stage == CampaignStage.League).Reverse().Take(2).ToArray();
        var lastGroupDay = days.LastOrDefault(day => day.Stage == CampaignStage.GroupStage);
        int lateStart = days.Length * 85 / 100;

        for (int index = 0; index < days.Length; index++)
        {
            var day = days[index];
            if (index <= throughMatchDay)
            {
                foreach (var fixture in day.Fixtures)
                {
                    fixture.Kickoff ??= FixtureLighting.MidAfternoon;
                    fixture.Weather ??= CampaignWeather.Clear;
                }
                continue;
            }

            bool late = index >= lateStart || lastLeagueDays.Contains(day);
            bool groupFinale = day == lastGroupDay;
            if (day.Fixtures.Any(fixture => !fixture.Kickoff.HasValue))
            {
                if (groupFinale)
                {
                    for (int group = 0; group < calendar.Groups.Length; group++)
                    {
                        var members = calendar.Groups[group];
                        var kickoff = late ? FixtureLighting.LateNight : Slot(group, calendar.Groups.Length);
                        foreach (var fixture in day.Fixtures.Where(fixture => members.Contains(fixture.Home.Index)))
                            fixture.Kickoff ??= kickoff;
                    }
                }

                for (int fixtureIndex = 0; fixtureIndex < day.Fixtures.Length; fixtureIndex++)
                    day.Fixtures[fixtureIndex].Kickoff ??= late ? FixtureLighting.LateNight : Slot(fixtureIndex, day.Fixtures.Length);

                // Resolve the player's fixture before any other result from its shared kickoff.
                if (late || groupFinale)
                    day.Fixtures = day.Fixtures.OrderBy(fixture => fixture.Kickoff)
                        .ThenByDescending(InvolvesPlayer).ToArray();
            }

            // Use each matchday's midpoint so even short calendars sample the season symmetrically.
            double position = (index + 0.5) / days.Length;
            foreach (var fixture in day.Fixtures)
            {
                var weather = WeatherAt(position, random.Next(100));
                fixture.Weather ??= weather;
            }
        }
    }

    private static FixtureLighting Slot(int index, int count) =>
        (FixtureLighting)(count < 3 ? 3 - count + index : index * 3 / count);

    private static bool InvolvesPlayer(CampaignFixture fixture) =>
        IsPlayer(fixture.Home) || IsPlayer(fixture.Away);

    private static bool IsPlayer(CampaignEntrant entrant) =>
        entrant.Kind == CampaignEntrantKind.Team && entrant.Index == CampaignDraft.HumanTeamIndex;

    internal static CampaignWeather WeatherAt(double position, int roll)
    {
        if (position >= 0.45 && position < 0.55)
            return roll < 60 ? CampaignWeather.Snow : roll < 80 ? CampaignWeather.Rain : CampaignWeather.Clear;
        if (position >= 0.25 && position < 0.75)
            return roll < 10 ? CampaignWeather.Snow : roll < 50 ? CampaignWeather.Rain : CampaignWeather.Clear;
        return roll < 15 ? CampaignWeather.Rain : CampaignWeather.Clear;
    }
}
