using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class CampaignRoomMatch
{
    private static CampaignRoomMatch active;
    private static bool showResults;
    public static bool IsActive => active != null;

    private readonly CampaignMatchDayProgress progress;
    private readonly CampaignFixture fixture;
    private readonly int[] homeLineup, awayLineup;
    private readonly string directory;
    private readonly CampaignSaveStore store;
    private readonly HashSet<string> firstHalfSubstitutes = new();

    private readonly List<CampaignMatchEvent> incidents = new();

    internal static void RecordFirstHalfSubstitute(PlayerToken token) =>
        active?.firstHalfSubstitutes.Add(MatchManager.GetStableTokenKey(token));

    private readonly List<CampaignPenaltyKick> shootoutKicks = new();

    internal static void RecordShootoutKick(PlayerToken shooter, bool scored)
    {
        if (active == null || shooter == null) return;
        var lineup = shooter.isHomeTeam ? active.homeLineup : active.awayLineup;
        if (shooter.jerseyNumber < 1 || shooter.jerseyNumber > lineup.Length) return;
        active.shootoutKicks.Add(new CampaignPenaltyKick
        {
            Home = shooter.isHomeTeam, Jersey = lineup[shooter.jerseyNumber - 1], Scored = scored
        });
    }

    internal static void RecordSubstitution(MatchManager match, PlayerToken outgoing, PlayerToken incoming)
    {
        if (active == null || outgoing == null || incoming == null || outgoing.isHomeTeam != incoming.isHomeTeam) return;
        var lineup = incoming.isHomeTeam ? active.homeLineup : active.awayLineup;
        if (incoming.jerseyNumber < 1 || incoming.jerseyNumber > lineup.Length) return;
        int jersey = lineup[incoming.jerseyNumber - 1];
        if (jersey > 0) RecordIncident(match, outgoing, CampaignMatchEventKind.Substitution, jersey);
    }

    internal static void RecordIncident(MatchManager match, PlayerToken token, CampaignMatchEventKind kind, int? substitute = null)
    {
        if (active == null || token == null) return;
        bool home = token.isHomeTeam;
        var lineup = home ? active.homeLineup : active.awayLineup;
        if (token.jerseyNumber < 1 || token.jerseyNumber > lineup.Length) return;
        active.incidents.Add(new CampaignMatchEvent
        {
            Kind = kind, Team = (home ? active.fixture.HomeTeam : active.fixture.AwayTeam).Value,
            Jersey = lineup[token.jerseyNumber - 1], Minute = match.GetCurrentGoalMinute(),
            MinuteLabel = match.GetCurrentGoalMinuteLabel(), SubstituteJersey = substitute
        });
    }

    private CampaignRoomMatch(CampaignMatchDayProgress progress, CampaignFixture fixture, string directory, CampaignSaveStore store)
    {
        this.progress = progress;
        this.fixture = fixture;
        this.directory = directory;
        this.store = store;
        homeLineup = progress.Lineup(fixture.HomeTeam.Value);
        awayLineup = progress.Lineup(fixture.AwayTeam.Value);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        active = null;
        showResults = false;
    }

    internal static bool ConsumeShowResults()
    {
        bool result = showResults;
        showResults = false;
        return result;
    }

    internal static void Open(CampaignSave save, CampaignMatchDayProgress progress, CampaignSaveStore store)
    {
        var fixture = progress.PendingPlayerMatch;
        if (fixture == null) return;
        string directory = Path.Combine(Application.temporaryCachePath, "CampaignMatches", Guid.NewGuid().ToString("N"));
        var room = new CampaignRoomMatch(progress, fixture, directory, store);
        var game = room.BuildGame(save);
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "match.json");
        File.WriteAllText(path, JsonConvert.SerializeObject(game, Formatting.Indented));

        ApplicationManager.EnsureInstanceExists();
        ApplicationManager.Instance.SetSelectedRoomGameMode(ApplicationManager.SinglePlayerGameMode);
        ApplicationManager.Instance.SetActiveSaveFilePath(path);
        ApplicationManager.Instance.PrepareRoomLaunchWithRegularFormation();
        active = room;
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        SceneManager.LoadScene("Room");
    }

    private MatchManager.GameData BuildGame(CampaignSave save)
    {
        var setup = save.Setup;
        var names = save.Calendar.Teams;
        int homeTeam = fixture.HomeTeam.Value, awayTeam = fixture.AwayTeam.Value;
        bool humanHome = homeTeam == CampaignDraft.HumanTeamIndex;
        bool international = setup.Format == CampaignFormat.WorldCup;
        string humanKit = humanHome ? setup.HomeKitId : setup.AwayKitId;
        string humanKeeper = setup.GoalkeeperKitId;
        var presets = TokenKitCatalog.GetAllPresets();
        bool NoClash(params string[] ids) => CampaignSetupRules.FindKitClash(ids.Select(TokenKitCatalog.GetPresetByIdOrAlias).ToArray()).Length == 0;
        var rival = international ? CampaignSetupRules.InternationalKits(names[humanHome ? awayTeam : homeTeam]) : default;
        var cpuKits = new[] { (humanHome ? rival.Away : rival.Home)?.Id, (humanHome ? rival.Home : rival.Away)?.Id }
            .Concat(presets.Where(kit => !CampaignSetupRules.IsGoalkeeperKit(kit)).Select(kit => kit.Id));
        string cpuKit = cpuKits.FirstOrDefault(id => !string.IsNullOrEmpty(id) && NoClash(humanKit, humanKeeper, id));
        string cpuKeeper = presets.Where(CampaignSetupRules.IsGoalkeeperKit)
            .Select(kit => kit.Id).FirstOrDefault(id => NoClash(humanKit, humanKeeper, cpuKit, id));

        string tieBreaker = !progress.IsDecidingLeg(progress.CurrentDay, fixture) ? "None"
            : setup.MatchTieBreaker == CampaignMatchTieBreaker.ExtraTimeAndPenalties ? "Extra Time & Penalties" : "Penalties";
        const string cpu = "Codex Tactician Ultra Hard";
        string now = DateTime.UtcNow.ToString("O");
        var game = new MatchManager.GameData
        {
            createdUtc = now,
            lastSavedUtc = now,
            playSessionStartedUtc = now,
            playSessionId = Guid.NewGuid().ToString("N"),
            gameSettings = new MatchManager.GameSettings
            {
                gameMode = ApplicationManager.SinglePlayerGameMode,
                matchType = international ? "International" : "Regular",
                homeTeamName = names[homeTeam], awayTeamName = names[awayTeam],
                homeRoomPersona = humanHome ? "AskHuman" : cpu, awayRoomPersona = humanHome ? cpu : "AskHuman",
                defaultRoomPersona = cpu,
                homeTeamControl = humanHome ? "Human" : "CPU", awayTeamControl = humanHome ? "CPU" : "Human",
                homeKit = humanHome ? humanKit : cpuKit, awayKit = humanHome ? cpuKit : humanKit,
                homeGKKit = humanHome ? humanKeeper : cpuKeeper, awayGKKit = humanHome ? cpuKeeper : humanKeeper,
                playerAssistance = setup.PlayerAssistance, tiebreaker = tieBreaker,
                halfDuration = 45, numberOfHalfs = 2, squadSize = CampaignDraft.SquadSize,
                ballColor = "White", weatherConditions = "Clear", referee = "Castolo - 3"
            },
            openingSetup = RandomOpening()
        };
        game.rosters.home = RoomRoster(progress.Roster(homeTeam), homeLineup);
        game.rosters.away = RoomRoster(progress.Roster(awayTeam), awayLineup);
        return game;
    }

    private static MatchOpeningSetup RandomOpening()
    {
        bool home = UnityEngine.Random.Range(0, 2) == 0;
        return new MatchOpeningSetup
        {
            coinTossWinnerIsHome = home, homeHasFirstHalfKickoff = home,
            homeAttacksLeftToRight = UnityEngine.Random.Range(0, 2) == 0
        };
    }

    private static Dictionary<string, MatchManager.RosterPlayer> RoomRoster(
        Dictionary<int, CampaignRosterPlayer> roster, IReadOnlyList<int> lineup) =>
        lineup.Select((jersey, position) => (jersey, position)).Where(item => item.jersey > 0)
            .ToDictionary(item => (item.position + 1).ToString(), item => (MatchManager.RosterPlayer)roster[item.jersey]);

    internal static bool? IsTieLevel(int home, int away) => active == null ? null
        : active.progress.IsDecidingLeg(active.progress.CurrentDay, active.fixture)
            ? !active.progress.Winner(active.progress.CurrentDay, active.fixture, home, away).HasValue
            : home == away;

    internal static void RecordFullTime(MatchManager match, PenaltyShootoutManager shootout = null)
    {
        if (active == null || match?.gameData?.stats == null) return;
        try
        {
            active.RecordResult(match, shootout);
            if (CampaignSession.Current is { } current)
                active.store.SaveWorkingCopy(current.Slot, current.Save);
        }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error))
        {
            Debug.LogWarning($"Campaign result could not be written: {error.Message}");
        }
    }

    private void RecordResult(MatchManager match, PenaltyShootoutManager shootout)
    {
        if (fixture.Played) return;
        var stats = match.gameData.stats;
        var results = new List<CampaignMatchPlayerResult>();
        AddGoals(fixture.HomeTeam.Value, homeLineup, match.homeScorers, "Home");
        AddGoals(fixture.AwayTeam.Value, awayLineup, match.awayScorers, "Away");
        fixture.HomeStartingLineup = new CampaignStartingLineup { Jerseys = homeLineup.Take(11).Where(jersey => jersey > 0).ToArray() };
        fixture.AwayStartingLineup = new CampaignStartingLineup { Jerseys = awayLineup.Take(11).Where(jersey => jersey > 0).ToArray() };
        fixture.HomeBench = homeLineup.Skip(11).Where(jersey => jersey > 0).ToArray();
        fixture.AwayBench = awayLineup.Skip(11).Where(jersey => jersey > 0).ToArray();
        fixture.Events = incidents.OrderBy(entry => entry.Minute).ToList();
        if (shootout != null && shootoutKicks.Count > 0) fixture.ShootoutKicks = shootoutKicks.ToList();
        AddSide(fixture.HomeTeam.Value, homeLineup, true);
        AddSide(fixture.AwayTeam.Value, awayLineup, false);
        progress.CompletePlayedMatch(fixture,
            shootout?.homePreShootoutGoals ?? stats.homeTeamStats.totalGoals,
            shootout?.awayPreShootoutGoals ?? stats.awayTeamStats.totalGoals,
            match.currentHalf > 2, shootout?.homeShootoutScore, shootout?.awayShootoutScore, results);

        void AddGoals(int team, int[] lineup, IEnumerable<MatchManager.GoalEvent> goals, string side)
        {
            foreach (var goal in goals)
            {
                int scorer = OriginalJersey(goal.scorerKey);
                if (scorer == 0 && string.IsNullOrWhiteSpace(goal.scorer)) continue;
                int assist = OriginalJersey(goal.assistKey);
                incidents.Add(new CampaignMatchEvent
                {
                    Kind = CampaignMatchEventKind.Goal, Team = team, Jersey = scorer, Minute = goal.minute,
                    PlayerLabel = scorer == 0 ? goal.scorer : null, MinuteLabel = goal.minuteLabel, AssistJersey = assist == 0 ? null : assist, Penalty = goal.isPenalty
                });
            }

            int OriginalJersey(string key) => key != null && key.StartsWith(side + ":", StringComparison.Ordinal)
                && int.TryParse(key.Substring(side.Length + 1), out int position) && position > 0 && position <= lineup.Length
                    ? lineup[position - 1] : 0;
        }

        void AddSide(int team, int[] lineup, bool home)
        {
            string side = home ? "Home" : "Away";
            var tokens = UnityEngine.Object.FindAnyObjectByType<PlayerTokenManager>()?.allTokens;
            for (int position = 1; position <= lineup.Length; position++)
            {
                if (lineup[position - 1] == 0) continue;
                var token = tokens?.FirstOrDefault(player => player != null && player.jerseyNumber == position && player.isHomeTeam == home);
                if (position > 11 && match.GetPlayerSubOnCount(token) == 0) continue;
                var entry = stats.playerStats.FirstOrDefault(player => player.jerseyNumber == position && player.teamSide == side);
                results.Add(new CampaignMatchPlayerResult(team, lineup[position - 1], entry?.stats, position <= 11,
                    firstHalfSubstitutes.Contains(MatchManager.GetStableTokenKey(token))));
            }
        }
    }

    internal static bool TryReturn()
    {
        if (active == null) return false;
        string path = active.directory;
        showResults = active.fixture.Played;
        active = null;
        ApplicationManager.Instance?.ClearActiveSaveContext();
        MatchManager.Instance?.SetPauseMenuOpen(false);
        try { Directory.Delete(path, recursive: true); }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error)) { Debug.LogWarning(error.Message); }
        MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
        SceneManager.LoadScene(CampaignSession.HubSceneName);
        return true;
    }
}
