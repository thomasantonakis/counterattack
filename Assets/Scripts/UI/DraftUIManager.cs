using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Newtonsoft.Json;
using System.IO;
using System;
using System.Collections.Generic;
using TMPro;
using System.Linq;

public class DraftUIManager : MonoBehaviour
{
    private const string ProtectedRoomFixtureSaveFileName = "gv10-dHYf-vRVz-oLwz_2024-11-26_00-28__Single Player__Inverness Caledonian Thistle__Aurora F.C..json";
    private const string CreateNewGameReturnSourcePlayerPrefsKey = "CreateNewGameReturnSource";

    public Button startGameButton;  // Reference to the Start Game button
    public Button randomDraftButton;
    public CoinTossPanelController coinTossPanel;
    private bool isStartingMatch;
    private DraftManager draftManager;  // Reference to the DraftManager
    public GameObject homeTeamPanel;
    public GameObject awayTeamPanel;
    [Header("Draft State UI")]
    public TMP_Text draftTurnText;
    public TMP_Text draftBatchText;
    public TMP_Text draftMetaText;

    [Header("Tutorial footer")]
    public GameObject tutorialFooter;
    public TMP_Text tutorialCoaching;
    public Button tutorialNext;
    public GameObject tutorialInputBlocker;
    public Button backMainMenuButton;
    public Button backSettingsButton;

    private bool WaitingForNext => draftManager?.currentSettings is TutorialDraftSettings lesson &&
        (lesson.BeforeRoll || (!draftManager.IsDraftOrderPending && lesson.CpuTurn));

    void Start()
    {
        // Find the DraftManager script in the scene
        draftManager = FindAnyObjectByType<DraftManager>();

        // The match can only start after every outfield slot has been filled by the draft.
        startGameButton.interactable = false;
        RefreshRandomDraftButtonState();
        CheckIfDraftIsComplete();
    }

