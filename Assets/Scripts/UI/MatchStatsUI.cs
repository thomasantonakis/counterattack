using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using System.Linq;
using System.Collections;
using System.Text;
using System;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine.EventSystems;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class MatchStatsUI : MonoBehaviour
{
    private enum TemplateRowKind
    {
        Header,
        Section,
        Metric,
    }

    private enum ColumnTextAlignment
    {
        Left,
        Center,
        Right,
    }

    private sealed class TemplateRow
    {
        public TemplateRowKind kind;
        public string centerLabel;
    }

    [Serializable]
    private sealed class StatsTemplateRowDefinition
    {
        public TemplateRowKind kind;
        public string centerLabel;

        public StatsTemplateRowDefinition()
        {
        }

        public StatsTemplateRowDefinition(TemplateRowKind kind, string centerLabel)
        {
            this.kind = kind;
            this.centerLabel = centerLabel;
        }

        public TemplateRow ToRuntimeRow()
        {
            return new TemplateRow
            {
                kind = kind,
                centerLabel = centerLabel,
            };
        }
    }

    private sealed class ScoreboardScorerSummary
    {
        public string scorer;
        public List<MatchManager.GoalEvent> goals = new();
        public int earliestMinute;
    }

    private readonly struct ColumnLayout
    {
        public readonly float sidePaddingPx;
        public readonly float monospaceStepPx;
        public readonly int leftChars;
        public readonly int centerChars;
        public readonly int rightChars;
        public readonly int dividerChars;

        public ColumnLayout(float sidePaddingPx, float monospaceStepPx, int leftChars, int centerChars, int rightChars, int dividerChars)
        {
            this.sidePaddingPx = sidePaddingPx;
            this.monospaceStepPx = monospaceStepPx;
            this.leftChars = leftChars;
            this.centerChars = centerChars;
            this.rightChars = rightChars;
            this.dividerChars = dividerChars;
        }
    }

    private sealed class LineupPlayerRow
    {
        public string displayName;
        public PlayerToken liveToken;
        public int jerseyNumber;
        public bool isGoalkeeper;
        public bool isBooked;
        public bool isSentOff;
        public int goals;
        public int assists;
        public int yellowCards;
        public int redCards;
        public int injuries;
        public int subOns;
        public int subOffs;
        public bool isSubbedOff;
        public bool isInjured;
    }

    private sealed class LineupHoverEntry
    {
        public PlayerToken homeToken;
        public PlayerToken awayToken;
    }

    private sealed class LineupHoverRowBounds
    {
        public float topY;
        public float bottomY;
        public LineupHoverEntry entry;
    }

    public TMP_Text statsText;  // Drag the TextMeshPro UI element here
    public TMP_Text homeScorersText;
    public TMP_Text awayScorersText;
    public TMP_Text homeTeamNameText;
    public TMP_Text awayTeamNameText;
    public TMP_Text scoreText;
    [Header("Designer-owned stats fields")]
    [SerializeField] private RectTransform statsGridRoot;
    [SerializeField] private TMP_Text[] homeStatsTexts = new TMP_Text[StatsRowCount];
    [SerializeField] private TMP_Text[] statTitleTexts = new TMP_Text[StatsRowCount];
    [SerializeField] private TMP_Text[] awayStatsTexts = new TMP_Text[StatsRowCount];
    [Header("Designer-owned lineup fields")]
    [SerializeField] private RectTransform lineupsRoot;
    [SerializeField] private MatchStatsLineupLayout lineupLayout;
    [SerializeField] private TMP_Text homeLineupText;
    [SerializeField] private TMP_Text lineupNumberText;
    [SerializeField] private TMP_Text awayLineupText;
    [SerializeField] private TMP_Text[] homeLineupTexts = new TMP_Text[MaxLineupRows];
    [SerializeField] private TMP_Text[] campaignHomeNumberTexts = new TMP_Text[MaxLineupRows];
    [SerializeField] private TMP_Text[] campaignAwayNumberTexts = new TMP_Text[MaxLineupRows];
    [SerializeField] private TMP_Text[] lineupNumberTexts = new TMP_Text[MaxLineupRows];
    [SerializeField] private TMP_Text[] awayLineupTexts = new TMP_Text[MaxLineupRows];
    public RectTransform panel;     // Assign the MatchStatsUI panel here
    public Button toggleButton;     // Assign a small edge button (like "◀"/"▶")
    public float collapsedX = 370f; // Distance off-screen to slide
    public float animationSpeed = 5f;
    public PlayerCard playerCardPrefab;
    public GoalkeeperCard goalkeeperCardPrefab;
    [Header("Hover Card Instances")]
    [SerializeField] private RectTransform hoverCardsRoot;
    [SerializeField] private RectTransform homeHoverCardAnchor;
    [SerializeField] private RectTransform awayHoverCardAnchor;
    [SerializeField] private PlayerCard homeHoverCard;
    [SerializeField] private PlayerCard awayHoverCard;
    [SerializeField] private GoalkeeperCard homeGoalkeeperHoverCard;
    [SerializeField] private GoalkeeperCard awayGoalkeeperHoverCard;
    [Header("Stats Panel Layout")]
    [SerializeField, Range(0f, 0.2f)] private float cardsBottomPadding = 0.01f;
    [SerializeField, Range(0.05f, 0.5f)] private float cardsTopAnchor = 0.25f;
    public float HoverCardsBottomPadding => cardsBottomPadding;
    public float HoverCardsTopAnchor => cardsTopAnchor;
    [SerializeField, Range(0.4f, 1f)] private float previewCardWidthFill = 0.98f;
    [SerializeField, Range(0.4f, 1f)] private float previewCardHeightFill = 0.92f;
    [SerializeField] private GameObject externalScoreboardRoot;
    [Header("Stats Template")]
    [Tooltip("Designer-owned stats layout asset. If empty, UI/MatchStatsTemplate is loaded from Resources.")]
    [SerializeField] private MatchStatsTemplateAsset statsTemplateAsset;
    [Tooltip("Fallback rows used only when no stats template asset is assigned or found in Resources.")]
    [SerializeField] private List<StatsTemplateRowDefinition> statsTemplateRows = BuildDefaultStatsTemplateRows();
    [SerializeField] private bool showLineups = true;
    [SerializeField] private string lineupHeaderLabel = "XI";
    [SerializeField] private ColumnTextAlignment scoreboardLeftColumnAlignment = ColumnTextAlignment.Right;
    [SerializeField] private ColumnTextAlignment scoreboardCenterColumnAlignment = ColumnTextAlignment.Center;
    [SerializeField] private ColumnTextAlignment scoreboardRightColumnAlignment = ColumnTextAlignment.Left;
    [SerializeField] private ColumnTextAlignment lineupLeftColumnAlignment = ColumnTextAlignment.Right;
    [SerializeField] private ColumnTextAlignment lineupCenterColumnAlignment = ColumnTextAlignment.Center;
    [SerializeField] private ColumnTextAlignment lineupRightColumnAlignment = ColumnTextAlignment.Left;

    private bool isExpanded = true;
    private Vector2 onScreenPos;
    private Vector2 offScreenPos;

    private const string HomeColor = "#8FD3FF";
    private const string AwayColor = "#FFBC7A";
    private const string AccentColor = "#F4E7B2";
    private const string MutedColor = "#B8C3D1";
    private const string DividerColor = "#5E6B7F";
    private const string SoftAccentColor = "#D5DFEA";
    private const string NeutralPlayerColor = "#FFFFFF";
    private const string CardYellowColor = "#F4D35E";
    private const string CardRedColor = "#FF6B6B";
    private const int StatsRowCount = 21;
    private const string PlayerCardResourcePath = "UI/Cards/PlayerCard";
    private const string GoalkeeperCardResourcePath = "UI/Cards/GKPlayerCard";
    private static readonly Color PreviewOutfieldFrameColor = new(0.09f, 0.2275f, 0.31f, 1f);
    private static readonly Color PreviewGoalkeeperFrameColor = new(0.3804f, 0.3216f, 0.4667f, 1f);
    private static readonly Color PreviewHighValueColor = new(0.46f, 0.82f, 0.77f, 1f);
    private static readonly Color PreviewMidValueColor = new(0.90f, 0.67f, 0.16f, 1f);
    private static readonly Color PreviewLowValueColor = new(0.88f, 0.37f, 0.34f, 1f);
    private const float SidePaddingRatio = 0.03f;
    private const float ScoreboardSideColumnRatio = 0.41f;
    private const float ScoreboardCenterColumnRatio = 0.18f;
    private const float ScoreboardMonospaceStepPx = 7.25f;
    private const float StatsCenterColumnRatio = 0.50f;
    private const float StatsSideColumnRatio = 0.25f;
    private const float LineupCenterColumnRatio = 0.04f;
    private const float LineupSideColumnRatio = 0.48f;
    private const float MonospaceStepPx = 7.25f;
    private const string LineupColumnGap = "   ";
    private static readonly Regex RichTagRegex = new("<.*?>", RegexOptions.Compiled);
    private static readonly Regex SpriteTagRegex = new("<sprite\\b[^>]*>", RegexOptions.Compiled);
    private readonly List<TemplateRow> templateRows = new();
    private string currentHomeColor = HomeColor;
    private string currentAwayColor = AwayColor;
    private readonly Dictionary<int, LineupHoverEntry> lineupHoverEntries = new();
    private readonly List<LineupHoverRowBounds> lineupHoverRows = new();
    private LineupHoverEntry[] designerLineupHoverEntries = new LineupHoverEntry[MaxLineupRows];
    private ColumnLayout currentLineupLayout;
    private PlayerToken lineupHoveredHomeToken;
    private PlayerToken lineupHoveredAwayToken;
    [SerializeField] private GameInputManager lineupHoverInput;
    private PlayerToken lastHoveredHomeToken;
    private PlayerToken lastHoveredAwayToken;
    private PlayerToken shootoutHomePreview;
    private PlayerToken shootoutAwayPreview;

    private const float TablesTopPadding = 0f;
    private const float CardColumnGap = 0.035f;
    private const float CardPrefabWidth = 330f;
    private const float CardPrefabHeight = 500f;
    private const float PreviewCardBottomInset = 6f;
    private const float PreviewFaceWidth = 286f;
    private const float PreviewFaceHeight = 392f;
    private const float PreviewFaceYOffset = 30f;
    private const float PreviewNameWidth = 238f;
    private const float PreviewNameHeight = 42f;
    private const float PreviewNameY = 158f;
    private const float PreviewCountryWidth = 208f;
    private const float PreviewCountryHeight = 28f;
    private const float PreviewCountryY = 116f;
    private const float PreviewAttributesWidth = 266f;
    private const float PreviewAttributesHeight = 272f;
    private const float PreviewAttributesY = -38f;
    private const float PreviewLogoWidth = 252f;
    private const float PreviewLogoHeight = 36f;
    private const float PreviewLogoY = -220f;
    private const float PreviewRowHeight = 34f;
    private const float PreviewRowLabelWidth = 154f;
    private const float PreviewRowValueWidth = 60f;
    private const float PreviewRowSpacing = 8f;
    private const float PreviewRowValueRightPadding = 6f;
    private const float PreviewValueBadgeSize = 56f;
    private const float PreviewFlagWidth = 28f;
    private const float PreviewFlagHeight = 20f;
    private const float PreviewFlagX = -114f;
    private const int BaselineLineupRowCount = 16;
    private const int MaxLineupRows = 18;
    private const float LineSpacingAdjustmentPerLineupRow = 0.75f;
    private const string StatsTemplateResourcePath = "UI/MatchStatsTemplate";
    private readonly Dictionary<string, string> previewNationalityByOutfieldName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> previewNationalityByGoalkeeperName = new(StringComparer.OrdinalIgnoreCase);
    private bool previewNationalityLookupLoaded;

    private static List<StatsTemplateRowDefinition> BuildDefaultStatsTemplateRows()
    {
        return new List<StatsTemplateRowDefinition>
        {
            new(TemplateRowKind.Section, "ATTACKING"),
            new(TemplateRowKind.Metric, "Total Shots / xG"),
            new(TemplateRowKind.Metric, "On Target / Corners"),
            new(TemplateRowKind.Metric, "Blocked / Off Target"),
            new(TemplateRowKind.Section, "PASSING"),
            new(TemplateRowKind.Metric, "Assists"),
            new(TemplateRowKind.Metric, "Ground (Att./Made)"),
            new(TemplateRowKind.Metric, "Aerial(Att./Trg./Made)"),
            new(TemplateRowKind.Section, "Game Play"),
            new(TemplateRowKind.Metric, "Distance Covered"),
            new(TemplateRowKind.Metric, "Possession"),
            new(TemplateRowKind.Section, "DUELS"),
            new(TemplateRowKind.Metric, "Ground Att. / Won"),
            new(TemplateRowKind.Metric, "Air Att. / Won"),
            new(TemplateRowKind.Section, "DISCIPLINE"),
            new(TemplateRowKind.Metric, "Yellow / Red Cards"),
            new(TemplateRowKind.Metric, "Injuries / Subs Used"),
            new(TemplateRowKind.Section, "OPTA STATS"),
            new(TemplateRowKind.Metric, "xRecoveries / Made"),
            new(TemplateRowKind.Metric, "xDribbles / Made"),
            new(TemplateRowKind.Metric, "xTackles / Made"),
        };
    }

    private void Awake()
    {
        LoadStatsTemplate();
        ApplyRuntimeVisualStyle();
        EnsureExternalScoreboardRoot();
        EnsureHoverCards();

        if (statsText != null)
        {
            statsText.text = string.Empty;
        }

        if (homeScorersText != null)
        {
            homeScorersText.text = string.Empty;
        }

        if (awayScorersText != null)
        {
            awayScorersText.text = string.Empty;
        }
    }

    private void Start()
    {
        onScreenPos = panel.anchoredPosition;
        offScreenPos = new Vector2(collapsedX, onScreenPos.y);
        toggleButton.onClick.AddListener(TogglePanel);
        EnsureHoverCards();
        UpdateToggleGlyph();
        UpdateExternalScoreboardVisibility();
        UpdateStatsUI();
        UpdateScorersDisplay();
        InvokeRepeating(nameof(UpdateStatsUI), 1f, 1f);  // Update UI every second
    }

    private void OnEnable()
    {
        GameInputManager.OnTokenPreviewHover += HandleHoverTokenChanged;
    }

    private void OnDisable()
    {
        GameInputManager.OnTokenPreviewHover -= HandleHoverTokenChanged;
        ClearLineupHoverOverrides();
    }

    private void Update()
    {
        if (RoomInputOwnership.IntroActive) return;
        if (RoomInputOwnership.CardOpen) return;
        bool online = CounterAttack.Online.OnlineRoomSession.Current?.HasInitialData == true;
        if (!online && MatchManager.Instance != null && MatchManager.Instance.IsGameplayInputBlocked)
        {
            UpdateLineupHoverFromStatsText();
            return;
        }

        if ((online || !GameInputManager.IsPresentationModalActive) && Input.GetKeyUp(KeyCode.E)
            && (!online || !CounterAttack.Online.OnlineBoardInput.KeyboardOwnedByUI(KeyCode.E)))
        {
            TogglePanel();
        }

        UpdateLineupHoverFromStatsText();
    }

    private void LateUpdate()
    {
        UpdateHoverCardScale(homeHoverCard, homeHoverCardAnchor);
        UpdateHoverCardScale(awayHoverCard, awayHoverCardAnchor);
        UpdateHoverCardScale(homeGoalkeeperHoverCard, homeHoverCardAnchor);
        UpdateHoverCardScale(awayGoalkeeperHoverCard, awayHoverCardAnchor);
    }

    public void TogglePanel()
    {
        isExpanded = !isExpanded;
        StopAllCoroutines();
        StartCoroutine(SlidePanel(isExpanded ? onScreenPos : offScreenPos));
        UpdateToggleGlyph();
        UpdateExternalScoreboardVisibility();
    }

    public void MoveOffScreenForEndGame()
    {
        if (panel == null)
        {
            return;
        }

        if (offScreenPos == Vector2.zero)
        {
            onScreenPos = panel.anchoredPosition;
            offScreenPos = new Vector2(collapsedX, onScreenPos.y);
        }

        isExpanded = false;
        StopAllCoroutines();
        panel.anchoredPosition = offScreenPos;
        UpdateToggleGlyph();

        EnsureExternalScoreboardRoot();
        if (externalScoreboardRoot != null)
        {
            externalScoreboardRoot.SetActive(false);
        }
    }

    private IEnumerator SlidePanel(Vector2 targetPos)
    {
        while (Vector2.Distance(panel.anchoredPosition, targetPos) > 0.1f)
        {
            float elapsed = CounterAttack.Online.OnlineRoomSession.Current?.IsResuming == true
                ? Time.unscaledDeltaTime : Time.deltaTime;
            panel.anchoredPosition = Vector2.Lerp(panel.anchoredPosition, targetPos, elapsed * animationSpeed);
            yield return null;
        }
        panel.anchoredPosition = targetPos;
    }

    internal void UpdateStatsUI()
    {
        if (MatchManager.Instance == null || MatchManager.Instance.gameData == null)
        {
            statsText.text = "Match data not available";
            return;
        }

        MatchManager.TeamStats homeTeam = MatchManager.Instance.gameData.stats.homeTeamStats;
        MatchManager.TeamStats awayTeam = MatchManager.Instance.gameData.stats.awayTeamStats;

        RefreshTeamColors();

        string homeTeamName = MatchManager.Instance.gameData.gameSettings.homeTeamName;
        string awayTeamName = MatchManager.Instance.gameData.gameSettings.awayTeamName;
        int scoreboardMinCenterChars = PenaltyShootoutPresentation.TryGetDisplayState(MatchManager.Instance, out _) ? 11 : 5;
        ColumnLayout scoreboardLayout = GetColumnLayout(ScoreboardSideColumnRatio, ScoreboardCenterColumnRatio, scoreboardMinCenterChars, false, ScoreboardMonospaceStepPx);
        ColumnLayout statsLayout = GetColumnLayout(StatsSideColumnRatio, StatsCenterColumnRatio, 10);
        ColumnLayout lineupLayout = GetColumnLayout(LineupSideColumnRatio, LineupCenterColumnRatio, 3);
        currentLineupLayout = lineupLayout;
        lineupHoverEntries.Clear();

        if (HasDesignerStatsFields())
        {
            ApplyDesignerStatsTeamColors();
            UpdateDesignerStatsFields(homeTeamName, awayTeamName, homeTeam, awayTeam);
            UpdateDesignerLineupFields(homeTeamName, awayTeamName);
            if (statsText != null)
            {
                statsText.text = string.Empty;
            }

            lineupHoverRows.Clear();
            UpdateScorersDisplay();
            RefreshHoverCards();
            return;
        }

        StringBuilder builder = new();
        int currentLineIndex = 0;
        AppendScoreboard(builder, scoreboardLayout, homeTeamName, awayTeamName, homeTeam.totalGoals, awayTeam.totalGoals, ref currentLineIndex);

        AppendScoreAndStatsRows(builder, statsLayout, homeTeamName, awayTeamName, homeTeam, awayTeam, ref currentLineIndex);

        AppendLineupsTable(builder, lineupLayout, homeTeamName, awayTeamName, ref currentLineIndex);

        statsText.text = builder.ToString().TrimEnd();
        statsText.ForceMeshUpdate();
        RebuildLineupHoverRows();
        UpdateScorersDisplay();
        RefreshHoverCards();
    }

    private bool HasDesignerStatsFields()
    {
        AutoBindDesignerStatsFields();
        return HasCompleteTextArray(homeStatsTexts)
            && HasCompleteTextArray(statTitleTexts)
            && HasCompleteTextArray(awayStatsTexts);
    }

    private static bool HasCompleteTextArray(TMP_Text[] texts)
    {
        return texts != null && texts.Length >= StatsRowCount && texts.Take(StatsRowCount).All(text => text != null);
    }

    private void UpdateDesignerStatsFields(
        string homeTeamName,
        string awayTeamName,
        MatchManager.TeamStats homeTeam,
        MatchManager.TeamStats awayTeam)
    {
        for (int i = 0; i < StatsRowCount; i++)
        {
            string homeValue = string.Empty;
            string centerValue = string.Empty;
            string awayValue = string.Empty;

            if (i < templateRows.Count)
            {
                TemplateRow row = templateRows[i];
                centerValue = row.kind == TemplateRowKind.Header
                    ? $"{homeTeamName} {homeTeam.totalGoals}-{awayTeam.totalGoals} {awayTeamName}"
                    : row.centerLabel;

                if (row.kind == TemplateRowKind.Metric)
                {
                    (homeValue, awayValue, _) = ResolveMetricRow(row.centerLabel, homeTeam, awayTeam);
                }
            }

            SetFieldText(homeStatsTexts, i, homeValue);
            SetFieldText(statTitleTexts, i, centerValue);
            SetFieldText(awayStatsTexts, i, awayValue);
        }
    }

    private void UpdateDesignerLineupFields(string homeTeamName, string awayTeamName)
    {
        AutoBindDesignerLineupFields();
        if (HasDesignerLineupRows())
        {
            UpdateDesignerLineupRowFields();
            return;
        }

        if (homeLineupText == null || lineupNumberText == null || awayLineupText == null)
        {
            return;
        }

        if (!showLineups || MatchManager.Instance == null || MatchManager.Instance.gameData?.rosters == null)
        {
            homeLineupText.text = string.Empty;
            lineupNumberText.text = string.Empty;
            awayLineupText.text = string.Empty;
            return;
        }

        List<LineupPlayerRow> homeLineup = BuildLineupRows(true);
        List<LineupPlayerRow> awayLineup = BuildLineupRows(false);
        int rowCount = Math.Max(homeLineup.Count, awayLineup.Count);
        if (rowCount == 0)
        {
            homeLineupText.text = string.Empty;
            lineupNumberText.text = string.Empty;
            awayLineupText.text = string.Empty;
            return;
        }

        List<string> homeRows = new() { $"<color={currentHomeColor}>{homeTeamName}</color>" };
        List<string> numberRows = new() { $"<color={AccentColor}>{lineupHeaderLabel}</color>" };
        List<string> awayRows = new() { $"<color={currentAwayColor}>{awayTeamName}</color>" };

        for (int index = 0; index < rowCount; index++)
        {
            if (ShouldInsertBenchSeparator(homeLineup, awayLineup, index))
            {
                homeRows.Add(string.Empty);
                numberRows.Add("<color=#5E6B7F>--</color>");
                awayRows.Add(string.Empty);
            }

            LineupPlayerRow homePlayer = index < homeLineup.Count ? homeLineup[index] : null;
            LineupPlayerRow awayPlayer = index < awayLineup.Count ? awayLineup[index] : null;
            homeRows.Add(BuildDesignerLineupSideText(homePlayer, true));
            numberRows.Add($"<color={MutedColor}>{BuildLineupCenterLabel(homePlayer, awayPlayer)}</color>");
            awayRows.Add(BuildDesignerLineupSideText(awayPlayer, false));
        }

        homeLineupText.text = string.Join("\n", homeRows);
        lineupNumberText.text = string.Join("\n", numberRows);
        awayLineupText.text = string.Join("\n", awayRows);
    }

    private bool HasDesignerLineupRows()
    {
        AutoBindDesignerLineupFields();
        return HasCompleteLineupArray(homeLineupTexts)
            && HasCompleteLineupArray(lineupNumberTexts)
            && HasCompleteLineupArray(awayLineupTexts);
    }

    private static bool HasCompleteLineupArray(TMP_Text[] texts)
    {
        return texts != null && texts.Length >= MaxLineupRows && texts.Take(MaxLineupRows).All(text => text != null);
    }

    private void UpdateDesignerLineupRowFields()
    {
        if (!showLineups || MatchManager.Instance == null || MatchManager.Instance.gameData?.rosters == null)
        {
            ClearDesignerLineupRows();
            return;
        }

        List<LineupPlayerRow> homeLineup = BuildLineupRows(true);
        List<LineupPlayerRow> awayLineup = BuildLineupRows(false);
        int rowCount = Mathf.Min(MaxLineupRows, Math.Max(homeLineup.Count, awayLineup.Count));
        lineupLayout?.ApplyRosterSize(rowCount);
        EnsureDesignerLineupHoverEntryCapacity();
        bool campaignNumbers = MatchManager.Instance.gameData.campaignMatch?.UsesDraftJerseys == true;

        for (int index = 0; index < MaxLineupRows; index++)
        {
            LineupPlayerRow homePlayer = index < homeLineup.Count ? homeLineup[index] : null;
            LineupPlayerRow awayPlayer = index < awayLineup.Count ? awayLineup[index] : null;
            bool isVisibleRow = index < rowCount;

            SetLineupField(homeLineupTexts, index, isVisibleRow ? BuildDesignerLineupSideText(homePlayer, true) : string.Empty);
            SetLineupField(lineupNumberTexts, index, isVisibleRow && !campaignNumbers
                ? BuildLineupCenterLabel(homePlayer, awayPlayer) : string.Empty);
            SetLineupField(campaignHomeNumberTexts, index, campaignNumbers && isVisibleRow ? JerseyLabel(homePlayer) : string.Empty);
            SetLineupField(campaignAwayNumberTexts, index, campaignNumbers && isVisibleRow ? JerseyLabel(awayPlayer) : string.Empty);
            SetLineupField(awayLineupTexts, index, isVisibleRow ? BuildDesignerLineupSideText(awayPlayer, false) : string.Empty);

            designerLineupHoverEntries[index] = isVisibleRow
                ? new LineupHoverEntry
                {
                    homeToken = homePlayer?.liveToken,
                    awayToken = awayPlayer?.liveToken,
                }
                : null;
        }
    }

    private void ClearDesignerLineupRows()
    {
        lineupLayout?.ApplyRosterSize(0);
        EnsureDesignerLineupHoverEntryCapacity();
        for (int index = 0; index < MaxLineupRows; index++)
        {
            SetLineupField(homeLineupTexts, index, string.Empty);
            SetLineupField(lineupNumberTexts, index, string.Empty);
            SetLineupField(campaignHomeNumberTexts, index, string.Empty);
            SetLineupField(campaignAwayNumberTexts, index, string.Empty);
            SetLineupField(awayLineupTexts, index, string.Empty);
            designerLineupHoverEntries[index] = null;
        }
    }

    private void EnsureDesignerLineupHoverEntryCapacity()
    {
        if (designerLineupHoverEntries == null || designerLineupHoverEntries.Length != MaxLineupRows)
        {
            designerLineupHoverEntries = new LineupHoverEntry[MaxLineupRows];
        }
    }

    private static string BuildDesignerLineupSideText(LineupPlayerRow player, bool isHomeSide)
    {
        if (player == null)
        {
            return "-";
        }

        string displayName = player.isGoalkeeper ? $"{player.displayName} (GK)" : player.displayName;
        string formattedName = player.isSentOff || player.isSubbedOff
            ? $"<s>{displayName}</s>"
            : displayName;
        return WithLineupMarkers(player, $"<color={GetLineupPlayerColor(player)}>{formattedName}</color>", isHomeSide);
    }

    private static string LineupMarkers(LineupPlayerRow player) =>
        LineupMarkerText(player.subOns > 0 || player.liveToken != null && player.liveToken.wasSubbedOn,
            player.subOffs > 0 || player.isSubbedOff, player.isInjured);

    public static string LineupMarkerText(bool subOn, bool subOff, bool injured)
    {
        string icons = string.Empty;
        if (subOn)
            icons += "<sprite=\"LineupStatusIcons\" name=\"SubOn\">";
        if (subOff)
            icons += "<sprite=\"LineupStatusIcons\" name=\"SubOff\">";
        if (injured)
            icons += "<sprite=\"LineupStatusIcons\" name=\"Injury\">";
        return icons;
    }

    private static string WithLineupMarkers(LineupPlayerRow player, string name, bool isHomeSide)
    {
        string icons = LineupMarkers(player);
        if (icons.Length == 0) return name;
        return isHomeSide ? icons + " " + name : name + " " + icons;
    }

    private static void SetFieldText(TMP_Text[] fields, int index, string value)
    {
        if (fields == null || index < 0 || index >= fields.Length || fields[index] == null)
        {
            return;
        }

        fields[index].text = value ?? string.Empty;
    }

    private static void SetLineupField(TMP_Text[] fields, int index, string value)
    {
        if (fields == null || index < 0 || index >= fields.Length || fields[index] == null)
        {
            return;
        }

        fields[index].text = value ?? string.Empty;
    }

    public string BuildScoreAndStatsRecapText(float textWidthOverride = 0f)
    {
        if (MatchManager.Instance == null || MatchManager.Instance.gameData == null)
        {
            return "Match data not available";
        }

        MatchManager.TeamStats homeTeam = MatchManager.Instance.gameData.stats.homeTeamStats;
        MatchManager.TeamStats awayTeam = MatchManager.Instance.gameData.stats.awayTeamStats;

        RefreshTeamColors();

        string homeTeamName = MatchManager.Instance.gameData.gameSettings.homeTeamName;
        string awayTeamName = MatchManager.Instance.gameData.gameSettings.awayTeamName;
        int scoreboardMinCenterChars = PenaltyShootoutPresentation.TryGetDisplayState(MatchManager.Instance, out _) ? 11 : 5;
        ColumnLayout scoreboardLayout = GetColumnLayout(ScoreboardSideColumnRatio, ScoreboardCenterColumnRatio, scoreboardMinCenterChars, false, ScoreboardMonospaceStepPx, textWidthOverride);
        ColumnLayout statsLayout = GetColumnLayout(StatsSideColumnRatio, StatsCenterColumnRatio, 10, false, MonospaceStepPx, textWidthOverride);

        StringBuilder builder = new();
        int currentLineIndex = 0;
        AppendScoreboard(builder, scoreboardLayout, homeTeamName, awayTeamName, homeTeam.totalGoals, awayTeam.totalGoals, ref currentLineIndex, includeClock: false);
        AppendScoreAndStatsRows(builder, statsLayout, homeTeamName, awayTeamName, homeTeam, awayTeam, ref currentLineIndex);
        return builder.ToString().TrimEnd();
    }

    private void AppendScoreAndStatsRows(
        StringBuilder builder,
        ColumnLayout statsLayout,
        string homeTeamName,
        string awayTeamName,
        MatchManager.TeamStats homeTeam,
        MatchManager.TeamStats awayTeam,
        ref int currentLineIndex)
    {
        foreach (TemplateRow row in templateRows)
        {
            switch (row.kind)
            {
                case TemplateRowKind.Header:
                    AppendLine(builder, BuildHeaderRow(homeTeamName, awayTeamName, homeTeam.totalGoals, awayTeam.totalGoals, statsLayout), ref currentLineIndex);
                    break;
                case TemplateRowKind.Section:
                    AppendLine(builder, BuildSectionRow(row.centerLabel, statsLayout), ref currentLineIndex);
                    break;
                case TemplateRowKind.Metric:
                    (string homeValue, string awayValue, bool emphasize) = ResolveMetricRow(row.centerLabel, homeTeam, awayTeam);
                    AppendLine(builder, BuildMetricRow(homeValue, row.centerLabel, awayValue, statsLayout, emphasize), ref currentLineIndex);
                    break;
            }
        }
    }

    public void UpdateScorersDisplay()
    {
        if (MatchManager.Instance == null || MatchManager.Instance.gameData == null)
        {
            return;
        }

        string homeTeamName = MatchManager.Instance.gameData.gameSettings.homeTeamName;
        string awayTeamName = MatchManager.Instance.gameData.gameSettings.awayTeamName;
        int homeScore = MatchManager.Instance.gameData.stats.homeTeamStats.totalGoals;
        int awayScore = MatchManager.Instance.gameData.stats.awayTeamStats.totalGoals;

        if (homeTeamNameText != null) homeTeamNameText.text = homeTeamName;
        if (awayTeamNameText != null) awayTeamNameText.text = awayTeamName;
        if (scoreText != null) scoreText.text = $"{homeScore}-{awayScore}";

        if (homeScorersText != null)
        {
            homeScorersText.text = homeTeamNameText != null
                ? FormatScorerRows(MatchManager.Instance.homeScorers)
                : BuildScorerPanelText($"{homeTeamName} {homeScore}", MatchManager.Instance.homeScorers);
        }

        if (awayScorersText != null)
        {
            awayScorersText.text = awayTeamNameText != null
                ? FormatScorerRows(MatchManager.Instance.awayScorers)
                : BuildScorerPanelText($"{awayScore} {awayTeamName}", MatchManager.Instance.awayScorers);
        }
    }

    private static string BuildScorerPanelText(string header, List<MatchManager.GoalEvent> scorers)
    {
        string scorerRows = FormatScorerRows(scorers);
        return string.IsNullOrWhiteSpace(scorerRows)
            ? header
            : $"{header}\n{scorerRows}";
    }

    private static string FormatScorerRows(List<MatchManager.GoalEvent> scorers)
    {
        if (scorers == null || scorers.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(
            "\n",
            scorers
                .Where(goal => goal != null && !string.IsNullOrWhiteSpace(goal.scorer))
                .GroupBy(goal => goal.scorer)
                .Select(group => new
                {
                    Scorer = group.Key,
                    Goals = group.OrderBy(goal => goal.minute).ToList(),
                    FirstMinute = group.Min(goal => goal.minute),
                })
                .OrderBy(summary => summary.FirstMinute)
                .ThenBy(summary => summary.Scorer)
                .Select(summary => $"{summary.Scorer} {string.Join(", ", summary.Goals.Select(FormatScorerMinute))}"));
    }

    private static string FormatScorerMinute(MatchManager.GoalEvent goal)
    {
        string minute = FormatScoreMinute(goal);
        return goal != null && goal.isPenalty ? $"{minute} (p)" : minute;
    }

    private void ApplyRuntimeVisualStyle()
    {
        AutoBindDesignerStatsFields();
        AutoBindDesignerLineupFields();
        ApplyDesignerStatsTeamColors();
    }

    private void AutoBindDesignerStatsFields()
    {
        if (statsGridRoot == null)
        {
            statsGridRoot = FindStatsChildRect("StatsGrid");
        }

        BindStatsTextArray(statsGridRoot, "HomeStats", "HomeStat_", ref homeStatsTexts);
        BindStatsTextArray(statsGridRoot, "StatTitles", "StatTitle_", ref statTitleTexts);
        BindStatsTextArray(statsGridRoot, "AwayStats", "AwayStat_", ref awayStatsTexts);
    }

    private void AutoBindDesignerLineupFields()
    {
        if (lineupsRoot == null)
        {
            lineupsRoot = FindDirectChildRect(panel, "Lineups");
        }
        if (lineupLayout == null && lineupsRoot != null)
        {
            lineupLayout = lineupsRoot.GetComponent<MatchStatsLineupLayout>();
        }

        homeLineupText ??= FindNestedText(lineupsRoot, "HomeLineupText");
        lineupNumberText ??= FindNestedText(lineupsRoot, "LineupNumberText");
        awayLineupText ??= FindNestedText(lineupsRoot, "AwayLineupText");
        BindLineupTextArray(lineupsRoot, "HomeLineup_", ref homeLineupTexts);
        BindLineupTextArray(lineupsRoot, "LineupNumber_", ref lineupNumberTexts);
        BindLineupTextArray(lineupsRoot, "AwayLineup_", ref awayLineupTexts);
    }

    private RectTransform FindStatsChildRect(string childName)
    {
        RectTransform statsRoot = statsText != null
            ? statsText.transform as RectTransform
            : FindDirectChildRect(panel, "Stats");
        return FindDirectChildRect(statsRoot, childName);
    }

    private static void BindStatsTextArray(RectTransform root, string columnName, string itemPrefix, ref TMP_Text[] target)
    {
        if (target == null || target.Length != StatsRowCount)
        {
            target = new TMP_Text[StatsRowCount];
        }

        RectTransform column = FindDirectChildRect(root, columnName);
        for (int i = 0; i < StatsRowCount; i++)
        {
            // Bind all three cells by their shared row, repairing duplicate or
            // shuffled inspector references without touching designer layout.
            string cellName = columnName == "HomeStats" ? "HomeStat"
                : columnName == "AwayStats" ? "AwayStat" : "StatTitle";
            TMP_Text rowCell = root != null
                ? root.Find($"StatRow ({i + 1})/{cellName}")?.GetComponent<TMP_Text>() : null;
            if (rowCell != null)
            {
                target[i] = rowCell;
                continue;
            }
            if (target[i] != null)
            {
                continue;
            }

            target[i] = FindNestedText(column, $"{itemPrefix}{i + 1:00}");
        }
    }

    private static void BindLineupTextArray(RectTransform root, string itemPrefix, ref TMP_Text[] target)
    {
        if (target == null || target.Length != MaxLineupRows)
        {
            target = new TMP_Text[MaxLineupRows];
        }

        for (int i = 0; i < MaxLineupRows; i++)
        {
            if (target[i] != null)
            {
                continue;
            }

            target[i] = FindNestedText(root, $"{itemPrefix}{i + 1:00}");
        }
    }

    private static TMP_Text FindNestedText(RectTransform parent, string childName)
    {
        Transform child = FindNamedChild(parent, childName);
        return child != null ? child.GetComponent<TMP_Text>() : null;
    }

    private void ApplyDesignerStatsTeamColors()
    {
        ApplyTextArrayColor(homeStatsTexts, currentHomeColor);
        ApplyTextArrayColor(awayStatsTexts, currentAwayColor);
    }

    private static void ApplyTextArrayColor(TMP_Text[] fields, string htmlColor)
    {
        if (fields == null || !ColorUtility.TryParseHtmlString(htmlColor, out Color color))
        {
            return;
        }

        foreach (TMP_Text field in fields)
        {
            if (field != null)
            {
                field.color = color;
            }
        }
    }

    private static void ConfigureLineupTextArray(TMP_Text[] fields, TextAlignmentOptions alignment)
    {
        if (fields == null)
        {
            return;
        }

        foreach (TMP_Text field in fields)
        {
            ConfigureText(field, alignment);
            if (field != null)
            {
                field.raycastTarget = false;
            }
        }
    }

    private void OnValidate()
    {
        if (Application.isPlaying)
        {
            return;
        }

        AutoBindDesignerStatsFields();
        AutoBindDesignerLineupFields();
    }

    private void EnsureHoverCards()
    {
        if (panel == null)
        {
            return;
        }

        EnsurePlayerCardPrefab();
        EnsureGoalkeeperCardPrefab();
        if (playerCardPrefab == null && goalkeeperCardPrefab == null)
        {
            Debug.LogWarning("Warning: No player card or goalkeeper card prefab assigned. Hover cards will not be displayed.");
            return;
        }

        /* if (hoverCardsRoot == null)
        {
            hoverCardsRoot = FindDirectChildRect(panel, "HoverCardsRoot");
        }

        if (hoverCardsRoot == null)
        {
            hoverCardsRoot = CreateChildRect("HoverCardsRoot", panel);
            hoverCardsRoot.anchorMin = new Vector2(SidePaddingRatio, cardsBottomPadding);
            hoverCardsRoot.anchorMax = new Vector2(1f - SidePaddingRatio, cardsTopAnchor);
            hoverCardsRoot.offsetMin = Vector2.zero;
            hoverCardsRoot.offsetMax = Vector2.zero;
        }

        if (homeHoverCardAnchor == null)
        {
            homeHoverCardAnchor = FindDirectChildRect(hoverCardsRoot, "HomeHoverCardAnchor");
        }

        if (homeHoverCardAnchor == null)
        {
            homeHoverCardAnchor = CreateChildRect("HomeHoverCardAnchor", hoverCardsRoot);
            homeHoverCardAnchor.anchorMin = new Vector2(0f, 0f);
            homeHoverCardAnchor.anchorMax = new Vector2(0.5f - (CardColumnGap * 0.5f), 1f);
            homeHoverCardAnchor.offsetMin = Vector2.zero;
            homeHoverCardAnchor.offsetMax = Vector2.zero;
            homeHoverCardAnchor.gameObject.AddComponent<RectMask2D>();
        }

        if (awayHoverCardAnchor == null)
        {
            awayHoverCardAnchor = FindDirectChildRect(hoverCardsRoot, "AwayHoverCardAnchor");
        }

        if (awayHoverCardAnchor == null)
        {
            awayHoverCardAnchor = CreateChildRect("AwayHoverCardAnchor", hoverCardsRoot);
            awayHoverCardAnchor.anchorMin = new Vector2(0.5f + (CardColumnGap * 0.5f), 0f);
            awayHoverCardAnchor.anchorMax = new Vector2(1f, 1f);
            awayHoverCardAnchor.offsetMin = Vector2.zero;
            awayHoverCardAnchor.offsetMax = Vector2.zero;
            awayHoverCardAnchor.gameObject.AddComponent<RectMask2D>();
        } */

        BindExistingHoverCards();

        if (homeHoverCard == null && playerCardPrefab != null)
        {
            homeHoverCard = Instantiate(playerCardPrefab, homeHoverCardAnchor);
            homeHoverCard.name = "HomeOutfieldHoverCard";
            PrepareHoverCard(homeHoverCard, false);
        }

        if (awayHoverCard == null && playerCardPrefab != null)
        {
            awayHoverCard = Instantiate(playerCardPrefab, awayHoverCardAnchor);
            awayHoverCard.name = "AwayOutfieldHoverCard";
            PrepareHoverCard(awayHoverCard, false);
        }

        if (homeGoalkeeperHoverCard == null && goalkeeperCardPrefab != null)
        {
            homeGoalkeeperHoverCard = Instantiate(goalkeeperCardPrefab, homeHoverCardAnchor);
            homeGoalkeeperHoverCard.name = "HomeGoalkeeperHoverCard";
            PrepareHoverCard(homeGoalkeeperHoverCard, true);
        }

        if (awayGoalkeeperHoverCard == null && goalkeeperCardPrefab != null)
        {
            awayGoalkeeperHoverCard = Instantiate(goalkeeperCardPrefab, awayHoverCardAnchor);
            awayGoalkeeperHoverCard.name = "AwayGoalkeeperHoverCard";
            PrepareHoverCard(awayGoalkeeperHoverCard, true);
        }
    }

    private void BindExistingHoverCards()
    {
        if (homeHoverCard == null)
        {
            homeHoverCard = FindDirectChildComponent<PlayerCard>(homeHoverCardAnchor, "HomeOutfieldHoverCard");
        }

        if (awayHoverCard == null)
        {
            awayHoverCard = FindDirectChildComponent<PlayerCard>(awayHoverCardAnchor, "AwayOutfieldHoverCard");
        }

        if (homeGoalkeeperHoverCard == null)
        {
            homeGoalkeeperHoverCard = FindDirectChildComponent<GoalkeeperCard>(homeHoverCardAnchor, "HomeGoalkeeperHoverCard");
        }

        if (awayGoalkeeperHoverCard == null)
        {
            awayGoalkeeperHoverCard = FindDirectChildComponent<GoalkeeperCard>(awayHoverCardAnchor, "AwayGoalkeeperHoverCard");
        }

        PrepareHoverCard(homeHoverCard, false);
        PrepareHoverCard(awayHoverCard, false);
        PrepareHoverCard(homeGoalkeeperHoverCard, true);
        PrepareHoverCard(awayGoalkeeperHoverCard, true);
    }

    private void EnsureExternalScoreboardRoot()
    {
        if (externalScoreboardRoot != null)
        {
            return;
        }

        ScoreboardManager scoreboardManager = FindObjectsByType<ScoreboardManager>(FindObjectsInactive.Include)
            .FirstOrDefault();

        if (scoreboardManager != null)
        {
            externalScoreboardRoot = scoreboardManager.gameObject;
        }
    }

    private void UpdateExternalScoreboardVisibility()
    {
        EnsureExternalScoreboardRoot();
    }

    private static RectTransform CreateChildRect(string name, RectTransform parent)
    {
        GameObject child = new(name, typeof(RectTransform));
        child.transform.SetParent(parent, false);
        return child.GetComponent<RectTransform>();
    }

    private static RectTransform FindDirectChildRect(RectTransform parent, string childName)
    {
        Transform child = FindNamedChild(parent, childName);
        return child as RectTransform;
    }

    private static T FindDirectChildComponent<T>(RectTransform parent, string childName) where T : Component
    {
        Transform child = FindNamedChild(parent, childName);
        return child != null ? child.GetComponent<T>() : null;
    }

    private void PrepareHoverCard(Component card, bool isGoalkeeper)
    {
        if (card == null)
        {
            return;
        }

        RectTransform anchor = card.transform.parent as RectTransform;
        RectTransform cardRect = card.GetComponent<RectTransform>();
        if (anchor == null || cardRect == null)
        {
            return;
        }

        ApplyPreviewCardTheme(card.gameObject, isGoalkeeper);
        card.gameObject.SetActive(false);
    }

    private float CalculateCardScale(RectTransform anchor, RectTransform cardRect)
    {
        float availableWidth = anchor.rect.width;
        float availableHeight = anchor.rect.height;
        if (availableWidth <= 0f || availableHeight <= 0f)
        {
            return 0.4f;
        }

        float sourceWidth = Mathf.Max(cardRect.rect.width, CardPrefabWidth);
        float sourceHeight = Mathf.Max(cardRect.rect.height, CardPrefabHeight);
        return Mathf.Min(
            (availableWidth * previewCardWidthFill) / sourceWidth,
            (availableHeight * previewCardHeightFill) / sourceHeight);
    }

    public void ShowShootoutContestants(PlayerToken shooter, PlayerToken goalkeeper)
    {
        if (shooter == null || goalkeeper == null) return;
        lineupHoveredHomeToken = null;
        lineupHoveredAwayToken = null;
        lineupHoverInput?.SetLineupHoverToken(null);
        lastHoveredHomeToken = shooter.isHomeTeam ? shooter : goalkeeper;
        lastHoveredAwayToken = shooter.isHomeTeam ? goalkeeper : shooter;
        RefreshHoverCards();
    }

    internal void SetPublishedShootoutContestants(PlayerToken shooter, PlayerToken goalkeeper)
    {
        PlayerToken home = null;
        PlayerToken away = null;
        if (shooter != null && goalkeeper != null)
        {
            home = shooter.isHomeTeam ? shooter : goalkeeper;
            away = shooter.isHomeTeam ? goalkeeper : shooter;
        }

        if (shootoutHomePreview == home && shootoutAwayPreview == away) return;
        shootoutHomePreview = home;
        shootoutAwayPreview = away;
        RefreshHoverCards();
    }

    private void HandleHoverTokenChanged(PlayerToken token, HexCell hex)
    {
        if (RoomInputOwnership.BlocksHover) return;
        if (token == null)
        {
            return;
        }

        if (token.isHomeTeam)
        {
            lastHoveredHomeToken = token;
        }
        else
        {
            lastHoveredAwayToken = token;
        }

        RefreshHoverCards();
    }

    internal PlayerToken PreviewAtScreenPoint(Vector2 position)
    {
        var canvas = GetComponentInParent<Canvas>();
        var camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        return PreviewWithin(homeHoverCardAnchor, homeHoverCard, homeGoalkeeperHoverCard, position, camera)
            ?? PreviewWithin(awayHoverCardAnchor, awayHoverCard, awayGoalkeeperHoverCard, position, camera);
    }

    private static PlayerToken PreviewWithin(RectTransform anchor, PlayerCard player, GoalkeeperCard goalkeeper,
        Vector2 position, Camera camera)
    {
        if (anchor == null || !RectTransformUtility.RectangleContainsScreenPoint(anchor, position, camera))
            return null;
        if (player != null && player.isActiveAndEnabled
            && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)player.transform, position, camera))
            return player.DisplayedToken;
        if (goalkeeper != null && goalkeeper.isActiveAndEnabled
            && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)goalkeeper.transform, position, camera))
            return goalkeeper.DisplayedToken;
        return null;
    }

    private void RefreshHoverCards()
    {
        EnsureHoverCards();
        RefreshHoverCard(homeHoverCard, homeGoalkeeperHoverCard, homeHoverCardAnchor,
            shootoutHomePreview ?? lineupHoveredHomeToken ?? lastHoveredHomeToken, true);
        RefreshHoverCard(awayHoverCard, awayGoalkeeperHoverCard, awayHoverCardAnchor,
            shootoutAwayPreview ?? lineupHoveredAwayToken ?? lastHoveredAwayToken, false);
    }

    private void RefreshHoverCard(PlayerCard outfieldCard, GoalkeeperCard goalkeeperCard, RectTransform anchor, PlayerToken token, bool isHomeTeam)
    {
        if (anchor == null)
        {
            return;
        }


        if (token == null || MatchManager.Instance?.gameData?.gameSettings == null)
        {
            SetHoverCardActive(outfieldCard, false);
            SetHoverCardActive(goalkeeperCard, false);
            return;
        }

        string fallbackLabel = isHomeTeam
            ? MatchManager.Instance.gameData.gameSettings.homeTeamName
            : MatchManager.Instance.gameData.gameSettings.awayTeamName;
        string nationalityLabel = ResolvePreviewNationality(token, fallbackLabel);

        if (token.IsGoalKeeper && goalkeeperCard != null)
        {
            SetHoverCardActive(outfieldCard, false);
            goalkeeperCard.UpdateFromToken(token, nationalityLabel);
            SetHoverCardActive(goalkeeperCard, true);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)goalkeeperCard.transform);
            ApplyPreviewCardTheme(goalkeeperCard.gameObject, true, nationalityLabel);
            return;
        }

        if (outfieldCard != null)
        {
            SetHoverCardActive(goalkeeperCard, false);
            outfieldCard.UpdateFromToken(token, nationalityLabel);
            SetHoverCardActive(outfieldCard, true);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)outfieldCard.transform);
            ApplyPreviewCardTheme(outfieldCard.gameObject, false, nationalityLabel);
            return;
        }

        SetHoverCardActive(goalkeeperCard, false);
    }

    private void EnsurePlayerCardPrefab()
    {
        if (playerCardPrefab != null)
        {
            return;
        }

        playerCardPrefab = Resources.Load<PlayerCard>(PlayerCardResourcePath);
        if (playerCardPrefab != null)
        {
            return;
        }

#if UNITY_EDITOR
        playerCardPrefab = AssetDatabase.LoadAssetAtPath<PlayerCard>("Assets/Prefabs/PlayerCardPrefab.prefab");
#endif
    }

    private void EnsureGoalkeeperCardPrefab()
    {
        if (goalkeeperCardPrefab != null)
        {
            return;
        }

        goalkeeperCardPrefab = Resources.Load<GoalkeeperCard>(GoalkeeperCardResourcePath);
        if (goalkeeperCardPrefab != null)
        {
            return;
        }

#if UNITY_EDITOR
        goalkeeperCardPrefab = AssetDatabase.LoadAssetAtPath<GoalkeeperCard>("Assets/Prefabs/GoalKeeperCardPrefab.prefab");
#endif
    }

    private static void SetHoverCardActive(Component card, bool isActive)
    {
        if (card != null)
        {
            card.gameObject.SetActive(isActive);
        }
    }

    private void UpdateHoverCardScale(Component card, RectTransform anchor)
    {
        if (card == null || anchor == null)
        {
            return;
        }

        RectTransform cardRect = card.GetComponent<RectTransform>();
        if (cardRect == null)
        {
            return;
        }
    }

    private void ApplyPreviewCardTheme(GameObject cardObject, bool isGoalkeeper, string countryLabel = "")
    {
        if (cardObject == null)
        {
            return;
        }

        Image frameImage = cardObject.GetComponent<Image>();
        if (frameImage != null)
        {
            frameImage.color = isGoalkeeper ? PreviewGoalkeeperFrameColor : PreviewOutfieldFrameColor;
        }


        RectTransform flag = FindDescendantComponent<RectTransform>(cardObject.transform, "Flag");
        if (flag != null)
        {
            ConfigurePreviewFlag(flag, countryLabel);
        }

        TMP_Text playerName = FindDescendantComponent<TMP_Text>(cardObject.transform, "PlayerName");
        if (playerName != null)
        {
            /* playerName.color = PreviewNameColor;
            playerName.fontStyle = FontStyles.Bold | FontStyles.Italic;
            playerName.enableAutoSizing = true;
            playerName.fontSizeMin = 26f;
            playerName.fontSizeMax = 40f;
            playerName.characterSpacing = -1.2f;
            playerName.alignment = TextAlignmentOptions.Left;
            playerName.textWrappingMode = TextWrappingModes.NoWrap;
            playerName.overflowMode = TextOverflowModes.Ellipsis;
            if (playerName.rectTransform != null)
            {
                playerName.rectTransform.anchoredPosition = new Vector2(0f, PreviewNameY);
                playerName.rectTransform.sizeDelta = new Vector2(PreviewNameWidth, PreviewNameHeight);
            } */
        }

        TMP_Text country = FindDescendantComponent<TMP_Text>(cardObject.transform, "Country");
        if (country != null)
        {
            /* country.color = PreviewSecondaryColor;
            country.fontStyle = FontStyles.Bold;
            country.enableAutoSizing = true;
            country.fontSizeMin = 17f;
            country.fontSizeMax = 24f;
            country.characterSpacing = 0.35f;
            country.alignment = TextAlignmentOptions.Left;
            country.textWrappingMode = TextWrappingModes.NoWrap;
            country.overflowMode = TextOverflowModes.Ellipsis;
            if (country.rectTransform != null)
            {
                country.rectTransform.anchoredPosition = new Vector2(18f, PreviewCountryY);
                country.rectTransform.sizeDelta = new Vector2(PreviewCountryWidth, PreviewCountryHeight);
            } */
        }

        foreach (TMP_Text text in cardObject.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text == null)
            {
                continue;
            }

            if (text.name.EndsWith("Label", StringComparison.Ordinal))
            {
                /* text.color = PreviewLabelColor;
                text.enableAutoSizing = true;
                text.fontSizeMin = 20f;
                text.fontSizeMax = 28f;
                text.alignment = TextAlignmentOptions.Left;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.overflowMode = TextOverflowModes.Ellipsis;*/
            }
            else if (text.name.EndsWith("Value", StringComparison.Ordinal))
            {
                /* text.color = Color.white;
                text.fontStyle = FontStyles.Bold;
                text.alignment = TextAlignmentOptions.Center;
                text.enableAutoSizing = false;
                text.fontSize = 34f;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.overflowMode = TextOverflowModes.Overflow; */
                UpdateValueBadge(text);
            }
            else if (text.text != null && text.text.IndexOf("counter attack", StringComparison.OrdinalIgnoreCase) >= 0)
            {
               /*  text.color = isGoalkeeper ? new Color(0.92f, 0.89f, 0.96f, 1f) : new Color(0.64f, 0.86f, 1f, 1f);
                text.enableAutoSizing = true;
                text.fontSizeMin = 22f;
                text.fontSizeMax = 30f;
                text.characterSpacing = 2.4f;
                text.alignment = TextAlignmentOptions.Center;
                if (text.rectTransform != null)
                {
                    text.rectTransform.anchoredPosition = new Vector2(0f, PreviewLogoY);
                    text.rectTransform.sizeDelta = new Vector2(PreviewLogoWidth, PreviewLogoHeight);
                } */
            }
        }

        ConfigurePreviewAttributeRows(cardObject.transform, isGoalkeeper);
    }

    private void ConfigurePreviewFlag(RectTransform flag, string country)
    {
        Image flagImage = flag.GetComponent<Image>();
        Sprite flagSprite = flagImage != null ? FlagSpriteProvider.GetFlagSprite(country) : null;
        flag.gameObject.SetActive(flagSprite != null);
        if (flagSprite == null)
        {
            return;
        }


        flagImage.sprite = flagSprite;
        flagImage.color = Color.white;
        flagImage.preserveAspect = true;
        flagImage.raycastTarget = false;
    }

    public string GetInspectionNationality(PlayerToken token) => ResolvePreviewNationality(token, string.Empty);

    private string ResolvePreviewNationality(PlayerToken token, string fallbackLabel)
    {
        if (token == null)
        {
            return fallbackLabel;
        }

        EnsurePreviewNationalityLookupLoaded();
        Dictionary<string, string> lookup = token.IsGoalKeeper
            ? previewNationalityByGoalkeeperName
            : previewNationalityByOutfieldName;

        return lookup.TryGetValue(token.playerName ?? string.Empty, out string nationality)
            && !string.IsNullOrWhiteSpace(nationality)
                ? nationality
                : fallbackLabel;
    }

    private void EnsurePreviewNationalityLookupLoaded()
    {
        if (previewNationalityLookupLoaded)
        {
            return;
        }

        previewNationalityLookupLoaded = true;
        LoadPreviewNationalityLookup("outfield_players", previewNationalityByOutfieldName);
        LoadPreviewNationalityLookup("goalkeepers", previewNationalityByGoalkeeperName);
    }

    private void LoadPreviewNationalityLookup(string resourcePath, Dictionary<string, string> destination)
    {
        TextAsset csvFile = Resources.Load<TextAsset>(resourcePath);
        if (csvFile == null || destination == null)
        {
            return;
        }

        string[] lines = csvFile.text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length <= 1)
        {
            return;
        }

        string[] headers = lines[0].Split(',').Select(header => header.Trim()).ToArray();
        int nameIndex = Array.FindIndex(headers, header => string.Equals(header, "Name", StringComparison.OrdinalIgnoreCase));
        int nationalityIndex = Array.FindIndex(headers, header => string.Equals(header, "Nationality", StringComparison.OrdinalIgnoreCase));
        if (nameIndex < 0 || nationalityIndex < 0)
        {
            return;
        }

        for (int i = 1; i < lines.Length; i++)
        {
            string[] fields = lines[i].Split(',');
            if (fields.Length <= Mathf.Max(nameIndex, nationalityIndex))
            {
                continue;
            }

            string playerName = fields[nameIndex].Trim();
            string nationality = fields[nationalityIndex].Trim();
            if (!string.IsNullOrWhiteSpace(playerName) && !string.IsNullOrWhiteSpace(nationality))
            {
                destination[playerName] = nationality;
            }
        }
    }

    private void ConfigurePreviewAttributeRows(Transform cardRoot, bool isGoalkeeper)
    {
        RectTransform attributes = FindDescendantComponent<RectTransform>(cardRoot, "Attributes");
        if (attributes == null)
        {
            return;
        }


        string[] rowOrder = isGoalkeeper
            ? new[] { "Aerial", "Dribbling", "Pace", "Resilience", "Saving", "Handling", "High Pass" }
            : new[] { "Pace", "Dribbling", "Heading", "High Pass", "Resilience", "Shooting", "Tackling" };
        

        for (int index = 0; index < rowOrder.Length; index++)
        {
            Transform row = FindNamedChild(attributes, rowOrder[index]);
            if (row == null)
            {
                continue;
            }

            row.SetSiblingIndex(index);


            TMP_Text label = row.GetComponentsInChildren<TMP_Text>(true)
                .FirstOrDefault(component => component != null && component.name.EndsWith("Label", StringComparison.Ordinal));
            TMP_Text value = row.GetComponentsInChildren<TMP_Text>(true)
                .FirstOrDefault(component => component != null && component.name.EndsWith("Value", StringComparison.Ordinal));

        }
    }

    private void UpdateValueBadge(TMP_Text valueText)
    {
        if (valueText == null)
        {
            return;
        }

        if (!int.TryParse(valueText.text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedValue))
        {
            return;
        }

        Transform parent = valueText.transform.parent;
        if (parent == null) return;
        var badge = FindDescendantComponent<Image>(parent, $"{valueText.name}Badge");
        if (badge != null) badge.color = GetPreviewValueBadgeColor(parsedValue);
    }

    public static Color GetInspectionAttributeColor(int value) => GetPreviewValueBadgeColor(value);

    internal static Color GetInspectionAttributeColor(float value) => GetPreviewValueBadgeColor(value);

    private static Color GetPreviewValueBadgeColor(float value)
    {
        if (value >= 5)
        {
            return PreviewHighValueColor;
        }

        if (value >= 3)
        {
            return PreviewMidValueColor;
        }

        return PreviewLowValueColor;
    }


    private static T FindDescendantComponent<T>(Transform root, string name) where T : Component
    {
        if (root == null || string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (!string.Equals(child.name, name, StringComparison.Ordinal))
            {
                continue;
            }

            if (child.TryGetComponent(out T component))
            {
                return component;
            }
        }

        return null;
    }

    private static Transform FindNamedChild(Transform parent, string name)
    {
        if (parent == null || string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        foreach (Transform child in parent)
        {
            if (string.Equals(child.name, name, StringComparison.Ordinal))
            {
                return child;
            }
        }

        return null;
    }

    private static void ConfigureText(TMP_Text target, TextAlignmentOptions alignment)
    {
        if (target == null)
        {
            return;
        }

        target.alignment = alignment;
    }

    private void UpdateToggleGlyph()
    {
        Image image = toggleButton != null ? toggleButton.GetComponent<Image>() : null;
        if (image != null)
        {
            float targetZRotation = isExpanded ? 0f : 180f;
            image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, targetZRotation);
        }
    }

    private void LoadStatsTemplate()
    {
        templateRows.Clear();

        MatchStatsTemplateAsset templateAsset = statsTemplateAsset != null
            ? statsTemplateAsset
            : Resources.Load<MatchStatsTemplateAsset>(StatsTemplateResourcePath);
        if (templateAsset != null)
        {
            LoadStatsTemplateAsset(templateAsset);
            if (templateRows.Count > 0)
            {
                return;
            }
        }

        if (statsTemplateRows == null || statsTemplateRows.Count == 0)
        {
            statsTemplateRows = BuildDefaultStatsTemplateRows();
        }

        foreach (StatsTemplateRowDefinition row in statsTemplateRows)
        {
            if (row == null || string.IsNullOrWhiteSpace(row.centerLabel))
            {
                continue;
            }

            templateRows.Add(row.ToRuntimeRow());
        }

        if (templateRows.Count == 0)
        {
            foreach (StatsTemplateRowDefinition row in BuildDefaultStatsTemplateRows())
            {
                templateRows.Add(row.ToRuntimeRow());
            }
        }
    }

    private void LoadStatsTemplateAsset(MatchStatsTemplateAsset templateAsset)
    {
        showLineups = templateAsset.showLineups;
        lineupHeaderLabel = string.IsNullOrWhiteSpace(templateAsset.lineupHeaderLabel)
            ? "XI"
            : templateAsset.lineupHeaderLabel;
        scoreboardLeftColumnAlignment = ConvertAlignment(templateAsset.scoreboardLeftColumnAlignment);
        scoreboardCenterColumnAlignment = ConvertAlignment(templateAsset.scoreboardCenterColumnAlignment);
        scoreboardRightColumnAlignment = ConvertAlignment(templateAsset.scoreboardRightColumnAlignment);
        lineupLeftColumnAlignment = ConvertAlignment(templateAsset.lineupLeftColumnAlignment);
        lineupCenterColumnAlignment = ConvertAlignment(templateAsset.lineupCenterColumnAlignment);
        lineupRightColumnAlignment = ConvertAlignment(templateAsset.lineupRightColumnAlignment);

        if (templateAsset.statsRows == null)
        {
            return;
        }

        foreach (MatchStatsTemplateAsset.RowDefinition row in templateAsset.statsRows)
        {
            if (row == null || string.IsNullOrWhiteSpace(row.centerLabel))
            {
                continue;
            }

            templateRows.Add(new TemplateRow
            {
                kind = ConvertRowKind(row.kind),
                centerLabel = row.centerLabel,
            });
        }
    }

    private static TemplateRowKind ConvertRowKind(MatchStatsTemplateAsset.RowKind rowKind)
    {
        return rowKind switch
        {
            MatchStatsTemplateAsset.RowKind.Header => TemplateRowKind.Header,
            MatchStatsTemplateAsset.RowKind.Section => TemplateRowKind.Section,
            _ => TemplateRowKind.Metric,
        };
    }

    private static ColumnTextAlignment ConvertAlignment(MatchStatsTemplateAsset.TextAlignment alignment)
    {
        return alignment switch
        {
            MatchStatsTemplateAsset.TextAlignment.Left => ColumnTextAlignment.Left,
            MatchStatsTemplateAsset.TextAlignment.Right => ColumnTextAlignment.Right,
            _ => ColumnTextAlignment.Center,
        };
    }

    private void AppendScoreboard(
        StringBuilder builder,
        ColumnLayout layout,
        string homeTeamName,
        string awayTeamName,
        int homeGoals,
        int awayGoals,
        ref int currentLineIndex,
        bool includeClock = true)
    {
        AppendLine(builder, BuildScoreboardHeaderRow(homeTeamName, awayTeamName, homeGoals, awayGoals, layout), ref currentLineIndex);
        if (includeClock)
        {
            AppendScoreboardClockRows(builder, layout, ref currentLineIndex);
        }

        List<ScoreboardScorerSummary> homeScorers = BuildScoreboardScorerSummaries(MatchManager.Instance?.homeScorers);
        List<ScoreboardScorerSummary> awayScorers = BuildScoreboardScorerSummaries(MatchManager.Instance?.awayScorers);
        int rowCount = Math.Max(4, Math.Max(homeScorers.Count, awayScorers.Count));

        for (int index = 0; index < rowCount; index++)
        {
            ScoreboardScorerSummary homeRow = index < homeScorers.Count ? homeScorers[index] : null;
            ScoreboardScorerSummary awayRow = index < awayScorers.Count ? awayScorers[index] : null;
            AppendLine(builder, BuildScoreboardScorerRow(homeRow, awayRow, layout), ref currentLineIndex);
        }

        AppendLine(builder, string.Empty, ref currentLineIndex);
    }

    private void AppendScoreboardClockRows(StringBuilder builder, ColumnLayout layout, ref int currentLineIndex)
    {
        string clockDisplay = PenaltyShootoutPresentation.TryGetDisplayState(MatchManager.Instance, out PenaltyShootoutDisplayState shootoutState)
            ? shootoutState.clockText
            : MatchManager.Instance != null ? MatchManager.Instance.GetClockDisplayText() : "00:00";
        string[] clockLines = clockDisplay.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (clockLines.Length == 0)
        {
            clockLines = new[] { "00:00" };
        }

        foreach (string clockLine in clockLines)
        {
            AppendLine(builder, BuildScoreboardClockRow(clockLine.Trim(), layout), ref currentLineIndex);
        }
    }

    private string BuildHeaderRow(string homeTeamName, string awayTeamName, int homeGoals, int awayGoals, ColumnLayout layout)
    {
        return BuildThreeColumnRow(
            TruncateLineupName(homeTeamName, layout.leftChars),
            $"{homeGoals}-{awayGoals}",
            TruncateLineupName(awayTeamName, layout.rightChars),
            layout,
            currentHomeColor,
            AccentColor,
            currentAwayColor,
            ColumnTextAlignment.Center,
            ColumnTextAlignment.Center,
            true);
    }

    private string BuildScoreboardHeaderRow(string homeTeamName, string awayTeamName, int homeGoals, int awayGoals, ColumnLayout layout)
    {
        string centerValue = PenaltyShootoutPresentation.TryGetDisplayState(MatchManager.Instance, out PenaltyShootoutDisplayState shootoutState)
            ? $"{shootoutState.homePenaltyGoals} ({shootoutState.homeBaseGoals}-{shootoutState.awayBaseGoals}) {shootoutState.awayPenaltyGoals}"
            : $"{homeGoals} - {awayGoals}";

        string homeText = AlignRich(
            $"<size=108%><b><color={currentHomeColor}>{TrimToWidth(SanitizeName(homeTeamName), layout.leftChars)}</color></b></size>",
            layout.leftChars,
            scoreboardLeftColumnAlignment);

        string centerText = AlignRich(
            $"<size=138%><b><color={AccentColor}>{TrimToWidth(centerValue, layout.centerChars)}</color></b></size>",
            layout.centerChars,
            scoreboardCenterColumnAlignment);

        string awayText = AlignRich(
            $"<size=108%><b><color={currentAwayColor}>{TrimToWidth(SanitizeName(awayTeamName), layout.rightChars)}</color></b></size>",
            layout.rightChars,
            scoreboardRightColumnAlignment);

        return BuildRichThreeColumnRow(homeText, centerText, awayText, layout);
    }

    private string BuildScoreboardClockRow(string clockText, ColumnLayout layout)
    {
        int fullWidthChars = layout.leftChars + layout.centerChars + layout.rightChars;
        string fullWidthText = AlignRich(
            $"<size=88%><b><color={SoftAccentColor}>{TrimToWidth(clockText, fullWidthChars)}</color></b></size>",
            fullWidthChars,
            ColumnTextAlignment.Center);
        return $"<space={layout.sidePaddingPx:0.##}px><mspace={layout.monospaceStepPx:0.##}px>{fullWidthText}</mspace>";
    }

    private string BuildScoreboardScorerRow(ScoreboardScorerSummary homeSummary, ScoreboardScorerSummary awaySummary, ColumnLayout layout)
    {
        string homeText = BuildScoreboardSideText(homeSummary, layout.leftChars, currentHomeColor, scoreboardLeftColumnAlignment);
        string centerText = AlignRich(string.Empty, layout.centerChars, scoreboardCenterColumnAlignment);
        string awayText = BuildScoreboardSideText(awaySummary, layout.rightChars, currentAwayColor, scoreboardRightColumnAlignment);
        return BuildRichThreeColumnRow(homeText, centerText, awayText, layout);
    }

    private string BuildScoreboardSideText(ScoreboardScorerSummary summary, int width, string color, ColumnTextAlignment alignment)
    {
        if (summary == null)
        {
            return AlignRich(string.Empty, width, alignment);
        }

        string plainText = FormatScoreboardScorerSummary(summary);
        string truncated = TrimToWidth(plainText, width);
        string richText = $"<size=94%><b><color={color}>{truncated}</color></b></size>";
        return AlignRich(richText, width, alignment);
    }

    private static string BuildRichThreeColumnRow(string leftText, string centerText, string rightText, ColumnLayout layout)
    {
        return
            $"<space={layout.sidePaddingPx:0.##}px><mspace={layout.monospaceStepPx:0.##}px>{leftText}{centerText}{rightText}</mspace>";
    }

    private static string BuildDivider(ColumnLayout layout)
    {
        return $"<space={layout.sidePaddingPx:0.##}px><color={DividerColor}>{new string('-', layout.dividerChars)}</color>";
    }

    private string BuildSectionRow(string title, ColumnLayout layout)
    {
        return BuildThreeColumnRow(
            string.Empty,
            title,
            string.Empty,
            layout,
            MutedColor,
            SoftAccentColor,
            MutedColor,
            ColumnTextAlignment.Center,
            ColumnTextAlignment.Center,
            true);
    }

    private string BuildMetricRow(string homeValue, string label, string awayValue, ColumnLayout layout, bool emphasize = false)
    {
        return BuildThreeColumnRow(
            homeValue,
            label,
            awayValue,
            layout,
            currentHomeColor,
            MutedColor,
            currentAwayColor,
            ColumnTextAlignment.Center,
            ColumnTextAlignment.Center,
            emphasize);
    }

    private static string BuildThreeColumnRow(
        string left,
        string center,
        string right,
        ColumnLayout layout,
        string leftColor,
        string centerColor,
        string rightColor,
        ColumnTextAlignment leftAlignment,
        ColumnTextAlignment rightAlignment,
        bool emphasize = false)
    {
        string leftText = AlignTo(left, layout.leftChars, leftAlignment);
        string centerText = AlignCenter(center, layout.centerChars);
        string rightText = AlignTo(right, layout.rightChars, rightAlignment);

        if (emphasize)
        {
            leftText = $"<b>{leftText}</b>";
            centerText = $"<b>{centerText}</b>";
            rightText = $"<b>{rightText}</b>";
        }

        return
            $"<space={layout.sidePaddingPx:0.##}px><mspace={layout.monospaceStepPx:0.##}px><color={leftColor}>{leftText}</color>" +
            $"<color={centerColor}>{centerText}</color>" +
            $"<color={rightColor}>{rightText}</color></mspace>";
    }

    private string BuildLineupRow(LineupPlayerRow homePlayer, string centerLabel, LineupPlayerRow awayPlayer, ColumnLayout layout)
    {
        string homeName = BuildLineupSideText(homePlayer, layout.leftChars, true, lineupLeftColumnAlignment);
        string centerText = BuildLineupCenterCell(centerLabel, layout.centerChars, MutedColor, lineupCenterColumnAlignment);
        string awayName = BuildLineupSideText(awayPlayer, layout.rightChars, false, lineupRightColumnAlignment);
        return BuildLineupTableRow(homeName, centerText, awayName, layout);
    }

    private string BuildLineupHeaderRow(string homeTeamName, string awayTeamName, ColumnLayout layout)
    {
        string homeText = AlignRich(
            $"<color={currentHomeColor}>{TruncateLineupName(homeTeamName, layout.leftChars)}</color>",
            layout.leftChars,
            lineupLeftColumnAlignment);
        string centerText = BuildLineupCenterCell(lineupHeaderLabel, layout.centerChars, AccentColor, lineupCenterColumnAlignment);
        string awayText = AlignRich(
            $"<color={currentAwayColor}>{TruncateLineupName(awayTeamName, layout.rightChars)}</color>",
            layout.rightChars,
            lineupRightColumnAlignment);
        return BuildLineupTableRow(homeText, centerText, awayText, layout);
    }

    private static string BuildLineupTableRow(string leftText, string centerText, string rightText, ColumnLayout layout)
    {
        return
            $"<space={layout.sidePaddingPx:0.##}px><mspace={layout.monospaceStepPx:0.##}px>{leftText}" +
            $"{LineupColumnGap}{centerText}{LineupColumnGap}" +
            $"{rightText}</mspace>";
    }

    private static string BuildLineupCenterCell(string value, int width, string color, ColumnTextAlignment alignment)
    {
        return $"<color={color}>{AlignTo(value, width, alignment)}</color>";
    }

    private static (string homeValue, string awayValue, bool emphasize) ResolveMetricRow(
        string label,
        MatchManager.TeamStats homeTeam,
        MatchManager.TeamStats awayTeam)
    {
        switch (NormalizeMetricKey(label))
        {
            case "shotson":
            case "shon":
            case "totalshots":
                return ($"{homeTeam.totalShots}", $"{awayTeam.totalShots}", false);
            case "totalshotsxg":
                return (FormatShotsAndExpectedGoals(homeTeam), FormatShotsAndExpectedGoals(awayTeam), true);
            case "ontargetcorners":
                return ($"{homeTeam.totalShotsOnTarget}/{homeTeam.totalCorners}", $"{awayTeam.totalShotsOnTarget}/{awayTeam.totalCorners}", false);
            case "blockedoff":
            case "blkoff":
            case "blockedofftarget":
                return ($"{homeTeam.totalShotsBlocked}/{homeTeam.totalShotsOffTarget}", $"{awayTeam.totalShotsBlocked}/{awayTeam.totalShotsOffTarget}", false);
            case "xgoals":
            case "xg":
                return ($"{homeTeam.totalXGoals:0.00}", $"{awayTeam.totalXGoals:0.00}", true);
            case "assistscorners":
            case "astcor":
            case "asissts":
            case "assists":
                return ($"{homeTeam.totalAssists}", $"{awayTeam.totalAssists}", false);
            case "groundpass":
            case "gndpass":
            case "groundattmade":
            case "groundattemptedmade":
                return (FormatAttemptedMade(homeTeam.totalPassesAttempted, homeTeam.totalPassesCompleted), FormatAttemptedMade(awayTeam.totalPassesAttempted, awayTeam.totalPassesCompleted), false);
            case "aerialattargcomp":
            case "aerialatttargcomp":
            case "aeratc":
            case "aerialatttrgmade":
            case "aerialattemptedtargetmade":
                return (FormatAerialTriplet(homeTeam), FormatAerialTriplet(awayTeam), false);
            case "posswonlost":
            case "wonlost":
                return ($"{homeTeam.totalPossessionWon}/{homeTeam.totalPossessionLost}", $"{awayTeam.totalPossessionWon}/{awayTeam.totalPossessionLost}", false);
            case "distancecovered":
                return ($"{homeTeam.totalPacesRan}", $"{awayTeam.totalPacesRan}", false);
            case "possession":
                return (FormatPossession(homeTeam, awayTeam), FormatPossession(awayTeam, homeTeam), false);
            case "interceptions":
            case "int":
                return (FormatCompactCompletion(homeTeam.totalInterceptionsMade, homeTeam.totalInterceptionsAttempted), FormatCompactCompletion(awayTeam.totalInterceptionsMade, awayTeam.totalInterceptionsAttempted), false);
            case "savespaces":
            case "svpace":
                return ($"{homeTeam.totalAttemptsSaved}/{homeTeam.totalPacesRan}", $"{awayTeam.totalAttemptsSaved}/{awayTeam.totalPacesRan}", false);
            case "groundduels":
            case "gndduel":
            case "groundattwon":
            case "groundattemptedwon":
                return (FormatAttemptedMade(homeTeam.totalGroundDuelsInvolved, homeTeam.totalGroundDuelsWon), FormatAttemptedMade(awayTeam.totalGroundDuelsInvolved, awayTeam.totalGroundDuelsWon), false);
            case "aerialduels":
            case "airduel":
            case "airattwon":
            case "airattemptedwon":
                return (FormatAttemptedMade(homeTeam.totalAerialChallengesInvolved, homeTeam.totalAerialChallengesWon), FormatAttemptedMade(awayTeam.totalAerialChallengesInvolved, awayTeam.totalAerialChallengesWon), false);
            case "yellowred":
            case "yelred":
            case "yellowredcards":
                return ($"{homeTeam.totalYellowCards}/{homeTeam.totalRedCards}", $"{awayTeam.totalYellowCards}/{awayTeam.totalRedCards}", false);
            case "injuriessubs":
            case "injsub":
            case "injuriessubsused":
                return ($"{homeTeam.totalInjuries}/{homeTeam.totalSubstiutions}", $"{awayTeam.totalInjuries}/{awayTeam.totalSubstiutions}", false);
            case "xrecoveries":
            case "xrec":
            case "xrecoveriesmade":
                return (FormatExpectedAndMade(homeTeam.totalXRecoveries, homeTeam.totalPossessionWon), FormatExpectedAndMade(awayTeam.totalXRecoveries, awayTeam.totalPossessionWon), true);
            case "xdribbles":
            case "xdri":
            case "xdribblesmade":
                return (FormatExpectedAndMade(homeTeam.totalXDribbles, homeTeam.totalDribblesMade), FormatExpectedAndMade(awayTeam.totalXDribbles, awayTeam.totalDribblesMade), true);
            case "xtackles":
            case "xtac":
            case "xtacklesmade":
                return (FormatExpectedAndMade(homeTeam.totalXTackles, homeTeam.totalTacklesMade), FormatExpectedAndMade(awayTeam.totalXTackles, awayTeam.totalTacklesMade), true);
            default:
                return ("-", "-", false);
        }
    }

    private static string FormatCompactCompletion(int completed, int attempted)
    {
        return $"{completed}/{attempted}";
    }

    private static string FormatAttemptedMade(int attempted, int made)
    {
        return $"{attempted}/{made}";
    }

    private static string FormatAerialTriplet(MatchManager.TeamStats stats)
    {
        return $"{stats.totalAerialPassesAttempted}/{stats.totalAerialPassesTargeted}/{stats.totalAerialPassesCompleted}";
    }

    private static string FormatShotsAndExpectedGoals(MatchManager.TeamStats stats)
    {
        return $"{stats.totalShots}/{stats.totalXGoals:0.00}";
    }

    private static string FormatExpected(float value)
    {
        return value.ToString("0.00");
    }

    private static string FormatExpectedAndMade(float expected, int made)
    {
        return $"{expected:0.00}/{made}";
    }

    private static string FormatPossession(MatchManager.TeamStats team, MatchManager.TeamStats opponent)
    {
        float totalSeconds = team.totalPossessionSeconds + opponent.totalPossessionSeconds;
        if (totalSeconds <= 0f)
        {
            return "50%";
        }

        float share = team.totalPossessionSeconds / totalSeconds;
        return $"{Mathf.RoundToInt(share * 100f)}%";
    }

    private int GetMaxLineupRowCount()
    {
        if (MatchManager.Instance == null || MatchManager.Instance.gameData?.rosters == null)
        {
            return BaselineLineupRowCount;
        }

        int homeCount = MatchManager.Instance.gameData.rosters.home?.Count ?? 0;
        int awayCount = MatchManager.Instance.gameData.rosters.away?.Count ?? 0;
        return Mathf.Max(homeCount, awayCount, 1);
    }

    private void RebuildLineupHoverRows()
    {
        lineupHoverRows.Clear();
        if (statsText == null)
        {
            return;
        }

        List<(float centerY, float ascender, float descender, LineupHoverEntry entry)> rows = new();
        for (int renderedLineIndex = 0; renderedLineIndex < statsText.textInfo.lineCount; renderedLineIndex++)
        {
            int rawLineIndex = GetRawLineIndexFromRenderedLine(renderedLineIndex);
            if (rawLineIndex < 0 || !lineupHoverEntries.TryGetValue(rawLineIndex, out LineupHoverEntry entry))
            {
                continue;
            }

            TMP_LineInfo lineInfo = statsText.textInfo.lineInfo[renderedLineIndex];
            if (lineInfo.characterCount <= 0)
            {
                continue;
            }

            rows.Add((((lineInfo.ascender + lineInfo.descender) * 0.5f), lineInfo.ascender, lineInfo.descender, entry));
        }

        for (int index = 0; index < rows.Count; index++)
        {
            float topY = index == 0
                ? rows[index].ascender
                : ((rows[index - 1].centerY + rows[index].centerY) * 0.5f);
            float bottomY = index == rows.Count - 1
                ? rows[index].descender
                : ((rows[index].centerY + rows[index + 1].centerY) * 0.5f);

            lineupHoverRows.Add(new LineupHoverRowBounds
            {
                topY = topY,
                bottomY = bottomY,
                entry = rows[index].entry,
            });
        }
    }

    private void AppendLineupsTable(StringBuilder builder, ColumnLayout layout, string homeTeamName, string awayTeamName, ref int currentLineIndex)
    {
        if (!showLineups || MatchManager.Instance == null || MatchManager.Instance.gameData?.rosters == null)
        {
            return;
        }

        List<LineupPlayerRow> homeLineup = BuildLineupRows(true);
        List<LineupPlayerRow> awayLineup = BuildLineupRows(false);
        int rowCount = Math.Max(homeLineup.Count, awayLineup.Count);
        if (rowCount == 0)
        {
            return;
        }

        AppendLine(builder, string.Empty, ref currentLineIndex);
        AppendLine(builder, BuildLineupHeaderRow(homeTeamName, awayTeamName, layout), ref currentLineIndex);

        for (int index = 0; index < rowCount; index++)
        {
            if (ShouldInsertBenchSeparator(homeLineup, awayLineup, index))
            {
                AppendLine(builder, BuildBenchSeparator(layout), ref currentLineIndex);
            }

            LineupPlayerRow homePlayer = index < homeLineup.Count ? homeLineup[index] : null;
            LineupPlayerRow awayPlayer = index < awayLineup.Count ? awayLineup[index] : null;
            string centerLabel = BuildLineupCenterLabel(homePlayer, awayPlayer);
            lineupHoverEntries[currentLineIndex] = new LineupHoverEntry
            {
                homeToken = homePlayer?.liveToken,
                awayToken = awayPlayer?.liveToken,
            };
            AppendLine(builder, BuildLineupRow(homePlayer, centerLabel, awayPlayer, layout), ref currentLineIndex);
        }
    }

    private List<LineupPlayerRow> BuildLineupRows(bool isHomeTeam)
    {
        Dictionary<string, MatchManager.RosterPlayer> roster = isHomeTeam
            ? MatchManager.Instance.gameData.rosters.home
            : MatchManager.Instance.gameData.rosters.away;

        if (roster == null)
        {
            return new List<LineupPlayerRow>();
        }

        Dictionary<int, PlayerToken> liveTokens = FindObjectsByType<PlayerToken>(FindObjectsInactive.Include)
            .Where(token => token != null && token.isHomeTeam == isHomeTeam)
            .GroupBy(token => token.jerseyNumber)
            .ToDictionary(group => group.Key, group => group.First());

        var campaign = MatchManager.Instance.gameData.campaignMatch;
        var rows = roster
            .Select(entry =>
            {
                int jerseyNumber = int.TryParse(entry.Key, out int parsedJersey) ? parsedJersey : int.MaxValue;
                liveTokens.TryGetValue(jerseyNumber, out PlayerToken liveToken);
                MatchManager.PlayerStats playerStats = liveToken != null
                    ? MatchManager.Instance.gameData.stats.GetPlayerStats(liveToken)
                    : MatchManager.Instance.gameData.stats.GetPlayerStats(entry.Value.name);
                int subOns = liveToken != null
                    ? MatchManager.Instance.GetPlayerSubOnCount(liveToken)
                    : MatchManager.Instance.GetPlayerSubOnCount(entry.Value.name);
                int subOffs = liveToken != null
                    ? MatchManager.Instance.GetPlayerSubOffCount(liveToken)
                    : MatchManager.Instance.GetPlayerSubOffCount(entry.Value.name);

                return new LineupPlayerRow
                {
                    jerseyNumber = jerseyNumber,
                    displayName = liveToken != null ? liveToken.playerName : entry.Value.name,
                    liveToken = liveToken,
                    isGoalkeeper = liveToken != null ? liveToken.IsGoalKeeper
                        : entry.Value.isGoalkeeper ?? IsNaturalGoalkeeperJersey(jerseyNumber),
                    isBooked = liveToken != null ? liveToken.isBooked : playerStats.yellowCards > 0,
                    isSentOff = liveToken != null ? liveToken.isSentOff : playerStats.redCards > 0,
                    goals = playerStats.goals,
                    assists = playerStats.assists,
                    yellowCards = playerStats.yellowCards,
                    redCards = playerStats.redCards,
                    injuries = playerStats.injuries,
                    subOns = subOns,
                    subOffs = subOffs,
                    isSubbedOff = liveToken != null ? liveToken.wasSubbedOff : subOffs > 0,
                    isInjured = liveToken != null ? liveToken.isInjured || liveToken.requiresSubstitution : playerStats.injuries > 0,
                };
            });

        if (campaign?.UsesDraftJerseys != true)
            return rows.OrderBy(row => row.jerseyNumber).ToList();

        var matchSquad = campaign.MatchSquad(isHomeTeam);
        var selected = matchSquad.Where(jersey => jersey > 0).ToHashSet();
        var starters = matchSquad.Take(11).ToHashSet();
        var byJersey = rows.ToDictionary(row => row.jerseyNumber);
        return campaign.DraftOrder(isHomeTeam)
            .Where(jersey => selected.Contains(jersey) && byJersey.ContainsKey(jersey))
            .OrderBy(jersey => !starters.Contains(jersey))
            .Select(jersey => byJersey[jersey])
            .ToList();
    }

    private static string JerseyLabel(LineupPlayerRow player) =>
        player != null && player.jerseyNumber > 0 ? player.jerseyNumber.ToString() : string.Empty;

    private static string BuildLineupCenterLabel(LineupPlayerRow homePlayer, LineupPlayerRow awayPlayer)
    {
        if (MatchManager.Instance?.gameData?.campaignMatch?.UsesDraftJerseys == true)
            return $"{JerseyLabel(homePlayer)} / {JerseyLabel(awayPlayer)}";
        int jerseyNumber = homePlayer?.jerseyNumber ?? awayPlayer?.jerseyNumber ?? 0;
        return jerseyNumber > 0 ? jerseyNumber.ToString() : "-";
    }

    private static string GetLineupPlayerColor(LineupPlayerRow player)
    {
        if (player == null)
        {
            return MutedColor;
        }

        if (player.isSentOff)
        {
            return CardRedColor;
        }

        if (player.isBooked)
        {
            return CardYellowColor;
        }

        return NeutralPlayerColor;
    }

    private string BuildLineupSideText(LineupPlayerRow player, int width, bool isHomeSide, ColumnTextAlignment alignment)
    {
        if (player == null)
        {
            return AlignTo("-", width, alignment);
        }

        int markerCount = (player.subOns > 0 || player.liveToken != null && player.liveToken.wasSubbedOn ? 1 : 0)
            + (player.subOffs > 0 || player.isSubbedOff ? 1 : 0) + (player.isInjured ? 1 : 0);
        int nameWidth = Mathf.Max(1, width - (markerCount > 0 ? markerCount + 1 : 0));
        string displayName = player.isGoalkeeper ? $"{player.displayName} (GK)" : player.displayName;
        string trimmedName = TrimToWidth(displayName, nameWidth);
        string formattedName = player.isSentOff || player.isSubbedOff
            ? $"<s>{trimmedName}</s>"
            : trimmedName;
        string coloredName = $"<color={GetLineupPlayerColor(player)}>{formattedName}</color>";

        return AlignRich(WithLineupMarkers(player, coloredName, isHomeSide), width, alignment);
    }

    private static bool IsNaturalGoalkeeperJersey(int jerseyNumber)
    {
        return jerseyNumber == 1 || jerseyNumber == 12;
    }

    private static void AppendLine(StringBuilder builder, string line, ref int currentLineIndex)
    {
        builder.AppendLine(line);
        currentLineIndex++;
    }

    private static List<ScoreboardScorerSummary> BuildScoreboardScorerSummaries(List<MatchManager.GoalEvent> goalEvents)
    {
        if (goalEvents == null || goalEvents.Count == 0)
        {
            return new List<ScoreboardScorerSummary>();
        }

        return goalEvents
            .GroupBy(goal => goal.scorer)
            .Select(group => new ScoreboardScorerSummary
            {
                scorer = group.Key,
                goals = group.OrderBy(goal => goal.minute).ToList(),
                earliestMinute = group.Min(goal => goal.minute),
            })
            .OrderBy(summary => summary.earliestMinute)
            .ThenBy(summary => summary.scorer)
            .ToList();
    }

    private static string FormatScoreboardScorerSummary(ScoreboardScorerSummary summary)
    {
        if (summary == null || string.IsNullOrWhiteSpace(summary.scorer))
        {
            return string.Empty;
        }

        IEnumerable<string> minutes = summary.goals
            .OrderBy(goal => goal.minute)
            .Select(goal => $"{FormatScoreMinute(goal)}{(goal.isPenalty ? "(p)" : string.Empty)}");

        return $"{summary.scorer} {string.Join(", ", minutes)}";
    }

    private static string FormatScoreMinute(MatchManager.GoalEvent goal)
    {
        if (goal != null && !string.IsNullOrWhiteSpace(goal.minuteLabel))
        {
            return goal.minuteLabel;
        }

        int minute = goal != null ? goal.minute : 0;
        if (minute > 90)
        {
            return $"90'+{minute - 90}'";
        }

        if (minute > 45 && minute < 60)
        {
            return $"45'+{minute - 45}'";
        }

        return $"{minute}'";
    }

    private static string NormalizeMetricKey(string label)
    {
        StringBuilder builder = new(label.Length);
        foreach (char character in label)
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(char.ToLowerInvariant(character));
            }
        }

        return builder.ToString();
    }

    private void UpdateLineupHoverFromStatsText()
    {
        if (HasDesignerLineupRows())
        {
            UpdateDesignerLineupHover();
            return;
        }

        if (statsText == null || !showLineups || lineupHoverRows.Count == 0)
        {
            ClearLineupHoverOverrides();
            return;
        }

        RectTransform statsRect = statsText.rectTransform;
        if (statsRect == null)
        {
            ClearLineupHoverOverrides();
            return;
        }

        RectTransform panelRect = panel;
        if (panelRect != null && !RectTransformUtility.RectangleContainsScreenPoint(panelRect, Input.mousePosition, null))
        {
            ClearLineupHoverOverrides();
            return;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(statsRect, Input.mousePosition, null, out Vector2 localPoint))
        {
            ClearLineupHoverOverrides();
            return;
        }

        LineupHoverRowBounds hoverRow = lineupHoverRows.FirstOrDefault(row => localPoint.y <= row.topY && localPoint.y >= row.bottomY);
        if (hoverRow == null)
        {
            ClearLineupHoverOverrides();
            return;
        }

        LineupHoverEntry hoverEntry = hoverRow.entry;

        float xFromLeft = localPoint.x + (statsRect.rect.width * statsRect.pivot.x);
        float gapWidth = VisibleLength(LineupColumnGap) * currentLineupLayout.monospaceStepPx;
        float homeStart = currentLineupLayout.sidePaddingPx;
        float homeEnd = homeStart + (currentLineupLayout.leftChars * currentLineupLayout.monospaceStepPx);
        float centerStart = homeEnd + gapWidth;
        float centerEnd = centerStart + (currentLineupLayout.centerChars * currentLineupLayout.monospaceStepPx);
        float awayStart = centerEnd + gapWidth;
        float awayEnd = awayStart + (currentLineupLayout.rightChars * currentLineupLayout.monospaceStepPx);

        if (xFromLeft >= homeStart && xFromLeft <= homeEnd)
        {
            if (hoverEntry.homeToken != null)
            {
                SetLineupHoverOverrides(hoverEntry.homeToken, null);
            }
            return;
        }

        if (xFromLeft >= awayStart && xFromLeft <= awayEnd)
        {
            if (hoverEntry.awayToken != null)
            {
                SetLineupHoverOverrides(null, hoverEntry.awayToken);
            }
            return;
        }

        return;
    }

    private void UpdateDesignerLineupHover()
    {
        if (!showLineups || lineupsRoot == null || !lineupsRoot.gameObject.activeInHierarchy)
        {
            ClearLineupHoverOverrides();
            return;
        }

        // Designer-owned name fields need no extra components or raycast targets.
        // Read their authored rectangles and reuse the same card selection as pitch hover.
        Canvas canvas = lineupsRoot.GetComponentInParent<Canvas>();
        Camera eventCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;
        Vector2 pointerPosition = Input.mousePosition;
        if (panel != null && !RectTransformUtility.RectangleContainsScreenPoint(panel, pointerPosition, eventCamera))
        {
            ClearLineupHoverOverrides();
            return;
        }

        for (int index = 0; index < designerLineupHoverEntries.Length; index++)
        {
            LineupHoverEntry entry = designerLineupHoverEntries[index];
            if (entry == null)
            {
                continue;
            }

            if (entry.homeToken != null && IsPointerOverLineupName(homeLineupTexts[index], pointerPosition, eventCamera))
            {
                SetLineupHoverOverrides(entry.homeToken, null);
                return;
            }

            if (entry.awayToken != null && IsPointerOverLineupName(awayLineupTexts[index], pointerPosition, eventCamera))
            {
                SetLineupHoverOverrides(null, entry.awayToken);
                return;
            }
        }

        ClearLineupHoverOverrides();
    }

    private static bool IsPointerOverLineupName(TMP_Text field, Vector2 pointerPosition, Camera eventCamera)
    {
        return field != null
            && field.isActiveAndEnabled
            && !string.IsNullOrWhiteSpace(field.text)
            && RectTransformUtility.RectangleContainsScreenPoint(field.rectTransform, pointerPosition, eventCamera);
    }

    public void SetLineupHoverFromDesignerRow(bool isHomeTeam, int rowIndex)
    {
        if (!HasDesignerLineupRows() || rowIndex < 0 || rowIndex >= designerLineupHoverEntries.Length)
        {
            ClearLineupHoverOverrides();
            return;
        }

        LineupHoverEntry entry = designerLineupHoverEntries[rowIndex];
        if (entry == null)
        {
            ClearLineupHoverOverrides();
            return;
        }

        PlayerToken token = isHomeTeam ? entry.homeToken : entry.awayToken;
        if (token == null)
        {
            ClearLineupHoverOverrides();
            return;
        }

        if (isHomeTeam)
        {
            SetLineupHoverOverrides(token, null);
        }
        else
        {
            SetLineupHoverOverrides(null, token);
        }
    }

    public void ClearLineupHoverFromDesignerRow(bool isHomeTeam, int rowIndex)
    {
        if (!HasDesignerLineupRows() || rowIndex < 0 || rowIndex >= designerLineupHoverEntries.Length)
        {
            ClearLineupHoverOverrides();
            return;
        }

        PlayerToken currentToken = isHomeTeam ? lineupHoveredHomeToken : lineupHoveredAwayToken;
        PlayerToken rowToken = isHomeTeam
            ? designerLineupHoverEntries[rowIndex]?.homeToken
            : designerLineupHoverEntries[rowIndex]?.awayToken;
        if (currentToken == rowToken)
        {
            ClearLineupHoverOverrides();
        }
    }

    private int GetRawLineIndexFromRenderedLine(int renderedLineIndex)
    {
        if (statsText == null || renderedLineIndex < 0 || renderedLineIndex >= statsText.textInfo.lineCount)
        {
            return -1;
        }

        TMP_LineInfo lineInfo = statsText.textInfo.lineInfo[renderedLineIndex];
        if (lineInfo.characterCount <= 0 || lineInfo.firstCharacterIndex < 0 || lineInfo.firstCharacterIndex >= statsText.textInfo.characterCount)
        {
            return -1;
        }

        int sourceIndex = statsText.textInfo.characterInfo[lineInfo.firstCharacterIndex].index;
        string sourceText = statsText.text ?? string.Empty;
        int rawLineIndex = 0;

        for (int index = 0; index < sourceIndex && index < sourceText.Length; index++)
        {
            if (sourceText[index] == '\n')
            {
                rawLineIndex++;
            }
        }

        return rawLineIndex;
    }

    private void SetLineupHoverOverrides(PlayerToken homeToken, PlayerToken awayToken)
    {
        if (lineupHoveredHomeToken == homeToken && lineupHoveredAwayToken == awayToken)
        {
            return;
        }

        if (homeToken != null)
        {
            lastHoveredHomeToken = homeToken;
        }

        if (awayToken != null)
        {
            lastHoveredAwayToken = awayToken;
        }

        lineupHoveredHomeToken = homeToken;
        lineupHoveredAwayToken = awayToken;
        lineupHoverInput?.SetLineupHoverToken(homeToken != null ? homeToken : awayToken);
        RefreshHoverCards();
    }

    private void ClearLineupHoverOverrides()
    {
        if (lineupHoveredHomeToken == null && lineupHoveredAwayToken == null)
        {
            return;
        }

        lineupHoveredHomeToken = null;
        lineupHoveredAwayToken = null;
        lineupHoverInput?.SetLineupHoverToken(null);
        RefreshHoverCards();
    }

    private static string AlignLeft(string value, int width)
    {
        string trimmed = TrimToWidth(value, width);
        return trimmed.PadRight(width);
    }

    private static string AlignTo(string value, int width, ColumnTextAlignment alignment)
    {
        switch (alignment)
        {
            case ColumnTextAlignment.Left:
                return AlignLeft(value, width);
            case ColumnTextAlignment.Right:
                return AlignRight(value, width);
            default:
                return AlignCenter(value, width);
        }
    }

    private static string AlignRight(string value, int width)
    {
        string trimmed = TrimToWidth(value, width);
        return trimmed.PadLeft(width);
    }

    private static string AlignCenter(string value, int width)
    {
        string trimmed = TrimToWidth(value, width);
        int totalPadding = Math.Max(0, width - trimmed.Length);
        int padLeft = totalPadding / 2;
        int padRight = totalPadding - padLeft;
        return new string(' ', padLeft) + trimmed + new string(' ', padRight);
    }

    private static string TrimToWidth(string value, int width)
    {
        string safeValue = value ?? string.Empty;
        return safeValue.Length <= width ? safeValue : safeValue.Substring(0, width);
    }

    private static string AlignLeftRich(string value, int width)
    {
        int visibleLength = VisibleLength(value);
        return value + new string(' ', Math.Max(0, width - visibleLength));
    }

    private static string AlignRightRich(string value, int width)
    {
        int visibleLength = VisibleLength(value);
        return new string(' ', Math.Max(0, width - visibleLength)) + value;
    }

    private static string AlignCenterRich(string value, int width)
    {
        int visibleLength = VisibleLength(value);
        int totalPadding = Math.Max(0, width - visibleLength);
        int padLeft = totalPadding / 2;
        int padRight = totalPadding - padLeft;
        return new string(' ', padLeft) + value + new string(' ', padRight);
    }

    private static string AlignRich(string value, int width, ColumnTextAlignment alignment)
    {
        switch (alignment)
        {
            case ColumnTextAlignment.Left:
                return AlignLeftRich(value, width);
            case ColumnTextAlignment.Right:
                return AlignRightRich(value, width);
            default:
                return AlignCenterRich(value, width);
        }
    }

    private static int VisibleLength(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return 0;
        }

        string plain = RichTagRegex.Replace(SpriteTagRegex.Replace(value, "\uFFFC"), string.Empty);
        return new StringInfo(plain).LengthInTextElements;
    }

    private static string TruncateLineupName(string value, int width)
    {
        return TrimToWidth(SanitizeName(value), width);
    }

    private static string SanitizeName(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "Team" : value.Trim();
    }

    private ColumnLayout GetColumnLayout(
        float sideColumnRatio,
        float centerColumnRatio,
        int minCenterChars,
        bool preferOddCenter = false,
        float monospaceStepPxOverride = MonospaceStepPx,
        float textWidthOverride = 0f)
    {
        float textWidth = textWidthOverride > 0f
            ? Mathf.Max(220f, textWidthOverride)
            : statsText != null ? Mathf.Max(220f, statsText.rectTransform.rect.width) : 320f;
        float sidePaddingPx = textWidth * SidePaddingRatio;
        float contentWidth = Mathf.Max(180f, textWidth - (sidePaddingPx * 2f));
        float monospaceStep = Mathf.Max(3f, monospaceStepPxOverride);
        int leftChars = Mathf.Max(6, Mathf.FloorToInt((contentWidth * sideColumnRatio) / monospaceStep));
        int centerChars = Mathf.Max(minCenterChars, Mathf.FloorToInt((contentWidth * centerColumnRatio) / monospaceStep));
        if (preferOddCenter && centerChars % 2 == 0)
        {
            centerChars += 1;
        }
        int rightChars = Mathf.Max(6, Mathf.FloorToInt((contentWidth * sideColumnRatio) / monospaceStep));
        int dividerChars = Mathf.Max(18, leftChars + centerChars + rightChars);

        return new ColumnLayout(sidePaddingPx, monospaceStep, leftChars, centerChars, rightChars, dividerChars);
    }

    private void RefreshTeamColors()
    {
        currentHomeColor = NeutralPlayerColor;
        currentAwayColor = NeutralPlayerColor;
    }

    private static bool ShouldInsertBenchSeparator(List<LineupPlayerRow> homeLineup, List<LineupPlayerRow> awayLineup, int index)
    {
        if (index <= 0)
        {
            return false;
        }

        int previousJersey = GetJerseyAtIndex(homeLineup, awayLineup, index - 1);
        int currentJersey = GetJerseyAtIndex(homeLineup, awayLineup, index);
        return previousJersey == 11 && currentJersey == 12;
    }

    private static int GetJerseyAtIndex(List<LineupPlayerRow> homeLineup, List<LineupPlayerRow> awayLineup, int index)
    {
        if (index < homeLineup.Count && homeLineup[index] != null)
        {
            return homeLineup[index].jerseyNumber;
        }

        if (index < awayLineup.Count && awayLineup[index] != null)
        {
            return awayLineup[index].jerseyNumber;
        }

        return 0;
    }

    private static string BuildBenchSeparator(ColumnLayout layout)
    {
        string left = new string(' ', layout.leftChars);
        string center = AlignCenter("-", layout.centerChars);
        string right = new string(' ', layout.rightChars);
        return
            $"<space={layout.sidePaddingPx:0.##}px><mspace={layout.monospaceStepPx:0.##}px>{left}" +
            $"  <color={DividerColor}>{center}</color>  " +
            $"{right}</mspace>";
    }

}

