using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class CampaignSetupMenu : MonoBehaviour
{
    public const string SceneName = "CampaignSetup";
    private static CampaignFormat requestedFormat;
    private static CampaignSetup returnedSetup;

    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text draftActionLabel;
    [SerializeField] private TMP_Text status;
    [SerializeField] private TMP_Text seasonCupSummary;
    [SerializeField] private TMP_Dropdown teamCount;
    [SerializeField] private TMP_Dropdown leagueSchedule;
    [SerializeField] private TMP_Dropdown knockoutSchedule;
    [SerializeField] private TMP_Dropdown awayGoals;
    [SerializeField] private TMP_Dropdown standingsTieBreaker;
    [SerializeField] private TMP_Dropdown matchTieBreaker;
    [SerializeField] private TMP_InputField teamName;
    [SerializeField] private TMP_Dropdown playerAssistance;
    [SerializeField] private TMP_Dropdown aiDifficulty;
    [SerializeField] private TMP_Dropdown internationalTeam;
    [SerializeField] private TMP_Dropdown homeKit;
    [SerializeField] private TMP_Dropdown awayKit;
    [SerializeField] private TMP_Dropdown thirdKit;
    [SerializeField] private TMP_Dropdown goalkeeperKit;

    private CampaignFormat format;
    private int capacity;
    private int[] teamCounts;
    private string[] internationalTeams;
    private (TokenKitPreset Home, TokenKitPreset Away)[] internationalKitOptions;
    private (TokenKitPreset Home, TokenKitPreset Away) internationalKits;
    private NationalKitDropdownPreview internationalPreview;
    private bool IsWorldCup => format == CampaignFormat.WorldCup;
    private TMP_Dropdown[] kitDropdowns;
    private TokenKitPreset[][] kitOptions;
    private readonly int[] acceptedKitValues = new int[4];
    public CampaignSetup ValidatedSetup { get; private set; }

    public static void Open(CampaignFormat format)
    {
        if (format == CampaignFormat.WorldCup && !OfflineContentAccess.CanSelect(OfflineContentAccess.InternationalTeams)) return;
        requestedFormat = format;
        returnedSetup = null;
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        SceneManager.LoadScene(SceneName);
    }

    internal static void ReturnFromDraft(CampaignSetup config)
    {
        requestedFormat = config.Format;
        returnedSetup = config;
        MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
        SceneManager.LoadScene(SceneName);
    }

    private void Start()
    {
        var config = returnedSetup;
        returnedSetup = null;
        Initialize(requestedFormat, CampaignSetupRules.AvailableTeamCapacity());
        if (config != null) RestoreSetup(config);
        OfflineContentAccess.Subscribe(RefreshOfflineAccess);
    }

    private void OnDestroy() => OfflineContentAccess.Unsubscribe(RefreshOfflineAccess);

    private void RefreshOfflineAccess()
    {
        if (kitOptions == null) return;
        int previousCount = SelectedTeamCount;
        capacity = CampaignSetupRules.AvailableTeamCapacity();
        teamCounts = CampaignSetupRules.TeamCounts(format, capacity);
        SetOptions(teamCount, teamCounts.Length == 0 ? new[] { "Unavailable" }
            : teamCounts.Select(count => count.ToString()).ToArray(), Math.Max(0, Array.IndexOf(teamCounts, previousCount)));
        teamCount.interactable = teamCounts.Length > 1;
        for (int i = 0; i < kitDropdowns.Length; i++)
        {
            for (int index = 0; index < kitOptions[i].Length; index++)
            {
                var kit = kitOptions[i][index];
                kitDropdowns[i].options[index + 1].text = OfflineContentAccess.Label(kit.DisplayName, kit.EntitlementId);
            }
            kitDropdowns[i].RefreshShownValue();
            KitDropdownPreview.Refresh(kitDropdowns[i]);
        }
        if (IsWorldCup)
        {
            for (int i = 0; i < internationalTeams.Length; i++)
                internationalTeam.options[i].text = OfflineContentAccess.Label(internationalTeams[i], OfflineContentAccess.InternationalTeams);
            internationalTeam.RefreshShownValue();
        }

        ValidatedSetup = null;
        UpdateCompetitionRows();
        status.text = CapacityStatus();
    }

    private void RestoreSetup(CampaignSetup config)
    {
        teamName.SetTextWithoutNotify(config.TeamName);
        teamCount.SetValueWithoutNotify(Math.Max(0, Array.IndexOf(teamCounts, config.TeamCount)));
        leagueSchedule.SetValueWithoutNotify((int)config.LeagueSchedule.GetValueOrDefault());
        UpdateCompetitionRows();
        knockoutSchedule.SetValueWithoutNotify((int)config.KnockoutSchedule.GetValueOrDefault());
        awayGoals.SetValueWithoutNotify(config.AwayGoals ? 1 : 0);
        standingsTieBreaker.SetValueWithoutNotify((int)config.StandingsTieBreaker.GetValueOrDefault());
        matchTieBreaker.SetValueWithoutNotify((int)config.MatchTieBreaker.GetValueOrDefault());
        playerAssistance.SetValueWithoutNotify(config.PlayerAssistance - 1);
        aiDifficulty.SetValueWithoutNotify(Math.Max(0, AIManager.GafferGeneration(config.AIDifficulty) - 1));

        var ids = new[] { config.HomeKitId, config.AwayKitId, config.ThirdKitId, config.GoalkeeperKitId };
        for (int index = 0; index < kitDropdowns.Length; index++)
        {
            string activeId = TokenKitCatalog.GetPresetByIdOrAlias(ids[index])?.Id;
            acceptedKitValues[index] = Array.FindIndex(kitOptions[index], preset => preset.Id == activeId) + 1;
            kitDropdowns[index].SetValueWithoutNotify(acceptedKitValues[index]);
        }
        ValidatedSetup = config;
        UpdateCompetitionRows();
        RefreshPreviews();
    }

    internal void Initialize(CampaignFormat selectedFormat, int teamCapacity)
    {
        format = selectedFormat;
        capacity = teamCapacity;
        ValidatedSetup = null;
        teamName.SetTextWithoutNotify(string.Empty);
        title.text = $"{CampaignSetupRules.FormatName(format)} Setup";

        teamCounts = CampaignSetupRules.TeamCounts(format, capacity);
        SetOptions(teamCount, teamCounts.Length == 0
            ? new[] { "Unavailable" } : teamCounts.Select(count => count.ToString()).ToArray());
        teamCount.interactable = teamCounts.Length > 1;

        bool worldCup = IsWorldCup;
        SetRowVisible(teamName, !worldCup);
        draftActionLabel.text = worldCup ? "Confirm Setup" : "Go to Draft";
        SetOptions(leagueSchedule, worldCup
            ? new[] { "Single Round Robin" } : new[] { "Single Round Robin", "Double Round Robin" });
        SetOptions(knockoutSchedule, worldCup
            ? new[] { "Knockout" } : new[] { "Knockout", "Home & Away" });
        leagueSchedule.interactable = knockoutSchedule.interactable = !worldCup;
        SetOptions(awayGoals, new[] { "Off", "On" });
        SetOptions(standingsTieBreaker, new[] { "Among tying teams first", "Overall season first" });
        SetOptions(matchTieBreaker, new[] { "Extra Time and Penalties", "Penalties" });
        SetOptions(playerAssistance, new[] { "Novice", "Intermediate", "Experienced" }, 1);
        SetOptions(aiDifficulty, AIManager.Gaffers);

        SetRowVisible(leagueSchedule, CampaignSetupRules.HasLeagueStage(format));
        SetRowVisible(knockoutSchedule, CampaignSetupRules.HasKnockoutStage(format));
        SetRowVisible(standingsTieBreaker, CampaignSetupRules.HasStandingsTieBreaker(format));
        SetRowVisible(matchTieBreaker, CampaignSetupRules.HasKnockoutStage(format));
        UpdateCompetitionRows();

        var presets = TokenKitCatalog.GetSelectablePresets().ToArray();
        var outfield = presets.Where(kit => !CampaignSetupRules.IsGoalkeeperKit(kit)).ToArray();
        var keepers = presets.Where(CampaignSetupRules.IsGoalkeeperKit).ToArray();
        kitOptions = new[] { outfield, outfield, outfield, keepers };
        kitDropdowns = new[] { homeKit, awayKit, thirdKit, goalkeeperKit };
        Array.Clear(acceptedKitValues, 0, acceptedKitValues.Length);
        for (int index = 0; index < kitDropdowns.Length; index++)
        {
            SetOptions(kitDropdowns[index], new[] { "Select a kit" }
                .Concat(kitOptions[index].Select(kit => OfflineContentAccess.Label(kit.DisplayName, kit.EntitlementId))).ToArray());
            KitDropdownPreview.Bind(kitDropdowns[index], kitOptions[index], index == 3 ? "1" : "10", firstKitIndex: 1);
        }

        SetRowVisible(homeKit, !worldCup);
        SetRowVisible(awayKit, !worldCup);
        SetRowVisible(thirdKit, !worldCup);
        SetRowVisible(internationalTeam, worldCup);
        if (worldCup)
        {
            internationalTeams = CreateNewGameManager.LoadInternationalTeamNames();
            internationalKitOptions = internationalTeams.Select(CampaignSetupRules.InternationalKits).ToArray();
            internationalPreview = internationalTeam.GetComponent<NationalKitDropdownPreview>();
            internationalPreview.Bind(internationalKitOptions);
            int defaultNation = UnityEngine.Random.Range(0, internationalTeams.Length);
            SetOptions(internationalTeam, internationalTeams.Select(name => OfflineContentAccess.Label(name, OfflineContentAccess.InternationalTeams)).ToArray(), defaultNation);
            OnInternationalTeamChanged(defaultNation);
            SelectDefaultKit(3, "gk3");
        }
        else
        {
            SelectDefaultKit(3, "gk3");
            SelectDefaultKit(0, "Ajax");
            SelectDefaultKit(1, "Juventus");
            SelectDefaultKit(2, "Betis");
        }

        RefreshPreviews();
        status.text = CapacityStatus();
    }

    public void OnTeamNameChanged(string _)
    {
        ValidatedSetup = null;
        status.text = CapacityStatus();
    }

    public void OnCompetitionSettingChanged(int _)
    {
        ValidatedSetup = null;
        UpdateCompetitionRows();
        status.text = CapacityStatus();
    }

    private void SelectDefaultKit(int slot, string preferredId)
    {
        var kits = SelectedKits();
        var options = kitOptions[slot];
        var preferred = TokenKitCatalog.GetPresetByIdOrAlias(preferredId);
        foreach (var kit in options.OrderByDescending(option => option == preferred))
        {
            if (!OfflineContentAccess.CanSelect(kit.EntitlementId)) continue;

            kits[slot] = kit;
            if (FindKitClash(kits).Length > 0) continue;

            int value = Array.IndexOf(options, kit) + 1;
            kitDropdowns[slot].SetValueWithoutNotify(value);
            acceptedKitValues[slot] = value;
            return;
        }
    }

    private string FindKitClash(TokenKitPreset[] kits) => IsWorldCup
        ? CampaignSetupRules.FindWorldCupGoalkeeperClash(kits[0], kits[1], kits[3])
        : CampaignSetupRules.FindKitClash(kits);

    public void OnKitChanged(int index)
    {
        var kits = SelectedKits();
        string conflict = OfflineContentAccess.KitError(SelectedKit(index));
        if (conflict.Length == 0)
            conflict = FindKitClash(kits);
        if (conflict.Length != 0)
        {
            kitDropdowns[index].SetValueWithoutNotify(acceptedKitValues[index]);
            status.text = conflict;
            return;
        }

        acceptedKitValues[index] = kitDropdowns[index].value;
        RefreshPreviews();
        ValidatedSetup = null;
        status.text = CapacityStatus();
    }

    public void OnInternationalTeamChanged(int index)
    {
        internationalKits = internationalKitOptions[index];
        internationalPreview.Select(index);
        var keeper = SelectedKit(3);
        string conflict = CampaignSetupRules.FindWorldCupGoalkeeperClash(internationalKits.Home, internationalKits.Away, keeper);
        if (conflict.Length > 0)
        {
            goalkeeperKit.SetValueWithoutNotify(0);
            acceptedKitValues[3] = 0;
        }

        RefreshPreviews();
        ValidatedSetup = null;
        status.text = conflict.Length > 0 ? conflict : CapacityStatus();
    }

    public void GoToDraft()
    {
        var kits = SelectedKits();
        string nation = IsWorldCup ? internationalTeams[internationalTeam.value] : null;
        var setup = new CampaignSetup
        {
            Format = format,
            TeamCount = SelectedTeamCount,
            TeamName = nation ?? teamName.text.Trim(),
            LeagueSchedule = CampaignSetupRules.HasLeagueStage(format) ? (CampaignLeagueSchedule)leagueSchedule.value : null,
            KnockoutSchedule = CampaignSetupRules.HasKnockoutStage(format) ? (CampaignKnockoutSchedule)knockoutSchedule.value : null,
            AwayGoals = awayGoals.value == 1,
            StandingsTieBreaker = CampaignSetupRules.HasStandingsTieBreaker(format)
                ? (CampaignStandingsTieBreaker)standingsTieBreaker.value : null,
            MatchTieBreaker = CampaignSetupRules.HasKnockoutStage(format) ? (CampaignMatchTieBreaker)matchTieBreaker.value : null,
            PlayerAssistance = playerAssistance.value + 1,
            AIDifficulty = aiDifficulty.options[aiDifficulty.value].text,
            InternationalTeam = nation,
            HomeKitId = kits[0]?.Id,
            AwayKitId = kits[1]?.Id,
            ThirdKitId = kits[2]?.Id,
            GoalkeeperKitId = kits[3]?.Id
        };
        EntitlementManager.Instance.RefreshCommercialOwnership();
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
        status.text = "Setup validated.";
        if (!Application.isPlaying) return;
        if (CampaignDraft.NeedsDraft(setup.Format))
        {
            CampaignDraftMenu.Open(setup);
            return;
        }
        try
        {
            var slot = new CampaignSaveStore().Create(setup, null, out var save);
            CampaignSession.Open(slot, save);
        }
        catch (System.Exception exception) when (CampaignSaveStore.IsSaveError(exception))
        {
            status.text = "Could not save campaign. Try again.";
            Debug.LogWarning(exception.Message);
        }
    }

    public void Back()
    {
        MainMenuManager.ReturnToCampaignMenu();
    }

    private int SelectedTeamCount => teamCounts.Length == 0 ? 0 : teamCounts[teamCount.value];

    private void UpdateCompetitionRows()
    {
        if (format == CampaignFormat.Season)
        {
            bool allowHomeAndAway = leagueSchedule.value == (int)CampaignLeagueSchedule.DoubleRoundRobin;
            if (knockoutSchedule.options.Count != (allowHomeAndAway ? 2 : 1))
            {
                int selected = allowHomeAndAway ? knockoutSchedule.value : 0;
                SetOptions(knockoutSchedule, allowHomeAndAway ? new[] { "Knockout", "Home & Away" }
                    : new[] { "Knockout" }, selected);
            }
            knockoutSchedule.interactable = allowHomeAndAway;
        }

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

    private string CapacityStatus()
    {
        if (IsWorldCup)
        {
            string error = OfflineContentAccess.SelectionError(OfflineContentAccess.InternationalTeams, "World Cup");
            if (error.Length > 0) return error;
        }
        string kitError = SelectedKits().Select(OfflineContentAccess.KitError).FirstOrDefault(error => error.Length > 0);
        if (kitError != null) return kitError;
        return teamCounts.Length == 0
            ? CampaignSetupRules.CapacityError(format, capacity)
            : CampaignScheduleBuilder.SeasonCalendarError(new CampaignSetup
            {
                Format = format,
                TeamCount = SelectedTeamCount,
                LeagueSchedule = (CampaignLeagueSchedule)leagueSchedule.value,
                KnockoutSchedule = (CampaignKnockoutSchedule)knockoutSchedule.value
            });
    }

    private TokenKitPreset SelectedKit(int index)
    {
        int value = kitDropdowns[index].value;
        return value == 0 ? null : kitOptions[index][value - 1];
    }

    private TokenKitPreset[] SelectedKits() => IsWorldCup
        ? new[] { internationalKits.Home, internationalKits.Away, null, SelectedKit(3) }
        : new[] { SelectedKit(0), SelectedKit(1), SelectedKit(2), SelectedKit(3) };

    private void RefreshPreviews()
    {
        foreach (var dropdown in kitDropdowns)
            KitDropdownPreview.Refresh(dropdown);
    }

    private static void SetRowVisible(Selectable control, bool visible) =>
        control.transform.parent.gameObject.SetActive(visible);

    private static void SetOptions(TMP_Dropdown dropdown, IEnumerable<string> options, int selected = 0)
    {
        dropdown.ClearOptions();
        dropdown.AddOptions(options.ToList());
        dropdown.SetValueWithoutNotify(selected);
        dropdown.RefreshShownValue();
    }
}
