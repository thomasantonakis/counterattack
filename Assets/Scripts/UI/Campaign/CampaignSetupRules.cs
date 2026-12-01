using System;
using System.Collections.Generic;
using System.Linq;
using CounterAttack.Online;

public enum CampaignFormat { League, Season, KnockoutCup, GroupAndKnockoutCup, WorldCup }
public enum CampaignLeagueSchedule { SingleRoundRobin, DoubleRoundRobin }
public enum CampaignKnockoutSchedule { Knockout, HomeAndAway }
public enum CampaignStandingsTieBreaker { AmongTyingTeamsFirst, OverallSeasonFirst }
public enum CampaignMatchTieBreaker { ExtraTimeAndPenalties, Penalties }

public sealed class CampaignSetup
{
    public CampaignFormat Format { get; set; }
    public int TeamCount { get; set; }
    public CampaignLeagueSchedule? LeagueSchedule { get; set; }
    public CampaignKnockoutSchedule? KnockoutSchedule { get; set; }
    public bool AwayGoals { get; set; }
    public CampaignStandingsTieBreaker? StandingsTieBreaker { get; set; }
    public CampaignMatchTieBreaker? MatchTieBreaker { get; set; }
    public int PlayerAssistance { get; set; }
    public string HomeKitId { get; set; }
    public string AwayKitId { get; set; }
    public string ThirdKitId { get; set; }
    public string GoalkeeperKitId { get; set; }
    public SeasonCupDraw CupDraw { get; internal set; }
}

public static class CampaignSetupRules
{
    private static readonly int[] CupTeamCounts = { 8, 16, 32 };
    private const int LeagueMinimum = 4;
    private const int FixedTeamCount = 16;

    public static string FormatName(CampaignFormat format) => format switch
    {
        CampaignFormat.KnockoutCup => "Knockout Cup",
        CampaignFormat.GroupAndKnockoutCup => "Group and Knockout Cup",
        CampaignFormat.WorldCup => "World Cup",
        _ => format.ToString()
    };

    // The bundled draft catalog currently includes all packs for every player.
    public static int AvailableTeamCapacity()
    {
        var cards = OnlineDraftCatalog.Load();
        int goalkeepers = cards.Count(card => card.goalkeeper);
        return TeamCapacity(cards.Length - goalkeepers, goalkeepers);
    }

    public static int TeamCapacity(int outfielders, int goalkeepers) =>
        Math.Min(outfielders / 16, goalkeepers / 2);

    public static int[] TeamCounts(CampaignFormat format, int capacity) => format switch
    {
        CampaignFormat.League or CampaignFormat.Season when capacity >= LeagueMinimum =>
            Enumerable.Range(LeagueMinimum, capacity - LeagueMinimum + 1).ToArray(),
        CampaignFormat.KnockoutCup or CampaignFormat.GroupAndKnockoutCup =>
            CupTeamCounts.Where(count => count <= capacity).ToArray(),
        CampaignFormat.WorldCup when capacity >= FixedTeamCount =>
            new[] { FixedTeamCount },
        _ => Array.Empty<int>()
    };

    public static string CapacityError(CampaignFormat format, int capacity)
    {
        int minimum = format switch
        {
            CampaignFormat.League or CampaignFormat.Season => LeagueMinimum,
            CampaignFormat.WorldCup => FixedTeamCount,
            _ => CupTeamCounts[0]
        };
        return $"{FormatName(format)} needs at least {minimum} teams. Available cards can field {capacity}.";
    }

    public static bool HasLeagueStage(CampaignFormat format) => format != CampaignFormat.KnockoutCup;
    public static bool HasKnockoutStage(CampaignFormat format) => format != CampaignFormat.League;
    public static bool HasStandingsTieBreaker(CampaignFormat format) =>
        HasLeagueStage(format) && format != CampaignFormat.WorldCup;

    public static bool IsGoalkeeperKit(TokenKitPreset kit) =>
        kit != null && kit.Id.StartsWith("gk", StringComparison.OrdinalIgnoreCase);

    public static string FindKitClash(IReadOnlyList<TokenKitPreset> kits)
    {
        for (int first = 0; first < kits.Count; first++)
        {
            if (kits[first] == null) continue;
            for (int second = first + 1; second < kits.Count; second++)
            {
                if (kits[second] == null) continue;
                if (string.Equals(kits[first].Id, kits[second].Id, StringComparison.OrdinalIgnoreCase))
                    return $"Choose different kits. {kits[first].DisplayName} is already selected.";
                if (TokenKitCatalog.GetSimilarityBreakdown(kits[first], kits[second]).IsClash)
                    return $"{kits[first].DisplayName} and {kits[second].DisplayName} clash. Choose a different kit.";
            }
        }

        return string.Empty;
    }

    public static string Validate(CampaignSetup setup, int capacity)
    {
        var allowedCounts = TeamCounts(setup.Format, capacity);
        if (!allowedCounts.Contains(setup.TeamCount))
            return allowedCounts.Length == 0
                ? CapacityError(setup.Format, capacity)
                : "Choose an available team count.";

        if (!ValidOption(setup.LeagueSchedule, HasLeagueStage(setup.Format))
            || !ValidOption(setup.KnockoutSchedule, HasKnockoutStage(setup.Format))
            || !ValidOption(setup.StandingsTieBreaker, HasStandingsTieBreaker(setup.Format))
            || !ValidOption(setup.MatchTieBreaker, HasKnockoutStage(setup.Format)))
            return "Choose the competition settings for this format.";

        if (setup.Format == CampaignFormat.WorldCup
            && (setup.LeagueSchedule != CampaignLeagueSchedule.SingleRoundRobin
                || setup.KnockoutSchedule != CampaignKnockoutSchedule.Knockout))
            return "World Cup uses single round robin and single-match knockout.";

        if (setup.AwayGoals && setup.KnockoutSchedule != CampaignKnockoutSchedule.HomeAndAway)
            return "Away goals are available only for Home & Away ties.";
        if (setup.PlayerAssistance < 1 || setup.PlayerAssistance > 3)
            return "Choose a player assistance level.";

        var kits = new[] { setup.HomeKitId, setup.AwayKitId, setup.ThirdKitId, setup.GoalkeeperKitId }
            .Select(TokenKitCatalog.GetPresetByIdOrAlias).ToArray();
        if (kits.Any(kit => kit == null) || kits.Take(3).Any(IsGoalkeeperKit) || !IsGoalkeeperKit(kits[3]))
            return "Choose home, away, third and goalkeeper kits.";

        return FindKitClash(kits);
    }

    private static bool ValidOption<T>(T? selection, bool required) where T : struct, Enum =>
        required ? selection.HasValue && Enum.IsDefined(typeof(T), selection.Value) : !selection.HasValue;
}