    public void RefreshDraftStateUI()
    {
        if (draftTurnText == null || draftBatchText == null || draftMetaText == null)
        {
            Debug.LogWarning("Draft state UI references are not assigned in Draft.scene.");
            return;
        }

        if (draftManager == null)
        {
            draftManager = FindAnyObjectByType<DraftManager>();
        }

        if (draftManager == null)
        {
            return;
        }

        RefreshRandomDraftButtonState();

        if (draftManager.currentSettings is TutorialDraftSettings tutorial)
        {
            bool waiting = WaitingForNext;
            tutorialFooter.SetActive(tutorial.BeforeRoll || !draftManager.IsDraftOrderPending);
            tutorialNext.gameObject.SetActive(waiting);
            tutorialInputBlocker.SetActive(waiting);
            backMainMenuButton.interactable = !waiting;
            backSettingsButton.gameObject.SetActive(false);
            startGameButton.gameObject.SetActive(tutorial.Ready);
            draftMetaText.text = string.Empty;
            if (tutorial.BeforeRoll)
            {
                draftTurnText.text = "BUILD YOUR SQUAD";
                draftBatchText.text = $"Before the roll • {tutorial.Page + 1} of {tutorial.PageCount}";
                tutorialCoaching.text = tutorial.OpeningMessage;
                return;
            }
        }

        if (draftManager.IsDraftOrderPending)
        {
            draftTurnText.text = "ROLL FOR FIRST PICK";
            draftBatchText.text = "Both managers roll";
            draftMetaText.text = "Highest roll drafts first. Press R or wait for the automatic roll.";
            return;
        }

        if (draftManager.IsFreeDraftMode())
        {
            if (draftManager.IsDraftComplete())
            {
                draftTurnText.text = draftManager.IsArcadeDraftMode() ? "ARCADE DRAFT COMPLETE" : "FREE DRAFT COMPLETE";
                draftBatchText.text = draftManager.GetFreeDraftPhaseName();
                draftMetaText.text = "All roster slots are filled. Start Game is now available.";
                return;
            }

            if (draftManager.IsCurrentFreeDraftPhaseArcade())
            {
                draftTurnText.text = "ARCADE DRAFT";
                draftBatchText.text = $"{draftManager.GetFreeDraftPhaseName()} • {draftManager.GetFreeDraftProgressText()}";
                draftMetaText.text = "Drag any row into either roster. Pool rows remain available.";
                return;
            }

            string freeDraftTurn = draftManager.GetCurrentTeamTurn();
            if (string.IsNullOrEmpty(freeDraftTurn))
            {
                return;
            }

            draftTurnText.text = $"{draftManager.GetDraftTeamDisplayName(freeDraftTurn).ToUpperInvariant()} PICKS NOW";
            draftBatchText.text = $"{draftManager.GetFreeDraftPhaseName()} • {draftManager.GetFreeDraftProgressText()}";
            draftMetaText.text = "Drag a row into the active roster, or double-click to assign the next valid slot.";
            return;
        }

        int currentBatch = draftManager.GetCurrentBatchNumber();
        int totalBatches = draftManager.GetTotalBatchCount();
        if (draftManager.currentSettings is TutorialDraftSettings lesson)
        {
            foreach (var card in draftManager.draftPanel.GetComponentsInChildren<PlayerCard>())
            {
                if (card.TryGetComponent<CanvasGroup>(out var group))
                    group.blocksRaycasts = lesson.Accepts(card);
            }
            draftTurnText.text = lesson.Picking
                ? (draftManager.GetCurrentTeamTurn() == "Home" ? "YOUR PICK" : "OPPONENT PICKS") + $" • {lesson.Expected}"
                : lesson.Ready ? "SQUAD READY" : "SWAP PLAYERS";
            draftBatchText.text = lesson.Picking ? $"Round {currentBatch} of {totalBatches}"
                : lesson.Ready ? "Opponent kicks off" : $"Swap {lesson.Swaps + 1} of 2";
            tutorialCoaching.text = lesson.Instruction;
            return;
        }
        if (draftManager.IsDraftComplete())
        {
            if (draftManager.IsRandomPicking)
            {
                draftTurnText.text = "DRAFTING";
                draftMetaText.text = "Arranging both squads…";
                return;
            }
            draftTurnText.text = "DRAFT COMPLETE";
            draftBatchText.text = $"Batch {currentBatch} of {totalBatches}";
            draftMetaText.text = "All cards assigned. Start Game is now available.";
            return;
        }

        string currentTurn = draftManager.GetCurrentTeamTurn();
        if (string.IsNullOrEmpty(currentTurn))
        {
            return;
        }

        // Keep the messaging framed around the current decision:
        // who picks now, where we are in the 4-card cycle, and who started this batch.
        int picksLeftInBatch = draftManager.GetRemainingSelectionsInCurrentBatch();
        string pickLabel = picksLeftInBatch == 1 ? "pick" : "picks";
        string batchStarter = draftManager.GetCurrentBatchStarter();

        draftTurnText.text = $"{draftManager.GetDraftTeamDisplayName(currentTurn)} PICKS NOW";
        draftBatchText.text = $"Batch {currentBatch} of {totalBatches} • {picksLeftInBatch} {pickLabel} left";

        if (currentBatch <= 1)
        {
            draftMetaText.text = $"First-pick roll: {draftManager.GetDraftTeamDisplayName(draftManager.GetFirstBatchStarter())} starts batch 1.";
        }
        else
        {
            draftMetaText.text = $"{draftManager.GetDraftTeamDisplayName(batchStarter)} started this batch. Batch starters alternate every 4 picks.";
        }
    }
    // Method to load the previous scene
    public void OnTutorialNext()
    {
        if (!WaitingForNext) return;
        var lesson = (TutorialDraftSettings)draftManager.currentSettings;
        if (lesson.BeforeRoll)
        {
            lesson.NextPage();
            RefreshDraftStateUI();
        }
        else draftManager.AdvanceTutorialOpponent();
    }

