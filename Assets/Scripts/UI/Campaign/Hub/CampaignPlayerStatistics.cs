using System;
using System.Collections.Generic;
using System.Linq;

public sealed class CampaignPlayerStatistics
{
    public int Appearances { get; set; }
    public int SubstituteAppearances { get; set; }
    public int Consecutive { get; set; }
    [Newtonsoft.Json.JsonIgnore]
    public string AppearanceLabel => SubstituteAppearances == 0 ? Appearances.ToString()
        : $"{Appearances - SubstituteAppearances}({SubstituteAppearances})";
    public int Goals { get; set; }
    public int Assists { get; set; }
    public int YellowCards { get; set; }
    public int RedCards { get; set; }
    public int Injuries { get; set; }
    public int InjuryMatchesRemaining { get; set; }
    public int SuspensionMatchesRemaining { get; set; }
    [Newtonsoft.Json.JsonIgnore]
    public bool IsAvailable => InjuryMatchesRemaining <= 0 && SuspensionMatchesRemaining <= 0 && Consecutive < 4;

    internal bool CanPlay(int jersey) => CampaignDraft.IsGoalkeeperJersey(jersey)
        ? InjuryMatchesRemaining <= 0 && SuspensionMatchesRemaining <= 0 : IsAvailable;

    internal bool IsTired(int jersey) => Consecutive == 3 && !CampaignDraft.IsGoalkeeperJersey(jersey) && CanPlay(jersey);
}

public enum CampaignStatsColumn { Jersey, Player, Appearances, Goals, Assists, Yellow, Red }

public sealed class CampaignStatsSort
{
    public CampaignStatsColumn? Column { get; private set; }
    public bool Descending { get; private set; }

    public void Click(CampaignStatsColumn column)
    {
        if (Column != column)
        {
            Column = column;
            Descending = true;
        }
        else if (Descending) Descending = false;
        else Column = null;
    }

    public IEnumerable<CampaignPlayerStatRow> Order(IEnumerable<CampaignPlayerStatRow> rows)
    {
        var baseline = rows.OrderByDescending(row => (long)row.Stats.Goals + row.Stats.Assists)
            .ThenByDescending(row => row.Stats.Goals)
            .ThenByDescending(row => row.Stats.Assists)
            .ThenBy(row => row.Stats.Appearances)
            .ThenBy(row => row.Player, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Team, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Jersey);
        if (!Column.HasValue) return baseline;
        if (Column == CampaignStatsColumn.Player)
            return Descending ? baseline.OrderByDescending(row => row.Player, StringComparer.OrdinalIgnoreCase)
                : baseline.OrderBy(row => row.Player, StringComparer.OrdinalIgnoreCase);

        int Value(CampaignPlayerStatRow row) => Column switch
        {
            CampaignStatsColumn.Jersey => row.Jersey,
            CampaignStatsColumn.Appearances => row.Stats.Appearances,
            CampaignStatsColumn.Goals => row.Stats.Goals,
            CampaignStatsColumn.Assists => row.Stats.Assists,
            CampaignStatsColumn.Yellow => row.Stats.YellowCards,
            _ => row.Stats.RedCards
        };
        if (Column == CampaignStatsColumn.Appearances)
            return Descending ? baseline.OrderByDescending(Value).ThenBy(row => row.Stats.SubstituteAppearances)
                : baseline.OrderBy(Value).ThenByDescending(row => row.Stats.SubstituteAppearances);
        return Descending ? baseline.OrderByDescending(Value) : baseline.OrderBy(Value);
    }
}

public sealed class CampaignPlayerStatRow
{
    public int Jersey { get; }
    public string Player { get; }
    public string Team { get; }
    public CampaignPlayerStatistics Stats { get; }

    public CampaignPlayerStatRow(int jersey, string player, string team, CampaignPlayerStatistics stats)
    {
        Jersey = jersey;
        Player = player;
        Team = team;
        Stats = stats;
    }
}