public sealed class MatchStatsLineupHoverTarget : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
{
    [SerializeField] private MatchStatsUI owner;
    [SerializeField] private bool isHomeTeam;
    [SerializeField] private int rowIndex;
    [SerializeField] private bool usePointerSide;

    private bool hasActiveHoverSide;
    private bool activeHoverIsHomeTeam;

    public void Configure(MatchStatsUI statsUi, bool homeTeam, int lineupRowIndex)
    {
        owner = statsUi;
        isHomeTeam = homeTeam;
        rowIndex = lineupRowIndex;
        usePointerSide = false;
    }

    public void ConfigureRow(MatchStatsUI statsUi, int lineupRowIndex)
    {
        owner = statsUi;
        rowIndex = lineupRowIndex;
        usePointerSide = true;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        SetHoverFromPointer(eventData);
    }

    public void OnPointerMove(PointerEventData eventData)
    {
        SetHoverFromPointer(eventData);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (owner != null && hasActiveHoverSide)
        {
            owner.ClearLineupHoverFromDesignerRow(activeHoverIsHomeTeam, rowIndex);
        }

        hasActiveHoverSide = false;
    }

    private void SetHoverFromPointer(PointerEventData eventData)
    {
        if (owner == null)
        {
            return;
        }

        bool hoverHomeTeam = usePointerSide ? ResolvePointerSide(eventData) : isHomeTeam;
        if (hasActiveHoverSide && activeHoverIsHomeTeam != hoverHomeTeam)
        {
            owner.ClearLineupHoverFromDesignerRow(activeHoverIsHomeTeam, rowIndex);
        }

        owner.SetLineupHoverFromDesignerRow(hoverHomeTeam, rowIndex);
        activeHoverIsHomeTeam = hoverHomeTeam;
        hasActiveHoverSide = true;
    }

    private bool ResolvePointerSide(PointerEventData eventData)
    {
        RectTransform rectTransform = transform as RectTransform;
        if (rectTransform == null || eventData == null)
        {
            return isHomeTeam;
        }

        Camera eventCamera = eventData.pressEventCamera ?? eventData.enterEventCamera;
        return !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, eventData.position, eventCamera, out Vector2 localPoint)
            || localPoint.x <= 0f;
    }
}