    public void OnBackButtonPressed()
    {
        if (isStartingMatch || WaitingForNext) return;
        if (draftManager?.currentSettings is TutorialDraftSettings)
        {
            OnBackToMainButtonPressed();
            return;
        }
        PlayerPrefs.SetString(CreateNewGameReturnSourcePlayerPrefsKey, SceneManager.GetActiveScene().name);
        PlayerPrefs.Save();
        MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
        SceneManager.LoadScene("CreateNewGameScene");
    }
    public void OnBackToMainButtonPressed()
    {
        if (isStartingMatch || WaitingForNext) return;
        // Assuming you want to load a previous scene, change "PreviousSceneName" to the actual scene name
        MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
        SceneManager.LoadScene("MainMenu");
    }

    public void OnRandomDraftButtonPressed()
    {
        if (draftManager == null)
        {
            draftManager = FindAnyObjectByType<DraftManager>();
        }

        if (draftManager == null)
        {
            Debug.LogError("DraftManager not found for Random draft button.");
            return;
        }

        if (draftManager.currentSettings is TutorialDraftSettings) return;

        if (draftManager.currentSettings?.gameMode == ApplicationManager.HotSeatGameMode)
        {
            draftManager.BeginHotSeatPicks(this);
            return;
        }

        draftManager.CompleteRegularDraftWithConfiguredProfile();
        CheckIfDraftIsComplete();
    }

    // Method to load the game room scene
    public void OnStartGameButtonPressed()
    {
        if (isStartingMatch) return;
        if (draftManager == null) draftManager = FindAnyObjectByType<DraftManager>();
        if (draftManager == null || draftManager.IsRandomPicking || !draftManager.IsDraftComplete()) return;
        if (draftManager.currentSettings is TutorialDraftSettings lesson && !lesson.Ready) return;
        if (coinTossPanel == null || !coinTossPanel.Open(draftManager.currentSettings))
        {
            Debug.LogError("Cannot start match: Coin Toss Flip requires its scene-authored panel and loaded settings.");
            return;
        }
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        isStartingMatch = true;
        startGameButton.interactable = false;
        if (draftManager.currentSettings is TutorialDraftSettings)
        {
            backMainMenuButton.interactable = false;
            tutorialInputBlocker.SetActive(true);
            coinTossPanel.transform.SetAsLastSibling();
            tutorialFooter.transform.SetAsLastSibling();
            tutorialCoaching.text = "Press [R] to roll for kickoff. Your die rolls automatically after five seconds.";
        }
        StartCoroutine(WaitForCoinToss());
    }

    private System.Collections.IEnumerator WaitForCoinToss()
    {
        bool tutorial = draftManager.currentSettings is TutorialDraftSettings;
        while (coinTossPanel.IsOpen)
        {
            if (tutorial && !coinTossPanel.dicePanel.IsAwaitingHomeRoll)
                tutorialCoaching.text = coinTossPanel.Decision == null
                    ? "The higher roll gets to choose kickoff or direction."
                    : "Your opponent has chosen kickoff. Select Left to Right to attack the goal on the right.";
            yield return null;
        }
        bool loadingRoom = false;
        try
        {
            if (coinTossPanel.Result != null) loadingRoom = SaveDraftAndStartRoom(coinTossPanel.Result);
        }
        catch (Exception ex)
        {
            Debug.LogError($"Failed to save match opening choices: {ex.Message}");
        }
        if (loadingRoom) yield break;
        isStartingMatch = false;
        CheckIfDraftIsComplete();
    }

