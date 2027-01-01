using UnityEngine;
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;  // For JsonConvert
using System.Linq;
using System.Text;
using System.Globalization;
using System.Security.Cryptography;
using TMPro;

public partial class MatchManager : MonoBehaviour
{
    public const int MaxSubstitutionsPerTeam = 3;
    public const int ExtraTimeMaxSubstitutionsPerTeam = MaxSubstitutionsPerTeam + 1;
    private const int StandardHalfDurationMinutes = 45;
    // Older snapshots retain their P/C/L choice; the snapshot-free Room seed is tracked separately.
    private bool kickoffGroundPassOnly = true;
    private bool isEditorDirectPlayFixture;
    private const int StandardNumberOfHalfs = 2;
    private const int ExtraTimeHalfDurationMinutes = 15;
    private const int ExtraTimeHalfs = 2;
    private const string EditorRoomDirectPlayTestSaveFileName = "gv10-dHYf-vRVz-oLwz_2024-11-26_00-28__Single Player__Inverness Caledonian Thistle__Aurora F.C..json";
    private const string EditorRoomDirectPlayWorkingCopyFolderName = "__RoomPlaytests";
    private const string EditorRoomDirectPlayWorkingCopyFileName = "__RoomDirectPlay__gv10-dHYf-vRVz-oLwz_2024-11-26_00-28__Single Player__Inverness Caledonian Thistle__Aurora F.C..json";

    // Define the possible game states
    public enum GameState
    {
        KickOffSetup, // Free movements of Players in each own Half
        PostGoalKickOffSetup,
        KickOffTakerSelection,
        KickoffBlown, // Only a Standard Pass is available
        MovementPhase,
        EndOfMovementPhase,
        StandardPass,
        EndOfStandardPass,
        EndOfFirstTimePass,
        AnyOtherScenario,
        LongBall,
        EndOfLongBall,
        WaitingForThrowInTaker, // An attacker must be chosen to take the throw in
        WaitingForGoalKickFinalThirds, // Both Final Thirds Can Move
        LooseBallPickedUp, // Any type of Loose ball picked up by an outfielder
        SuccessfulTackle,
        BallControl,
        HighPass,
        HighPassCompleted,
        HeaderGeneric,
        HeaderAttackerSelection,
        HeaderChallengeResolved,
        HeaderCompleted,
        FirstTimePassAttackerMovement,
        FirstTimePassDefenderMovement,
        FreeKickKickerSelect,
        FreeKickAttGK,
        FreeKickDefGK1,
        FreeKickAtt1,
        FreeKickAtt2,
        FreeKickAtt3,
        FreeKickDef1,
        FreeKickDef2,
        FreeKickDef3,
        FreeKickDefGK2,
        FreeKickAttMovement3,
        FreeKickDefMovement3,
        FreeKickDefineKicker,
        FreeKickExecution,
        PenaltyKickerSelect,
        PenaltyDef1,
        PenaltyAtt,
        PenaltyDef2,
        PenaltyExecution,
        PenaltyShootoutOrderSelection,
        PenaltyShootoutSetup,
        PenaltyShootoutKickExecution,
        PenaltyShootoutTransition,
        PenaltyShootoutComplete,
        QuickThrow,
        ActivateFinalThirdsAfterSave,
        GoalKick,
        HalfTime,
        MatchEnded,
    }

    public enum MatchActionKind
    {
        None,
        MovementPhase,
        StandardPass,
        FirstTimePass,
        HighPass,
        LongBall,
        Header,
        BallControl,
        Shot,
        Snapshot,
    }

    private enum PendingStopPlayRestartKind
    {
        None,
        CornerKick,
    }
    
    public class GameData
    {
        public int saveSchemaVersion;
        public string createdUtc;
        public string lastSavedUtc;
        public string playSessionId;
        public string playSessionStartedUtc;
        public string sourceSavePath;
        public string sourceSaveSavedAtUtc;
        public int inheritedEventSequence;
        public GameSettings gameSettings;
        [field: System.NonSerialized]
        public Rosters rosters { get; set; }
        public Stats stats;
        public GameLog gameLog;
        public RoomRuntimeSnapshot runtimeSnapshot;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public CampaignMatchCheckpoint campaignMatch { get; set; }
        public KickoffFormationMemory kickoffFormations;
        public MatchOpeningSetup openingSetup;
        public MatchOpeningSetup extraTimeOpeningSetup;
        public PenaltyShootoutSetup penaltyShootoutSetup;
        public int eventLogSchemaVersion;
        public List<GameplayEvent> events;

        public GameData()
        {
            saveSchemaVersion = RoomSaveService.SaveSchemaVersion;
            gameSettings = new GameSettings();
            rosters = new Rosters();
            stats = new Stats();
            gameLog = new GameLog(stats);
            runtimeSnapshot = null;
            eventLogSchemaVersion = GameplayEvent.CurrentSchemaVersion;
            events = new List<GameplayEvent>();
        }
    }

    [Serializable]
    public class GameSettings
    {
        public string gameMode;
        public string homeTeamName;
        public string homeTeamAbbreviation;
        public string awayTeamName;
        public string awayTeamAbbreviation;
        public string homeTeamControl;
        public string awayTeamControl;
        public string homeKit;
        public string awayKit;
        public string homeGKKit;
        public string awayGKKit;
        public string homeDraftPersona;
        public string awayDraftPersona;
        public string defaultDraftPersona;
        public string homeRoomPersona;
        public string awayRoomPersona;
        public string defaultRoomPersona;
        public int playerAssistance;
        public string matchType;
        public string ballColor;
        public string draft;
        public string gkDraft;
        public int halfDuration;
        public int numberOfHalfs;
        public string tiebreaker;
        public string referee;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string refereeKit;
        public string weatherConditions;
        public string fixtureLighting = "MidAfternoon";
        public bool includeTabletopia;
        public bool includeNonTabletopia;
        public bool includeInternationals;
        public bool includeTabletopiaGK;
        public bool includeNonTabletopiaGK;
        public bool includeInternationalsGK;
        public int squadSize;
        // Add other game settings properties as needed
    }

    public class Rosters
    {
        // public List<RosterPlayer> home = new List<RosterPlayer>();
        // public List<RosterPlayer> away = new List<RosterPlayer>();
        public Dictionary<string, RosterPlayer> home = new Dictionary<string, RosterPlayer>();
        public Dictionary<string, RosterPlayer> away = new Dictionary<string, RosterPlayer>();
        // public void LoadFromDictionary()
        // {
        //     home = new List<RosterPlayer>(homeDict.Values);
        //     away = new List<RosterPlayer>(awayDict.Values);
        // }
        // public Dictionary<string, RosterPlayer> home = new Dictionary<string, RosterPlayer>();
        // public Dictionary<string, RosterPlayer> away = new Dictionary<string, RosterPlayer>();
    }

    [Serializable]
    public class RosterPlayer
    {
        public string name;
        public int pace;
        public int dribbling;
        public int heading; // For outfielders
        public int highPass;
        public int resilience;
        public int shooting; // For outfielders
        public int tackling; // For outfielders
        public int aerial; // For goalkeepers
        public int saving; // For goalkeepers
        public int handling; // For goalkeepers
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public bool? isGoalkeeper { get; set; }

        internal RosterPlayer WithGoalkeeperRole(bool goalkeeper)
        {
            var copy = (RosterPlayer)MemberwiseClone();
            copy.isGoalkeeper = goalkeeper;
            return copy;
        }
    }

    [Serializable]
    public class Stats
    {
        public List<PlayerStatsEntry> playerStats = new List<PlayerStatsEntry>();
        public TeamStats homeTeamStats = new TeamStats(); 
        public TeamStats awayTeamStats = new TeamStats();

        public Stats() { }

        public PlayerStats GetPlayerStats(PlayerToken token)
        {
            if (token == null)
            {
                return GetPlayerStats(string.Empty);
            }

            string playerKey = MatchManager.GetStableTokenKey(token);
            var entry = playerStats.Find(p => p.playerKey == playerKey);
            if (entry == null)
            {
                entry = new PlayerStatsEntry
                {
                    playerKey = playerKey,
                    playerName = token.playerName,
                    displayName = token.playerName,
                    teamSide = token.isHomeTeam ? "Home" : "Away",
                    jerseyNumber = token.jerseyNumber,
                    stats = new PlayerStats()
                };
                playerStats.Add(entry);
            }
            else
            {
                entry.playerName = token.playerName;
                entry.displayName = token.playerName;
                entry.teamSide = token.isHomeTeam ? "Home" : "Away";
                entry.jerseyNumber = token.jerseyNumber;
                entry.stats ??= new PlayerStats();
            }

            return entry.stats;
        }

        public PlayerStats GetPlayerStats(string playerName)
        {
            var entry = playerStats.Find(p => string.IsNullOrWhiteSpace(p.playerKey) && p.playerName == playerName);
            if (entry == null && !string.IsNullOrWhiteSpace(playerName))
            {
                List<PlayerStatsEntry> keyedMatches = playerStats
                    .Where(p => !string.IsNullOrWhiteSpace(p.playerKey) && p.playerName == playerName)
                    .ToList();
                if (keyedMatches.Count == 1)
                {
                    keyedMatches[0].stats ??= new PlayerStats();
                    return keyedMatches[0].stats;
                }
            }

            if (entry == null)
            {
                entry = new PlayerStatsEntry
                {
                    playerName = playerName,
                    displayName = playerName,
                    stats = new PlayerStats()
                };
                playerStats.Add(entry);
            }
            else
            {
                entry.displayName = string.IsNullOrWhiteSpace(entry.displayName) ? entry.playerName : entry.displayName;
                entry.stats ??= new PlayerStats();
            }
            return entry.stats;
        }

        public TeamStats GetTeamStats(bool isHomeTeam)
        {
            return isHomeTeam ? homeTeamStats : awayTeamStats;
        }

        public void UpdateTeamStats(bool isHomeTeam)
        {
            TeamStats teamStats = isHomeTeam ? homeTeamStats : awayTeamStats;
            float possessionSeconds = teamStats.totalPossessionSeconds;
            teamStats.Reset();
            // Team clock time cannot be reconstructed from individual player events.
            teamStats.totalPossessionSeconds = possessionSeconds;

            foreach (var player in playerStats)
            {
                bool playerIsHome = string.Equals(player.teamSide, "Home", StringComparison.OrdinalIgnoreCase)
                    || (string.IsNullOrWhiteSpace(player.teamSide) && MatchManager.Instance.IsPlayerInTeam(player.playerName, true));
                if (playerIsHome == isHomeTeam) teamStats.AddPlayerStats(player.stats);
            }
        }
    }

    [Serializable]
    public class PlayerStatsEntry
    {
        public string playerKey;
        public string playerName;
        public string displayName;
        public string teamSide;
        public int jerseyNumber;
        public PlayerStats stats;
    }

    [Serializable]
    public class PlayerStats
    {
        public int goals;
        public int shotsAttempted;
        public int shotsOnTarget;
        public int shotsBlocked;
        public int shotsOffTarget;
        public int shotBlocksAttempted;
        public int shotBlocksMade;
        public int passesAttempted;
        public int passesCompleted;
        public int aerialPassesAttempted;
        public int aerialPassesTargeted;
        public int aerialPassesCompleted;
        public int pacesRan;
        public int assists;
        public int possessionWon;
        public int possessionLost;
        public int groundDuelsInvolved;
        public int groundDuelsWon;
        public int dribblesMade;
        public int tacklesMade;
        public int interceptionsAttempted;
        public int interceptionsMade;
        public int aerialChallengesInvolved;
        public int aerialChallengesWon;
        public int attemptsFaced;
        public int attemptsSaved;
        public int yellowCards;
        public int redCards;
        public int injuries;
        public float xRecoveries;
        public float xDribbles;
        public float xTackles;
        public float xGoals;
        public PlayerStats()
        {
            goals = 0;
            shotsAttempted = 0;
            shotsOnTarget = 0;
            shotsBlocked = 0;
            shotsOffTarget = 0;
            shotBlocksAttempted = 0;
            shotBlocksMade = 0;
            passesAttempted = 0;
            passesCompleted = 0;
            aerialPassesAttempted = 0;
            aerialPassesTargeted = 0;
            aerialPassesCompleted = 0;
            pacesRan = 0;
            assists = 0;
            possessionWon = 0;
            possessionLost = 0;
            groundDuelsInvolved = 0;
            groundDuelsWon = 0;
            dribblesMade = 0;
            tacklesMade = 0;
            interceptionsAttempted = 0;
            interceptionsMade = 0;
            aerialChallengesInvolved = 0;
            aerialChallengesWon = 0;
            attemptsFaced = 0;
            attemptsSaved = 0;
            yellowCards = 0;
            redCards = 0;
            injuries = 0;
            xRecoveries = 0f;
            xDribbles = 0f;
            xTackles = 0f;
            xGoals = 0f;
        }
    }

    [Serializable]
    public class TeamStats
    {
        public int totalGoals;
        public int totalShots;
        public int totalShotsOnTarget;
        public int totalShotsBlocked;
        public int totalShotsOffTarget;
        public int totalShotBlocksAttempted;
        public int totalShotBlocksMade;
        public int totalPassesAttempted;
        public int totalPassesCompleted;
        public int totalAerialPassesAttempted;
        public int totalAerialPassesTargeted;
        public int totalAerialPassesCompleted;
        public int totalPacesRan;
        public int totalGroundDuelsInvolved;
        public int totalGroundDuelsWon;
        public int totalDribblesMade;
        public int totalTacklesMade;
        public int totalInterceptionsAttempted;
        public int totalInterceptionsMade;
        public int totalAerialChallengesInvolved;
        public int totalAerialChallengesWon;
        public int totalYellowCards;
        public int totalRedCards;
        public int totalAssists;
        public int totalInjuries;
        public int totalAttemptsSaved;
        public int totalSubstiutions;
        public int totalPossessionWon;
        public int totalPossessionLost;
        public float totalPossessionSeconds;
        public int totalCorners;
        public float totalXRecoveries;
        public float totalXDribbles;
        public float totalXTackles;
        public float totalXGoals;

        public TeamStats()
        {
            totalGoals = 0;
            totalShots = 0;
            totalShotsOnTarget = 0;
            totalShotsBlocked = 0;
            totalShotsOffTarget = 0;
            totalShotBlocksAttempted = 0;
            totalShotBlocksMade = 0;
            totalPassesAttempted = 0;
            totalPassesCompleted = 0;
            totalAerialPassesAttempted = 0;
            totalAerialPassesTargeted = 0;
            totalAerialPassesCompleted = 0;
            totalPacesRan = 0;
            totalGroundDuelsInvolved = 0;
            totalGroundDuelsWon = 0;
            totalDribblesMade = 0;
            totalTacklesMade = 0;
            totalInterceptionsAttempted = 0;
            totalInterceptionsMade = 0;
            totalAerialChallengesInvolved = 0;
            totalAerialChallengesWon = 0;
            totalYellowCards = 0;
            totalRedCards = 0;
            totalAssists = 0;
            totalInjuries = 0;
            totalAttemptsSaved = 0;
            totalSubstiutions = 0;
            totalPossessionWon = 0;
            totalPossessionLost = 0;
            totalCorners = 0;
            totalXRecoveries = 0f;
            totalXDribbles = 0f;
            totalXTackles = 0f;
            totalXGoals = 0f;
        }
        public void Reset()
        {
            totalPossessionSeconds = 0f;
            totalGoals = 0;
            totalShots = 0;
            totalShotsOnTarget = 0;
            totalShotsBlocked = 0;
            totalShotsOffTarget = 0;
            totalShotBlocksAttempted = 0;
            totalShotBlocksMade = 0;
            totalPassesAttempted = 0;
            totalPassesCompleted = 0;
            totalAerialPassesAttempted = 0;
            totalAerialPassesTargeted = 0;
            totalAerialPassesCompleted = 0;
            totalPacesRan = 0;
            totalGroundDuelsInvolved = 0;
            totalGroundDuelsWon = 0;
            totalDribblesMade = 0;
            totalTacklesMade = 0;
            totalInterceptionsAttempted = 0;
            totalInterceptionsMade = 0;
            totalAerialChallengesInvolved = 0;
            totalAerialChallengesWon = 0;
            totalYellowCards = 0;
            totalRedCards = 0;
            totalAssists = 0;
            totalInjuries = 0;
            totalAttemptsSaved = 0;
            totalSubstiutions = 0;
            totalPossessionWon = 0;
            totalPossessionLost = 0;
            totalCorners = 0;
            totalXRecoveries = 0f;
            totalXDribbles = 0f;
            totalXTackles = 0f;
            totalXGoals = 0f;
        }
        public void AddPlayerStats(PlayerStats stats)
        {
            totalGoals += stats.goals;
            totalShots += stats.shotsAttempted;
            totalShotsOnTarget += stats.shotsOnTarget;
            totalShotsBlocked += stats.shotsBlocked;
            totalShotsOffTarget += stats.shotsOffTarget;
            totalShotBlocksAttempted += stats.shotBlocksAttempted;
            totalShotBlocksMade += stats.shotBlocksMade;
            totalPassesAttempted += stats.passesAttempted;
            totalPassesCompleted += stats.passesCompleted;
            totalAerialPassesAttempted += stats.aerialPassesAttempted;
            totalAerialPassesTargeted += stats.aerialPassesTargeted;
            totalAerialPassesCompleted += stats.aerialPassesCompleted;
            totalPacesRan += stats.pacesRan;
            totalGroundDuelsInvolved += stats.groundDuelsInvolved;
            totalGroundDuelsWon += stats.groundDuelsWon;
            totalDribblesMade += stats.dribblesMade;
            totalTacklesMade += stats.tacklesMade;
            totalInterceptionsAttempted += stats.interceptionsAttempted;
            totalInterceptionsMade += stats.interceptionsMade;
            totalAerialChallengesInvolved += stats.aerialChallengesInvolved;
            totalAerialChallengesWon += stats.aerialChallengesWon;
            totalAssists += stats.assists;
            totalInjuries += stats.injuries;
            totalAttemptsSaved += stats.attemptsSaved;
            totalPossessionWon += stats.possessionWon;
            totalPossessionLost += stats.possessionLost;
            totalYellowCards += stats.yellowCards;
            totalRedCards += stats.redCards;
            totalXRecoveries += stats.xRecoveries;
            totalXDribbles += stats.xDribbles;
            totalXTackles += stats.xTackles;
            totalXGoals += stats.xGoals;
        }
    }

    [Serializable]
    public class GameLog
    {
        [JsonProperty("entries")]
        private List<string> gameLog;

        [JsonIgnore]
        private Stats stats; // Add this

        public GameLog()
        {
            gameLog = new List<string>();
        }

        public GameLog(Stats statsRef)
        {
            gameLog = new List<string>();
            this.stats = statsRef ?? throw new ArgumentNullException(nameof(statsRef)); // Ensure stats is never null
        }

        public void RebindStats(Stats statsRef)
        {
            stats = statsRef ?? throw new ArgumentNullException(nameof(statsRef));
            gameLog ??= new List<string>();
        }

        public void ReplaceEntries(IEnumerable<string> entries)
        {
            gameLog = entries != null
                ? new List<string>(entries)
                : new List<string>();
        }

        public void LogEvent(
            PlayerToken token // the main actor of the action
            , ActionType actionType // on of the loggable actions Enum
            // Optional input
            , int value = 1 // value to be added to stats, defaults to 1, except Paces.
            , PlayerToken connectedToken = null // optional reference to the connected Token 
            , string tackleType = "" // tackle, tackle from behind, reckless tackle, nutmeg
            , string shotType = "" // Shot, Snapshot from outside the box
            , string recoveryType = "" // 
            , string saveType = "" // for a loose ball by - but not handled by - for a corner by - and held by
        )
        {
            if (token == null)
            {
                Debug.LogError("❌ LogEvent ERROR: token is NULL!");
                return;
            }
            if (stats == null)
            {
                Debug.LogError("❌ LogEvent ERROR: stats is NULL!");
                return;
            }
            if (MatchManager.Instance == null || MatchManager.Instance.gameData == null)
            {
                Debug.LogError("❌ LogEvent ERROR: MatchManager.Instance or gameData is NULL!");
                return;
            }
            if (MatchManager.Instance.gameData.gameSettings == null)
            {
                Debug.LogError("❌ LogEvent ERROR: gameSettings is NULL!");
                return;
            }

            string teamName = token.isHomeTeam ? MatchManager.Instance.gameData.gameSettings.homeTeamName 
                                              : MatchManager.Instance.gameData.gameSettings.awayTeamName;

            string logEntry = $"{token.name} ({teamName}) ";

            // ✅ Ensure `connectedToken` isn't NULL before using it
            if (connectedToken != null)
            {
                Debug.Log($"🔍 Connected Token Found: {connectedToken.name}");
            }

            PlayerStats playerStats = stats.GetPlayerStats(token);
            PlayerStats connectedPlayerStats = connectedToken != null ? stats.GetPlayerStats(connectedToken) : null;
            TeamStats teamStats = stats.GetTeamStats(token.isHomeTeam);
            TeamStats connectedTeamStats = connectedToken != null ? stats.GetTeamStats(connectedToken.isHomeTeam) : null;


            switch (actionType)
            {
                case ActionType.Move:
                    logEntry += $"moves {value} paces";
                    playerStats.pacesRan += value;
                    teamStats.totalPacesRan += value;
                    // TODO: convert to km :p
                    break;
                
                case ActionType.PassAttempt:
                    logEntry += "attempts a ground pass";
                    playerStats.passesAttempted += value;
                    teamStats.totalPassesAttempted += value;
                    break;

                case ActionType.KickOffPassAttempt:
                    logEntry += "attempts a kick-off pass";
                    playerStats.passesAttempted += value;
                    teamStats.totalPassesAttempted += value;
                    break;

                case ActionType.PassCompleted:
                    logEntry += "completes a ground pass";
                    playerStats.passesCompleted += value;
                    teamStats.totalPassesCompleted += value;
                    break;

                case ActionType.AerialPassAttempt:
                    logEntry += "attempts an aerial pass";
                    playerStats.aerialPassesAttempted += value;
                    teamStats.totalAerialPassesAttempted += value;
                    break;

                case ActionType.AerialPassTargeted:
                    logEntry += "accurate places an aerial pass";
                    playerStats.aerialPassesTargeted += value;
                    teamStats.totalAerialPassesTargeted += value;
                    break;

                case ActionType.AerialPassCompleted:
                    logEntry += "completes an aerial pass";
                    playerStats.aerialPassesCompleted += value;
                    teamStats.totalAerialPassesCompleted += value;
                    break;

                case ActionType.InterceptionAttempt:
                    logEntry += "attempts an interception";
                    playerStats.interceptionsAttempted += value;
                    teamStats.totalInterceptionsAttempted += value;
                    break;

                case ActionType.InterceptionSuccess:
                    switch (recoveryType)
                    {
                        case "steal":
                            logEntry += connectedToken != null
                                ? $"steals the ball from {connectedToken.name}"
                                : "steals the ball";
                            break;
                        case "standard":
                            logEntry += $"Intercepts a Standard Pass from {connectedToken.name}";
                            break;
                        case "ftp":
                            logEntry += $"Intercepts a First-Time Pass from {connectedToken.name}";
                            break;
                        case "headedpass":
                            logEntry += $"Intercepts a headed Pass from {connectedToken.name}";
                            break;
                        case "long":
                            logEntry += $"Intercepts a Long Pass from {connectedToken.name}";
                            break;
                    }
                    playerStats.interceptionsMade += value;
                    playerStats.possessionWon += value;
                    if (connectedPlayerStats != null)
                    {
                        connectedPlayerStats.possessionLost += value;
                    }
                    teamStats.totalInterceptionsMade += value;
                    teamStats.totalPossessionWon += value;
                    if (connectedTeamStats != null)
                    {
                        connectedTeamStats.totalPossessionLost += value;
                    }
                    break;

                case ActionType.BallRecovery:
                    logEntry += "wins possession";
                    switch (recoveryType)
                    {
                        case "loose":
                            logEntry += " by picking up a loose ball";
                            break;
                        case "tackle":
                            logEntry += $" after tackling {connectedToken.name}";
                            break;
                        case "long":
                            logEntry += $" after a Long Pass from {connectedToken.name}";
                            break;
                        case "high":
                            logEntry += $" after an Inaccurate High Pass from {connectedToken.name}";
                            break;
                        case "freeheader":
                            logEntry += $" after an Inaccurate High Pass from {connectedToken.name}";
                            break;
                        case "header":
                            logEntry += $" in the air from {connectedToken.name}";
                            break;
                        case "shot":
                            logEntry += $" after a shot from {connectedToken.name}";
                            break;
                        case "control":
                            logEntry += $" after a missed ball control from {connectedToken.name}";
                            break;
                        default:
                            logEntry += $"Unknown recoveryType: {recoveryType}";
                            break;
                    }
                    playerStats.possessionWon += value;
                    teamStats.totalPossessionWon += value;
                    if (connectedPlayerStats != null)
                    {
                        connectedPlayerStats.possessionLost += value;
                    }
                    if (connectedTeamStats != null)
                    {
                        connectedTeamStats.totalPossessionLost += value;
                    }
                    break;

                case ActionType.ShotAttempt:
                    switch (shotType)
                    {
                        case "snap":
                            logEntry += $"takes a Snapshot!";
                            break;
                        case "snapO":
                            logEntry += $"takes a Snapshot! from outside the box";
                            break;
                        case "shot":
                            logEntry += $"takes a SHOT!";
                            break;
                        case "header":
                            logEntry += $"takes a headed shot!";
                            break;
                        case "freeKick":
                            logEntry += $"takes a Free Kick shot!";
                            break;
                        case "penalty":
                            logEntry += $"takes a Penalty Kick!";
                            break;
                        case "shot0":
                            logEntry += $"takes a SHOT! from outside the box";
                            break;
                        default:
                            logEntry += $"Unknown ShotType";
                            break;
                    }
                    playerStats.shotsAttempted += value;
                    teamStats.totalShots += value;
                    break;

                case ActionType.ShotOnTarget:
                    logEntry += "completes an attempt on target";
                    playerStats.shotsOnTarget += value;
                    teamStats.totalShotsOnTarget += value;
                    break;

                case ActionType.ShotBlocked:
                    logEntry += connectedToken != null
                        ? $"has a shot blocked by {connectedToken.name}"
                        : "has a shot blocked";
                    playerStats.shotsBlocked += value;
                    teamStats.totalShotsBlocked += value;
                    break;

                case ActionType.ShotBlockAttempt:
                    logEntry += "attempts to block a shot";
                    playerStats.shotBlocksAttempted += value;
                    teamStats.totalShotBlocksAttempted += value;
                    break;

                case ActionType.ShotBlockMade:
                    logEntry += connectedToken != null
                        ? $"blocks a shot from {connectedToken.name}"
                        : "blocks a shot";
                    playerStats.shotBlocksMade += value;
                    teamStats.totalShotBlocksMade += value;
                    break;

                case ActionType.ShotOffTarget:
                    logEntry += "sends an attempt off target";
                    playerStats.shotsOffTarget += value;
                    teamStats.totalShotsOffTarget += value;
                    break;

                case ActionType.GoalScored:
                    logEntry += "scores a goal! ⚽";
                    playerStats.goals += value;
                    teamStats.totalGoals += value;
                    bool isPenaltyGoal = MatchManager.Instance.ConsumeNextGoalIsPenalty();
                    bool suppressAssist = MatchManager.Instance.ConsumeSuppressAssistForNextGoal() || isPenaltyGoal;
                    PlayerToken assistToken = suppressAssist ? null : MatchManager.Instance.PreviousTokenToTouchTheBallOnPurpose;
                    MatchManager.Instance.AddGoal(
                        token,
                        MatchManager.Instance.GetCurrentGoalMinute(),
                        isPenaltyGoal,
                        assistToken,
                        MatchManager.Instance.GetCurrentGoalMinuteLabel());
                    if (
                        assistToken != null &&
                        assistToken != token &&
                        assistToken.isHomeTeam == token.isHomeTeam
                    )
                    {
                        LogEvent(
                            assistToken,
                            ActionType.AssistProvided,
                            connectedToken: token
                        );
                    }
                    break;

                case ActionType.OwnGoalScored:
                    logEntry += "scores an own goal";
                    break;

                case ActionType.AssistProvided:
                    logEntry += "provides the assist for a goal! 🅰️";
                    playerStats.assists += value;
                    teamStats.totalAssists += value;
                    break;

                case ActionType.GroundDuelAttempt:
                    logEntry += "engages in a ground duel";
                    playerStats.groundDuelsInvolved += value;
                    teamStats.totalGroundDuelsInvolved += value;
                    connectedPlayerStats.groundDuelsInvolved += value;
                    connectedTeamStats.totalGroundDuelsInvolved += value;
                    break;

                case ActionType.GroundDuelWon:
                    switch (tackleType)
                    {
                        case "successful":
                            logEntry += $"successful tackle on {connectedToken.name}";
                            break;
                        case "nutmeg":
                            logEntry += $"successful nutmeg on {connectedToken.name}";
                            break;
                        case "keep":
                            logEntry += $"skips past {connectedToken.name}";
                            break;
                        case "foul":
                            logEntry += $"wins a foul against {connectedToken.name}";
                            break;
                    }
                    playerStats.groundDuelsWon += value;
                    teamStats.totalGroundDuelsWon += value;
                    if (tackleType == "successful")
                    {
                        playerStats.tacklesMade += value;
                        teamStats.totalTacklesMade += value;
                    }
                    else if (tackleType == "nutmeg" || tackleType == "keep" || tackleType == "foul")
                    {
                        playerStats.dribblesMade += value;
                        teamStats.totalDribblesMade += value;
                    }
                    break;

                case ActionType.AerialChallengeAttempt:
                    logEntry += $"engages in an aerial challenge with {connectedToken.name}";
                    playerStats.aerialChallengesInvolved += value;
                    teamStats.totalAerialChallengesInvolved += value;
                    connectedPlayerStats.aerialChallengesInvolved += value;
                    connectedTeamStats.totalAerialChallengesInvolved += value;
                    break;

                case ActionType.AerialChallengeWon:
                    logEntry += "wins an aerial challenge" + ((connectedToken!= null) ? $" from {connectedToken.name}" : "");
                    playerStats.aerialChallengesWon += value;
                    teamStats.totalAerialChallengesWon += value;
                    break;

                case ActionType.SaveAttempt:
                    logEntry += "faces a shot";
                    playerStats.attemptsFaced += value;
                    break;

                case ActionType.SaveMade:
                    logEntry += "makes a save! 🧤";
                    switch (saveType)
                    {
                        case "held":
                            logEntry += "Saved and held!";
                            playerStats.attemptsSaved += value;
                            break;
                        case "loose":
                            logEntry += "Saved for a loose ball";
                            playerStats.attemptsSaved += value;
                            break;
                        case "corner":
                            logEntry += "Saved for corner Kick";
                            playerStats.attemptsSaved += value;
                            break;
                        default:
                            logEntry = "UNKNOWN SAVETYPE";
                            break;
                    }
                    teamStats.totalAttemptsSaved += value;
                    break;

                case ActionType.CornerWon:
                    logEntry += "win a corner";
                    teamStats.totalCorners += value;
                    break;

                case ActionType.YellowCardShown:
                    logEntry += $"is shown a Yellow Card 🟨 for something on {connectedToken.name}";
                    playerStats.yellowCards += value;
                    teamStats.totalYellowCards += value;
                    CampaignRoomMatch.RecordIncident(MatchManager.Instance, token, CampaignMatchEventKind.YellowCard);
                    break;

                case ActionType.RedCardShown:
                    logEntry += $"is Sent Off for something on {connectedToken.name}";
                    playerStats.redCards += value;
                    teamStats.totalRedCards += value;
                    CampaignRoomMatch.RecordIncident(MatchManager.Instance, token, CampaignMatchEventKind.RedCard);
                    break;

                case ActionType.Injured:
                    logEntry += $"is Injured 🚑 by {connectedToken.name}";
                    playerStats.injuries += value;
                    teamStats.totalInjuries += value;
                    CampaignRoomMatch.RecordIncident(MatchManager.Instance, token, CampaignMatchEventKind.Injury);
                    break;

                case ActionType.Substituted:
                    logEntry += $"⬇️ Subbed off for ⬆️ {connectedToken.name}";
                    teamStats.totalSubstiutions += value;
                    MatchManager.Instance.RecordSubstitutionEvent(token, connectedToken, value);
                    break;

                default:
                    logEntry += "performs an unknown action";
                    break;
            }

            gameLog.Add(logEntry);
            MatchManager.Instance?.RecordStructuredGameLogAction(
                token,
                actionType,
                value,
                connectedToken,
                tackleType,
                shotType,
                recoveryType,
                saveType);
            MatchManager.Instance?.MarkLiveLogDirty();
            Debug.Log("[Game Log] " + logEntry);
        }

        public void LogExpectedRecovery(
            PlayerToken token,
            float expectedValue,
            PlayerToken connectedToken = null,
            string recoveryType = "")
        {
            if (token == null || stats == null)
            {
                return;
            }

            PlayerStats playerStats = stats.GetPlayerStats(token);
            TeamStats teamStats = stats.GetTeamStats(token.isHomeTeam);
            playerStats.xRecoveries += expectedValue;
            teamStats.totalXRecoveries += expectedValue;
            MatchManager.Instance?.RecordExpectedRecovery(
                token,
                expectedValue,
                connectedToken,
                recoveryType,
                playerStats.xRecoveries,
                teamStats.totalXRecoveries);

            string targetText = connectedToken != null ? $" against {connectedToken.name}" : string.Empty;
            string contextText = string.IsNullOrWhiteSpace(recoveryType) ? "recovery" : recoveryType;
            MatchManager.Instance?.MarkLiveLogDirty();
            Debug.Log($"[Expected Stats] {token.name} records xRecovery {expectedValue:0.###} on {contextText}{targetText}");
        }

