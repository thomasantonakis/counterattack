using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CounterAttack.Online;

public class CreateLoadRoomManager : MonoBehaviour
{
    private static readonly Color RowTextColor = new(0.9137255f, 0.9647059f, 0.9568627f, 1f);
    private const string CreateNewGameSceneName = "CreateNewGameScene";
    private const string MainMenuSceneName = "MainMenu";
    private const string CreatedAtColumn = "CreatedAt";
    private const string LastActivityAtColumn = "LastActivityAt";
    [SerializeField] private MenuConfirmation quitConfirmation;

    [Header("Create / Load")]
    [SerializeField] private TextMeshProUGUI headerText;
    [SerializeField] private TextMeshProUGUI createNewButtonText;
    [SerializeField] private TextMeshProUGUI loadButtonText;

    [Header("Load Browser")]
    [SerializeField] private GameObject loadBrowserOverlay;
    [SerializeField] private TextMeshProUGUI loadBrowserTitleText;
    [SerializeField] private Transform headerRow;
    [SerializeField] private Transform rowsContent;
    [SerializeField] private GameObject previewRow;
    [SerializeField] private TextMeshProUGUI emptyStateText;
    [SerializeField] private Button loadBrowserCancelButton;
    [SerializeField] private ScrollRect loadBrowserScrollRect;
    [SerializeField] private TextMeshProUGUI loadBrowserStatusText;
    [SerializeField] private TextMeshProUGUI saveFolderPathText;

    [Header("Campaign Load Column Widths")]
    [SerializeField, Min(1f)] private float campaignFormatWidth = 360f;
    [SerializeField, Min(1f)] private float campaignTeamNameWidth = 520f;
    [SerializeField, Min(1f)] private float campaignMatchDayWidth = 192f;
    [SerializeField, Min(1f)] private float campaignCreatedAtWidth = 256f;
    [SerializeField, Min(1f)] private float campaignDeleteWidth = 160f;

    private static readonly SaveColumnDefinition[] DefaultColumns =
    {
        new("Teams", "Saved Game Name", 520f),
        new("Score", "Score", 192f),
        new("Clock", "Time", 192f),
        new(CreatedAtColumn, "Created at", 256f),
        new(LastActivityAtColumn, "Last activity", 256f),
        new("MatchDuration", "Duration", 192f),
        new("Tie", "Tie", 128f),
        new("Delete", "Delete", 160f),
        //new("Status", "Status", 126f)
    };

    private string selectedGameMode = ApplicationManager.HotSeatGameMode;
    private string sortColumn = LastActivityAtColumn;
    private bool sortDescending = true;

    private SaveColumnDefinition[] CampaignColumns => new SaveColumnDefinition[]
    {
        new("Score", "Format", campaignFormatWidth),
        new("Teams", "Team Name", campaignTeamNameWidth),
        new("Clock", "Match Day", campaignMatchDayWidth),
        new(CreatedAtColumn, "Created at", campaignCreatedAtWidth),
        new("Delete", "Delete", campaignDeleteWidth)
    };

    private static bool openCampaignBrowser;
    private bool campaignBrowser;
    private CampaignSaveStore campaignStore;
    private static bool openOnlineBrowser;
    private bool onlineBrowser;
    private OnlineCheckpointStore onlineStore;
    private static readonly SaveColumnDefinition[] OnlineColumns =
    {
        new("CreatedAt", "Save name", 380f),
        new("Teams", "Teams", 510f),
        new("Score", "Score", 136f),
        new("Clock", "Time", 168f),
        new("LastActivityAt", "Saved", 320f)
    };

    public static void OpenOnlineBrowser()
    {
        openOnlineBrowser = true;
        SceneManager.LoadScene("CreateLoadRoom");
    }

    public static void OpenCampaignBrowser()
    {
        openCampaignBrowser = true;
        SceneManager.LoadScene("CreateLoadRoom");
    }

    private void Awake()
    {
        campaignBrowser = openCampaignBrowser;
        openCampaignBrowser = false;
        if (campaignBrowser)
        {
            sortColumn = CreatedAtColumn;
            FindSceneObject("MenuCard_SinglePlayer")?.SetActive(false);
        }
        onlineBrowser = openOnlineBrowser;
        openOnlineBrowser = false;
        ResolveSelectedGameMode();
        BindCreateLoadReferences();
        BindLoadBrowserReferences();
        ConfigureLoadBrowser();
        ApplyModeLabels();
        CloseLoadBrowser();
    }