    private bool SaveDraftAndStartRoom(MatchOpeningSetup openingSetup)
    {
        // Ensure DraftManager has loaded the current game settings
        if (draftManager.currentSettings == null)
        {
            Debug.LogError("Game settings not loaded in DraftManager.");
            return false;
        }

        // Persist the final drafted lineups back into the same JSON that created this draft.
        var homeRoster = GatherRosterData(homeTeamPanel);
        var awayRoster = GatherRosterData(awayTeamPanel);
        var tutorial = draftManager.currentSettings as TutorialDraftSettings;
        string filePath;
        Dictionary<string, object> jsonData;
        if (tutorial != null)
        {
            filePath = Path.Combine(Application.temporaryCachePath, $"Tutorial-{Guid.NewGuid():N}.json");
            jsonData = new Dictionary<string, object> { ["gameSettings"] = tutorial };
        }
        else
        {
            filePath = ApplicationManager.Instance.GetLastSavedFilePath();

            // Ensure the file path is available
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                Debug.LogError("Failed to locate the game settings file to update.");
                return false;
            }

            // If Draft was started from the protected Room fixture, fork it into a fresh save before
            // persisting rosters so the canonical editor test save remains unchanged.
            filePath = ResolveWritableSavePath(filePath);
            if (string.IsNullOrEmpty(filePath))
            {
                return false;
            }

            ApplicationManager.Instance.SetActiveSaveFilePath(filePath);
            PlayerPrefs.SetString("currentGameSettings", filePath);
            PlayerPrefs.Save();

            string json = File.ReadAllText(filePath);
            jsonData = JsonConvert.DeserializeObject<Dictionary<string, object>>(json);
        }

        // Add rosters to JSON
        var rosters = new
        {
            home = homeRoster,
            away = awayRoster
        };

        jsonData["rosters"] = rosters;
        jsonData["openingSetup"] = openingSetup;
        jsonData["extraTimeOpeningSetup"] = null;
        jsonData["penaltyShootoutSetup"] = null;
        // A newly drafted match starts at kickoff, rather than resuming a source save's live state.
        jsonData["runtimeSnapshot"] = null;

        bool guided = tutorial != null;
        // Write updated JSON back to the file
        string updatedJson = JsonConvert.SerializeObject(jsonData, Formatting.Indented);
#if UNITY_EDITOR
        if (tutorial != null && TutorialRecording.Armed)
        {
            filePath = TutorialRecording.Start(TutorialRecording.Root, updatedJson);
            guided = false;
            TutorialRecording.Armed = false;
        }
        else
#endif
        {
            File.WriteAllText(filePath, updatedJson);
        }

        if (tutorial != null) ApplicationManager.Instance.BeginTutorialRoom(filePath, guided);
        Debug.Log($"Rosters saved to JSON: {filePath}");

