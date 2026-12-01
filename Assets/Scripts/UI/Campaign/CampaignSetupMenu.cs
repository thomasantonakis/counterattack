using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class CampaignSetupMenu : MonoBehaviour
{
    public const string SceneName = "CampaignSetup";
    private static CampaignFormat requestedFormat;

    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text status;
    [SerializeField] private TMP_Text seasonCupSummary;
    [SerializeField] private TMP_Dropdown teamCount;
    [SerializeField] private TMP_Dropdown leagueSchedule;
    [SerializeField] private TMP_Dropdown knockoutSchedule;
    [SerializeField] private TMP_Dropdown awayGoals;
    [SerializeField] private TMP_Dropdown standingsTieBreaker;
    [SerializeField] private TMP_Dropdown matchTieBreaker;
    [SerializeField] private TMP_Dropdown playerAssistance;
    [SerializeField] private TMP_Dropdown homeKit;
    [SerializeField] private TMP_Dropdown awayKit;
    [SerializeField] private TMP_Dropdown thirdKit;
    [SerializeField] private TMP_Dropdown goalkeeperKit;

    private CampaignFormat format;
    private int capacity;
    private int[] teamCounts;
    private TMP_Dropdown[] kitDropdowns;
    private TokenKitPreset[][] kitOptions;
    private readonly int[] acceptedKitValues = new int[4];
    public CampaignSetup ValidatedSetup { get; private set; }

    public static void Open(CampaignFormat format)
    {
        requestedFormat = format;
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        SceneManager.LoadScene(SceneName);
    }

    private void Start()
    {
        Initialize(requestedFormat, CampaignSetupRules.AvailableTeamCapacity());
    }

    internal void Initialize(CampaignFormat selectedFormat, int teamCapacity)
    {
        format = selectedFormat;
        capacity = teamCapacity;
        ValidatedSetup = null;
        title.text = $"{CampaignSetupRules.FormatName(format)} Setup";

        teamCounts = CampaignSetupRules.TeamCounts(format, capacity);
        SetOptions(teamCount, teamCounts.Length == 0
            ? new[] { "Unavailable" } : teamCounts.Select(count => count.ToString()).ToArray());
        teamCount.interactable = teamCounts.Length > 1;

        bool worldCup = format == CampaignFormat.WorldCup;
        SetOptions(leagueSchedule, worldCup
            ? new[] { "Single Round Robin" } : new[] { "Single Round Robin", "Double Round Robin" });
        SetOptions(knockoutSchedule, worldCup
            ? new[] { "Knockout" } : new[] { "Knockout", "Home & Away" });
        leagueSchedule.interactable = knockoutSchedule.interactable = !worldCup;
        SetOptions(awayGoals, new[] { "Off", "On" });
        SetOptions(standingsTieBreaker, new[] { "Among tying teams first", "Overall season first" });
        SetOptions(matchTieBreaker, new[] { "ET & P", "P" });
        SetOptions(playerAssistance, new[] { "Novice", "Intermediate", "Experienced" }, 1);

        SetRowVisible(leagueSchedule, CampaignSetupRules.HasLeagueStage(format));
        SetRowVisible(knockoutSchedule, CampaignSetupRules.HasKnockoutStage(format));
        SetRowVisible(standingsTieBreaker, CampaignSetupRules.HasStandingsTieBreaker(format));
        SetRowVisible(matchTieBreaker, CampaignSetupRules.HasKnockoutStage(format));
        UpdateCompetitionRows();

        var presets = TokenKitCatalog.GetAllPresets();
        var outfield = presets.Where(kit => !CampaignSetupRules.IsGoalkeeperKit(kit)).ToArray();
        var keepers = presets.Where(CampaignSetupRules.IsGoalkeeperKit).ToArray();
        kitOptions = new[] { outfield, outfield, outfield, keepers };
        kitDropdowns = new[] { homeKit, awayKit, thirdKit, goalkeeperKit };
        Array.Clear(acceptedKitValues, 0, acceptedKitValues.Length);
        for (int index = 0; index < kitDropdowns.Length; index++)
            SetOptions(kitDropdowns[index], new[] { "Select a kit" }
                .Concat(kitOptions[index].Select(kit => kit.DisplayName)).ToArray());

        status.text = CapacityStatus();
    }

    public void OnCompetitionSettingChanged(int _)
    {
        ValidatedSetup = null;
        UpdateCompetitionRows();
        status.text = CapacityStatus();
    }

    public void OnKitChanged(int index)
    {
        string conflict = CampaignSetupRules.FindKitClash(SelectedKits());
        if (conflict.Length != 0)
        {
            kitDropdowns[index].SetValueWithoutNotify(acceptedKitValues[index]);
            status.text = conflict;
            return;
        }

        acceptedKitValues[index] = kitDropdowns[index].value;
        ValidatedSetup = null;
        status.text = CapacityStatus();
    }

    public void GoToDraft()
    {
        var kits = SelectedKits();
        var setup = new CampaignSetup
        {
            Format = format,
            TeamCount = SelectedTeamCount,
            LeagueSchedule = CampaignSetupRules.HasLeagueStage(format) ? (CampaignLeagueSchedule)leagueSchedule.value : null,
            KnockoutSchedule = CampaignSetupRules.HasKnockoutStage(format) ? (CampaignKnockoutSchedule)knockoutSchedule.value : null,
            AwayGoals = awayGoals.value == 1,
            StandingsTieBreaker = CampaignSetupRules.HasStandingsTieBreaker(format)
                ? (CampaignStandingsTieBreaker)standingsTieBreaker.value : null,
            MatchTieBreaker = CampaignSetupRules.HasKnockoutStage(format) ? (CampaignMatchTieBreaker)matchTieBreaker.value : null,
            PlayerAssistance = playerAssistance.value + 1,
            HomeKitId = kits[0]?.Id,
            AwayKitId = kits[1]?.Id,
            ThirdKitId = kits[2]?.Id,
            GoalkeeperKitId = kits[3]?.Id
        };
        string error = CampaignSetupRules.Validate(setup, capacity);
        if (error.Length != 0)
        {
            ValidatedSetup = null;
            status.text = error;
            return;
        }

        if (format == CampaignFormat.Season)
            setup.CupDraw = ValidatedSetup?.CupDraw
                ?? SeasonCupQualification.ForTeams(setup.TeamCount).Draw(new System.Random());
        ValidatedSetup = setup;
        status.text = "Setup validated. Campaign draft is unavailable.";
    }

    public void Back()
    {
        MainMenuManager.ReturnToCampaignMenu();
    }

    private int SelectedTeamCount => teamCounts.Length == 0 ? 0 : teamCounts[teamCount.value];

    private void UpdateCompetitionRows()
    {
        bool homeAndAway = CampaignSetupRules.HasKnockoutStage(format)
            && knockoutSchedule.value == (int)CampaignKnockoutSchedule.HomeAndAway;
        if (!homeAndAway) awayGoals.SetValueWithoutNotify(0);
        SetRowVisible(awayGoals, homeAndAway);

        bool showCupSummary = format == CampaignFormat.Season && SelectedTeamCount > 0;
        seasonCupSummary.gameObject.SetActive(showCupSummary);
        if (!showCupSummary) return;

        var entry = SeasonCupQualification.ForTeams(SelectedTeamCount);
        seasonCupSummary.text = entry.QualifyingMatchCount == 0
            ? $"Cup starts with {entry.MainRoundSize} teams."
            : $"Cup round of {entry.MainRoundSize}\n{entry.DirectEntryCount} random byes, {entry.QualifyingMatchCount} qualifying matches.";
    }

    private string CapacityStatus() => teamCounts.Length == 0
        ? CampaignSetupRules.CapacityError(format, capacity) : string.Empty;

    private TokenKitPreset[] SelectedKits() => kitDropdowns.Select((dropdown, index) =>
        dropdown.value == 0 ? null : kitOptions[index][dropdown.value - 1]).ToArray();

    private static void SetRowVisible(TMP_Dropdown dropdown, bool visible) =>
        dropdown.transform.parent.gameObject.SetActive(visible);

    private static void SetOptions(TMP_Dropdown dropdown, IEnumerable<string> options, int selected = 0)
    {
        dropdown.ClearOptions();
        dropdown.AddOptions(options.ToList());
        dropdown.SetValueWithoutNotify(selected);
        dropdown.RefreshShownValue();
    }
}
