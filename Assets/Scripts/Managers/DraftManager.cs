using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using System.Linq;
using System.IO;
using TMPro;
using Newtonsoft.Json; // Now it will recognize JsonConvert
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public partial class DraftManager : MonoBehaviour
{
    private const string ProtectedRoomFixtureSaveFileName = "gv10-dHYf-vRVz-oLwz_2024-11-26_00-28__Single Player__Inverness Caledonian Thistle__Aurora F.C..json";
    private const string DraftSceneName = "Draft";
    private const string FreeDraftSceneName = "FreeDraft";
    private const string DraftRegular = "Regular";
    private static Dictionary<string, string> pendingGoalkeeperSlots;
    private static string pendingGoalkeeperSavePath;
    private const string MatchTypeInternational = "International";
    private const string DraftInternational = "International";
    private const string DraftArcade = "Arcade";
    private const string WorldCupPlayerType = "World Cup";
    private const float RegularDraftCardAspectRatio = 0.625f;
    private const float RegularDraftCardSpacing = 64.0f;
    private const float RegularDraftPanelVerticalPadding = 96f;
    internal static readonly string[] FreeDraftFilterOrder =
    {
        "name",
        "nationality",
        "pace",
        "dribbling",
        "headingAerial",
        "highPass",
        "resilience",
        "shootingSaving",
        "tacklingHandling"
    };

    [Header("Dependencies")]
    public GameSettings currentSettings; // Class-level variable
    public List<Player> allPlayers { get; set; }  // Change the list to Player objects, not dictionaries
    public List<Player> selectedDeck { get; set; }   // To hold shuffled players
    public List<Player> draftPool { get; set; }   // To hold shuffled players
    public GameObject playerCardPrefab;
    public List<Goalkeeper> allGks { get; set; }  // Change the list to Player objects, not dictionaries
    public List<Goalkeeper> selectedGks { get; set; }  // Change the list to Player objects, not dictionaries
    public GameObject draftPanel;
    public GameObject homeTeamPanel;  // The panel where slots will be instantiated
    public GameObject awayTeamPanel;
    public GameObject homeAveragePanel;
    public GameObject awayAveragePanel;
    public GameObject playerSlotPrefab;  // Assign this in the Inspector
    [Header("Runtime Items")]
    private int squadSize;
    private bool useTableTopia = true; 
    private bool useNonTableTopia = false; 
    private bool useInternationals = false; 
    private bool useTableTopiaGK = true; 
    private bool useNonTableTopiaGK = false; 
    private bool useInternationalsGK = false; 
    private int cardsAssignedThisRound = 0;
    private int currentBatchNumber = 0;
    private int totalBatchCount = 0;
    private int currentBatchSize = 0;
    private string currentTeamTurn;  // Track which team's turn it is
    private string firstBatchStarter;
    private string currentBatchStarter;
    private bool isHomeFirstInNextRound = true;  // Track which team starts first in each round
    private bool isFreeDraftScene;
    private bool isResolvingSinglePlayerCpuDraftTurn;
    private bool postDraftGoalkeeperReviewComplete;
    private Coroutine singlePlayerCpuDraftCoroutine;
    private FreeDraftPhase freeDraftPhase = FreeDraftPhase.Setup;
    private Transform freeDraftContent;
    private Transform freeDraftPreviewRow;
    private TMP_Text freeDraftTitleText;
    private DraftUIManager draftUIManager;
    private readonly Dictionary<string, string> freeDraftFilters = new();
    private readonly Dictionary<string, FreeDraftTableFilterField> freeDraftFilterFields = new();
    private string freeDraftSortKey;
    private bool freeDraftSortAscending;
    private bool freeDraftHasUserSort;
    private static readonly Color GreenColor = new(0.1019608f, 0.7058824f, 0.654902f, 1f);
    private static readonly Color OrangeColor = new(0.9686275f, 0.5647059f, 0.3411765f, 1f);
    private static readonly Color RedColor = new(0.8823529f, 0.3843137f, 0.3333333f, 1f);
    public TMP_Text refereeText; // Reference to the TMP_Text for the referee
    public TMP_Text homeTeamName; // Reference to the TMP_Text for the Home Team
    public TMP_Text awayTeamName; // Reference to the TMP_Text for the Away Team
    public DraftOrderPanelController draftOrderPanel;
    public bool IsDraftOrderPending { get; private set; }

    private enum FreeDraftPhase
    {
        Setup,
        Goalkeepers,
        Outfielders,
        Complete
    }

    void Start()
    {
        isFreeDraftScene = SceneManager.GetActiveScene().name == FreeDraftSceneName;
        if (isFreeDraftScene)
        {
            StartFreeDraftFlow();
            return;
        }

        // Draft scene flow:
        // 1. Load the game-settings JSON produced by CreateNewHSGameScene.
        // 2. Filter/shuffle the outfielder and goalkeeper pools from the setup toggles.
        // 3. Create roster slots for both teams and auto-assign the two GKs per side.
        // 4. Both managers roll for first pick, then deal alternating 4-card batches.
        if (currentSettings is not TutorialDraftSettings) LoadGameSettings();
        ApplySettingsToDraft();
        LoadPlayersFromCSV("outfield_players");  // Load players from the CSV
        CreateDraftPool();  // Create the draft pool
        LoadGKFromCSV("goalkeepers");  // Load players from the CSV
        FilterAndShuffleGoalkeepers();
        CreateTeamSlots(homeTeamPanel, homeAveragePanel);
        CreateTeamSlots(awayTeamPanel, awayAveragePanel);
        if (IsInternationalDraftMode())
        {
            PrepopulateInternationalRosters();
            return;
        }

        if (currentSettings is TutorialDraftSettings || !RestoreSelectedGoalkeepers())
        {
            AssignGoalkeepersToSlots();
        }
        StartCoroutine(BeginRegularDraftWithRolls());
    }

    private IEnumerator BeginRegularDraftWithRolls(bool forGoalkeepers = false, bool forFreeOutfielders = false)
    {
        IsDraftOrderPending = true;
        GetDraftUIManager()?.RefreshDraftStateUI();
        if (currentSettings is TutorialDraftSettings lesson)
        {
            SetSavingHighlights(true);
            while (lesson.Page == 0) yield return null;
            SetSavingHighlights(false);
            while (lesson.BeforeRoll) yield return null;
        }
        if (draftOrderPanel == null || !draftOrderPanel.Open(currentSettings, rollAutomatically: true))
        {
            Debug.LogError("Draft requires its authored first-pick roll panel.");
            yield break;
        }
        if (forGoalkeepers) draftOrderPanel.title.text = "ROLL FOR FIRST GK DRAFT PICK";
        else if (forFreeOutfielders) draftOrderPanel.title.text = "ROLL FOR FIRST OUTFIELD DRAFT PICK";
        while (draftOrderPanel.IsOpen) yield return null;
        if (!draftOrderPanel.HomeWon.HasValue) yield break;
        currentTeamTurn = draftOrderPanel.HomeWon.Value ? "Home" : "Away";
        isHomeFirstInNextRound = draftOrderPanel.HomeWon.Value;
        firstBatchStarter = currentBatchStarter = currentTeamTurn;
        IsDraftOrderPending = false;
        if (forGoalkeepers)
        {
            BeginFreeDraftGoalkeeperPhase();
            yield break;
        }
        if (forFreeOutfielders)
        {
            RenderFreeDraftTable();
            RefreshDraftUI();
            yield break;
        }
        DealNewDraftCards();  // Start the first draft round
        TryAutoPickSinglePlayerAwayTurns();
    }

    public string GetDraftTeamDisplayName(string side)
        => side == "Home" ? DraftOrderPanelController.TeamName(currentSettings, true)
            : side == "Away" ? DraftOrderPanelController.TeamName(currentSettings, false) : side ?? "";

    private void StartFreeDraftFlow()
    {
        pendingGoalkeeperSlots = null;
        pendingGoalkeeperSavePath = null;
        LoadGameSettings();
        ApplySettingsToDraft();
        LoadPlayersFromCSV("outfield_players");
        LoadGKFromCSV("goalkeepers");
        CreateFreeDraftPools();
        CreateTeamSlots(homeTeamPanel, homeAveragePanel);
        CreateTeamSlots(awayTeamPanel, awayAveragePanel);
        BindFreeDraftTable();

        if (!IsArcadeGoalkeeperDraftMode() && currentSettings != null && currentSettings.gkDraft == "Deal")
        {
            PerformCoinFlip();
            AssignGoalkeepersToSlots();
            BeginFreeDraftOutfielderPhase();
            return;
        }

        if (IsArcadeGoalkeeperDraftMode())
        {
            PerformCoinFlip();
            BeginFreeDraftGoalkeeperPhase();
        }
        else
        {
            StartCoroutine(BeginRegularDraftWithRolls(forGoalkeepers: true));
        }
    }

    private void LoadGameSettings()
    {
        ApplicationManager.EnsureInstanceExists();
        string folderPath = ApplicationManager.Instance.GetSaveFolderPath();
        string settingsFilePath = ResolveGameSettingsFilePath(folderPath);
        if (string.IsNullOrEmpty(settingsFilePath))
        {
            Debug.LogError("No game settings files found in the persistent data path!");
            return;
        }

        ApplicationManager.Instance.SetActiveSaveFilePath(settingsFilePath);
        Debug.Log($"Loading draft settings from: {settingsFilePath}");

        string json = File.ReadAllText(settingsFilePath);

        // Parse the "gameSettings" node into the currentSettings object
        var root = JsonConvert.DeserializeObject<RootGameSettings>(json);

        if (root != null && root.gameSettings != null)
        {
            currentSettings = root.gameSettings; // Populate currentSettings from the nested node
            Debug.Log("Game settings loaded successfully!");
            Debug.Log($"Loaded Settings: {JsonConvert.SerializeObject(currentSettings, Formatting.Indented)}");
        }
        else
        {
            Debug.LogError("Failed to parse game settings from JSON file.");
        }
    }

    private string ResolveGameSettingsFilePath(string folderPath)
    {
        // Prefer the exact file selected in the previous scene before falling back to discovery.
        string exactFilePath = ApplicationManager.Instance.HasExplicitSaveContext
            ? ApplicationManager.Instance.GetLastSavedFilePath()
            : string.Empty;
        if (!string.IsNullOrEmpty(exactFilePath) && File.Exists(exactFilePath) && !IsProtectedRoomFixturePath(exactFilePath))
        {
            return exactFilePath;
        }
        if (!string.IsNullOrEmpty(exactFilePath) && IsProtectedRoomFixturePath(exactFilePath))
        {
            Debug.LogWarning($"Draft ignored protected Room fixture from explicit save context: {exactFilePath}");
        }

        string playerPrefsPath = PlayerPrefs.GetString("currentGameSettings", string.Empty);
        if (!string.IsNullOrEmpty(playerPrefsPath))
        {
            string resolvedPlayerPrefsPath = Path.IsPathRooted(playerPrefsPath)
                ? playerPrefsPath
                : Path.Combine(folderPath, playerPrefsPath);

            if (File.Exists(resolvedPlayerPrefsPath) && !IsProtectedRoomFixturePath(resolvedPlayerPrefsPath))
            {
                return resolvedPlayerPrefsPath;
            }
            if (File.Exists(resolvedPlayerPrefsPath) && IsProtectedRoomFixturePath(resolvedPlayerPrefsPath))
            {
                Debug.LogWarning($"Draft ignored protected Room fixture from PlayerPrefs: {resolvedPlayerPrefsPath}");
            }
        }

        // TODO: Replace this newest-file fallback with explicit save-slot selection when Load Game is implemented.
        string[] files = Directory.GetFiles(folderPath, "*.json");
        string newestNonProtectedFile = files
            .Where(path => !IsProtectedRoomFixturePath(path))
            .OrderByDescending(File.GetCreationTime)
            .FirstOrDefault();

        if (string.IsNullOrEmpty(newestNonProtectedFile))
        {
            return string.Empty;
        }

        return newestNonProtectedFile;
    }

    private bool IsProtectedRoomFixturePath(string filePath)
    {
        return !string.IsNullOrEmpty(filePath) &&
               string.Equals(
                   Path.GetFileName(filePath),
                   ProtectedRoomFixtureSaveFileName,
                   System.StringComparison.OrdinalIgnoreCase);
    }

    private void ApplySettingsToDraft()
    {
        if (currentSettings == null)
        {
            Debug.LogError("Cannot apply settings because they are null!");
            return;
        }

        // Parse squad size from settings
        if (int.TryParse(currentSettings.squadSize, out int parsedSquadSize))
        {
            squadSize = parsedSquadSize;
            Debug.Log($"Squad size applied: {squadSize}");
        }
        else
        {
            Debug.LogWarning("Invalid squad size in settings. Defaulting to 16.");
            squadSize = 16;
        }
        // Apply the referee setting
        refereeText.text = $"{currentSettings.referee}";
        homeTeamName.text = $"{currentSettings.homeTeamName}";
        awayTeamName.text = $"{currentSettings.awayTeamName}";

        // Apply the 'includeInternationals' setting
        useTableTopia = currentSettings.includeTabletopia;
        useNonTableTopia = currentSettings.includeNonTabletopia;
        useInternationals = currentSettings.includeInternationals;
        useTableTopiaGK = currentSettings.includeTabletopiaGK;
        useNonTableTopiaGK = currentSettings.includeNonTabletopiaGK;
        useInternationalsGK = currentSettings.includeInternationalsGK;
        Debug.Log($"Outfielders: Include TableTopia: {useTableTopia}, NonTableTopia: {useNonTableTopia}, internationals: {useInternationals}");
        Debug.Log($"GKs: Include TableTopia: {useTableTopiaGK}, NonTableTopia: {useNonTableTopiaGK}, internationals: {useInternationalsGK}");
    }

    void LoadPlayersFromCSV(string fileName)
    {
        allPlayers = new List<Player>();
        TextAsset csvFile = Resources.Load<TextAsset>(fileName);  // Load from Resources

        if (csvFile != null)
        {
            string[] lines = csvFile.text.Split(new[] { "\r\n", "\n" }, System.StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length <= 1)
            {
                return;
            }

            string[] headers = lines[0].Split(',').Select(header => header.Trim()).ToArray();

            for (int i = 1; i < lines.Length; i++)
            {
                Dictionary<string, string> playerData = new()
                {
                    { "Name", GetCsvField(lines[i], headers, "Name") },
                    { "Nationality", GetCsvField(lines[i], headers, "Nationality") },
                    { "Pace", GetCsvField(lines[i], headers, "Pace") },
                    { "Dribbling", GetCsvField(lines[i], headers, "Dribbling") },
                    { "Heading", GetCsvField(lines[i], headers, "Heading") },
                    { "HighPass", GetCsvField(lines[i], headers, "High Pass") },
                    { "Resilience", GetCsvField(lines[i], headers, "Resilience") },
                    { "Shooting", GetCsvField(lines[i], headers, "Shooting") },
                    { "Tackling", GetCsvField(lines[i], headers, "Tackling") },
                    { "Type", GetCsvField(lines[i], headers, "Type") },
                    { "entitlement_id", GetCsvField(lines[i], headers, "entitlement_id") },
                    { "sqno", GetCsvField(lines[i], headers, "sqno") }
                };

                Player player = new(playerData);
                allPlayers.Add(player);  // Add the player to the list
            }
            Debug.Log($"Total players in allPlayers: {allPlayers.Count}");
            // var uniqueTypes = allPlayers.Select(player => player.Type?.Trim()).Distinct().ToList();
            // Debug.Log($"Unique Types: {string.Join(", ", uniqueTypes)}");
        }
        else
        {
            Debug.LogError($"CSV file not found in Resources: {fileName}");
        }
    }
    void LoadGKFromCSV(string fileName)
    {
        allGks = new List<Goalkeeper>();
        TextAsset csvFile = Resources.Load<TextAsset>(fileName);  // Load from Resources

        if (csvFile != null)
        {
            string[] lines = csvFile.text.Split(new[] { "\r\n", "\n" }, System.StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length <= 1)
            {
                return;
            }

            string[] headers = lines[0].Split(',').Select(header => header.Trim()).ToArray();

            for (int i = 1; i < lines.Length; i++)
            {
                Dictionary<string, string> gkData = new()
                {
                    { "Name", GetCsvField(lines[i], headers, "Name") },
                    { "Nationality", GetCsvField(lines[i], headers, "Nationality") },
                    { "Aerial", GetCsvField(lines[i], headers, "Aerial") },
                    { "Dribbling", GetCsvField(lines[i], headers, "Dribbling") },
                    { "Pace", GetCsvField(lines[i], headers, "Pace") },
                    { "Resilience", GetCsvField(lines[i], headers, "Resilience") },
                    { "Saving", GetCsvField(lines[i], headers, "Saving") },
                    { "Handling", GetCsvField(lines[i], headers, "Handling") },
                    { "HighPass", GetCsvField(lines[i], headers, "High Pass") },
                    { "Type", GetCsvField(lines[i], headers, "Type") },
                    { "entitlement_id", GetCsvField(lines[i], headers, "entitlement_id") },
                    { "sqno", GetCsvField(lines[i], headers, "sqno") }
                };

                Goalkeeper goalkeeper = new(gkData);
                allGks.Add(goalkeeper);  // Add the player to the list
            }
        }
        else
        {
            Debug.LogError($"CSV file not found in Resources: {fileName}");
        }
    }

    private string GetCsvField(string line, string[] headers, string headerName)
    {
        int index = System.Array.FindIndex(headers, header => string.Equals(header, headerName, System.StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            return string.Empty;
        }

        string[] fields = line.Split(',');
        return index < fields.Length ? fields[index].Trim() : string.Empty;
    }

    void CreateDraftPool()
    {
        if (currentSettings is TutorialDraftSettings tutorial)
        {
            selectedDeck = tutorial.CreateDeck(allPlayers);
            draftPool = new List<Player>(selectedDeck);
            totalBatchCount = draftPool.Count / 4;
            return;
        }

        // Filter players based on the three boolean settings
        selectedDeck = allPlayers.Where(IsOutfielderAllowedBySettings).ToList();
        Debug.Log($"Filtered players based on settings. Total players in selectedDeck: {selectedDeck.Count}");

        // Shuffle the selectedDeck and limit it to squadSize * 2 cards
        ShuffleDeck(selectedDeck);
        draftPool = selectedDeck.GetRange(0, (squadSize-2) * 2);  // Limit to squadSize * 2 players - excluding GKs
        totalBatchCount = Mathf.CeilToInt(draftPool.Count / 4f);
        Debug.Log($"Total players in draftpool: {draftPool.Count}");
    }

    void ShuffleDeck(List<Player> deck)
    {
        for (int i = 0; i < deck.Count; i++)
        {
            Player temp = deck[i];
            int randomIndex = Random.Range(i, deck.Count);
            deck[i] = deck[randomIndex];
            deck[randomIndex] = temp;
        }
    }

    private void FilterAndShuffleGoalkeepers()
    {
        if (currentSettings is TutorialDraftSettings)
        {
            selectedGks = new[] { "Mikhailov", "Kuzmic", "Zimmer", "Doxakis" }
                .Select(name => allGks.Single(gk => gk.Name == name)).ToList();
            return;
        }
        // Filter players based on the three boolean settings
        selectedGks = allGks.Where(IsGoalkeeperAllowedBySettings).ToList();
        Debug.Log($"Filtered GKs based on settings. Total players in selectedDeck: {selectedGks.Count}");
        // Shuffle the selectedGks list
        ShuffleGKDeck(selectedGks);
    }

    private bool IsOutfielderAllowedBySettings(Player player)
    {
        if (player == null || string.IsNullOrEmpty(player.Type))
        {
            return true;
        }

        string type = player.Type.Trim();
        if (!useInternationals && type.Equals("World Cup", System.StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!useTableTopia && type.Equals("TableTopia", System.StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!useNonTableTopia && type.Equals("Not TableTopia", System.StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private bool IsGoalkeeperAllowedBySettings(Goalkeeper goalkeeper)
    {
        if (goalkeeper == null || string.IsNullOrEmpty(goalkeeper.Type))
        {
            return true;
        }

        string type = goalkeeper.Type.Trim();
        if (!useInternationalsGK && type.Equals("World Cup", System.StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!useTableTopiaGK && type.Equals("TableTopia", System.StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!useNonTableTopiaGK && type.Equals("Not TableTopia", System.StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private void ShuffleGKDeck(List<Goalkeeper> deck)
    {
        for (int i = 0; i < deck.Count; i++)
        {
            Goalkeeper temp = deck[i];
            int randomIndex = Random.Range(i, deck.Count);
            deck[i] = deck[randomIndex];
            deck[randomIndex] = temp;
        }
    }

    private void AssignGoalkeepersToSlots()
    {
        if (selectedGks == null || selectedGks.Count < 4)
        {
            int goalkeeperCount = selectedGks != null ? selectedGks.Count : 0;
            Debug.LogError($"Cannot deal goalkeepers. Need 4 filtered GKs, found {goalkeeperCount}.");
            return;
        }

        if (currentSettings is not TutorialDraftSettings) ShuffleGKDeck(selectedGks);
        List<Goalkeeper> homeGoalkeepers = GetGoalkeeperDealOrder(selectedGks.Take(2)).ToList();
        List<Goalkeeper> awayGoalkeepers = GetGoalkeeperDealOrder(selectedGks.Skip(2).Take(2)).ToList();

        AssignGoalkeeperToSlot(homeGoalkeepers[0], "Home-1");
        AssignGoalkeeperToSlot(homeGoalkeepers[1], "Home-12");
        AssignGoalkeeperToSlot(awayGoalkeepers[0], "Away-1");
        AssignGoalkeeperToSlot(awayGoalkeepers[1], "Away-12");

        foreach (Goalkeeper goalkeeper in homeGoalkeepers.Concat(awayGoalkeepers))
        {
            selectedGks.Remove(goalkeeper);
        }
    }

    private bool IsInternationalDraftMode()
    {
        if (currentSettings == null)
        {
            return false;
        }

        return string.Equals(currentSettings.matchType, MatchTypeInternational, System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(currentSettings.draft, DraftInternational, System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(currentSettings.gkDraft, DraftInternational, System.StringComparison.OrdinalIgnoreCase);
    }

    private void PrepopulateInternationalRosters()
    {
        draftPool = new List<Player>();
        selectedDeck = new List<Player>();
        selectedGks = new List<Goalkeeper>();
        currentBatchNumber = 0;
        totalBatchCount = 0;
        currentBatchSize = 0;
        cardsAssignedThisRound = 0;
        currentTeamTurn = string.Empty;
        firstBatchStarter = string.Empty;
        currentBatchStarter = string.Empty;

        if (draftPanel != null)
        {
            draftPanel.SetActive(false);
        }

        PrepopulateInternationalTeamRoster("Home", currentSettings.homeTeamName, homeTeamPanel);
        PrepopulateInternationalTeamRoster("Away", currentSettings.awayTeamName, awayTeamPanel);
        RefreshRosterAverages();

        DraftUIManager uiManager = GetDraftUIManager();
        if (uiManager != null)
        {
            uiManager.CheckIfDraftIsComplete();
        }

        Debug.Log($"International rosters prepopulated for {currentSettings.homeTeamName} vs {currentSettings.awayTeamName}.");
    }

    private void PrepopulateInternationalTeamRoster(string rosterPrefix, string teamName, GameObject teamPanel)
    {
        if (teamPanel == null)
        {
            Debug.LogError($"Cannot prepopulate {rosterPrefix} international roster because the team panel is missing.");
            return;
        }

        List<Goalkeeper> goalkeepers = allGks
            .Where(goalkeeper => IsWorldCupTeamMember(goalkeeper.Type, goalkeeper.Country, teamName))
            .ToList();
        List<Goalkeeper> orderedGoalkeepers = GetGoalkeeperDealOrder(goalkeepers);
        if (orderedGoalkeepers.Count != 2)
        {
            Debug.LogWarning($"{teamName} should have exactly two World Cup goalkeepers, found {orderedGoalkeepers.Count}.");
        }

        if (orderedGoalkeepers.Count > 0)
        {
            AssignGoalkeeperToSlot(orderedGoalkeepers[0], $"{rosterPrefix}-1");
        }

        if (orderedGoalkeepers.Count > 1)
        {
            AssignGoalkeeperToSlot(orderedGoalkeepers[1], $"{rosterPrefix}-12");
        }

        List<Player> outfielders = allPlayers
            .Where(player => IsWorldCupTeamMember(player.Type, player.Country, teamName))
            .OrderBy(player => player.SquadNumber <= 0)
            .ThenBy(player => player.SquadNumber <= 0 ? int.MaxValue : player.SquadNumber)
            .ThenBy(player => player.Name)
            .ToList();
        AssignInternationalOutfieldersToSlots(outfielders, rosterPrefix, teamPanel);
    }

    private bool IsWorldCupTeamMember(string type, string nationality, string teamName)
    {
        return string.Equals(type?.Trim(), WorldCupPlayerType, System.StringComparison.OrdinalIgnoreCase)
            && string.Equals(nationality?.Trim(), teamName?.Trim(), System.StringComparison.OrdinalIgnoreCase);
    }

    private void AssignInternationalOutfieldersToSlots(List<Player> outfielders, string rosterPrefix, GameObject teamPanel)
    {
        HashSet<int> assignedJerseyNumbers = new();
        HashSet<Player> assignedPlayers = new();
        List<int> freeOutfieldJerseyNumbers = GetFreeOutfieldJerseyNumbers(teamPanel);

        foreach (Player player in outfielders.Where(player => IsValidOutfieldJerseyNumber(player.SquadNumber)))
        {
            if (assignedJerseyNumbers.Contains(player.SquadNumber) || !freeOutfieldJerseyNumbers.Contains(player.SquadNumber))
            {
                Debug.LogWarning($"{player.Name} has duplicate or unavailable sqno {player.SquadNumber}; assigning a free outfield number instead.");
                continue;
            }

            if (AssignPlayerToSlot(player, $"{rosterPrefix}-{player.SquadNumber}"))
            {
                assignedJerseyNumbers.Add(player.SquadNumber);
                assignedPlayers.Add(player);
                freeOutfieldJerseyNumbers.Remove(player.SquadNumber);
            }
        }

        foreach (Player player in outfielders.Where(player => !assignedPlayers.Contains(player)))
        {
            if (freeOutfieldJerseyNumbers.Count == 0)
            {
                Debug.LogWarning($"No free outfield jersey number remains for {player.Name}.");
                return;
            }

            int jerseyNumber = freeOutfieldJerseyNumbers[0];
            if (AssignPlayerToSlot(player, $"{rosterPrefix}-{jerseyNumber}"))
            {
                freeOutfieldJerseyNumbers.RemoveAt(0);
            }
        }
    }

    private List<int> GetFreeOutfieldJerseyNumbers(GameObject teamPanel)
    {
        List<int> jerseyNumbers = new();
        foreach (Transform child in teamPanel.transform)
        {
            PlayerSlotDropHandler slot = child.GetComponent<PlayerSlotDropHandler>();
            if (slot == null || slot.IsGoalkeeperRosterSlot())
            {
                continue;
            }

            int jerseyNumber = slot.GetJerseyNumber();
            if (IsValidOutfieldJerseyNumber(jerseyNumber))
            {
                jerseyNumbers.Add(jerseyNumber);
            }
        }

        jerseyNumbers.Sort();
        return jerseyNumbers;
    }

    private bool IsValidOutfieldJerseyNumber(int jerseyNumber)
    {
        return jerseyNumber >= 2 && jerseyNumber <= squadSize && jerseyNumber != 12;
    }

    private bool AssignPlayerToSlot(Player player, string slotName)
    {
        GameObject slot = GameObject.Find(slotName);
        if (slot == null)
        {
            Debug.LogError($"Slot {slotName} not found!");
            return false;
        }

        PlayerSlotDropHandler slotHandler = slot.GetComponent<PlayerSlotDropHandler>();
        if (slotHandler == null)
        {
            return false;
        }

        slotHandler.UpdatePlayerSlot(player);
        return true;
    }

    internal static List<Goalkeeper> GetGoalkeeperDealOrder(IEnumerable<Goalkeeper> goalkeepers)
    {
        return goalkeepers
            .OrderByDescending(gk => gk.Saving)
            .ThenByDescending(gk => gk.Handling)
            .ThenByDescending(gk => gk.Pace)
            .ThenByDescending(gk => gk.Aerial)
            .ThenByDescending(gk => gk.Name)
            .ToList();
    }

    // Helper method to assign goalkeeper to the correct slot
    private void AssignGoalkeeperToSlot(Goalkeeper gk, string slotName)
    {
        GameObject slot = GameObject.Find(slotName);
        if (slot == null)
        {
            Debug.LogError($"Slot {slotName} not found!");
            return;
        }

        PlayerSlotDropHandler slotHandler = slot.GetComponent<PlayerSlotDropHandler>();
        if (slotHandler != null)
        {
            slotHandler.UpdateGoalkeeperSlot(gk);
        }
    }

    // Simulate the coin flip
    private void PerformCoinFlip()
    // TODO: Replace this hidden random draw with a visual pre-draft flow that follows normal football procedure:
    // show the coin toss, let the winner choose kick-off or sides, and make the "who picks first" outcome explicit in the UI.
    {
        // The coin flip determines who gets first pick in batch 1.
        // Later 4-card batches alternate the starting side automatically.
        int coinFlip = Random.Range(0, 2);  // 0 = Tails (Away), 1 = Heads (Home)

        if (coinFlip == 1)
        {
            Debug.Log("Coin flip result: Heads, Home team picks first.");
            currentTeamTurn = "Home";
        }
        else
        {
            Debug.Log("Coin flip result: Tails, Away team picks first.");
            currentTeamTurn = "Away";
        }
        // Initialize first-round team based on the coin flip result
        isHomeFirstInNextRound = currentTeamTurn == "Home";
        firstBatchStarter = currentTeamTurn;
        currentBatchStarter = currentTeamTurn;
    }

    public void DisplayDraftCards(List<Player> playersToShow)
    {
        foreach (Player player in playersToShow)
        {
            GameObject playerCard = Instantiate(playerCardPrefab, draftPanel.transform);
            PlayerCard cardScript = playerCard.GetComponent<PlayerCard>();
            cardScript.UpdatePlayerCard(player);
        }
    }

    public bool CanCompleteRegularDraftWithConfiguredProfile()
    {
        return !IsRandomPicking && string.IsNullOrEmpty(GetRegularDraftAutomationBlockReason());
    }

    public bool CanCompleteRegularDraftWithGreedyProfile()
    {
        return CanCompleteRegularDraftWithConfiguredProfile();
    }

    public void CompleteRegularDraftWithConfiguredProfile()
    {
        string blockReason = GetRegularDraftAutomationBlockReason();
        if (!string.IsNullOrEmpty(blockReason))
        {
            Debug.LogWarning($"Regular draft automation skipped: {blockReason}");
            return;
        }

        int remainingOutfieldSlots =
            CountEmptyOutfieldSlots(homeTeamPanel.transform) +
            CountEmptyOutfieldSlots(awayTeamPanel.transform);
        int picksMade = 0;

        while (remainingOutfieldSlots > 0 && !IsDraftComplete())
        {
            if (!TryCompleteRegularDraftPick())
            {
                break;
            }

            picksMade++;
            remainingOutfieldSlots--;
        }

        PerformRegularDraftPostDraftAssortment();

        DraftUIManager uiManager = GetDraftUIManager();
        if (uiManager != null)
        {
            uiManager.CheckIfDraftIsComplete();
        }

        Debug.Log($"Regular draft automation completed {picksMade} picks.");
    }

    public void CompleteRegularDraftWithGreedyProfile()
    {
        CompleteRegularDraftWithConfiguredProfile();
    }

    private string GetRegularDraftAutomationBlockReason()
    {
        if (currentSettings is TutorialDraftSettings) return "guided tutorial in progress.";
        if (IsDraftOrderPending) return "managers are rolling for first draft pick.";
        if (SceneManager.GetActiveScene().name != DraftSceneName)
        {
            return "active scene is not Draft.unity.";
        }

        if (isFreeDraftScene)
        {
            return "FreeDraft flow is active.";
        }

        if (currentSettings == null)
        {
            return "game settings are not loaded.";
        }

        if (!string.Equals(currentSettings.draft, DraftRegular, System.StringComparison.OrdinalIgnoreCase))
        {
            return $"outfielder draft mode is '{currentSettings.draft}'.";
        }

        if (IsInternationalDraftMode())
        {
            return "International draft mode is active.";
        }

        if (IsArcadeDraftMode())
        {
            return "Arcade draft mode is active.";
        }

        if (homeTeamPanel == null || awayTeamPanel == null || draftPanel == null)
        {
            return "draft panels are not assigned.";
        }

        if (IsDraftComplete())
        {
            return "draft is already complete.";
        }

        if (IsSinglePlayerRegularDraftMode())
        {
            return "Single Player regular draft only automates the Away opponent turns.";
        }

        if (CountEmptyOutfieldSlots(homeTeamPanel.transform) + CountEmptyOutfieldSlots(awayTeamPanel.transform) == 0)
        {
            return "all outfield roster slots are already full.";
        }

        return string.Empty;
    }

    private bool IsSinglePlayerRegularDraftMode()
    {
        return currentSettings != null
            && string.Equals(currentSettings.gameMode, ApplicationManager.SinglePlayerGameMode, System.StringComparison.OrdinalIgnoreCase)
            && string.Equals(currentSettings.draft, DraftRegular, System.StringComparison.OrdinalIgnoreCase)
            && !IsInternationalDraftMode()
            && !IsArcadeDraftMode()
            && !isFreeDraftScene;
    }

    private bool IsSinglePlayerCpuDraftTurn()
    {
        return !IsDraftOrderPending && IsSinglePlayerRegularDraftMode()
            && IsCurrentDraftTeamCpuControlled()
            && !IsDraftComplete();
    }

    private void TryAutoPickSinglePlayerAwayTurns()
    {
        if (isResolvingSinglePlayerCpuDraftTurn)
        {
            return;
        }

        if (!IsSinglePlayerCpuDraftTurn())
        {
            return;
        }

        if (singlePlayerCpuDraftCoroutine == null)
        {
            singlePlayerCpuDraftCoroutine = StartCoroutine(ResolveSinglePlayerAwayDraftTurns());
        }
    }

    private bool IsCurrentDraftTeamCpuControlled()
    {
        string roomPersona = string.Equals(currentTeamTurn, "Away", System.StringComparison.OrdinalIgnoreCase)
            ? currentSettings?.awayRoomPersona
            : currentSettings?.homeRoomPersona;

        return AIManager.IsCodexTacticianPersonaName(roomPersona)
            || string.Equals(roomPersona, "Random", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(roomPersona, "1 step", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(roomPersona, "1step", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(roomPersona, "one step", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(roomPersona, "OneStep", System.StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrWhiteSpace(roomPersona)
                && roomPersona.StartsWith("1 step ", System.StringComparison.OrdinalIgnoreCase));
    }

    private IEnumerator ResolveSinglePlayerAwayDraftTurns()
    {
        isResolvingSinglePlayerCpuDraftTurn = true;

        while (IsSinglePlayerCpuDraftTurn())
        {
            if (GetVisibleRegularDraftCards().Count > 1)
            {
                yield return new WaitForSeconds(2f);
            }

            if (!IsSinglePlayerCpuDraftTurn() || !TryCompleteRegularDraftPick())
            {
                break;
            }
        }

        isResolvingSinglePlayerCpuDraftTurn = false;
        singlePlayerCpuDraftCoroutine = null;
    }

    internal bool TryTutorialPick(PlayerCard card, PlayerSlotDropHandler target = null)
    {
        if (currentSettings is not TutorialDraftSettings lesson || IsDraftOrderPending ||
            currentTeamTurn != "Home" || !lesson.Accepts(card)) return false;
        // Quick picks have no drop target.
        if (target == null && lesson.RequiresDrag) return false;
        var slot = homeTeamPanel.transform.Find($"Home-{lesson.Shirt}")?.GetComponent<PlayerSlotDropHandler>();
        if (slot == null || (target != null && target != slot)) return false;
        AssignTutorialCard(card, slot);
        return true;
    }

    private void AssignTutorialCard(PlayerCard card, PlayerSlotDropHandler slot)
    {
        slot.UpdateSlot(card);
        Destroy(card.gameObject);
        CardAssignedToSlot(card);
    }

    public void AdvanceTutorialOpponent()
    {
        if (currentSettings is not TutorialDraftSettings lesson || IsDraftOrderPending || !lesson.CpuTurn) return;
        var card = GetVisibleRegularDraftCards().Single(c => c.assignedPlayer.Name == lesson.Expected);
        var slot = awayTeamPanel.transform.Find($"Away-{lesson.Shirt}").GetComponent<PlayerSlotDropHandler>();
        AssignTutorialCard(card, slot);
    }

    private bool TryCompleteRegularDraftPick()
    {
        List<PlayerCard> visibleCards = GetVisibleRegularDraftCards();
        if (visibleCards.Count == 0)
        {
            Debug.LogWarning("Regular draft automation stopped: no visible draft cards were available.");
            return false;
        }

        AIManager aiManager = FindAnyObjectByType<AIManager>();
        if (aiManager == null)
        {
            Debug.LogWarning("Regular draft automation stopped: AIManager was not found.");
            return false;
        }

        string actingTeam = currentTeamTurn;
        DraftDecisions.DraftContext draftContext = CreateRegularDraftContext(visibleCards, actingTeam);
        AIManager.Persona activePersona = aiManager.ResolveDraftPersona(currentSettings, actingTeam);
        DraftDecisions.DraftAction decision = aiManager.GetDraftDecision(currentSettings, draftContext);
        if (!decision.IsValid)
        {
            Debug.LogWarning("Regular draft automation stopped: no valid decision could be made.");
            return false;
        }

        PlayerCard selectedCard = FindVisibleRegularDraftCard(visibleCards, decision.SelectedPlayer);
        if (selectedCard == null)
        {
            Debug.LogWarning($"Regular draft automation stopped: selected card for {decision.SelectedPlayer.Name} was not visible.");
            return false;
        }

        PlayerSlotDropHandler targetSlot = FindNextAvailableOutfieldSlot(decision.RosterPanelName, 0);
        if (targetSlot == null)
        {
            Debug.LogWarning($"Regular draft automation stopped: no outfield slot was available in {decision.RosterPanelName}.");
            return false;
        }

        Debug.Log(aiManager.DescribeDraftDecision(currentSettings, draftContext, decision.SelectedPlayer));
        targetSlot.UpdateSlot(selectedCard);

        if (activePersona == AIManager.Persona.Sophisticated)
        {
            ArrangeSophisticatedRoster(actingTeam);
            Debug.Log($"Sophisticated projected starters after selecting {decision.SelectedPlayer.Name}: {DraftDecisions.DescribeSophisticatedStarterAssignments(GetOutfieldRosterPlayers(actingTeam))}");
            Debug.Log(DraftDecisions.DescribeSophisticatedFormationDecision(GetOutfieldRosterPlayers(actingTeam)));
        }

        CardAssignedToSlot(selectedCard);
        if (selectedCard != null)
        {
            selectedCard.gameObject.SetActive(false);
            Destroy(selectedCard.gameObject);
        }

        return true;
    }

    private DraftDecisions.DraftContext CreateRegularDraftContext(List<PlayerCard> visibleCards, string actingTeam)
    {
        return new DraftDecisions.DraftContext(
            visibleCards.Select(card => card.assignedPlayer),
            GetOutfieldRosterPlayers(actingTeam),
            actingTeam,
            currentBatchNumber,
            totalBatchCount,
            GetRemainingSelectionsInCurrentBatch(),
            draftPool != null ? draftPool.Count : 0)
        {
            RivalPlayers = GetOutfieldRosterPlayers(actingTeam == "Away" ? "Home" : "Away")
        };
    }

    private void ArrangeSophisticatedRoster(string team, List<DraftDecisions.StarterAssignment> plan = null)
    {
        GameObject rosterPanel = GetRosterPanel(team);
        if (rosterPanel == null)
        {
            Debug.LogWarning($"Sophisticated roster arrangement skipped: roster panel for {team} was not found.");
            return;
        }

        List<RosterPlayerSlot> rosterSlots = GetOutfieldRosterPlayerSlots(rosterPanel);
        List<Player> rosterPlayers = rosterSlots.Select(slot => slot.Player).ToList();
        // Partial projections must not clear/move unrelated roster rows after
        // the first pick. Arrange a complete outfield XI, then refine it.
        if (rosterPlayers.Count < 10) return;
        List<DraftDecisions.StarterAssignment> starterAssignments = plan
            ?? (AIManager.DraftsLikeCarletto(currentSettings, team) ? DraftDecisions.BuildCarlettoStarters(rosterPlayers)
                : DraftDecisions.BuildSophisticatedStarterAssignments(rosterPlayers));
        HashSet<Player> starterPlayers = new(starterAssignments.Select(assignment => assignment.Player));
        Queue<Player> benchPlayers = new(rosterSlots
            .Where(slot => !starterPlayers.Contains(slot.Player))
            .OrderBy(slot => slot.JerseyNumber)
            .Select(slot => slot.Player));

        foreach (Transform child in rosterPanel.transform)
        {
            PlayerSlotDropHandler slot = child.GetComponent<PlayerSlotDropHandler>();
            if (slot == null || slot.IsGoalkeeperRosterSlot())
            {
                continue;
            }

            int jerseyNumber = slot.GetJerseyNumber();
            DraftDecisions.StarterAssignment starterAssignment = starterAssignments
                .FirstOrDefault(assignment => assignment.JerseyNumber == jerseyNumber);
            if (starterAssignment != null)
            {
                slot.UpdatePlayerSlot(starterAssignment.Player);
                continue;
            }

            if (jerseyNumber > 11 && benchPlayers.Count > 0)
            {
                slot.UpdatePlayerSlot(benchPlayers.Dequeue());
                continue;
            }

            if (slot.IsSlotPopulated())
            {
                slot.ClearSlot();
            }
        }
    }

    private void PerformSophisticatedPostDraftGoalkeeperReview()
    {
        if (postDraftGoalkeeperReviewComplete || !IsDraftComplete())
        {
            return;
        }

        ReviewSophisticatedGoalkeeperStarter("Home");
        ReviewSophisticatedGoalkeeperStarter("Away");
        postDraftGoalkeeperReviewComplete = true;
        RefreshRosterAverages();
    }

    private void PerformRegularDraftPostDraftAssortment()
    {
        if (postDraftGoalkeeperReviewComplete || !IsDraftComplete() || isFreeDraftScene)
        {
            return;
        }

        ArrangeSophisticatedRoster("Home");
        ArrangeSophisticatedRoster("Away");
        Debug.Log($"Post-draft starter arrangement for Home: {DraftDecisions.DescribeSophisticatedStarterAssignments(GetOutfieldRosterPlayers("Home"))}");
        Debug.Log(DraftDecisions.DescribeSophisticatedFormationDecision(GetOutfieldRosterPlayers("Home")));
        Debug.Log($"Post-draft starter arrangement for Away: {DraftDecisions.DescribeSophisticatedStarterAssignments(GetOutfieldRosterPlayers("Away"))}");
        Debug.Log(DraftDecisions.DescribeSophisticatedFormationDecision(GetOutfieldRosterPlayers("Away")));

        ReviewSophisticatedGoalkeeperStarter("Home", false);
        ReviewSophisticatedGoalkeeperStarter("Away", false);
        postDraftGoalkeeperReviewComplete = true;
        RefreshRosterAverages();
    }

    private void ReviewSophisticatedGoalkeeperStarter(string team)
    {
        ReviewSophisticatedGoalkeeperStarter(team, true);
    }

    private void ReviewSophisticatedGoalkeeperStarter(string team, bool requireSophisticatedPersona)
    {
        if (requireSophisticatedPersona && !IsSophisticatedDraftTeam(team))
        {
            Debug.Log($"Sophisticated GK review skipped for {team}: draft persona is not Sophisticated.");
            return;
        }

        string opponentTeam = string.Equals(team, "Away", System.StringComparison.OrdinalIgnoreCase) ? "Home" : "Away";
        List<Player> ownStarters = GetStartingOutfieldPlayers(team);
        List<Player> opponentStarters = GetStartingOutfieldPlayers(opponentTeam);
        if (ownStarters.Count < 4 || opponentStarters.Count < 4)
        {
            Debug.Log($"Sophisticated GK review skipped for {team}: not enough starters to compare headers (own={ownStarters.Count}, opponent={opponentStarters.Count}).");
            return;
        }

        PlayerSlotDropHandler starterSlot = FindGoalkeeperSlot(team, 1);
        PlayerSlotDropHandler benchSlot = FindGoalkeeperSlot(team, 12);
        Goalkeeper starterGoalkeeper = FindGoalkeeperInSlot(starterSlot);
        Goalkeeper benchGoalkeeper = FindGoalkeeperInSlot(benchSlot);
        if (starterGoalkeeper == null || benchGoalkeeper == null)
        {
            Debug.Log($"Sophisticated GK review skipped for {team}: starter or bench goalkeeper was missing.");
            return;
        }

        float ownTopFourHeading = GetTopHeadingAverage(ownStarters, 4);
        float opponentTopFourHeading = GetTopHeadingAverage(opponentStarters, 4);
        float headingGap = opponentTopFourHeading - ownTopFourHeading;
        int savingDrop = starterGoalkeeper.Saving - benchGoalkeeper.Saving;
        int handlingGain = benchGoalkeeper.Handling - starterGoalkeeper.Handling;
        bool aerialMismatch = headingGap >= 2f;
        bool benchHandlingHelps = handlingGain > 0;
        bool savingDropAcceptable = savingDrop < 2;
        bool shouldSwap = aerialMismatch && benchHandlingHelps && savingDropAcceptable;

        Debug.Log(
            $"Sophisticated GK review for {team}: ownTop4StarterHeading={ownTopFourHeading:0.0} " +
            $"opponentTop4StarterHeading={opponentTopFourHeading:0.0} headingGap={headingGap:0.0}; " +
            $"starterGK={starterGoalkeeper.Name}[Sv{starterGoalkeeper.Saving} Han{starterGoalkeeper.Handling}] " +
            $"benchGK={benchGoalkeeper.Name}[Sv{benchGoalkeeper.Saving} Han{benchGoalkeeper.Handling}] " +
            $"savingDrop={savingDrop} handlingGain={handlingGain}; " +
            $"decision={(shouldSwap ? "swap bench GK into slot 1" : "keep current starter GK")} " +
            $"because aerialMismatch={aerialMismatch}, benchHandlingHelps={benchHandlingHelps}, savingDropAcceptable={savingDropAcceptable}.");

        if (!shouldSwap)
        {
            return;
        }

        starterSlot.UpdateGoalkeeperSlot(benchGoalkeeper);
        benchSlot.UpdateGoalkeeperSlot(starterGoalkeeper);
    }

    private bool IsSophisticatedDraftTeam(string team)
    {
        AIManager aiManager = FindAnyObjectByType<AIManager>();
        if (aiManager != null)
        {
            return aiManager.ResolveDraftPersona(currentSettings, team) == AIManager.Persona.Sophisticated;
        }

        string personaName = string.Equals(team, "Away", System.StringComparison.OrdinalIgnoreCase)
            ? currentSettings?.awayDraftPersona
            : currentSettings?.homeDraftPersona;
        if (string.IsNullOrWhiteSpace(personaName))
        {
            personaName = currentSettings?.defaultDraftPersona;
        }

        return string.Equals(personaName, "Sophisticated", System.StringComparison.OrdinalIgnoreCase);
    }

    private List<Player> GetStartingOutfieldPlayers(string team)
    {
        GameObject rosterPanel = GetRosterPanel(team);
        return GetOutfieldRosterPlayerSlots(rosterPanel)
            .Where(slot => slot.JerseyNumber >= 2 && slot.JerseyNumber <= 11)
            .OrderBy(slot => slot.JerseyNumber)
            .Select(slot => slot.Player)
            .ToList();
    }

    private static float GetTopHeadingAverage(IEnumerable<Player> players, int count)
    {
        List<Player> topHeaders = (players ?? Enumerable.Empty<Player>())
            .Where(player => player != null)
            .OrderByDescending(player => player.Heading)
            .ThenBy(player => player.Name)
            .Take(count)
            .ToList();

        return topHeaders.Count == 0 ? 0f : (float)topHeaders.Average(player => player.Heading);
    }

    private void SetSavingHighlights(bool visible)
    {
        homeTeamPanel.transform.parent.Find("TutorialSavingHighlight").gameObject.SetActive(visible);
        awayTeamPanel.transform.parent.Find("TutorialSavingHighlight").gameObject.SetActive(visible);
    }

    private PlayerSlotDropHandler FindGoalkeeperSlot(string team, int jerseyNumber)
    {
        GameObject rosterPanel = GetRosterPanel(team);
        if (rosterPanel == null)
        {
            return null;
        }

        foreach (Transform child in rosterPanel.transform)
        {
            PlayerSlotDropHandler slot = child.GetComponent<PlayerSlotDropHandler>();
            if (slot != null && slot.IsGoalkeeperRosterSlot() && slot.GetJerseyNumber() == jerseyNumber)
            {
                return slot;
            }
        }

        return null;
    }

    private Goalkeeper FindGoalkeeperInSlot(PlayerSlotDropHandler slot)
    {
        string goalkeeperName = GetPlayerNameFromSlot(slot);
        if (string.IsNullOrWhiteSpace(goalkeeperName) || allGks == null)
        {
            return null;
        }

        return allGks.FirstOrDefault(goalkeeper => string.Equals(goalkeeper.Name, goalkeeperName, System.StringComparison.Ordinal));
    }

    private List<Player> GetOutfieldRosterPlayers(string team)
    {
        GameObject rosterPanel = GetRosterPanel(team);
        if (rosterPanel == null)
        {
            return new List<Player>();
        }

        return GetOutfieldRosterPlayerSlots(rosterPanel)
            .Select(slot => slot.Player)
            .ToList();
    }

    private List<RosterPlayerSlot> GetOutfieldRosterPlayerSlots(GameObject rosterPanel)
    {
        List<RosterPlayerSlot> rosterPlayers = new();
        if (rosterPanel == null)
        {
            return rosterPlayers;
        }

        foreach (Transform child in rosterPanel.transform)
        {
            PlayerSlotDropHandler slot = child.GetComponent<PlayerSlotDropHandler>();
            if (slot == null || slot.IsGoalkeeperRosterSlot() || !slot.IsSlotPopulated())
            {
                continue;
            }

            Player player = FindOutfieldPlayerInSlot(slot);
            if (player != null)
            {
                rosterPlayers.Add(new RosterPlayerSlot(slot, player, slot.GetJerseyNumber()));
            }
        }

        return rosterPlayers;
    }

    private Player FindOutfieldPlayerInSlot(PlayerSlotDropHandler slot)
    {
        string playerName = GetPlayerNameFromSlot(slot);
        if (string.IsNullOrWhiteSpace(playerName) || allPlayers == null)
        {
            return null;
        }

        return allPlayers.FirstOrDefault(player => string.Equals(player.Name, playerName, System.StringComparison.Ordinal));
    }

    private string GetPlayerNameFromSlot(PlayerSlotDropHandler slot)
    {
        Transform contentWrapper = slot != null ? slot.transform.Find("ContentWrapper") : null;
        TMP_Text playerNameText = contentWrapper != null ? contentWrapper.Find("PlayerNameInSlot")?.GetComponent<TMP_Text>() : null;
        return playerNameText != null ? playerNameText.text.Trim() : string.Empty;
    }

    private GameObject GetRosterPanel(string team)
    {
        return string.Equals(team, "Away", System.StringComparison.OrdinalIgnoreCase)
            ? awayTeamPanel
            : homeTeamPanel;
    }

    private sealed class RosterPlayerSlot
    {
        public RosterPlayerSlot(PlayerSlotDropHandler slot, Player player, int jerseyNumber)
        {
            Slot = slot;
            Player = player;
            JerseyNumber = jerseyNumber;
        }

        public PlayerSlotDropHandler Slot { get; }
        public Player Player { get; }
        public int JerseyNumber { get; }
    }

    private List<PlayerCard> GetVisibleRegularDraftCards()
    {
        List<PlayerCard> visibleCards = new();
        if (draftPanel == null)
        {
            return visibleCards;
        }

        foreach (Transform child in draftPanel.transform)
        {
            if (!child.gameObject.activeInHierarchy)
            {
                continue;
            }

            PlayerCard card = child.GetComponent<PlayerCard>();
            if (card != null && card.assignedPlayer != null)
            {
                visibleCards.Add(card);
            }
        }

        return visibleCards;
    }

    private PlayerCard FindVisibleRegularDraftCard(List<PlayerCard> visibleCards, Player selectedPlayer)
    {
        PlayerCard selectedCard = visibleCards.FirstOrDefault(card => card.assignedPlayer == selectedPlayer);
        if (selectedCard != null)
        {
            return selectedCard;
        }

        return visibleCards.FirstOrDefault(card =>
            string.Equals(card.assignedPlayer.Name, selectedPlayer.Name, System.StringComparison.Ordinal));
    }

    // Method to be called each time a card is assigned to a slot
    public void CardAssignedToSlot(PlayerCard card)
    {
        // Convert the GameObjects to Transforms and update averages
        UpdateTeamAverages(homeTeamPanel.transform, homeAveragePanel.transform);
        UpdateTeamAverages(awayTeamPanel.transform, awayAveragePanel.transform);
        // draftPool tracks the undealt outfielders that remain after the current 4-card batch.
        // This extra remove is harmless if the player was already removed during DealNewDraftCards.
        draftPool.Remove(card.assignedPlayer);
        if (currentSettings is TutorialDraftSettings lesson) lesson.Picked();
        // Increment cards assigned in this round
        cardsAssignedThisRound++;
        // Alternate the current team turn after each card assignment
        currentTeamTurn = currentTeamTurn == "Home" ? "Away" : "Home";

        // A draft round is exactly 4 face-up cards. Once all 4 are assigned:
        // - deal the next 4 cards if any remain
        // - alternate who gets first pick in the next round
        // This mirrors the tabletop rule:
        // batch 1 starter also starts batches 3, 5, 7...
        // other side starts batches 2, 4, 6, 8...
        if (cardsAssignedThisRound >= 4 && draftPool.Count()>0)
        {
            // When 4 cards have been assigned, deal new ones
            DealNewDraftCards();
            cardsAssignedThisRound = 0;  // Reset for the next round
            isHomeFirstInNextRound = !isHomeFirstInNextRound;  // Alternate which team starts
            // Set current team for the next round's first pick
            currentTeamTurn = isHomeFirstInNextRound ? "Home" : "Away";
            currentBatchStarter = currentTeamTurn;
            Debug.Log($"New round started. {currentTeamTurn} picks first.");
        }
        else if (cardsAssignedThisRound >= 4 && !IsRandomPicking)
        {
            if (currentSettings is not TutorialDraftSettings) PerformRegularDraftPostDraftAssortment();
            // Check if the draft is complete
            DraftUIManager draftUIManager = FindAnyObjectByType<DraftUIManager>();
            draftUIManager.CheckIfDraftIsComplete();  // Enable the Start Game button if the draft is complete
        }
        if (draftPool.Count == 0)
        {
            Debug.Log("No more cards to deal. Draft pool is empty.");
        }

        if (currentSettings is TutorialDraftSettings scenario && scenario.Picking)
        {
            currentTeamTurn = scenario.CpuTurn ? "Away" : "Home";
            if (cardsAssignedThisRound == 0) currentBatchStarter = currentTeamTurn;
        }

        DraftUIManager liveDraftUi = FindAnyObjectByType<DraftUIManager>();
        if (liveDraftUi != null)
        {
            liveDraftUi.RefreshDraftStateUI();
        }

        TryAutoPickSinglePlayerAwayTurns();
    }

    public string GetCurrentTeamTurn()
    {
        return currentTeamTurn;
    }

    // Validate the target panel based on the current team's turn
    public bool IsValidTeamPanel(string rosterName)
    {
        if (IsDraftOrderPending || IsRandomPicking) return false;
        if (IsCurrentFreeDraftPhaseArcade())
        {
            bool isArcadePanel = rosterName == "HomeRoster" || rosterName == "AwayRoster";
            Debug.Log($"Arcade drop in {rosterName}, isValidTeamPanel: {isArcadePanel}.");
            return isArcadePanel;
        }

        // Allow only the current team's roster as a valid drop target
        bool panelWhereACardWasDropped = (currentTeamTurn == "Home" && rosterName == "HomeRoster") ||
               (currentTeamTurn == "Away" && rosterName == "AwayRoster");
        Debug.Log($"Dropped Card in {rosterName}, isValidTeamPanel: {panelWhereACardWasDropped}.");
        return panelWhereACardWasDropped;
    }

    void DealNewDraftCards()
    {
        // During automation all four cards have been hidden. Reuse them to avoid
        // rebuilding the full card hierarchy on each batch boundary.
        var reusable = IsRandomPicking ? draftPanel.GetComponentsInChildren<PlayerCard>(true) : null;
        if (reusable == null)
        {
            foreach (Transform child in draftPanel.transform) Destroy(child.gameObject);
        }
        // If there are no more cards to deal, do nothing
        if (draftPool.Count == 0)
        {
            Debug.Log("No more cards to deal. Draft pool is empty. Should not appear.");
            return;
        }
        
        // The regular draft always reveals up to 4 cards. Near the end we deal whatever is left.
        int cardsToDeal = Mathf.Min(4, draftPool.Count);
        currentBatchNumber++;
        currentBatchSize = cardsToDeal;
        List<GameObject> dealtCards = new();

        // Deal new cards
        for (int i = 0; i < cardsToDeal; i++)
        {
            Player nextPlayer = draftPool[i];
            GameObject newCard = reusable != null && i < reusable.Length
                ? reusable[i].gameObject
                : Instantiate(playerCardPrefab, draftPanel.transform);
            PlayerCard playerCard = newCard.GetComponent<PlayerCard>();
            playerCard.UpdatePlayerCard(nextPlayer);
            if (reusable != null) newCard.SetActive(true);
            dealtCards.Add(newCard);
            // Debug.Log($"Dealt card for player: {nextPlayer.Name}");
        }

        LockRegularDraftCardPositions(dealtCards);

        // Remove the dealt cards immediately so draftPool now represents undealt cards only.
        draftPool.RemoveRange(0, cardsToDeal);

        // Reset the round
        cardsAssignedThisRound = 0;
        DraftUIManager draftUIManager = FindAnyObjectByType<DraftUIManager>();
        if (draftUIManager != null)
        {
            draftUIManager.RefreshDraftStateUI();
        }
    }

    private void LockRegularDraftCardPositions(List<GameObject> dealtCards)
    {
        if (dealtCards == null || dealtCards.Count == 0)
        {
            return;
        }

        RectTransform draftPanelRect = draftPanel != null ? draftPanel.GetComponent<RectTransform>() : null;
        if (draftPanelRect == null)
        {
            return;
        }

        Vector2 cardSize = GetRegularDraftCardSize(draftPanelRect.rect.size);
        Vector2[] cardPositions = GetRegularDraftCardPositions(cardSize);
        for (int i = 0; i < dealtCards.Count; i++)
        {
            GameObject dealtCard = dealtCards[i];
            if (dealtCard == null || !dealtCard.TryGetComponent(out LayoutElement layoutElement))
            {
                continue;
            }

            layoutElement.ignoreLayout = true;
            RectTransform cardRect = dealtCard.GetComponent<RectTransform>();
            if (cardRect == null)
            {
                continue;
            }

            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = cardSize;
            cardRect.anchoredPosition = cardPositions[Mathf.Clamp(i, 0, cardPositions.Length - 1)];
        }
    }

    private Vector2 GetRegularDraftCardSize(Vector2 panelSize)
    {
        float fittedHeight = Mathf.Max(1f, (panelSize.y - RegularDraftCardSpacing - RegularDraftPanelVerticalPadding) * 0.5f);
        float fittedWidth = fittedHeight * RegularDraftCardAspectRatio;
        return new Vector2(fittedWidth, fittedHeight);
    }

    private Vector2[] GetRegularDraftCardPositions(Vector2 cardSize)
    {
        float xOffset = (cardSize.x + RegularDraftCardSpacing) * 0.5f;
        float yOffset = (cardSize.y + RegularDraftCardSpacing) * 0.5f;
        return new[]
        {
            new Vector2(-xOffset, yOffset),
            new Vector2(xOffset, yOffset),
            new Vector2(-xOffset, -yOffset),
            new Vector2(xOffset, -yOffset)
        };
    }

    public int GetCurrentBatchNumber()
    {
        return currentBatchNumber;
    }

    public int GetTotalBatchCount()
    {
        return totalBatchCount;
    }

    public int GetRemainingSelectionsInCurrentBatch()
    {
        return Mathf.Max(0, currentBatchSize - cardsAssignedThisRound);
    }

    public string GetFirstBatchStarter()
    {
        return firstBatchStarter;
    }

    public string GetCurrentBatchStarter()
    {
        return currentBatchStarter;
    }

    public bool IsDraftComplete()
    {
        if (isFreeDraftScene)
        {
            return freeDraftPhase == FreeDraftPhase.Complete;
        }

        if (IsInternationalDraftMode())
        {
            return homeTeamPanel != null
                && awayTeamPanel != null
                && AreRostersFull();
        }

        return draftPool != null && draftPool.Count == 0 && cardsAssignedThisRound >= currentBatchSize;
    }

    public bool IsFreeDraftMode()
    {
        return isFreeDraftScene;
    }

    public bool IsArcadeDraftMode()
    {
        return IsArcadeOutfielderDraftMode() || IsArcadeGoalkeeperDraftMode();
    }

    public bool IsCurrentFreeDraftPhaseArcade()
    {
        return freeDraftPhase switch
        {
            FreeDraftPhase.Goalkeepers => IsArcadeGoalkeeperDraftMode(),
            FreeDraftPhase.Outfielders => IsArcadeOutfielderDraftMode(),
            _ => IsArcadeDraftMode()
        };
    }

    private bool IsArcadeOutfielderDraftMode()
    {
        return currentSettings != null
            && string.Equals(currentSettings.draft, DraftArcade, System.StringComparison.OrdinalIgnoreCase);
    }

    private bool IsArcadeGoalkeeperDraftMode()
    {
        return currentSettings != null
            && string.Equals(currentSettings.gkDraft, DraftArcade, System.StringComparison.OrdinalIgnoreCase);
    }

    public string GetFreeDraftPhaseName()
    {
        switch (freeDraftPhase)
        {
            case FreeDraftPhase.Goalkeepers:
                return "Goalkeepers";
            case FreeDraftPhase.Outfielders:
                return "Outfielders";
            case FreeDraftPhase.Complete:
                return "Complete";
            default:
                return "Setup";
        }
    }

    public string GetFreeDraftProgressText()
    {
        if (!isFreeDraftScene)
        {
            return string.Empty;
        }

        if (freeDraftPhase == FreeDraftPhase.Goalkeepers)
        {
            int remainingGoalkeepers = CountEmptyGoalkeeperSlots(homeTeamPanel.transform) + CountEmptyGoalkeeperSlots(awayTeamPanel.transform);
            string label = remainingGoalkeepers == 1 ? "GK pick" : "GK picks";
            return $"{remainingGoalkeepers} {label} remaining";
        }

        if (freeDraftPhase == FreeDraftPhase.Outfielders)
        {
            int remainingOutfielders = CountEmptyOutfieldSlots(homeTeamPanel.transform) + CountEmptyOutfieldSlots(awayTeamPanel.transform);
            string label = remainingOutfielders == 1 ? "outfielder pick" : "outfielder picks";
            return $"{remainingOutfielders} {label} remaining";
        }

        if (freeDraftPhase == FreeDraftPhase.Complete)
        {
            return "Both rosters are full";
        }

        return "Preparing draft pools";
    }

    public bool AssignFreeDraftCandidateToNextSlot(FreeDraftTableRowDragHandler row)
    {
        if (row == null || !isFreeDraftScene)
        {
            return false;
        }

        string rosterPanelName = currentTeamTurn == "Away" ? "AwayRoster" : "HomeRoster";
        PlayerSlotDropHandler nextSlot = row.IsGoalkeeper
            ? (IsArcadeGoalkeeperDraftMode() ? FindNextAvailableGoalkeeperSlotInAnyRoster() : FindNextAvailableGoalkeeperSlot(rosterPanelName))
            : (IsArcadeOutfielderDraftMode() ? FindNextAvailableOutfieldSlotInAnyRoster() : FindNextAvailableOutfieldSlot(rosterPanelName, 0));

        return nextSlot != null && AssignFreeDraftCandidateToSlot(row, nextSlot);
    }

    public bool AssignFreeDraftCandidateToSlot(FreeDraftTableRowDragHandler row, PlayerSlotDropHandler targetSlot)
    {
        if (row == null)
        {
            return false;
        }

        return AssignFreeDraftCandidateToSlot(row.CandidateName, row.IsGoalkeeper, targetSlot);
    }

    private bool AssignFreeDraftCandidateToSlot(string candidateName, bool isGoalkeeper, PlayerSlotDropHandler targetSlot)
    {
        if (IsDraftOrderPending || !isFreeDraftScene || targetSlot == null)
        {
            return false;
        }

        bool expectedGoalkeeper = freeDraftPhase == FreeDraftPhase.Goalkeepers;
        if (isGoalkeeper != expectedGoalkeeper)
        {
            Debug.LogWarning($"Cannot draft '{candidateName}' during {freeDraftPhase} phase.");
            return false;
        }

        string rosterName = targetSlot.transform.parent != null ? targetSlot.transform.parent.name : string.Empty;
        if (!IsValidTeamPanel(rosterName))
        {
            Debug.LogWarning($"Invalid FreeDraft drop: {rosterName} is not the active roster for {currentTeamTurn}.");
            return false;
        }

        PlayerSlotDropHandler destinationSlot = isGoalkeeper
            ? ResolveGoalkeeperDestinationSlot(targetSlot)
            : ResolveOutfielderDestinationSlot(targetSlot);

        if (destinationSlot == null)
        {
            Debug.LogWarning($"No valid destination slot found for '{candidateName}'.");
            return false;
        }

        if (isGoalkeeper)
        {
            Goalkeeper goalkeeper = selectedGks.FirstOrDefault(gk => gk.Name == candidateName);
            if (goalkeeper == null)
            {
                Debug.LogWarning($"Goalkeeper '{candidateName}' is not in the remaining FreeDraft GK pool.");
                return false;
            }

            destinationSlot.UpdateGoalkeeperSlot(goalkeeper);
            if (!IsArcadeGoalkeeperDraftMode())
            {
                selectedGks.Remove(goalkeeper);
            }
        }
        else
        {
            Player player = draftPool.FirstOrDefault(candidate => candidate.Name == candidateName);
            if (player == null)
            {
                Debug.LogWarning($"Player '{candidateName}' is not in the remaining FreeDraft outfielder pool.");
                return false;
            }

            destinationSlot.UpdatePlayerSlot(player);
            if (!IsArcadeOutfielderDraftMode())
            {
                draftPool.Remove(player);
            }
        }

        CompleteFreeDraftPick();
        return true;
    }

    public void RefreshRosterAverages()
    {
        UpdateTeamAverages(homeTeamPanel.transform, homeAveragePanel.transform);
        UpdateTeamAverages(awayTeamPanel.transform, awayAveragePanel.transform);
    }

    public bool ReturnRosterSlotToPool(PlayerSlotDropHandler slot)
    {
        if (slot == null || !slot.IsSlotPopulated())
        {
            return false;
        }

        bool slotCanReturn = slot.IsGoalkeeperRosterSlot()
            ? IsArcadeGoalkeeperDraftMode()
            : IsArcadeOutfielderDraftMode();
        if (!slotCanReturn)
        {
            return false;
        }

        slot.ClearSlot();
        RefreshRosterAverages();
        RefreshDraftUI();
        return true;
    }

    private void CreateFreeDraftPools()
    {
        selectedGks = allGks
            .Where(IsGoalkeeperAllowedBySettings)
            .OrderByDescending(gk => gk.Saving)
            .ThenByDescending(gk => gk.Handling)
            .ThenByDescending(gk => gk.Pace)
            .ThenByDescending(gk => gk.Aerial)
            .ThenByDescending(gk => gk.Name)
            .ToList();

        selectedDeck = allPlayers
            .Where(IsOutfielderAllowedBySettings)
            .OrderByDescending(GetOutfielderTotal)
            .ThenByDescending(player => player.Shooting)
            .ThenByDescending(player => player.Pace)
            .ThenByDescending(player => player.Dribbling)
            .ThenByDescending(player => player.Tackling)
            .ThenByDescending(player => player.Name)
            .ToList();

        draftPool = new List<Player>(selectedDeck);
        Debug.Log($"FreeDraft pools built. GKs: {selectedGks.Count}, Outfielders: {draftPool.Count}");
    }

    private int GetOutfielderTotal(Player player)
    {
        return player.Shooting + player.Dribbling + player.Pace + player.Tackling + player.Heading;
    }

    private void BindFreeDraftTable()
    {
        Transform tableRoot = draftPanel != null ? draftPanel.transform.Find("FreeDraftTable") : null;
        freeDraftContent = tableRoot != null ? tableRoot.Find("ScrollView/Viewport/Content") : null;
        freeDraftPreviewRow = freeDraftContent != null ? freeDraftContent.Find("PreviewRow") : null;
        Transform titleTransform = tableRoot != null ? tableRoot.Find("TableTitle") : null;
        freeDraftTitleText = titleTransform != null ? titleTransform.GetComponent<TMP_Text>() : null;
        Transform headerRow = tableRoot != null ? tableRoot.Find("HeaderRow") : null;
        Transform filterRow = tableRoot != null ? tableRoot.Find("FilterRow") : null;

        if (freeDraftPreviewRow == null)
        {
            Debug.LogError("FreeDraft table PreviewRow was not found. The table must be authored in FreeDraft.unity.");
            return;
        }

        freeDraftPreviewRow.gameObject.SetActive(false);
        BindFreeDraftPoolDropHandler(tableRoot);
        BindFreeDraftHeaderControls(headerRow);
        BindFreeDraftFilterControls(filterRow);
        ClearFreeDraftRows();
    }

    private void BindFreeDraftPoolDropHandler(Transform tableRoot)
    {
        if (tableRoot == null)
        {
            return;
        }

        FreeDraftPoolDropHandler poolDropHandler = tableRoot.GetComponent<FreeDraftPoolDropHandler>();
        if (poolDropHandler == null)
        {
            poolDropHandler = tableRoot.gameObject.AddComponent<FreeDraftPoolDropHandler>();
        }

        poolDropHandler.Configure(this);
    }

    private void BindFreeDraftHeaderControls(Transform headerRow)
    {
        if (headerRow == null)
        {
            Debug.LogError("FreeDraft HeaderRow was not found. The table must be authored in FreeDraft.unity.");
            return;
        }

        BindFreeDraftHeaderButton(headerRow, "NameHeader", "name");
        BindFreeDraftHeaderButton(headerRow, "NatHeader", "nationality");
        BindFreeDraftHeaderButton(headerRow, "PaceHeader", "pace");
        BindFreeDraftHeaderButton(headerRow, "DrHeader", "dribbling");
        BindFreeDraftHeaderButton(headerRow, "H/AHeader", "headingAerial");
        BindFreeDraftHeaderButton(headerRow, "HPHeader", "highPass");
        BindFreeDraftHeaderButton(headerRow, "ResHeader", "resilience");
        BindFreeDraftHeaderButton(headerRow, "Sh/SvHeader", "shootingSaving");
        BindFreeDraftHeaderButton(headerRow, "Tac/HanHeader", "tacklingHandling");
    }

    private void BindFreeDraftHeaderButton(Transform headerRow, string headerName, string columnKey)
    {
        Transform header = FindDirectChildByName(headerRow, headerName);
        if (header == null)
        {
            Debug.LogWarning($"FreeDraft header '{headerName}' was not found.");
            return;
        }

        Button button = header.GetComponent<Button>();
        if (button == null)
        {
            button = header.gameObject.AddComponent<Button>();
        }

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => ToggleFreeDraftSort(columnKey));
    }

    private void BindFreeDraftFilterControls(Transform filterRow)
    {
        if (filterRow == null)
        {
            Debug.LogError("FreeDraft FilterRow was not found. The table must be authored in FreeDraft.unity.");
            return;
        }

        freeDraftFilterFields.Clear();
        BindFreeDraftFilterField(filterRow, "NameFilter", "name", false);
        BindFreeDraftFilterField(filterRow, "NatFilter", "nationality", false);
        BindFreeDraftFilterField(filterRow, "PaceFilter", "pace", true);
        BindFreeDraftFilterField(filterRow, "DrFilter", "dribbling", true);
        BindFreeDraftFilterField(filterRow, "H/AFilter", "headingAerial", true);
        BindFreeDraftFilterField(filterRow, "HPFilter", "highPass", true);
        BindFreeDraftFilterField(filterRow, "ResFilter", "resilience", true);
        BindFreeDraftFilterField(filterRow, "Sh/SvFilter", "shootingSaving", true);
        BindFreeDraftFilterField(filterRow, "Tac/HanFilter", "tacklingHandling", true);
    }

    private void BindFreeDraftFilterField(Transform filterRow, string filterName, string columnKey, bool numeric)
    {
        Transform filter = FindDirectChildByName(filterRow, filterName);
        if (filter == null)
        {
            Debug.LogWarning($"FreeDraft filter '{filterName}' was not found.");
            return;
        }

        FreeDraftTableFilterField filterField = filter.GetComponent<FreeDraftTableFilterField>();
        if (filterField == null)
        {
            filterField = filter.gameObject.AddComponent<FreeDraftTableFilterField>();
        }

        string defaultValue = numeric ? ">=1" : string.Empty;
        string placeholder = numeric ? ">=1" : "Filter";
        filterField.Configure(this, columnKey, numeric, defaultValue, placeholder);
        freeDraftFilterFields[columnKey] = filterField;
    }

    private void BeginFreeDraftGoalkeeperPhase()
    {
        freeDraftPhase = FreeDraftPhase.Goalkeepers;
        ResetFreeDraftTableControls();
        RenderFreeDraftTable();
        RefreshDraftUI();
    }

    private void BeginFreeDraftOutfielderPhase()
    {
        if (currentSettings != null && string.Equals(currentSettings.draft, DraftRegular, System.StringComparison.OrdinalIgnoreCase))
        {
            pendingGoalkeeperSlots = new Dictionary<string, string>();
            foreach (GameObject roster in new[] { homeTeamPanel, awayTeamPanel })
            {
                foreach (Transform child in roster.transform)
                {
                    PlayerSlotDropHandler slot = child.GetComponent<PlayerSlotDropHandler>();
                    if (slot == null || !slot.IsGoalkeeperRosterSlot()) continue;
                    TMP_Text nameText = child.Find("ContentWrapper/PlayerNameInSlot")?.GetComponent<TMP_Text>();
                    string side = roster == homeTeamPanel ? "Home" : "Away";
                    if (nameText != null) pendingGoalkeeperSlots[$"{side}-{slot.GetJerseyNumber()}"] = nameText.text.Trim();
                }
            }
            pendingGoalkeeperSavePath = ApplicationManager.Instance.GetLastSavedFilePath();
            SceneManager.LoadScene(DraftSceneName);
            return;
        }

        freeDraftPhase = FreeDraftPhase.Outfielders;
        ResetFreeDraftTableControls();
        if (!IsArcadeOutfielderDraftMode())
        {
            ClearFreeDraftRows();
            StartCoroutine(BeginRegularDraftWithRolls(forFreeOutfielders: true));
            return;
        }
        RenderFreeDraftTable();
        RefreshDraftUI();
    }

    private bool RestoreSelectedGoalkeepers()
    {
        Dictionary<string, string> slots = pendingGoalkeeperSlots;
        string savePath = pendingGoalkeeperSavePath;
        pendingGoalkeeperSlots = null;
        pendingGoalkeeperSavePath = null;
        if (slots == null || slots.Count != 4 || savePath != ApplicationManager.Instance.GetLastSavedFilePath())
            return false;

        foreach (KeyValuePair<string, string> slot in slots)
        {
            Goalkeeper goalkeeper = allGks.FirstOrDefault(candidate => candidate.Name == slot.Value);
            if (goalkeeper == null) return false;
        }
        foreach (KeyValuePair<string, string> slot in slots)
        {
            Goalkeeper goalkeeper = allGks.First(candidate => candidate.Name == slot.Value);
            AssignGoalkeeperToSlot(goalkeeper, slot.Key);
            selectedGks.Remove(goalkeeper);
        }
        RefreshRosterAverages();
        return true;
    }

    private void CompleteFreeDraft()
    {
        freeDraftPhase = FreeDraftPhase.Complete;
        PerformSophisticatedPostDraftGoalkeeperReview();
        ClearFreeDraftRows();
        if (freeDraftTitleText != null)
        {
            freeDraftTitleText.text = IsArcadeDraftMode() ? "Arcade Draft Complete" : "Free Draft Complete";
        }

        RefreshDraftUI();
        DraftUIManager uiManager = GetDraftUIManager();
        if (uiManager != null)
        {
            uiManager.CheckIfDraftIsComplete();
        }
    }

    private void CompleteFreeDraftPick()
    {
        RefreshRosterAverages();
        if (!IsCurrentFreeDraftPhaseArcade())
        {
            currentTeamTurn = currentTeamTurn == "Home" ? "Away" : "Home";
        }

        if (freeDraftPhase == FreeDraftPhase.Goalkeepers && AreAllGoalkeeperSlotsFilled())
        {
            BeginFreeDraftOutfielderPhase();
            return;
        }

        if (freeDraftPhase == FreeDraftPhase.Outfielders && AreRostersFull())
        {
            CompleteFreeDraft();
            return;
        }

        RenderFreeDraftTable();
        RefreshDraftUI();
    }

    public void UpdateFreeDraftFilter(string columnKey, string filterValue)
    {
        freeDraftFilters[columnKey] = filterValue ?? string.Empty;
        RenderFreeDraftTable();
    }

    public void FocusAdjacentFreeDraftFilter(string columnKey, int direction)
    {
        if (FreeDraftFilterOrder.Length == 0)
        {
            return;
        }

        int currentIndex = System.Array.IndexOf(FreeDraftFilterOrder, columnKey);
        if (currentIndex < 0)
        {
            currentIndex = 0;
        }

        int normalizedDirection = direction < 0 ? -1 : 1;
        int nextIndex = (currentIndex + normalizedDirection + FreeDraftFilterOrder.Length) % FreeDraftFilterOrder.Length;
        string nextColumnKey = FreeDraftFilterOrder[nextIndex];
        if (freeDraftFilterFields.TryGetValue(nextColumnKey, out FreeDraftTableFilterField filterField))
        {
            filterField.FocusInput();
        }
    }

    private void ToggleFreeDraftSort(string columnKey)
    {
        if (!freeDraftHasUserSort || freeDraftSortKey != columnKey)
        {
            freeDraftSortKey = columnKey;
            freeDraftSortAscending = false;
            freeDraftHasUserSort = true;
        }
        else if (!freeDraftSortAscending)
        {
            freeDraftSortAscending = true;
        }
        else
        {
            freeDraftSortKey = string.Empty;
            freeDraftSortAscending = false;
            freeDraftHasUserSort = false;
        }

        RenderFreeDraftTable();
    }

    private void ResetFreeDraftTableControls()
    {
        freeDraftHasUserSort = false;
        freeDraftSortKey = string.Empty;
        freeDraftSortAscending = false;

        SetFreeDraftFilterDefault("name", string.Empty);
        SetFreeDraftFilterDefault("nationality", string.Empty);
        SetFreeDraftFilterDefault("pace", ">=1");
        SetFreeDraftFilterDefault("dribbling", ">=1");
        SetFreeDraftFilterDefault("headingAerial", ">=1");
        SetFreeDraftFilterDefault("highPass", ">=1");
        SetFreeDraftFilterDefault("resilience", ">=1");
        SetFreeDraftFilterDefault("shootingSaving", ">=1");
        SetFreeDraftFilterDefault("tacklingHandling", ">=1");

        foreach (KeyValuePair<string, FreeDraftTableFilterField> field in freeDraftFilterFields)
        {
            if (freeDraftFilters.TryGetValue(field.Key, out string filterValue))
            {
                field.Value.SetValueWithoutNotify(filterValue);
            }
        }
    }

    private void SetFreeDraftFilterDefault(string columnKey, string filterValue)
    {
        freeDraftFilters[columnKey] = filterValue;
    }

    private List<FreeDraftCandidateView> GetVisibleFreeDraftCandidates()
    {
        IEnumerable<FreeDraftCandidateView> candidates = freeDraftPhase == FreeDraftPhase.Goalkeepers
            ? selectedGks.Select(FreeDraftCandidateView.FromGoalkeeper)
            : draftPool.Select(FreeDraftCandidateView.FromPlayer);

        candidates = candidates.Where(candidate => CandidateMatchesFreeDraftFilters(candidate, GetFreeDraftFilter));

        if (!freeDraftHasUserSort || string.IsNullOrEmpty(freeDraftSortKey))
        {
            return SortFreeDraftCandidatesByDefault(candidates, freeDraftPhase == FreeDraftPhase.Goalkeepers).ToList();
        }

        return SortFreeDraftCandidates(candidates, freeDraftSortKey, freeDraftSortAscending).ToList();
    }

    internal static bool CandidateMatchesFreeDraftFilters(FreeDraftCandidateView candidate, System.Func<string, string> filter)
    {
        return MatchesTextFilter(candidate.Name, filter("name")) &&
               MatchesTextFilter(AbbreviateNationality(candidate.Nationality), filter("nationality")) &&
               MatchesNumericFilter(candidate.Pace, filter("pace")) &&
               MatchesNumericFilter(candidate.Dribbling, filter("dribbling")) &&
               MatchesNumericFilter(candidate.HeadingOrAerial, filter("headingAerial")) &&
               MatchesNumericFilter(candidate.HighPass, filter("highPass")) &&
               MatchesNumericFilter(candidate.Resilience, filter("resilience")) &&
               MatchesNumericFilter(candidate.ShootingOrSaving, filter("shootingSaving")) &&
               MatchesNumericFilter(candidate.TacklingOrHandling, filter("tacklingHandling"));
    }

    private string GetFreeDraftFilter(string columnKey)
    {
        return freeDraftFilters.TryGetValue(columnKey, out string filterValue) ? filterValue : string.Empty;
    }

    private static bool MatchesTextFilter(string candidateValue, string filterValue)
    {
        if (string.IsNullOrWhiteSpace(filterValue))
        {
            return true;
        }

        return (candidateValue ?? string.Empty).IndexOf(filterValue.Trim(), System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    internal static bool MatchesNumericFilter(int candidateValue, string filterValue)
    {
        if (string.IsNullOrWhiteSpace(filterValue))
        {
            return true;
        }

        string trimmed = filterValue.Trim().Replace(" ", string.Empty);
        if (trimmed.StartsWith(">=", System.StringComparison.Ordinal))
        {
            return int.TryParse(trimmed.Substring(2), out int minimumInclusive) && candidateValue >= minimumInclusive;
        }

        if (trimmed.StartsWith("<=", System.StringComparison.Ordinal))
        {
            return int.TryParse(trimmed.Substring(2), out int maximumInclusive) && candidateValue <= maximumInclusive;
        }

        if (trimmed.StartsWith(">", System.StringComparison.Ordinal))
        {
            return int.TryParse(trimmed.Substring(1), out int minimumExclusive) && candidateValue > minimumExclusive;
        }

        if (trimmed.StartsWith("<", System.StringComparison.Ordinal))
        {
            return int.TryParse(trimmed.Substring(1), out int maximumExclusive) && candidateValue < maximumExclusive;
        }

        if (trimmed.StartsWith("=", System.StringComparison.Ordinal))
        {
            return int.TryParse(trimmed.Substring(1), out int exactValue) && candidateValue == exactValue;
        }

        return int.TryParse(trimmed, out int exactValueWithoutOperator) && candidateValue == exactValueWithoutOperator;
    }

    internal static IEnumerable<FreeDraftCandidateView> SortFreeDraftCandidates(
        IEnumerable<FreeDraftCandidateView> candidates,
        string columnKey,
        bool ascending)
    {
        if (IsFreeDraftTextColumn(columnKey))
        {
            return ascending
                ? candidates.OrderBy(candidate => GetFreeDraftTextSortValue(candidate, columnKey), System.StringComparer.OrdinalIgnoreCase)
                    .ThenBy(candidate => candidate.Name, System.StringComparer.OrdinalIgnoreCase)
                : candidates.OrderByDescending(candidate => GetFreeDraftTextSortValue(candidate, columnKey), System.StringComparer.OrdinalIgnoreCase)
                    .ThenByDescending(candidate => candidate.Name, System.StringComparer.OrdinalIgnoreCase);
        }

        return ascending
            ? candidates.OrderBy(candidate => GetFreeDraftNumericSortValue(candidate, columnKey))
                .ThenBy(candidate => candidate.Name, System.StringComparer.OrdinalIgnoreCase)
            : candidates.OrderByDescending(candidate => GetFreeDraftNumericSortValue(candidate, columnKey))
                .ThenByDescending(candidate => candidate.Name, System.StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsFreeDraftTextColumn(string columnKey)
    {
        return columnKey == "name" || columnKey == "nationality";
    }

    private static string GetFreeDraftTextSortValue(FreeDraftCandidateView candidate, string columnKey)
    {
        switch (columnKey)
        {
            case "nationality":
                return AbbreviateNationality(candidate.Nationality);
            default:
                return candidate.Name;
        }
    }

    private static int GetFreeDraftNumericSortValue(FreeDraftCandidateView candidate, string columnKey)
    {
        switch (columnKey)
        {
            case "pace":
                return candidate.Pace;
            case "dribbling":
                return candidate.Dribbling;
            case "headingAerial":
                return candidate.HeadingOrAerial;
            case "highPass":
                return candidate.HighPass;
            case "resilience":
                return candidate.Resilience;
            case "shootingSaving":
                return candidate.ShootingOrSaving;
            case "tacklingHandling":
                return candidate.TacklingOrHandling;
            default:
                return 0;
        }
    }

    internal static IEnumerable<FreeDraftCandidateView> SortFreeDraftCandidatesByDefault(
        IEnumerable<FreeDraftCandidateView> candidates, bool goalkeepers = false)
    {
        if (goalkeepers)
        {
            return candidates
                .OrderByDescending(candidate => candidate.ShootingOrSaving)
                .ThenByDescending(candidate => candidate.TacklingOrHandling)
                .ThenByDescending(candidate => candidate.Pace)
                .ThenByDescending(candidate => candidate.HeadingOrAerial)
                .ThenByDescending(candidate => candidate.Name, System.StringComparer.OrdinalIgnoreCase);
        }

        return candidates
            .OrderByDescending(GetFreeDraftOutfielderDefaultTotal)
            .ThenByDescending(candidate => candidate.ShootingOrSaving)
            .ThenByDescending(candidate => candidate.Pace)
            .ThenByDescending(candidate => candidate.Dribbling)
            .ThenByDescending(candidate => candidate.TacklingOrHandling)
            .ThenByDescending(candidate => candidate.Name, System.StringComparer.OrdinalIgnoreCase);
    }

    private static int GetFreeDraftOutfielderDefaultTotal(FreeDraftCandidateView candidate)
    {
        return candidate.Pace +
               candidate.Dribbling +
               candidate.HeadingOrAerial +
               candidate.TacklingOrHandling +
               candidate.ShootingOrSaving;
    }

    private void RenderFreeDraftTable()
    {
        if (freeDraftContent == null || freeDraftPreviewRow == null)
        {
            return;
        }

        ClearFreeDraftRows();

        if (freeDraftTitleText != null)
        {
            string draftLabel = IsCurrentFreeDraftPhaseArcade() ? "Arcade Draft" : "Free Draft";
            freeDraftTitleText.text = freeDraftPhase == FreeDraftPhase.Goalkeepers
                ? $"{draftLabel} Goalkeepers"
                : $"{draftLabel} Outfielders";
        }

        UpdateFreeDraftColumnHeaders();

        List<FreeDraftCandidateView> candidates = GetVisibleFreeDraftCandidates();

        RectTransform previewRect = freeDraftPreviewRow as RectTransform;
        float rowHeight = previewRect != null && Mathf.Abs(previewRect.sizeDelta.y) > 0f
            ? Mathf.Abs(previewRect.sizeDelta.y)
            : 64f;
        Vector2 previewPosition = previewRect != null ? previewRect.anchoredPosition : new Vector2(0f, 0f);

        float rowSpacing = 8f;

        for (int index = 0; index < candidates.Count; index++)
        {
            FreeDraftCandidateView candidate = candidates[index];
            GameObject rowObject = Instantiate(freeDraftPreviewRow.gameObject, freeDraftContent, false);
            rowObject.name = $"{(candidate.IsGoalkeeper ? "GK" : "Player")}Row-{candidate.Name}";
            rowObject.SetActive(true);

            RectTransform rowRect = rowObject.GetComponent<RectTransform>();
            if (rowRect != null)
            {
                rowRect.anchoredPosition = new Vector2(previewPosition.x, previewPosition.y - (rowHeight + rowSpacing) * index);
            }

            SetFreeDraftRowCell(rowObject.transform, "NameCell", candidate.Name);
            SetFreeDraftRowCell(rowObject.transform, "NatCell", AbbreviateNationality(candidate.Nationality));
            SetFreeDraftRowCell(rowObject.transform, "PaceCell", candidate.Pace.ToString());
            SetFreeDraftRowBadge(rowObject.transform, "PaceCell", candidate.Pace);
            SetFreeDraftRowCell(rowObject.transform, "DrCell", candidate.Dribbling.ToString());
            SetFreeDraftRowBadge(rowObject.transform, "DrCell", candidate.Dribbling);
            SetFreeDraftRowCell(rowObject.transform, "H/ACell", candidate.HeadingOrAerial.ToString());
            SetFreeDraftRowBadge(rowObject.transform, "H/ACell", candidate.HeadingOrAerial);
            SetFreeDraftRowCell(rowObject.transform, "HPCell", candidate.HighPass.ToString());
            SetFreeDraftRowBadge(rowObject.transform, "HPCell", candidate.HighPass);
            SetFreeDraftRowCell(rowObject.transform, "ResCell", candidate.Resilience.ToString());
            SetFreeDraftRowBadge(rowObject.transform, "ResCell", candidate.Resilience);
            SetFreeDraftRowCell(rowObject.transform, "Sh/SvCell", candidate.ShootingOrSaving.ToString());
            SetFreeDraftRowBadge(rowObject.transform, "Sh/SvCell", candidate.ShootingOrSaving);
            SetFreeDraftRowCell(rowObject.transform, "Tac/HanCell", candidate.TacklingOrHandling.ToString());
            SetFreeDraftRowBadge(rowObject.transform, "Tac/HanCell", candidate.TacklingOrHandling);

            FreeDraftTableRowDragHandler dragHandler = rowObject.GetComponent<FreeDraftTableRowDragHandler>();
            if (dragHandler == null)
            {
                dragHandler = rowObject.AddComponent<FreeDraftTableRowDragHandler>();
            }
            dragHandler.Configure(this, candidate.Name, candidate.IsGoalkeeper);
        }

        RectTransform contentRect = freeDraftContent as RectTransform;
        if (contentRect != null)
        {
            float totalHeight = candidates.Count > 0 ? (rowHeight * candidates.Count) + (rowSpacing * (candidates.Count - 1)) : rowHeight;
            contentRect.sizeDelta = new Vector2(contentRect.sizeDelta.x, Mathf.Max(rowHeight, totalHeight));
        }
    }

    private void ClearFreeDraftRows()
    {
        if (freeDraftContent == null || freeDraftPreviewRow == null)
        {
            return;
        }

        for (int i = freeDraftContent.childCount - 1; i >= 0; i--)
        {
            Transform child = freeDraftContent.GetChild(i);
            if (child != freeDraftPreviewRow)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }
    }

    private void UpdateFreeDraftColumnHeaders()
    {
        Transform tableRoot = draftPanel != null ? draftPanel.transform.Find("FreeDraftTable") : null;
        Transform headerRow = tableRoot != null ? tableRoot.Find("HeaderRow") : null;
        if (headerRow == null)
        {
            return;
        }

        bool showingGoalkeepers = freeDraftPhase == FreeDraftPhase.Goalkeepers;
        SetHeaderText(headerRow, "NameHeader", FormatHeaderLabel("name", "Name"));
        SetHeaderText(headerRow, "NatHeader", FormatHeaderLabel("nationality", "Nat"));
        SetHeaderText(headerRow, "PaceHeader", FormatHeaderLabel("pace", "Pac"));
        SetHeaderText(headerRow, "DrHeader", FormatHeaderLabel("dribbling", "Drb"));
        SetHeaderText(headerRow, "H/AHeader", FormatHeaderLabel("headingAerial", showingGoalkeepers ? "Aer" : "Hea"));
        SetHeaderText(headerRow, "HPHeader", FormatHeaderLabel("highPass", "HP"));
        SetHeaderText(headerRow, "ResHeader", FormatHeaderLabel("resilience", "Res"));
        SetHeaderText(headerRow, "Sh/SvHeader", FormatHeaderLabel("shootingSaving", showingGoalkeepers ? "Sav" : "Sht"));
        SetHeaderText(headerRow, "Tac/HanHeader", FormatHeaderLabel("tacklingHandling", showingGoalkeepers ? "Han" : "Tck"));
    }

    private string FormatHeaderLabel(string columnKey, string label)
    {
        if (!freeDraftHasUserSort || freeDraftSortKey != columnKey)
        {
            return label;
        }

        return freeDraftSortAscending ? $"{label} ^" : $"{label} v";
    }

    private void SetHeaderText(Transform headerRow, string headerName, string label)
    {
        Transform header = FindDirectChildByName(headerRow, headerName);
        TMP_Text text = header != null ? header.GetComponentInChildren<TMP_Text>() : null;
        if (text != null)
        {
            text.text = label;
        }
    }

    private void SetFreeDraftRowCell(Transform row, string cellName, string value)
    {
        Transform cell = FindDirectChildByName(row, cellName);
        TMP_Text cellText = cell != null ? cell.GetComponentInChildren<TMP_Text>() : null;
        if (cellText != null)
        {
            cellText.text = value;
        }
    }

    private void SetFreeDraftRowBadge(Transform row, string cellName, int value)
    {
        Transform cell = FindDirectChildByName(row, cellName);
        Image cellBadge = cell != null ? cell.GetComponentInChildren<Image>() : null;
        if (cellBadge != null)
        {
            cellBadge.color = GetAttributeColor(value);
        }
    }

    private Transform FindDirectChildByName(Transform parent, string childName)
    {
        if (parent == null)
        {
            return null;
        }

        foreach (Transform child in parent)
        {
            if (child.name == childName)
            {
                return child;
            }
        }

        return null;
    }

    internal static string AbbreviateNationality(string nationality)
    {
        if (string.IsNullOrWhiteSpace(nationality))
        {
            return string.Empty;
        }

        string trimmed = nationality.Trim();
        return trimmed.Length <= 3 ? trimmed.ToUpperInvariant() : trimmed.Substring(0, 3).ToUpperInvariant();
    }

    private PlayerSlotDropHandler ResolveGoalkeeperDestinationSlot(PlayerSlotDropHandler targetSlot)
    {
        if (targetSlot.IsGoalkeeperRosterSlot() && !targetSlot.IsSlotPopulated())
        {
            return targetSlot;
        }

        return FindNextAvailableGoalkeeperSlot(targetSlot.transform.parent.name);
    }

    private PlayerSlotDropHandler ResolveOutfielderDestinationSlot(PlayerSlotDropHandler targetSlot)
    {
        if (targetSlot.IsGoalkeeperRosterSlot())
        {
            Debug.LogWarning($"Invalid FreeDraft drop: cannot place an outfielder in goalkeeper slot {targetSlot.name}.");
            return null;
        }

        if (!targetSlot.IsSlotPopulated())
        {
            return targetSlot;
        }

        return FindNextAvailableOutfieldSlot(targetSlot.transform.parent.name, targetSlot.transform.GetSiblingIndex() + 1);
    }

    private PlayerSlotDropHandler FindNextAvailableGoalkeeperSlot(string rosterPanelName)
    {
        GameObject rosterPanel = GameObject.Find(rosterPanelName);
        if (rosterPanel == null)
        {
            return null;
        }

        foreach (Transform child in rosterPanel.transform)
        {
            PlayerSlotDropHandler slot = child.GetComponent<PlayerSlotDropHandler>();
            if (slot != null && slot.IsGoalkeeperRosterSlot() && !slot.IsSlotPopulated())
            {
                return slot;
            }
        }

        return null;
    }

    private PlayerSlotDropHandler FindNextAvailableGoalkeeperSlotInAnyRoster()
    {
        return FindNextAvailableGoalkeeperSlot("HomeRoster")
            ?? FindNextAvailableGoalkeeperSlot("AwayRoster");
    }

    private PlayerSlotDropHandler FindNextAvailableOutfieldSlot(string rosterPanelName, int startIndex)
    {
        GameObject rosterPanel = GameObject.Find(rosterPanelName);
        if (rosterPanel == null)
        {
            return null;
        }

        int childCount = rosterPanel.transform.childCount;
        for (int offset = 0; offset < childCount; offset++)
        {
            int childIndex = (Mathf.Max(0, startIndex) + offset) % childCount;
            Transform child = rosterPanel.transform.GetChild(childIndex);
            PlayerSlotDropHandler slot = child.GetComponent<PlayerSlotDropHandler>();
            if (slot != null && !slot.IsGoalkeeperRosterSlot() && !slot.IsSlotPopulated())
            {
                return slot;
            }
        }

        return null;
    }

    private PlayerSlotDropHandler FindNextAvailableOutfieldSlotInAnyRoster()
    {
        return FindNextAvailableOutfieldSlot("HomeRoster", 0)
            ?? FindNextAvailableOutfieldSlot("AwayRoster", 0);
    }

    private bool AreAllGoalkeeperSlotsFilled()
    {
        return CountEmptyGoalkeeperSlots(homeTeamPanel.transform) == 0 &&
               CountEmptyGoalkeeperSlots(awayTeamPanel.transform) == 0;
    }

    private bool AreRostersFull()
    {
        return CountEmptyRosterSlots(homeTeamPanel.transform) == 0 &&
               CountEmptyRosterSlots(awayTeamPanel.transform) == 0;
    }

    private int CountEmptyGoalkeeperSlots(Transform rosterPanel)
    {
        int emptyCount = 0;
        foreach (Transform child in rosterPanel)
        {
            PlayerSlotDropHandler slot = child.GetComponent<PlayerSlotDropHandler>();
            if (slot != null && slot.IsGoalkeeperRosterSlot() && !slot.IsSlotPopulated())
            {
                emptyCount++;
            }
        }

        return emptyCount;
    }

    private int CountEmptyOutfieldSlots(Transform rosterPanel)
    {
        int emptyCount = 0;
        foreach (Transform child in rosterPanel)
        {
            PlayerSlotDropHandler slot = child.GetComponent<PlayerSlotDropHandler>();
            if (slot != null && !slot.IsGoalkeeperRosterSlot() && !slot.IsSlotPopulated())
            {
                emptyCount++;
            }
        }

        return emptyCount;
    }

    private int CountEmptyRosterSlots(Transform rosterPanel)
    {
        int emptyCount = 0;
        foreach (Transform child in rosterPanel)
        {
            PlayerSlotDropHandler slot = child.GetComponent<PlayerSlotDropHandler>();
            if (slot != null && !slot.IsSlotPopulated())
            {
                emptyCount++;
            }
        }

        return emptyCount;
    }

    private DraftUIManager GetDraftUIManager()
    {
        if (draftUIManager == null)
        {
            draftUIManager = FindAnyObjectByType<DraftUIManager>();
        }

        return draftUIManager;
    }

    private void RefreshDraftUI()
    {
        DraftUIManager uiManager = GetDraftUIManager();
        if (uiManager != null)
        {
            uiManager.RefreshDraftStateUI();
        }
    }

    internal struct FreeDraftCandidateView
    {
        public string Name;
        public string Nationality;
        public int Pace;
        public int Dribbling;
        public int HeadingOrAerial;
        public int HighPass;
        public int Resilience;
        public int ShootingOrSaving;
        public int TacklingOrHandling;
        public bool IsGoalkeeper;
        public Player SourcePlayer;

        public static FreeDraftCandidateView FromGoalkeeper(Goalkeeper goalkeeper)
        {
            return new FreeDraftCandidateView
            {
                Name = goalkeeper.Name,
                Nationality = goalkeeper.Country,
                Pace = goalkeeper.Pace,
                Dribbling = goalkeeper.Dribbling,
                HeadingOrAerial = goalkeeper.Aerial,
                HighPass = goalkeeper.HighPass,
                Resilience = goalkeeper.Resilience,
                ShootingOrSaving = goalkeeper.Saving,
                TacklingOrHandling = goalkeeper.Handling,
                IsGoalkeeper = true
            };
        }

        public static FreeDraftCandidateView FromPlayer(Player player)
        {
            return new FreeDraftCandidateView
            {
                Name = player.Name,
                SourcePlayer = player,
                Nationality = player.Country,
                Pace = player.Pace,
                Dribbling = player.Dribbling,
                HeadingOrAerial = player.Heading,
                HighPass = player.HighPass,
                Resilience = player.Resilience,
                ShootingOrSaving = player.Shooting,
                TacklingOrHandling = player.Tackling,
                IsGoalkeeper = false
            };
        }
    }

    public PlayerSlotDropHandler FindNextAvailableSlot(string rosterPanelName)
    {
        // Get the roster panel (HomeRoster or AwayRoster) by name
        GameObject rosterPanel = GameObject.Find(rosterPanelName);

        if (rosterPanel == null)
        {
            Debug.LogError($"Roster panel '{rosterPanelName}' not found!");
            return null;
        }

        // Iterate through the child slots to find the next available slot
        foreach (Transform child in rosterPanel.transform)
        {
            PlayerSlotDropHandler slot = child.GetComponent<PlayerSlotDropHandler>();
            if (slot != null && !slot.IsSlotPopulated())  // Check if slot is not populated
            {
                return slot;  // Return the first available slot
            }
        }

        Debug.LogWarning($"No available slots found in {rosterPanelName}.");
        return null;  // No available slots found
    }

    void CreateTeamSlots(GameObject rosterPanel, GameObject averagePanel)
    {
        GameObject goalkeeperSlotPrefab = Resources.Load<GameObject>("UI/List/GoalkeeperSlot");
        for (int i = 1; i <= squadSize; i++)
        {
            // Instantiate a new slot
            GameObject slotPrefab = (i == 1 || i == 12) ? goalkeeperSlotPrefab : playerSlotPrefab;
            GameObject newSlot = Instantiate(slotPrefab, rosterPanel.transform);
            string rosterType = rosterPanel.name.Contains("Home") ? "Home" : "Away";
            newSlot.name = $"{rosterType}-{i}";  // This will name it "Home-1", "Away-1", etc.
            // Check if instantiation was successful
            if (newSlot == null)
            {
                Debug.LogError($"Failed to instantiate player slot #{i}");
                continue;
            }

            // Navigate to the ContentWrapper before accessing the text
            Transform contentWrapper = newSlot.transform.Find("ContentWrapper");
            if (contentWrapper == null)
            {
                Debug.LogError($"ContentWrapper not found in PlayerSlot prefab");
                continue;
            }

            // Set the jersey number in the slot (assuming the text is inside the ContentWrapper)
            contentWrapper.Find("Jersey#").GetComponent<TMP_Text>().text = i.ToString();

            if (i==12)
            {
                contentWrapper.Find("TopBorder").GetComponent<Image>().color = new Color(0.9137255f, 0.9647059f, 0.9568627f, 1f);
            }
            // Debug.Log($"Instantiated player slot #{i} with jersey number {i}");
        }
        
        if (averagePanel.transform.childCount == 0)
            CreateAverageSlot(averagePanel, rosterPanel.name.Contains("Home") ? "Home" : "Away");
    }

    void CreateAverageSlot(GameObject averagePanel, string teamType)
    {
        ConfigureAverageSlot(Instantiate(playerSlotPrefab, averagePanel.transform), teamType, true);
        ConfigureAverageSlot(Instantiate(playerSlotPrefab, averagePanel.transform), teamType, false);
    }

    internal static void ConfigureAverageSlot(GameObject slot, string teamType, bool startingXI)
    {
        slot.name = startingXI ? $"{teamType}-XI" : $"{teamType}-TeamAverage";
        Transform wrapper = slot.transform.Find("ContentWrapper");
        if (wrapper == null)
        {
            Debug.LogError($"ContentWrapper not found in {slot.name} prefab");
            return;
        }

        wrapper.Find("Jersey#").GetComponent<TMP_Text>().text = startingXI ? "XI" : string.Empty;
        wrapper.Find("PlayerNameInSlot").GetComponent<TMP_Text>().text = startingXI ? "Starting XI" : "Team Average";
        if (startingXI)
            wrapper.Find("TopBorder").GetComponent<Image>().color = new Color(0.9137255f, 0.9647059f, 0.9568627f, 1f);
    }

    public void UpdateTeamAverages(Transform rosterPanel, Transform averagePanel)
        => UpdateTeamAverages(rosterPanel, averagePanel, squadSize);

    public void UpdateTeamAverages(Transform rosterPanel, Transform averagePanel, int rosterSize, bool showEmptyBadges = false)
        => UpdateTeamAverages(index => rosterPanel.GetChild(index), rosterSize, averagePanel, showEmptyBadges);

    internal static void UpdateTeamAverages(PlayerSlotDropHandler[] slots, Transform averagePanel)
        => UpdateTeamAverages(index => slots[index].transform, slots.Length, averagePanel, false,
            MatchStatsUI.GetInspectionAttributeColor);

    private static void UpdateTeamAverages(System.Func<int, Transform> slotAt, int rosterSize,
        Transform averagePanel, bool showEmptyBadges, System.Func<float, Color> attributeColor = null)
    {
        attributeColor ??= GetRosterAttributeColor;
        Color BadgeColor(float value) => value > 0
            ? attributeColor(value)
            : showEmptyBadges ? new Color32(67, 86, 100, 255) : Color.clear;
        // Debug.Log("Updating Slot with Card");
        // The sums and counts for calculating averages
        int startXICount = 0, teamAverageCount = 0;
        int startXISumPace = 0, teamAverageSumPace = 0;
        int startXISumDribbling = 0, teamAverageSumDribbling = 0;
        int startXISumHeading = 0, teamAverageSumHeading = 0;
        int startXISumHighPass = 0, teamAverageSumHighPass = 0;
        int startXISumResilience = 0, teamAverageSumResilience = 0;
        int startXISumShooting = 0, teamAverageSumShooting = 0;
        int startXISumTackling = 0, teamAverageSumTackling = 0;

        // Loop through the roster panel and calculate averages
        for (int i = 1; i <= rosterSize; i++)
        {
            // Debug.Log($"Get from {rosterPanel}, slot number {i}");
            Transform slot = slotAt(i - 1);
            PlayerSlotDropHandler slotHandler = slot.GetComponent<PlayerSlotDropHandler>();
            if (slotHandler != null && slotHandler.IsSlotPopulated())
            {
                Transform contentWrapper = slot.Find("ContentWrapper");
                if (contentWrapper == null)
                {
                    Debug.LogError($"ContentWrapper not found in roster slot '{slot.name}'");
                    continue;
                }
                // Debug.Log("Updating Slot with Card");
                // Retrieve the attributes from the slot (Pace, Dribbling, etc.)
                TMP_Text paceText = contentWrapper.Find("PaceInSlot").GetComponent<TMP_Text>();
                TMP_Text dribblingText = contentWrapper.Find("DribblingInSlot").GetComponent<TMP_Text>();
                TMP_Text headingText = contentWrapper.Find("HeadingInSlot").GetComponent<TMP_Text>();
                TMP_Text highPassText = contentWrapper.Find("HighPassInSlot").GetComponent<TMP_Text>();
                TMP_Text resilienceText = contentWrapper.Find("ResilienceInSlot").GetComponent<TMP_Text>();
                TMP_Text shootingText = contentWrapper.Find("ShootingInSlot").GetComponent<TMP_Text>();
                TMP_Text tacklingText = contentWrapper.Find("TacklingInSlot").GetComponent<TMP_Text>();

                int pace, dribbling, heading, highpass, resilience, shooting, tackling;
                // Try to parse each attribute, if parsing fails, set it to 0
                pace = int.TryParse(paceText.text, out pace) ? pace : 0;
                dribbling = int.TryParse(dribblingText.text, out dribbling) ? dribbling : 0;
                heading = int.TryParse(headingText.text, out heading) ? heading : 0;
                highpass = int.TryParse(highPassText.text, out highpass) ? highpass : 0;
                resilience = int.TryParse(resilienceText.text, out resilience) ? resilience : 0;
                shooting = int.TryParse(shootingText.text, out shooting) ? shooting : 0;
                tackling = int.TryParse(tacklingText.text, out tackling) ? tackling : 0;

                // For Starting XI (slots 2 to 11)
                if (i >= 2 && i <= 11)
                {
                    startXISumPace += pace;
                    startXISumDribbling += dribbling;
                    startXISumHeading += heading;
                    startXISumHighPass += highpass;
                    startXISumResilience += resilience;
                    startXISumShooting += shooting;
                    startXISumTackling += tackling;
                    startXICount++;
                }

                // Team Average should include every non-goalkeeper squad slot, including larger benches.
                // That keeps 18-player squads honest by counting slots 17 and 18 as well.
                if (i >= 2 && i != 12)
                {
                    teamAverageSumPace += pace;
                    teamAverageSumDribbling += dribbling;
                    teamAverageSumHeading += heading;
                    teamAverageSumHighPass += highpass;
                    teamAverageSumResilience += resilience;
                    teamAverageSumShooting += shooting;
                    teamAverageSumTackling += tackling;
                    teamAverageCount++;
                }
            }
        }

        // Calculate the averages, ensuring no division by zero
        float avgPaceXI = startXICount > 0 ? (float)startXISumPace / startXICount : 0;
        float avgDribblingXI = startXICount > 0 ? (float)startXISumDribbling / startXICount : 0;
        float avgHeadingXI = startXICount > 0 ? (float)startXISumHeading / startXICount : 0;
        float avgHighPassXI = startXICount > 0 ? (float)startXISumHighPass / startXICount : 0;
        float avgResilienceXI = startXICount > 0 ? (float)startXISumResilience / startXICount : 0;
        float avgShootingXI = startXICount > 0 ? (float)startXISumShooting / startXICount : 0;
        float avgTacklingXI = startXICount > 0 ? (float)startXISumTackling / startXICount : 0;

        float avgPaceTeam = teamAverageCount > 0 ? (float)teamAverageSumPace / teamAverageCount : 0;
        float avgDribblingTeam = teamAverageCount > 0 ? (float)teamAverageSumDribbling / teamAverageCount : 0;
        float avgHeadingTeam = teamAverageCount > 0 ? (float)teamAverageSumHeading / teamAverageCount : 0;
        float avgHighPassTeam = teamAverageCount > 0 ? (float)teamAverageSumHighPass / teamAverageCount : 0;
        float avgResilienceTeam = teamAverageCount > 0 ? (float)teamAverageSumResilience / teamAverageCount : 0;
        float avgShootingTeam = teamAverageCount > 0 ? (float)teamAverageSumShooting / teamAverageCount : 0;
        float avgTacklingTeam = teamAverageCount > 0 ? (float)teamAverageSumTackling / teamAverageCount : 0;


        // Update the UI for Starting XI and Team Average slots
        Transform startingXISlot = averagePanel.Find("Away-XI") ?? averagePanel.Find("Home-XI");
        Transform teamAverageSlot = averagePanel.Find("Away-TeamAverage") ?? averagePanel.Find("Home-TeamAverage");

        if (startingXISlot != null)
        {
            Transform contentWrapperXI = startingXISlot.Find("ContentWrapper");

            if (contentWrapperXI == null)
            {
                Debug.LogError("ContentWrapper not found in Team Average slot");
                return;
            }
            // Update text with 1 decimal point and apply color coding
            contentWrapperXI.Find("PaceInSlot").GetComponent<TMP_Text>().text = avgPaceXI.ToString("F1");
            contentWrapperXI.Find("PaceBadge").GetComponent<Image>().color = BadgeColor(avgPaceXI);

            contentWrapperXI.Find("DribblingInSlot").GetComponent<TMP_Text>().text = avgDribblingXI.ToString("F1");
            contentWrapperXI.Find("DribblingBadge").GetComponent<Image>().color = BadgeColor(avgDribblingXI);

            contentWrapperXI.Find("HeadingInSlot").GetComponent<TMP_Text>().text = avgHeadingXI.ToString("F1");
            contentWrapperXI.Find("HeadingBadge").GetComponent<Image>().color = BadgeColor(avgHeadingXI);

            contentWrapperXI.Find("HighPassInSlot").GetComponent<TMP_Text>().text = avgHighPassXI.ToString("F1");
            contentWrapperXI.Find("HighPassBadge").GetComponent<Image>().color = BadgeColor(avgHighPassXI);

            contentWrapperXI.Find("ResilienceInSlot").GetComponent<TMP_Text>().text = avgResilienceXI.ToString("F1");
            contentWrapperXI.Find("ResilienceBadge").GetComponent<Image>().color = BadgeColor(avgResilienceXI);

            contentWrapperXI.Find("ShootingInSlot").GetComponent<TMP_Text>().text = avgShootingXI.ToString("F1");
            contentWrapperXI.Find("ShootingBadge").GetComponent<Image>().color = BadgeColor(avgShootingXI);

            contentWrapperXI.Find("TacklingInSlot").GetComponent<TMP_Text>().text = avgTacklingXI.ToString("F1");
            contentWrapperXI.Find("TacklingBadge").GetComponent<Image>().color = BadgeColor(avgTacklingXI);
        }
        else
        {
            Debug.LogError($"Starting XI row not found in {averagePanel.name}");
        }

        if (teamAverageSlot != null)
        {
            Transform contentWrapperAvg = teamAverageSlot.Find("ContentWrapper");

            if (contentWrapperAvg == null)
            {
                Debug.LogError("ContentWrapper not found in Team Average slot");
                return;
            }
            // Update text with 1 decimal point and apply color coding
            contentWrapperAvg.Find("PaceInSlot").GetComponent<TMP_Text>().text = avgPaceTeam.ToString("F1");
            contentWrapperAvg.Find("PaceBadge").GetComponent<Image>().color = BadgeColor(avgPaceTeam);

            contentWrapperAvg.Find("DribblingInSlot").GetComponent<TMP_Text>().text = avgDribblingTeam.ToString("F1");
            contentWrapperAvg.Find("DribblingBadge").GetComponent<Image>().color = BadgeColor(avgDribblingTeam);

            contentWrapperAvg.Find("HeadingInSlot").GetComponent<TMP_Text>().text = avgHeadingTeam.ToString("F1");
            contentWrapperAvg.Find("HeadingBadge").GetComponent<Image>().color = BadgeColor(avgHeadingTeam);

            contentWrapperAvg.Find("HighPassInSlot").GetComponent<TMP_Text>().text = avgHighPassTeam.ToString("F1");
            contentWrapperAvg.Find("HighPassBadge").GetComponent<Image>().color = BadgeColor(avgHighPassTeam);

            contentWrapperAvg.Find("ResilienceInSlot").GetComponent<TMP_Text>().text = avgResilienceTeam.ToString("F1");
            contentWrapperAvg.Find("ResilienceBadge").GetComponent<Image>().color = BadgeColor(avgResilienceTeam);

            contentWrapperAvg.Find("ShootingInSlot").GetComponent<TMP_Text>().text = avgShootingTeam.ToString("F1");
            contentWrapperAvg.Find("ShootingBadge").GetComponent<Image>().color = BadgeColor(avgShootingTeam);

            contentWrapperAvg.Find("TacklingInSlot").GetComponent<TMP_Text>().text = avgTacklingTeam.ToString("F1");
            contentWrapperAvg.Find("TacklingBadge").GetComponent<Image>().color = BadgeColor(avgTacklingTeam);
        }
        else
        {
            Debug.LogError($"Team Average row not found in {averagePanel.name}");
        }
    }
    internal Color GetAttributeColor(float value) => GetRosterAttributeColor(value);

    private static Color GetRosterAttributeColor(float value)
    {
        if (value >= 5f)
        {
            return GreenColor;
        }
        else if (value >= 3f)
        {
            return OrangeColor;
        }
        else if (value > 0f)
        {
            return RedColor;
        }
        else
        {
            return new Color(0f, 0f, 0f, 0f);  // Transparent
        }
    }

}

// Helper class to match the JSON structure
[System.Serializable]
public class RootGameSettings
{
    public GameSettings gameSettings; // This matches the "gameSettings" node in the JSON
}
