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
    internal static bool IsComplete => active?.fixture.Played == true;

    private readonly CampaignMatchDayProgress progress;
    private readonly CampaignFixture fixture;
    private readonly int[] homeLineup, awayLineup;
    private readonly string directory;
    private readonly CampaignSaveStore store;
    private readonly Guid slot;
    private readonly CampaignMatchCheckpoint checkpoint;
    private string CheckpointPath => checkpoint.PathIn(store.FolderPath);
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

    private CampaignRoomMatch(Guid slot, CampaignSave save, CampaignMatchDayProgress progress, CampaignFixture fixture,
        string directory, CampaignSaveStore store, CampaignMatchCheckpoint checkpoint)
    {
        this.slot = slot;
        this.progress = progress;
        this.fixture = fixture;
        this.directory = directory;
        this.store = store;
        this.checkpoint = checkpoint ?? new CampaignMatchCheckpoint
        {
            CampaignId = slot,
            MatchDay = save.CurrentMatchDay,
            HomeTeam = fixture.HomeTeam.Value,
            AwayTeam = fixture.AwayTeam.Value,
            Attempt = fixture.MatchAttempt,
            HomeLineup = progress.Lineup(fixture.HomeTeam.Value),
            AwayLineup = progress.Lineup(fixture.AwayTeam.Value)
        };
        homeLineup = this.checkpoint.HomeLineup;
        awayLineup = this.checkpoint.AwayLineup;
        incidents.AddRange(this.checkpoint.Incidents);
        firstHalfSubstitutes.UnionWith(this.checkpoint.FirstHalfSubstitutes);
        shootoutKicks.AddRange(this.checkpoint.ShootoutKicks);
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

    internal static bool HasCheckpoint(Guid slot, CampaignSave save, CampaignFixture fixture, CampaignSaveStore store) =>
        ReadCheckpoint(slot, save, fixture, store, out _) != null;

    private static MatchManager.GameData ReadCheckpoint(Guid slot, CampaignSave save, CampaignFixture fixture,
        CampaignSaveStore store, out string json)
    {
        json = null;
        if (fixture == null || fixture.Played) return null;
        string path = CampaignMatchCheckpoint.PathFor(store.FolderPath, slot, save.CurrentMatchDay, fixture);
        if (!File.Exists(path)) return null;
        try
        {
            json = File.ReadAllText(path);
            var game = JsonConvert.DeserializeObject<MatchManager.GameData>(json);
            return game?.runtimeSnapshot != null && game.campaignMatch?.Matches(slot, save.CurrentMatchDay, fixture) == true
                ? game : null;
        }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error))
        {
            Debug.LogWarning($"Campaign match save could not be read: {error.Message}");
            return null;
        }
    }

    internal static CampaignRoomMatch Prepare(Guid slot, CampaignSave save, CampaignMatchDayProgress progress,
        CampaignSaveStore store, CampaignFixture fixture, int[] home, int[] away, bool restart, out GameSettings tossSettings)
    {
        if (fixture != progress.PendingPlayerMatch || IsActive)
            throw new InvalidDataException("This is not the active campaign fixture.");
        var checkpoint = new CampaignMatchCheckpoint
        {
            CampaignId = slot, MatchDay = save.CurrentMatchDay, HomeTeam = fixture.HomeTeam.Value,
            AwayTeam = fixture.AwayTeam.Value, Attempt = restart ? Guid.NewGuid() : fixture.MatchAttempt,
            HomeLineup = (int[])home.Clone(), AwayLineup = (int[])away.Clone()
        };
        var room = new CampaignRoomMatch(slot, save, progress, fixture, NewDirectory(), store, checkpoint);
        try
        {
            room.preparedGame = room.BuildGame(save);
            room.WritePreparedGame();
            var settings = room.preparedGame.gameSettings;
            tossSettings = new GameSettings
            {
                gameMode = settings.gameMode, homeTeamName = settings.homeTeamName, awayTeamName = settings.awayTeamName,
                homeKit = settings.homeKit, awayKit = settings.awayKit,
                homeTeamControl = settings.homeTeamControl, awayTeamControl = settings.awayTeamControl,
                homeRoomPersona = settings.homeRoomPersona, awayRoomPersona = settings.awayRoomPersona
            };
            return room;
        }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error))
        {
            room.DiscardPreparation();
            throw;
        }
    }

    private MatchManager.GameData preparedGame;
    private string PreparedPath => Path.Combine(directory, "match.json");
    private static string NewDirectory() =>
        Path.Combine(Application.temporaryCachePath, "CampaignMatches", Guid.NewGuid().ToString("N"));

    private void WritePreparedGame()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(PreparedPath, JsonConvert.SerializeObject(preparedGame, Formatting.Indented));
    }

    internal void DiscardPreparation()
    {
        if (active == this || !Directory.Exists(directory)) return;
        try { Directory.Delete(directory, recursive: true); }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error))
        {
            Debug.LogWarning($"Could not remove the prepared campaign match: {error.Message}");
        }
    }

    internal void LaunchPrepared(MatchOpeningSetup opening)
    {
        if (opening == null || fixture != progress.PendingPlayerMatch || IsActive)
            throw new InvalidDataException("The campaign match opening is unavailable.");
        preparedGame.openingSetup = opening;
        WritePreparedGame();
        preparedGame = null;
        fixture.MatchAttempt = checkpoint.Attempt;
        LaunchRoom(PreparedPath, playIntro: true);
    }

    internal static void Resume(Guid slot, CampaignSave save, CampaignMatchDayProgress progress, CampaignSaveStore store)
    {
        var fixture = progress.PendingPlayerMatch;
        if (fixture == null || IsActive) return;
        var game = ReadCheckpoint(slot, save, fixture, store, out string checkpointJson);
        if (game == null) throw new InvalidDataException("The saved campaign match is no longer available.");

        var room = new CampaignRoomMatch(slot, save, progress, fixture, NewDirectory(), store, game.campaignMatch);
        try
        {
            Directory.CreateDirectory(room.directory);
            File.WriteAllText(room.PreparedPath, checkpointJson);
            if (!RoomSaveService.CreateLoadedRunCopy(room.PreparedPath, out string runPath, out string message))
                throw new IOException(message);
            room.LaunchRoom(runPath, playIntro: false);
        }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error))
        {
            room.DiscardPreparation();
            throw;
        }
    }

    private void LaunchRoom(string path, bool playIntro)
    {
        ApplicationManager.EnsureInstanceExists();
        ApplicationManager.Instance.SetSelectedRoomGameMode(ApplicationManager.SinglePlayerGameMode);
        ApplicationManager.Instance.SetActiveSaveFilePath(path);
        ApplicationManager.Instance.PrepareRoomLaunchWithRegularFormation();
        if (playIntro) ApplicationManager.Instance.PrepareDraftRoomIntro();
        active = this;
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        SceneManager.LoadScene("Room");
    }

    internal static bool Save(MatchManager match, out string message)
    {
        if (active == null || active.fixture.Played)
        {
            message = "This campaign match has already finished.";
            return false;
        }

        var checkpoint = active.checkpoint;
        checkpoint.Incidents = active.incidents.ToArray();
        checkpoint.FirstHalfSubstitutes = active.firstHalfSubstitutes.ToArray();
        checkpoint.ShootoutKicks = active.shootoutKicks.ToArray();
        match.gameData.campaignMatch = checkpoint;
        return RoomSaveService.SaveToPath(match, active.CheckpointPath, overwrite: true, out _, out message);
    }

    private MatchManager.GameData BuildGame(CampaignSave save)
    {
        var setup = save.Setup;
        var names = save.Calendar.Teams;
        int homeTeam = fixture.HomeTeam.Value, awayTeam = fixture.AwayTeam.Value;
        bool humanHome = homeTeam == CampaignDraft.HumanTeamIndex;
        bool international = setup.Format == CampaignFormat.WorldCup;
        var kits = CampaignMatchKits.Select(setup, names, homeTeam, awayTeam);

        string tieBreaker = !progress.IsDecidingLeg(progress.CurrentDay, fixture) ? "None"
            : setup.MatchTieBreaker == CampaignMatchTieBreaker.ExtraTimeAndPenalties ? "Extra Time & Penalties" : "Penalties";
        const string cpu = "Codex Tactician Ultra Hard";
        string now = DateTime.UtcNow.ToString("O");
        var game = new MatchManager.GameData
        {
            campaignMatch = checkpoint,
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
                homeKit = kits.Home, awayKit = kits.Away,
                homeGKKit = kits.HomeKeeper, awayGKKit = kits.AwayKeeper, refereeKit = kits.Referee,
                playerAssistance = setup.PlayerAssistance, tiebreaker = tieBreaker,
                halfDuration = 45, numberOfHalfs = 2, squadSize = CampaignDraft.SquadSize,
                fixtureLighting = (fixture.Kickoff ?? FixtureLighting.MidAfternoon).ToString(),
                weatherConditions = (fixture.Weather ?? CampaignWeather.Clear).ToString(),
                ballColor = fixture.Weather == CampaignWeather.Snow ? "Orange" : "White",
                referee = Referees[UnityEngine.Random.Range(0, Referees.Length)]
            }
        };
        game.rosters.home = RoomRoster(progress.Roster(homeTeam), homeLineup);
        game.rosters.away = RoomRoster(progress.Roster(awayTeam), awayLineup);
        return game;
    }

    private static readonly string[] Referees = { "Webster - 2", "Castolo - 3", "Bakker - 4", "Read - 5" };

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
            if (CampaignSession.Current is { } current && current.Slot == active.slot)
                active.store.SaveWorkingCopy(active.slot, current.Save);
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

