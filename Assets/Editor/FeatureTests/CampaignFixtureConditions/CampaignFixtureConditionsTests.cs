using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = System.Random;

[Category("CampaignFixtureConditions")]
public sealed class CampaignFixtureConditionsTests
{
    [TestCase(4, new[] { FixtureLighting.Sunset, FixtureLighting.LateNight })]
    [TestCase(6, new[] { FixtureLighting.MidAfternoon, FixtureLighting.Sunset, FixtureLighting.LateNight })]
    [TestCase(10, new[] { FixtureLighting.MidAfternoon, FixtureLighting.MidAfternoon,
        FixtureLighting.Sunset, FixtureLighting.Sunset, FixtureLighting.LateNight })]
    public void EarlyMatchdaysFillKickoffsInFixtureOrder(int teams, FixtureLighting[] expected)
    {
        var calendar = Build(CampaignFormat.League, teams);
        Assert.That(calendar.MatchDays[0].Fixtures.Select(fixture => fixture.Kickoff), Is.EqualTo(expected));
    }

    [Test]
    public void ClosingSeasonDaysAndFinalTwoLeagueRoundsShareLateKickoff()
    {
        var days = Build(CampaignFormat.Season, 16).MatchDays;
        var lastLeagueDays = days.Where(day => day.Stage == CampaignStage.League).Reverse().Take(2).ToArray();
        int tailStart = days.Length * 85 / 100;
        foreach (var day in days.Skip(tailStart).Concat(lastLeagueDays))
        {
            Assert.That(day.Fixtures.Select(fixture => fixture.Kickoff), Is.All.EqualTo(FixtureLighting.LateNight));
            if (day.Fixtures.Any(IsPlayerFixture)) Assert.That(IsPlayerFixture(day.Fixtures[0]), Is.True);
        }
        Assert.That(days[tailStart - 1].Fixtures.Select(fixture => fixture.Kickoff).Distinct().Count(), Is.GreaterThan(1));
    }

    [Test]
    public void GroupFinaleStartsEachGroupTogetherAndProcessesPlayerBeforeTheOtherGroupFixture()
    {
        var calendar = Build(CampaignFormat.GroupAndKnockoutCup, 16);
        var day = calendar.MatchDays.Last(item => item.Stage == CampaignStage.GroupStage);
        foreach (var group in calendar.Groups)
        {
            var fixtures = day.Fixtures.Where(fixture => group.Contains(fixture.Home.Index)).ToArray();
            Assert.That(fixtures, Has.Length.EqualTo(2));
            Assert.That(fixtures[0].Kickoff, Is.EqualTo(fixtures[1].Kickoff));
            if (group.Contains(CampaignDraft.HumanTeamIndex)) Assert.That(IsPlayerFixture(fixtures[0]), Is.True);
        }
        Assert.That(day.Fixtures.Select(fixture => fixture.Kickoff).Distinct().Count(), Is.EqualTo(3));
    }

    [TestCase(9, CampaignWeather.Rain, CampaignWeather.Snow, CampaignWeather.Snow)]
    [TestCase(10, CampaignWeather.Rain, CampaignWeather.Rain, CampaignWeather.Snow)]
    [TestCase(14, CampaignWeather.Rain, CampaignWeather.Rain, CampaignWeather.Snow)]
    [TestCase(15, CampaignWeather.Clear, CampaignWeather.Rain, CampaignWeather.Snow)]
    [TestCase(49, CampaignWeather.Clear, CampaignWeather.Rain, CampaignWeather.Snow)]
    [TestCase(50, CampaignWeather.Clear, CampaignWeather.Clear, CampaignWeather.Snow)]
    [TestCase(59, CampaignWeather.Clear, CampaignWeather.Clear, CampaignWeather.Snow)]
    [TestCase(60, CampaignWeather.Clear, CampaignWeather.Clear, CampaignWeather.Rain)]
    [TestCase(79, CampaignWeather.Clear, CampaignWeather.Clear, CampaignWeather.Rain)]
    [TestCase(80, CampaignWeather.Clear, CampaignWeather.Clear, CampaignWeather.Clear)]
    public void ScheduleRollUsesAllFiveWeatherBands(int roll, CampaignWeather outer, CampaignWeather shoulder, CampaignWeather middle)
    {
        // Verify the five bands by their placement in a 22-matchday calendar.
        var days = Build(CampaignFormat.League, 11, new WeatherRandom(roll)).MatchDays;
        Assert.That(days, Has.Length.EqualTo(22));
        var expected = Enumerable.Repeat(outer, 5).Concat(Enumerable.Repeat(shoulder, 5))
            .Concat(Enumerable.Repeat(middle, 2)).Concat(Enumerable.Repeat(shoulder, 4))
            .Concat(Enumerable.Repeat(outer, 6)).ToArray();
        for (int day = 0; day < days.Length; day++)
            Assert.That(days[day].Fixtures.Select(fixture => fixture.Weather), Is.All.EqualTo(expected[day]), $"Matchday {day + 1}");
    }

