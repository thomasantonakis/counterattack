using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CampaignHubMenu : MonoBehaviour
{
    public enum Page
    {
        Play, Simulate, Lineup, Standings, Schedule, TeamStats, PlayerStats, Rosters
    }

    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text campaignName;
    [SerializeField] private TMP_Text pageTitle;
    [SerializeField] private TMP_Text message;
    [SerializeField] private TMP_Text body;
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private TMP_Dropdown rosterTeam;
    [SerializeField] private TMP_Dropdown competition;
    [SerializeField] private CampaignBracketView bracket;
    [SerializeField] private GameObject lineupPanel;
    [SerializeField] private CampaignFormationSlot[] lineupSlots;
    [SerializeField] private TMP_Text[] rosterStatistics = Array.Empty<TMP_Text>();
    [SerializeField] private TMP_Text[] rosterStatisticHeadings = Array.Empty<TMP_Text>();
    [SerializeField] private Button rosterAppsSort;
    [SerializeField] private TMP_Text rosterAppsHeading;
    [SerializeField] private CampaignTableView tableView;
    [SerializeField] private Button saveLineup;
    [SerializeField] private Button[] menuButtons;
    [SerializeField] private GameObject menuCard;
    [SerializeField] private GameObject details;
    [SerializeField] private TMP_Text menuStatus;
    [SerializeField] private CampaignStatsTable statsTable;
    [SerializeField] private Button saveCampaign;
    [SerializeField] private Button nextMatchDay;
    [SerializeField] private TMP_Text nextMatchDayLabel;
    [SerializeField] private TMP_Text matchDayStatus;
    [SerializeField] private TMP_Text playMatchLabel;
    [SerializeField] private MenuConfirmation resumeMatchConfirmation;
    [SerializeField] private TMP_Text confirmationTitle;
    [SerializeField] private TMP_Text confirmationPrimaryLabel;
    [SerializeField] private TMP_Text confirmationAlternativeLabel;
    [SerializeField] private MenuConfirmation simulateMatchConfirmation;
    [SerializeField] private CampaignPrematchPanel prematch;
    [SerializeField] private CoinTossPanelController prematchCoinToss;

    private CampaignRoomMatch preparedMatch;

    private CampaignHubData data;
    private CampaignMatchDayProgress progress;
    private CampaignSave save;
    private Guid slot;
    private Page page;
    private int team;
    private int selectedSlot = -1;
    private int rosterAppsOrder;
    private int[] lineup;
    private Dictionary<int, CampaignRosterPlayer> playerRoster;
    private CampaignSaveStore store;
    private float nextWorkingCopy;
    private bool hasMatchCheckpoint;
    private const string ResumeMatchLabel = "Load match in progress";
    private const float WorkingCopyInterval = 30f;
    private const string FormationInstructions = "Drag a player to swap slots. Dimmed players are unavailable for the next fixture.";

    private void Start()
    {
        var current = CampaignSession.Current;
        if (!current.HasValue)
        {
            foreach (var button in menuButtons) button.interactable = false;
            saveCampaign.interactable = false;
            nextMatchDay.interactable = false;
            menuStatus.text = "Load or create a campaign first.";
            return;
        }

        (slot, save) = current.Value;
        data = new CampaignHubData(save);
        var random = new System.Random();
        progress = new CampaignMatchDayProgress(save, random.Next);
        title.text = $"{CampaignSetupRules.FormatName(save.Setup.Format)} Menu";
        campaignName.text = save.Setup.TeamName;
        statsTable.Initialize(data);
        rosterTeam.ClearOptions();
        rosterTeam.AddOptions(data.Teams.ToList());
        rosterTeam.SetValueWithoutNotify(0);
        rosterTeam.RefreshShownValue();
        CreateNewGameManager.FitDropdownTemplateToOptions(rosterTeam);
        competition.ClearOptions();
        if (CampaignSetupRules.HasLeagueStage(save.Setup.Format)) competition.AddOptions(new List<string> { "League" });
        if (CampaignSetupRules.HasKnockoutStage(save.Setup.Format)) competition.AddOptions(new List<string> { "Cup" });
        competition.SetValueWithoutNotify(0);
        competition.RefreshShownValue();
        CreateNewGameManager.FitDropdownTemplateToOptions(competition);
        nextWorkingCopy = Time.unscaledTime + WorkingCopyInterval;
        ShowMenu();
        RefreshMatchDay();
        if (CampaignRoomMatch.ConsumeShowResults()) ShowPage((int)Page.Schedule);
    }

    public void AdvanceMatchDay()
    {
        if (progress == null || resumeMatchConfirmation.IsOpen || simulateMatchConfirmation.IsOpen) return;
        if (progress.CanRestartSeason)
        {
            confirmationTitle.text = "Start a new Season with new draft?";
            confirmationPrimaryLabel.text = "SAME DRAFT";
            confirmationAlternativeLabel.text = "NEW DRAFT";
            resumeMatchConfirmation.Show(RestartWithSameDraft, RestartWithNewDraft);
            return;
        }

        try
        {
            if (!progress.Advance()) return;
            WriteWorkingCopy();
            ShowPage((int)Page.Schedule);
        }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error))
        {
            matchDayStatus.text = error.Message;
        }
    }

    private void RestartWithSameDraft()
    {
        try
        {
            var newSlot = (store ??= new CampaignSaveStore()).CreateWithSameDraft(save, out var newSeason);
            CampaignSession.Open(newSlot, newSeason);
            resumeMatchConfirmation.Close();
        }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error))
        {
            resumeMatchConfirmation.ShowError("Could not save the new season. Try again.");
            Debug.LogWarning(error.Message);
        }
    }

    private void RestartWithNewDraft()
    {
        var (completedSlot, completedSeason) = (slot, save);
        CampaignDraftMenu.Open(completedSeason.Setup, () => CampaignSession.Open(completedSlot, completedSeason));
        resumeMatchConfirmation.Close();
    }

    public void PlayNextMatch()
    {
        if (prematch.gameObject.activeSelf || resumeMatchConfirmation.IsOpen || simulateMatchConfirmation.IsOpen) return;
        if (progress?.PendingPlayerMatch is not { } fixture)
        {
            ShowPage((int)Page.Play);
            return;
        }

        if (RefreshMatchCheckpoint())
        {
            confirmationTitle.text = "Load Match or start it over?";
            confirmationPrimaryLabel.text = "LOAD MATCH";
            confirmationAlternativeLabel.text = "START OVER";
            resumeMatchConfirmation.Show(ResumeMatch, () =>
            {
                resumeMatchConfirmation.Close();
                ShowPrematch(fixture, restart: true);
            });
            return;
        }

        ShowPrematch(fixture, restart: false);
    }

    private void ResumeMatch()
    {
        try { CampaignRoomMatch.Resume(slot, save, progress, store ??= new CampaignSaveStore()); }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error))
        {
            resumeMatchConfirmation.ShowError("Could not resume the campaign match.");
            Debug.LogWarning(error.Message);
        }
    }

    private void ShowPrematch(CampaignFixture fixture, bool restart) =>
        prematch.Show(data.FixtureTeamName(fixture, true), data.FixtureTeamName(fixture, false),
            fixture.HomeTeam.Value, fixture.AwayTeam.Value, progress, fixture,
            (home, away) => StartPrematch(fixture, home, away, restart));

    private void StartPrematch(CampaignFixture fixture, int[] home, int[] away, bool restart)
    {
        if (preparedMatch != null) return;
        try
        {
            preparedMatch = CampaignRoomMatch.Prepare(slot, save, progress, store ??= new CampaignSaveStore(),
                fixture, home, away, restart, out var tossSettings);
            prematchCoinToss.transform.SetAsLastSibling();
            if (!prematchCoinToss.Open(tossSettings))
                throw new System.IO.InvalidDataException("The campaign coin toss panel could not open.");
            prematch.SetTossInProgress(true);
            StartCoroutine(FinishPrematch(restart));
        }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error)) { HandlePrematchFailure(error); }
    }

    private IEnumerator FinishPrematch(bool restart)
    {
        yield return new WaitWhile(() => prematchCoinToss.IsOpen);
        try
        {
            preparedMatch.LaunchPrepared(prematchCoinToss.Result);
            preparedMatch = null;
            if (restart) WriteWorkingCopy();
        }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error)) { HandlePrematchFailure(error); }
    }

    private void HandlePrematchFailure(Exception error)
    {
        preparedMatch?.DiscardPreparation();
        preparedMatch = null;
        prematch.SetTossInProgress(false);
        prematch.ShowError("Could not start the match. Try again.");
        Debug.LogWarning(error.Message);
    }

    private void OnDestroy() => preparedMatch?.DiscardPreparation();

    public void SimulateNextMatch()
    {
        if (resumeMatchConfirmation.IsOpen || simulateMatchConfirmation.IsOpen) return;
        if (RefreshMatchCheckpoint())
        {
            simulateMatchConfirmation.Show(() =>
            {
                simulateMatchConfirmation.Close();
                SimulateMatch();
            });
            return;
        }

        SimulateMatch();
    }

    private void SimulateMatch()
    {
        if (progress?.SimulatePlayer() != true)
        {
            ShowPage((int)Page.Simulate);
            return;
        }

        WriteWorkingCopy();
        ShowPage((int)Page.Schedule);
    }

    private bool RefreshMatchCheckpoint()
    {
        hasMatchCheckpoint = progress?.PendingPlayerMatch is { } fixture
            && CampaignRoomMatch.HasCheckpoint(slot, save, fixture, store ??= new CampaignSaveStore());
        playMatchLabel.text = hasMatchCheckpoint ? ResumeMatchLabel : PageName(Page.Play);
        return hasMatchCheckpoint;
    }

    private void RefreshMatchDay()
    {
        RefreshMatchCheckpoint();
        nextMatchDay.interactable = progress.CanAdvance || progress.CanRestartSeason;
        nextMatchDayLabel.text = progress.CanRestartSeason ? "Restart Season" : "Go to Next Match Day";
        var day = progress.CurrentDay;
        if (day == null)
        {
            matchDayStatus.text = "Campaign ready to start";
            return;
        }
        string name = CampaignHubData.DayName(day);
        var fixture = progress.PendingPlayerMatch;
        matchDayStatus.text = fixture != null ? $"{name} · {data.FixtureName(fixture)}"
            : progress.CanAdvance ? $"{name} complete" : "Campaign complete";
    }

    private void Update()
    {
        if (save == null || Time.unscaledTime < nextWorkingCopy) return;
        nextWorkingCopy = Time.unscaledTime + WorkingCopyInterval;
        WriteWorkingCopy();
    }

    private void WriteWorkingCopy()
    {
        try { (store ??= new CampaignSaveStore()).SaveWorkingCopy(slot, save); }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error))
        {
            Debug.LogWarning($"Could not write campaign working copy: {error.Message}");
        }
    }

    public void SaveCampaign()
    {
        if (save == null) return;
        try
        {
            (store ??= new CampaignSaveStore()).Save(slot, save);
            menuStatus.text = "Campaign saved.";
        }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error))
        {
            menuStatus.text = "Could not save campaign. Try again.";
            Debug.LogWarning(error.Message);
        }
    }

    public void ShowMenu()
    {
        CancelFormationDrag();
        details.SetActive(false);
        menuCard.SetActive(true);
        if (data != null) menuButtons[0].Select();
    }

    public void ShowPage(int index)
    {
        if (data == null || index < 0 || index >= menuButtons.Length) return;
        CancelFormationDrag();
        details.SetActive(true);
        page = (Page)index;
        RefreshMatchDay();
        pageTitle.text = page == Page.Play && hasMatchCheckpoint ? ResumeMatchLabel : PageName(page);
        message.text = FormationInstructions;
        selectedSlot = -1;
        if (page == Page.Lineup)
        {
            playerRoster = data.RosterCards(CampaignDraft.HumanTeamIndex);
            lineup = data.EditDefaultLineup();
        }
        Render();
        scroll.verticalNormalizedPosition = 1f;
    }

    public void ChangeRosterTeam(int index)
    {
        if (data == null || page != Page.Rosters || index < 0 || index >= data.Teams.Count) return;
        team = index;
        Render();
    }

    public void ChangeCompetition(int _)
    {
        if (data != null && page == Page.Standings) Render();
    }

    private void CancelFormationDrag()
    {
        foreach (var formation in lineupSlots)
            formation.GetComponent<PlayerSlotDragHandler>().OnEndDrag(null);
    }

    public void Back()
    {
        if (resumeMatchConfirmation.IsOpen || simulateMatchConfirmation.IsOpen) return;
        if (save != null) WriteWorkingCopy();
        MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
        UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
    }

    public void SelectLineupSlot(int index)
    {
        if (page != Page.Lineup || lineup == null || index < 0 || index >= lineup.Length) return;
        message.text = FormationInstructions;
        if (selectedSlot == index) selectedSlot = -1;
        else if (selectedSlot < 0) selectedSlot = index;
        else if (CampaignDraft.IsGoalkeeperJersey(selectedSlot + 1) != CampaignDraft.IsGoalkeeperJersey(index + 1))
            message.text = "Swap goalkeepers with goalkeepers and outfielders with outfielders.";
        else
        {
            SwapFormation(selectedSlot, index);
            return;
        }
        RenderLineup();
    }

    internal bool CanDragFormation => page == Page.Lineup && lineupPanel.activeInHierarchy && lineup != null;

    internal bool CanSwapFormation(int source, int target) =>
        CanDragFormation && source != target && source >= 0 && source < lineup.Length && target >= 0 && target < lineup.Length
        && CampaignDraft.IsGoalkeeperJersey(source + 1) == CampaignDraft.IsGoalkeeperJersey(target + 1);

    internal void SwapFormation(int source, int target)
    {
        if (!CanSwapFormation(source, target)) return;
        (lineup[source], lineup[target]) = (lineup[target], lineup[source]);
        selectedSlot = -1;
        message.text = FormationInstructions;
        RenderLineup();
    }

    public void SaveLineup()
    {
        if (page != Page.Lineup || lineup == null || !saveLineup.interactable) return;
        save.DefaultLineup = (int[])lineup.Clone();
        selectedSlot = -1;
        message.text = "Formation applied. Use Save Campaign to commit it to disk.";
        RenderLineup();
    }

    private void Render()
    {
        bool lineupMode = page == Page.Lineup;
        bool rosterMode = page == Page.Rosters;
        lineupPanel.SetActive(lineupMode || rosterMode);
        saveLineup.gameObject.SetActive(lineupMode);
        message.gameObject.SetActive(lineupMode);
        rosterTeam.transform.parent.gameObject.SetActive(rosterMode);
        foreach (var column in rosterStatistics) column.gameObject.SetActive(rosterMode);
        foreach (var heading in rosterStatisticHeadings) heading.gameObject.SetActive(rosterMode);
        if (rosterAppsSort != null) rosterAppsSort.gameObject.SetActive(rosterMode);
        competition.transform.parent.gameObject.SetActive(page == Page.Standings && competition.options.Count > 1);
        bool showStats = page == Page.PlayerStats;
        bool showBracket = page == Page.Standings && competition.options.Count > 0
            && competition.options[competition.value].text == "Cup";
        bool showTable = !showBracket && (page is Page.Schedule or Page.Standings or Page.TeamStats);
        scroll.gameObject.SetActive(!lineupMode && !rosterMode && !showStats && !showTable && !showBracket);
        if (!showTable) tableView.Hide();
        if (showBracket) bracket.Show(data);
        else bracket.Hide();
        if (showStats) statsTable.Show();
        else statsTable.Hide();
        if (lineupMode) RenderLineup();
        else if (rosterMode)
        {
            var roster = data.RosterCards(team);
            int[] order = team == CampaignDraft.HumanTeamIndex ? data.EditDefaultLineup()
                : Enumerable.Range(1, CampaignDraft.SquadSize).ToArray();
            if (rosterAppsOrder != 0)
            {
                var stats = data.PlayerStats(team).ToDictionary(row => row.Jersey, row => row.Stats);
                order = rosterAppsOrder > 0
                    ? order.OrderByDescending(jersey => stats[jersey].Appearances)
                        .ThenBy(jersey => stats[jersey].SubstituteAppearances).ToArray()
                    : order.OrderBy(jersey => stats[jersey].Appearances)
                        .ThenByDescending(jersey => stats[jersey].SubstituteAppearances).ToArray();
            }
            RenderSlots(order, roster, team);
        }
        else if (showTable) RenderTable();
        else if (!showStats && !showBracket) body.text = NextMatch();
    }

    private void RenderLineup()
    {
        RenderSlots(lineup, playerRoster, CampaignDraft.HumanTeamIndex);
        saveLineup.interactable = playerRoster.Count == CampaignDraft.SquadSize && !lineup.SequenceEqual(data.EditDefaultLineup());
        if (playerRoster.Count == 0) message.text = "The squad is unavailable for this campaign.";
    }

    public void SortRosterAppearances()
    {
        if (page != Page.Rosters) return;
        rosterAppsOrder = rosterAppsOrder switch { 0 => 1, 1 => -1, _ => 0 };
        Render();
    }

    private void RenderSlots(int[] order, Dictionary<int, CampaignRosterPlayer> roster, int teamIndex)
    {
        if (rosterAppsSort != null) rosterAppsSort.interactable = page == Page.Rosters;
        if (rosterAppsHeading != null)
            rosterAppsHeading.text = page == Page.Rosters && rosterAppsOrder != 0
                ? (rosterAppsOrder > 0 ? "Apps ▼" : "Apps ▲") : "Apps";

        Dictionary<int, CampaignPlayerStatistics> stats = null;
        save.PlayerStats?.TryGetValue(teamIndex, out stats);
        bool formation = page == Page.Lineup;
        string[][] rows = formation ? null : new string[lineupSlots.Length][];
        for (int index = 0; index < lineupSlots.Length; index++)
        {
            int jersey = order[index];
            bool found = roster.TryGetValue(jersey, out var card);
            lineupSlots[index].gameObject.SetActive(found);
            if (!found) continue;
            CampaignPlayerStatistics player = null;
            stats?.TryGetValue(jersey, out player);
            player ??= new CampaignPlayerStatistics();
            lineupSlots[index].Render(jersey, card, selectedSlot == index,
                formation && !player.CanPlay(jersey), formation && player.IsTired(jersey));
            if (formation) continue;

            string streak = CampaignDraft.IsGoalkeeperJersey(jersey) ? player.Consecutive.ToString() : player.Consecutive switch
            {
                >= 4 => $"{player.Consecutive} · Exhausted",
                3 => "3 · Tired",
                _ => player.Consecutive.ToString()
            };
            rows[index] = new[] { player.AppearanceLabel, streak, player.Goals.ToString(),
                player.Assists.ToString(), player.YellowCards.ToString(), player.RedCards.ToString(),
                progress.NextAvailableMatchDay(teamIndex, player.SuspensionMatchesRemaining),
                progress.NextAvailableMatchDay(teamIndex, player.InjuryMatchesRemaining) };
        }

        if (formation) return;
        for (int column = 0; column < rosterStatistics.Length; column++)
        {
            int index = column;
            var values = rows.Select((row, position) => position < 11
                ? row?[index] ?? " " : $"<voffset=-5px>{row?[index] ?? " "}</voffset>");
            rosterStatistics[column].text = "<line-height=42px>" + string.Join("\n", values);
        }
    }

    private string NextMatch()
    {
        var fixture = progress.PendingPlayerMatch;
        if (fixture == null)
            return progress.CanAdvance ? "Select Go to Next Match Day to prepare the next fixtures."
                : "There is no human fixture waiting to be played.";
        return $"{CampaignHubData.DayName(progress.CurrentDay)}\n{data.FixtureName(fixture)}\n\n" +
            $"Select {(hasMatchCheckpoint ? ResumeMatchLabel : PageName(Page.Play))} or Simulate Next Match on the card.";
    }

    private void RenderTable()
    {
        switch (page)
        {
            case Page.Schedule:
                var reports = new Dictionary<string[], Func<CampaignFixtureReport>>();
                var rows = ScheduleRows(reports, out int firstRow);
                tableView.Show(null, new[] { .325f, .105f, .05f, .105f, .325f, .09f }, rows, firstRow, reports);
                break;
            case Page.Standings:
                var standingsColumns = new[] { "Pos.", "Team", "Played", "Wins", "Draws", "Losses",
                    "Goals For", "Goals Against", "Goal Diff", "Pts" };
                tableView.Show(standingsColumns, new[] { .06f, .24f, .082f, .073f, .076f, .079f,
                    .09f, .12f, .105f, .075f }, StandingsRows());
                break;
            case Page.TeamStats:
                tableView.Show(new[] { "Team", "Played", "Goals For", "Goals Against", "Yellow Cards", "Red Cards" },
                    new[] { .32f, .10f, .13f, .15f, .15f, .15f }, TeamStatsRows());
                break;
        }
    }

    private List<(string, string[])> ScheduleRows(Dictionary<string[], Func<CampaignFixtureReport>> reports, out int firstRow)
    {
        var rows = new List<(string, string[])>();
        var rosters = new Dictionary<int, Dictionary<int, string>>();
        firstRow = 0;
        if (data.MatchDays.Length == 0) rows.Add(("There is no calendar for this campaign.", null));
        bool season = save.Setup.Format == CampaignFormat.Season;
        var secondLegs = new HashSet<CampaignStage>(data.MatchDays.Where(day => day.Leg == 2).Select(day => day.Stage));
        for (int index = 0; index < data.MatchDays.Length; index++)
        {
            var day = data.MatchDays[index];
            if (index <= save.CurrentMatchDay && day.Fixtures.All(fixture => fixture.Played))
                firstRow = rows.Count;
            bool league = day.Stage == CampaignStage.League;
            bool groups = day.Stage == CampaignStage.GroupStage;
            bool cup = !groups && !league;
            string label = league ? $"{(season ? "League: " : "")}Match Day {day.Number}"
                : cup ? $"{(season ? "Cup - " : "")}{CampaignHubData.RoundName(day.Stage)}" +
                    (secondLegs.Contains(day.Stage) ? $" - Leg {day.Leg}" : "")
                : CampaignHubData.DayName(day);
            rows.Add((label, null));
            if (groups && data.Groups.Length > 0)
            {
                for (int group = 0; group < data.Groups.Length; group++)
                {
                    var members = data.Groups[group];
                    rows.Add(($"Group {(char)('A' + group)}", null));
                    AddFixtures(day.Fixtures.Where(fixture => members.Contains(fixture.Home.Index)));
                }
            }
            else AddFixtures(day.Fixtures);
            if (!cup)
                foreach (int bye in day.ByeTeams)
                    rows.Add((null, new[] { data.Teams[bye], "", "", "", "BYE", "" }));
        }
        return rows;

        void AddFixtures(IEnumerable<CampaignFixture> fixtures)
        {
            foreach (var fixture in fixtures)
            {
                string[] cells = { data.FixtureTeamName(fixture, true), FormatScore(fixture.HomeGoals, fixture.HomePenalties),
                    "-", FormatScore(fixture.AwayGoals, fixture.AwayPenalties), data.FixtureTeamName(fixture, false),
                    ConditionIcons(fixture) };
                rows.Add((null, cells));
                if (!fixture.Played || !fixture.HomeTeam.HasValue || !fixture.AwayTeam.HasValue) continue;
                reports[cells] = () => CampaignFixtureReport.Build(fixture, cells[0], cells[4],
                    Roster(fixture.HomeTeam.Value), Roster(fixture.AwayTeam.Value));
            }

            Dictionary<int, string> Roster(int teamIndex)
            {
                if (!rosters.TryGetValue(teamIndex, out var roster))
                    rosters[teamIndex] = roster = data.Roster(teamIndex);
                return roster;
            }
        }
    }

    private static string ConditionIcons(CampaignFixture fixture)
    {
        string clock = fixture.Kickoff switch
        {
            FixtureLighting.MidAfternoon => "Clock5",
            FixtureLighting.Sunset => "Clock7",
            FixtureLighting.LateNight => "Clock9",
            _ => null
        };
        return clock == null || !fixture.Weather.HasValue ? ""
            : $"<sprite=\"CampaignFixtureIcons\" name=\"{clock}\">  <sprite=\"CampaignFixtureIcons\" name=\"{fixture.Weather}\">";
    }

    private static string FormatScore(int? goals, int? penalties) =>
        penalties.HasValue ? $"{goals} ({penalties})" : goals?.ToString() ?? "";

    private IEnumerable<(string, string[])> StandingsRows()
    {
        if (!CampaignSetupRules.HasLeagueStage(save.Setup.Format))
        {
            yield return ("Standings are available for leagues and group stages.", null);
            yield break;
        }

        var table = new CampaignTeamTable(data);
        bool headToHead = save.Setup.StandingsTieBreaker == CampaignStandingsTieBreaker.AmongTyingTeamsFirst;
        var groups = data.Groups.Length == 0 ? new[] { Enumerable.Range(0, data.Teams.Count).ToArray() } : data.Groups;
        for (int group = 0; group < groups.Length; group++)
        {
            if (data.Groups.Length > 0) yield return ($"Group {(char)('A' + group)}", null);
            int position = 1;
            foreach (var row in table.Standings(groups[group], headToHead))
                yield return (null, new[] { (position++).ToString(), data.Teams[row.Team], row.Played.ToString(),
                    row.Wins.ToString(), row.Draws.ToString(), row.Losses.ToString(), row.GoalsFor.ToString(),
                    row.GoalsAgainst.ToString(), row.GoalDifference.ToString(), row.Points.ToString() });
        }
    }

    private IEnumerable<(string, string[])> TeamStatsRows()
    {
        foreach (var row in new CampaignTeamTable(data).AllTeams())
        {
            Dictionary<int, CampaignPlayerStatistics> players = null;
            save.PlayerStats?.TryGetValue(row.Team, out players);
            yield return (null, new[] { data.Teams[row.Team], row.Played.ToString(), row.GoalsFor.ToString(),
                row.GoalsAgainst.ToString(), (players?.Values.Sum(stat => stat.YellowCards) ?? 0).ToString(),
                (players?.Values.Sum(stat => stat.RedCards) ?? 0).ToString() });
        }
    }

    public static string PageName(Page section) => section switch
    {
        Page.Lineup => "Formation",
        Page.Play => "Play Next Match",
        Page.Simulate => "Simulate Next Match",
        Page.TeamStats => "Team Stats",
        Page.PlayerStats => "Player Stats",
        _ => section.ToString()
    };
}