    private void Start()
    {
        if (onlineBrowser || campaignBrowser) LoadRoom();
    }

    public void CreateNewRoom()
    {
        ApplicationManager.EnsureInstanceExists();
        ApplicationManager.Instance.SetSelectedRoomGameMode(selectedGameMode);
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        SceneManager.LoadScene(CreateNewGameSceneName);
    }

    public void LoadRoom()
    {
        if (!EnsureLoadBrowserReady())
        {
            return;
        }

        loadBrowserOverlay.SetActive(true);
        if (saveFolderPathText != null)
        {
            var folder = campaignBrowser ? CampaignStore.FolderPath
                : onlineBrowser ? (onlineStore ??= new OnlineCheckpointStore()).FolderPath
                : ApplicationManager.Instance.GetSaveFolderPath();
            saveFolderPathText.text = $"{(campaignBrowser ? "Saved campaigns" : "Saved games")} folder\n{folder}";
        }
        if (loadBrowserStatusText != null) loadBrowserStatusText.text = string.Empty;
        RebuildSaveRows();
        if (campaignBrowser) loadBrowserCancelButton.Select();
        if (!onlineBrowser) MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        Debug.Log($"Opening {(campaignBrowser ? "campaign" : selectedGameMode)} save browser");
    }

    public void BackToMainMenu()
    {
        if (campaignBrowser)
        {
            MainMenuManager.ReturnToCampaignMenu();
            return;
        }
        MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
        SceneManager.LoadScene(onlineBrowser ? OnlineModeMenu.SceneName : MainMenuSceneName);
    }
    
    public void ExitGameFromCreateLoadRoom()
    {
        quitConfirmation.ShowQuit();
    }

    private void ResolveSelectedGameMode()
    {
        if (campaignBrowser) return;
        if (onlineBrowser)
        {
            selectedGameMode = ApplicationManager.OnlineGameMode;
            return;
        }
        ApplicationManager.EnsureInstanceExists();
        string requestedMode = ApplicationManager.Instance.SelectedRoomGameMode;
        selectedGameMode = string.IsNullOrWhiteSpace(requestedMode)
            ? ApplicationManager.HotSeatGameMode
            : requestedMode;
        ApplicationManager.Instance.SetSelectedRoomGameMode(selectedGameMode);
    }

    private void BindCreateLoadReferences()
    {
        createNewButtonText ??= FindButtonLabel("Create New Room Game");
        loadButtonText ??= FindButtonLabel("Load Room Game");
    }

    private void ApplyModeLabels()
    {
        if (campaignBrowser)
        {
            if (loadBrowserTitleText != null) loadBrowserTitleText.text = "Load Campaign";
            return;
        }
        string modeLabel = GetModeDisplayName();
        if (headerText != null)
        {
            headerText.text = $"{modeLabel}";
        
        }
        if (createNewButtonText != null)
        {
            createNewButtonText.text = $"Create New {modeLabel} Game";
        }

        if (loadButtonText != null)
        {
            loadButtonText.text = $"Load {modeLabel} Game";
        }

        if (loadBrowserTitleText != null)
        {
            loadBrowserTitleText.text = $"Load {modeLabel} Match";
        }
    }

    private string GetModeDisplayName()
    {
        return string.IsNullOrWhiteSpace(selectedGameMode)
            ? ApplicationManager.HotSeatGameMode
            : selectedGameMode.Trim();
    }

    private bool EnsureLoadBrowserReady()
    {
        ResolveSelectedGameMode();
        BindCreateLoadReferences();
        BindLoadBrowserReferences();
        ConfigureLoadBrowser();
        ApplyModeLabels();

        bool ready = loadBrowserOverlay != null
            && headerRow != null
            && rowsContent != null
            && previewRow != null
            && emptyStateText != null
            && loadBrowserCancelButton != null
            && loadBrowserScrollRect != null;

        if (!ready)
        {
            Debug.LogError("Room save browser is not wired. Add RoomLoadBrowser to the CreateLoadRoom scene and assign CreateLoadRoomManager load browser references.");
        }

        return ready;
    }