        public void LogExpectedGoal(
            PlayerToken token,
            float expectedValue,
            string shotType = "")
        {
            if (token == null || stats == null)
            {
                return;
            }

            PlayerStats playerStats = stats.GetPlayerStats(token);
            TeamStats teamStats = stats.GetTeamStats(token.isHomeTeam);
            playerStats.xGoals += expectedValue;
            teamStats.totalXGoals += expectedValue;

            string contextText = string.IsNullOrWhiteSpace(shotType) ? "shot" : shotType;
            MatchManager.Instance?.MarkLiveLogDirty();
            Debug.Log($"[Expected Stats] {token.name} records xG {expectedValue:0.###} on {contextText}");
        }

        public void LogOwnGoal(PlayerToken ownGoalToken, bool scoringTeamIsHome, int value = 1)
        {
            if (ownGoalToken == null)
            {
                Debug.LogError("❌ LogOwnGoal ERROR: ownGoalToken is NULL!");
                return;
            }

            if (stats == null)
            {
                Debug.LogError("❌ LogOwnGoal ERROR: stats is NULL!");
                return;
            }

            MatchManager matchManager = MatchManager.Instance;
            if (matchManager == null || matchManager.gameData?.gameSettings == null)
            {
                Debug.LogError("❌ LogOwnGoal ERROR: MatchManager or game settings are missing!");
                return;
            }

            TeamStats scoringTeamStats = stats.GetTeamStats(scoringTeamIsHome);
            scoringTeamStats.totalGoals += value;

            bool isPenaltyGoal = matchManager.ConsumeNextGoalIsPenalty();
            matchManager.ConsumeSuppressAssistForNextGoal();
            string ownGoalScorerName = string.IsNullOrWhiteSpace(ownGoalToken.playerName)
                ? ownGoalToken.name
                : ownGoalToken.playerName;
            string scorerLabel = $"{ownGoalScorerName} (OG)";
            matchManager.AddGoal(
                scorerLabel,
                scoringTeamIsHome,
                matchManager.GetCurrentGoalMinute(),
                isPenaltyGoal,
                null,
                matchManager.GetCurrentGoalMinuteLabel(),
                MatchManager.GetStableTokenKey(ownGoalToken));

            string concedingTeamName = ownGoalToken.isHomeTeam
                ? matchManager.gameData.gameSettings.homeTeamName
                : matchManager.gameData.gameSettings.awayTeamName;
            string scoringTeamName = scoringTeamIsHome
                ? matchManager.gameData.gameSettings.homeTeamName
                : matchManager.gameData.gameSettings.awayTeamName;
            string logEntry = $"{ownGoalToken.name} ({concedingTeamName}) scores an own goal for {scoringTeamName}";

            gameLog.Add(logEntry);
            matchManager.RecordStructuredGameLogAction(
                ownGoalToken,
                ActionType.OwnGoalScored,
                value,
                null,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty);
            matchManager.MarkLiveLogDirty();
            Debug.Log("[Game Log] " + logEntry);
        }

        public void LogExpectedGroundDuel(
            PlayerToken attacker,
            PlayerToken defender,
            ExpectedStatsCalculator.GroundDuelExpectation expectation,
            string duelType = "")
        {
            if (attacker == null || defender == null || stats == null)
            {
                return;
            }

            PlayerStats attackerStats = stats.GetPlayerStats(attacker);
            TeamStats attackerTeamStats = stats.GetTeamStats(attacker.isHomeTeam);
            PlayerStats defenderStats = stats.GetPlayerStats(defender);
            TeamStats defenderTeamStats = stats.GetTeamStats(defender.isHomeTeam);

            attackerStats.xDribbles += expectation.xDribbles;
            attackerTeamStats.totalXDribbles += expectation.xDribbles;
            defenderStats.xTackles += expectation.xTackles;
            defenderTeamStats.totalXTackles += expectation.xTackles;

            string contextText = string.IsNullOrWhiteSpace(duelType) ? "ground duel" : duelType;
            MatchManager.Instance?.MarkLiveLogDirty();
            Debug.Log(
                $"[Expected Stats] {attacker.name} vs {defender.name} ({contextText}) " +
                $"xDribbles={expectation.xDribbles:0.###}, xTackles={expectation.xTackles:0.###}, " +
                $"tie={expectation.tieProbability:0.###}, foul={expectation.defenderFoulProbability:0.###}");
        }

        public List<string> GetGameLog()
        {
            return new List<string>(gameLog);
        }
    }

    [Serializable]
    public class GoalEvent
    {
        public string scorerKey;
        public string scorer;
        public int minute;
        public string minuteLabel;
        public bool isPenalty;
        public string assistKey;
        public string assist;  // Optional

        public override string ToString()
        {
            string displayMinute = string.IsNullOrWhiteSpace(minuteLabel) ? $"{minute}'" : minuteLabel;
            if (isPenalty)
                return $"{scorer} {displayMinute}(p)";
            if (!string.IsNullOrEmpty(assist))
                return $"{scorer} {displayMinute} (A: {assist})";
            return $"{scorer} {displayMinute}";
        }
    }

    public enum ActionType
    {
        Move,
        PassAttempt,
        KickOffPassAttempt,
        PassCompleted,
        AerialPassAttempt,
        AerialPassTargeted,
        AerialPassCompleted,
        InterceptionAttempt,
        InterceptionSuccess,
        ShotAttempt,
        ShotOnTarget,
        ShotBlocked,
        ShotBlockAttempt,
        ShotBlockMade,
        ShotOffTarget,
        GoalScored,
        OwnGoalScored,
        BallRecovery,
        AssistProvided,
        GroundDuelAttempt,
        GroundDuelWon,
        AerialChallengeAttempt,
        AerialChallengeWon,
        SaveAttempt,
        YellowCardShown,
        RedCardShown,
        Injured,
        Substituted,
        SaveMade,
        CornerWon
    }


    public List<GoalEvent> homeScorers = new List<GoalEvent>();
    public List<GoalEvent> awayScorers = new List<GoalEvent>();
    private readonly Dictionary<string, int> playerSubOnCounts = new();
    private readonly Dictionary<string, int> playerSubOffCounts = new();

    public event Action OnGameSettingsLoaded;
    public event Action OnPlayersInstantiated;
    public enum TeamInAttack
    {
        Home,
        Away
    }
    public enum TeamAttackingDirection
    {
        LeftToRight,
        RightToLeft
    }
    public TeamAttackingDirection homeTeamDirection = TeamAttackingDirection.LeftToRight;
    public TeamAttackingDirection awayTeamDirection = TeamAttackingDirection.RightToLeft;

    // A cached Inspector edit can reapply serialized state after a coroutine advances play.
    // The live phase and clock gates belong to gameplay and its explicit Room snapshots.
    [NonSerialized] public GameState currentState = GameState.KickOffSetup;
    public TeamInAttack teamInAttack; // Tracks which team is in Attack
    public bool attackHasPossession; 
    // Singleton instance for easy access
    public static MatchManager Instance;
    public StoppageActionsPanelController stoppageActionsPanel;
    public CoinTossPanelController coinTossPanel;
    private int stoppagePresentationVersion;
    public Ball ball;  // Reference to the ball
    public HexGrid hexGrid;  // Reference to the ball
    public GroundBallManager groundBallManager;
    public HighPassManager highPassManager;
    public LongBallManager longBallManager;
    public LooseBallManager looseBallManager;
    public FirstTimePassManager firstTimePassManager;
    public MovementPhaseManager movementPhaseManager;
    public ShotManager shotManager;
    public PenaltyKickManager penaltyKickManager;
    public FreeKickManager freeKickManager;
    public OffsideManager offsideManager;
    public PlayerTokenManager playerTokenManager;
    public FinalThirdManager finalThirdManager;
    public GoalFlowManager goalFlowManager;
    public KickoffManager kickoffManager;
    public HelperFunctions helperFunctions;
    public MatchStatsUI matchStatsUI;
    [System.NonSerialized] public GameData gameData;
    // public PlayerToken LastTokenToTouchTheBallOnPurpose { get; private set; }
    // public PlayerToken PreviousTokenToTouchTheBallOnPurpose { get; private set; }
    public PlayerToken LastTokenToTouchTheBallOnPurpose;
    public PlayerToken PreviousTokenToTouchTheBallOnPurpose;
    private PlayerToken pendingGoalKickRestartTaker;
    [SerializeField] private PendingStopPlayRestartKind pendingStopPlayRestart = PendingStopPlayRestartKind.None;
    public string hangingPassType;
    public PlayerToken hangingPassExcludedCollector;
    public PlayerToken setPieceTakerExcludedFromNextTouch;
    public bool clearPreviousOnNextBallCollection;
    private bool nextGoalIsPenalty;
    private bool suppressAssistForNextGoal;
    public int difficulty_level;
    public int refereeLeniency;
    public bool isFTPAvailable = false;
    private const int StandardGroundBallDistance = 11;
    private const int ShortGroundBallDistance = 6;
    [SerializeField] private int pendingGroundBallDistance = StandardGroundBallDistance;
    [Header("Match Clock")]
    public bool useFastClock = false;
    public float fastClockMultiplier = 60f;
    public int currentHalf = 1;
    public int completedActionsThisHalf = 0;
    public int totalCompletedActions = 0;
    [NonSerialized] public bool isClockRunning;
    public bool isHalfExpired = false;
    public bool extraActionsDetermined = false;
    public int extraActionsTotal = 0;
    public int extraActionsRemaining = 0;
    [SerializeField] private float currentHalfRegulationSeconds = 0f;
    [SerializeField] private bool isWaitingForExtraActionsRoll = false;
    [SerializeField] private bool isMatchComplete = false;
    [NonSerialized] private bool isHalfTimeFlowRunning;
    [SerializeField] private bool isPauseMenuOpen = false;
    [SerializeField] private bool areSubstitutionsAvailable = false;
    [SerializeField] private string substitutionsAvailabilityReason = string.Empty;
    [SerializeField] private bool goalkeeperReplacementRequired = false;
    [SerializeField] private bool goalkeeperReplacementTeamIsHome = true;
    [SerializeField] private bool emergencyGoalkeeperNominationRequired = false;
    [SerializeField] private bool emergencyGoalkeeperNominationTeamIsHome = true;
    [SerializeField] private string emergencyGoalkeeperNominationReason = string.Empty;
    [SerializeField] private string forcedGoalkeeperToLeaveName = string.Empty;
    private PlayerToken forcedGoalkeeperToLeaveToken;
    private HexCell forcedGoalkeeperReplacementHex;
    [SerializeField] private int homeSubstitutionsUsed = 0;
    [SerializeField] private int awaySubstitutionsUsed = 0;
    [SerializeField] private bool extraTimeSubstitutionCreditGranted = false;
    [SerializeField] private bool isHalfEndPendingAfterGoalFlow = false;
    [SerializeField] private MatchActionKind currentCommittedActionKind = MatchActionKind.None;
    private TeamInAttack? possessionActionTeam;
    [SerializeField] private bool hasUnresolvedCommittedExtraAction = false;
    [SerializeField] private int committedExtraActionNumber = 0;
    [SerializeField] private string pendingShotGoalTimeLabel = string.Empty;
    [SerializeField] private int pendingShotGoalExtraActionNumber = 0;
    private TeamInAttack firstHalfKickoffTeam = TeamInAttack.Home;
    private bool isTieBreakerTossRunning;
    private Action pendingHalfGateContinuation;
    public bool IsWaitingForExtraActionsRoll => isWaitingForExtraActionsRoll;
    // The rolled result stays on screen before the held action continues. Set to the presentation it belongs to.
    private int? shownStoppageResult;
    /// <summary>The added actions are being rolled, or their result still holds back the action that was ending.</summary>
    public bool IsResolvingExtraActionsRoll => isWaitingForExtraActionsRoll || shownStoppageResult == stoppagePresentationVersion;
    public int CurrentHalf => currentHalf;
    public bool IsPauseMenuOpen => isPauseMenuOpen;
    public bool IsGameplayInputBlocked => EndHalfPending || CounterAttack.Online.OnlineRoomSession.IsGuest
        || CounterAttack.Online.OnlineRoomSession.Current?.ResumePending==true
        || CounterAttack.Online.OnlineRoomSession.Current?.IntroPending==true || isPauseMenuOpen || RoomInputOwnership.IntroActive;
    public bool AreSubstitutionsAvailable => areSubstitutionsAvailable;
    public string SubstitutionsAvailabilityReason => substitutionsAvailabilityReason;
    public bool IsStopPlayRestartPending => pendingStopPlayRestart != PendingStopPlayRestartKind.None;
    public bool IsAnyGoalkeeperReplacementRequired => goalkeeperReplacementRequired;
    public bool IsEmergencyGoalkeeperNominationRequired => emergencyGoalkeeperNominationRequired;
    public string EmergencyGoalkeeperNominationReason => emergencyGoalkeeperNominationReason;
    public bool HasGoalkeeperActionPending => HasGoalkeeperActionBlockingResume();
    public event Action OnSubstitutionStateChanged;
    private int nextGameplayEventSequence = 1;
    private List<GameplayEvent> numberedEvents;
    private int numberedEventCount;
    private int gameplayEventLoggingSuppressionDepth = 0;
    private int tokenStepMoveLoggingSuppressionDepth = 0;
    private bool initialSetupSnapshotRecorded = false;
    private const float LiveLogFlushIntervalSeconds = 1f;
    private bool liveLogDirty = false;
    private float nextLiveLogFlushTime = 0f;
    private float nextLiveLogFailureWarningTime = 0f;
    private string lastLiveLogFailureMessage = string.Empty;
    private bool hasLoggedInstructionFingerprint = false;
    private string lastInstructionLogFingerprint = string.Empty;

    public bool HasPlayingTokensRequiringSubstitution()
    {
        if (playerTokenManager == null)
        {
            return FindObjectsByType<PlayerToken>(FindObjectsInactive.Include)
                .Any(token => token != null && token.isPlaying && token.requiresSubstitution);
        }

        return playerTokenManager.GetPlayingTokens(true).Any(token => token.requiresSubstitution)
            || playerTokenManager.GetPlayingTokens(false).Any(token => token.requiresSubstitution);
    }

    public bool HasGoalkeeperActionBlockingResume()
    {
        return goalkeeperReplacementRequired
            || emergencyGoalkeeperNominationRequired
            || IsForcedGoalkeeperSubstitutionRequired(true)
            || IsForcedGoalkeeperSubstitutionRequired(false)
            || HasActiveGoalkeeperContinuityGap(true)
            || HasActiveGoalkeeperContinuityGap(false);
    }

    public string GetGoalkeeperActionBlockReason()
    {
        if (goalkeeperReplacementRequired)
        {
            string teamName = GetTeamDisplayName(goalkeeperReplacementTeamIsHome);
            string goalkeeperName = GetForcedGoalkeeperToLeaveName(goalkeeperReplacementTeamIsHome);
            return $"{teamName} must confirm a bench goalkeeper substitution before play can continue after {goalkeeperName} left the pitch.";
        }

        if (emergencyGoalkeeperNominationRequired)
        {
            return string.IsNullOrWhiteSpace(emergencyGoalkeeperNominationReason)
                ? "A team must nominate an emergency goalkeeper before play can continue."
                : emergencyGoalkeeperNominationReason;
        }

        if (IsForcedGoalkeeperSubstitutionRequired(true))
        {
            return $"{GetTeamDisplayName(true)} must confirm a goalkeeper substitution before play can continue.";
        }

        if (IsForcedGoalkeeperSubstitutionRequired(false))
        {
            return $"{GetTeamDisplayName(false)} must confirm a goalkeeper substitution before play can continue.";
        }

        if (HasActiveGoalkeeperContinuityGap(true))
        {
            return $"{GetTeamDisplayName(true)} has no active goalkeeper.";
        }

        if (HasActiveGoalkeeperContinuityGap(false))
        {
            return $"{GetTeamDisplayName(false)} has no active goalkeeper.";
        }

        return string.Empty;
    }

    public bool ShouldOpenSubstitutionPanelForPendingGoalkeeperAction()
    {
        return goalkeeperReplacementRequired
            || IsForcedGoalkeeperSubstitutionRequired(true)
            || IsForcedGoalkeeperSubstitutionRequired(false);
    }

    public bool IsForcedGoalkeeperSubstitutionRequired(bool isHomeTeam)
    {
        return GetForcedGoalkeeperSubstitutionOutgoing(isHomeTeam) != null
            && GetAvailableBenchGoalkeeper(isHomeTeam) != null
            && GetSubstitutionsRemaining(isHomeTeam) > 0;
    }

    public PlayerToken GetForcedGoalkeeperSubstitutionOutgoing(bool isHomeTeam)
    {
        PlayerToken forcedToken = GetForcedGoalkeeperToLeaveToken(isHomeTeam);
        if (forcedToken != null
            && forcedToken.isPlaying
            && forcedToken.requiresSubstitution
            && !forcedToken.isSentOff
            && forcedToken.GetCurrentHex() != null)
        {
            return forcedToken;
        }

        return GetPlayingTokensForTeam(isHomeTeam)
            .Where(token => token != null
                && token.IsGoalKeeper
                && token.requiresSubstitution
                && !token.isSentOff
                && token.GetCurrentHex() != null)
            .OrderBy(token => token.jerseyNumber)
            .FirstOrDefault();
    }

    public PlayerToken GetForcedGoalkeeperToLeaveToken(bool isHomeTeam)
    {
        if (forcedGoalkeeperToLeaveToken != null
            && forcedGoalkeeperToLeaveToken.isHomeTeam == isHomeTeam)
        {
            if (!HasForcedGoalkeeperContextForTeam(isHomeTeam))
            {
                forcedGoalkeeperToLeaveToken = null;
                forcedGoalkeeperToLeaveName = string.Empty;
                return null;
            }

            return forcedGoalkeeperToLeaveToken;
        }

        if (!HasForcedGoalkeeperContextForTeam(isHomeTeam))
        {
            return null;
        }

        PlayerToken candidate = FindObjectsByType<PlayerToken>(FindObjectsInactive.Include)
            .Where(token => token != null
                && token.isHomeTeam == isHomeTeam
                && token.IsGoalKeeper
                && (token.isSentOff || token.requiresSubstitution))
            .OrderByDescending(token => token.isSentOff)
            .ThenBy(token => token.jerseyNumber)
            .FirstOrDefault();

        if (candidate != null)
        {
            forcedGoalkeeperToLeaveToken = candidate;
            forcedGoalkeeperToLeaveName = candidate.playerName;
        }

        return candidate;
    }

    private bool HasForcedGoalkeeperContextForTeam(bool isHomeTeam)
    {
        return IsGoalkeeperReplacementRequired(isHomeTeam)
            || IsEmergencyGoalkeeperNominationRequiredForTeam(isHomeTeam)
            || GetPlayingTokensForTeam(isHomeTeam).Any(token => token != null
                && token.IsGoalKeeper
                && token.requiresSubstitution);
    }

    public string GetForcedGoalkeeperToLeaveName(bool isHomeTeam)
    {
        PlayerToken token = GetForcedGoalkeeperToLeaveToken(isHomeTeam);
        if (token != null)
        {
            return string.IsNullOrWhiteSpace(token.playerName) ? token.name : token.playerName;
        }

        return string.IsNullOrWhiteSpace(forcedGoalkeeperToLeaveName)
            ? "the goalkeeper"
            : forcedGoalkeeperToLeaveName;
    }

    public PlayerToken GetAvailableBenchGoalkeeper(bool isHomeTeam)
    {
        if (playerTokenManager == null)
        {
            return null;
        }

        return playerTokenManager.GetAvailableBenchTokens(isHomeTeam)
            .Where(token => token != null && token.IsGoalKeeper && !token.isSentOff && !token.wasSubbedOff)
            .OrderBy(token => token.jerseyNumber)
            .FirstOrDefault();
    }

    private List<PlayerToken> GetPlayingTokensForTeam(bool isHomeTeam)
    {
        if (playerTokenManager == null)
        {
            return FindObjectsByType<PlayerToken>(FindObjectsInactive.Include)
                .Where(token => token != null && token.isHomeTeam == isHomeTeam && token.isPlaying)
                .ToList();
        }

        return playerTokenManager.GetPlayingTokens(isHomeTeam);
    }

    private bool HasActiveGoalkeeperContinuityGap(bool isHomeTeam)
    {
        // During a shootout transition a goalkeeper can be between two staging hexes.
        if (IsOnlineAuthorityControlled && OnlineShootoutManager?.OnlinePresentationMoving == true)
            return false;
        return GetPlayingTokensForTeam(isHomeTeam).Any(token => token != null && !token.isSentOff)
            && !HasActiveGoalkeeper(isHomeTeam)
            && !IsGoalkeeperReplacementRequired(isHomeTeam)
            && !IsEmergencyGoalkeeperNominationRequiredForTeam(isHomeTeam);
    }

    private string GetTeamDisplayName(bool isHomeTeam)
    {
        string teamName = isHomeTeam
            ? gameData?.gameSettings?.homeTeamName
            : gameData?.gameSettings?.awayTeamName;
        return string.IsNullOrWhiteSpace(teamName)
            ? (isHomeTeam ? "Home" : "Away")
            : teamName;
    }

    public void HandleDoubleInjuredToken(PlayerToken token)
    {
        if (token == null || !token.isPlaying)
        {
            return;
        }

        if (movementPhaseManager != null && movementPhaseManager.TryDeferDuelDoubleInjury(token)) return;

        if (token.IsGoalKeeper)
        {
            HandleDoubleInjuredGoalkeeper(token);
            return;
        }

        if (GetSubstitutionsRemaining(token.isHomeTeam) <= 0)
        {
            Debug.LogWarning($"{token.name} cannot continue and no substitutions remain. Removing token from play.");
            playerTokenManager?.RemoveActiveToken(token);
            OnSubstitutionStateChanged?.Invoke();
            return;
        }

        SetSubstitutionsAvailable(true, "Double injury requires substitution");
        PauseMenuManager pauseMenuManager = FindAnyObjectByType<PauseMenuManager>();
        if (pauseMenuManager != null)
        {
            pauseMenuManager.OpenSubstitutionsForForcedSubstitution();
        }
        else
        {
            SetPauseMenuOpen(true);
            Debug.LogWarning("PauseMenuManager not found. Double-injured token requires substitution before play can continue.");
        }
    }

    private void HandleDoubleInjuredGoalkeeper(PlayerToken token)
    {
        bool isHomeTeam = token.isHomeTeam;
        forcedGoalkeeperToLeaveToken = token;
        forcedGoalkeeperToLeaveName = string.IsNullOrWhiteSpace(token.playerName) ? token.name : token.playerName;
        PauseMatchClockForSetPiecePrep();

        bool hasSubstitutionsRemaining = GetSubstitutionsRemaining(isHomeTeam) > 0;
        bool hasBenchGoalkeeper = HasAvailableBenchGoalkeeper(isHomeTeam);
        if (hasSubstitutionsRemaining && hasBenchGoalkeeper)
        {
            SetSubstitutionsAvailable(true, "Goalkeeper double injury requires substitution");
            PauseMenuManager pauseMenuManager = FindAnyObjectByType<PauseMenuManager>();
            if (pauseMenuManager != null)
            {
                pauseMenuManager.OpenSubstitutionsForForcedSubstitution();
            }
            else
            {
                SetPauseMenuOpen(true);
                Debug.LogWarning("PauseMenuManager not found. Double-injured goalkeeper requires substitution before play can continue.");
            }

            Debug.LogWarning($"{forcedGoalkeeperToLeaveName} cannot continue. Confirm a bench goalkeeper substitution before play can continue.");
            OnSubstitutionStateChanged?.Invoke();
            return;
        }

        string missingReason = !hasSubstitutionsRemaining
            ? "no substitutions remain"
            : "no bench goalkeeper is available";
        emergencyGoalkeeperNominationRequired = true;
        emergencyGoalkeeperNominationTeamIsHome = isHomeTeam;
        goalkeeperReplacementRequired = false;
        emergencyGoalkeeperNominationReason = $"{forcedGoalkeeperToLeaveName} cannot continue and {missingReason}. Click a playing outfield player to dress and act as emergency goalkeeper.";
        SetSubstitutionsAvailable(false, emergencyGoalkeeperNominationReason);
        OpenEmergencyGoalkeeperNominationPause();
        Debug.LogWarning(emergencyGoalkeeperNominationReason);
        OnSubstitutionStateChanged?.Invoke();
    }

    public void HandleSentOff(PlayerToken token)
    {
        HandleSentOff(token, token != null && token.IsGoalKeeper ? token.GetCurrentHex() : null);
    }

    public void HandleSentOff(PlayerToken token, HexCell sentOffGoalkeeperHex)
    {
        if (token == null)
        {
            return;
        }

        bool wasGoalkeeper = token.IsGoalKeeper;
        bool isHomeTeam = token.isHomeTeam;
        Vector3 sentOffHoldingPosition = GetSentOffHoldingPosition(isHomeTeam, token);
        if (!token.isSentOff || token.isPlaying)
        {
            token.MarkSentOff(sentOffHoldingPosition);
        }
        else
        {
            token.transform.position = sentOffHoldingPosition;
        }
        Debug.Log($"{token.playerName} (Jersey {token.jerseyNumber}) has been sent off.");

        if (wasGoalkeeper)
        {
            HandleGoalkeeperSentOff(token, isHomeTeam, sentOffGoalkeeperHex);
        }

        OnSubstitutionStateChanged?.Invoke();
    }

    private Vector3 GetSentOffHoldingPosition(bool isHomeTeam, PlayerToken tokenBeingSentOff = null)
    {
        int sentOffIndex = FindObjectsByType<PlayerToken>(FindObjectsInactive.Include)
            .Count(token => token != null
                && token != tokenBeingSentOff
                && token.isHomeTeam == isHomeTeam
                && token.isSentOff);
        return playerTokenManager != null
            ? playerTokenManager.GetSentOffTokenPositionForRestore(isHomeTeam, sentOffIndex)
            : new Vector3(isHomeTeam ? -4f - sentOffIndex : 4f + sentOffIndex, 0.2f, -16f);
    }

    private void HandleGoalkeeperSentOff(PlayerToken goalkeeper, bool isHomeTeam, HexCell sentOffHex)
    {
        string goalkeeperName = goalkeeper != null && !string.IsNullOrWhiteSpace(goalkeeper.playerName)
            ? goalkeeper.playerName
            : "Goalkeeper";
        forcedGoalkeeperToLeaveToken = goalkeeper;
        forcedGoalkeeperToLeaveName = goalkeeperName;
        forcedGoalkeeperReplacementHex = sentOffHex;
        PauseMatchClockForSetPiecePrep();
        bool hasSubstitutionsRemaining = GetSubstitutionsRemaining(isHomeTeam) > 0;
        bool hasBenchGoalkeeper = HasAvailableBenchGoalkeeper(isHomeTeam);

        goalkeeperReplacementRequired = hasSubstitutionsRemaining && hasBenchGoalkeeper;
        goalkeeperReplacementTeamIsHome = isHomeTeam;
        emergencyGoalkeeperNominationRequired = !goalkeeperReplacementRequired;
        emergencyGoalkeeperNominationTeamIsHome = isHomeTeam;

        if (goalkeeperReplacementRequired)
        {
            emergencyGoalkeeperNominationReason = string.Empty;
            SetSubstitutionsAvailable(true, "Goalkeeper sent off - replace an outfield player with a bench goalkeeper");
            PauseMenuManager pauseMenuManager = FindAnyObjectByType<PauseMenuManager>();
            if (pauseMenuManager != null)
            {
                pauseMenuManager.OpenSubstitutionsForForcedSubstitution();
            }
            else
            {
                SetPauseMenuOpen(true);
                Debug.LogWarning("PauseMenuManager not found. Goalkeeper replacement must be completed before play can continue.");
            }

            Debug.Log($"Goalkeeper {goalkeeperName} has been sent off. Select a playing outfield player to come off and bring on the bench goalkeeper.");
            return;
        }

        string missingReason = !hasSubstitutionsRemaining
            ? "no substitutions remain"
            : "no bench goalkeeper is available";
        emergencyGoalkeeperNominationReason = $"{goalkeeperName} was sent off and {missingReason}. Click a playing outfield player to dress and act as emergency goalkeeper.";
        SetSubstitutionsAvailable(false, emergencyGoalkeeperNominationReason);
        OpenEmergencyGoalkeeperNominationPause();
        Debug.LogWarning(emergencyGoalkeeperNominationReason);
    }

    public bool IsGoalkeeperReplacementRequired(bool isHomeTeam)
    {
        return goalkeeperReplacementRequired && goalkeeperReplacementTeamIsHome == isHomeTeam;
    }

    public HexCell GetGoalkeeperReplacementDestinationHex(bool isHomeTeam)
    {
        if (!IsGoalkeeperReplacementRequired(isHomeTeam))
        {
            return null;
        }

        return forcedGoalkeeperReplacementHex;
    }

    public bool IsEmergencyGoalkeeperNominationRequiredForTeam(bool isHomeTeam)
    {
        return emergencyGoalkeeperNominationRequired && emergencyGoalkeeperNominationTeamIsHome == isHomeTeam;
    }

    public bool HasAvailableBenchGoalkeeper(bool isHomeTeam)
    {
        return GetAvailableBenchGoalkeeper(isHomeTeam) != null;
    }

    public bool HasActiveGoalkeeper(bool isHomeTeam)
    {
        if (playerTokenManager == null)
        {
            return FindObjectsByType<PlayerToken>(FindObjectsInactive.Include)
                .Any(token => token != null
                    && token.isHomeTeam == isHomeTeam
                    && token.isPlaying
                    && !token.isSentOff
                    && token.GetCurrentHex() != null
                    && token.IsGoalKeeper);
        }

        return playerTokenManager.GetPlayingTokens(isHomeTeam)
            .Any(token => token != null && !token.isSentOff && token.GetCurrentHex() != null && token.IsGoalKeeper);
    }

    public List<PlayerToken> GetEmergencyGoalkeeperNominees(bool isHomeTeam)
    {
        if (!IsEmergencyGoalkeeperNominationRequiredForTeam(isHomeTeam) || playerTokenManager == null)
        {
            return new List<PlayerToken>();
        }

        return playerTokenManager.GetPlayingTokens(isHomeTeam)
            .Where(token => token != null
                && !token.IsGoalKeeper
                && !token.isSentOff
                && token.GetCurrentHex() != null)
            .OrderBy(token => token.jerseyNumber)
            .ToList();
    }

    public bool NominateEmergencyGoalkeeper(PlayerToken token, out string error)
    {
        error = string.Empty;
        if (token == null)
        {
            error = "A player must be selected as emergency goalkeeper.";
            return false;
        }

        if (!IsEmergencyGoalkeeperNominationRequiredForTeam(token.isHomeTeam))
        {
            error = "This team does not need to nominate an emergency goalkeeper.";
            return false;
        }

        if (!token.isPlaying || token.GetCurrentHex() == null || token.isSentOff)
        {
            error = $"{token.playerName} is not an eligible playing outfield player.";
            return false;
        }

        if (token.IsGoalKeeper)
        {
            error = $"{token.playerName} is already a goalkeeper.";
            return false;
        }

        ConvertOutfieldToGK(token);
        if (token.CampaignSlot.HasValue) token.CampaignSlot = 1;
        RemoveForcedGoalkeeperAfterEmergencyNomination(token.isHomeTeam);
        CompleteGoalkeeperReplacement(token.isHomeTeam);
        Debug.Log($"{token.playerName} (Jersey {token.jerseyNumber}) has been nominated as emergency goalkeeper.");
        return true;
    }

    private void RemoveForcedGoalkeeperAfterEmergencyNomination(bool isHomeTeam)
    {
        PlayerToken goalkeeperToLeave = GetForcedGoalkeeperToLeaveToken(isHomeTeam);
        if (goalkeeperToLeave == null
            || !goalkeeperToLeave.isPlaying
            || goalkeeperToLeave.isSentOff
            || goalkeeperToLeave.GetCurrentHex() == null)
        {
            return;
        }

        goalkeeperToLeave.ClearSubstitutionRequirement();
        playerTokenManager?.RemoveActiveToken(goalkeeperToLeave);
        Debug.Log($"{goalkeeperToLeave.playerName} has left the pitch after emergency goalkeeper nomination.");
    }

    public void CompleteGoalkeeperReplacement(bool isHomeTeam)
    {
        bool wasEmergencyNomination = IsEmergencyGoalkeeperNominationRequiredForTeam(isHomeTeam);
        if (!IsGoalkeeperReplacementRequired(isHomeTeam) && !wasEmergencyNomination)
        {
            return;
        }

        if (!HasActiveGoalkeeper(isHomeTeam))
        {
            Debug.LogWarning($"{(isHomeTeam ? "Home" : "Away")} still has no active goalkeeper.");
            return;
        }

        goalkeeperReplacementRequired = false;
        emergencyGoalkeeperNominationRequired = false;
        emergencyGoalkeeperNominationReason = string.Empty;
        if (forcedGoalkeeperToLeaveToken == null || forcedGoalkeeperToLeaveToken.isHomeTeam == isHomeTeam)
        {
            forcedGoalkeeperToLeaveToken = null;
            forcedGoalkeeperToLeaveName = string.Empty;
            forcedGoalkeeperReplacementHex = null;
        }
        SetSubstitutionsAvailable(false, "Goalkeeper replacement completed");
        if (wasEmergencyNomination)
        {
            SetPauseMenuOpen(false);
        }
        OnSubstitutionStateChanged?.Invoke();
    }

