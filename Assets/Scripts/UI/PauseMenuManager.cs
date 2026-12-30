using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public class PauseMenuManager : MonoBehaviour
{
    private static readonly List<string> PlayerAssistanceLabels = new() { "Novice", "Intermediate", "Experienced" };

    private static readonly Color DangerColor = new(0.85f, 0.24f, 0.18f, 1f);
    private static readonly Color MutedTextColor = new(0.7f, 0.74f, 0.82f, 1f);
    private static readonly Color CardStatusColor = new Color32(30, 69, 89, 255);

    public GameObject pausePanel;  // Reference to the Pause Panel
    public TMP_InputField onlineLobbyCode;
    public Button resumeButton;
    public Button saveMatchButton;
    public Button saveMatchAsButton;
    public Button substitutionsButton;
    public Button editSettings;
    public Button backToMainMenuButton;
    // The older online proof scene has its own Quit button.
    public Button quitButton;
    [SerializeField] private MenuConfirmation leaveMatchConfirmation;
    [SerializeField] private MenuConfirmation quitConfirmation;
    [SerializeField] private SaveGameDialog saveGameDialog;

    internal MenuConfirmation LeaveMatchConfirmation => leaveMatchConfirmation;
    internal MenuConfirmation QuitConfirmation => quitConfirmation;

    [Header("Save UI")]
    public TextMeshProUGUI pauseSaveStatusText;
    public GameObject saveAsOverlay;
    public TMP_InputField saveNameInput;
    public TextMeshProUGUI savePreviewText;
    public TextMeshProUGUI saveModalStatusText;
    public GameObject overwriteConfirmPanel;
    public Button saveAsSaveButton;
    public Button saveAsCancelButton;
    public Button overwriteReplaceButton;
    public Button overwriteCancelButton;

    [Header("Edit Settings UI")]
    public GameObject editSettingsPanel;
    public Button captureLogFileButton;
    public Button editSettingsBackButton;
    public TextMeshProUGUI logFileStatusText;
    public TMP_Dropdown editTiebreakerDropdown;
    public TMP_Dropdown editPlayerAssistanceDropdown;
    public TMP_Dropdown editWeatherDropdown;
    public TMP_Dropdown editFixtureLightingDropdown;
    public TMP_Dropdown editBallColorDropdown;
    public TMP_Dropdown editHomeKitDropdown;
    public TMP_Dropdown editAwayKitDropdown;
    public TMP_Dropdown editHomeGKKitDropdown;
    public TMP_Dropdown editAwayGKKitDropdown;

    [Header("Human Shadow Tactical Note UI")]
    public GameObject tacticalNoteOverlay;
    public Button addTacticalNoteButton;
    public TMP_InputField tacticalNoteInput;
    public TextMeshProUGUI tacticalNoteDecisionText;
    public TextMeshProUGUI tacticalNoteStatusText;
    public Button saveTacticalNoteButton;
    public Button cancelTacticalNoteButton;
    private readonly System.Collections.Generic.List<int> tacticalNoteDecisionIds = new();

    private bool isPaused = false;
    private bool leaveAfterNamedSave;
    private string lastSaveAsName;
    private bool isSaveAvailable = false;
    private TMP_Text saveMatchLabel;
    private TMP_Text saveMatchAsLabel;
    private TMP_Text substitutionsLabel;
    private string saveUnavailableReason = string.Empty;
    private SubstitutionMenuManager substitutionMenuManager;
    private bool suppressEditSettingsEvents = false;
    private IReadOnlyList<TokenKitPreset> editOutfieldKitPresets = Array.Empty<TokenKitPreset>();
    private IReadOnlyList<TokenKitPreset> editHomeKitPresets = Array.Empty<TokenKitPreset>();
    private IReadOnlyList<TokenKitPreset> editAwayKitPresets = Array.Empty<TokenKitPreset>();
    private IReadOnlyList<TokenKitPreset> editGkKitPresets = Array.Empty<TokenKitPreset>();

    void Awake()
    {
        if (CounterAttack.Online.OnlineRoomSession.Current != null) { enabled = false; return; }
        // Set up button listeners
        resumeButton.onClick.AddListener(OnResumeButtonClicked);
        saveMatchButton.onClick.AddListener(OnSaveMatchButtonClicked);
        saveMatchAsButton.onClick.AddListener(OnSaveMatchAsButtonClicked);
        editSettings.onClick.AddListener(OnEditSettingsButtonClicked);
        backToMainMenuButton.onClick.AddListener(OnBackToMainMenuButtonClicked);
        substitutionMenuManager = GetComponent<SubstitutionMenuManager>();
        if (substitutionMenuManager == null)
        {
            substitutionMenuManager = gameObject.AddComponent<SubstitutionMenuManager>();
        }
        substitutionMenuManager.Configure(this, pausePanel, substitutionsButton, resumeButton);
        // Hide the pause menu on awake
        if (pausePanel != null)
        {
            pausePanel.SetActive(false);
        }
        else
        {
            Debug.LogError("Pause panel reference is missing!");
        }

        EndGamePanelManager.EnsureScenePanel();
        BindSaveUiReferences();
        ConfigureSaveUi();
        BindEditSettingsUiReferences();
        EnsureEditSettingsUi();
        ConfigureEditSettingsUi();
        BindTacticalNoteUiReferences();
        ConfigureTacticalNoteUi();
        EnsureGameplayInputConsumers();
    }

    void Update()
    {
        if (TutorialRoom.Active != null) return;
        if (leaveMatchConfirmation?.IsOpen == true)
        {
            if (Input.GetKeyUp(KeyCode.Escape)) leaveMatchConfirmation.Close();
            return;
        }

        // Handled here, so that the same [Escape] cannot also resume the match.
        if (saveGameDialog?.IsOpen == true)
        {
            if (Input.GetKeyUp(KeyCode.Escape)) saveGameDialog.Close();
            return;
        }

        // Consume the release here even if TMP cancelled editing on key down.
        if (saveAsOverlay != null && saveAsOverlay.activeSelf)
        {
            if (Input.GetKeyUp(KeyCode.Escape))
            {
                if (overwriteConfirmPanel.activeSelf) OnOverwriteCancelButtonClicked();
                else OnSaveAsCancelButtonClicked();
            }
            return;
        }

        if (RoomInputOwnership.ReservePauseEscape) return;
        if (CoinTossPanelController.IsRoomVisible || HeaderChallengePanelController.ReservePauseEscape() || DuelResolutionPanelController.ReservePauseEscape() || StoppageActionsPanelController.ReservePauseEscape()) return;
        // Toggle the pause menu when the Escape key is pressed
        if (Input.GetKeyUp(KeyCode.Escape))
        {
            if (tacticalNoteOverlay != null && tacticalNoteOverlay.activeSelf)
            {
                CloseTacticalNoteOverlay();
                return;
            }

            if (editSettingsPanel != null && editSettingsPanel.activeSelf)
            {
                CloseEditSettingsPanel();
                return;
            }

            if (substitutionMenuManager != null && substitutionMenuManager.IsOpen)
            {
                if (substitutionMenuManager.IsGoalkeeperExitBlocked)
                {
                    Debug.LogWarning(MatchManager.Instance?.GetGoalkeeperActionBlockReason() ?? "Confirm the goalkeeper substitution before closing substitutions.");
                    return;
                }

                substitutionMenuManager.CloseToPauseMenu();
                return;
            }

            if (MatchManager.Instance != null && MatchManager.Instance.IsEmergencyGoalkeeperNominationRequired)
            {
                Debug.LogWarning(MatchManager.Instance.GetGoalkeeperActionBlockReason());
                return;
            }

            if (isPaused)
                ResumeGame();
            else
                PauseGame();
        }

        if (isPaused)
        {
            RefreshSaveButtonAvailability();
        }
    }

    private void OnResumeButtonClicked()
    {
        LogUiClick("pause_menu", "resume_button", "resume_match");
        ResumeGame();
    }

    private void OnSaveMatchButtonClicked()
    {
        RefreshSaveButtonAvailability();
        LogUiClick(
            "pause_menu",
            "save_match_button",
            "save_in_place",
            ("saveAvailable", isSaveAvailable),
            ("saveUnavailableReason", saveUnavailableReason));
        SaveMatch();
    }

    private void OnSaveMatchAsButtonClicked()
    {
        RefreshSaveButtonAvailability();
        LogUiClick(
            "pause_menu",
            "save_match_as_button",
            "open_save_as",
            ("saveAvailable", isSaveAvailable),
            ("saveUnavailableReason", saveUnavailableReason));
        SaveMatchAs();
    }

    private void OnEditSettingsButtonClicked()
    {
        LogUiClick("pause_menu", "edit_settings_button", "open_edit_settings");
        EditSettings();
    }

    private void OnBackToMainMenuButtonClicked()
    {
        LogUiClick("pause_menu", "back_to_main_menu_button", "back_to_main_menu");
        BackToMainMenuInGame();
    }

    private void OnSaveAsSaveButtonClicked()
    {
        LogUiClick(
            "save_as_panel",
            "save_button",
            "save_as",
            ("requestedName", GetRequestedSaveAsName()),
            ("overwrite", false));
        TrySaveAs(overwrite: false);
    }

    private void OnSaveAsCancelButtonClicked()
    {
        if (saveAsOverlay != null && saveAsOverlay.activeSelf) MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
        LogUiClick(
            "save_as_panel",
            "cancel_button",
            "cancel_save_as",
            ("requestedName", GetRequestedSaveAsName()));
        CancelSaveAs();
    }

    private void OnOverwriteReplaceButtonClicked()
    {
        LogUiClick(
            "save_as_overwrite_panel",
            "replace_button",
            "confirm_overwrite",
            ("requestedName", GetRequestedSaveAsName()),
            ("overwrite", true));
        TrySaveAs(overwrite: true);
    }

    private void OnOverwriteCancelButtonClicked()
    {
        LogUiClick(
            "save_as_overwrite_panel",
            "cancel_button",
            "cancel_overwrite",
            ("requestedName", GetRequestedSaveAsName()));
        SetOverwriteConfirmActive(false);
    }

    private void OnCaptureLogFileButtonClicked()
    {
        LogUiClick("edit_settings_panel", "capture_logfile_button", "capture_logfile");
        CaptureLogFile();
    }

    private void OnAddTacticalNoteButtonClicked()
    {
        LogUiClick("pause_menu", "add_tactical_note_button", "open_tactical_note");
        OpenTacticalNoteOverlay();
    }

    private void OnSaveTacticalNoteButtonClicked()
    {
        string note = tacticalNoteInput != null ? tacticalNoteInput.text : string.Empty;
        bool saved = RoomAIDecisionTraceService.TrySaveTacticalNote(note, tacticalNoteDecisionIds, out string message);
        LogUiClick(
            "tactical_note_panel",
            "save_button",
            "save_tactical_note",
            ("saved", saved),
            ("displayedDecisionNumbers", string.Join(",", tacticalNoteDecisionIds)));
        ShowTacticalNoteStatus(message, !saved);
        if (!saved)
        {
            return;
        }

        if (tacticalNoteInput != null)
        {
            tacticalNoteInput.text = string.Empty;
        }

        CloseTacticalNoteOverlay();
        ResumeGame();
    }

    private void OnCancelTacticalNoteButtonClicked()
    {
        LogUiClick("tactical_note_panel", "cancel_button", "cancel_tactical_note");
        CloseTacticalNoteOverlay();
    }

    private void OnEditSettingsBackButtonClicked()
    {
        LogUiClick("edit_settings_panel", "back_button", "back_to_pause_menu");
        CloseEditSettingsPanel();
    }

    private void LogUiClick(
        string panel,
        string control,
        string action,
        params (string Key, object Value)[] details)
    {
        MatchManager.Instance?.RecordUiClick(panel, control, action, "clicked", details);
    }

    public void PauseGame()
    {
        if(CounterAttack.Online.OnlineRoomSession.Current!=null)return;
        // Debug to see if the panel is being set active
        // Debug.Log("Pausing game and showing pause panel");
        // Display the pause menu
        if (editSettingsPanel != null)
        {
            editSettingsPanel.SetActive(false);
        }

        pausePanel.SetActive(true);
        if (tacticalNoteOverlay != null)
        {
            tacticalNoteOverlay.SetActive(false);
        }
        MatchManager.Instance?.SetPauseMenuOpen(true);
        RefreshSaveButtonAvailability();
        ClearPauseSaveStatus();
        substitutionMenuManager?.RefreshOpenButtonState();
        RefreshTacticalNoteUi();
        // Debug to confirm visibility
        // Debug.Log($"Pause panel active status: {pausePanel.activeSelf}");
        isPaused = true;
    }

    public void OpenSubstitutionsForForcedSubstitution()
    {
        PauseGame();
        substitutionMenuManager?.OpenSubstitutionMenu();
    }

    public void ResumeGame()
    {
        MatchManager matchManager = MatchManager.Instance;
        if (matchManager != null && matchManager.HasGoalkeeperActionPending)
        {
            Debug.LogWarning(matchManager.GetGoalkeeperActionBlockReason());
            if (matchManager.IsEmergencyGoalkeeperNominationRequired)
            {
                ClearPauseSaveStatus();
                ClearLogFileStatus();
                if (editSettingsPanel != null)
                {
                    editSettingsPanel.SetActive(false);
                }

                if (substitutionMenuManager != null && substitutionMenuManager.IsOpen)
                {
                    substitutionMenuManager.CloseToPauseMenu();
                }

                pausePanel.SetActive(false);
                matchManager.OpenEmergencyGoalkeeperNominationPause();
                isPaused = false;
                return;
            }

            PauseGame();
            if (matchManager.ShouldOpenSubstitutionPanelForPendingGoalkeeperAction())
            {
                substitutionMenuManager?.OpenSubstitutionMenu();
            }
            return;
        }

        if (matchManager != null && matchManager.HasPlayingTokensRequiringSubstitution())
        {
            Debug.LogWarning("Cannot resume while a double-injured player remains on the pitch.");
            PauseGame();
            substitutionMenuManager?.OpenSubstitutionMenu();
            return;
        }

        // Debug to see if the panel is being hidden
        // Debug.Log("Resuming game and hiding pause panel");
        // Hide the pause menu
        ClearPauseSaveStatus();
        ClearLogFileStatus();
        if (editSettingsPanel != null)
        {
            editSettingsPanel.SetActive(false);
        }

        if (tacticalNoteOverlay != null)
        {
            tacticalNoteOverlay.SetActive(false);
        }

        pausePanel.SetActive(false);
        if (substitutionMenuManager != null && substitutionMenuManager.IsOpen)
        {
            substitutionMenuManager.CloseToPauseMenu();
            pausePanel.SetActive(false);
        }
        MatchManager.Instance?.SetPauseMenuOpen(false);
        // Debug to confirm visibility
        // Debug.Log($"Pause panel active status: {pausePanel.activeSelf}");
        isPaused = false;
        MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
    }

    public void SaveMatch()
    {
        RefreshSaveButtonAvailability();
        if (!isSaveAvailable)
        {
            Debug.LogWarning(saveUnavailableReason);
            ShowPauseSaveStatus(saveUnavailableReason, isError: true);
            return;
        }

        if (!CampaignRoomMatch.IsActive && RoomSaveService.NeedsSaveName())
        {
            SaveMatchAs();
            return;
        }

        // The match stays paused until the manager resumes it.
        ClearPauseSaveStatus();
        saveGameDialog.Show(() =>
        {
            if (!TrySaveMatch(out string savedPath, out string message, out _))
            {
                Debug.LogWarning(message);
                return (false, message);
            }

            Debug.Log(message);
            return (true, CampaignRoomMatch.IsActive ? "Your campaign match" : Path.GetFileNameWithoutExtension(savedPath));
        });
    }

    private bool TrySaveMatch(out string savedPath, out string message, out bool needsName)
    {
        savedPath = string.Empty;
        needsName = false;
        RefreshSaveButtonAvailability();
        if (isSaveAvailable)
            return CampaignRoomMatch.IsActive
                ? CampaignRoomMatch.Save(MatchManager.Instance, out message)
                : RoomSaveService.SaveInPlace(MatchManager.Instance, out savedPath, out message, out needsName);

        message = saveUnavailableReason;
        return false;
    }

    public void SaveMatchAs() => OpenSaveNamePanel(leaveAfterSave: false);

    private void OpenSaveNamePanel(bool leaveAfterSave)
    {
        if (CampaignRoomMatch.IsActive) return;
        RefreshSaveButtonAvailability();
        if (!isSaveAvailable)
        {
            ShowPauseSaveStatus(saveUnavailableReason, isError: true);
            return;
        }

        if (!EnsureSaveAsPanelReady())
        {
            ShowPauseSaveStatus("Save Game As UI is not configured in the scene.", isError: true);
            return;
        }

        leaveAfterNamedSave = leaveAfterSave;
        saveNameInput.SetTextWithoutNotify(lastSaveAsName ?? BuildDefaultSaveAsName());
        UpdateSaveAsPreview(saveNameInput.text);
        saveModalStatusText.text = string.Empty;
        SetOverwriteConfirmActive(false);
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        saveAsOverlay.SetActive(true);
        saveNameInput.onFocusSelectAll = true;
        saveNameInput.Select();
        saveNameInput.ActivateInputField();
    }

    private void TrySaveAs(bool overwrite)
    {
        RefreshSaveButtonAvailability();
        if (!isSaveAvailable)
        {
            if (saveModalStatusText != null)
            {
                saveModalStatusText.color = DangerColor;
                saveModalStatusText.text = saveUnavailableReason;
            }
            else
            {
                ShowPauseSaveStatus(saveUnavailableReason, isError: true);
            }

            return;
        }

        if (!EnsureSaveAsPanelReady())
        {
            ShowPauseSaveStatus("Save Game As UI is not configured in the scene.", isError: true);
            return;
        }

        string requestedName = saveNameInput != null ? saveNameInput.text : string.Empty;
        if (!overwrite && RoomSaveService.SaveFileExistsForName(requestedName))
        {
            SetOverwriteConfirmActive(true);
            saveModalStatusText.color = DangerColor;
            saveModalStatusText.text = "A save with this name already exists.";
            return;
        }

        if (RoomSaveService.SaveAs(MatchManager.Instance, requestedName, overwrite, out string savedPath, out string message))
        {
            Debug.Log(message);
            saveAsOverlay.SetActive(false);
            if (leaveAfterNamedSave) LeaveMatch();
            else
            {
                lastSaveAsName = Path.GetFileNameWithoutExtension(savedPath);
                saveGameDialog.ShowSaved(lastSaveAsName);
            }
            return;
        }

        Debug.LogWarning(message);
        saveModalStatusText.color = DangerColor;
        saveModalStatusText.text = message;
        RefreshSaveButtonAvailability();
    }

    private void CancelSaveAs()
    {
        if (saveAsOverlay != null)
        {
            saveAsOverlay.SetActive(false);
        }
    }

    private string GetRequestedSaveAsName()
    {
        return saveNameInput != null ? saveNameInput.text : string.Empty;
    }

    private string BuildDefaultSaveAsName()
    {
        MatchManager matchManager = MatchManager.Instance;
        string home = matchManager?.gameData?.gameSettings?.homeTeamName ?? "Home";
        string away = matchManager?.gameData?.gameSettings?.awayTeamName ?? "Away";
        return $"{home} vs {away} {DateTime.Now:yyyy-MM-dd HH-mm}";
    }

    private void UpdateSaveAsPreview(string requestedName)
    {
        if (savePreviewText == null)
        {
            return;
        }

        SetOverwriteConfirmActive(false);
        string path = RoomSaveService.BuildSaveAsPath(requestedName);
        if (string.IsNullOrWhiteSpace(path))
        {
            savePreviewText.text = "Filename preview: -";
            return;
        }

        string fileName = Path.GetFileName(path);
        string existsText = File.Exists(path) ? " (exists)" : string.Empty;
        savePreviewText.text = $"Filename preview: {fileName}{existsText}";
    }

    private void BindSaveUiReferences()
    {
        if (pausePanel != null && pauseSaveStatusText == null)
        {
            pauseSaveStatusText = FindChildComponent<TextMeshProUGUI>(pausePanel.transform, "SaveStatusText");
        }

        if (saveAsOverlay == null)
        {
            saveAsOverlay = FindChildObject(transform.root, "SaveAsOverlay");
        }

        if (saveAsOverlay == null)
        {
            return;
        }

        Transform overlayTransform = saveAsOverlay.transform;
        saveNameInput ??= FindChildComponent<TMP_InputField>(overlayTransform, "SaveNameInput");
        savePreviewText ??= FindChildComponent<TextMeshProUGUI>(overlayTransform, "FilenamePreview");
        saveModalStatusText ??= FindChildComponent<TextMeshProUGUI>(overlayTransform, "SaveStatus");
        overwriteConfirmPanel ??= FindChildObject(overlayTransform, "OverwriteConfirm");
        saveAsSaveButton ??= FindChildComponent<Button>(overlayTransform, "SaveButton");
        saveAsCancelButton ??= FindChildComponent<Button>(overlayTransform, "CancelButton");
        overwriteReplaceButton ??= FindChildComponent<Button>(overlayTransform, "ReplaceButton");
        overwriteCancelButton ??= FindChildComponent<Button>(overlayTransform, "CancelOverwriteButton");
    }

    private void BindEditSettingsUiReferences()
    {
        if (editSettingsPanel == null)
        {
            editSettingsPanel = FindChildObject(transform.root, "EditSettingsPanel");
        }

        if (editSettingsPanel == null)
        {
            return;
        }

        Transform panelTransform = editSettingsPanel.transform;
        captureLogFileButton ??= FindChildComponent<Button>(panelTransform, "CaptureLogFileButton");
        editSettingsBackButton ??= FindChildComponent<Button>(panelTransform, "EditSettingsBackButton");
        logFileStatusText ??= FindChildComponent<TextMeshProUGUI>(panelTransform, "LogFileStatusText");
        editTiebreakerDropdown ??= FindChildComponent<TMP_Dropdown>(panelTransform, "EditTiebreakerDropdown");
        editPlayerAssistanceDropdown ??= FindChildComponent<TMP_Dropdown>(panelTransform, "EditPlayerAssistanceDropdown");
        editWeatherDropdown ??= FindChildComponent<TMP_Dropdown>(panelTransform, "EditWeatherDropdown");
        editFixtureLightingDropdown ??= FindChildComponent<TMP_Dropdown>(panelTransform, "EditFixtureLightingDropdown");
        editBallColorDropdown ??= FindChildComponent<TMP_Dropdown>(panelTransform, "EditBallColorDropdown");
        editHomeKitDropdown ??= FindChildComponent<TMP_Dropdown>(panelTransform, "EditHomeKitDropdown");
        editAwayKitDropdown ??= FindChildComponent<TMP_Dropdown>(panelTransform, "EditAwayKitDropdown");
        editHomeGKKitDropdown ??= FindChildComponent<TMP_Dropdown>(panelTransform, "EditHomeGKKitDropdown");
        editAwayGKKitDropdown ??= FindChildComponent<TMP_Dropdown>(panelTransform, "EditAwayGKKitDropdown");
    }

    private void BindTacticalNoteUiReferences()
    {
        addTacticalNoteButton ??= pausePanel != null
            ? FindChildComponent<Button>(pausePanel.transform, "AddTacticalNoteButton")
            : null;
        tacticalNoteOverlay ??= FindChildObject(transform.root, "HumanShadowNotePanel");
        if (tacticalNoteOverlay == null)
        {
            return;
        }

        Transform panelTransform = tacticalNoteOverlay.transform;
        tacticalNoteInput ??= FindChildComponent<TMP_InputField>(panelTransform, "TacticalNoteInput");
        tacticalNoteDecisionText ??= FindChildComponent<TextMeshProUGUI>(panelTransform, "DecisionSummaryText");
        tacticalNoteStatusText ??= FindChildComponent<TextMeshProUGUI>(panelTransform, "TacticalNoteStatusText");
        saveTacticalNoteButton ??= FindChildComponent<Button>(panelTransform, "SaveTacticalNoteButton");
        cancelTacticalNoteButton ??= FindChildComponent<Button>(panelTransform, "CancelTacticalNoteButton");
    }

    private void ConfigureTacticalNoteUi()
    {
        if (addTacticalNoteButton != null)
        {
            addTacticalNoteButton.onClick.AddListener(OnAddTacticalNoteButtonClicked);
        }

        if (saveTacticalNoteButton != null)
        {
            saveTacticalNoteButton.onClick.AddListener(OnSaveTacticalNoteButtonClicked);
        }

        if (cancelTacticalNoteButton != null)
        {
            cancelTacticalNoteButton.onClick.AddListener(OnCancelTacticalNoteButtonClicked);
        }

        if (tacticalNoteOverlay != null)
        {
            tacticalNoteOverlay.SetActive(false);
        }
    }

    private void OpenTacticalNoteOverlay()
    {
        if (tacticalNoteOverlay == null)
        {
            Debug.LogWarning("Human Shadow note panel is not present in the Room scene.");
            return;
        }

        RefreshTacticalNoteUi();
        pausePanel.SetActive(false);
        tacticalNoteOverlay.SetActive(true);
        if (tacticalNoteInput != null)
        {
            tacticalNoteInput.Select();
            tacticalNoteInput.ActivateInputField();
        }
    }

    private void CloseTacticalNoteOverlay()
    {
        if (tacticalNoteOverlay != null)
        {
            tacticalNoteOverlay.SetActive(false);
        }

        if (pausePanel != null && isPaused)
        {
            pausePanel.SetActive(true);
        }
    }

    private void RefreshTacticalNoteUi()
    {
        // Fetch on each opening, including actions made since the previous note.
        var latest = RoomAIDecisionTraceService.GetLatestDecisions(5);
        tacticalNoteDecisionIds.Clear();
        var summary = new System.Text.StringBuilder("Latest decisions — reference a number in your note:\n");
        foreach (var entry in latest)
        {
            tacticalNoteDecisionIds.Add(entry.decisionNumber);
            summary.AppendLine($"#{entry.decisionNumber} · {entry.clockDisplay} · {entry.expectedTeam} · {FormatTacticalNoteAction(entry)}");
        }
        if (addTacticalNoteButton != null)
        {
            addTacticalNoteButton.interactable = true;
        }

        if (saveTacticalNoteButton != null)
        {
            saveTacticalNoteButton.interactable = true;
        }

        if (tacticalNoteDecisionText != null)
        {
            tacticalNoteDecisionText.text = latest.Count > 0 ? summary.ToString() : "No decisions recorded yet. You can still add a match note.";
        }

        ShowTacticalNoteStatus(
            "Identify the decision number(s) and explain your tactical observation.",
            isError: false);
    }

    private static string FormatTacticalNoteAction(RoomAIDecisionTraceEntry entry)
    {
        string PlayerName(string key)
        {
            var player = MatchManager.Instance?.playerTokenManager?.allTokens?.FirstOrDefault(token => token != null
                && MatchManager.GetStableTokenKey(token) == key);
            return string.IsNullOrWhiteSpace(player?.playerName) ? key : player.playerName;
        }
        if (entry?.dribbleStopHex != null && !string.IsNullOrWhiteSpace(entry.dribbleStopTokenKey)
            && entry.dribblePaceForfeited >= 0)
            return $"{PlayerName(entry.dribbleStopTokenKey)} ends at ({entry.dribbleStopHex.x}, {entry.dribbleStopHex.z}); "
                + $"{entry.dribblePaceForfeited} Pace forfeited"
                + (entry.dribbleSnapshotDeclined ? "; Snapshot declined" : string.Empty);
        string action = entry?.selectedAction ?? entry?.humanSelectedAction ?? "Unknown action";
        action = System.Text.RegularExpressions.Regex.Replace(action,
            @"\((-?\d+),\s*0,\s*(-?\d+)\)", "($1, $2)");
        var selected = entry?.alternatives?.FirstOrDefault(candidate => candidate != null && candidate.selected);
        if (selected?.step != nameof(RoomDecisionStep.ChooseTarget) || string.IsNullOrWhiteSpace(selected.actorTokenKey))
            return action;
        return $"{PlayerName(selected.actorTokenKey)}: {action}";
    }

    private void ShowTacticalNoteStatus(string message, bool isError)
    {
        if (tacticalNoteStatusText == null)
        {
            return;
        }

        tacticalNoteStatusText.text = message ?? string.Empty;
        tacticalNoteStatusText.color = isError ? DangerColor : CardStatusColor;
    }

    private void EnsureGameplayInputConsumers()
    {
        GameplayInputConsumer.Ensure(pausePanel, blocksGameplayWhileActive: true);
        GameplayInputConsumer.Ensure(saveAsOverlay, blocksGameplayWhileActive: true);
        GameplayInputConsumer.Ensure(overwriteConfirmPanel, blocksGameplayWhileActive: true);
        GameplayInputConsumer.Ensure(editSettingsPanel, blocksGameplayWhileActive: true);
        GameplayInputConsumer.Ensure(tacticalNoteOverlay, blocksGameplayWhileActive: true);
    }

    private void ConfigureSaveUi()
    {
        if (saveNameInput != null)
        {
            saveNameInput.onValueChanged.AddListener(UpdateSaveAsPreview);
            saveNameInput.onSubmit.AddListener(_ =>
            {
                if (saveAsOverlay.activeSelf && saveAsSaveButton.isActiveAndEnabled && saveAsSaveButton.IsInteractable())
                    saveAsSaveButton.onClick.Invoke();
            });
        }

        if (saveAsSaveButton != null)
        {
            saveAsSaveButton.onClick.AddListener(OnSaveAsSaveButtonClicked);
        }

        if (saveAsCancelButton != null)
        {
            saveAsCancelButton.onClick.AddListener(OnSaveAsCancelButtonClicked);
        }

        if (overwriteReplaceButton != null)
        {
            overwriteReplaceButton.onClick.AddListener(OnOverwriteReplaceButtonClicked);
        }

        if (overwriteCancelButton != null)
        {
            overwriteCancelButton.onClick.AddListener(OnOverwriteCancelButtonClicked);
        }

        SetOverwriteConfirmActive(false);

        if (saveAsOverlay != null)
        {
            saveAsOverlay.SetActive(false);
        }

        RefreshSaveButtonAvailability();
    }

    private void EnsureEditSettingsUi()
    {
        BindEditSettingsUiReferences();

        if (!HasEditSettingsUiReferences(out string missingReferences))
        {
            Debug.LogError($"Edit Settings UI is missing scene-authored references: {missingReferences}. Run CounterAttack/Room/Ensure Pause Menu Edit Settings Panel in edit mode.");
        }

        if (editSettingsPanel != null)
        {
            editSettingsPanel.SetActive(false);
        }
    }

    private bool HasEditSettingsUiReferences(out string missingReferences)
    {
        List<string> missing = new();
        AddMissingReference(missing, editSettingsPanel, nameof(editSettingsPanel));
        AddMissingReference(missing, captureLogFileButton, nameof(captureLogFileButton));
        AddMissingReference(missing, editSettingsBackButton, nameof(editSettingsBackButton));
        AddMissingReference(missing, logFileStatusText, nameof(logFileStatusText));
        AddMissingReference(missing, editTiebreakerDropdown, nameof(editTiebreakerDropdown));
        AddMissingReference(missing, editPlayerAssistanceDropdown, nameof(editPlayerAssistanceDropdown));
        AddMissingReference(missing, editWeatherDropdown, nameof(editWeatherDropdown));
        AddMissingReference(missing, editFixtureLightingDropdown, nameof(editFixtureLightingDropdown));
        AddMissingReference(missing, editBallColorDropdown, nameof(editBallColorDropdown));
        AddMissingReference(missing, editHomeKitDropdown, nameof(editHomeKitDropdown));
        AddMissingReference(missing, editAwayKitDropdown, nameof(editAwayKitDropdown));
        AddMissingReference(missing, editHomeGKKitDropdown, nameof(editHomeGKKitDropdown));
        AddMissingReference(missing, editAwayGKKitDropdown, nameof(editAwayGKKitDropdown));

        missingReferences = string.Join(", ", missing);
        return missing.Count == 0;
    }

    private static void AddMissingReference<T>(List<string> missing, T reference, string fieldName) where T : UnityEngine.Object
    {
        if (reference == null)
        {
            missing.Add(fieldName);
        }
    }

    private void ConfigureEditSettingsUi()
    {
        foreach (var dropdown in new[] { editHomeKitDropdown, editAwayKitDropdown, editHomeGKKitDropdown, editAwayGKKitDropdown })
        {
            var scroll = dropdown != null && dropdown.template != null
                ? dropdown.template.GetComponentInChildren<ScrollRect>(true) : null;
            if (scroll != null) scroll.scrollSensitivity = CreateNewGameManager.KitDropdownScrollSensitivity;
        }
        ConfigureEditSettingsDropdownListeners();

        if (captureLogFileButton != null)
        {
            captureLogFileButton.onClick.AddListener(OnCaptureLogFileButtonClicked);
        }

        if (editSettingsBackButton != null)
        {
            editSettingsBackButton.onClick.AddListener(OnEditSettingsBackButtonClicked);
        }

        ClearLogFileStatus();
    }

    private void ConfigureEditSettingsDropdownListeners()
    {
        ConfigureEditSettingsDropdownListener(editTiebreakerDropdown);
        ConfigureEditSettingsDropdownListener(editPlayerAssistanceDropdown);
        ConfigureEditSettingsDropdownListener(editWeatherDropdown);
        ConfigureEditSettingsDropdownListener(editFixtureLightingDropdown);
        ConfigureEditSettingsDropdownListener(editBallColorDropdown);
        ConfigureEditSettingsDropdownListener(editHomeKitDropdown);
        ConfigureEditSettingsDropdownListener(editAwayKitDropdown);
        ConfigureEditSettingsDropdownListener(editHomeGKKitDropdown);
        ConfigureEditSettingsDropdownListener(editAwayGKKitDropdown);
    }

    private void ConfigureEditSettingsDropdownListener(TMP_Dropdown dropdown)
    {
        if (dropdown == null)
        {
            return;
        }

        dropdown.onValueChanged.RemoveListener(OnEditSettingsDropdownChanged);
        dropdown.onValueChanged.AddListener(OnEditSettingsDropdownChanged);
    }

    private void ShowPauseSaveStatus(string message, bool isError)
    {
        BindSaveUiReferences();
        if (pauseSaveStatusText == null)
        {
            return;
        }

        pauseSaveStatusText.color = isError ? DangerColor : CardStatusColor;
        pauseSaveStatusText.text = message;
    }

    private void ClearPauseSaveStatus()
    {
        BindSaveUiReferences();
        if (pauseSaveStatusText != null)
        {
            pauseSaveStatusText.text = string.Empty;
        }
    }

    private void ShowLogFileStatus(string message, bool isError)
    {
        BindEditSettingsUiReferences();
        if (logFileStatusText == null)
        {
            return;
        }

        logFileStatusText.color = isError ? DangerColor : CardStatusColor;
        logFileStatusText.text = message;
    }

    private void ClearLogFileStatus()
    {
        BindEditSettingsUiReferences();
        if (logFileStatusText != null)
        {
            logFileStatusText.text = string.Empty;
        }
    }

    private void LateUpdate()
    {
        if (pausePanel != null && pausePanel.activeInHierarchy) RefreshPauseActionColors();
    }

    internal void RefreshPauseActionColors()
    {
        if (substitutionsButton != null)
        {
            substitutionsLabel ??= substitutionsButton.transform.Find("MaskContainer")?.GetComponentInChildren<TMP_Text>(true)
                ?? substitutionsButton.GetComponentInChildren<TMP_Text>(true);
            if (substitutionsLabel != null) substitutionsLabel.color = substitutionsButton.IsInteractable() ? CardStatusColor : new Color32(150, 160, 170, 255);
        }
        if (saveMatchButton != null)
        {
            saveMatchLabel ??= saveMatchButton.transform.Find("MaskContainer")?.GetComponentInChildren<TMP_Text>(true)
                ?? saveMatchButton.GetComponentInChildren<TMP_Text>(true);
            if (saveMatchLabel != null) saveMatchLabel.color = saveMatchButton.IsInteractable() ? CardStatusColor : new Color32(150, 160, 170, 255);
        }
        if (saveMatchAsButton != null)
        {
            saveMatchAsLabel ??= saveMatchAsButton.transform.Find("MaskContainer")?.GetComponentInChildren<TMP_Text>(true)
                ?? saveMatchAsButton.GetComponentInChildren<TMP_Text>(true);
            if (saveMatchAsLabel != null) saveMatchAsLabel.color = saveMatchAsButton.IsInteractable() ? CardStatusColor : new Color32(150, 160, 170, 255);
        }
    }

    private void RefreshSaveButtonAvailability()
    {
        MatchManager matchManager = MatchManager.Instance;
        isSaveAvailable = !CampaignRoomMatch.IsComplete && matchManager != null
            && matchManager.CanCreateRuntimeSnapshot(out saveUnavailableReason);
        if (CampaignRoomMatch.IsComplete)
            saveUnavailableReason = "This campaign match has already finished.";
        else if (matchManager == null)
        {
            saveUnavailableReason = "MatchManager is not available.";
        }

        if (saveMatchButton != null)
        {
            saveMatchButton.interactable = isSaveAvailable;
        }

        if (saveMatchAsButton != null)
        {
            saveMatchAsButton.interactable = isSaveAvailable && !CampaignRoomMatch.IsActive;
        }
        RefreshPauseActionColors();
    }

    private void SetOverwriteConfirmActive(bool isActive)
    {
        if (overwriteConfirmPanel != null)
        {
            overwriteConfirmPanel.SetActive(isActive);
        }

        if (saveAsSaveButton != null)
        {
            saveAsSaveButton.gameObject.SetActive(!isActive);
        }

        if (saveAsCancelButton != null)
        {
            saveAsCancelButton.gameObject.SetActive(!isActive);
        }
    }

    private bool EnsureSaveAsPanelReady()
    {
        BindSaveUiReferences();
        bool ready = saveAsOverlay != null
            && saveNameInput != null
            && savePreviewText != null
            && saveModalStatusText != null
            && overwriteConfirmPanel != null
            && saveAsSaveButton != null
            && saveAsCancelButton != null
            && overwriteReplaceButton != null
            && overwriteCancelButton != null;

        if (!ready)
        {
            Debug.LogError("Save Game As UI is missing scene-authored references. Check SaveAsOverlay under Canvas.");
        }

        return ready;
    }

    internal void RefreshSpectatorSettings()
    {
        BindEditSettingsUiReferences();
        ClearLogFileStatus();
        RefreshEditSettingsControls(readOnly: true);
        foreach (var dropdown in new[] { editTiebreakerDropdown, editPlayerAssistanceDropdown,
                     editWeatherDropdown, editFixtureLightingDropdown, editBallColorDropdown,
                     editHomeKitDropdown, editAwayKitDropdown, editHomeGKKitDropdown, editAwayGKKitDropdown })
        {
            if (dropdown != null) dropdown.interactable = false;
        }

        if (captureLogFileButton != null) captureLogFileButton.interactable = false;
    }

    private void RefreshEditSettingsControls(bool readOnly = false)
    {
        MatchManager matchManager = MatchManager.Instance;
        MatchManager.GameSettings settings = matchManager?.gameData?.gameSettings;
        if (settings == null)
        {
            ShowLogFileStatus("Match settings are not available.", isError: true);
            return;
        }

        suppressEditSettingsEvents = true;
        try
        {
            RefreshEditKitPresetLists(settings);
            PopulateEditDropdown(editTiebreakerDropdown, GetTiebreakerOptions(settings), settings.tiebreaker);
            PopulateEditDropdown(editPlayerAssistanceDropdown, PlayerAssistanceLabels, GetPlayerAssistanceLabel(settings.playerAssistance));
            PopulateEditDropdown(editWeatherDropdown, new List<string> { "Clear", "Rain", "Snow" }, settings.weatherConditions);
            PopulateEditDropdown(editFixtureLightingDropdown, FixtureLightingOptions.Labels, FixtureLightingOptions.Label(settings.fixtureLighting));
            string normalizedBallColor = GetValidBallColorForWeather(settings.weatherConditions, settings.ballColor);
            PopulateEditDropdown(editBallColorDropdown, GetBallColorOptions(settings.weatherConditions), normalizedBallColor);
            PopulateEditKitDropdowns(settings);

            bool campaign = matchManager.gameData.campaignMatch != null;
            foreach (var dropdown in new[] { editWeatherDropdown, editFixtureLightingDropdown, editBallColorDropdown,
                         editHomeKitDropdown, editAwayKitDropdown, editHomeGKKitDropdown, editAwayGKKitDropdown })
                if (dropdown != null) dropdown.interactable = !readOnly && !campaign;

            if (readOnly) return;
            if (campaign)
                ShowLogFileStatus("Weather, kickoff lighting, ball and kits are set by the campaign.", isError: false);

            if (!campaign && !string.Equals(settings.ballColor, normalizedBallColor, StringComparison.OrdinalIgnoreCase))
            {
                settings.ballColor = normalizedBallColor;
                matchManager?.ApplyLiveGameSettingsChanges();
            }

            bool canChangeTiebreaker = matchManager == null || matchManager.CanChangeTiebreaker();
            if (editTiebreakerDropdown != null)
            {
                editTiebreakerDropdown.interactable = canChangeTiebreaker;
            }

            if (!canChangeTiebreaker)
            {
                ShowLogFileStatus(campaign ? "The campaign fixture sets the tiebreaker."
                    : "Tiebreaker is locked after full regulation time has ended.", isError: false);
            }
        }
        finally
        {
            suppressEditSettingsEvents = false;
        }

        if (matchManager.gameData.campaignMatch == null && !ValidateEditKitSelection(out string validationMessage))
        {
            ShowLogFileStatus(validationMessage, isError: true);
        }
    }

    private void RefreshEditKitPresetLists(MatchManager.GameSettings settings)
    {
        List<TokenKitPreset> allPresets = TokenKitCatalog.GetSelectablePresets().Where(preset => preset != null).ToList();
        editOutfieldKitPresets = allPresets
            .Where(preset => !IsGoalkeeperKitPreset(preset))
            .ToList();
        editGkKitPresets = allPresets
            .Where(IsGoalkeeperKitPreset)
            .ToList();

        if (IsInternationalMatch(settings))
        {
            editHomeKitPresets = GetInternationalTeamKitPresets(settings.homeTeamName);
            editAwayKitPresets = GetInternationalTeamKitPresets(settings.awayTeamName);
        }
        else
        {
            editHomeKitPresets = editOutfieldKitPresets;
            editAwayKitPresets = editOutfieldKitPresets;
        }
    }

    private static bool IsGoalkeeperKitPreset(TokenKitPreset preset)
    {
        return preset != null && preset.Id.StartsWith("gk", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsInternationalMatch(MatchManager.GameSettings settings)
    {
        return settings != null
            && string.Equals(settings.matchType, "International", StringComparison.OrdinalIgnoreCase);
    }

    private IReadOnlyList<TokenKitPreset> GetInternationalTeamKitPresets(string teamName)
    {
        if (string.IsNullOrWhiteSpace(teamName))
        {
            return editOutfieldKitPresets;
        }

        List<TokenKitPreset> teamKits = editOutfieldKitPresets
            .Where(preset => string.Equals(preset.DisplayName, teamName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(preset.DisplayName, $"{teamName} Away", StringComparison.OrdinalIgnoreCase))
            .ToList();

        return teamKits.Count > 0 ? teamKits : editOutfieldKitPresets;
    }

    private static List<string> GetTiebreakerOptions(MatchManager.GameSettings settings)
    {
        bool fullLengthTwoHalfMatch = settings != null
            && Mathf.Clamp(settings.halfDuration, 15, 60) == 45
            && Mathf.Clamp(settings.numberOfHalfs, 1, 2) == 2;

        return fullLengthTwoHalfMatch
            ? new List<string> { "Extra Time & Penalties", "Penalties", "Extra Time", "None" }
            : new List<string> { "Penalties", "None" };
    }

    private static List<string> GetBallColorOptions(string weather)
    {
        return string.Equals(weather, "Snow", StringComparison.OrdinalIgnoreCase)
            ? new List<string> { "Orange" }
            : new List<string> { "White", "Orange", "Yellow" };
    }

    private static string GetValidBallColorForWeather(string weather, string selectedColor)
    {
        List<string> options = GetBallColorOptions(weather);
        int selectedIndex = options.FindIndex(option => string.Equals(option, selectedColor, StringComparison.OrdinalIgnoreCase));
        return options[selectedIndex >= 0 ? selectedIndex : 0];
    }

    private static string GetPlayerAssistanceLabel(int playerAssistance)
    {
        int index = Mathf.Clamp(playerAssistance, 1, 3) - 1;
        return PlayerAssistanceLabels[index];
    }

    private static int GetPlayerAssistanceValue(string label, int fallbackValue)
    {
        int labelIndex = PlayerAssistanceLabels.FindIndex(option => string.Equals(option, label, StringComparison.OrdinalIgnoreCase));
        if (labelIndex >= 0)
        {
            return labelIndex + 1;
        }

        return int.TryParse(label, out int numericValue)
            ? Mathf.Clamp(numericValue, 1, 3)
            : Mathf.Clamp(fallbackValue, 1, 3);
    }

    private static void PopulateEditDropdown(TMP_Dropdown dropdown, List<string> options, string selectedValue)
    {
        if (dropdown == null)
        {
            return;
        }

        dropdown.ClearOptions();
        dropdown.AddOptions(options);
        int selectedIndex = options.FindIndex(option => string.Equals(option, selectedValue, StringComparison.OrdinalIgnoreCase));
        dropdown.SetValueWithoutNotify(selectedIndex >= 0 ? selectedIndex : 0);
        dropdown.RefreshShownValue();
    }

    private void PopulateEditKitDropdowns(MatchManager.GameSettings settings)
    {
        bool labelOwnership = MatchManager.Instance.gameData.campaignMatch == null
            && CounterAttack.Online.OnlineRoomSession.Current == null;
        PopulateEditKitDropdown(editHomeKitDropdown, editHomeKitPresets, settings.homeKit, labelOwnership, "10");
        PopulateEditKitDropdown(editAwayKitDropdown, editAwayKitPresets, settings.awayKit, labelOwnership, "10");
        PopulateEditKitDropdown(editHomeGKKitDropdown, editGkKitPresets, settings.homeGKKit, labelOwnership, "1");
        PopulateEditKitDropdown(editAwayGKKitDropdown, editGkKitPresets, settings.awayGKKit, labelOwnership, "1");
    }

    private static void PopulateEditKitDropdown(TMP_Dropdown dropdown, IReadOnlyList<TokenKitPreset> presets,
        string selectedKit, bool labelOwnership, string sampleNumber)
    {
        if (dropdown == null)
        {
            return;
        }

        int selectedIndex = FindEditKitIndex(presets, selectedKit);
        List<string> options = presets.Select((preset, index) => labelOwnership && index != selectedIndex
            ? OfflineContentAccess.Label(preset.DisplayName, preset.EntitlementId)
            : preset.DisplayName).ToList();
        dropdown.ClearOptions();
        dropdown.AddOptions(options);
        dropdown.SetValueWithoutNotify(selectedIndex >= 0 ? selectedIndex : 0);
        dropdown.RefreshShownValue();
        KitDropdownPreview.Bind(dropdown, presets, sampleNumber);
    }

    private static int FindEditKitIndex(IReadOnlyList<TokenKitPreset> presets, string selectedKit)
    {
        if (presets == null || presets.Count == 0 || string.IsNullOrWhiteSpace(selectedKit))
        {
            return -1;
        }

        TokenKitPreset selectedPreset = TokenKitCatalog.GetPresetByIdOrAlias(selectedKit);
        for (int i = 0; i < presets.Count; i++)
        {
            TokenKitPreset preset = presets[i];
            if (preset == null)
            {
                continue;
            }

            if (selectedPreset != null && string.Equals(preset.Id, selectedPreset.Id, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }

            if (string.Equals(preset.DisplayName, selectedKit, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private void OnEditSettingsDropdownChanged(int _)
    {
        if (suppressEditSettingsEvents)
        {
            return;
        }

        ApplyEditSettingsFromControls();
    }

    private void ApplyEditSettingsFromControls()
    {
        MatchManager matchManager = MatchManager.Instance;
        MatchManager.GameSettings settings = matchManager?.gameData?.gameSettings;
        if (settings == null)
        {
            ShowLogFileStatus("Match settings are not available.", isError: true);
            return;
        }

        bool campaign = matchManager.gameData.campaignMatch != null;
        if (!campaign)
        {
            suppressEditSettingsEvents = true;
            try
            {
                string selectedWeather = GetDropdownText(editWeatherDropdown);
                string selectedBallColor = GetValidBallColorForWeather(selectedWeather, GetDropdownText(editBallColorDropdown));
                PopulateEditDropdown(editBallColorDropdown, GetBallColorOptions(selectedWeather), selectedBallColor);
                RefreshEditKitPresetLists(settings);
            }
            finally
            {
                suppressEditSettingsEvents = false;
            }

            if (!ValidateEditKitSelection(out string validationMessage))
            {
                suppressEditSettingsEvents = true;
                try
                {
                    PopulateEditKitDropdowns(settings);
                }
                finally
                {
                    suppressEditSettingsEvents = false;
                }
                ShowLogFileStatus(validationMessage, isError: true);
                return;
            }
        }

        bool tiebreakerLocked = matchManager != null && !matchManager.CanChangeTiebreaker();
        if (!tiebreakerLocked)
        {
            settings.tiebreaker = GetDropdownText(editTiebreakerDropdown);
        }

        settings.playerAssistance = GetPlayerAssistanceValue(GetDropdownText(editPlayerAssistanceDropdown), settings.playerAssistance);

        if (!campaign)
        {
            string appliedWeather = GetDropdownText(editWeatherDropdown);
            settings.weatherConditions = appliedWeather;
            settings.fixtureLighting = FixtureLightingOptions.FromIndex(editFixtureLightingDropdown != null ? editFixtureLightingDropdown.value : 0);
            settings.ballColor = GetValidBallColorForWeather(appliedWeather, GetDropdownText(editBallColorDropdown));
            settings.homeKit = GetSelectedEditKitDisplayName(editHomeKitDropdown, editHomeKitPresets);
            settings.awayKit = GetSelectedEditKitDisplayName(editAwayKitDropdown, editAwayKitPresets);
            settings.homeGKKit = GetSelectedEditKitDisplayName(editHomeGKKitDropdown, editGkKitPresets);
            settings.awayGKKit = GetSelectedEditKitDisplayName(editAwayGKKitDropdown, editGkKitPresets);
            if (OfflineContentAccess.Enabled) PopulateEditKitDropdowns(settings);
        }

        matchManager?.ApplyLiveGameSettingsChanges();
        ShowLogFileStatus(
            tiebreakerLocked && !campaign
                ? "Settings updated. Tiebreaker remains locked after full regulation time."
                : "Settings updated.",
            isError: false);
    }

    private bool ValidateEditKitSelection(out string validationMessage)
    {
        validationMessage = string.Empty;
        TokenKitPreset home = GetSelectedEditKitPreset(editHomeKitDropdown, editHomeKitPresets);
        TokenKitPreset away = GetSelectedEditKitPreset(editAwayKitDropdown, editAwayKitPresets);
        TokenKitPreset homeGk = GetSelectedEditKitPreset(editHomeGKKitDropdown, editGkKitPresets);
        TokenKitPreset awayGk = GetSelectedEditKitPreset(editAwayGKKitDropdown, editGkKitPresets);

        var settings = MatchManager.Instance?.gameData?.gameSettings;
        if (OfflineContentAccess.Enabled && settings != null && CounterAttack.Online.OnlineRoomSession.Current == null)
        {
            validationMessage = OfflineContentAccess.KitChangeError(home, settings.homeKit);
            if (validationMessage.Length == 0) validationMessage = OfflineContentAccess.KitChangeError(away, settings.awayKit);
            if (validationMessage.Length == 0) validationMessage = OfflineContentAccess.KitChangeError(homeGk, settings.homeGKKit);
            if (validationMessage.Length == 0) validationMessage = OfflineContentAccess.KitChangeError(awayGk, settings.awayGKKit);
            if (validationMessage.Length > 0) return false;
        }

        var outfieldSimilarity = TokenKitCatalog.GetSimilarityBreakdown(home?.Id, away?.Id);
        validationMessage = CreateNewGameManager.ValidateSelectedKits(home, away, homeGk, awayGk, outfieldSimilarity);
        return string.IsNullOrWhiteSpace(validationMessage);
    }

    private static string GetDropdownText(TMP_Dropdown dropdown)
    {
        if (dropdown == null || dropdown.options.Count == 0)
        {
            return string.Empty;
        }

        int index = Mathf.Clamp(dropdown.value, 0, dropdown.options.Count - 1);
        return dropdown.options[index].text;
    }

    private static TokenKitPreset GetSelectedEditKitPreset(TMP_Dropdown dropdown, IReadOnlyList<TokenKitPreset> presets)
    {
        if (dropdown == null || presets == null || presets.Count == 0)
        {
            return null;
        }

        int index = Mathf.Clamp(dropdown.value, 0, presets.Count - 1);
        return presets[index];
    }

    private static string GetSelectedEditKitDisplayName(TMP_Dropdown dropdown, IReadOnlyList<TokenKitPreset> presets)
    {
        return GetSelectedEditKitPreset(dropdown, presets)?.DisplayName ?? GetDropdownText(dropdown);
    }

    private static T FindChildComponent<T>(Transform root, string childName) where T : Component
    {
        if (root == null)
        {
            return null;
        }

        foreach (T component in root.GetComponentsInChildren<T>(includeInactive: true))
        {
            if (component.name == childName)
            {
                return component;
            }
        }

        return null;
    }

    private static GameObject FindChildObject(Transform root, string childName)
    {
        if (root == null)
        {
            return null;
        }

        foreach (Transform child in root.GetComponentsInChildren<Transform>(includeInactive: true))
        {
            if (child.name == childName)
            {
                return child.gameObject;
            }
        }

        return null;
    }

    public void EditSettings()
    {
        BindEditSettingsUiReferences();
        EnsureEditSettingsUi();
        if (!HasEditSettingsUiReferences(out string missingReferences))
        {
            ShowPauseSaveStatus($"Edit Settings UI is not configured in the scene: {missingReferences}.", isError: true);
            return;
        }

        ClearPauseSaveStatus();
        ClearLogFileStatus();

        if (pausePanel != null)
        {
            pausePanel.SetActive(false);
        }

        if (editSettingsPanel != null)
        {
            editSettingsPanel.SetActive(true);
        }

        RefreshEditSettingsControls();

        MatchManager.Instance?.SetPauseMenuOpen(true);
        isPaused = true;
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        Debug.Log("Entering Edit Settings Mode.");
    }

    public void CloseEditSettingsPanel()
    {
        bool wasOpen = editSettingsPanel != null && editSettingsPanel.activeSelf;
        if (editSettingsPanel != null)
        {
            editSettingsPanel.SetActive(false);
        }

        if (pausePanel != null)
        {
            pausePanel.SetActive(true);
        }

        RefreshSaveButtonAvailability();
        substitutionMenuManager?.RefreshOpenButtonState();
        if (wasOpen) MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
    }

    public void CaptureLogFile()
    {
        MatchManager matchManager = MatchManager.Instance;
        if (matchManager == null)
        {
            ShowLogFileStatus("MatchManager is not available.", isError: true);
            return;
        }

        if (matchManager.CaptureLiveLogFile(
            openFolder: true,
            out string captureFolderPath,
            out string capturedFilePath,
            out string message))
        {
            string capturedText = string.IsNullOrWhiteSpace(capturedFilePath)
                ? captureFolderPath
                : capturedFilePath;
            ShowLogFileStatus($"{message}\n{capturedText}", isError: false);
            Debug.Log(message);
            return;
        }

        Debug.LogWarning(message);
        ShowLogFileStatus(message, isError: true);
    }

    public void BackToMainMenuInGame()
    {
        RefreshSaveButtonAvailability();
        if (!isSaveAvailable && !CampaignRoomMatch.IsActive)
        {
            LeaveMatch();
            return;
        }

        leaveMatchConfirmation.Show(SaveAndLeaveMatch, LeaveMatch);
    }

    private void SaveAndLeaveMatch()
    {
        if (!TrySaveMatch(out _, out string message, out bool needsName))
        {
            if (needsName)
            {
                leaveMatchConfirmation.Close(playBackCue: false);
                OpenSaveNamePanel(leaveAfterSave: true);
                return;
            }

            Debug.LogWarning(message);
            leaveMatchConfirmation.ShowError(message);
            return;
        }

        Debug.Log(message);
        LeaveMatch();
    }

    private void LeaveMatch()
    {
        if (CampaignRoomMatch.TryReturn()) return;
        MatchManager.Instance?.SetPauseMenuOpen(false);
        MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
        SceneManager.LoadScene("MainMenu");
    }
}