    private void BindLoadBrowserReferences()
    {
        if (loadBrowserOverlay == null)
        {
            loadBrowserOverlay = FindSceneObject("RoomLoadBrowser");
        }

        if (loadBrowserOverlay == null)
        {
            return;
        }

        loadBrowserTitleText ??= FindChildComponent<TextMeshProUGUI>(loadBrowserOverlay.transform, "Title");
        headerRow ??= FindChildComponent<RectTransform>(loadBrowserOverlay.transform, "HeaderRow");
        rowsContent ??= FindChildComponent<RectTransform>(loadBrowserOverlay.transform, "Content");
        previewRow ??= FindChildTransform(loadBrowserOverlay.transform, "PreviewRow")?.gameObject;
        emptyStateText ??= FindChildComponent<TextMeshProUGUI>(loadBrowserOverlay.transform, "EmptyState");
        loadBrowserCancelButton ??= FindChildComponent<Button>(loadBrowserOverlay.transform, "CancelButton");
        loadBrowserScrollRect ??= FindChildComponent<ScrollRect>(loadBrowserOverlay.transform, "SaveScroll");
        loadBrowserStatusText ??= FindChildComponent<TextMeshProUGUI>(loadBrowserOverlay.transform, "LoadStatus");
    }

    private void ConfigureLoadBrowser()
    {
        if (loadBrowserCancelButton != null)
        {
            loadBrowserCancelButton.onClick.RemoveListener(CancelLoadBrowser);
            loadBrowserCancelButton.onClick.AddListener(CancelLoadBrowser);
        }
    }

    private void CancelLoadBrowser()
    {
        if (campaignBrowser)
        {
            MainMenuManager.ReturnToCampaignMenu();
            return;
        }
        if (loadBrowserOverlay != null && loadBrowserOverlay.activeSelf) MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
        if (onlineBrowser) SceneManager.LoadScene(OnlineModeMenu.SceneName);
        else CloseLoadBrowser();
    }

    private void CloseLoadBrowser()
    {
        if (loadBrowserOverlay != null)
        {
            loadBrowserOverlay.SetActive(false);
        }
    }

    private void RebuildSaveRows()
    {
        if (!EnsureLoadBrowserReady())
        {
            return;
        }

        List<SaveColumnLayout> columnLayouts = GetColumnLayouts();
        SynchronizeHeaderRow(columnLayouts);
        ClearGeneratedRows();

        if (previewRow != null)
        {
            previewRow.SetActive(false);
        }

        if (campaignBrowser)
        {
            RebuildCampaignRows(columnLayouts);
            RebuildRowsLayout();
            return;
        }

        if (onlineBrowser)
        {
            RebuildOnlineRows(columnLayouts);
            RebuildRowsLayout();
            return;
        }
        List<RoomSaveSummary> summaries = RoomSaveService.GetEligibleSaveSummaries(selectedGameMode);
        Debug.Log($"{selectedGameMode} load browser found {summaries.Count} eligible save file(s).");
        emptyStateText.text = summaries.Count == 0
            ? $"No eligible {GetModeDisplayName()} save files found."
            : string.Empty;

        foreach (RoomSaveSummary summary in SortSaves(summaries))
        {
            CreateSaveRow(summary.FileName, columnLayouts, key => GetColumnValue(summary, key),
                () => SelectSave(summary), () => DeleteSave(summary));
        }

        RebuildRowsLayout();
    }

    public void SortByCreatedDate() => ChangeSort(CreatedAtColumn);

    public void SortByModifiedDate() => ChangeSort(LastActivityAtColumn);

    private void ChangeSort(string column)
    {
        sortDescending = sortColumn != column || !sortDescending;
        sortColumn = column;
        RebuildSaveRows();
    }

    private IEnumerable<RoomSaveSummary> SortSaves(IEnumerable<RoomSaveSummary> summaries)
    {
        Func<RoomSaveSummary, DateTime> date = sortColumn == CreatedAtColumn
            ? summary => summary.CreatedSortUtc
            : summary => summary.LastActivitySortUtc;
        return sortDescending ? summaries.OrderByDescending(date) : summaries.OrderBy(date);
    }

    private CampaignSaveStore CampaignStore => campaignStore ??= new CampaignSaveStore();

