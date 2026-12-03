using System;
using System.Runtime.Serialization;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

[JsonConverter(typeof(StringEnumConverter))]
public enum CampaignStage
{
    League,
    [EnumMember(Value = "Group Stage")] GroupStage,
    [EnumMember(Value = "Qualifying Round")] QualifyingRound,
    [EnumMember(Value = "Round of 32")] RoundOf32,
    [EnumMember(Value = "Round of 16")] RoundOf16,
    [EnumMember(Value = "Quarter Final")] QuarterFinal,
    Semifinal,
    [EnumMember(Value = "Third Place")] ThirdPlace,
    Final
}

[JsonConverter(typeof(StringEnumConverter))]
public enum CampaignEntrantKind { Team, GroupPlace, Winner, Loser }

// Index identifies a team, group or knockout tie according to Kind. Place is one-based.
public sealed class CampaignEntrant
{
    public CampaignEntrantKind Kind { get; set; }
    public int Index { get; set; }
    public int Place { get; set; }
}

public sealed class CampaignPenaltyKick
{
    public bool Home { get; set; }
    public int Jersey { get; set; }
    public bool Scored { get; set; }
    public bool Decider { get; set; }
}

[JsonConverter(typeof(StringEnumConverter))]
public enum CampaignWeather { Clear, Rain, Snow }

public sealed class CampaignFixture
{
    [JsonConverter(typeof(StringEnumConverter))]
    public FixtureLighting? Kickoff { get; set; }
    public CampaignWeather? Weather { get; set; }
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
    public Guid MatchAttempt { get; set; }
    public int? TieId { get; set; }
    public CampaignEntrant Home { get; set; }
    public CampaignEntrant Away { get; set; }
    public int? HomeGoals { get; set; }
    public int? AwayGoals { get; set; }
    public int? HomeTeam { get; set; }
    public int? AwayTeam { get; set; }
    public int? WinnerTeam { get; set; }
    public int? HomePenalties { get; set; }
    public int? AwayPenalties { get; set; }
    public bool ExtraTime { get; set; }
    public CampaignStartingLineup HomeStartingLineup { get; set; }
    public CampaignStartingLineup AwayStartingLineup { get; set; }
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public int[] HomeBench { get; set; }
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public int[] AwayBench { get; set; }
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public List<CampaignPenaltyKick> ShootoutKicks { get; set; }
    public List<CampaignMatchEvent> Events { get; set; } = new();
    [JsonIgnore] public bool Played => HomeGoals.HasValue && AwayGoals.HasValue;
}

public sealed class CampaignMatchDay
{
    public CampaignStage Stage { get; set; }
    public int Number { get; set; }
    public int Leg { get; set; }
    public CampaignFixture[] Fixtures { get; set; }
    public int[] ByeTeams { get; set; } = Array.Empty<int>();
}

public sealed class CampaignCalendar
{
    // Team indices match saved roster indices. In a World Cup the chosen country occupies index zero.
    public string[] Teams { get; set; }
    public int[][] Groups { get; set; } = Array.Empty<int[]>();
    public string[] ExcludedCountries { get; set; } = Array.Empty<string>();
    public CampaignMatchDay[] MatchDays { get; set; }
}