    [Test]
    public void NewCampaignStoresConditionsAndLegacyCalendarKeepsPlayedFixtures()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var store = new CampaignSaveStore(folder);
        try
        {
            var slot = store.Create(WorldCupSetup(), null, out var saved);
            string path = Path.Combine(folder, slot.ToString("N") + ".json");
            var document = JObject.Parse(File.ReadAllText(path));
            var fixtures = document["calendar"]["matchDays"].SelectMany(day => day["fixtures"]).Cast<JObject>().ToArray();
            Assert.That(fixtures.Select(fixture => fixture["kickoff"]?.Type), Is.All.EqualTo(JTokenType.String));
            Assert.That(fixtures.Select(fixture => fixture["weather"]?.Type), Is.All.EqualTo(JTokenType.String));
            Assert.That(JToken.DeepEquals(JObject.FromObject(store.Load(slot).Calendar), JObject.FromObject(saved.Calendar)), Is.True);

            document["currentMatchDay"] = 0;
            foreach (var fixture in fixtures)
            {
                fixture.Remove("kickoff");
                fixture.Remove("weather");
            }
            fixtures[0]["homeGoals"] = 2;
            fixtures[0]["awayGoals"] = 1;
            File.WriteAllText(path, document.ToString());
            var legacy = store.Load(slot);
            Assert.That(legacy.Calendar.MatchDays[0].Fixtures[0].HomeGoals, Is.EqualTo(2));
            Assert.That(legacy.Calendar.MatchDays[0].Fixtures.Select(fixture => fixture.Weather), Is.All.EqualTo(CampaignWeather.Clear));
            Assert.That(legacy.Calendar.MatchDays.Last().Fixtures[0].Kickoff, Is.EqualTo(FixtureLighting.LateNight));
            Assert.That(JToken.DeepEquals(JObject.FromObject(store.Load(slot).Calendar), JObject.FromObject(legacy.Calendar)), Is.True);
            store.Save(slot, legacy);
            Assert.That(JObject.Parse(File.ReadAllText(path))["calendar"]["matchDays"].Last["fixtures"][0]["weather"], Is.Not.Null);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public void AdvancingToGroupFinaleLeavesSimultaneousResultPending()
    {
        var setup = WorldCupSetup();
        var calendar = CampaignScheduleBuilder.Build(setup, CreateNewGameManager.LoadWorldCupNationalities().Distinct().ToArray(),
            new Random(11));
        var save = new CampaignSave { Setup = setup, Calendar = calendar };
        var progress = new CampaignMatchDayProgress(save, _ => 0);
        while (progress.CurrentDay != calendar.MatchDays.Last(day => day.Stage == CampaignStage.GroupStage))
        {
            if (progress.PendingPlayerMatch != null) Assert.That(progress.SimulatePlayer(), Is.True);
            Assert.That(progress.Advance(), Is.True);
        }
        var group = calendar.Groups.Single(teams => teams.Contains(CampaignDraft.HumanTeamIndex));
        var rival = progress.CurrentDay.Fixtures.Single(fixture => group.Contains(fixture.Home.Index) && !IsPlayerFixture(fixture));
        Assert.That(progress.PendingPlayerMatch, Is.Not.Null);
        Assert.That(rival.Played, Is.False);
        Assert.That(progress.SimulatePlayer(), Is.True);
        Assert.That(rival.Played, Is.True);
    }

    [Test]
    public void SnowyFixtureUsesSavedLightingWeatherAndOrangeBallInRoom()
    {
        var setup = WorldCupSetup();
        var calendar = CampaignScheduleBuilder.Build(setup, CreateNewGameManager.LoadWorldCupNationalities().Distinct().ToArray(),
            new WeatherRandom(0));
        var save = new CampaignSave { Setup = setup, Calendar = calendar };
        var progress = new CampaignMatchDayProgress(save, _ => 0);
        while (progress.CurrentDay != calendar.MatchDays[2])
        {
            if (progress.PendingPlayerMatch != null) Assert.That(progress.SimulatePlayer(), Is.True);
            Assert.That(progress.Advance(), Is.True);
        }
        var fixture = progress.PendingPlayerMatch;
        Assert.That(fixture.Weather, Is.EqualTo(CampaignWeather.Snow));
        var room = Activator.CreateInstance(typeof(CampaignRoomMatch), BindingFlags.Instance | BindingFlags.NonPublic, null,
            new object[] { Guid.NewGuid(), save, progress, fixture, null, null, null }, null);
        var buildGame = typeof(CampaignRoomMatch).GetMethod("BuildGame", BindingFlags.Instance | BindingFlags.NonPublic);
        var game = (MatchManager.GameData)buildGame.Invoke(room, new object[] { save });
        Assert.That(game.gameSettings.fixtureLighting, Is.EqualTo(fixture.Kickoff.ToString()));
        Assert.That(game.gameSettings.weatherConditions, Is.EqualTo("Snow"));
        Assert.That(game.gameSettings.ballColor, Is.EqualTo("Orange"));
    }

    [Test]
    public void ScheduleConditionsResolveToNamedClockAndWeatherSprites()
    {
        var asset = Resources.Load<TMP_SpriteAsset>("Sprite Assets/CampaignFixtureIcons");
        Assert.That(asset, Is.Not.Null);
        var formatter = typeof(CampaignHubMenu).GetMethod("ConditionIcons", BindingFlags.Static | BindingFlags.NonPublic);
        var scene = EditorSceneManager.NewPreviewScene();
        var canvas = new GameObject("Condition icon test canvas", typeof(Canvas));
        SceneManager.MoveGameObjectToScene(canvas, scene);
        var labelObject = new GameObject("Condition icon test", typeof(RectTransform), typeof(CanvasRenderer));
        labelObject.transform.SetParent(canvas.transform, false);
        try
        {
            var label = labelObject.AddComponent<TextMeshProUGUI>();
            label.rectTransform.sizeDelta = new Vector2(110, 40);
            foreach (var (kickoff, weather, clock) in new[]
            {
                (FixtureLighting.MidAfternoon, CampaignWeather.Clear, "Clock5"),
                (FixtureLighting.Sunset, CampaignWeather.Rain, "Clock7"),
                (FixtureLighting.LateNight, CampaignWeather.Snow, "Clock9")
            })
            {
                label.text = (string)formatter.Invoke(null, new object[] { new CampaignFixture { Kickoff = kickoff, Weather = weather } });
                label.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                var info = label.textInfo;
                var sprites = info.characterInfo.Take(info.characterCount).Where(character => character.isVisible)
                    .Select(character => character.textElement).OfType<TMP_SpriteCharacter>().Select(sprite => sprite.name);
                Assert.That(sprites, Is.EqualTo(new[] { clock, weather.ToString() }), label.text);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(canvas);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static CampaignSetup WorldCupSetup() => new()
    {
        Format = CampaignFormat.WorldCup, TeamCount = 16, TeamName = "Greece", InternationalTeam = "Greece"
    };

    private static CampaignCalendar Build(CampaignFormat format, int teams, Random random = null) =>
        CampaignScheduleBuilder.Build(new CampaignSetup
        {
            Format = format, TeamCount = teams, LeagueSchedule = CampaignLeagueSchedule.DoubleRoundRobin
        }, Enumerable.Range(0, teams).Select(index => $"Team {index}").ToArray(), random ?? new Random(11));

    private static bool IsPlayerFixture(CampaignFixture fixture) =>
        (fixture.Home.Kind == CampaignEntrantKind.Team && fixture.Home.Index == CampaignDraft.HumanTeamIndex)
        || (fixture.Away.Kind == CampaignEntrantKind.Team && fixture.Away.Index == CampaignDraft.HumanTeamIndex);

    private sealed class WeatherRandom : Random
    {
        private readonly int weather;
        internal WeatherRandom(int weather) : base(11) => this.weather = weather;
        public override int Next(int maxValue) => maxValue == 100 ? weather : base.Next(maxValue);
    }
}
