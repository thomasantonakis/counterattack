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
    public readonly string Score, HomeTitle, AwayTitle, HomeSquad, Events, AwaySquad;

    private CampaignFixtureReport(string score, string homeTitle, string awayTitle, string homeSquad, string events, string awaySquad) =>
        (Score, HomeTitle, AwayTitle, HomeSquad, Events, AwaySquad) = (score, homeTitle, awayTitle, homeSquad, events, awaySquad);

    private const string Yellow = "<color=#FFDF65>■</color>";
    private const string Red = "<color=#FF797D>■</color>";
    private const string Injury = "<color=#FF9DA5>+</color>";
    private const string SubOn = "<color=#82E6AA>↑</color>";
    private const string SubOff = "<color=#FFAE82>↓</color>";

    public static CampaignFixtureReport Build(CampaignFixture fixture, string home, string away, string score,
        IReadOnlyDictionary<int, string> homePlayers, IReadOnlyDictionary<int, string> awayPlayers)
    {
        var homeEvents = SideEvents(fixture.HomeTeam);
        var awayEvents = SideEvents(fixture.AwayTeam);
        return new CampaignFixtureReport(score, home, away,
            Squad(fixture.HomeStartingLineup?.Jerseys, fixture.HomeBench, homeEvents, homePlayers),
            $"<b>{home}</b>\n{Summary(homeEvents, homePlayers)}\n\n<b>{away}</b>\n{Summary(awayEvents, awayPlayers)}",
            Squad(fixture.AwayStartingLineup?.Jerseys, fixture.AwayBench, awayEvents, awayPlayers));

        CampaignMatchEvent[] SideEvents(int? team) => (fixture.Events ?? new())
            .Where(entry => entry.Team == team).OrderBy(entry => entry.Minute).ToArray();
    }

    private static string Squad(int[] starters, int[] bench, CampaignMatchEvent[] events, IReadOnlyDictionary<int, string> players)
    {
        return $"<b>Starting XI</b>\n{List(starters)}\n\n<b>Bench</b>\n{List(bench)}";

        string List(int[] jerseys)
        {
            if (jerseys == null) return "Squad data unavailable";
            if (jerseys.All(jersey => jersey <= 0)) return "–";
            return string.Join("\n", jerseys.Where(jersey => jersey > 0).Select(jersey =>
            {
                var icons = events.Select(entry => Icon(entry, jersey)).Where(icon => icon.Length > 0);
                return $"<b>{jersey,2}</b>  {Name(players, jersey)}  {string.Join(" ", icons)}";
            }));
        }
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
        var lines = events.Where(entry => entry.Kind != CampaignMatchEventKind.Substitution)
            .GroupBy(entry => (Player: entry.PlayerLabel ?? Name(players, entry.Jersey), Goal: entry.Kind == CampaignMatchEventKind.Goal))
            .OrderByDescending(group => group.Key.Goal)
            .Select(group => $"{group.Key.Player}  {string.Join(", ", group.Select(Detail))}").ToArray();
        return lines.Length > 0 ? string.Join("\n", lines) : "–";

        string Detail(CampaignMatchEvent entry)
        {
            string minute = entry.MinuteLabel ?? $"{entry.Minute}′";
            return entry.Kind switch
            {
                CampaignMatchEventKind.Goal when entry.Penalty => $"{minute} (p)",
                CampaignMatchEventKind.Goal when entry.AssistJersey is int assist => $"{minute} ({Name(players, assist)})",
                CampaignMatchEventKind.YellowCard => $"{minute} {Yellow} Yellow",
                CampaignMatchEventKind.RedCard => $"{minute} {Red} Red",
                CampaignMatchEventKind.Injury => $"{minute} {Injury} Injury",
                _ => minute
            };
        }
    }

    private static string Name(IReadOnlyDictionary<int, string> players, int jersey) =>
        players.TryGetValue(jersey, out string name) ? name : $"#{jersey}";
}