    public void OpenEmergencyGoalkeeperNominationPause()
    {
        if (!emergencyGoalkeeperNominationRequired)
        {
            return;
        }

        SetPauseMenuOpen(true);
    }

    public bool IsBenchGoalkeeperSentOff(bool isHomeTeam)
    {
        return !HasAvailableBenchGoalkeeper(isHomeTeam);
    }

    public void ConvertOutfieldToGK(PlayerToken token)
    {
        if (token == null || token.IsGoalKeeper)
        {
            Debug.LogWarning($"Cannot convert {token?.playerName ?? "null"} to goalkeeper - invalid player.");
            return;
        }

        Debug.Log($"Converting {token.playerName} (Jersey {token.jerseyNumber}) from outfield player to goalkeeper.");
        token.ConvertToGK();
        ApplyTeamGoalkeeperKit(token);
    }

    private void ApplyTeamGoalkeeperKit(PlayerToken token)
    {
        if (token == null)
        {
            return;
        }

        TokenStyleDefinition goalkeeperStyle = ResolveTeamGoalkeeperStyle(token);
        if (goalkeeperStyle == null)
        {
            return;
        }

        PlayerTokenVisuals visuals = token.GetComponent<PlayerTokenVisuals>();
        if (visuals == null)
        {
            visuals = token.gameObject.AddComponent<PlayerTokenVisuals>();
        }

        visuals.ApplyStyle(goalkeeperStyle);

        TextMeshPro numberText = token.GetComponentInChildren<TextMeshPro>(true);
        if (numberText != null)
        {
            visuals.ApplyNumberStyle(numberText, goalkeeperStyle);
        }
    }

    public bool CanChangeTiebreaker()
    {
        if (gameData?.campaignMatch != null) return false;
        int regulationHalfLimit = GetConfiguredNumberOfHalfs();
        return currentHalf < regulationHalfLimit
            || (currentHalf == regulationHalfLimit && !isHalfExpired);
    }

    public void ApplyLiveGameSettingsChanges()
    {
        if (gameData?.gameSettings == null)
        {
            return;
        }

        ClampLoadedMatchSettings();
        difficulty_level = gameData.gameSettings.playerAssistance;
        ApplyCurrentKitStylesToTokens();
        OnGameSettingsLoaded?.Invoke();
        MarkLiveLogDirty();
    }

    private void ApplyCurrentKitStylesToTokens()
    {
        if (playerTokenManager == null || gameData?.gameSettings == null)
        {
            return;
        }

        ApplyCurrentKitStylesToTokenList(playerTokenManager.allTokens);
        ApplyCurrentKitStylesToTokenList(playerTokenManager.benchTokens);
    }

    private void ApplyCurrentKitStylesToTokenList(IEnumerable<PlayerToken> tokens)
    {
        if (tokens == null)
        {
            return;
        }

        foreach (PlayerToken token in tokens)
        {
            ApplyCurrentKitStyleToToken(token);
        }
    }

    private void ApplyCurrentKitStyleToToken(PlayerToken token)
    {
        if (token == null || gameData?.gameSettings == null)
        {
            return;
        }

        string kit = token.isHomeTeam ? gameData.gameSettings.homeKit : gameData.gameSettings.awayKit;
        string gkKit = token.isHomeTeam ? gameData.gameSettings.homeGKKit : gameData.gameSettings.awayGKKit;
        string resolvedKit = token.IsGoalKeeper && !string.IsNullOrWhiteSpace(gkKit) ? gkKit : kit;
        Debug.Log($"[MatchManager] Applying kit '{resolvedKit}' to {(token.isHomeTeam ? "home" : "away")} token '{token.name}'.");
        TokenStyleDefinition style = TokenKitCatalog.ResolveStyle(resolvedKit);
        if (style == null)
        {
            return;
        }

        PlayerTokenVisuals visuals = token.GetComponent<PlayerTokenVisuals>();
        if (visuals == null)
        {
            visuals = token.gameObject.AddComponent<PlayerTokenVisuals>();
        }

        visuals.ApplyStyle(style);
        TextMeshPro numberText = token.GetComponentInChildren<TextMeshPro>(true);
        if (numberText != null)
        {
            visuals.ApplyNumberStyle(numberText, style);
        }
    }

    private TokenStyleDefinition ResolveTeamGoalkeeperStyle(PlayerToken token)
    {
        GameSettings settings = gameData?.gameSettings;
        if (settings == null)
        {
            return null;
        }

        string goalkeeperKit = token.isHomeTeam ? settings.homeGKKit : settings.awayGKKit;
        string fallbackKit = token.isHomeTeam ? settings.homeKit : settings.awayKit;
        string kitId = string.IsNullOrWhiteSpace(goalkeeperKit) ? fallbackKit : goalkeeperKit;
        return TokenKitCatalog.ResolveStyle(kitId);
    }

    public void RecordSubstitutionEvent(string playerOffName, string playerOnName, int value = 1)
    {
        if (value <= 0)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(playerOffName))
        {
            IncrementPlayerEventCount(playerSubOffCounts, playerOffName, value);
        }