public sealed class CampaignMatchCheckpoint
{
    public Guid CampaignId;
    public int MatchDay;
    public int HomeTeam;
    public int AwayTeam;
    public Guid Attempt;
    public int[] HomeLineup;
    public int[] AwayLineup;
    public CampaignMatchEvent[] Incidents = Array.Empty<CampaignMatchEvent>();
    public string[] FirstHalfSubstitutes = Array.Empty<string>();
    public CampaignPenaltyKick[] ShootoutKicks = Array.Empty<CampaignPenaltyKick>();

    internal bool Matches(Guid slot, int day, CampaignFixture fixture) =>
        CampaignId == slot && MatchDay == day && HomeTeam == fixture.HomeTeam && AwayTeam == fixture.AwayTeam
        && Attempt == fixture.MatchAttempt
        && HomeLineup?.Length == CampaignDraft.SquadSize && AwayLineup?.Length == CampaignDraft.SquadSize
        && Incidents != null && FirstHalfSubstitutes != null && ShootoutKicks != null;

    internal string PathIn(string folder) => BuildPath(folder, CampaignId, MatchDay, HomeTeam, AwayTeam, Attempt);

    internal static string PathFor(string folder, Guid slot, int day, CampaignFixture fixture) =>
        BuildPath(folder, slot, day, fixture.HomeTeam.Value, fixture.AwayTeam.Value, fixture.MatchAttempt);

    private static string BuildPath(string folder, Guid slot, int day, int home, int away, Guid attempt) =>
        Path.Combine(folder, "Matches", slot.ToString("N"), $"{day}-{home}-{away}-{attempt:N}.json");
}