        // Proceed to the game scene
        ApplicationManager.Instance.PrepareRoomLaunchWithRegularFormation();
        if (!guided) ApplicationManager.Instance.PrepareDraftRoomIntro();
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        RoomLoadingScreen.OpenRoom();
        return true;
    }

    private string ResolveWritableSavePath(string filePath)
    {
        if (!string.Equals(Path.GetFileName(filePath), ProtectedRoomFixtureSaveFileName, StringComparison.OrdinalIgnoreCase))
        {
            return filePath;
        }

        try
        {
            ApplicationManager.EnsureInstanceExists();

            string uniquePrefix = Guid.NewGuid().ToString();
            string timestamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm");
            string gameMode = SanitizeFileName(draftManager.currentSettings?.gameMode ?? "Hot Seat");
            string homeTeam = SanitizeFileName(draftManager.currentSettings?.homeTeamName ?? string.Empty);
            string awayTeam = SanitizeFileName(draftManager.currentSettings?.awayTeamName ?? string.Empty);
            string fileName = $"{uniquePrefix}_{timestamp}__{gameMode}__{homeTeam}__{awayTeam}.json";
            string writablePath = Path.Combine(ApplicationManager.Instance.GetSaveFolderPath(), fileName);

            File.Copy(filePath, writablePath, false);
            Debug.Log($"Forked protected fixture into new draft save: {writablePath}");
            return writablePath;
        }
        catch (Exception ex)
        {
            Debug.LogError($"Failed to fork protected fixture save '{filePath}': {ex.Message}");
            return string.Empty;
        }
    }

    private string SanitizeFileName(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        char[] invalidChars = Path.GetInvalidFileNameChars();
        return string.Concat(value.Select(ch => invalidChars.Contains(ch) ? '_' : ch));
    }

    private Dictionary<string, Dictionary<string, object>> GatherRosterData(GameObject teamPanel)
    {
        var rosterData = new Dictionary<string, Dictionary<string, object>>();

        foreach (Transform slot in teamPanel.transform)
        {
            var contentWrapper = slot.Find("ContentWrapper");
            if (contentWrapper == null)
            {
                Debug.LogWarning($"ContentWrapper not found for slot {slot.name}");
                continue;
            }
            // Retrieve jersey number and player name
            var jerseyNumberText = contentWrapper.Find("Jersey#").GetComponent<TMP_Text>();
            var playerNameText = contentWrapper.Find("PlayerNameInSlot").GetComponent<TMP_Text>();

            if (jerseyNumberText != null && playerNameText != null && !string.IsNullOrEmpty(playerNameText.text))
            {
                string jerseyNumber = jerseyNumberText.text.Trim();
                string playerName = playerNameText.text.Trim();

                // Check if the slot is for a goalkeeper
                if (jerseyNumber == "1" || jerseyNumber == "12")
                {
                    // Find the goalkeeper in the allGks list
                    var goalkeeper = draftManager.allGks.FirstOrDefault(gk => gk.Name == playerName);

                    if (goalkeeper != null)
                    {
                        // Add goalkeeper data to the roster
                        rosterData[jerseyNumber] = new Dictionary<string, object>
                        {
                            { "name", playerName },
                            { "aerial", goalkeeper.Aerial },
                            { "saving", goalkeeper.Saving },
                            { "handling", goalkeeper.Handling },
                            { "pace", goalkeeper.Pace },
                            { "dribbling", goalkeeper.Dribbling },
                            { "highPass", goalkeeper.HighPass },
                            { "resilience", goalkeeper.Resilience }
                        };
                    }
                    else
                    {
                        Debug.LogWarning($"Goalkeeper '{playerName}' not found in allGks list.");
                    }
                }
                else
                {
                    // Find the player in the allPlayers list
                    var player = draftManager.allPlayers.FirstOrDefault(p => p.Name == playerName);

                    if (player != null)
                    {
                        // Add player data to the roster
                        rosterData[jerseyNumber] = new Dictionary<string, object>
                        {
                            { "name", playerName },
                            { "pace", player.Pace },
                            { "dribbling", player.Dribbling },
                            { "heading", player.Heading },
                            { "highPass", player.HighPass },
                            { "resilience", player.Resilience },
                            { "shooting", player.Shooting },
                            { "tackling", player.Tackling }
                        };
                    }
                    else
                    {
                        Debug.LogWarning($"Player '{playerName}' not found in allPlayers list.");
                    }
                }
            }
        }

        return rosterData;
    }

    // Method to check if the draft is complete and enable the Start Game button
    public void CheckIfDraftIsComplete()
    {
        if (draftManager == null)
        {
            draftManager = FindAnyObjectByType<DraftManager>();
        }

        if (draftManager != null && !draftManager.IsRandomPicking && draftManager.IsDraftComplete())
        {
            startGameButton.interactable = !isStartingMatch &&
                (draftManager.currentSettings is not TutorialDraftSettings lesson || lesson.Ready);
        }

        RefreshDraftStateUI();
    }

    private void RefreshRandomDraftButtonState()
    {
        if (randomDraftButton == null)
        {
            return;
        }

        if (draftManager == null)
        {
            draftManager = FindAnyObjectByType<DraftManager>();
        }

        bool isAvailable = draftManager != null && draftManager.currentSettings is not TutorialDraftSettings
            && draftManager.CanCompleteRegularDraftWithConfiguredProfile();
        randomDraftButton.gameObject.SetActive(isAvailable);
        randomDraftButton.interactable = isAvailable;
    }
}