        if (!string.IsNullOrWhiteSpace(playerOnName))
        {
            IncrementPlayerEventCount(playerSubOnCounts, playerOnName, value);
        }
    }

    public void RecordSubstitutionEvent(PlayerToken playerOff, PlayerToken playerOn, int value = 1)
    {
        if (value <= 0)
        {
            return;
        }

        if (playerOff != null)
        {
            IncrementPlayerEventCount(playerSubOffCounts, GetStableTokenKey(playerOff), value);
        }

        if (playerOn != null)
        {
            IncrementPlayerEventCount(playerSubOnCounts, GetStableTokenKey(playerOn), value);
            if (currentHalf == 1 && !isHalfExpired) CampaignRoomMatch.RecordFirstHalfSubstitute(playerOn);
        }
        CampaignRoomMatch.RecordSubstitution(this, playerOff, playerOn);
        MatchEventAnnouncements.Publish(MatchBannerEvent.Substitution, $"{playerOff?.playerName} → {playerOn?.playerName}");
        if (playerOff != null && playerOn != null)
            GameplayAudioEvents.PublishIncident(this, GameplayAudioEvents.IncidentKind.Substitution,
                playerOff.isHomeTeam, playerOff.isInjured);
    }

    public int GetPlayerSubOnCount(string playerName)
    {
        return GetPlayerEventCount(playerSubOnCounts, playerName);
    }

    public int GetPlayerSubOnCount(PlayerToken token)
    {
        return token != null ? GetPlayerEventCount(playerSubOnCounts, GetStableTokenKey(token)) : 0;
    }

    public int GetPlayerSubOffCount(string playerName)
    {
        return GetPlayerEventCount(playerSubOffCounts, playerName);
    }

    public int GetPlayerSubOffCount(PlayerToken token)
    {
        return token != null ? GetPlayerEventCount(playerSubOffCounts, GetStableTokenKey(token)) : 0;
    }

    public void SetSubstitutionsAvailable(bool available, string reason = "")
    {
        string normalizedReason = reason ?? string.Empty;
        if (areSubstitutionsAvailable == available && substitutionsAvailabilityReason == normalizedReason)
        {
            return;
        }

        areSubstitutionsAvailable = available;
        substitutionsAvailabilityReason = normalizedReason;
        OnSubstitutionStateChanged?.Invoke();
        Debug.Log(available
            ? $"Substitutions are now available: {substitutionsAvailabilityReason}"
            : $"Substitutions are no longer available: {substitutionsAvailabilityReason}");
        RecordGameplayOutcome(
            "substitution.availability",
            "substitution",
            available ? "available" : "unavailable",
            details: CreateDetails(
                ("reason", substitutionsAvailabilityReason),
                ("available", available)));
    }

    public int GetSubstitutionsUsed(bool isHomeTeam)
    {
        return isHomeTeam ? homeSubstitutionsUsed : awaySubstitutionsUsed;
    }

    public int GetSubstitutionsRemaining(bool isHomeTeam)
    {
        return Mathf.Max(0, GetSubstitutionLimit(isHomeTeam) - GetSubstitutionsUsed(isHomeTeam));
    }

    public int GetSubstitutionLimit(bool isHomeTeam)
    {
        return extraTimeSubstitutionCreditGranted
            ? ExtraTimeMaxSubstitutionsPerTeam
            : MaxSubstitutionsPerTeam;
    }

    public bool CanRegisterSubstitution(PlayerToken playerOff, PlayerToken playerOn, out string error)
    {
        error = string.Empty;
        if (playerOff == null || playerOn == null)
        {
            error = "Both outgoing and incoming players are required.";
            return false;
        }

        if (!areSubstitutionsAvailable)
        {
            error = "Substitutions are not available right now.";
            return false;
        }

        if (playerOff.isHomeTeam != playerOn.isHomeTeam)
        {
            error = "Both players must belong to the same team.";
            return false;
        }

        if (!playerOff.isPlaying || playerOff.GetCurrentHex() == null)
        {
            error = $"{playerOff.name} is not currently playing.";
            return false;
        }

        if (playerOff.isSentOff)
        {
            error = $"{playerOff.name} has been sent off and cannot be substituted.";
            return false;
        }

        if (playerOn.isPlaying)
        {
            error = $"{playerOn.name} is already playing.";
            return false;
        }

        if (playerOn.wasSubbedOff)
        {
            error = $"{playerOn.name} has already been subbed off and cannot return.";
            return false;
        }

        bool isGoalkeeperReplacement = IsGoalkeeperReplacementRequired(playerOff.isHomeTeam);
        if (isGoalkeeperReplacement)
        {
            if (playerOff.IsGoalKeeper)
            {
                error = "A sent-off goalkeeper must be replaced by taking off a playing outfield player.";
                return false;
            }

            if (!playerOn.IsGoalKeeper)
            {
                error = "A bench goalkeeper must come on after a goalkeeper is sent off.";
                return false;
            }
        }
        else if (playerOff.IsGoalKeeper)
        {
            if (!playerOn.IsGoalKeeper)
            {
                error = "The goalkeeper can only be replaced by the bench goalkeeper.";
                return false;
            }
        }
        else if (playerOn.IsGoalKeeper)
        {
            error = "An outfield player cannot be replaced by a goalkeeper.";
            return false;
        }

        if (GetSubstitutionsRemaining(playerOff.isHomeTeam) <= 0)
        {
            error = $"{(playerOff.isHomeTeam ? "Home" : "Away")} has no substitutions remaining.";
            return false;
        }

        return true;
    }

    public bool RegisterSubstitution(PlayerToken playerOff, PlayerToken playerOn, out string error)
    {
        if (!CanRegisterSubstitution(playerOff, playerOn, out error))
        {
            return false;
        }

        if (playerOff.isHomeTeam)
        {
            homeSubstitutionsUsed++;
            gameData.stats.homeTeamStats.totalSubstiutions++;
        }
        else
        {
            awaySubstitutionsUsed++;
            gameData.stats.awayTeamStats.totalSubstiutions++;
        }

        if (playerOff.CampaignSlot.HasValue)
        {
            int? outgoingSlot = playerOff.CampaignSlot;
            playerOff.CampaignSlot = playerOn.CampaignSlot;
            playerOn.CampaignSlot = IsGoalkeeperReplacementRequired(playerOff.isHomeTeam) ? 1 : outgoingSlot;
        }

        gameData.kickoffFormations?.Substitute(playerOff.isHomeTeam, playerOff.jerseyNumber, playerOn.jerseyNumber);
        RecordSubstitutionEvent(playerOff, playerOn);
        RecordGameplayOutcome(
            "substitution.committed",
            "substitution",
            "registered",
            actor: playerOff,
            relatedToken: playerOn,
            sourceHex: playerOff.GetCurrentHex(),
            details: CreateDetails(
                ("team", playerOff.isHomeTeam ? "home" : "away"),
                ("playerOff", playerOff.playerName),
                ("playerOn", playerOn.playerName),
                ("used", GetSubstitutionsUsed(playerOff.isHomeTeam)),
                ("remaining", GetSubstitutionsRemaining(playerOff.isHomeTeam)),
                ("reason", substitutionsAvailabilityReason),
                ("goalkeeperReplacement", IsGoalkeeperReplacementRequired(playerOff.isHomeTeam))));
        if (forcedGoalkeeperToLeaveToken == playerOff)
        {
            forcedGoalkeeperToLeaveToken = null;
            forcedGoalkeeperToLeaveName = string.Empty;
        }
        OnSubstitutionStateChanged?.Invoke();
        return true;
    }

    private static void IncrementPlayerEventCount(Dictionary<string, int> counts, string playerName, int value)
    {
        if (string.IsNullOrWhiteSpace(playerName))
        {
            return;
        }

        if (counts.TryGetValue(playerName, out int currentValue))
        {
            counts[playerName] = currentValue + value;
        }
        else
        {
            counts[playerName] = value;
        }
    }

    private static int GetPlayerEventCount(Dictionary<string, int> counts, string playerName)
    {
        return !string.IsNullOrWhiteSpace(playerName) && counts.TryGetValue(playerName, out int count) ? count : 0;
    }

    public void EnsureGameplayEventLogInitialized()
    {
        if (gameData == null)
        {
            return;
        }

        gameData.eventLogSchemaVersion = GameplayEvent.CurrentSchemaVersion;
        gameData.events ??= new List<GameplayEvent>();
        // This runs for every event, so it only looks at the ones that came since the last time.
        if (numberedEvents != gameData.events || numberedEventCount > gameData.events.Count)
        {
            numberedEvents = gameData.events;
            numberedEventCount = 0;
        }
        for (; numberedEventCount < numberedEvents.Count; numberedEventCount++)
        {
            GameplayEvent known = numberedEvents[numberedEventCount];
            if (known != null && nextGameplayEventSequence <= known.sequenceNumber)
            {
                nextGameplayEventSequence = known.sequenceNumber + 1;
            }
        }
    }

    public bool ShouldRecordGameplayEvents =>
        gameData?.events != null && gameplayEventLoggingSuppressionDepth <= 0;

    public void BeginGameplayEventLoggingSuppression()
    {
        gameplayEventLoggingSuppressionDepth++;
    }

    public void EndGameplayEventLoggingSuppression()
    {
        gameplayEventLoggingSuppressionDepth = Mathf.Max(0, gameplayEventLoggingSuppressionDepth - 1);
    }

    public void BeginTokenStepMoveLoggingSuppression()
    {
        tokenStepMoveLoggingSuppressionDepth++;
    }

    public void EndTokenStepMoveLoggingSuppression()
    {
        tokenStepMoveLoggingSuppressionDepth = Mathf.Max(0, tokenStepMoveLoggingSuppressionDepth - 1);
    }

    public void MarkLiveLogDirty()
    {
        if (gameData == null)
        {
            return;
        }

        liveLogDirty = true;
    }

    public bool FlushLiveLogNow(out string savedPath, out string message, bool force = false)
    {
        if (!force && !liveLogDirty)
        {
            var application = ApplicationManager.Instance;
            savedPath = application != null ? application.GetLastSavedFilePath() : string.Empty;
            message = "Live log is already up to date.";
            return true;
        }

        bool didWrite = force
            ? RoomLiveLogService.PatchActiveLiveLog(this, out savedPath, out message)
            : RoomLiveLogService.AppendActiveLiveEvents(this, out savedPath, out message);
        if (didWrite)
        {
            liveLogDirty = false;
            lastLiveLogFailureMessage = string.Empty;
            nextLiveLogFlushTime = Time.unscaledTime + LiveLogFlushIntervalSeconds;
        }

        return didWrite;
    }

    public bool FlushLiveLogNow()
    {
        return FlushLiveLogNow(out _, out _, force: true);
    }

    public bool CaptureLiveLogFile(
        bool openFolder,
        out string captureFolderPath,
        out string capturedFilePath,
        out string message)
    {
        bool didCapture = RoomLiveLogService.CaptureActiveLogFile(
            this,
            openFolder,
            out captureFolderPath,
            out capturedFilePath,
            out message);
        if (didCapture)
        {
            liveLogDirty = false;
            lastLiveLogFailureMessage = string.Empty;
            nextLiveLogFlushTime = Time.unscaledTime + LiveLogFlushIntervalSeconds;
        }

        return didCapture;
    }

    public void RecordInstructionSnapshotIfChanged(GameplayInstructionSnapshot snapshot)
    {
        string semanticCta = BuildInstructionSemanticCta(snapshot);
        string fingerprint = BuildInstructionFingerprint(snapshot, semanticCta);
        bool hasInstruction = HasInstructionText(snapshot);
        if (!hasInstruction && !hasLoggedInstructionFingerprint)
        {
            hasLoggedInstructionFingerprint = true;
            lastInstructionLogFingerprint = fingerprint;
            return;
        }

        if (hasLoggedInstructionFingerprint
            && string.Equals(lastInstructionLogFingerprint, fingerprint, StringComparison.Ordinal))
        {
            return;
        }

        GameplayEvent gameplayEvent = CreateGameplayEvent("instruction.changed");
        if (gameplayEvent == null)
        {
            return;
        }

        gameplayEvent.instruction = hasInstruction ? snapshot : null;
        gameplayEvent.roomDecision = hasInstruction && GameDebugMonitor.Instance != null
            ? GameDebugMonitor.Instance.GetRoomDecisionSnapshotForLog(snapshot)
            : null;
        gameplayEvent.result = CreateResult(
            "instruction_cta",
            hasInstruction ? "shown" : "cleared",
            CreateDetails(
                ("manager", snapshot?.manager),
                ("instructionSide", snapshot?.instructionSide),
                ("expectedTeam", snapshot?.expectedTeam),
                ("expectedInput", snapshot?.expectedInput),
                ("expectedKeys", snapshot?.expectedKeys != null ? string.Join(",", snapshot.expectedKeys) : null),
                ("roomDecisionCandidateCount", gameplayEvent.roomDecision?.candidateCount),
                ("semanticCta", semanticCta),
                ("instructionText", snapshot?.instructionText)));
        gameplayEvent.postStateHash = ComputeGameplayStateHash();
        AppendGameplayEvent(gameplayEvent);
        hasLoggedInstructionFingerprint = true;
        lastInstructionLogFingerprint = fingerprint;
    }

    private GameplayInstructionSnapshot CaptureInstructionSnapshotForEvent()
    {
        GameplayInstructionSnapshot snapshot = GameDebugMonitor.Instance != null
            ? GameDebugMonitor.Instance.GetCurrentInstructionSnapshotForLog()
            : null;
        return HasInstructionText(snapshot) ? snapshot : null;
    }

    private static bool HasInstructionText(GameplayInstructionSnapshot snapshot)
    {
        return !string.IsNullOrWhiteSpace(snapshot?.instructionText);
    }

    private static string BuildInstructionFingerprint(GameplayInstructionSnapshot snapshot, string semanticCta)
    {
        if (!HasInstructionText(snapshot))
        {
            return "empty";
        }

        StringBuilder builder = new StringBuilder();
        builder.Append("manager=").Append(snapshot.manager).Append('|');
        builder.Append("side=").Append(snapshot.instructionSide).Append('|');
        builder.Append("team=").Append(snapshot.expectedTeam).Append('|');
        builder.Append("keys=").Append(BuildExpectedKeysFingerprint(snapshot.expectedKeys)).Append('|');
        builder.Append("semanticCta=").Append(semanticCta).Append('|');
        return builder.ToString();
    }

    private static string BuildInstructionSemanticCta(GameplayInstructionSnapshot snapshot)
    {
        if (!HasInstructionText(snapshot))
        {
            return "none";
        }

        string manager = snapshot.manager ?? string.Empty;
        if (InstructionManagerContains(manager, nameof(HighPassManager)))
        {
            if (GetInstructionDetailBool(snapshot, "highPassIsAwaitingTargetSelection"))
            {
                return "high_pass_target_selection";
            }

            if (GetInstructionDetailBool(snapshot, "highPassIsWaitingForAttackerSelection")
                || GetInstructionDetailBool(snapshot, "highPassIsWaitingForAttackerMove"))
            {
                return "high_pass_attacker_movement";
            }

            if (GetInstructionDetailBool(snapshot, "highPassIsWaitingForDefenderSelection")
                || GetInstructionDetailBool(snapshot, "highPassIsWaitingForDefenderMove"))
            {
                return "high_pass_defender_movement";
            }

            if (GetInstructionDetailBool(snapshot, "highPassIsWaitingForAccuracyRoll"))
            {
                return "high_pass_accuracy_roll";
            }

            if (GetInstructionDetailBool(snapshot, "highPassIsWaitingForDirectionRoll"))
            {
                return "high_pass_direction_roll";
            }

            if (GetInstructionDetailBool(snapshot, "highPassIsWaitingForDistanceRoll"))
            {
                return "high_pass_distance_roll";
            }

            if (GetInstructionDetailBool(snapshot, "highPassIsWaitingForDefGKChallengeDecision"))
            {
                return "high_pass_goalkeeper_rush";
            }

            if (GetInstructionDetailBool(snapshot, "highPassIsAvailable"))
            {
                return "high_pass_available";
            }
        }

        if (InstructionManagerContains(manager, nameof(GroundBallManager)))
        {
            if (GetInstructionDetailBool(snapshot, "isWaitingForDiceRoll"))
            {
                return "standard_pass_roll";
            }

            if (GetInstructionDetailBool(snapshot, "isAwaitingTargetSelection"))
            {
                return "standard_pass_target_selection";
            }

            if (GetInstructionDetailBool(snapshot, "isAvailable"))
            {
                return "standard_pass_available";
            }
        }

        return NormalizeInstructionInput(snapshot.expectedInput);
    }

    private static bool InstructionManagerContains(string managers, string managerName)
    {
        return !string.IsNullOrWhiteSpace(managers)
            && !string.IsNullOrWhiteSpace(managerName)
            && managers.IndexOf(managerName, StringComparison.Ordinal) >= 0;
    }

    private static bool GetInstructionDetailBool(GameplayInstructionSnapshot snapshot, string key)
    {
        return snapshot?.details != null
            && snapshot.details.TryGetValue(key, out string value)
            && bool.TryParse(value, out bool parsedValue)
            && parsedValue;
    }

    private static string NormalizeInstructionInput(string expectedInput)
    {
        return string.IsNullOrWhiteSpace(expectedInput)
            ? "none"
            : expectedInput.Trim();
    }

    private static string BuildExpectedKeysFingerprint(List<string> expectedKeys)
    {
        if (expectedKeys == null || expectedKeys.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(
            ",",
            expectedKeys
                .Where(key => !string.IsNullOrWhiteSpace(key))
                .Select(key => key.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(key => key, StringComparer.OrdinalIgnoreCase));
    }

    public GameplayEvent BeginInputClick(ClickInputData clickData)
    {
        if (clickData == null)
        {
            return null;
        }

        GameplayEvent gameplayEvent = CreateGameplayEvent(
            "input.click",
            actor: clickData.token,
            targetHex: clickData.hex);
        if (gameplayEvent == null)
        {
            return null;
        }

        PopulateInputClickEvent(gameplayEvent, clickData);
        AppendGameplayEvent(gameplayEvent);
        return gameplayEvent;
    }

    public void CompleteInputClick(GameplayEvent gameplayEvent, ClickInputData clickData)
    {
        if (gameplayEvent == null || clickData == null)
        {
            return;
        }

        PopulateInputClickEvent(gameplayEvent, clickData);
        gameplayEvent.postStateHash = ComputeGameplayStateHash();
        MarkLiveLogDirty();
    }

    public void RecordInputClick(PlayerToken clickedToken, HexCell clickedHex, bool isOutOfBounds)
    {
        ClickInputData clickData = new ClickInputData(clickedToken, clickedHex, isOutOfBounds);
        GameplayEvent gameplayEvent = BeginInputClick(clickData);
        CompleteInputClick(gameplayEvent, clickData);
    }

    public void RecordUiClick(
        string panel,
        string control,
        string action,
        string outcome = "clicked",
        params (string Key, object Value)[] details)
    {
        panel = string.IsNullOrWhiteSpace(panel) ? "ui" : panel;
        control = string.IsNullOrWhiteSpace(control) ? "unknown_control" : control;
        action = string.IsNullOrWhiteSpace(action) ? control : action;
        outcome = string.IsNullOrWhiteSpace(outcome) ? "clicked" : outcome;

        GameplayEvent gameplayEvent = CreateGameplayEvent(
            "input.ui_click",
            sourceHex: ball?.GetCurrentHex());
        if (gameplayEvent == null)
        {
            return;
        }

        gameplayEvent.label = $"{panel}.{control}";
        gameplayEvent.input = new GameplayInputEvent
        {
            inputType = "ui_click",
            button = control,
            consumed = true,
            consumedBy = panel
        };

        Dictionary<string, string> resultDetails = MergeDetails(
            CreateDetails(
                ("panel", panel),
                ("control", control)),
            details);
        gameplayEvent.result = CreateResult(action, outcome, resultDetails);
        gameplayEvent.postStateHash = ComputeGameplayStateHash();
        AppendGameplayEvent(gameplayEvent);
        FlushLiveLogNow(out _, out _, force: true);
    }

    private void PopulateInputClickEvent(GameplayEvent gameplayEvent, ClickInputData clickData)
    {
        gameplayEvent.input = new GameplayInputEvent
        {
            inputType = "mouse",
            button = "left",
            consumed = clickData.isConsumed,
            consumedBy = clickData.consumedBy,
            consumedTeam = FormatTeamSide(clickData.consumedByHomeTeam)
        };
        gameplayEvent.actionPreview = clickData.actionPreview;
        gameplayEvent.result = CreateResult(
            clickData.action,
            clickData.outcome,
            MergeDetails(
                clickData.details,
                ("clickedTokenKey", GetStableTokenKey(clickData.token)),
                ("clickedHex", FormatHex(clickData.hex)),
                ("consumedBy", clickData.consumedBy),
                ("consumedTeam", FormatTeamSide(clickData.consumedByHomeTeam))));
        AddPreviewRelatedTokens(gameplayEvent, clickData.actionPreview);
    }

    public GameplayEvent BeginInputKey(KeyPressData keyData)
    {
        if (keyData == null)
        {
            return null;
        }

        GameplayEvent gameplayEvent = CreateGameplayEvent("input.key");
        if (gameplayEvent == null)
        {
            return null;
        }

        PopulateInputKeyEvent(gameplayEvent, keyData);
        AppendGameplayEvent(gameplayEvent);
        return gameplayEvent;
    }

    public void CompleteInputKey(GameplayEvent gameplayEvent, KeyPressData keyData)
    {
        if (gameplayEvent == null || keyData == null)
        {
            return;
        }

        PopulateInputKeyEvent(gameplayEvent, keyData);
        gameplayEvent.postStateHash = ComputeGameplayStateHash();
        MarkLiveLogDirty();
    }

    public void RecordInputKey(KeyPressData keyData)
    {
        GameplayEvent gameplayEvent = BeginInputKey(keyData);
        CompleteInputKey(gameplayEvent, keyData);
    }

    private void PopulateInputKeyEvent(GameplayEvent gameplayEvent, KeyPressData keyData)
    {
        gameplayEvent.input = new GameplayInputEvent
        {
            inputType = "key",
            key = keyData.key.ToString(),
            chord = BuildKeyChord(keyData),
            shift = keyData.shift,
            ctrl = keyData.ctrl,
            alt = keyData.alt,
            consumed = keyData.isConsumed,
            consumedBy = keyData.consumedBy,
            consumedTeam = FormatTeamSide(keyData.consumedByHomeTeam)
        };
        gameplayEvent.result = CreateResult(
            "key_press",
            keyData.isConsumed ? "consumed" : "ignored",
            CreateDetails(
                ("consumedBy", keyData.consumedBy),
                ("consumedTeam", FormatTeamSide(keyData.consumedByHomeTeam))));
    }

    public void RecordActionSelection(string action, PlayerToken actor = null, HexCell targetHex = null, Dictionary<string, string> details = null)
    {
        Dictionary<string, string> resultDetails = details != null
            ? new Dictionary<string, string>(details)
            : new Dictionary<string, string>();
        AddDetail(resultDetails, "action", action);

        GameplayEvent gameplayEvent = CreateGameplayEvent(
            "action.selected",
            actor: actor,
            sourceHex: actor != null ? actor.GetCurrentHex() : ball?.GetCurrentHex(),
            targetHex: targetHex);
        if (gameplayEvent == null)
        {
            return;
        }

        gameplayEvent.result = CreateResult(action, "selected", resultDetails);
        AppendGameplayEvent(gameplayEvent);
    }

    public void RecordActionCommitted(
        MatchActionKind actionKind,
        string commitSource = "user",
        string commitReason = "")
    {
        if (actionKind == MatchActionKind.None)
        {
            return;
        }

        string actionName = FormatActionKind(actionKind);
        GameplayEvent gameplayEvent = CreateGameplayEvent(
            "action.committed",
            actor: LastTokenToTouchTheBallOnPurpose,
            sourceHex: ball?.GetCurrentHex());
        if (gameplayEvent == null)
        {
            return;
        }

        gameplayEvent.result = CreateResult(
            actionName,
            "committed",
            CreateDetails(
                ("action", actionName),
                ("actionKind", actionKind.ToString()),
                ("commitSource", commitSource),
                ("commitReason", commitReason)));
        AppendGameplayEvent(gameplayEvent);
    }

    public void RecordInputChoiceOffered(
        string choiceId,
        string prompt,
        PlayerToken actor,
        bool? teamIsHome,
        params (string Key, string Action, string Label)[] options)
    {
        GameplayEvent gameplayEvent = CreateGameplayEvent(
            "input.choice",
            actor: actor,
            sourceHex: actor != null ? actor.GetCurrentHex() : ball?.GetCurrentHex());
        if (gameplayEvent == null)
        {
            return;
        }

        List<GameplayChoiceOption> choiceOptions = BuildChoiceOptions(options);
        gameplayEvent.choice = new GameplayChoiceEvent
        {
            choiceId = choiceId,
            prompt = prompt,
            teamSide = FormatTeamSide(teamIsHome),
            actorTokenKey = GetStableTokenKey(actor),
            options = choiceOptions
        };
        gameplayEvent.result = CreateResult(
            "choice",
            "offered",
            CreateDetails(
                ("choiceId", choiceId),
                ("prompt", prompt),
                ("teamSide", FormatTeamSide(teamIsHome)),
                ("actorTokenKey", GetStableTokenKey(actor)),
                ("optionKeys", string.Join(",", choiceOptions.Select(option => option.key))),
                ("optionActions", string.Join(",", choiceOptions.Select(option => option.action)))));
        gameplayEvent.postStateHash = ComputeGameplayStateHash();
        AppendGameplayEvent(gameplayEvent);
    }

    public void RecordInputChoiceSelected(
        string choiceId,
        string selectedKey,
        string selectedAction,
        PlayerToken actor,
        bool? teamIsHome)
    {
        GameplayEvent gameplayEvent = CreateGameplayEvent(
            "input.choice",
            actor: actor,
            sourceHex: actor != null ? actor.GetCurrentHex() : ball?.GetCurrentHex());
        if (gameplayEvent == null)
        {
            return;
        }

        gameplayEvent.choice = new GameplayChoiceEvent
        {
            choiceId = choiceId,
            teamSide = FormatTeamSide(teamIsHome),
            actorTokenKey = GetStableTokenKey(actor),
            selectedKey = selectedKey,
            selectedAction = selectedAction
        };
        gameplayEvent.result = CreateResult(
            "choice",
            "selected",
            CreateDetails(
                ("choiceId", choiceId),
                ("selectedKey", selectedKey),
                ("selectedAction", selectedAction),
                ("teamSide", FormatTeamSide(teamIsHome)),
                ("actorTokenKey", GetStableTokenKey(actor))));
        gameplayEvent.postStateHash = ComputeGameplayStateHash();
        AppendGameplayEvent(gameplayEvent);
    }

    internal RollInputOverride? OnlineCommandRollOverride { private get; set; }

    internal RollInputOverride? TakeOnlineCommandRollOverride()
    {
        var roll = OnlineCommandRollOverride;
        OnlineCommandRollOverride = null;
        return roll;
    }

    /// <summary>Every die of the match, with the player it was rolled for. For observers only.</summary>
    public static event Action<GameplayDiceRollResult, PlayerToken, IReadOnlyDictionary<string, string>> DiceRolled;

    public GameplayDiceRollResult ResolveGameplayDiceRoll(
        string context,
        RollInputOverride? rollOverride = null,
        PlayerToken actor = null,
        PlayerToken relatedToken = null,
        HexCell sourceHex = null,
        HexCell targetHex = null,
        bool jackpotEnabled = true,
        Dictionary<string, string> details = null,
        GameplayLuckModel luckModel = null)
    {
        if (CounterAttack.Online.OnlineRoomSession.IsGuest)
            throw new InvalidOperationException("Guest replicas cannot resolve gameplay dice");
        GameplayAudioEvents.PublishIncident(this, GameplayAudioEvents.IncidentKind.DiceRequested);
        luckModel ??= GameplayLuckModel.Capture(context, actor == null ? null : actor.isHomeTeam ? "Home" : "Away", actor, details);
        TimingRollSequence++;
        rollOverride = TakeOnlineCommandRollOverride() ?? rollOverride;
        DecisionTiming.EndRoll();
        int randomRoll;
        bool randomJackpot;
        if (jackpotEnabled && helperFunctions != null)
        {
            (randomRoll, randomJackpot) = helperFunctions.DiceRoll();
        }
        else
        {
            randomRoll = UnityEngine.Random.Range(1, 7);
            randomJackpot = false;
        }

        bool overrideUsed = rollOverride.HasValue && rollOverride.Value.hasOverride;
        int resolvedRoll = overrideUsed
            ? Mathf.Clamp(rollOverride.Value.isJackpot ? 6 : rollOverride.Value.roll, 1, 6)
            : randomRoll;
        bool resolvedJackpot = jackpotEnabled && (overrideUsed ? rollOverride.Value.isJackpot : randomJackpot);

        GameplayDiceRollResult rollResult = new GameplayDiceRollResult
        {
            context = context,
            roll = resolvedRoll,
            isJackpot = resolvedJackpot,
            jackpotEnabled = jackpotEnabled,
            overrideUsed = overrideUsed,
            randomRoll = randomRoll,
            randomJackpot = randomJackpot
        };
        PublishOnlineRoll(rollResult, actor);
        DiceRolled?.Invoke(rollResult, actor, details);

        Dictionary<string, string> resultDetails = details != null
            ? new Dictionary<string, string>(details)
            : new Dictionary<string, string>();
        if (overrideUsed)
        {
            AddDetail(resultDetails, "overrideRoll", rollOverride.Value.roll);
            AddDetail(resultDetails, "overrideJackpot", rollOverride.Value.isJackpot);
        }

        GameplayEvent gameplayEvent = CreateGameplayEvent(
            "dice.roll",
            actor: actor,
            relatedToken: relatedToken,
            sourceHex: sourceHex ?? actor?.GetCurrentHex(),
            targetHex: targetHex);
        if (gameplayEvent == null)
        {
            return rollResult;
        }

        gameplayEvent.dice = new GameplayDiceEvent
        {
            luck = luckModel,
            luckJackpotEnabled = jackpotEnabled && helperFunctions != null,
            context = context,
            roll = resolvedRoll,
            isJackpot = resolvedJackpot,
            jackpotEnabled = jackpotEnabled,
            overrideUsed = overrideUsed,
            randomRoll = randomRoll,
            randomJackpot = randomJackpot,
            modifiers = resultDetails
        };
        gameplayEvent.result = CreateResult(context, "resolved", resultDetails);
        AppendGameplayEvent(gameplayEvent);
        return rollResult;
    }

    public void RecordStructuredGameLogAction(
        PlayerToken token,
        ActionType actionType,
        int value = 1,
        PlayerToken connectedToken = null,
        string tackleType = "",
        string shotType = "",
        string recoveryType = "",
        string saveType = "")
    {
        GameplayAudioEvents.PublishAction(this, token, actionType, value, tackleType, recoveryType, saveType, connectedToken);
        if (value > 0 && actionType == ActionType.GroundDuelWon && tackleType == "foul")
            MatchEventAnnouncements.Publish(MatchBannerEvent.Foul, token != null ? token.playerName : string.Empty);
        Dictionary<string, string> details = CreateDetails(
            ("actionType", actionType.ToString()),
            ("value", value),
            ("tackleType", tackleType),
            ("shotType", shotType),
            ("recoveryType", recoveryType),
            ("saveType", saveType));

        GameplayEvent gameplayEvent = CreateGameplayEvent(
            "stats.action",
            actor: token,
            relatedToken: connectedToken,
            sourceHex: token != null ? token.GetCurrentHex() : null,
            targetHex: connectedToken != null ? connectedToken.GetCurrentHex() : null);
        if (gameplayEvent == null)
        {
            return;
        }

        gameplayEvent.result = CreateResult(
            actionType.ToString(),
            MapActionOutcome(actionType),
            details);
        AppendGameplayEvent(gameplayEvent);
    }

    public void RecordExpectedRecovery(
        PlayerToken token,
        float expectedValue,
        PlayerToken connectedToken = null,
        string recoveryType = "",
        float playerTotal = 0f,
        float teamTotal = 0f)
    {
        Dictionary<string, string> details = CreateDetails(
            ("stat", "xRecovery"),
            ("value", expectedValue),
            ("recoveryType", recoveryType),
            ("playerTotal", playerTotal),
            ("teamTotal", teamTotal),
            ("tackling", token != null ? token.tackling : 0));

        RecordGameplayOutcome(
            "stats.expected_recovery",
            "x_recovery",
            "accumulated",
            actor: token,
            relatedToken: connectedToken,
            sourceHex: token != null ? token.GetCurrentHex() : null,
            targetHex: connectedToken != null ? connectedToken.GetCurrentHex() : null,
            details: details);
    }

    public void RecordGameplayOutcome(
        string kind,
        string action,
        string outcome,
        PlayerToken actor = null,
        PlayerToken relatedToken = null,
        HexCell sourceHex = null,
        HexCell targetHex = null,
        Dictionary<string, string> details = null,
        string preStateHash = null)
    {
        GameplayEvent gameplayEvent = CreateGameplayEvent(
            kind,
            actor: actor,
            relatedToken: relatedToken,
            sourceHex: sourceHex,
            targetHex: targetHex);
        if (gameplayEvent == null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(preStateHash))
        {
            gameplayEvent.preStateHash = preStateHash;
        }
        gameplayEvent.result = CreateResult(action, outcome, details);
        gameplayEvent.postStateHash = ComputeGameplayStateHash();
        AppendGameplayEvent(gameplayEvent);
    }

    public void RecordGameplaySnapshot(
        string kind,
        string action,
        string outcome,
        PlayerToken actor = null,
        HexCell sourceHex = null,
        Dictionary<string, string> details = null)
    {
        GameplayEvent gameplayEvent = CreateGameplayEvent(
            kind,
            actor: actor,
            sourceHex: sourceHex ?? ball?.GetCurrentHex());
        if (gameplayEvent == null)
        {
            return;
        }

        gameplayEvent.result = CreateResult(action, outcome, details);
        gameplayEvent.snapshot = BuildGameplaySnapshotSummary(gameplayEvent.sequenceNumber);
        gameplayEvent.postStateHash = ComputeGameplayStateHash();
        AppendGameplayEvent(gameplayEvent);
    }

    public void RecordBallMove(HexCell sourceHex, HexCell targetHex, string movementType, int? roll = null)
    {
        if (sourceHex == targetHex)
        {
            return;
        }

        Dictionary<string, string> details = CreateDetails(
            ("movementType", movementType),
            ("roll", roll));

        RecordGameplayOutcome(
            "ball.move",
            "ball_move",
            targetHex == null ? "cleared" : "moved",
            sourceHex: sourceHex,
            targetHex: targetHex,
            details: details);
    }

    public void RecordTokenMove(PlayerToken token, HexCell sourceHex, HexCell targetHex, string movementType)
    {
        if (token == null || sourceHex == targetHex || tokenStepMoveLoggingSuppressionDepth > 0)
        {
            return;
        }

        RecordGameplayOutcome(
            "token.move",
            "token_move",
            targetHex == null ? "removed" : "moved",
            actor: token,
            sourceHex: sourceHex,
            targetHex: targetHex,
            details: CreateDetails(("movementType", movementType)));
    }

    public void RecordTokenPathMove(
        PlayerToken token,
        HexCell sourceHex,
        HexCell targetHex,
        IReadOnlyList<HexCell> path,
        bool isDribble,
        bool carriedBall,
        bool countedForDistance,
        string movementType)
    {
        if (token == null || sourceHex == targetHex || path == null || path.Count == 0)
        {
            return;
        }

        GameplayEvent gameplayEvent = CreateGameplayEvent(
            "token.move",
            actor: token,
            sourceHex: sourceHex,
            targetHex: targetHex);
        if (gameplayEvent == null)
        {
            return;
        }

        List<RoomHexCoordinates> pathHexes = new List<RoomHexCoordinates>();
        if (sourceHex != null)
        {
            pathHexes.Add(RoomHexCoordinates.FromHex(sourceHex));
        }

        foreach (HexCell step in path)
        {
            RoomHexCoordinates coordinates = RoomHexCoordinates.FromHex(step);
            if (coordinates == null)
            {
                continue;
            }

            RoomHexCoordinates previous = pathHexes.Count > 0 ? pathHexes[pathHexes.Count - 1] : null;
            if (previous == null || previous.x != coordinates.x || previous.z != coordinates.z)
            {
                pathHexes.Add(coordinates);
            }
        }

        gameplayEvent.movementPath = new GameplayMovementPath
        {
            isDribble = isDribble,
            carriedBall = carriedBall,
            countedForDistance = countedForDistance,
            stepCount = path.Count,
            hexes = pathHexes
        };
        gameplayEvent.result = CreateResult(
            "token_move",
            targetHex == null ? "removed" : "moved",
            CreateDetails(
                ("movementType", movementType),
                ("stepCount", path.Count),
                ("pathHexCount", pathHexes.Count),
                ("isDribble", isDribble),
                ("carriedBall", carriedBall),
                ("countedForDistance", countedForDistance)));
        gameplayEvent.postStateHash = ComputeGameplayStateHash();
        AppendGameplayEvent(gameplayEvent);
    }

    public void RecordPossessionChanged(TeamInAttack previousTeamInAttack, TeamInAttack nextTeamInAttack)
    {
        RecordGameplayOutcome(
            "possession.changed",
            "change_possession",
            "changed",
            details: CreateDetails(
                ("fromTeamInAttack", previousTeamInAttack.ToString()),
                ("toTeamInAttack", nextTeamInAttack.ToString())));
    }

    public void RecordPossessionStatus(HexCell ballHex, bool previousAttackHasPossession, bool nextAttackHasPossession)
    {
        if (previousAttackHasPossession == nextAttackHasPossession)
        {
            return;
        }

        RecordGameplayOutcome(
            "possession.status_changed",
            "update_possession_after_ball",
            nextAttackHasPossession ? "attack_retained" : "attack_lost",
            targetHex: ballHex,
            details: CreateDetails(
                ("previousAttackHasPossession", previousAttackHasPossession),
                ("nextAttackHasPossession", nextAttackHasPossession)));
    }

    public void RecordMatchTransition(string transition, string outcome, Dictionary<string, string> details = null, string preStateHash = null)
    {
        if (transition == "half_time" && outcome == "started")
            GameplayAudioEvents.PublishIncident(this, GameplayAudioEvents.IncidentKind.HalfTime);
        else if ((transition == "full_time" || transition == "extra_time_full_time") && outcome == "match_ended")
            GameplayAudioEvents.PublishIncident(this, GameplayAudioEvents.IncidentKind.FullTime);
        RecordGameplayOutcome(
            "match.transition",
            transition,
            outcome,
            sourceHex: ball?.GetCurrentHex(),
            details: details,
            preStateHash: preStateHash);
    }

    public void RecordFinalThirdPhaseStarted(string context, bool bothSides, bool isSecondPhase, string movingTeam, int eligibleTokenCount)
    {
        RecordGameplayOutcome(
            "action.phase",
            "final_third",
            "started",
            sourceHex: ball?.GetCurrentHex(),
            details: CreateDetails(
                ("context", context),
                ("bothSides", bothSides),
                ("isSecondPhase", isSecondPhase),
                ("movingTeam", movingTeam),
                ("eligibleTokenCount", eligibleTokenCount)));
    }

    public void RecordFinalThirdPhaseEnded(string context, bool bothSides, bool isSecondPhase, string movedTokenKeys, string forfeitedTokenKeys = "")
    {
        Dictionary<string, string> details = CreateDetails(
            ("context", context),
            ("bothSides", bothSides),
            ("isSecondPhase", isSecondPhase),
            ("movedTokenKeys", movedTokenKeys),
            ("forfeitedTokenKeys", forfeitedTokenKeys));

        RecordGameplayOutcome(
            "action.phase",
            "final_third",
            "ended",
            sourceHex: ball?.GetCurrentHex(),
            details: details);
        RecordGameplaySnapshot(
            "snapshot.final_third_boundary",
            "final_third",
            "resolved",
            sourceHex: ball?.GetCurrentHex(),
            details: details);
    }

    private void RecordAvailableActions(string reason)
    {
        GameplayEvent gameplayEvent = CreateGameplayEvent(
            "action.availability",
            sourceHex: ball?.GetCurrentHex());
        if (gameplayEvent == null)
        {
            return;
        }

        GameplayAvailableActions availableActions = BuildAvailableActions(reason);
        List<string> availableActionNames = availableActions.actions
            .Where(action => action != null && action.available)
            .Select(action => action.action)
            .ToList();

        gameplayEvent.availableActions = availableActions;
        gameplayEvent.result = CreateResult(
            "available_actions",
            "recorded",
            CreateDetails(
                ("reason", reason),
                ("availableActionCount", availableActionNames.Count),
                ("availableActions", string.Join(",", availableActionNames)),
                ("groundPassMaxDistance", availableActions.groundPassMaxDistance),
                ("difficulty", availableActions.difficulty)));
        gameplayEvent.postStateHash = ComputeGameplayStateHash();
        AppendGameplayEvent(gameplayEvent);
    }

    private GameplayAvailableActions BuildAvailableActions(string reason)
    {
        return new GameplayAvailableActions
        {
            reason = reason,
            state = currentState.ToString(),
            difficulty = difficulty_level,
            groundPassMaxDistance = pendingGroundBallDistance,
            actions = new List<GameplayAvailableAction>
            {
                CreateAvailableAction(
                    MatchActionKind.MovementPhase,
                    "M",
                    movementPhaseManager != null && movementPhaseManager.isAvailable,
                    autoCommitOnSelection: false,
                    selectionMode: "movement_selection"),
                CreateAvailableAction(
                    MatchActionKind.StandardPass,
                    "P",
                    groundBallManager != null && groundBallManager.isAvailable,
                    autoCommitOnSelection: difficulty_level >= 3,
                    selectionMode: difficulty_level >= 3 ? "target_selection_commits" : "preview_then_confirm_target",
                    imposedMaxDistance: pendingGroundBallDistance),
                CreateAvailableAction(
                    MatchActionKind.FirstTimePass,
                    "F",
                    firstTimePassManager != null && firstTimePassManager.isAvailable,
                    autoCommitOnSelection: false,
                    selectionMode: difficulty_level >= 3 ? "target_selection_commits" : "preview_then_confirm_target"),
                CreateAvailableAction(
                    MatchActionKind.HighPass,
                    "C",
                    highPassManager != null && highPassManager.isAvailable,
                    autoCommitOnSelection: false,
                    selectionMode: "target_preview"),
                CreateAvailableAction(
                    MatchActionKind.LongBall,
                    "L",
                    longBallManager != null && longBallManager.isAvailable,
                    autoCommitOnSelection: false,
                    selectionMode: "target_preview"),
                CreateAvailableAction(
                    MatchActionKind.Shot,
                    "S",
                    shotManager != null && shotManager.isAvailable,
                    autoCommitOnSelection: false,
                    selectionMode: "target_selection")
            }
        };
    }

    private GameplayAvailableAction CreateAvailableAction(
        MatchActionKind actionKind,
        string key,
        bool available,
        bool autoCommitOnSelection,
        string selectionMode,
        int imposedMaxDistance = 0)
    {
        return new GameplayAvailableAction
        {
            action = FormatActionKind(actionKind),
            key = key,
            available = available,
            autoCommitOnSelection = autoCommitOnSelection,
            selectionMode = selectionMode,
            imposedMaxDistance = imposedMaxDistance
        };
    }

    public void RecordInitialSetupSnapshot()
    {
        if (initialSetupSnapshotRecorded
            || gameData?.runtimeSnapshot != null
            || gameData?.events == null
            || gameData.events.Any(gameplayEvent => gameplayEvent?.kind == "snapshot.initial_state"))
        {
            return;
        }

        GameplayEvent gameplayEvent = CreateGameplayEvent(
            "snapshot.initial_state",
            sourceHex: ball?.GetCurrentHex());
        if (gameplayEvent == null)
        {
            return;
        }

        gameplayEvent.result = CreateResult(
            "initial_setup",
            "recorded",
            CreateDetails(("source", "initial_scene_setup")));
        gameplayEvent.snapshot = BuildGameplaySnapshotSummary(gameplayEvent.sequenceNumber);
        gameplayEvent.postStateHash = ComputeGameplayStateHash();
        AppendGameplayEvent(gameplayEvent);
        initialSetupSnapshotRecorded = true;
    }

    private void AppendActionBoundarySnapshot(MatchActionKind actionKind)
    {
        if (actionKind == MatchActionKind.None)
        {
            return;
        }

        GameplayEvent gameplayEvent = CreateGameplayEvent(
            "snapshot.action_boundary",
            actor: LastTokenToTouchTheBallOnPurpose,
            sourceHex: ball?.GetCurrentHex());
        if (gameplayEvent == null)
        {
            return;
        }

        string actionName = FormatActionKind(actionKind);
        gameplayEvent.result = CreateResult(
            actionName,
            "resolved",
            CreateDetails(
                ("action", actionName),
                ("actionKind", actionKind.ToString()),
                ("completedActionsThisHalf", completedActionsThisHalf),
                ("totalCompletedActions", totalCompletedActions)));
        gameplayEvent.snapshot = BuildGameplaySnapshotSummary(gameplayEvent.sequenceNumber);
        gameplayEvent.postStateHash = ComputeGameplayStateHash();
        AppendGameplayEvent(gameplayEvent);
    }

    private GameplayEvent CreateGameplayEvent(
        string kind,
        PlayerToken actor = null,
        PlayerToken relatedToken = null,
        HexCell sourceHex = null,
        HexCell targetHex = null)
    {
        EnsureGameplayEventLogInitialized();
        if (!ShouldRecordGameplayEvents)
        {
            return null;
        }

        GameplayEvent gameplayEvent = new GameplayEvent
        {
            sequenceNumber = nextGameplayEventSequence++,
            schemaVersion = GameplayEvent.CurrentSchemaVersion,
            timestampUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
            currentHalf = Mathf.Max(1, currentHalf),
            clockDisplay = GetClockDisplayText().Replace("\n", " | "),
            matchClockSeconds = GetDisplayRegulationSeconds(),
            currentGameState = currentState.ToString(),
            teamInAttack = teamInAttack.ToString(),
            attackHasPossession = attackHasPossession,
            kind = kind,
            actorTokenKey = GetStableTokenKey(actor),
            sourceHex = RoomHexCoordinates.FromHex(sourceHex),
            targetHex = RoomHexCoordinates.FromHex(targetHex),
            instruction = CaptureInstructionSnapshotForEvent(),
            preStateHash = ComputeGameplayStateHash()
        };

        if (relatedToken != null)
        {
            gameplayEvent.relatedTokenKeys.Add(GetStableTokenKey(relatedToken));
        }

        return gameplayEvent;
    }

    private void AppendGameplayEvent(GameplayEvent gameplayEvent)
    {
        if (gameplayEvent == null || !ShouldRecordGameplayEvents)
        {
            return;
        }

        gameData.events.Add(gameplayEvent);
        MarkLiveLogDirty();
    }

    private GameplaySnapshotSummary BuildGameplaySnapshotSummary(int sequenceNumber)
    {
        GameplaySnapshotSummary snapshot = new GameplaySnapshotSummary
        {
            sequenceNumber = sequenceNumber,
            ballHex = RoomHexCoordinates.FromHex(ball?.GetCurrentHex()),
            score = new GameplayScoreSnapshot
            {
                home = gameData?.stats?.homeTeamStats?.totalGoals ?? 0,
                away = gameData?.stats?.awayTeamStats?.totalGoals ?? 0
            },
            currentState = currentState.ToString(),
            possession = teamInAttack.ToString(),
            attackHasPossession = attackHasPossession,
            currentHalf = Mathf.Max(1, currentHalf),
            clockDisplay = GetClockDisplayText().Replace("\n", " | "),
            matchClockSeconds = GetDisplayRegulationSeconds()
        };

        snapshot.tokens = PlayerToken.InLoadedScenes()
            .Where(token => token != null)
            .OrderBy(token => token.isHomeTeam ? 0 : 1)
            .ThenBy(token => token.jerseyNumber)
            .Select(token => new GameplayTokenStateSummary
            {
                tokenKey = GetStableTokenKey(token),
                hex = RoomHexCoordinates.FromHex(token.GetCurrentHex()),
                status = BuildTokenStatus(token)
            })
            .ToList();

        return snapshot;
    }

    private string ComputeGameplayStateHash()
    {
        StringBuilder builder = new StringBuilder();
        builder.Append("state=").Append(currentState).Append('|');
        builder.Append("team=").Append(teamInAttack).Append('|');
        builder.Append("attackPoss=").Append(attackHasPossession).Append('|');
        builder.Append("half=").Append(currentHalf).Append('|');
        builder.Append("clock=").Append(GetDisplayRegulationSeconds()).Append('|');
        builder.Append("actions=").Append(completedActionsThisHalf).Append('/').Append(totalCompletedActions).Append('|');
        builder.Append("score=")
            .Append(gameData?.stats?.homeTeamStats?.totalGoals ?? 0)
            .Append('-')
            .Append(gameData?.stats?.awayTeamStats?.totalGoals ?? 0)
            .Append('|');
        builder.Append("ball=").Append(FormatHex(ball?.GetCurrentHex())).Append('|');

        foreach (PlayerToken token in PlayerToken.InLoadedScenes()
            .Where(token => token != null)
            .OrderBy(token => token.isHomeTeam ? 0 : 1)
            .ThenBy(token => token.jerseyNumber))
        {
            builder.Append(GetStableTokenKey(token))
                .Append('@')
                .Append(FormatHex(token.GetCurrentHex()))
                .Append(':')
                .Append(BuildTokenStatus(token))
                .Append('|');
        }

        using (SHA256 sha256 = SHA256.Create())
        {
            byte[] bytes = Encoding.UTF8.GetBytes(builder.ToString());
            byte[] hashBytes = sha256.ComputeHash(bytes);
            return ToLowerHex(hashBytes);
        }
    }

    private static string ToLowerHex(byte[] bytes)
    {
        const string hex = "0123456789abcdef";
        char[] chars = new char[bytes.Length * 2];
        for (int i = 0; i < bytes.Length; i++)
        {
            chars[i * 2] = hex[bytes[i] >> 4];
            chars[i * 2 + 1] = hex[bytes[i] & 0x0F];
        }

        return new string(chars);
    }

    private static GameplayEventResult CreateResult(
        string action,
        string outcome,
        Dictionary<string, string> details = null)
    {
        return new GameplayEventResult
        {
            action = action,
            outcome = outcome,
            details = details ?? new Dictionary<string, string>()
        };
    }

    public static Dictionary<string, string> CreateDetails(params (string Key, object Value)[] values)
    {
        Dictionary<string, string> details = new Dictionary<string, string>();
        if (values == null)
        {
            return details;
        }

        foreach ((string key, object value) in values)
        {
            AddDetail(details, key, value);
        }

        return details;
    }

    private static List<GameplayChoiceOption> BuildChoiceOptions(params (string Key, string Action, string Label)[] options)
    {
        List<GameplayChoiceOption> choiceOptions = new List<GameplayChoiceOption>();
        if (options == null)
        {
            return choiceOptions;
        }

        foreach ((string key, string action, string label) in options)
        {
            choiceOptions.Add(new GameplayChoiceOption
            {
                key = key,
                action = action,
                label = label
            });
        }

        return choiceOptions;
    }

    private static Dictionary<string, string> MergeDetails(
        Dictionary<string, string> existingDetails,
        params (string Key, object Value)[] values)
    {
        Dictionary<string, string> details = existingDetails != null
            ? new Dictionary<string, string>(existingDetails)
            : new Dictionary<string, string>();

        if (values == null)
        {
            return details;
        }

        foreach ((string key, object value) in values)
        {
            AddDetail(details, key, value);
        }

        return details;
    }

    private static void AddPreviewRelatedTokens(GameplayEvent gameplayEvent, GameplayActionPreview preview)
    {
        if (gameplayEvent == null || preview == null)
        {
            return;
        }

        AddRelatedTokenKey(gameplayEvent, preview.targetTokenKey);
        if (preview.pathInteractions == null)
        {
            return;
        }

        foreach (GameplayPathInteractionPreview interaction in preview.pathInteractions)
        {
            AddRelatedTokenKey(gameplayEvent, interaction?.defenderTokenKey);
        }
    }

    private static void AddRelatedTokenKey(GameplayEvent gameplayEvent, string tokenKey)
    {
        if (gameplayEvent == null
            || string.IsNullOrWhiteSpace(tokenKey)
            || tokenKey == gameplayEvent.actorTokenKey)
        {
            return;
        }

        gameplayEvent.relatedTokenKeys ??= new List<string>();
        if (!gameplayEvent.relatedTokenKeys.Contains(tokenKey))
        {
            gameplayEvent.relatedTokenKeys.Add(tokenKey);
        }
    }

    private static void AddDetail(Dictionary<string, string> details, string key, object value)
    {
        if (details == null || string.IsNullOrWhiteSpace(key) || value == null)
        {
            return;
        }

        string formattedValue = FormatInvariant(value);
        if (!string.IsNullOrWhiteSpace(formattedValue))
        {
            details[key] = formattedValue;
        }
    }

    private static string FormatInvariant(object value)
    {
        return value switch
        {
            null => string.Empty,
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString()
        };
    }

    private static string FormatTeamSide(bool? isHomeTeam)
    {
        if (!isHomeTeam.HasValue)
        {
            return null;
        }

        return isHomeTeam.Value ? "Home" : "Away";
    }

    private static string BuildKeyChord(KeyPressData keyData)
    {
        StringBuilder builder = new StringBuilder();
        if (keyData.ctrl) builder.Append("Ctrl+");
        if (keyData.alt) builder.Append("Alt+");
        if (keyData.shift) builder.Append("Shift+");
        builder.Append(keyData.key);
        return builder.ToString();
    }

    public static string GetStableTokenKey(PlayerToken token)
    {
        return token == null ? null : BuildTokenKey(token.isHomeTeam, token.jerseyNumber);
    }

    private static string FormatHex(HexCell hex)
    {
        return hex == null
            ? null
            : string.Format(
                CultureInfo.InvariantCulture,
                "{0},{1}",
                hex.coordinates.x,
                hex.coordinates.z);
    }

    private static string FormatRoomHex(RoomHexCoordinates hex)
    {
        return hex == null
            ? null
            : string.Format(
                CultureInfo.InvariantCulture,
                "{0},{1}",
                hex.x,
                hex.z);
    }

    private string BuildTokenStatus(PlayerToken token)
    {
        if (token == null)
        {
            return string.Empty;
        }

        List<string> statuses = new List<string>();
        statuses.Add(token.isPlaying ? "playing" : "bench");
        bool tokenTeamIsAttackingSide = token.isHomeTeam == (teamInAttack == TeamInAttack.Home);
        statuses.Add(tokenTeamIsAttackingSide ? "attacker" : "defender");
        if (ball != null && token.GetCurrentHex() != null && ball.GetCurrentHex() == token.GetCurrentHex())
        {
            statuses.Add("has_ball");
        }
        if (token.IsGoalKeeper) statuses.Add("gk");
        if (token.isBooked) statuses.Add("booked");
        if (token.isInjured) statuses.Add("injured");
        if (token.isSentOff) statuses.Add("sent_off");
        if (token.requiresSubstitution) statuses.Add("requires_substitution");
        if (token.wasSubbedOn) statuses.Add("subbed_on");
        if (token.wasSubbedOff) statuses.Add("subbed_off");
        return string.Join(",", statuses);
    }

    private static string FormatActionKind(MatchActionKind actionKind)
    {
        return actionKind switch
        {
            MatchActionKind.MovementPhase => "movement",
            MatchActionKind.StandardPass => "standard_pass",
            MatchActionKind.FirstTimePass => "first_time_pass",
            MatchActionKind.HighPass => "high_pass",
            MatchActionKind.LongBall => "long_ball",
            MatchActionKind.Header => "header",
            MatchActionKind.BallControl => "ball_control",
            MatchActionKind.Shot => "shot",
            MatchActionKind.Snapshot => "snapshot",
            _ => "none"
        };
    }

    private static string MapActionOutcome(ActionType actionType)
    {
        return actionType switch
        {
            ActionType.PassCompleted => "completed",
            ActionType.InterceptionSuccess => "success",
            ActionType.ShotOnTarget => "on_target",
            ActionType.ShotBlocked => "blocked",
            ActionType.ShotBlockMade => "block_made",
            ActionType.ShotOffTarget => "off_target",
            ActionType.GoalScored => "goal",
            ActionType.OwnGoalScored => "own_goal",
            ActionType.BallRecovery => "recovered",
            ActionType.GroundDuelWon => "won",
            ActionType.AerialChallengeWon => "won",
            ActionType.SaveMade => "save_made",
            ActionType.YellowCardShown => "yellow_card",
            ActionType.RedCardShown => "red_card",
            ActionType.Injured => "injury",
            ActionType.Substituted => "substitution",
            ActionType.CornerWon => "corner_won",
            _ => "recorded"
        };
    }

    // // Define other match-specific variables here (e.g., time, score, teams)
    // private int homeScore = 0;
    // private int awayScore = 0;

    private void Awake()
    {
        if (CounterAttack.Online.OnlineRoomSession.IsGuest)
        {
            if (gameObject.scene.name == CounterAttack.Online.OnlineRoomStartup.SceneName
                && CounterAttack.Online.OnlineRoomSession.Current.HasInitialData)
            {
                Instance = this;
                InitializeAuthoredOnlineMatch(CounterAttack.Online.OnlineRoomSession.Current.CaptureInitialData());
            }
            return;
        }
        Debug.Log("MatchManager Awake() - Starting Initialization");
        Debug.Log($"⚠️ MatchManager Awake() - Entity ID: {GetEntityId()}");

        // Set up the singleton instance
        if (Instance == null)
        {
            Instance = this;
            EnsurePenaltyKickManager();
            EnsureOffsideManager();
            // DontDestroyOnLoad(gameObject); // Keep MatchManager persistent
        }
        else
        {
            Debug.LogWarning("⚠️ Duplicate MatchManager detected! Destroying new instance.");
            Destroy(gameObject);
            return;
        }
    }

    public PenaltyKickManager EnsurePenaltyKickManager()
    {
        if (penaltyKickManager == null)
        {
            penaltyKickManager = FindAnyObjectByType<PenaltyKickManager>();
            Debug.Log($"PenaltyKickManager found in scene: {penaltyKickManager != null}");
        }

        if (penaltyKickManager == null)
        {
            penaltyKickManager = gameObject.AddComponent<PenaltyKickManager>();
        }

        penaltyKickManager.Configure(this, hexGrid, ball, movementPhaseManager, shotManager);
        if (movementPhaseManager != null)
        {
            movementPhaseManager.penaltyKickManager = penaltyKickManager;
        }

        return penaltyKickManager;
    }

    public PenaltyShootoutManager EnsurePenaltyShootoutManager()
    {
        PenaltyShootoutManager manager = FindAnyObjectByType<PenaltyShootoutManager>();
        if (manager == null)
        {
            manager = gameObject.AddComponent<PenaltyShootoutManager>();
        }

        manager.Configure(this);
        return manager;
    }

    public OffsideManager EnsureOffsideManager()
    {
        if (offsideManager == null)
        {
            offsideManager = FindAnyObjectByType<OffsideManager>();
        }

        if (offsideManager == null)
        {
            offsideManager = gameObject.AddComponent<OffsideManager>();
        }

        offsideManager.Configure(this);
        return offsideManager;
    }

    public void MarkPenaltyShootoutInProgress()
    {
        isMatchComplete = false;
    }

    public void MarkPenaltyShootoutComplete()
    {
        isMatchComplete = true;
    }

    public void MarkNextGoalAsPenalty(bool suppressAssist = true)
    {
        nextGoalIsPenalty = true;
        suppressAssistForNextGoal = suppressAssist;
    }

    private bool ConsumeNextGoalIsPenalty()
    {
        bool value = nextGoalIsPenalty;
        nextGoalIsPenalty = false;
        return value;
    }

    private bool ConsumeSuppressAssistForNextGoal()
    {
        bool value = suppressAssistForNextGoal;
        suppressAssistForNextGoal = false;
        return value;
    }

    internal bool RoomInitializationFinished { get; private set; }

    IEnumerator Start()
    {
        if (CounterAttack.Online.OnlineRoomSession.IsGuest) yield break;
        Debug.Log($"⚠️ MatchManager Start() - Entity ID: {GetEntityId()}");
        RoomAIDecisionTraceService.ResetSession();
        RoomLiveLogService.ResetSession();
        LoadGameSettingsFromJson();
        // Resolve fresh-match possession before PlayerTokenManager creates its tokens.
        var opening = gameData?.openingSetup;
        teamInAttack = opening?.KickoffTeam ?? TeamInAttack.Home;
        if (opening != null) attackHasPossession = true;
        firstHalfKickoffTeam = teamInAttack;
        homeTeamDirection = opening?.DirectionFor(true) ?? TeamAttackingDirection.LeftToRight;
        awayTeamDirection = opening?.DirectionFor(false) ?? TeamAttackingDirection.RightToLeft;
        yield return new WaitUntil(() => gameData != null && gameData.rosters != null && gameData.rosters.home.Count > 10 && gameData.rosters.away.Count > 10);
        if (gameData != null && gameData.gameSettings != null)
        {
            ClampLoadedMatchSettings();
            difficulty_level = gameData.gameSettings.playerAssistance;
        }
        if (gameData != null && gameData.gameSettings != null)
        {
            refereeLeniency = int.Parse(gameData.gameSettings.referee[^1].ToString());
        }
        {
            if (ball != null)
            {
                PlayerToken.SetBallReference(ball);
                Debug.Log("Ball reference assigned to PlayerToken class.");
            }
            else
            {
                Debug.LogError("Ball object not found in the scene!");
            }
        }
        // Wait until the grid is fully initialized
        yield return new WaitUntil(() => hexGrid != null && hexGrid.IsGridInitialized());
        EnsurePenaltyKickManager();
        Debug.Log("⚠️ MatchManager Start() - Checking gameData...");
        if (gameData == null)
        {
            Debug.LogWarning("⚠️ gameData was NULL in Start! Reinitializing...");
            gameData = new GameData();
        }

        if (gameData.stats == null)
        {
            Debug.LogWarning("⚠️ gameData.stats was NULL in Start! Reinitializing...");
            gameData.stats = new Stats();
        }
        InitializeSubstitutionCountsFromStats();

        ShotStatisticsRepair.RepairSavedGoals(gameData);

        if (gameData.gameLog == null)
        {
            Debug.LogWarning("⚠️ gameData.gameLog was NULL in Start! Reinitializing...");
            gameData.gameLog = new GameLog(gameData.stats);  // Now `stats` is guaranteed to exist
        }
        else
        {
            gameData.gameLog.RebindStats(gameData.stats);
        }
        EnsureGameplayEventLogInitialized();
        Debug.Log($"🔍 Home Roster: {JsonConvert.SerializeObject(gameData.rosters.home, Formatting.Indented)}");
        Debug.Log($"🔍 Away Roster: {JsonConvert.SerializeObject(gameData.rosters.away, Formatting.Indented)}");
        Debug.Log($"🔍 GameLog: {JsonConvert.SerializeObject(gameData.gameLog, Formatting.Indented)}");
        // Debug.Log($"✅ Final gameLog: {JsonUtility.ToJson(gameData.gameLog, true)}");
        // Initialize the match in the KickOffSetup state
        currentState = GameState.KickOffSetup;
        Debug.Log("Game initialized in KickOffSetup state.");
        ResetMatchClockForNewMatch();
        ResolveClockDependencies();
        if (gameData.runtimeSnapshot != null)
        {
            StartCoroutine(RestoreRuntimeSnapshotWhenReady(gameData.runtimeSnapshot));
            yield break;
        }
        else if (!Application.isEditor && gameData.openingSetup == null)
        {
            yield return new WaitUntil(() => playerTokenManager != null && playerTokenManager.allTokens.Count >= 22);
            ConfigureStandaloneRoomAsAwayGoalRestart();
        }
        else
        {
            // A newly created Editor match has no runtime snapshot to restore. The
            // restore path activates KickoffManager through
            // RebuildManagersAfterRuntimeRestore(), but the fresh-match path must
            // do so explicitly or KickoffManager ignores every click/key while the
            // MatchManager remains in KickOffSetup.
            kickoffManager?.StartPreKickoffPhase();
        }
        RoomInitializationFinished = true;
    }

    private void ConfigureStandaloneRoomAsAwayGoalRestart()
    {
        ClearGoalKickRestartTaker();
        teamInAttack = TeamInAttack.Home;
        firstHalfKickoffTeam = teamInAttack;
        attackHasPossession = true;
        currentState = GameState.PostGoalKickOffSetup;
        homeTeamDirection = TeamAttackingDirection.LeftToRight;
        awayTeamDirection = TeamAttackingDirection.RightToLeft;
        ClearLastTokenChain();
        SetSubstitutionsAvailable(true, "Standalone Room loaded after away goal");
        PlaceBallOnKickoffHex();
        kickoffManager?.StartPostGoalKickoffSetupPhase();
        Debug.Log("Standalone Room loaded as post-goal restart after Away scored. Home will select the kick-off taker.");
    }

    private void InitializeSubstitutionCountsFromStats()
    {
        gameData.stats.homeTeamStats ??= new TeamStats();
        gameData.stats.awayTeamStats ??= new TeamStats();
        homeSubstitutionsUsed = Mathf.Clamp(gameData.stats.homeTeamStats.totalSubstiutions, 0, GetSubstitutionLimit(true));
        awaySubstitutionsUsed = Mathf.Clamp(gameData.stats.awayTeamStats.totalSubstiutions, 0, GetSubstitutionLimit(false));
    }

    private void Update()
    {
        if (CounterAttack.Online.OnlineRoomSession.IsGuest) return;
        // // Handle state transitions or global inputs, like starting the match
        // if (currentState == GameState.KickOffSetup && Input.GetKeyDown(KeyCode.Space))
        // {
        //     StartMatch();
        // }

        // if (currentState == GameState.StandardPassAttempt)
        // {
        //     // Here you could manage inputs like the player selecting a pass target (by clicking a hex)
        //     // You can also trigger transitions between game states based on player actions
        // }
        if (CounterAttack.Online.OnlineRoomSession.Current?.HasInitialData != true)
        {
            // The learner can read indefinitely. Never let a timer submit a tutorial action.
            if (TutorialRoom.Active != null) RefreshDecisionTiming();
            else
            {
                AdvanceDecisionTiming(GameClock.DeltaTime);
                UpdateMatchClock();
            }
        }
        FlushLiveLogIfDue();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            FlushLiveLogBeforeExit();
        }
    }

    private void OnApplicationQuit()
    {
        FlushLiveLogBeforeExit();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            // Returning to the campaign already removed the temporary Room run.
            if (gameData?.campaignMatch == null || CampaignRoomMatch.IsActive)
                FlushLiveLogBeforeExit();
            Instance = null;
        }
    }

    private void FlushLiveLogIfDue()
    {
        if (!liveLogDirty || Time.unscaledTime < nextLiveLogFlushTime)
        {
            return;
        }

        nextLiveLogFlushTime = Time.unscaledTime + LiveLogFlushIntervalSeconds;
        if (!FlushLiveLogNow(out _, out string message))
        {
            LogLiveLogFailure(message);
        }
    }

    private void FlushLiveLogBeforeExit()
    {
        // Incremental JSONL flushing clears liveLogDirty without rewriting the
        // resumable save. Pause/exit must therefore force one full synchronization
        // even when all event segments were already current.
        if (!FlushLiveLogNow(out _, out string message, force: true))
        {
            LogLiveLogFailure(message);
        }
    }

    private void LogLiveLogFailure(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        if (message == lastLiveLogFailureMessage && Time.unscaledTime < nextLiveLogFailureWarningTime)
        {
            return;
        }

        lastLiveLogFailureMessage = message;
        nextLiveLogFailureWarningTime = Time.unscaledTime + 10f;
        Debug.LogWarning(message);
    }

    private void ClampLoadedMatchSettings()
    {
        if (gameData?.gameSettings == null)
        {
            return;
        }

        gameData.gameSettings.halfDuration = Mathf.Clamp(gameData.gameSettings.halfDuration, 15, 60);
        gameData.gameSettings.fixtureLighting = FixtureLightingOptions.Normalize(gameData.gameSettings.fixtureLighting);
        gameData.gameSettings.numberOfHalfs = Mathf.Clamp(gameData.gameSettings.numberOfHalfs, 1, 2);
        if (!IsStandardTwoHalfMatch() && TieBreakerIncludesExtraTime())
        {
            gameData.gameSettings.tiebreaker = TieBreakerIncludesPenalties() ? "Penalties" : "None";
        }
    }

    private void ResetMatchClockForNewMatch()
    {
        DecisionTiming.Clear();
        TimingRollSequence = 0;
        ClearOnlineRollHistory();
        possessionActionTeam = null;
        stoppagePresentationVersion++;
        stoppageActionsPanel?.Cancel(this);
        currentHalf = 1;
        currentHalfRegulationSeconds = 0f;
        completedActionsThisHalf = 0;
        totalCompletedActions = 0;
        isClockRunning = false;
        isHalfExpired = false;
        extraActionsDetermined = false;
        extraActionsTotal = 0;
        extraActionsRemaining = 0;
        isWaitingForExtraActionsRoll = false;
        isMatchComplete = false;
        isHalfTimeFlowRunning = false;
        isTieBreakerTossRunning = false;
        isPauseMenuOpen = false;
        isHalfEndPendingAfterGoalFlow = false;
        pendingHalfGateContinuation = null;
        currentCommittedActionKind = MatchActionKind.None;
        hasUnresolvedCommittedExtraAction = false;
        committedExtraActionNumber = 0;
        pendingShotGoalTimeLabel = string.Empty;
        pendingShotGoalExtraActionNumber = 0;
        extraTimeSubstitutionCreditGranted = false;
    }

    private void ResolveClockDependencies()
    {
        if (finalThirdManager == null)
        {
            finalThirdManager = FindAnyObjectByType<FinalThirdManager>();
        }

        if (goalFlowManager == null)
        {
            goalFlowManager = FindAnyObjectByType<GoalFlowManager>();
        }

        if (kickoffManager == null)
        {
            kickoffManager = FindAnyObjectByType<KickoffManager>();
        }

        if (freeKickManager == null)
        {
            freeKickManager = FindAnyObjectByType<FreeKickManager>();
        }

        if (helperFunctions == null)
        {
            helperFunctions = FindAnyObjectByType<HelperFunctions>();
        }
    }

    internal void SetTutorialClock(int seconds)
    {
        if (TutorialRoom.Active == null || seconds <= currentHalfRegulationSeconds) return;
        CreditPossessionTime(teamInAttack, seconds - currentHalfRegulationSeconds);
        currentHalfRegulationSeconds = seconds;
    }

    private void UpdateMatchClock()
    {
        AdvanceMatchTime(GameClock.DeltaTime);
    }

    private void AdvanceMatchTime(float elapsedSeconds)
    {
        if (timingFallbackAppliedThisTick || !CanAdvanceMatchClock() || elapsedSeconds <= 0f)
        {
            return;
        }

        float multiplier = useFastClock ? Mathf.Max(1f, fastClockMultiplier) : 1f;
        float halfLimitSeconds = GetHalfDurationSeconds();
        float liveSeconds = Mathf.Min(elapsedSeconds * multiplier,
            Mathf.Max(0f, halfLimitSeconds - currentHalfRegulationSeconds));
        // Live possession follows recoveries/restart awards immediately, independently
        // of the starter retained for the fixed stoppage-action allocation.
        CreditPossessionTime(teamInAttack, liveSeconds);
        // Account for elapsed time only when the game's clock rules permit it.
        // AI analysis must neither pause open play nor bypass a stopped restart.
        currentHalfRegulationSeconds += liveSeconds;
        if (currentHalfRegulationSeconds >= halfLimitSeconds)
        {
            currentHalfRegulationSeconds = halfLimitSeconds;
            isHalfExpired = true;
            isClockRunning = false;
            Debug.Log($"Half {currentHalf} regulation time expired. Current action may finish before stoppage actions are determined.");
        }
    }

    private bool CanAdvanceMatchClock()
    {
        return isClockRunning
            && !DecisionTiming.HoldsMatchClock
            && !isHalfExpired
            && !isMatchComplete
            && !isHalfTimeFlowRunning
            && !isPauseMenuOpen
            && !RoomInputOwnership.IntroActive
            && !CoinTossPanelController.IsRoomVisible
            && !HeaderChallengePanelController.IsMatchClockHeld
            && !DuelResolutionPanelController.IsMatchClockHeld
            && !StoppageActionsPanelController.IsMatchClockHeld
            && !IsClockPausedForCurrentState();
    }

    private void CreditPossessionTime(TeamInAttack team, float seconds)
    {
        TeamStats stats = gameData?.stats?.GetTeamStats(team == TeamInAttack.Home);
        if (stats != null) stats.totalPossessionSeconds += seconds;
    }

    private bool IsClockPausedForCurrentState()
    {
        if (goalFlowManager != null && goalFlowManager.isActivated)
        {
            return true;
        }

        return currentState == GameState.KickOffSetup
            || currentState == GameState.PostGoalKickOffSetup
            || currentState == GameState.KickOffTakerSelection
            || currentState == GameState.WaitingForThrowInTaker
            || currentState == GameState.GoalKick
            || currentState == GameState.HalfTime
            || currentState == GameState.MatchEnded
            || IsFreeKickClockPaused(currentState)
            || currentState.ToString().StartsWith("Penalty", StringComparison.Ordinal);
    }

    private bool IsFreeKickClockPaused(GameState state)
    {
        if (!IsFreeKickPreparationState(state))
        {
            return false;
        }

        if (freeKickManager == null)
        {
            freeKickManager = FindAnyObjectByType<FreeKickManager>();
        }

        return freeKickManager == null || freeKickManager.ShouldPauseMatchClockForState(state);
    }

    private static bool IsFreeKickPreparationState(GameState state)
    {
        return state == GameState.FreeKickKickerSelect
            || state == GameState.FreeKickAttGK
            || state == GameState.FreeKickDefGK1
            || state == GameState.FreeKickAtt1
            || state == GameState.FreeKickAtt2
            || state == GameState.FreeKickAtt3
            || state == GameState.FreeKickDef1
            || state == GameState.FreeKickDef2
            || state == GameState.FreeKickDef3
            || state == GameState.FreeKickDefGK2
            || state == GameState.FreeKickAttMovement3
            || state == GameState.FreeKickDefMovement3;
    }

    public void PauseMatchClockForSetPiecePrep()
    {
        isClockRunning = false;
    }

    public void ResumeMatchClockForLivePlay()
    {
        if (!isHalfExpired && !isMatchComplete)
        {
            isClockRunning = true;
        }
    }

    public void SetPauseMenuOpen(bool isOpen)
    {
        isPauseMenuOpen = isOpen;
    }

    private float GetHalfDurationSeconds()
    {
        if (IsExtraTimeHalf(currentHalf))
        {
            return ExtraTimeHalfDurationMinutes * 60f;
        }

        int durationMinutes = gameData?.gameSettings != null
            ? Mathf.Clamp(gameData.gameSettings.halfDuration, 15, 60)
            : StandardHalfDurationMinutes;
        return durationMinutes * 60f;
    }

    public int GetCurrentHalfDurationMinutesForAI()
    {
        return Mathf.RoundToInt(GetHalfDurationSeconds() / 60f);
    }

    private int GetConfiguredNumberOfHalfs()
    {
        return gameData?.gameSettings != null
            ? Mathf.Clamp(gameData.gameSettings.numberOfHalfs, 1, 2)
            : 2;
    }

    public int GetConfiguredHalfCountForAI()
    {
        return GetConfiguredNumberOfHalfs();
    }

    private int GetCurrentMatchHalfLimit()
    {
        int normalHalfs = GetConfiguredNumberOfHalfs();
        if (normalHalfs == StandardNumberOfHalfs && currentHalf > normalHalfs)
        {
            return normalHalfs + ExtraTimeHalfs;
        }

        return normalHalfs;
    }

    private bool IsStandardTwoHalfMatch()
    {
        return gameData?.gameSettings != null
            && Mathf.Clamp(gameData.gameSettings.halfDuration, 15, 60) == StandardHalfDurationMinutes
            && Mathf.Clamp(gameData.gameSettings.numberOfHalfs, 1, 2) == StandardNumberOfHalfs;
    }

    private bool TieBreakerIncludesExtraTime()
    {
        return (gameData?.gameSettings?.tiebreaker ?? string.Empty).IndexOf("Extra Time", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private bool TieBreakerIncludesPenalties()
    {
        return (gameData?.gameSettings?.tiebreaker ?? string.Empty).IndexOf("Penalties", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private bool IsScoreTied()
    {
        int home = gameData?.stats?.homeTeamStats?.totalGoals ?? 0;
        int away = gameData?.stats?.awayTeamStats?.totalGoals ?? 0;
        return CampaignRoomMatch.IsTieLevel(home, away) ?? (home == away);
    }

    private bool IsExtraTimeHalf(int half)
    {
        return IsStandardTwoHalfMatch() && half > StandardNumberOfHalfs;
    }

    public int GetStoppageActionCap() => IsExtraTimeHalf(currentHalf) ? 3 : 7;

    public string GetCurrentPeriodLabel()
    {
        if (IsExtraTimeHalf(currentHalf))
        {
            int extraHalf = currentHalf - StandardNumberOfHalfs;
            return extraHalf == 1 ? "Extra time — first half" : extraHalf == 2
                ? "Extra time — second half" : $"Extra time — half {extraHalf}";
        }
        return currentHalf == 1 ? "First half" : currentHalf == 2 ? "Second half" : $"Half {currentHalf}";
    }

    private int GetDisplayRegulationSeconds()
    {
        int priorHalfSeconds;
        if (IsExtraTimeHalf(currentHalf))
        {
            int extraHalfIndex = currentHalf - StandardNumberOfHalfs - 1;
            priorHalfSeconds = (StandardNumberOfHalfs * StandardHalfDurationMinutes * 60)
                + (Mathf.Max(0, extraHalfIndex) * ExtraTimeHalfDurationMinutes * 60);
        }
        else
        {
            int halfDurationSeconds = Mathf.RoundToInt(GetHalfDurationSeconds());
            priorHalfSeconds = (currentHalf - 1) * halfDurationSeconds;
        }

        return priorHalfSeconds + Mathf.FloorToInt(currentHalfRegulationSeconds);
    }

    private int GetCurrentHalfEndMinute()
    {
        if (IsExtraTimeHalf(currentHalf))
        {
            return StandardNumberOfHalfs * StandardHalfDurationMinutes
                + ((currentHalf - StandardNumberOfHalfs) * ExtraTimeHalfDurationMinutes);
        }

        return Mathf.RoundToInt((currentHalf * GetHalfDurationSeconds()) / 60f);
    }

    public string GetClockDisplayText()
    {
        string regulation = FormatClockSeconds(GetDisplayRegulationSeconds());
        if (!isHalfExpired)
        {
            return regulation;
        }

        if (!extraActionsDetermined)
        {
            return $"{regulation}\n00:00 (+?)";
        }

        int playedExtraActions = Mathf.Clamp(extraActionsTotal - extraActionsRemaining, 0, extraActionsTotal);
        string extraActionsClock = FormatClockSeconds(playedExtraActions * 60);
        return $"{regulation}\n{extraActionsClock} (+{extraActionsTotal})";
    }

    private static string FormatClockSeconds(int totalSeconds)
    {
        int minutes = Mathf.Max(0, totalSeconds) / 60;
        int seconds = Mathf.Max(0, totalSeconds) % 60;
        return $"{minutes:00}:{seconds:00}";
    }

    public int GetCurrentGoalMinute()
    {
        if (isHalfExpired && extraActionsDetermined)
        {
            int halfBaseMinute = GetCurrentHalfEndMinute();
            if (pendingShotGoalExtraActionNumber > 0)
            {
                return halfBaseMinute + pendingShotGoalExtraActionNumber;
            }

            int extraActionNumber = ResolveCurrentGoalExtraActionNumber();
            return halfBaseMinute + Mathf.Max(0, extraActionNumber);
        }

        return Mathf.Max(1, Mathf.CeilToInt(GetDisplayRegulationSeconds() / 60f));
    }

    public string GetCurrentGoalMinuteLabel()
    {
        if (!string.IsNullOrWhiteSpace(pendingShotGoalTimeLabel))
        {
            return pendingShotGoalTimeLabel;
        }

        if (isHalfExpired && extraActionsDetermined)
        {
            int halfBaseMinute = GetCurrentHalfEndMinute();
            int extraActionNumber = ResolveCurrentGoalExtraActionNumber();
            return $"{halfBaseMinute}'+{Mathf.Max(1, extraActionNumber)}'";
        }

        return $"{GetCurrentGoalMinute()}'";
    }

    private int ResolveCurrentGoalExtraActionNumber()
    {
        if (committedExtraActionNumber > 0)
        {
            return committedExtraActionNumber;
        }

        return Mathf.Clamp(extraActionsTotal - extraActionsRemaining + 1, 1, Mathf.Max(1, extraActionsTotal));
    }

    // public void PrintGameLog()
    // {
    //     Debug.Log("📜 Game Log Contents:");
    //     foreach (string entry in gameData.gameLog)
    //     {
    //         Debug.Log(entry);
    //     }
    // }
    // Call this when players are fully instantiated
    
    public void NotifyPlayersInstantiated()
    {
        if (OnPlayersInstantiated != null)
        {
            OnPlayersInstantiated.Invoke();
        }
    }

    private void OnEnable()
    {
        if (CounterAttack.Online.OnlineRoomSession.IsGuest) return;
        GameInputManager.OnClick += OnClickReceived;
        GameInputManager.OnKeyPress += OnKeyReceived;
    }

    private void OnDisable()
    {
        stoppagePresentationVersion++;
        stoppageActionsPanel?.Cancel(this);
        GameInputManager.OnClick -= OnClickReceived;
        GameInputManager.OnKeyPress -= OnKeyReceived;
    }

    private void OnClickReceived(PlayerToken token, HexCell hex)
    {
    }

    private void OnKeyReceived(KeyPressData keyData)
    {
        if (MatchManager.Instance?.TryDispatchTimedRoll(this, keyData, OnKeyReceived) == true) return;
        if (keyData.isConsumed) return;
        bool hasRollOverride = RollInputOverride.TryParse(keyData, out RollInputOverride rollOverride);
        if (isWaitingForExtraActionsRoll && (keyData.key == KeyCode.R || hasRollOverride)
            && (IsOnlineAuthorityControlled || stoppageActionsPanel == null || !stoppageActionsPanel.HasSceneBindings || stoppageActionsPanel.IsAwaitingRoll))
        {
            DetermineExtraActions(hasRollOverride ? (RollInputOverride?)rollOverride : null);
            keyData.Consume(nameof(MatchManager));
            return;
        }

        if (currentState == GameState.GoalKick
            && pendingGoalKickRestartTaker != null
            && keyData.key == KeyCode.K)
        {
            TriggerGoalkeeperKick();
            keyData.Consume(nameof(MatchManager));
        }
    }

    // Example method to start the match
    public void StartMatch()
    {
        HexCell kickoffHex = ball != null ? ball.GetCurrentHex() : null;
        PlayerToken kickoffToken = kickoffHex != null ? kickoffHex.GetOccupyingToken() : null;
        if (kickoffHex == null)
        {
            Debug.LogWarning("Cannot start match because the ball is not on a hex yet.");
            return;
        }

        if (kickoffToken == null)
        {
            Debug.LogWarning($"Cannot start match because no token is on the ball hex {kickoffHex.coordinates}.");
            return;
        }

        string preTransitionStateHash = ComputeGameplayStateHash();
        currentState = GameState.KickoffBlown;
        kickoffGroundPassOnly = !isEditorDirectPlayFixture;
        possessionActionTeam = teamInAttack;
        OfferStandardGroundBallPass();
        groundBallManager.isAvailable = true;
        highPassManager.isAvailable = !kickoffGroundPassOnly;
        longBallManager.isAvailable = !kickoffGroundPassOnly;
        LastTokenToTouchTheBallOnPurpose = kickoffToken;
        if (currentHalf == 1 && totalCompletedActions == 0) firstHalfKickoffTeam = teamInAttack;
        isClockRunning = true;
        RefreshAerialTargetPrecomputations();
        RecordMatchTransition(
            "match_started",
            "started",
            CreateDetails(
                ("kickoffTokenKey", GetStableTokenKey(kickoffToken)),
                ("kickoffHex", FormatHex(kickoffHex))),
            preStateHash: preTransitionStateHash);
        RecordAvailableActions("initial_kickoff");
        // Start the timer or wait for the next Action to be called to start it.
        Debug.Log("Match Kicked Off. Awaiting for Attacking Team Press [P] to start the Standard Pass Attempt, and the timer.");
    }

    public void SwitchSides()
    {
        // Swap the attacking directions for both teams
        if (homeTeamDirection == TeamAttackingDirection.LeftToRight)
        {
            homeTeamDirection = TeamAttackingDirection.RightToLeft;
            awayTeamDirection = TeamAttackingDirection.LeftToRight;
        }
        else
        {
            homeTeamDirection = TeamAttackingDirection.LeftToRight;
            awayTeamDirection = TeamAttackingDirection.RightToLeft;
        }

        // Log the switch for debugging
        Debug.Log("Sides switched. Home team is now attacking " + homeTeamDirection + " and away team is attacking " + awayTeamDirection);
    }

    public void ChangePossession()
    {
        movementPhaseManager?.goalKeeperManager?.CancelDeferredPickup();
        TeamInAttack previousTeamInAttack = teamInAttack;
        // Switch the team in attack
        if (teamInAttack == TeamInAttack.Home)
        {
            teamInAttack = TeamInAttack.Away;
        }
        else
        {
            teamInAttack = TeamInAttack.Home;
        }
        // Loop through all hexes and swap attacker/defender status
        foreach (HexCell hex in hexGrid.cells)
        {
            // Swap isAttackOccupied and isDefenseOccupied
            bool temp = hex.isAttackOccupied;
            hex.isAttackOccupied = hex.isDefenseOccupied;
            hex.isDefenseOccupied = temp;

            // Update the highlights during development
            if (hex.isAttackOccupied)
            {
                hex.HighlightHex("isAttackOccupied");  // Use a distinct color for attackers
            }
            else if (hex.isDefenseOccupied)
            {
                hex.HighlightHex("isDefenseOccupied");  // Use a distinct color for defenders
            }
            else
            {
                hex.ResetHighlight();  // Reset to normal if neither
            }
        }
        Debug.Log($"Possession changed! {teamInAttack} now is the Attacking Team.");
        // Now update the PlayerTokens to reflect the new possession
        UpdatePlayerTokensAfterPossessionChange();
        if (handlingOwner != null && !handlingOwner.isAttacker)
        {
            handlingOwner = null;
            handlingEligibility = GoalkeeperHandlingEligibility.None;
        }
        RecordPossessionChanged(previousTeamInAttack, teamInAttack);

    }

    public void UpdatePossessionAfterPass(HexCell ballHex)
    {
        List<HexCell> attackerHexes = hexGrid.GetAttackerHexes();
        bool previousAttackHasPossession = attackHasPossession;

        // Check if the ball is on an attacker's hex
        if (attackerHexes.Contains(ballHex))
        {
            attackHasPossession = true;
            // Debug.Log("Attacking team retains possession.");
        }
        else
        {
            attackHasPossession = false;
            // Debug.Log("Attacking team lost possession.");
        }
        Debug.Log($"Attacking team has possession: {attackHasPossession}.");
        RecordPossessionStatus(ballHex, previousAttackHasPossession, attackHasPossession);
    }

    public void OfferShortGroundBallPass()
    {
        pendingGroundBallDistance = ShortGroundBallDistance;
        ApplyPendingGroundBallDistance();
    }

    public void OfferStandardGroundBallPass()
    {
        pendingGroundBallDistance = StandardGroundBallDistance;
        ApplyPendingGroundBallDistance();
    }

    private void ResetPendingGroundBallOffer()
    {
        pendingGroundBallDistance = StandardGroundBallDistance;
    }

    private void ApplyPendingGroundBallDistance()
    {
        if (groundBallManager != null)
        {
            groundBallManager.imposedDistance = pendingGroundBallDistance;
        }
    }

    public void SetHangingPass(string passType, PlayerToken excludedCollector = null)
    {
        hangingPassType = passType;
        hangingPassExcludedCollector = excludedCollector;
    }

    public void ClearHangingPass()
    {
        hangingPassType = null;
        hangingPassExcludedCollector = null;
    }

    public void MarkSetPieceTakerForNextTouchExclusion(PlayerToken taker)
    {
        setPieceTakerExcludedFromNextTouch = taker;
        if (taker != null)
        {
            Debug.Log($"{taker.name} took the set piece and cannot be the next player to touch the ball.");
        }
    }

    public void ClearSetPieceTakerNextTouchExclusion(PlayerToken tokenWhoTouched = null)
    {
        if (setPieceTakerExcludedFromNextTouch == null)
        {
            return;
        }

        if (tokenWhoTouched == null || tokenWhoTouched != setPieceTakerExcludedFromNextTouch)
        {
            setPieceTakerExcludedFromNextTouch = null;
        }
    }

    public bool CanTokenCollectHangingPass(PlayerToken token)
    {
        return token != null
            && setPieceTakerExcludedFromNextTouch != token
            && (offsideManager == null || ShouldSkipOffsideAssessmentForRestart() || !offsideManager.ShouldBlockCollection(token))
            && (string.IsNullOrEmpty(hangingPassType) || hangingPassExcludedCollector != token);
    }

    public void MarkNextBallCollectionToClearPrevious()
    {
        // A loose ball in space breaks the purposeful-touch chain when it is next collected.
        clearPreviousOnNextBallCollection = true;
    }

    public void ClearPendingLooseBallCollectionReset()
    {
        clearPreviousOnNextBallCollection = false;
    }

    public void ClearLastTokenChain(bool preserveHandling = false)
    {
        if (!preserveHandling) ResetGoalkeeperHandling();
        LastTokenToTouchTheBallOnPurpose = null;
        PreviousTokenToTouchTheBallOnPurpose = null;
        ClearSetPieceTakerNextTouchExclusion();
    }

    public void SetLastTokenFromLooseBall(PlayerToken inputToken)
    {
        // Loose-ball contact is not a purposeful pass, so the new holder starts a fresh chain.
        ClearLastTokenChain(preserveHandling: true);
        SetLastToken(inputToken);
        ClearOffsideForLegalCollection(inputToken, "loose_ball_collection");
        clearPreviousOnNextBallCollection = false;
    }

    public void ApplyBallCollectionOwnership(PlayerToken inputToken)
    {
        if (clearPreviousOnNextBallCollection)
        {
            SetLastTokenFromLooseBall(inputToken);
            return;
        }

        SetLastToken(inputToken);
        ClearOffsideForLegalCollection(inputToken, "ball_collection");
    }

    public bool TryHandleOffsideCollection(PlayerToken token, string source, HexCell offenceHex = null)
    {
        return offsideManager != null
            && offsideManager.TryHandleOffsideCollection(token, source, offenceHex);
    }

    public void ClearOffsideForLegalCollection(PlayerToken token, string reason)
    {
        offsideManager?.ClearIfLegalCollector(token, reason);
    }

    public void CleanupLiveActionForOffside()
    {
        groundBallManager?.CleanUpPass();
        firstTimePassManager?.CleanUpFTP();
        highPassManager?.CleanUpHighPass();
        FindAnyObjectByType<HeaderManager>()?.CleanUpHeader();
        longBallManager?.CleanUpLongBall();
        movementPhaseManager?.ResetMovementPhase();
        if (looseBallManager != null && looseBallManager.isActivated)
        {
            looseBallManager.EndLooseBallPhase(completeDeferredShotResolution: false);
        }
    }

    private void AssessOffsideBeforeOptions(string context)
    {
        if (ShouldSkipOffsideAssessmentForRestart())
        {
            offsideManager?.ClearStoredOffside($"restart_exempt_{context}");
            return;
        }

        EnsureOffsideManager()?.EvaluateAndStore(context);
    }

    private bool ShouldSkipOffsideAssessmentForRestart()
    {
        return currentState == GameState.KickOffSetup
            || currentState == GameState.PostGoalKickOffSetup
            || currentState == GameState.KickOffTakerSelection
            || currentState == GameState.KickoffBlown
            || currentState == GameState.WaitingForThrowInTaker
            || currentState == GameState.QuickThrow
            || currentState == GameState.GoalKick
            || (freeKickManager != null && freeKickManager.isCornerKick);
    }

    public void ResolveActionBeforeFinalThird(
        MatchActionKind actionKind,
        Action continuation,
        bool consumesExtraAction = true,
        bool allowContinuationAfterFinalExtraAction = false)
    {
        RecordResolvedAction(actionKind, consumesExtraAction);
        Action continuationWithSnapshot = () =>
        {
            continuation?.Invoke();
            AppendActionBoundarySnapshot(actionKind);
        };

        if (isHalfExpired && !extraActionsDetermined)
        {
            pendingHalfGateContinuation = continuationWithSnapshot;
            EnterExtraActionsRollPrompt();
            return;
        }

        if (ShouldWhistleForHalfEnd())
        {
            if (allowContinuationAfterFinalExtraAction && continuation != null)
            {
                continuationWithSnapshot.Invoke();
                return;
            }

            BeginHalfEndFlow();
            AppendActionBoundarySnapshot(actionKind);
            return;
        }

        continuationWithSnapshot.Invoke();
    }

    public void RecordResolvedAction(MatchActionKind actionKind, bool consumesExtraAction = true)
    {
        if (actionKind == MatchActionKind.None || !consumesExtraAction)
        {
            return;
        }

        completedActionsThisHalf++;
        totalCompletedActions++;

        if (isHalfExpired && extraActionsDetermined && extraActionsRemaining > 0)
        {
            // Stoppage is measured in actions: each consumed action represents a minute.
            CreditPossessionTime(possessionActionTeam ?? teamInAttack, 60f);
            offeredThisAction = false;
            extraActionsRemaining = Mathf.Max(0, extraActionsRemaining - 1);
        }

        if (actionKind == currentCommittedActionKind)
        {
            hasUnresolvedCommittedExtraAction = false;
            committedExtraActionNumber = 0;
            currentCommittedActionKind = MatchActionKind.None;
        }
    }

    public void RecordSnapshotBallStarted()
    {
        int snapshotExtraActionNumber = ResolveSnapshotExtraActionNumber();
        RecordResolvedAction(MatchActionKind.Snapshot);
        AppendActionBoundarySnapshot(MatchActionKind.Snapshot);
        if (isHalfExpired && extraActionsDetermined)
        {
            int halfBaseMinute = GetCurrentHalfEndMinute();
            pendingShotGoalTimeLabel = $"{halfBaseMinute}'+{snapshotExtraActionNumber}'";
            pendingShotGoalExtraActionNumber = snapshotExtraActionNumber;
        }
    }

    public void ClearPendingShotGoalTimeLabel()
    {
        pendingShotGoalTimeLabel = string.Empty;
        pendingShotGoalExtraActionNumber = 0;
    }

    private int ResolveSnapshotExtraActionNumber()
    {
        if (!isHalfExpired || !extraActionsDetermined)
        {
            return 0;
        }

        if (hasUnresolvedCommittedExtraAction && currentCommittedActionKind == MatchActionKind.MovementPhase)
        {
            return Mathf.Clamp(committedExtraActionNumber + 1, 1, Mathf.Max(1, extraActionsTotal));
        }

        return ResolveCurrentGoalExtraActionNumber();
    }

    private bool ShouldWhistleForHalfEnd()
    {
        return isHalfExpired && extraActionsDetermined && extraActionsRemaining <= 0;
    }

    private void EnterExtraActionsRollPrompt()
    {
        isWaitingForExtraActionsRoll = true;
        if (movementPhaseManager != null) movementPhaseManager.isAvailable = false;
        if (groundBallManager != null) groundBallManager.isAvailable = false;
        if (firstTimePassManager != null) firstTimePassManager.isAvailable = false;
        if (highPassManager != null) highPassManager.isAvailable = false;
        if (longBallManager != null) longBallManager.isAvailable = false;
        if (shotManager != null) shotManager.isAvailable = false;
        stoppageActionsPanel?.Begin(this);
        Debug.Log($"Half {currentHalf} regulation time is up. Attacking team rolls a normal D6 for stoppage actions. Press [R].");
    }

    private void DetermineExtraActions(RollInputOverride? rollOverride = null)
    {
        GameplayDiceRollResult diceRoll = ResolveGameplayDiceRoll(
            "stoppage_extra_actions",
            rollOverride,
            actor: LastTokenToTouchTheBallOnPurpose,
            sourceHex: ball?.GetCurrentHex(),
            jackpotEnabled: false,
            details: CreateDetails(("refereeLeniency", refereeLeniency)));
        int roll = diceRoll.roll;
        extraActionsTotal = Mathf.Min(refereeLeniency + roll, GetStoppageActionCap());
        offeredThisAction = false;
        extraActionsRemaining = extraActionsTotal;
        extraActionsDetermined = true;
        isWaitingForExtraActionsRoll = false;
        MatchEventAnnouncements.Publish(MatchBannerEvent.StoppageTime, $"{extraActionsTotal} added actions");
        RecordGameplayOutcome(
            "clock.extra_actions",
            "stoppage_actions_roll",
            "determined",
            details: CreateDetails(
                ("roll", roll),
                ("refereeLeniency", refereeLeniency),
                ("extraActionsTotal", extraActionsTotal)));
        Debug.Log($"Stoppage actions determined: referee leniency {refereeLeniency} + roll {roll} = {refereeLeniency + roll}, capped to {extraActionsTotal}.");

        Action continuation = pendingHalfGateContinuation;
        pendingHalfGateContinuation = null;
        // Calculation/logging remain synchronous, including non-UI/scripted callers.
        // Only a visible stoppage result defers the existing restart callback.
        if (stoppageActionsPanel != null && stoppageActionsPanel.IsAwaitingRoll)
        {
            shownStoppageResult = stoppagePresentationVersion;
            var presentation = stoppageActionsPanel.ShowResultAndWait(this, diceRoll, refereeLeniency, extraActionsTotal);
            StartCoroutine(ResumeAfterStoppagePresentation(presentation, stoppagePresentationVersion, continuation));
            return;
        }
        CompleteExtraActionsRoll(continuation);
    }

    private IEnumerator ResumeAfterStoppagePresentation(IEnumerator presentation, int version, Action continuation)
    {
        yield return presentation;
        if (version != stoppagePresentationVersion) yield break;
        shownStoppageResult = null;
        CompleteExtraActionsRoll(continuation);
    }

    private void CompleteExtraActionsRoll(Action continuation)
    {
        if (extraActionsRemaining <= 0)
        {
            BeginHalfEndFlow();
            return;
        }
        continuation?.Invoke();
    }

    public bool TryEnterExtraActionsRollBeforeRestart(Action restartContinuation)
    {
        if (!isHalfExpired || extraActionsDetermined || isMatchComplete)
        {
            return false;
        }

        pendingHalfGateContinuation = restartContinuation;
        EnterExtraActionsRollPrompt();
        Debug.Log("Post-regulation goal restart is waiting for stoppage actions roll before kick-off setup.");
        return true;
    }

    private void BeginHalfEndFlow()
    {
        ResetGoalkeeperHandling();
        pendingHalfGateContinuation = null;
        isWaitingForExtraActionsRoll = false;
        isClockRunning = false;
        hasUnresolvedCommittedExtraAction = false;
        committedExtraActionNumber = 0;
        currentCommittedActionKind = MatchActionKind.None;
        ClearOrdinaryActionAvailability();

        if (TryDeferHalfEndUntilGoalCelebration())
        {
            return;
        }

        CompleteHalfEndFlow();
    }

    private bool TryDeferHalfEndUntilGoalCelebration()
    {
        ResolveClockDependencies();
        if (goalFlowManager == null || !goalFlowManager.isActivated)
        {
            return false;
        }

        if (isHalfEndPendingAfterGoalFlow)
        {
            return true;
        }

        isHalfEndPendingAfterGoalFlow = true;
        bool matchWillEnd = currentHalf >= GetCurrentMatchHalfLimit()
            || (currentHalf == GetConfiguredNumberOfHalfs() && !ShouldStartExtraTime());
        goalFlowManager.CompleteAfterCelebrationWithoutPostGoalReset(CompleteDeferredHalfEndAfterGoal);
        Debug.Log(matchWillEnd
            ? "Full-time is pending after the goal celebration. Suppressing post-goal reset."
            : "Half-time is pending after the goal celebration. Suppressing post-goal reset and waiting for half-time reset.");
        return true;
    }

    private void CompleteDeferredHalfEndAfterGoal()
    {
        isHalfEndPendingAfterGoalFlow = false;
        CompleteHalfEndFlow();
    }

    private void CompleteHalfEndFlow()
    {
        if (isHalfTimeFlowRunning || isTieBreakerTossRunning) return;
        if (currentHalf == GetConfiguredNumberOfHalfs() && ShouldStartExtraTime())
        {
            GrantExtraTimeSubstitutionCreditIfNeeded();
            StartCoroutine(RunHalfTimeFlow());
            return;
        }

        if (currentHalf >= GetCurrentMatchHalfLimit())
        {
            CompleteMatchAfterFinalHalf();
            return;
        }

        StartCoroutine(RunHalfTimeFlow());
    }

    private bool ShouldStartExtraTime()
    {
        return IsStandardTwoHalfMatch() && IsScoreTied() && TieBreakerIncludesExtraTime();
    }

    private void GrantExtraTimeSubstitutionCreditIfNeeded()
    {
        if (extraTimeSubstitutionCreditGranted)
        {
            return;
        }

        extraTimeSubstitutionCreditGranted = true;
        OnSubstitutionStateChanged?.Invoke();
        Debug.Log("Extra time reached. Each team receives one additional substitution.");
        RecordGameplayOutcome(
            "substitution.extra_time_credit",
            "substitution",
            "granted",
            details: CreateDetails(
                ("homeLimit", GetSubstitutionLimit(true)),
                ("awayLimit", GetSubstitutionLimit(false)),
                ("homeRemaining", GetSubstitutionsRemaining(true)),
                ("awayRemaining", GetSubstitutionsRemaining(false))));
    }

    private void CompleteMatchAfterFinalHalf()
    {
        PenaltyShootoutManager existingShootoutManager = FindAnyObjectByType<PenaltyShootoutManager>();
        if (isTieBreakerTossRunning || (existingShootoutManager != null && existingShootoutManager.IsOrderSelectionOrShootoutStarted))
        {
            Debug.Log("Ignoring duplicate final whistle because penalty shootout flow is already active.");
            return;
        }

        currentState = GameState.MatchEnded;
        isMatchComplete = true;
        isPauseMenuOpen = false;
        MatchEventAnnouncements.Publish(MatchBannerEvent.HalfTime, "Final whistle");
        RecordMatchTransition(
            IsExtraTimeHalf(currentHalf) ? "extra_time_full_time" : "full_time",
            "match_ended",
            CreateDetails(
                ("completedActionsTotal", totalCompletedActions),
                ("completedHalf", currentHalf),
                ("scoreTied", IsScoreTied()),
                ("tiebreaker", gameData?.gameSettings?.tiebreaker ?? string.Empty)));

        if (IsScoreTied() && TieBreakerIncludesPenalties())
        {
            Debug.Log("Final whistle with tied score. Opening penalty shootout coin toss.");
            MatchEventAnnouncements.Publish(MatchBannerEvent.Penalties);
            StartCoroutine(RunShootoutOpeningFlow());
            return;
        }

        Debug.Log(IsExtraTimeHalf(currentHalf) ? "Extra-time full-time whistle. Match ended." : "Full-time whistle. Match ended.");
        EndGamePanelManager.ShowMatchEndedPanel();
    }

    private void ClearOrdinaryActionAvailability()
    {
        if (movementPhaseManager != null) movementPhaseManager.isAvailable = false;
        if (groundBallManager != null) groundBallManager.isAvailable = false;
        if (firstTimePassManager != null) firstTimePassManager.isAvailable = false;
        if (highPassManager != null) highPassManager.isAvailable = false;
        if (longBallManager != null) longBallManager.isAvailable = false;
        if (shotManager != null) shotManager.isAvailable = false;
        isFTPAvailable = false;
    }

    private IEnumerator RunHalfTimeFlow()
    {
        isHalfTimeFlowRunning = true;
        currentState = GameState.HalfTime;
        RecordMatchTransition(
            "half_time",
            "started",
            CreateDetails(("completedHalf", currentHalf)));
        bool enteringExtraTime = currentHalf == GetConfiguredNumberOfHalfs() && ShouldStartExtraTime();
        MatchEventAnnouncements.Publish(MatchBannerEvent.HalfTime, $"Half {currentHalf}");
        if (enteringExtraTime) MatchEventAnnouncements.Publish(MatchBannerEvent.ExtraTime);
        Debug.Log(enteringExtraTime ? "Extra time reached. Waiting for the coin toss before resetting teams."
            : "Half-time whistle. Switching sides and resetting teams for the next kick-off.");
        ResolveClockDependencies();
        if (enteringExtraTime)
        {
            while (HeaderChallengePanelController.IsVisible || DuelResolutionPanelController.IsVisible || StoppageActionsPanelController.IsVisible)
                yield return null;
            if (!OpenRoomCoinToss(CoinTossPurpose.ExtraTime)) yield break;
            while (coinTossPanel.IsOpen) yield return null;
            var opening = coinTossPanel.Result;
            if (opening == null) yield break;
            gameData.extraTimeOpeningSetup = opening;
        }
        SetUpNextHalf(enteringExtraTime);
        possessionActionTeam = null;
        currentHalfRegulationSeconds = 0f;
        completedActionsThisHalf = 0;
        isHalfExpired = false;
        extraActionsDetermined = false;
        extraActionsTotal = 0;
        extraActionsRemaining = 0;
        pendingShotGoalTimeLabel = string.Empty;
        pendingShotGoalExtraActionNumber = 0;

        attackHasPossession = true;
        ClearLastTokenChain();

        if (goalFlowManager != null)
        {
            yield return StartCoroutine(goalFlowManager.MoveTeamsToHalfTimeResetFormation(teamInAttack == TeamInAttack.Home));
        }
        else
        {
            Debug.LogWarning("Half-time reset could not move teams because GoalFlowManager is missing.");
        }

        PlaceBallOnKickoffHex();
        currentState = GameState.PostGoalKickOffSetup;
        isClockRunning = true;
        kickoffManager?.StartPostGoalKickoffSetupPhase();
        isHalfTimeFlowRunning = false;
        RecordMatchTransition(
            "half_time",
            "completed",
            CreateDetails(("newHalf", currentHalf)));
    }

    private TeamInAttack GetKickoffTeamForHalf(int half)
    {
        TeamInAttack openingTeam = half > StandardNumberOfHalfs && gameData?.extraTimeOpeningSetup != null
            ? gameData.extraTimeOpeningSetup.KickoffTeam : firstHalfKickoffTeam;
        return half % 2 == 0 ? (openingTeam == TeamInAttack.Home ? TeamInAttack.Away : TeamInAttack.Home) : openingTeam;
    }

    private void SetUpNextHalf(bool enteringExtraTime)
    {
        if (enteringExtraTime)
        {
            homeTeamDirection = gameData.extraTimeOpeningSetup.DirectionFor(true);
            awayTeamDirection = gameData.extraTimeOpeningSetup.DirectionFor(false);
        }
        else SwitchSides();
        currentHalf++;
        teamInAttack = GetKickoffTeamForHalf(currentHalf);
    }

    private bool OpenRoomCoinToss(CoinTossPurpose purpose)
    {
        if (coinTossPanel != null && coinTossPanel.OpenForRoom(this, purpose))
        {
            FindAnyObjectByType<RoomDecisionManager>()?.SuspendThinking();
            return true;
        }
        Debug.LogError($"Cannot start {purpose}: Room requires its scene-authored Coin Toss Flip panel.");
        return false;
    }

    private IEnumerator RunShootoutOpeningFlow()
    {
        isTieBreakerTossRunning = true;
        try
        {
            while (HeaderChallengePanelController.IsVisible || DuelResolutionPanelController.IsVisible || StoppageActionsPanelController.IsVisible)
                yield return null;
            if (OpenRoomCoinToss(CoinTossPurpose.PenaltyShootout))
            {
                while (coinTossPanel.IsOpen) yield return null;
                if (coinTossPanel.ShootoutResult != null)
                {
                    gameData.penaltyShootoutSetup = coinTossPanel.ShootoutResult;
                    EnsurePenaltyShootoutManager().ShowOrderSelection();
                }
            }
        }
        finally { isTieBreakerTossRunning = false; }
    }

    private void PlaceBallOnKickoffHex()
    {
        if (hexGrid == null || ball == null)
        {
            Debug.LogError("Cannot place ball for kick-off because MatchManager is missing HexGrid or Ball.");
            return;
        }

        HexCell kickoffHex = hexGrid.GetHexCellAt(new Vector3Int(0, 0, 0));
        if (kickoffHex == null)
        {
            Debug.LogError("Cannot place ball for kick-off because hex (0,0) was not found.");
            return;
        }

        ball.PlaceAtCell(kickoffHex);
        ClearGoalKickRestartTaker();
    }

    public void ClearGoalKickRestartTaker()
    {
        pendingGoalKickRestartTaker = null;
    }

    public bool IsFinalExtraMovementPhaseSnapshotSuppressed()
    {
        return isHalfExpired
            && extraActionsDetermined
            && extraActionsRemaining <= 1
            && currentCommittedActionKind == MatchActionKind.MovementPhase
            && hasUnresolvedCommittedExtraAction
            && movementPhaseManager != null
            && movementPhaseManager.isActivated
            && movementPhaseManager.isCommitted;
    }

    // Method to trigger the standard pass attempt mode (on key press, like "P")
    public void TriggerStandardPass(PlayerToken pendingSetPieceTaker = null)
    {
        if (CounterAttack.Online.OnlineRoomSession.IsGuest) return;
        if (finalThirdManager != null && finalThirdManager.isActivated) return;
        bool isInitialKickoffPass = currentState == GameState.KickoffBlown && pendingSetPieceTaker == null;
        PlayerToken kickoffTaker = isInitialKickoffPass
            ? ball?.GetCurrentHex()?.GetOccupyingToken() ?? LastTokenToTouchTheBallOnPurpose
            : null;
        RecordActionSelection(
            isInitialKickoffPass ? "kickoff_pass" : pendingSetPieceTaker != null ? "set_piece_standard_pass" : "standard_pass",
            kickoffTaker ?? pendingSetPieceTaker ?? LastTokenToTouchTheBallOnPurpose,
            ball?.GetCurrentHex());
        bool preserveAerialPrecompute = ShouldPreserveAerialTargetPrecomputeDuringPreview();
        ClearPendingActionPreviews();
        movementPhaseManager.ResetMovementPhase();
        groundBallManager.CleanUpPass();
        firstTimePassManager.CleanUpFTP();
        highPassManager.CleanUpHighPass(preserveTargetPrecompute: preserveAerialPrecompute);
        longBallManager.CleanUpLongBall(preserveTargetPrecompute: preserveAerialPrecompute);
        RefreshAvailableActions();
        ApplyPendingGroundBallDistance();
        PlayerToken setPieceTaker = pendingSetPieceTaker ?? pendingGoalKickRestartTaker;
        if (setPieceTaker != null)
        {
            groundBallManager.SetPendingSetPieceTakerForCommit(setPieceTaker);
        }
        if (isInitialKickoffPass)
        {
            groundBallManager.ActivateKickoffGroundBall(kickoffTaker);
        }
        else
        {
            groundBallManager.ActivateGroundBall();
        }
    }

    public void TriggerQuickThrowPass()
    {
        if (finalThirdManager != null && finalThirdManager.isActivated) return;
        RecordActionSelection("quick_throw", LastTokenToTouchTheBallOnPurpose, ball?.GetCurrentHex());
        bool preserveAerialPrecompute = ShouldPreserveAerialTargetPrecomputeDuringPreview();
        ClearPendingActionPreviews();
        movementPhaseManager.ResetMovementPhase();
        groundBallManager.CleanUpPass();
        firstTimePassManager.CleanUpFTP();
        highPassManager.CleanUpHighPass(preserveTargetPrecompute: preserveAerialPrecompute);
        longBallManager.CleanUpLongBall(preserveTargetPrecompute: preserveAerialPrecompute);
        currentState = GameState.QuickThrow;
        ApplyPendingGroundBallDistance();
        groundBallManager.ActivateGroundBall(true);
        groundBallManager.CommitToThisAction();
    }

    public bool OnlineCanStartGoalkeeperKick => currentState == GameState.GoalKick
        && pendingGoalKickRestartTaker != null && highPassManager?.isAvailable == true;

    public void TriggerGoalkeeperKick(PlayerToken explicitGoalkeeper = null, bool commitImmediately = false)
    {
        if (finalThirdManager != null && finalThirdManager.isActivated) return;
        PlayerToken gkToken = explicitGoalkeeper ?? pendingGoalKickRestartTaker ?? ball.GetCurrentHex()?.GetOccupyingToken();
        if (gkToken == null)
        {
            Debug.LogError("Cannot take a Goalkeeper Kick because no goalkeeper restart taker is available.");
            return;
        }

        RecordActionSelection(
            "goalkeeper_kick",
            gkToken,
            gkToken.GetCurrentHex(),
            CreateDetails(("commitImmediately", commitImmediately)));
        bool preserveAerialPrecompute = ShouldPreserveAerialTargetPrecomputeDuringPreview();
        ClearPendingActionPreviews();
        movementPhaseManager.ResetMovementPhase();
        groundBallManager.CleanUpPass();
        firstTimePassManager.CleanUpFTP();
        highPassManager.CleanUpHighPass(preserveTargetPrecompute: preserveAerialPrecompute);
        longBallManager.CleanUpLongBall(preserveTargetPrecompute: preserveAerialPrecompute);
        RefreshAvailableActions();
        ClearLastTokenChain();
        ForceGoalKickRestartTakerAsLastToken(gkToken);
        if (gkToken.GetCurrentHex() != null)
        {
            ball.PlaceAtCell(gkToken.GetCurrentHex());
        }
        highPassManager.SetPendingSetPieceTakerForCommit(gkToken);
        highPassManager.ActivateGoalkeeperKick(commitImmediately);
    }

    public void TriggerMovement()
    {
        if (finalThirdManager != null && finalThirdManager.isActivated) return;
        RecordActionSelection("movement", LastTokenToTouchTheBallOnPurpose, ball?.GetCurrentHex());
        // All these resets are in case it is not comitted
        ClearPendingActionPreviews();
        movementPhaseManager.ResetMovementPhase();
        groundBallManager.CleanUpPass();
        firstTimePassManager.CleanUpFTP();
        highPassManager.CleanUpHighPass();
        longBallManager.CleanUpLongBall();
        RefreshAvailableActions();
        movementPhaseManager.ActivateMovementPhase();
        if (difficulty_level == 3)
        {
            movementPhaseManager.CommitToAction();
        }
    }

    public void TriggerHighPass(bool isCornerKick = false)
    {
        if (finalThirdManager != null && finalThirdManager.isActivated) return;
        RecordActionSelection(
            isCornerKick ? "corner" : "high_pass",
            LastTokenToTouchTheBallOnPurpose,
            ball?.GetCurrentHex(),
            CreateDetails(("isCornerKick", isCornerKick)));
        bool preserveAerialPrecompute = ShouldPreserveAerialTargetPrecomputeDuringPreview();
        ClearPendingActionPreviews();
        movementPhaseManager.ResetMovementPhase();
        groundBallManager.CleanUpPass();
        firstTimePassManager.CleanUpFTP();
        highPassManager.CleanUpHighPass(preserveTargetPrecompute: preserveAerialPrecompute);
        longBallManager.CleanUpLongBall(preserveTargetPrecompute: preserveAerialPrecompute);
        RefreshAvailableActions();
        PlayerToken setPieceTaker = freeKickManager != null && freeKickManager.isActivated
            ? freeKickManager.selectedKicker
            : null;
        setPieceTaker ??= setPieceTakerExcludedFromNextTouch;
        if (setPieceTaker != null)
        {
            highPassManager.SetPendingSetPieceTakerForCommit(setPieceTaker);
        }
        else
        {
            PlayerToken highPassKicker = ball?.GetCurrentHex()?.GetOccupyingToken() ?? LastTokenToTouchTheBallOnPurpose;
            highPassManager.SetHighPassKickerForTargetExclusion(highPassKicker);
        }
        highPassManager.isCornerKick = isCornerKick;
        highPassManager.ActivateHighPass();
    }
    
    public void TriggerLongPass()
    {
        if (finalThirdManager != null && finalThirdManager.isActivated) return;
        RecordActionSelection("long_ball", LastTokenToTouchTheBallOnPurpose, ball?.GetCurrentHex());
        bool preserveAerialPrecompute = ShouldPreserveAerialTargetPrecomputeDuringPreview();
        ClearPendingActionPreviews();
        movementPhaseManager.ResetMovementPhase();
        groundBallManager.CleanUpPass();
        firstTimePassManager.CleanUpFTP();
        highPassManager.CleanUpHighPass(preserveTargetPrecompute: preserveAerialPrecompute);
        longBallManager.CleanUpLongBall(preserveTargetPrecompute: preserveAerialPrecompute);
        RefreshAvailableActions();
        longBallManager.ActivateLongBall();
    }

    public void TriggerFTP()
    {
        if (finalThirdManager != null && finalThirdManager.isActivated) return;
        RecordActionSelection("first_time_pass", LastTokenToTouchTheBallOnPurpose, ball?.GetCurrentHex());
        bool preserveAerialPrecompute = ShouldPreserveAerialTargetPrecomputeDuringPreview();
        ClearPendingActionPreviews();
        movementPhaseManager.ResetMovementPhase();
        groundBallManager.CleanUpPass();
        firstTimePassManager.CleanUpFTP();
        highPassManager.CleanUpHighPass(preserveTargetPrecompute: preserveAerialPrecompute);
        longBallManager.CleanUpLongBall(preserveTargetPrecompute: preserveAerialPrecompute);
        RefreshAvailableActions();
        firstTimePassManager.ActivateFTP();
    }

    private bool ShouldPreserveAerialTargetPrecomputeDuringPreview()
    {
        return difficulty_level == 1;
    }

    private void ClearPendingActionPreviews()
    {
        if (shotManager != null)
        {
            shotManager.CancelShotCommitPreview();
        }
    }

    public void ClearNonShotActionPreviews()
    {
        movementPhaseManager?.ResetMovementPhase();
        groundBallManager?.CleanUpPass();
        firstTimePassManager?.CleanUpFTP();
        highPassManager?.CleanUpHighPass();
        longBallManager?.CleanUpLongBall();
        RefreshAvailableActions();
    }

    public void BeginCornerKickRestart()
    {
        MatchEventAnnouncements.Publish(MatchBannerEvent.CornerKick);
        pendingStopPlayRestart = PendingStopPlayRestartKind.CornerKick;
        ClearLiveActionAvailabilityForStopPlay();
    }

    public void CompletePendingStopPlayRestart()
    {
        pendingStopPlayRestart = PendingStopPlayRestartKind.None;
    }

    public void ClearLiveActionAvailabilityForStopPlay()
    {
        ResetGoalkeeperHandling();
        ClearPendingActionPreviews();
        movementPhaseManager?.ResetMovementPhase();
        groundBallManager?.CleanUpPass();
        firstTimePassManager?.CleanUpFTP();
        highPassManager?.CleanUpHighPass();
        longBallManager?.CleanUpLongBall();

        if (movementPhaseManager != null) movementPhaseManager.isAvailable = false;
        if (groundBallManager != null) groundBallManager.isAvailable = false;
        if (firstTimePassManager != null) firstTimePassManager.isAvailable = false;
        if (highPassManager != null) highPassManager.isAvailable = false;
        if (longBallManager != null) longBallManager.isAvailable = false;
        if (shotManager != null) shotManager.isAvailable = false;

        isFTPAvailable = false;
        ResetPendingGroundBallOffer();
        ApplyPendingGroundBallDistance();
        RefreshAerialTargetPrecomputations();
    }

    public void CommitToAction(
        MatchActionKind actionKind = MatchActionKind.None,
        string commitSource = "user",
        string commitReason = "")
    {
        if (actionKind is MatchActionKind.StandardPass or MatchActionKind.FirstTimePass
            or MatchActionKind.HighPass or MatchActionKind.LongBall or MatchActionKind.Shot)
            BeginGoalkeeperBallDelivery(GoalkeeperDeliveryKind.Kick, LastTokenToTouchTheBallOnPurpose);
        if (actionKind != MatchActionKind.None)
        {
            SetSubstitutionsAvailable(false, $"Committed to {actionKind}");
        }

        movementPhaseManager.isAvailable = false;
        groundBallManager.isAvailable = false;
        firstTimePassManager.isAvailable = false;
        highPassManager.isAvailable = false;
        longBallManager.isAvailable = false;
        shotManager.isAvailable = false;
        isFTPAvailable = false;
        if (currentState == GameState.StandardPass || currentState == GameState.HighPass)
        {
            pendingGoalKickRestartTaker = null;
        }
        // A ground-pass offer already carries the range earned by the preceding
        // outcome. AnyOtherScenario recoveries (interception, steal, or loose-ball
        // collection) offer the short 6-hex pass, while a completed movement phase
        // or successful tackle offers 11. Preserve that range through commitment;
        // resetting here used to silently turn every committed short pass into 11.
        if (actionKind != MatchActionKind.StandardPass)
        {
            ResetPendingGroundBallOffer();
            ApplyPendingGroundBallDistance();
        }
        RefreshAerialTargetPrecomputations();
        RegisterCommittedAction(actionKind);
        RecordActionCommitted(actionKind, commitSource, commitReason);
        // Online proof managers intentionally suppress Update; retire the restart
        // when its live child commits rather than waiting for a disabled callback.
        if(IsOnlineAuthorityControlled)freeKickManager?.CompleteOnlineSetPieceExecutionIfCommitted();
        if (!isHalfExpired && !isMatchComplete)
        {
            isClockRunning = true;
        }
    }

    private void RegisterCommittedAction(MatchActionKind actionKind)
    {
        if (actionKind == MatchActionKind.None)
        {
            return;
        }

        currentCommittedActionKind = actionKind;
        possessionActionTeam = teamInAttack;
        hasUnresolvedCommittedExtraAction = false;
        committedExtraActionNumber = 0;
        pendingShotGoalTimeLabel = string.Empty;

        if (isHalfExpired && extraActionsDetermined && extraActionsRemaining > 0)
        {
            hasUnresolvedCommittedExtraAction = true;
            committedExtraActionNumber = Mathf.Clamp(extraActionsTotal - extraActionsRemaining + 1, 1, Mathf.Max(1, extraActionsTotal));
        }
    }

    public void BroadcastSafeEndofMovementPhase(bool countMovementAction = true, bool triggerFinalThird = true)
    {
        if (countMovementAction && movementPhaseManager?.TryConsumeNormalMovementCompletion() != true) return;
        ResolveActionBeforeFinalThird(
            MatchActionKind.MovementPhase,
            () =>
            {
                currentState = GameState.EndOfMovementPhase;
                if (countMovementAction && triggerFinalThird
                    && movementPhaseManager?.goalKeeperManager?.TryOfferDeferredPickup(
                        () => CompleteMovementAtFeet(triggerFinalThird)) == true) return;
                CompleteMovementAtFeet(triggerFinalThird);
            },
            countMovementAction);
    }

    private void CompleteMovementAtFeet(bool triggerFinalThird)
    {
        if (triggerFinalThird) finalThirdManager?.TriggerFinalThirdPhase();
        currentState = GameState.EndOfMovementPhase;
        UpdatePossessionAfterPass(ball.GetCurrentHex());
        OfferStandardGroundBallPass();
        AssessOffsideBeforeOptions("end_movement_phase");
        RefreshAvailableActions();
        RecordGameplayOutcome("action.phase", "movement", "ended", sourceHex: ball?.GetCurrentHex());
    }
    public void BroadcastSuccessfulTackle()
    {
        ResolveActionBeforeFinalThird(
            MatchActionKind.MovementPhase,
            () =>
            {
                if (finalThirdManager != null)
                {
                    finalThirdManager.TriggerFinalThirdPhase();
                }

                currentState = GameState.SuccessfulTackle;
                OfferStandardGroundBallPass();
                AssessOffsideBeforeOptions("successful_tackle");
                RefreshAvailableActions();
                RecordGameplayOutcome(
                    "action.phase",
                    "movement",
                    "successful_tackle",
                    sourceHex: ball?.GetCurrentHex());
            },
            movementPhaseManager == null || movementPhaseManager.committedMovementConsumesExtraAction);
    }
    
    public void BroadcastEndofGroundBallPass()
    {
        currentState = GameState.EndOfStandardPass;
        OfferStandardGroundBallPass();
        if (attackHasPossession)
        {
            AssessOffsideBeforeOptions("end_standard_pass");
        }
        RefreshAvailableActions();
        RecordGameplayOutcome(
            "action.phase",
            "standard_pass",
            "ended",
            sourceHex: ball?.GetCurrentHex());
    }

    public void BroadcastEndofFirstTimePass()
    {
        currentState = GameState.EndOfFirstTimePass;
        OfferStandardGroundBallPass();
        if (attackHasPossession)
        {
            AssessOffsideBeforeOptions("end_first_time_pass");
        }
        RefreshAvailableActions();
        RecordGameplayOutcome(
            "action.phase",
            "first_time_pass",
            "ended",
            sourceHex: ball?.GetCurrentHex());
    }
    
    public void BroadcastEndOfLongBall()
    {
        currentState = GameState.EndOfLongBall;
        OfferStandardGroundBallPass();
        if (attackHasPossession)
        {
            AssessOffsideBeforeOptions("end_long_ball");
        }
        RefreshAvailableActions();
        RecordGameplayOutcome(
            "action.phase",
            "long_ball",
            "ended",
            sourceHex: ball?.GetCurrentHex());
    }
    
    public void BroadcastAnyOtherScenario(bool offerShortGroundBall = true)
    {
        currentState = GameState.AnyOtherScenario;
        if (offerShortGroundBall) OfferShortGroundBallPass();
        else OfferStandardGroundBallPass();
        AssessOffsideBeforeOptions("any_other_scenario");
        RefreshAvailableActions();
        RecordGameplayOutcome(
            "action.phase",
            "any_other_scenario",
            "entered",
            sourceHex: ball?.GetCurrentHex(),
            details: CreateDetails(("offerShortGroundBall", offerShortGroundBall)));
    }

    public bool BroadcastDefensiveRecoveryOutcome(PlayerToken recoveringToken, HexCell recoveryHex, bool triggerFinalThirdsForAnyOther = true)
    {
        if (IsGoalkeeperHoldingInOwnPenaltyBox(recoveringToken, recoveryHex)
            && CanGoalkeeperHandle(recoveringToken))
        {
            MarkGoalkeeperHolding(recoveringToken);
            if (movementPhaseManager != null && movementPhaseManager.isActivated)
            {
                movementPhaseManager.EndMovementPhase(false);
            }

            currentState = GameState.ActivateFinalThirdsAfterSave;
            movementPhaseManager.isAvailable = false;
            groundBallManager.isAvailable = false;
            firstTimePassManager.isAvailable = false;
            highPassManager.isAvailable = false;
            longBallManager.isAvailable = false;
            shotManager.EnterSaveAndHoldDecision();
            RecordGameplayOutcome(
                "action.phase",
                "goalkeeper_save_hold",
                "entered",
                actor: recoveringToken,
                targetHex: recoveryHex);
            Debug.Log($"{recoveringToken.name} recovered the ball in their own penalty box. Save and hold scenario.");
            return true;
        }

        // Establish the continuation state, but let F3 reserve input before
        // exposing the new attack's choices or recording their availability.
        currentState = GameState.AnyOtherScenario;
        FinalThirdManager resolvedFinalThirdManager = finalThirdManager != null
            ? finalThirdManager : FindAnyObjectByType<FinalThirdManager>();
        if (triggerFinalThirdsForAnyOther && resolvedFinalThirdManager != null)
        {
            resolvedFinalThirdManager.TriggerFinalThirdPhase();
        }
        BroadcastAnyOtherScenario();

        return false;
    }

    private bool IsGoalkeeperHoldingInOwnPenaltyBox(PlayerToken token, HexCell recoveryHex)
    {
        if (token == null || recoveryHex == null || !token.IsGoalKeeper || recoveryHex.isInPenaltyBox == 0)
        {
            return false;
        }

        TeamAttackingDirection direction = token.isHomeTeam ? homeTeamDirection : awayTeamDirection;
        int ownPenaltyBox = direction == TeamAttackingDirection.LeftToRight ? -1 : 1;
        return recoveryHex.isInPenaltyBox == ownPenaltyBox;
    }

    public void BroadcastBallControl()
    {
        currentState = GameState.BallControl;
        OfferStandardGroundBallPass();
        AssessOffsideBeforeOptions("ball_control");
        RefreshAvailableActions();
        RecordGameplayOutcome(
            "action.phase",
            "ball_control",
            "entered",
            sourceHex: ball?.GetCurrentHex());
    }


    public void BroadcastQuickThrow()
    {
        currentState = GameState.QuickThrow;
        OfferStandardGroundBallPass();
        RefreshAvailableActions();
        RecordGameplayOutcome(
            "action.phase",
            "throw_in",
            "quick_throw",
            sourceHex: ball?.GetCurrentHex());
    }
    public void BroadcastActivateFinalThirdsAfterSave()
    {
        currentState = GameState.ActivateFinalThirdsAfterSave;
        OfferStandardGroundBallPass();
        RefreshAvailableActions();
        RecordGameplayOutcome(
            "action.phase",
            "goalkeeper_save_hold",
            "activate_final_thirds",
            sourceHex: ball?.GetCurrentHex());
    }

    public void BroadcastGoalKickRestartOptions(PlayerToken goalkeeper)
    {
        pendingGoalKickRestartTaker = goalkeeper;
        currentState = GameState.GoalKick;
        OfferStandardGroundBallPass();
        if (goalkeeper != null)
        {
            ClearLastTokenChain();
            ForceGoalKickRestartTakerAsLastToken(goalkeeper);
            if (goalkeeper.GetCurrentHex() != null)
            {
                ball.PlaceAtCell(goalkeeper.GetCurrentHex());
            }
        }
        RefreshAvailableActions();
        RecordGameplayOutcome(
            "action.phase",
            "goalkeeper_kick",
            "options_available",
            actor: goalkeeper,
            sourceHex: goalkeeper != null ? goalkeeper.GetCurrentHex() : ball?.GetCurrentHex());
    }

    private void ForceGoalKickRestartTakerAsLastToken(PlayerToken goalkeeper)
    {
        if (goalkeeper == null)
        {
            return;
        }

        PreviousTokenToTouchTheBallOnPurpose = null;
        LastTokenToTouchTheBallOnPurpose = goalkeeper;
    }

    public void BroadcastHeaderCompleted()
    {
        currentState = GameState.HeaderCompleted;
        OfferStandardGroundBallPass();
        RefreshAvailableActions();
        RecordGameplayOutcome(
            "action.phase",
            "header",
            "completed",
            sourceHex: ball?.GetCurrentHex());
    }

    public void SuspendOrdinaryActionsForFinalThird()
    {
        // Preserve the pending offer and action state; F3 completion recomputes
        // the continuation. Do not clear the shared F3 movement highlights.
        if (movementPhaseManager != null) movementPhaseManager.isAvailable = false;
        if (groundBallManager != null) groundBallManager.isAvailable = false;
        if (firstTimePassManager != null) firstTimePassManager.isAvailable = false;
        if (highPassManager != null) highPassManager.isAvailable = false;
        if (longBallManager != null) longBallManager.isAvailable = false;
        if (shotManager != null) shotManager.isAvailable = false;
        isFTPAvailable = false;
    }

    private void RefreshAvailableActions()
    {
        if (finalThirdManager != null && finalThirdManager.isActivated)
        {
            SuspendOrdinaryActionsForFinalThird();
            return;
        }
        bool autoCommittedAction = false;
        void AutoCommitMovement(string reason)
        {
            autoCommittedAction = true;
            movementPhaseManager.ActivateMovementPhase();
            movementPhaseManager.CommitToAction(
                commitSource: "auto",
                commitReason: reason);
        }

        if (currentState == GameState.KickoffBlown)
        {
            movementPhaseManager.isAvailable = false;
            groundBallManager.isAvailable = true;
            firstTimePassManager.isAvailable = false;
            highPassManager.isAvailable = !kickoffGroundPassOnly;
            longBallManager.isAvailable = !kickoffGroundPassOnly;
            shotManager.isAvailable = false;
        }
        else if (currentState == GameState.EndOfStandardPass)
        {
            movementPhaseManager.isAvailable = true;
            groundBallManager.isAvailable = false;
            highPassManager.isAvailable = false;
            longBallManager.isAvailable = false;
            if (attackHasPossession)
            {
                firstTimePassManager.isAvailable = true;
                isFTPAvailable = true;
                if (ShouldShotBeAvailable()) shotManager.isAvailable = true;
                else shotManager.isAvailable = false;
            }
            else
            {
                AutoCommitMovement("end_standard_pass_attack_without_possession");
            }
        }
        else if (currentState == GameState.EndOfMovementPhase)
        {
            if (attackHasPossession)
            {
                movementPhaseManager.isAvailable = true;
                groundBallManager.isAvailable = true;
                firstTimePassManager.isAvailable = false;
                highPassManager.isAvailable = true;
                longBallManager.isAvailable = true;
                if (ShouldShotBeAvailable()) shotManager.isAvailable = true;
                else shotManager.isAvailable = false;
            }
            else 
            {
                AutoCommitMovement("end_movement_phase_attack_without_possession");
            }
        }
        else if (currentState == GameState.EndOfLongBall)
        {
            if (attackHasPossession && ball.GetCurrentHex() != null && ball.GetCurrentHex().isAttackOccupied && ShouldShotBeAvailable())
            {
                movementPhaseManager.isAvailable = true;
                shotManager.isAvailable = true;
            }
            else
            {
                AutoCommitMovement("end_long_ball_no_available_continuation");
            }
        }
        else if (currentState == GameState.EndOfFirstTimePass)
        {
            if (!attackHasPossession)
            {
                AutoCommitMovement("end_first_time_pass_attack_without_possession");
            }
            else
            {
                // A completed FTP with possession starts a genuine continuation
                // choice. The receiver may move before shooting; previously this
                // branch exposed only Snapshot and silently auto-committed an MP
                // when Snapshot was unavailable.
                movementPhaseManager.isAvailable = true;
                shotManager.isAvailable = ShouldShotBeAvailable();
                if (!shotManager.isAvailable)
                    AutoCommitMovement("end_first_time_pass_only_movement_available");
            }
        }
        else if (currentState == GameState.AnyOtherScenario)
        {
            if (attackHasPossession)
            {
                movementPhaseManager.isAvailable = true;
                groundBallManager.isAvailable = true;
                firstTimePassManager.isAvailable = false;
                highPassManager.isAvailable = false;
                longBallManager.isAvailable = true;
                if (ShouldShotBeAvailable()) shotManager.isAvailable = true;
                else shotManager.isAvailable = false;
            }
            else 
            {
                AutoCommitMovement("any_other_scenario_attack_without_possession");
            }
        }
        else if (currentState == GameState.HeaderCompleted)
        {
            if (attackHasPossession)
            {
                movementPhaseManager.isAvailable = true;
                groundBallManager.isAvailable = false;
                firstTimePassManager.isAvailable = true;
                highPassManager.isAvailable = false;
                longBallManager.isAvailable = true;
                if (ShouldShotBeAvailable()) shotManager.isAvailable = true;
                else shotManager.isAvailable = false;
            }
            else 
            {
                AutoCommitMovement("header_completed_attack_without_possession");
            }
        }
        else if (currentState == GameState.SuccessfulTackle || currentState == GameState.BallControl)
        {
            movementPhaseManager.isAvailable = true;
            groundBallManager.isAvailable = true;
            firstTimePassManager.isAvailable = false;
            highPassManager.isAvailable = true;
            longBallManager.isAvailable = true;
            if (ShouldShotBeAvailable()) shotManager.isAvailable = true;
            else shotManager.isAvailable = false;
        }
        else if (currentState == GameState.QuickThrow)
        {
            autoCommittedAction = true;
            groundBallManager.ActivateGroundBall(true);
            groundBallManager.CommitToThisAction();
        }
        else if (currentState == GameState.ActivateFinalThirdsAfterSave)
        {
            // Drop Ball and GK
            // movementPhaseManager.isAvailable = false;
            // groundBallManager.isAvailable = true;
            // firstTimePassManager.isAvailable = false;
            // highPassManager.isAvailable = false;
            // longBallManager.isAvailable = false;
            // shotManager.isAvailable = false;
        }
        else if (currentState == GameState.GoalKick)
        {
            movementPhaseManager.isAvailable = false;
            groundBallManager.isAvailable = true;
            firstTimePassManager.isAvailable = false;
            highPassManager.isAvailable = true;
            longBallManager.isAvailable = false;
            shotManager.isAvailable = false;
        }

        ApplyPendingGroundBallDistance();
        RefreshAerialTargetPrecomputations();
        if (!autoCommittedAction && (finalThirdManager == null || !finalThirdManager.isActivated))
        {
            RecordAvailableActions("refresh_available_actions");
        }
    }

    public void RefreshAvailableActionsForCurrentState()
    {
        RefreshAvailableActions();
    }

    public bool CanCreateRuntimeSnapshot(out string reason)
    {
        reason = string.Empty;
        if (EndHalfPending)
        {
            reason = "Wait for the answer to the end-half offer before saving.";
            return false;
        }
        if (gameData == null || gameData.gameSettings == null)
        {
            reason = "Cannot save before match settings are loaded.";
            return false;
        }

        if (gameData.rosters == null || gameData.rosters.home.Count <= 10 || gameData.rosters.away.Count <= 10)
        {
            reason = "Cannot save before both rosters are loaded.";
            return false;
        }

        if (hexGrid == null || !hexGrid.IsGridInitialized())
        {
            reason = "Cannot save before the pitch grid is ready.";
            return false;
        }

        if (playerTokenManager == null || playerTokenManager.allTokens.Count == 0)
        {
            reason = "Cannot save before player tokens are ready.";
            return false;
        }

        if (ball == null || ball.GetCurrentHex() == null)
        {
            reason = "Cannot save before the ball has a valid hex.";
            return false;
        }

        if (ball.isMoving)
        {
            reason = "Cannot save while the ball is moving.";
            return false;
        }

        if (movementPhaseManager != null && (movementPhaseManager.isPlayerMoving || movementPhaseManager.isDribblerRunning))
        {
            reason = "Cannot save while a token movement is in progress.";
            return false;
        }

        if (isHalfTimeFlowRunning || isHalfEndPendingAfterGoalFlow || isTieBreakerTossRunning || CoinTossPanelController.IsRoomVisible)
        {
            reason = "Cannot save while half-time or full-time reset flow is running.";
            return false;
        }

        if (isWaitingForExtraActionsRoll || StoppageActionsPanelController.IsHoldingContinuation
            || isHalfExpired && (!extraActionsDetermined || extraActionsRemaining <= 0)
                && currentState is not (GameState.HalfTime or GameState.MatchEnded))
        {
            reason = "Cannot save while the half is ending or stoppage actions are being determined.";
            return false;
        }

        bool savingMovementOpening = CanSaveMovementOpening;
        if (HasActiveRuntimeAction(savingMovementOpening))
        {
            reason = "Cannot save while an action or set-piece flow is active. Wait for the next stable choice point.";
            return false;
        }

        if (!savingMovementOpening && !IsStableSaveState(currentState))
        {
            reason = $"Cannot save from {currentState}. Wait for a stable action-choice point.";
            return false;
        }

        return true;
    }

    public RoomRuntimeSnapshot CreateRuntimeSnapshot()
    {
        List<PlayerToken> tokens = PlayerToken.InLoadedScenes()
            .Where(token => token != null)
            .OrderBy(token => token.isHomeTeam ? 0 : 1)
            .ThenBy(token => token.jerseyNumber)
            .ToList();

        List<string> logEntries = gameData?.gameLog != null
            ? gameData.gameLog.GetGameLog()
            : new List<string>();

        return new RoomRuntimeSnapshot
        {
            decisionTiming = DecisionTiming.Capture(),
            timingRollSequence = TimingRollSequence,
            version = RoomSaveService.SaveSchemaVersion,
            kickoffGroundPassOnly = kickoffGroundPassOnly,
            currentState = currentState.ToString(),
            teamInAttack = teamInAttack.ToString(),
            attackHasPossession = attackHasPossession,
            homeTeamDirection = homeTeamDirection.ToString(),
            awayTeamDirection = awayTeamDirection.ToString(),
            movementOpening = CanSaveMovementOpening ? CaptureMovementOpening() : null,
            clock = new RoomClockSnapshot
            {
                currentHalf = currentHalf,
                currentHalfRegulationSeconds = currentHalfRegulationSeconds,
                completedActionsThisHalf = completedActionsThisHalf,
                totalCompletedActions = totalCompletedActions,
                isClockRunning = isClockRunning,
                isHalfExpired = isHalfExpired,
                extraActionsDetermined = extraActionsDetermined,
                extraActionsTotal = extraActionsTotal,
                offeredThisAction = offeredThisAction,
                extraActionsRemaining = extraActionsRemaining,
                isWaitingForExtraActionsRoll = isWaitingForExtraActionsRoll,
                isMatchComplete = isMatchComplete,
                currentCommittedActionKind = currentCommittedActionKind.ToString(),
                possessionActionTeam = possessionActionTeam?.ToString(),
                hasUnresolvedCommittedExtraAction = hasUnresolvedCommittedExtraAction,
                committedExtraActionNumber = committedExtraActionNumber,
                pendingShotGoalTimeLabel = pendingShotGoalTimeLabel,
                pendingShotGoalExtraActionNumber = pendingShotGoalExtraActionNumber,
                pendingGroundBallDistance = pendingGroundBallDistance
            },
            ball = RoomHexCoordinates.FromHex(ball.GetCurrentHex()),
            tokens = tokens.Select(CreateTokenSnapshot).ToList(),
            touchReferences = new RoomTouchReferences
            {
                lastTokenToTouchTheBallOnPurpose = CreateTokenReference(LastTokenToTouchTheBallOnPurpose),
                previousTokenToTouchTheBallOnPurpose = CreateTokenReference(PreviousTokenToTouchTheBallOnPurpose),
                pendingGoalKickRestartTaker = CreateTokenReference(pendingGoalKickRestartTaker),
                setPieceTakerExcludedFromNextTouch = CreateTokenReference(setPieceTakerExcludedFromNextTouch),
                hangingPassType = hangingPassType,
                hangingPassExcludedCollector = CreateTokenReference(hangingPassExcludedCollector),
                goalkeeperHandling = CreateGoalkeeperHandlingSnapshot(),
                clearPreviousOnNextBallCollection = clearPreviousOnNextBallCollection
            },
            offside = offsideManager != null ? offsideManager.CreateSnapshot() : new RoomOffsideSnapshot(),
            substitutions = new RoomSubstitutionSnapshot
            {
                homeSubstitutionsUsed = homeSubstitutionsUsed,
                awaySubstitutionsUsed = awaySubstitutionsUsed,
                extraTimeSubstitutionCreditGranted = extraTimeSubstitutionCreditGranted,
                areSubstitutionsAvailable = areSubstitutionsAvailable,
                substitutionsAvailabilityReason = substitutionsAvailabilityReason,
                goalkeeperReplacementRequired = goalkeeperReplacementRequired,
                goalkeeperReplacementTeamIsHome = goalkeeperReplacementTeamIsHome,
                emergencyGoalkeeperNominationRequired = emergencyGoalkeeperNominationRequired,
                emergencyGoalkeeperNominationTeamIsHome = emergencyGoalkeeperNominationTeamIsHome,
                emergencyGoalkeeperNominationReason = emergencyGoalkeeperNominationReason,
                forcedGoalkeeperToLeave = CreateTokenReference(forcedGoalkeeperToLeaveToken),
                forcedGoalkeeperToLeaveName = forcedGoalkeeperToLeaveName,
                forcedGoalkeeperReplacementHex = RoomHexCoordinates.FromHex(forcedGoalkeeperReplacementHex)
            },
            stats = gameData?.stats,
            homeScorers = homeScorers != null ? new List<GoalEvent>(homeScorers) : new List<GoalEvent>(),
            awayScorers = awayScorers != null ? new List<GoalEvent>(awayScorers) : new List<GoalEvent>(),
            gameLog = logEntries
        };
    }

    private bool IsStableSaveState(GameState state)
    {
        return state == GameState.KickOffSetup
            || state == GameState.KickoffBlown
            || state == GameState.EndOfMovementPhase
            || state == GameState.EndOfStandardPass
            || state == GameState.EndOfFirstTimePass
            || state == GameState.AnyOtherScenario
            || state == GameState.EndOfLongBall
            || state == GameState.SuccessfulTackle
            || state == GameState.BallControl
            || state == GameState.HeaderCompleted
            || state == GameState.GoalKick
            || state == GameState.HalfTime
            || state == GameState.MatchEnded;
    }

    private bool CanSaveMovementOpening => currentState == GameState.MovementPhase
        && currentCommittedActionKind == MatchActionKind.MovementPhase
        && movementPhaseManager?.CanSaveAutomaticOpening == true;

    private RoomMovementOpeningSnapshot CaptureMovementOpening()
    {
        var header = movementPhaseManager.headerManager;
        return new RoomMovementOpeningSnapshot
        {
            previewToken = CreateTokenReference(movementPhaseManager.selectedToken),
            stunnedTokens = movementPhaseManager.stunnedTokens.Select(CreateTokenReference).ToList(),
            stunnedForNext = movementPhaseManager.stunnedforNext.Select(CreateTokenReference).ToList(),
            attackingJumpers = header?.attackerWillJump.Select(CreateTokenReference).ToList(),
            defendingJumpers = header?.defenderWillJump.Select(CreateTokenReference).ToList()
        };
    }

    private bool HasActiveRuntimeAction(bool savingMovementOpening)
    {
        return movementPhaseManager?.goalKeeperManager?.IsWaitingForPickupChoice == true
            || (!savingMovementOpening && movementPhaseManager?.isActivated == true)
            || looseBallManager?.isActivated == true
            || movementPhaseManager?.headerManager?.isActivated == true
            || IsStopPlayRestartPending
            || (groundBallManager != null && groundBallManager.isActivated)
            || (firstTimePassManager != null && firstTimePassManager.isActivated)
            || (highPassManager != null && highPassManager.isActivated)
            || (longBallManager != null && longBallManager.isActivated)
            || (shotManager != null && shotManager.isActivated)
            || (freeKickManager != null && freeKickManager.isActivated)
            || (penaltyKickManager != null && penaltyKickManager.isActivated)
            || (finalThirdManager != null && finalThirdManager.isActivated)
            || (goalFlowManager != null && goalFlowManager.isActivated)
            || (FindAnyObjectByType<ThrowInManager>()?.isActivated ?? false)
            || (FindAnyObjectByType<GoalKeeperManager>()?.isActivated ?? false);
    }

    private RoomTokenSnapshot CreateTokenSnapshot(PlayerToken token)
    {
        return new RoomTokenSnapshot
        {
            tokenKey = BuildTokenKey(token.isHomeTeam, token.jerseyNumber),
            teamSide = token.isHomeTeam ? "Home" : "Away",
            jerseyNumber = token.jerseyNumber,
            playerName = token.playerName,
            campaignSlot = token.CampaignSlot,
            currentHex = RoomHexCoordinates.FromHex(token.GetCurrentHex()),
            isPlaying = token.isPlaying,
            wasSubbedOn = token.wasSubbedOn,
            wasSubbedOff = token.wasSubbedOff,
            isSentOff = token.isSentOff,
            isBooked = token.isBooked,
            isInjured = token.isInjured,
            requiresSubstitution = token.requiresSubstitution,
            isGoalKeeper = token.IsGoalKeeper,
            isAttacker = token.isAttacker,
            pace = token.pace,
            dribbling = token.dribbling,
            highPass = token.highPass,
            resilience = token.resilience,
            heading = token.heading,
            shooting = token.shooting,
            tackling = token.tackling,
            aerial = token.aerial,
            saving = token.saving,
            handling = token.handling
        };
    }

    private RoomTokenReference CreateTokenReference(PlayerToken token)
    {
        if (token == null)
        {
            return null;
        }

        return new RoomTokenReference
        {
            tokenKey = BuildTokenKey(token.isHomeTeam, token.jerseyNumber),
            teamSide = token.isHomeTeam ? "Home" : "Away",
            jerseyNumber = token.jerseyNumber,
            playerName = token.playerName
        };
    }

    private static string BuildTokenKey(bool isHomeTeam, int jerseyNumber)
    {
        return $"{(isHomeTeam ? "Home" : "Away")}:{jerseyNumber}";
    }

    internal bool RuntimeSnapshotRestored { get; private set; }
    internal string RuntimeSnapshotRestoreError { get; private set; }

    private IEnumerator RestoreRuntimeSnapshotWhenReady(RoomRuntimeSnapshot snapshot)
    {
        if (snapshot == null)
        {
            yield break;
        }

        yield return new WaitUntil(() => hexGrid != null && hexGrid.IsGridInitialized());
        yield return new WaitUntil(() => playerTokenManager != null
            && (CounterAttack.Online.OnlineRoomSession.Current?.IsResuming == true
                ? playerTokenManager.allTokens.Count == 22
                : FindObjectsByType<PlayerToken>(FindObjectsInactive.Include).Length > 0));
        yield return new WaitUntil(() => ball != null && ball.GetCurrentHex() != null);
        yield return null;

        if (CounterAttack.Online.OnlineRoomSession.Current?.IsResuming != true)
        {
            ApplyRuntimeSnapshot(snapshot);
            RoomInitializationFinished = true;
            yield break;
        }
        try
        {
            if (ResolveHex(snapshot.ball) == null || snapshot.tokens.Any(token =>
                    token.currentHex != null && ResolveHex(token.currentHex) == null))
                throw new InvalidDataException("The saved board contains invalid ball or player positions.");
            var expected = playerTokenManager.CaptureOnlineRoomRoster()
                .Select(token => BuildTokenKey(token.isHomeTeam, token.jerseyNumber)).ToHashSet();
            if (!expected.SetEquals(snapshot.tokens.Select(token => token.tokenKey)))
                throw new InvalidDataException("The saved player roster could not be restored.");
            ApplyRuntimeSnapshot(snapshot);
            RuntimeSnapshotRestored = true;
            RoomInitializationFinished = true;
        }
        catch (Exception error)
        {
            RuntimeSnapshotRestoreError = "The saved board could not be restored.";
            Debug.LogWarning($"Online checkpoint restore failed: {error.GetType().Name}");
        }
    }

    private void ApplyRuntimeSnapshot(RoomRuntimeSnapshot snapshot)
    {
        if (snapshot == null)
        {
            return;
        }

        ResolveClockDependencies();
        BeginGameplayEventLoggingSuppression();
        try
        {
            RestoreSnapshotStateFields(snapshot);
            RestoreTokenSnapshots(snapshot.tokens);
            RestoreBallSnapshot(snapshot.ball);
            RestoreTouchReferences(snapshot.touchReferences);
            RestoreOffsideSnapshot(snapshot.offside);
            RestoreSubstitutionSnapshot(snapshot.substitutions);
            RebuildManagersAfterRuntimeRestore(snapshot.movementOpening);
            TimingRollSequence = snapshot.timingRollSequence;
            ClearOnlineRollHistory();
            timingCompletedActions = totalCompletedActions;
            DecisionTiming.Restore(snapshot.decisionTiming);
        }
        finally
        {
            EndGameplayEventLoggingSuppression();
        }

        EnsureGameplayEventLogInitialized();
        gameData.runtimeSnapshot = snapshot;
        Debug.Log($"Restored runtime save snapshot from {snapshot.savedAtUtc ?? "unknown time"}.");
    }

    private void RestoreSnapshotStateFields(RoomRuntimeSnapshot snapshot)
    {
        kickoffGroundPassOnly = snapshot.kickoffGroundPassOnly;
        if (Enum.TryParse(snapshot.currentState, out GameState restoredState))
        {
            currentState = restoredState;
        }

        if (Enum.TryParse(snapshot.teamInAttack, out TeamInAttack restoredTeamInAttack))
        {
            teamInAttack = restoredTeamInAttack;
        }

        if (Enum.TryParse(snapshot.homeTeamDirection, out TeamAttackingDirection restoredHomeDirection))
        {
            homeTeamDirection = restoredHomeDirection;
        }

        if (Enum.TryParse(snapshot.awayTeamDirection, out TeamAttackingDirection restoredAwayDirection))
        {
            awayTeamDirection = restoredAwayDirection;
        }

        attackHasPossession = snapshot.attackHasPossession;

        if (snapshot.clock != null)
        {
            stoppagePresentationVersion++;
            stoppageActionsPanel?.Cancel(this);
            currentHalf = Mathf.Max(1, snapshot.clock.currentHalf);
            currentHalfRegulationSeconds = Mathf.Max(0f, snapshot.clock.currentHalfRegulationSeconds);
            completedActionsThisHalf = Mathf.Max(0, snapshot.clock.completedActionsThisHalf);
            totalCompletedActions = Mathf.Max(0, snapshot.clock.totalCompletedActions);
            isClockRunning = snapshot.clock.isClockRunning;
            possessionActionTeam = Enum.TryParse(snapshot.clock.possessionActionTeam, out TeamInAttack savedPossessionTeam)
                ? savedPossessionTeam : (TeamInAttack?)null;
            isHalfExpired = snapshot.clock.isHalfExpired;
            extraActionsDetermined = snapshot.clock.extraActionsDetermined;
            extraActionsTotal = Mathf.Max(0, snapshot.clock.extraActionsTotal);
            offeredThisAction = snapshot.clock.offeredThisAction;
            extraActionsRemaining = Mathf.Max(0, snapshot.clock.extraActionsRemaining);
            isWaitingForExtraActionsRoll = snapshot.clock.isWaitingForExtraActionsRoll;
            isMatchComplete = snapshot.clock.isMatchComplete;
            hasUnresolvedCommittedExtraAction = snapshot.clock.hasUnresolvedCommittedExtraAction;
            committedExtraActionNumber = Mathf.Max(0, snapshot.clock.committedExtraActionNumber);
            pendingShotGoalTimeLabel = snapshot.clock.pendingShotGoalTimeLabel ?? string.Empty;
            pendingShotGoalExtraActionNumber = Mathf.Max(0, snapshot.clock.pendingShotGoalExtraActionNumber);
            pendingGroundBallDistance = snapshot.clock.pendingGroundBallDistance > 0
                ? snapshot.clock.pendingGroundBallDistance
                : StandardGroundBallDistance;
            if (Enum.TryParse(snapshot.clock.currentCommittedActionKind, out MatchActionKind restoredActionKind))
            {
                currentCommittedActionKind = restoredActionKind;
            }
        }

        isPauseMenuOpen = false;
        isHalfTimeFlowRunning = false;
        isHalfEndPendingAfterGoalFlow = false;
        pendingHalfGateContinuation = null;

        if (snapshot.stats != null)
        {
            gameData.stats = snapshot.stats;
        }

        gameData.stats ??= new Stats();
        gameData.stats.homeTeamStats ??= new TeamStats();
        gameData.stats.awayTeamStats ??= new TeamStats();
        ShotStatisticsRepair.RepairSavedGoals(gameData);
        gameData.gameLog ??= new GameLog(gameData.stats);
        gameData.gameLog.RebindStats(gameData.stats);
        gameData.gameLog.ReplaceEntries(snapshot.gameLog);
        homeScorers = snapshot.homeScorers != null ? new List<GoalEvent>(snapshot.homeScorers) : new List<GoalEvent>();
        awayScorers = snapshot.awayScorers != null ? new List<GoalEvent>(snapshot.awayScorers) : new List<GoalEvent>();
    }

    private void RestoreTokenSnapshots(List<RoomTokenSnapshot> tokenSnapshots)
    {
        if (tokenSnapshots == null || tokenSnapshots.Count == 0 || playerTokenManager == null)
        {
            return;
        }

        ClearAllHexOccupancy();
        Dictionary<string, PlayerToken> tokensByKey = FindObjectsByType<PlayerToken>(FindObjectsInactive.Include)
            .Where(token => token != null)
            .GroupBy(token => BuildTokenKey(token.isHomeTeam, token.jerseyNumber))
            .ToDictionary(group => group.Key, group => group.First());

        playerTokenManager.allTokens.Clear();
        playerTokenManager.benchTokens.Clear();

        int homeBenchIndex = 0;
        int awayBenchIndex = 0;
        int homeSentOffIndex = 0;
        int awaySentOffIndex = 0;
        foreach (RoomTokenSnapshot tokenSnapshot in tokenSnapshots)
        {
            if (tokenSnapshot == null || !tokensByKey.TryGetValue(tokenSnapshot.tokenKey, out PlayerToken token))
            {
                Debug.LogWarning($"Could not restore token {tokenSnapshot?.tokenKey ?? "<missing key>"} because no matching runtime token exists.");
                continue;
            }

            HexCell restoredHex = ResolveHex(tokenSnapshot.currentHex);
            if (restoredHex != null)
            {
                restoredHex.occupyingToken = null;
                restoredHex.isAttackOccupied = tokenSnapshot.isAttacker;
                restoredHex.isDefenseOccupied = !tokenSnapshot.isAttacker;
            }

            bool assignHomeBench = tokenSnapshot.teamSide == "Home" || token.isHomeTeam;
            int benchIndex = tokenSnapshot.campaignSlot is > 11
                ? tokenSnapshot.campaignSlot.Value - 12
                : assignHomeBench ? homeBenchIndex : awayBenchIndex;
            Vector3 inactivePosition;
            if (tokenSnapshot.isSentOff)
            {
                int sentOffIndex = assignHomeBench ? homeSentOffIndex : awaySentOffIndex;
                inactivePosition = playerTokenManager.GetSentOffTokenPositionForRestore(assignHomeBench, sentOffIndex);
                if (assignHomeBench) homeSentOffIndex++;
                else awaySentOffIndex++;
            }
            else
            {
                inactivePosition = playerTokenManager.GetBenchTokenPositionForRestore(assignHomeBench, benchIndex);
                if (!tokenSnapshot.isPlaying)
                {
                    if (assignHomeBench) homeBenchIndex++;
                    else awayBenchIndex++;
                }
            }

            token.RestoreRuntimeState(tokenSnapshot, restoredHex, inactivePosition);
            if (token.IsGoalKeeper)
            {
                ApplyTeamGoalkeeperKit(token);
            }

            if (token.isPlaying)
            {
                playerTokenManager.allTokens.Add(token);
            }
            else if (!token.isSentOff)
            {
                playerTokenManager.benchTokens.Add(token);
            }
        }

        playerTokenManager.allTokens = playerTokenManager.allTokens
            .OrderBy(token => token.isHomeTeam ? 0 : 1)
            .ThenBy(token => token.FormationSlot)
            .ToList();
        playerTokenManager.benchTokens = playerTokenManager.benchTokens
            .OrderBy(token => token.isHomeTeam ? 0 : 1)
            .ThenBy(token => token.FormationSlot)
            .ToList();
        RefreshHexOccupancyHighlights();
    }

    private void ClearAllHexOccupancy()
    {
        if (hexGrid?.cells == null)
        {
            return;
        }

        foreach (HexCell hex in hexGrid.cells)
        {
            if (hex == null)
            {
                continue;
            }

            hex.occupyingToken = null;
            hex.isAttackOccupied = false;
            hex.isDefenseOccupied = false;
            hex.ResetHighlight();
        }
    }

    private void RefreshHexOccupancyHighlights()
    {
        if (hexGrid?.cells == null)
        {
            return;
        }

        foreach (HexCell hex in hexGrid.cells)
        {
            if (hex == null)
            {
                continue;
            }

            if (hex.isAttackOccupied)
            {
                hex.HighlightHex("isAttackOccupied");
            }
            else if (hex.isDefenseOccupied)
            {
                hex.HighlightHex("isDefenseOccupied");
            }
            else
            {
                hex.ResetHighlight();
            }
        }
    }

    private void RestoreBallSnapshot(RoomHexCoordinates ballHexCoordinates)
    {
        HexCell restoredBallHex = ResolveHex(ballHexCoordinates);
        if (restoredBallHex == null)
        {
            Debug.LogWarning("Runtime snapshot did not contain a valid ball hex. Leaving ball at its current position.");
            return;
        }

        ball.PlaceAtCell(restoredBallHex);
    }

    private void RestoreTouchReferences(RoomTouchReferences references)
    {
        RestoreGoalkeeperHandling(references?.goalkeeperHandling);
        LastTokenToTouchTheBallOnPurpose = ResolveTokenReference(references?.lastTokenToTouchTheBallOnPurpose);
        PreviousTokenToTouchTheBallOnPurpose = ResolveTokenReference(references?.previousTokenToTouchTheBallOnPurpose);
        pendingGoalKickRestartTaker = ResolveTokenReference(references?.pendingGoalKickRestartTaker);
        setPieceTakerExcludedFromNextTouch = ResolveTokenReference(references?.setPieceTakerExcludedFromNextTouch);
        hangingPassType = references?.hangingPassType;
        hangingPassExcludedCollector = ResolveTokenReference(references?.hangingPassExcludedCollector);
        clearPreviousOnNextBallCollection = references != null && references.clearPreviousOnNextBallCollection;
    }

    private void RestoreOffsideSnapshot(RoomOffsideSnapshot snapshot)
    {
        EnsureOffsideManager()?.RestoreSnapshot(snapshot, ResolveTokenReference);
    }

    private void RestoreSubstitutionSnapshot(RoomSubstitutionSnapshot substitutions)
    {
        if (substitutions == null)
        {
            extraTimeSubstitutionCreditGranted = IsExtraTimeHalf(currentHalf);
            InitializeSubstitutionCountsFromStats();
            return;
        }

        extraTimeSubstitutionCreditGranted = substitutions.extraTimeSubstitutionCreditGranted || IsExtraTimeHalf(currentHalf);
        homeSubstitutionsUsed = Mathf.Clamp(substitutions.homeSubstitutionsUsed, 0, GetSubstitutionLimit(true));
        awaySubstitutionsUsed = Mathf.Clamp(substitutions.awaySubstitutionsUsed, 0, GetSubstitutionLimit(false));
        areSubstitutionsAvailable = substitutions.areSubstitutionsAvailable;
        substitutionsAvailabilityReason = substitutions.substitutionsAvailabilityReason ?? string.Empty;
        goalkeeperReplacementRequired = substitutions.goalkeeperReplacementRequired;
        goalkeeperReplacementTeamIsHome = substitutions.goalkeeperReplacementTeamIsHome;
        emergencyGoalkeeperNominationRequired = substitutions.emergencyGoalkeeperNominationRequired;
        emergencyGoalkeeperNominationTeamIsHome = substitutions.emergencyGoalkeeperNominationTeamIsHome;
        emergencyGoalkeeperNominationReason = substitutions.emergencyGoalkeeperNominationReason ?? string.Empty;
        forcedGoalkeeperToLeaveToken = ResolveTokenReference(substitutions.forcedGoalkeeperToLeave);
        forcedGoalkeeperToLeaveName = substitutions.forcedGoalkeeperToLeaveName ?? string.Empty;
        forcedGoalkeeperReplacementHex = ResolveHex(substitutions.forcedGoalkeeperReplacementHex);
        OnSubstitutionStateChanged?.Invoke();
    }

    private HexCell ResolveHex(RoomHexCoordinates coordinates)
    {
        if (coordinates == null || hexGrid == null)
        {
            return null;
        }

        return hexGrid.GetHexCellAt(coordinates.ToVector3Int());
    }

    private PlayerToken ResolveTokenReference(RoomTokenReference reference)
    {
        if (reference == null)
        {
            return null;
        }

        return FindObjectsByType<PlayerToken>(FindObjectsInactive.Include)
            .FirstOrDefault(token => token != null
                && BuildTokenKey(token.isHomeTeam, token.jerseyNumber) == reference.tokenKey);
    }

    private void RebuildManagersAfterRuntimeRestore(RoomMovementOpeningSnapshot movementOpening)
    {
        ClearPendingActionPreviews();
        movementPhaseManager?.ResetMovementPhase();
        groundBallManager?.CleanUpPass();
        firstTimePassManager?.CleanUpFTP();
        highPassManager?.CleanUpHighPass();
        longBallManager?.CleanUpLongBall();
        ApplyPendingGroundBallDistance();

        if (movementOpening != null && currentState == GameState.MovementPhase && movementPhaseManager != null)
        {
            ClearOrdinaryActionAvailability();
            RestoreMovementOpening(movementOpening);
        }
        else if (currentState == GameState.KickOffSetup)
        {
            kickoffManager?.StartPreKickoffPhase();
        }
        else if (currentState == GameState.MatchEnded)
        {
            ClearOrdinaryActionAvailability();
        }
        else if (currentState != GameState.HalfTime)
        {
            RefreshAvailableActionsForCurrentState();
        }
    }

    private void RestoreMovementOpening(RoomMovementOpeningSnapshot opening)
    {
        void RestoreTokens(List<PlayerToken> tokens, List<RoomTokenReference> references)
        {
            tokens.Clear();
            if (references != null)
                tokens.AddRange(references.Select(ResolveTokenReference).Where(token => token != null));
        }

        RestoreTokens(movementPhaseManager.stunnedTokens, opening.stunnedTokens);
        RestoreTokens(movementPhaseManager.stunnedforNext, opening.stunnedForNext);
        if (movementPhaseManager.headerManager is HeaderManager header)
        {
            RestoreTokens(header.attackerWillJump, opening.attackingJumpers);
            RestoreTokens(header.defenderWillJump, opening.defendingJumpers);
        }
        // The clock snapshot already contains the commitment and stoppage counters.
        // Recreate the movement choice without committing the match action again.
        movementPhaseManager.RestoreAutomaticOpening(ResolveTokenReference(opening.previewToken));
    }

    /// <summary>
    /// Lists high-pass targets when the team chooses its action, and long-ball targets when a long ball is chosen,
    /// instead of after every move. For managers who decide without watching the lists.
    /// </summary>
    public bool AerialTargetsOnDemand { get; set; }

    private void RefreshAerialTargetPrecomputations()
    {
        RefreshHighPassTargetPrecomputation();
        RefreshLongBallTargetPrecomputation();
    }

    private void RefreshHighPassTargetPrecomputation()
    {
        if (highPassManager == null)
        {
            return;
        }

        if (highPassManager.isAvailable && difficulty_level == 1)
        {
            PlayerToken highPassKicker = ball?.GetCurrentHex()?.GetOccupyingToken() ?? LastTokenToTouchTheBallOnPurpose;
            highPassManager.SetHighPassKickerForTargetExclusion(highPassKicker);
            if (AerialTargetsOnDemand && !highPassManager.isActivated) highPassManager.ResetAvailableTargetPrecompute();
            else highPassManager.BeginAvailableTargetPrecompute();
        }
        else
        {
            highPassManager.ResetAvailableTargetPrecompute();
        }
    }

    private void RefreshLongBallTargetPrecomputation()
    {
        if (longBallManager == null)
        {
            return;
        }

        if (longBallManager.isAvailable && difficulty_level == 1 && (!AerialTargetsOnDemand || longBallManager.isActivated))
        {
            longBallManager.BeginAvailableTargetPrecompute();
        }
        else
        {
            longBallManager.ResetAvailableTargetPrecompute();
        }
    }

    private bool ShouldShotBeAvailable()
    {
        if (IsFinalExtraMovementPhaseSnapshotSuppressed())
        {
            return false;
        }

        bool shouldShotBeAvailable = false;
        HexCell ballHex = ball.GetCurrentHex();
        PlayerToken tokenOnBallHex = ballHex != null ? ballHex.GetOccupyingToken() : null;
        bool ballIsPossessedByAttacker = ballHex != null
            && ballHex.isAttackOccupied
            && tokenOnBallHex != null
            && tokenOnBallHex.isAttacker
            && attackHasPossession;
        MatchManager.TeamAttackingDirection attackingDirection;
        if (MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home)
        {
            attackingDirection = MatchManager.Instance.homeTeamDirection;
        }
        else
        {
            attackingDirection = MatchManager.Instance.awayTeamDirection;
        }
        if (
            (
                attackingDirection == MatchManager.TeamAttackingDirection.LeftToRight // Attackers shoot to the Right
                && ballHex != null
                && ballHex.CanShootFrom // Is in shooting distance
                && ballHex.coordinates.x > 0 // In Right Side of Pitch
                && ballIsPossessedByAttacker // Ball is on an attacker
            )
            ||
            (
                attackingDirection == MatchManager.TeamAttackingDirection.RightToLeft // Attackers shoot to the Left
                && ballHex != null
                && ballHex.CanShootFrom // Is in shooting distance
                && ballHex.coordinates.x < 0 // In Left Side of Pitch
                && ballIsPossessedByAttacker // Ball is on an attacker
            )
        )
        {
          shouldShotBeAvailable = true;
        }
        return shouldShotBeAvailable;
    }
    
    public void EnableFreeKickOptions()
    {
        AssessOffsideBeforeOptions("free_kick_options");
        OfferStandardGroundBallPass();
        movementPhaseManager.isAvailable = false;
        groundBallManager.isAvailable = true;
        firstTimePassManager.isAvailable = false;
        highPassManager.isAvailable = true;
        longBallManager.isAvailable = true;
        if (freeKickManager != null && freeKickManager.IsIndirectFreeKick) shotManager.isAvailable = false;
        else if (shotManager.IsFreeKickShotAvailableFromBall()) shotManager.isAvailable = true;
        else shotManager.isAvailable = false;
        RefreshAerialTargetPrecomputations();
    }
    
    public void EnableCornerKickOptions()
    {
        OfferShortGroundBallPass();
        movementPhaseManager.isAvailable = false;
        groundBallManager.isAvailable = true;
        firstTimePassManager.isAvailable = false;
        highPassManager.isAvailable = true;
        longBallManager.isAvailable = false;
        shotManager.isAvailable = false;
        RefreshAerialTargetPrecomputations();
    }
    
    public void UpdatePlayerTokensAfterPossessionChange()
    {
        foreach (PlayerToken token in playerTokenManager.allTokens)
        {
            // Determine if the token is now an attacker or a defender
            if ((teamInAttack == TeamInAttack.Home && token.isHomeTeam) ||
                (teamInAttack == TeamInAttack.Away && !token.isHomeTeam))
            {
                token.isAttacker = true;  // Set to attacker if the token's team is now in attack
            }
            else
            {
                token.isAttacker = false;  // Set to defender otherwise
            }
        }

        Debug.Log("Player tokens updated after possession change.");
    }

    public void MakeSureEveryOneIsCorrectlyAssigned()
    {
        foreach (PlayerToken token in playerTokenManager.allTokens)
        {
            // Determine if the token is now an attacker or a defender
            if ((teamInAttack == TeamInAttack.Home && token.isHomeTeam) ||
                (teamInAttack == TeamInAttack.Away && !token.isHomeTeam))
            {
                token.isAttacker = true;  // Set to attacker if the token's team is now in attack
            }
            else
            {
                token.isAttacker = false;  // Set to defender otherwise
            }
        }
        foreach (HexCell hex in hexGrid.cells)
        {
            PlayerToken token = hex.GetOccupyingToken();
            if (token == null)
            {
                hex.isAttackOccupied = false;
                hex.isDefenseOccupied = false;
                hex.ResetHighlight();
            }
            else
            {
                if (token.isAttacker)
                {
                    hex.isAttackOccupied = true;
                    hex.isDefenseOccupied = false;
                    hex.ResetHighlight();
                    hex.HighlightHex("isAttackOccupied");
                }
                else
                {
                    hex.isAttackOccupied = false;
                    hex.isDefenseOccupied = true;
                    hex.ResetHighlight();
                    hex.HighlightHex("isDefenseOccupied");
                }
            }
        }
    }
    
    public void LoadGameSettingsFromJson()
    {
        var online=CounterAttack.Online.OnlineRoomSession.Current;
        if(online?.HasInitialData==true)
        {
            gameData=online.CaptureInitialData();EnsureGameplayEventLogInitialized();OnGameSettingsLoaded?.Invoke();return;
        }
        if (CounterAttack.Online.OnlineRoomSession.IsGuest) return;
        ApplicationManager.EnsureInstanceExists();
        string filePath = string.Empty;
        bool hasExplicitRuntimeSaveContext = ApplicationManager.Instance.HasExplicitSaveContext &&
                                             !string.IsNullOrEmpty(ApplicationManager.Instance.GetLastSavedFilePath());
#if UNITY_EDITOR
        bool shouldForceEditorDirectPlaySave = !hasExplicitRuntimeSaveContext;
#else
        bool shouldForceEditorDirectPlaySave = false;
#endif

        // TODO: Replace the current ApplicationManager + PlayerPrefs + newest-file fallback chain
        // with a single explicit active-save identifier once Load Game is implemented properly.

        // Room direct-play in the editor should ignore stale PlayerPrefs/newest-file discovery and always
        // use the dedicated test save unless an upstream scene explicitly handed us a save path.
        if (hasExplicitRuntimeSaveContext)
        {
            string explicitSavePath = ApplicationManager.Instance.GetLastSavedFilePath();
            if (IsProtectedEditorFixturePath(explicitSavePath))
            {
                Debug.LogWarning($"Room ignored protected direct-play fixture from explicit save context: {explicitSavePath}");
            }
            else
            {
                filePath = explicitSavePath;
                Debug.Log($"Room loading explicit active save context: {filePath}");
            }
        }
        else if (shouldForceEditorDirectPlaySave)
        {
            string editorDirectPlayPath = GetEditorDirectPlaySavePath();
            if (!string.IsNullOrEmpty(editorDirectPlayPath))
            {
                filePath = editorDirectPlayPath;
                Debug.Log($"Room loading direct-play test save: {filePath}");
            }
            else
            {
                Debug.LogError("Room direct-play test save is missing. Aborting load instead of falling back to another save.");
                return;
            }
        }

        if (string.IsNullOrEmpty(filePath) && !shouldForceEditorDirectPlaySave)
        {
            string playerPrefsPath = PlayerPrefs.GetString("currentGameSettings", string.Empty);
            if (!string.IsNullOrEmpty(playerPrefsPath))
            {
                string resolvedPlayerPrefsPath = Path.IsPathRooted(playerPrefsPath)
                    ? playerPrefsPath
                    : Path.Combine(ApplicationManager.Instance.GetSaveFolderPath(), playerPrefsPath);

                if (IsProtectedEditorFixturePath(resolvedPlayerPrefsPath))
                {
                    Debug.LogWarning($"Room ignored protected direct-play fixture from PlayerPrefs: {resolvedPlayerPrefsPath}");
                }
                else
                {
                    filePath = resolvedPlayerPrefsPath;
                    Debug.Log($"Room loading PlayerPrefs save fallback: {filePath}");
                }
            }
        }

        if ((string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) && !shouldForceEditorDirectPlaySave)
        {
            string folderPath = ApplicationManager.Instance.GetSaveFolderPath();
            // Get JSON files in the folder
            string[] files = Directory.GetFiles(folderPath, "*.json");
            if (files.Length == 0)
            {
                Debug.LogWarning("No game settings files found in the persistent data path!");
                return;
            }

            // Get the most recent file
            string newestNonProtectedFile = files
                .Where(path => !IsProtectedEditorFixturePath(path))
                .OrderByDescending(File.GetCreationTime)
                .FirstOrDefault();

            if (string.IsNullOrEmpty(newestNonProtectedFile))
            {
                Debug.LogWarning("No non-protected game settings files found in the persistent data path!");
                return;
            }

            filePath = newestNonProtectedFile;
            Debug.LogWarning($"Room fell back to newest save discovery: {filePath}");
        }

        // Never let Room mutate the canonical direct-play fixture. Always switch to a disposable
        // working copy before storing active save context or allowing any later writes.
        ConfigureLoadedGameSource(filePath);
        filePath = SwapProtectedFixtureForWorkingCopy(filePath);

        if (!string.IsNullOrEmpty(filePath))
        {
            ApplicationManager.Instance.SetActiveSaveFilePath(filePath);
        }

        if (File.Exists(filePath))
        {
            string json = File.ReadAllText(filePath);

            // Deserialize the JSON into the GameData class
            // gameData = JsonConvert.DeserializeObject<GameData>(json);
            gameData = JsonConvert.DeserializeObject<GameData>(json) ?? new GameData();
            if (gameData == null)
            {
                Debug.LogWarning("⚠️ gameData was NULL after loading JSON! Reinitializing...");
                gameData = new GameData();
            }
            // Convert dictionary-based rosters to list-based rosters for JSON compatibility
            if (gameData.rosters == null)
            {
                Debug.LogWarning("⚠️ gameData.rosters is NULL! Creating new rosters...");
                gameData.rosters = new Rosters();
            }
            if (gameData.stats == null)
            {
                gameData.stats = new Stats();
            }
            if (gameData.gameLog == null)
            {
                gameData.gameLog = new GameLog(gameData.stats);
            }
            else
            {
                gameData.gameLog.RebindStats(gameData.stats);
            }
            EnsureGameplayEventLogInitialized();
            // Debugging after loading JSON
            Debug.Log($"🔍 Loaded Home Roster: {JsonConvert.SerializeObject(gameData.rosters.home, Formatting.Indented)}");
            Debug.Log($"🔍 Loaded Away Roster: {JsonConvert.SerializeObject(gameData.rosters.away, Formatting.Indented)}");

            if (gameData != null && gameData.gameSettings != null)
            {
                TeamNameAbbreviator.EnsureAbbreviations(gameData.gameSettings);
                Debug.Log("Game settings loaded successfully! Invoking OnGameSettingsLoaded!");
                // Trigger event or call methods to initialize gameplay settings
                OnGameSettingsLoaded?.Invoke();
                DebugGameSettings();
                // // Debugging loaded data
                // Debug.Log($"Loaded Home Team: {gameData.gameSettings.homeTeamName}");
                // Debug.Log($"Loaded Away Team: {gameData.gameSettings.awayTeamName}");
                // Debug.Log($"Loaded Home Kit: {gameData.gameSettings.homeKit}");
                // Debug.Log($"Loaded Away Kit: {gameData.gameSettings.awayKit}");
            }
            else
            {
                Debug.LogError("Failed to load game settings from the file!");
            }
        }
        else
        {
            Debug.LogWarning("Game settings file not found.");
        }
    }

    private void ConfigureLoadedGameSource(string sourcePath)
    {
        // The protected Room seed contains settings/rosters, not a runtime snapshot.
        // Remember its source before cloning, so StartMatch preserves its P/C/L sandbox.
        isEditorDirectPlayFixture = IsProtectedEditorFixturePath(sourcePath);
    }

    private string GetEditorDirectPlaySavePath()
    {
#if UNITY_EDITOR
        string directPlayPath = Path.Combine(ApplicationManager.Instance.GetSaveFolderPath(), EditorRoomDirectPlayTestSaveFileName);
        if (File.Exists(directPlayPath))
        {
            return directPlayPath;
        }

        Debug.LogWarning($"Room direct-play test save not found: {directPlayPath}");
#endif
        return string.Empty;
    }

    private string SwapProtectedFixtureForWorkingCopy(string filePath)
    {
#if UNITY_EDITOR
        if (string.IsNullOrEmpty(filePath) || !IsProtectedEditorFixturePath(filePath))
        {
            return filePath;
        }

        string sourcePath = GetEditorDirectPlaySourceSavePath();
        if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
        {
            Debug.LogError($"Protected Room fixture is missing and cannot be cloned: {sourcePath}");
            return filePath;
        }

        string workingCopyFolderPath = Path.Combine(ApplicationManager.Instance.GetSaveFolderPath(), EditorRoomDirectPlayWorkingCopyFolderName);
        Directory.CreateDirectory(workingCopyFolderPath);

        string workingCopyPath = Path.Combine(workingCopyFolderPath, EditorRoomDirectPlayWorkingCopyFileName);
        File.Copy(sourcePath, workingCopyPath, true);
        Debug.Log($"Room cloned protected fixture into disposable working copy: {workingCopyPath}");
        return workingCopyPath;
#else
        return filePath;
#endif
    }

    private bool IsProtectedEditorFixturePath(string filePath)
    {
#if UNITY_EDITOR
        if (string.IsNullOrEmpty(filePath))
        {
            return false;
        }

        return string.Equals(
            Path.GetFileName(filePath),
            EditorRoomDirectPlayTestSaveFileName,
            StringComparison.OrdinalIgnoreCase);
#else
        return false;
#endif
    }

    private string GetEditorDirectPlaySourceSavePath()
    {
#if UNITY_EDITOR
        return Path.Combine(ApplicationManager.Instance.GetSaveFolderPath(), EditorRoomDirectPlayTestSaveFileName);
#else
        return string.Empty;
#endif
    }

    public bool IsPlayerInTeam(string playerName, bool isHomeTeam)
    {
        Dictionary<string, RosterPlayer> roster = isHomeTeam
            ? gameData?.rosters?.home
            : gameData?.rosters?.away;
        return roster != null
            && roster.Values.Any(player => string.Equals(player?.name, playerName, StringComparison.OrdinalIgnoreCase));
    }
    
    public void SetLastToken(PlayerToken inputToken)
    {
        if (inputToken == null)
        {
            Debug.LogError("SetLastToken called with null token!");
            return;
        }

        if (setPieceTakerExcludedFromNextTouch == inputToken)
        {
            Debug.LogWarning($"{inputToken.name} cannot be the next player to touch the ball after taking the set piece.");
            return;
        }

        RecordGoalkeeperBallTouch(inputToken);

        // If the input token is already the last token, do nothing
        if (LastTokenToTouchTheBallOnPurpose == inputToken)
        {
            ClearSetPieceTakerNextTouchExclusion(inputToken);
            return;
        }

        // If there's no last token, simply set it
        if (LastTokenToTouchTheBallOnPurpose == null)
        {
            LastTokenToTouchTheBallOnPurpose = inputToken;
            ClearSetPieceTakerNextTouchExclusion(inputToken);
            return;
        }

        // If the new token is a teammate of the last token
        if (
            // TODO: Why are we checking the home team instead of the team in attack?
            LastTokenToTouchTheBallOnPurpose.isHomeTeam == inputToken.isHomeTeam
        )
        {
            PreviousTokenToTouchTheBallOnPurpose = LastTokenToTouchTheBallOnPurpose;
            LastTokenToTouchTheBallOnPurpose = inputToken;
            Debug.Log($"Set LastTokenToTouchTheBallOnPurpose to {LastTokenToTouchTheBallOnPurpose.playerName}");
            ClearSetPieceTakerNextTouchExclusion(inputToken);
        }
        else // New token is from the opposite team
        {
            PreviousTokenToTouchTheBallOnPurpose = null; // Reset previous token
            LastTokenToTouchTheBallOnPurpose = inputToken;
            ClearSetPieceTakerNextTouchExclusion(inputToken);
        }
    }

    public void AddGoal(PlayerToken scorerToken, int minute, bool isPenalty, PlayerToken assistToken = null, string minuteLabel = null)
    {
        if (scorerToken == null)
        {
            return;
        }

        AddGoal(
            scorerToken.playerName,
            scorerToken.isHomeTeam,
            minute,
            isPenalty,
            assistToken?.playerName,
            minuteLabel,
            GetStableTokenKey(scorerToken),
            GetStableTokenKey(assistToken));
    }

    public void AddGoal(string scorer, bool isHomeTeam, int minute, bool isPenalty, string assist = null, string minuteLabel = null, string scorerKey = null, string assistKey = null)
    {
        GoalEvent goal = new GoalEvent
        {
            scorerKey = scorerKey,
            scorer = scorer,
            minute = minute,
            minuteLabel = minuteLabel,
            isPenalty = isPenalty,
            assistKey = assistKey,
            assist = assist
        };
        
        if (isHomeTeam)
            homeScorers.Add(goal);
        else
            awayScorers.Add(goal);

        RecordGameplayOutcome(
            "score.goal",
            "goal",
            "scored",
            details: CreateDetails(
                ("scorer", scorer),
                ("team", isHomeTeam ? "Home" : "Away"),
                ("minute", minute),
                ("minuteLabel", minuteLabel),
                ("isPenalty", isPenalty),
                ("assist", assist),
                ("homeScore", gameData?.stats?.homeTeamStats?.totalGoals ?? 0),
                ("awayScore", gameData?.stats?.awayTeamStats?.totalGoals ?? 0)));
        GameplayAudioEvents.PublishGoalConfirmed(this, isHomeTeam);
        matchStatsUI.UpdateScorersDisplay();
    }
    
    private void DebugGameSettings()
    {
        // Debug Game Settings
        if (gameData.gameSettings != null)
        {
            Debug.Log("Game Settings:");
            // Debug.Log(JsonConvert.SerializeObject(gameData.gameSettings, Formatting.Indented));
        }
        else
        {
            Debug.LogError("Game settings are missing in the JSON file!");
        }

        // Debug Rosters
        if (gameData.rosters != null)
        {
            Debug.Log("Rosters:");
            Debug.Log("Home Team Roster:");
            // foreach (var player in gameData.rosters.home)
            // {
            //     Debug.Log($"Jersey {player.Key}. {player.Value.name}");
            //     Debug.Log($"Attributes: Pace: {player.Value.pace}, Dribbling: {player.Value.dribbling}, HighPass: {player.Value.highPass}, Resilience: {player.Value.resilience}");

            //     if (player.Value.aerial > 0 || player.Value.saving > 0 || player.Value.handling > 0)
            //     {
            //         Debug.Log($"(Goalkeeper) Aerial: {player.Value.aerial}, Saving: {player.Value.saving}, Handling: {player.Value.handling}");
            //     }
            // }

            Debug.Log("Away Team Roster:");
            // foreach (var player in gameData.rosters.away)
            // {
            //     Debug.Log($"Jersey {player.Key}: {player.Value.name}");
            //     Debug.Log($"Attributes: Pace: {player.Value.pace}, Dribbling: {player.Value.dribbling}, HighPass: {player.Value.highPass}, Resilience: {player.Value.resilience}");
            //     if (player.Value.aerial > 0 || player.Value.saving > 0 || player.Value.handling > 0)
            //     {
            //         Debug.Log($"(Goalkeeper) Aerial: {player.Value.aerial}, Saving: {player.Value.saving}, Handling: {player.Value.handling}");
            //     }
            // }
        }
        else
        {
            Debug.LogError("Rosters are missing in the JSON file!");
        }
    }

    public string GetDebugStatus()
    {
        StringBuilder sb = new();
        sb.Append("MM: ");

        sb.Append($"currentState: {currentState}, ");
        sb.Append($"teamInAttack: {teamInAttack}, ");
        sb.Append($"clock: H{currentHalf} {GetClockDisplayText().Replace("\n", " ")}, ");
        sb.Append($"actionsHalf/total: {completedActionsThisHalf}/{totalCompletedActions}, ");
        if (isClockRunning) sb.Append("clockRunning, ");
        if (isPauseMenuOpen) sb.Append("pauseMenuOpen, ");
        if (isHalfExpired) sb.Append("halfExpired, ");
        if (isWaitingForExtraActionsRoll) sb.Append("waitingExtraActionsRoll, ");
        if (extraActionsDetermined) sb.Append($"extras: {extraActionsRemaining}/{extraActionsTotal}, ");
        if (attackHasPossession) sb.Append($"attackHasPossession, ");
        if (LastTokenToTouchTheBallOnPurpose != null) sb.Append($"LastTokenToTouchTheBallOnPurpose: {LastTokenToTouchTheBallOnPurpose.name}, ");
        if (PreviousTokenToTouchTheBallOnPurpose != null) sb.Append($"PreviousTokenToTouchTheBallOnPurpose: {PreviousTokenToTouchTheBallOnPurpose.name}, ");

        if (sb.Length >= 2 && sb[^2] == ',') sb.Length -= 2; // Trim trailing comma
        return sb.ToString();
    }

    public string GetInstructions()
    {
        if (movementPhaseManager?.goalKeeperManager?.IsWaitingForPickupChoice == true) return string.Empty;
        if (IsForcedGoalkeeperSubstitutionRequired(true) || IsForcedGoalkeeperSubstitutionRequired(false))
        {
            bool isHomeTeam = IsForcedGoalkeeperSubstitutionRequired(true);
            string teamName = GetTeamDisplayName(isHomeTeam);
            string goalkeeperName = GetForcedGoalkeeperToLeaveName(isHomeTeam);
            return $"{teamName}: {goalkeeperName} cannot continue. Confirm the preselected bench goalkeeper substitution before play can continue.";
        }

        if (goalkeeperReplacementRequired)
        {
            string teamName = GetTeamDisplayName(goalkeeperReplacementTeamIsHome);
            string goalkeeperName = GetForcedGoalkeeperToLeaveName(goalkeeperReplacementTeamIsHome);
            return $"{teamName}: {goalkeeperName} sent off. Confirm a playing outfielder off and the preselected bench goalkeeper on before play can continue.";
        }

        if (emergencyGoalkeeperNominationRequired)
        {
            string teamName = GetTeamDisplayName(emergencyGoalkeeperNominationTeamIsHome);
            string goalkeeperName = GetForcedGoalkeeperToLeaveName(emergencyGoalkeeperNominationTeamIsHome);
            return $"{teamName}: {goalkeeperName} cannot continue and no bench goalkeeper substitution is available. Click a playing outfielder to dress and act as emergency goalkeeper.";
        }

        if (!isWaitingForExtraActionsRoll)
        {
            return string.Empty;
        }

        string attackingTeamName = teamInAttack == TeamInAttack.Home
            ? gameData?.gameSettings?.homeTeamName
            : gameData?.gameSettings?.awayTeamName;
        if (string.IsNullOrWhiteSpace(attackingTeamName))
        {
            attackingTeamName = "Attacking team";
        }

        return $"Half {currentHalf} regulation time is up. {attackingTeamName}: press [R] to roll a normal D6 for stoppage actions. Referee leniency: {refereeLeniency}.";
    }

    public void PopulateRoomDecisionContext(RoomDecisionContext context)
    {
        if (context == null)
        {
            return;
        }

        if (IsForcedGoalkeeperSubstitutionRequired(true) || IsForcedGoalkeeperSubstitutionRequired(false))
        {
            context.AddActionSummary("Confirm the goalkeeper substitution");
            return;
        }

        if (goalkeeperReplacementRequired)
        {
            context.AddActionSummary("Confirm the goalkeeper replacement");
            return;
        }

        if (emergencyGoalkeeperNominationRequired)
        {
            context.AddActionSummary("Click a playing outfielder");
            return;
        }

        if (isWaitingForExtraActionsRoll)
        {
            context.AddKeyActionCandidate(
                nameof(MatchManager),
                RoomActionType.Roll,
                RoomDecisionStep.Roll,
                "R",
                "Press [R] to roll stoppage actions");
            return;
        }

        if (currentState == GameState.KickOffSetup)
        {
            context.AddKeyActionCandidate(
                nameof(MatchManager),
                RoomActionType.Confirm,
                RoomDecisionStep.Confirm,
                "Enter",
                "Press [Enter] to confirm kickoff setup");
        }

        if (currentState == GameState.GoalKick
            && pendingGoalKickRestartTaker != null)
        {
            context.AddKeyActionCandidate(
                nameof(MatchManager),
                RoomActionType.GoalkeeperKick,
                RoomDecisionStep.ChooseActionType,
                "K",
                "Press [K] to take a Goalkeeper Kick");
        }

        PopulateAvailableActionDecisionContext(context);
    }

    private void PopulateAvailableActionDecisionContext(RoomDecisionContext context)
    {
        if (movementPhaseManager != null && movementPhaseManager.isAvailable)
        {
            context.AddKeyActionCandidate(
                nameof(MatchManager),
                RoomActionType.StartMovement,
                RoomDecisionStep.ChooseActionType,
                "M",
                "Press [M] to start a Movement Phase");
        }

        if (groundBallManager != null && groundBallManager.isAvailable)
        {
            context.AddKeyActionCandidate(
                nameof(MatchManager),
                RoomActionType.GroundPass,
                RoomDecisionStep.ChooseActionType,
                "P",
                $"Press [P] to play a {GetPendingGroundBallDecisionLabel()}");
        }

        if (highPassManager != null && highPassManager.isAvailable)
        {
            if (currentState == GameState.GoalKick)
            {
                context.AddKeyActionCandidate(
                    nameof(MatchManager),
                    RoomActionType.GoalkeeperKick,
                    RoomDecisionStep.ChooseActionType,
                    "K",
                    "Press [K] to take a Goalkeeper Kick");
            }
            else
            {
                context.AddKeyActionCandidate(
                    nameof(MatchManager),
                    RoomActionType.HighPass,
                    RoomDecisionStep.ChooseActionType,
                    "C",
                    "Press [C] to play a High Pass");
            }
        }

        if (longBallManager != null && longBallManager.isAvailable)
        {
            context.AddKeyActionCandidate(
                nameof(MatchManager),
                RoomActionType.LongBall,
                RoomDecisionStep.ChooseActionType,
                "L",
                "Press [L] to play a Long Ball");
        }

        if (firstTimePassManager != null && firstTimePassManager.isAvailable)
        {
            context.AddKeyActionCandidate(
                nameof(MatchManager),
                RoomActionType.FirstTimePass,
                RoomDecisionStep.ChooseActionType,
                "F",
                "Press [F] to play a First-Time Pass");
        }

        if (shotManager != null && shotManager.isAvailable && !IsFinalExtraMovementPhaseSnapshotSuppressed())
        {
            context.AddKeyActionCandidate(
                nameof(MatchManager),
                RoomActionType.Shot,
                RoomDecisionStep.ChooseActionType,
                "S",
                BuildShotDecisionSummary());
            if (shotManager.isWaitingForSnapshotDecisionFromLoose)
            {
                context.AddKeyActionCandidate(
                    nameof(MatchManager),
                    RoomActionType.ContinueWithoutShot,
                    RoomDecisionStep.ChooseActionType,
                    "X",
                    "Press [X] to continue without shooting");
            }
        }
    }

    private string GetPendingGroundBallDecisionLabel()
    {
        return pendingGroundBallDistance <= ShortGroundBallDistance
            ? "Short Standard Pass"
            : "Standard Pass";
    }

    private string BuildShotDecisionSummary()
    {
        if (shotManager != null && shotManager.isWaitingForSnapshotDecisionFromLoose)
        {
            return "Press [S] to take a Snapshot";
        }

        if (shotManager != null && shotManager.isWaitingForShotCommitConfirmation)
        {
            return "Press [S] to commit the shot";
        }

        return "Press [S] to take a Shot";
    }

    public bool? IsInstructionExpectingHomeTeam()
    {
        if (goalkeeperReplacementRequired)
        {
            return goalkeeperReplacementTeamIsHome;
        }

        if (emergencyGoalkeeperNominationRequired)
        {
            return emergencyGoalkeeperNominationTeamIsHome;
        }

        if (!isWaitingForExtraActionsRoll)
        {
            return null;
        }

        return teamInAttack == TeamInAttack.Home;
    }

  
}
