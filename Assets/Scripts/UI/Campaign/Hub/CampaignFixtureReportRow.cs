using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class CampaignFixtureReportRow : MonoBehaviour, IPointerClickHandler
{
    internal CampaignTableView Table { private get; set; }
    internal Func<CampaignFixtureReport> Report { get; set; }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (Report != null && eventData.button == PointerEventData.InputButton.Left)
            Table.OpenReport(Report());
    }
}

public sealed class CampaignFixtureReport
{
    public readonly string Score;
    public readonly Side Home, Away;
    public readonly bool HasShootout;

    public sealed class Side
    {
        public readonly string Title, Starters, Bench, Goals, Incidents;
        public readonly string[] Kicks;

        internal Side(string title, string starters, string bench, string goals, string incidents, string[] kicks) =>
            (Title, Starters, Bench, Goals, Incidents, Kicks) = (title, starters, bench, goals, incidents, kicks);
    }

    private CampaignFixtureReport(string score, Side home, Side away, bool hasShootout) =>
        (Score, Home, Away, HasShootout) = (score, home, away, hasShootout);

    private const string Yellow = "<color=#FFDF65>■</color>";
    private const string Red = "<color=#FF797D>■</color>";
    private const string Injury = "<color=#FF9DA5>+</color>";
    private const string SubOn = "<color=#82E6AA>↑</color>";
    private const string SubOff = "<color=#FFAE82>↓</color>";

    public static CampaignFixtureReport Build(CampaignFixture fixture, string home, string away,
        IReadOnlyDictionary<int, string> homePlayers, IReadOnlyDictionary<int, string> awayPlayers)
    {
        string score = $"{fixture.HomeGoals} – {fixture.AwayGoals}";
        if (fixture.ExtraTime) score += " (a.e.t.)";
        if (fixture.HomePenalties.HasValue && fixture.AwayPenalties.HasValue)
            score += $" · {fixture.HomePenalties} – {fixture.AwayPenalties} on penalties";
        return new CampaignFixtureReport(score,
            BuildSide(home, fixture.HomeTeam, true, fixture.HomeStartingLineup?.Jerseys, fixture.HomeBench, homePlayers),
            BuildSide(away, fixture.AwayTeam, false, fixture.AwayStartingLineup?.Jerseys, fixture.AwayBench, awayPlayers),
            fixture.HomePenalties.HasValue && fixture.AwayPenalties.HasValue);

        Side BuildSide(string title, int? team, bool isHome, int[] starters, int[] bench, IReadOnlyDictionary<int, string> players)
        {
            var events = (fixture.Events ?? new()).Where(entry => entry.Team == team).OrderBy(entry => entry.Minute).ToArray();
            return new Side(title, Squad("Starting XI", starters, events, players), Squad("Bench", bench, events, players),
                Summary(events.Where(entry => entry.Kind == CampaignMatchEventKind.Goal), players),
                Summary(events.Where(entry => entry.Kind is CampaignMatchEventKind.YellowCard
                    or CampaignMatchEventKind.RedCard or CampaignMatchEventKind.Injury), players),
                (fixture.ShootoutKicks ?? new()).Where(kick => kick.Home == isHome)
                    .Select(kick => FormatKick(kick, isHome, players)).ToArray());
        }
    }

    private static string FormatKick(CampaignPenaltyKick kick, bool home, IReadOnlyDictionary<int, string> players)
    {
        string shooter = kick.Decider ? "Decider" : kick.Jersey > 0 ? Name(players, kick.Jersey) : "–";
        string mark = kick.Scored ? "<sprite name=\"Scored\" tint=1 color=#82E6AA>"
            : "<size=135%><color=#FF797D>×</color></size>";
        mark = $"<mspace=0.85em>{mark}</mspace>";
        return home ? $"{shooter} {mark}" : $"{mark} {shooter}";
    }

    private static string Squad(string title, int[] jerseys, CampaignMatchEvent[] events, IReadOnlyDictionary<int, string> players)
    {
        string heading = $"<color=#8DD8D0>{title}</color>";
        if (jerseys == null) return $"{heading}\nSquad data unavailable";
        var registered = jerseys.Where(jersey => jersey > 0).ToArray();
        if (registered.Length == 0) return $"{heading}\n–";
        var playersWithIcons = registered.Select(jersey =>
        {
            var icons = events.Select(entry => Icon(entry, jersey)).Where(icon => icon.Length > 0);
            return $"{jersey,2}  {Name(players, jersey)}  {string.Join(" ", icons)}";
        });
        return $"{heading}\n{string.Join("\n", playersWithIcons)}";
    }

    private static string Icon(CampaignMatchEvent entry, int jersey)
    {
        if (entry.SubstituteJersey == jersey) return SubOn;
        if (entry.Jersey != jersey) return "";
        return entry.Kind switch
        {
            CampaignMatchEventKind.YellowCard => Yellow,
            CampaignMatchEventKind.RedCard => Red,
            CampaignMatchEventKind.Injury => entry.SubstituteJersey.HasValue ? $"{Injury} {SubOff}" : Injury,
            CampaignMatchEventKind.Substitution => SubOff,
            _ => ""
        };
    }

    private static string Summary(IEnumerable<CampaignMatchEvent> events, IReadOnlyDictionary<int, string> players)
    {
        var lines = events.GroupBy(entry => (entry.Jersey, Player: entry.PlayerLabel ?? Name(players, entry.Jersey)))
            .Select(group => $"{group.Key.Player}  {string.Join(", ", group.Select(Detail))}").ToArray();
        return string.Join("\n", lines);

        string Detail(CampaignMatchEvent entry)
        {
            string minute = entry.MinuteLabel ?? $"{entry.Minute}′";
            return entry.Kind switch
            {
                CampaignMatchEventKind.Goal when entry.Penalty => $"{minute} (p)",
                CampaignMatchEventKind.Goal when entry.AssistJersey is int assist => $"{minute} ({Name(players, assist)})",
                CampaignMatchEventKind.YellowCard => $"{minute} {Yellow}",
                CampaignMatchEventKind.RedCard => $"{minute} {Red}",
                CampaignMatchEventKind.Injury => $"{minute} {Injury}",
                _ => minute
            };
        }
    }

    private static string Name(IReadOnlyDictionary<int, string> players, int jersey) =>
        players.TryGetValue(jersey, out string name) ? name : $"#{jersey}";
}