    private void RebuildCampaignRows(IReadOnlyList<SaveColumnLayout> columns)
    {
        try
        {
            var saves = CampaignStore.Browse(out int unreadable);
            emptyStateText.text = saves.Count == 0 ? "No saved campaigns found." : string.Empty;
            if (unreadable > 0) ShowCampaignStatus($"Skipped {unreadable} damaged or unsupported campaign save(s).", false);
            var ordered = sortDescending ? saves.OrderByDescending(row => row.Save.CreatedUtc)
                : saves.OrderBy(row => row.Save.CreatedUtc);
            foreach (var (slot, save) in ordered)
            {
                string Value(string key) => key switch
                {
                    "Teams" => save.Setup.TeamName,
                    "Score" => CampaignSetupRules.FormatName(save.Setup.Format),
                    "Clock" => CampaignHubData.ShortDayName(save.Calendar, save.CurrentMatchDay),
                    CreatedAtColumn => save.CreatedUtc.ToLocalTime().ToString("g"),
                    _ => string.Empty
                };
                CreateSaveRow(slot.ToString("N"), columns, Value,
                    () => SelectCampaign(slot), () => DeleteCampaign(slot));
            }
        }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error))
        {
            emptyStateText.text = "Could not read campaign saves.";
            Debug.LogWarning(error.Message);
        }
    }

    private void SelectCampaign(Guid slot)
    {
        try { CampaignSession.Open(slot, CampaignStore.Load(slot)); }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error))
        {
            ShowCampaignStatus("Could not load campaign.", false);
            Debug.LogWarning(error.Message);
        }
    }

    private void DeleteCampaign(Guid slot)
    {
        try
        {
            CampaignStore.Delete(slot);
            RebuildSaveRows();
            ShowCampaignStatus("Campaign deleted.", true);
        }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error))
        {
            ShowCampaignStatus("Could not delete campaign.", false);
            Debug.LogWarning(error.Message);
        }
    }

    private void ShowCampaignStatus(string message, bool success)
    {
        if (loadBrowserStatusText == null) return;
        loadBrowserStatusText.text = message;
        loadBrowserStatusText.color = success ? RowTextColor : new Color(1f, .55f, .5f);
    }

    private void RebuildOnlineRows(IReadOnlyList<SaveColumnLayout> columns)
    {
        try
        {
            onlineStore ??= new OnlineCheckpointStore();
            var saves = onlineStore.Browse(out int unreadable);
            emptyStateText.text = saves.Count == 0 ? "No compatible online saves on this device." : "";
            if (loadBrowserStatusText != null)
                loadBrowserStatusText.text = unreadable == 0
                    ? "Select a save to host its resume lobby."
                    : $"{unreadable} unsupported or damaged save(s) were skipped.";
            var ordered = sortColumn == CreatedAtColumn
                ? sortDescending ? saves.OrderByDescending(save => save.DisplayName) : saves.OrderBy(save => save.DisplayName)
                : sortDescending ? saves.OrderByDescending(save => save.SavedUtc) : saves.OrderBy(save => save.SavedUtc);
            foreach (var save in ordered)
            {
                string Value(string key) => key switch
                {
                    "CreatedAt" => save.DisplayName,
                    "Teams" => save.Teams,
                    "Score" => save.Score,
                    "Clock" => save.Clock,
                    "LastActivityAt" => save.SavedUtc.ToLocalTime().ToString("g"),
                    _ => ""
                };
                CreateSaveRow(save.DisplayName, columns, Value, () =>
                {
                    MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
                    OnlineModeMenu.OpenCheckpointLobby(save.Slot);
                });
            }
        }
        catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException)
        {
            emptyStateText.text = "Could not read online saves on this device.";
        }
    }

    private void CreateSaveRow(string name, IReadOnlyList<SaveColumnLayout> columnLayouts,
        Func<string, string> value, Action select, Action deleteSave = null)
    {
        GameObject row = Instantiate(previewRow, rowsContent, false);
        row.name = $"SaveRow_{name}";
        Button rowButton = row.GetComponent<Button>();
        rowButton.onClick.RemoveAllListeners();
        rowButton.onClick.AddListener(() => select());

        if (onlineBrowser || campaignBrowser) ApplyVisibleColumns(row.transform, columnLayouts);
        foreach (SaveColumnLayout columnLayout in columnLayouts)
        {
            Transform column = FindColumnChild(row.transform, columnLayout.Definition.Key);
            if (column == null)
            {
                Debug.LogError($"Save row template is missing {columnLayout.Definition.Key}Column.");
                Destroy(row);
                return;
            }
            SetColumnWidth(column, columnLayout.Width);
            if (columnLayout.Definition.Key == "Delete")
            {
                var delete = column.GetComponent<UnityEngine.UI.Button>();
                delete.onClick.RemoveAllListeners();
                delete.onClick.AddListener(() => deleteSave?.Invoke());
            }
            else if (column.TryGetComponent(out TextMeshProUGUI label))
            {
                if (onlineBrowser || columnLayout.Definition.Key == "Teams") label.richText = false;
                label.text = value(columnLayout.Definition.Key);
            }
        }
        row.SetActive(true);
    }

    private void DeleteSave(RoomSaveSummary summary)
    {
        bool deleted = RoomSaveService.DeleteManualSave(summary.FilePath, selectedGameMode, out string message);
        RebuildSaveRows();
        if (loadBrowserStatusText != null)
        {
            loadBrowserStatusText.text = message;
            loadBrowserStatusText.color = deleted ? RowTextColor : new Color(1f, .55f, .5f);
        }
        if (!deleted) Debug.LogWarning(message);
    }

    private void SelectSave(RoomSaveSummary summary)
    {
        if (summary == null || string.IsNullOrWhiteSpace(summary.FilePath))
        {
            return;
        }

        ApplicationManager.EnsureInstanceExists();
        ApplicationManager.Instance.SetSelectedRoomGameMode(selectedGameMode);
        if (!RoomSaveService.CreateLoadedRunCopy(summary.FilePath, out string runPath, out string message))
        {
            Debug.LogError(message);
            return;
        }
        ApplicationManager.Instance.SetActiveSaveFilePath(runPath);
        PlayerPrefs.SetString("currentGameSettings", runPath);
        Debug.Log(message);
        PlayerPrefs.Save();
        CloseLoadBrowser();
        ApplicationManager.Instance.PrepareRoomLaunchWithRegularFormation();
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        RoomLoadingScreen.OpenRoom();
    }

    private static string FormatUtc(string value)
    {
        if (DateTime.TryParse(value, out DateTime parsed))
        {
            return parsed.ToUniversalTime().ToString("yyyy-MM-dd HH:mm");
        }

        return string.IsNullOrWhiteSpace(value) ? "-" : value;
    }

    private void RebuildRowsLayout()
    {
        Canvas.ForceUpdateCanvases();

        if (headerRow is RectTransform headerRect)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(headerRect);
        }

        if (rowsContent is RectTransform contentRect)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
        }

        if (loadBrowserScrollRect != null)
        {
            loadBrowserScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    [ContextMenu("Sync Load Browser Table Layout")]
    private void SyncLoadBrowserTableLayout()
    {
        BindLoadBrowserReferences();

        if (headerRow == null || previewRow == null)
        {
            return;
        }

        SynchronizeHeaderRow(GetColumnLayouts());
        RebuildRowsLayout();

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(headerRow.gameObject);
        UnityEditor.EditorUtility.SetDirty(previewRow);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    private List<SaveColumnLayout> GetColumnLayouts()
    {
        if (campaignBrowser) return CampaignColumns.Select(c => new SaveColumnLayout(c, c.DefaultWidth)).ToList();
        if (onlineBrowser) return OnlineColumns.Select(c => new SaveColumnLayout(c, c.DefaultWidth)).ToList();
        List<SaveColumnLayout> columnLayouts = new();
        HashSet<string> includedColumnKeys = new(StringComparer.Ordinal);

        if (previewRow != null)
        {
            foreach (Transform child in previewRow.transform)
            {
                if (!TryGetColumnDefinition(child.name, out SaveColumnDefinition definition)
                    || includedColumnKeys.Contains(definition.Key))
                {
                    continue;
                }

                columnLayouts.Add(new SaveColumnLayout(definition, GetColumnWidth(child, definition.DefaultWidth)));
                includedColumnKeys.Add(definition.Key);
            }
        }

        foreach (SaveColumnDefinition definition in DefaultColumns)
        {
            if (includedColumnKeys.Add(definition.Key))
            {
                columnLayouts.Add(new SaveColumnLayout(definition, definition.DefaultWidth));
            }
        }

        return columnLayouts;
    }

    private void SynchronizeHeaderRow(IReadOnlyList<SaveColumnLayout> columnLayouts)
    {
        if (headerRow == null)
        {
            return;
        }
        if (onlineBrowser || campaignBrowser) ApplyVisibleColumns(headerRow, columnLayouts);

        for (int index = 0; index < columnLayouts.Count; index++)
        {
            SaveColumnLayout columnLayout = columnLayouts[index];
            Transform column = FindColumnChild(headerRow, columnLayout.Definition.Key);
            if (column == null)
            {
                TextMeshProUGUI createdColumn = AddColumn(
                    headerRow,
                    columnLayout.Definition.Header,
                    columnLayout.Width,
                    Color.white,
                    columnLayout.Definition.Key == "Teams" ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center,
                    $"{columnLayout.Definition.Key}Column");
                column = createdColumn.transform;
            }

            column.SetSiblingIndex(index);
            SetColumnWidth(column, columnLayout.Width);

            if (column.TryGetComponent(out TextMeshProUGUI label))
            {
                label.text = Application.isPlaying && columnLayout.Definition.Key == sortColumn
                    ? $"{columnLayout.Definition.Header} {(sortDescending ? "▼" : "▲")}"
                    : columnLayout.Definition.Header;
            }
        }
    }

    private static void ApplyVisibleColumns(Transform parent, IReadOnlyList<SaveColumnLayout> columns)
    {
        foreach (Transform child in parent)
            child.gameObject.SetActive(TryGetColumnDefinition(child.name, out var definition)
                && columns.Any(column => column.Definition.Key == definition.Key));
        for (int i = 0; i < columns.Count; i++)
            FindColumnChild(parent, columns[i].Definition.Key)?.SetSiblingIndex(i);
    }

    private static Transform FindColumnChild(Transform parent, string columnKey)
    {
        foreach (Transform child in parent)
        {
            if (TryGetColumnDefinition(child.name, out SaveColumnDefinition definition)
                && definition.Key == columnKey)
            {
                return child;
            }
        }

        return null;
    }

    private static float GetColumnWidth(Transform column, float fallbackWidth)
    {
        if (column.TryGetComponent(out LayoutElement layoutElement) && layoutElement.preferredWidth > 0f)
        {
            return layoutElement.preferredWidth;
        }

        if (column is RectTransform rectTransform && rectTransform.sizeDelta.x > 0f)
        {
            return rectTransform.sizeDelta.x;
        }

        return fallbackWidth;
    }

    private static void SetColumnWidth(Transform column, float width)
    {
        LayoutElement layoutElement = column.GetComponent<LayoutElement>();
        if (layoutElement == null)
        {
            layoutElement = column.gameObject.AddComponent<LayoutElement>();
        }

        layoutElement.preferredWidth = width;
    }

    private static bool TryGetColumnDefinition(string columnName, out SaveColumnDefinition definition)
    {
        string normalizedColumnName = NormalizeColumnKey(columnName);
        foreach (SaveColumnDefinition columnDefinition in DefaultColumns)
        {
            if (normalizedColumnName == NormalizeColumnKey(columnDefinition.Key)
                || normalizedColumnName == NormalizeColumnKey(columnDefinition.Header)
                || normalizedColumnName == NormalizeColumnKey($"{columnDefinition.Key}Column")
                || normalizedColumnName == NormalizeColumnKey($"{columnDefinition.Header}Column"))
            {
                definition = columnDefinition;
                return true;
            }
        }

        if (normalizedColumnName == "lastsaved"
            || normalizedColumnName == "lastsavedat"
            || normalizedColumnName == "lastsavedutc"
            || normalizedColumnName == "lastsavedcolumn"
            || normalizedColumnName == "lastsavedatcolumn"
            || normalizedColumnName == "lastsavedutccolumn")
        {
            foreach (SaveColumnDefinition columnDefinition in DefaultColumns)
            {
                if (columnDefinition.Key == LastActivityAtColumn)
                {
                    definition = columnDefinition;
                    return true;
                }
            }
        }

        definition = default;
        return false;
    }

    private static string NormalizeColumnKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        char[] buffer = new char[value.Length];
        int writeIndex = 0;
        foreach (char character in value)
        {
            if (char.IsLetterOrDigit(character))
            {
                buffer[writeIndex] = char.ToLowerInvariant(character);
                writeIndex++;
            }
        }

        return new string(buffer, 0, writeIndex);
    }

    private static string GetColumnValue(RoomSaveSummary summary, string columnKey)
    {
        return columnKey switch
        {
            "Teams" => Path.GetFileNameWithoutExtension(summary.FileName),
            "Clock" => summary.Clock,
            "Score" => summary.Score,
            "HalfLength" => summary.HalfLength,
            "Halves" => summary.Halves,
            "MatchDuration" => summary.MatchDuration,
            "Tie" => summary.Tie,
            CreatedAtColumn => FormatUtc(summary.CreatedUtc),
            "CreatedUtc" => FormatUtc(summary.CreatedUtc),
            LastActivityAtColumn => FormatUtc(summary.LastActivityUtc),
            "LastActivityUtc" => FormatUtc(summary.LastActivityUtc),
            "LastSavedAt" => FormatUtc(summary.LastSavedUtc),
            "LastSavedUtc" => FormatUtc(summary.LastSavedUtc),
            //"Status" => summary.Status,
            _ => string.Empty
        };
    }

    private static TextMeshProUGUI AddColumn(Transform parent, string text, float width, Color color, TextAlignmentOptions alignment, string name = "Column")
    {
        TextMeshProUGUI label = CreateText(name, parent, text, 24f, color, alignment);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.gameObject.AddComponent<LayoutElement>().preferredWidth = width;
        return label;
    }

    private static TextMeshProUGUI CreateText(string name, Transform parent, string text, float fontSize, Color color, TextAlignmentOptions alignment)
    {
        GameObject textObject = CreateRect(name, parent, typeof(TextMeshProUGUI));
        TextMeshProUGUI label = textObject.GetComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        label.characterSpacing = 0f;
        return label;
    }

    private static GameObject CreateRect(string name, Transform parent, params Type[] components)
    {
        Type[] allComponents = new Type[components.Length + 2];
        allComponents[0] = typeof(RectTransform);
        allComponents[1] = typeof(CanvasRenderer);
        Array.Copy(components, 0, allComponents, 2, components.Length);
        GameObject gameObject = new(name, allComponents);
        gameObject.transform.SetParent(parent, false);
        return gameObject;
    }

    private static GameObject FindSceneObject(string objectName)
    {
        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include);
        foreach (Canvas canvas in canvases)
        {
            Transform found = FindChildTransform(canvas.transform, objectName);
            if (found != null)
            {
                return found.gameObject;
            }
        }

        return null;
    }

    private static T FindChildComponent<T>(Transform root, string childName) where T : Component
    {
        Transform child = FindChildTransform(root, childName);
        return child == null ? null : child.GetComponent<T>();
    }

    private static TextMeshProUGUI FindButtonLabel(params string[] buttonNames)
    {
        foreach (string buttonName in buttonNames)
        {
            GameObject buttonObject = FindSceneObject(buttonName);
            if (buttonObject == null)
            {
                continue;
            }

            TextMeshProUGUI label = buttonObject.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                return label;
            }
        }

        return null;
    }

    private static Transform FindChildTransform(Transform root, string childName)
    {
        if (root == null)
        {
            return null;
        }

        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == childName)
            {
                return child;
            }
        }

        return null;
    }

    private void ClearGeneratedRows()
    {
        if (rowsContent == null)
        {
            return;
        }

        for (int index = rowsContent.childCount - 1; index >= 0; index--)
        {
            Transform child = rowsContent.GetChild(index);
            if (previewRow != null && child == previewRow.transform)
            {
                continue;
            }

            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
    }

    private readonly struct SaveColumnDefinition
    {
        public SaveColumnDefinition(string key, string header, float defaultWidth)
        {
            Key = key;
            Header = header;
            DefaultWidth = defaultWidth;
        }

        public string Key { get; }
        public string Header { get; }
        public float DefaultWidth { get; }
    }

    private readonly struct SaveColumnLayout
    {
        public SaveColumnLayout(SaveColumnDefinition definition, float width)
        {
            Definition = definition;
            Width = width;
        }

        public SaveColumnDefinition Definition { get; }
        public float Width { get; }
    }
}
