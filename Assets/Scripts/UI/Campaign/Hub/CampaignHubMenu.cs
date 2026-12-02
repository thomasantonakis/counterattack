using System;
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
    [SerializeField] private GameObject teamFilter;
    [SerializeField] private TMP_Text teamLabel;
    [SerializeField] private GameObject lineupPanel;
    [SerializeField] private CampaignFormationSlot[] lineupSlots;
    [SerializeField] private CampaignTableView tableView;
    [SerializeField] private Button saveLineup;
    [SerializeField] private Button[] menuButtons;
    [SerializeField] private GameObject menuCard;
    [SerializeField] private GameObject details;
    [SerializeField] private TMP_Text menuStatus;
    [SerializeField] private CampaignStatsTable statsTable;
    [SerializeField] private Button saveCampaign;

    private CampaignHubData data;
    private CampaignSave save;
    private Guid slot;
    private Page page;
    private int team;
    private int selectedSlot = -1;
    private int[] lineup;
    private Dictionary<int, CampaignRosterPlayer> playerRoster;
    private CampaignSaveStore store;
    private float nextWorkingCopy;
    private const float WorkingCopyInterval = 30f;

    private void Start()
    {
        var current = CampaignSession.Current;
        if (!current.HasValue)
        {
            foreach (var button in menuButtons) button.interactable = false;
            saveCampaign.interactable = false;
            menuStatus.text = "Load or create a campaign first.";
            return;
        }

        (slot, save) = current.Value;
        data = new CampaignHubData(save);
        title.text = $"{CampaignSetupRules.FormatName(save.Setup.Format)} Menu";
        campaignName.text = save.Setup.TeamName;
        statsTable.Initialize(data);
        nextWorkingCopy = Time.unscaledTime + WorkingCopyInterval;
        ShowMenu();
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
        pageTitle.text = PageName(page);
        message.text = string.Empty;
        selectedSlot = -1;
        if (page == Page.Lineup)
        {
            playerRoster = data.RosterCards(CampaignDraft.HumanTeamIndex);
            lineup = data.EditDefaultLineup();
        }
        Render();
        scroll.verticalNormalizedPosition = 1f;

    }

    public void ChangeTeam(int direction)
    {
        if (data == null || data.Teams.Count == 0) return;
        team = (team + direction + data.Teams.Count) % data.Teams.Count;
        Render();
        scroll.verticalNormalizedPosition = 1f;
    }

    private void CancelFormationDrag()
    {
        foreach (var formation in lineupSlots)
            formation.GetComponent<PlayerSlotDragHandler>().OnEndDrag(null);
    }

    public void Back()
    {
        if (save != null) WriteWorkingCopy();
        MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
        UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
    }

    public void SelectLineupSlot(int index)
    {
        if (page != Page.Lineup || lineup == null || index < 0 || index >= lineup.Length) return;
        message.text = string.Empty;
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

    internal bool CanSwapFormation(int source, int target) =>
        page == Page.Lineup && lineupPanel.activeInHierarchy && lineup != null
        && source != target && source >= 0 && source < lineup.Length && target >= 0 && target < lineup.Length
        && CampaignDraft.IsGoalkeeperJersey(source + 1) == CampaignDraft.IsGoalkeeperJersey(target + 1);

    internal void SwapFormation(int source, int target)
    {
        if (!CanSwapFormation(source, target)) return;
        (lineup[source], lineup[target]) = (lineup[target], lineup[source]);
        selectedSlot = -1;
        message.text = string.Empty;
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
        lineupPanel.SetActive(lineupMode);
        bool showStats = page == Page.PlayerStats;
        bool showTable = page is Page.Schedule or Page.Standings or Page.TeamStats;
        scroll.gameObject.SetActive(!lineupMode && !showStats && !showTable);
        if (!showTable) tableView.Hide();
        if (showStats) statsTable.Show();
        else statsTable.Hide();
        bool filter = page == Page.Rosters && data.Teams.Count > 0;
        teamFilter.SetActive(filter);
        if (filter) teamLabel.text = data.Teams[team];
        if (lineupMode) RenderLineup();
        else if (showTable) RenderTable();
        else if (!showStats) body.text = page is Page.Play or Page.Simulate ? NextMatch() : Players();
    }

    private void RenderLineup()
    {
        for (int index = 0; index < lineupSlots.Length; index++)
        {
            int jersey = lineup[index];
            if (playerRoster.TryGetValue(jersey, out var card))
                lineupSlots[index].Render(jersey, card, selectedSlot == index);
        }
        saveLineup.interactable = playerRoster.Count == CampaignDraft.SquadSize && !lineup.SequenceEqual(data.EditDefaultLineup());
        if (playerRoster.Count == 0) message.text = "The squad is unavailable for this campaign.";
    }

    private string NextMatch()
    {
        var next = data.NextPlayerFixture();
        var action = page == Page.Play ? "Playing matches" : "Match simulation";
        string fixture = next.HasValue
            ? $"{CampaignHubData.DayName(next.Value.Day)}\n{data.FixtureName(next.Value.Fixture)}"
            : "No scheduled opponent is available.";
        return $"{fixture}\n\n{action} will be available when campaign match progression is connected.";
    }

    private void RenderTable()
    {
        switch (page)
        {
            case Page.Schedule:
                tableView.Show(null, new[] { .38f, .12f, .12f, .38f }, ScheduleRows());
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

    private IEnumerable<(string, string[])> ScheduleRows()
    {
        if (data.MatchDays.Length == 0) yield return ("There is no calendar for this campaign.", null);
        foreach (var day in data.MatchDays)
        {
            string label = day.Stage == CampaignStage.League ? $"Match Day {day.Number}"
                : CampaignHubData.DayName(day);
            yield return (label, null);
            foreach (var fixture in day.Fixtures)
                yield return (null, new[] { data.EntrantName(fixture.Home),
                    fixture.HomeGoals?.ToString() ?? "—", fixture.AwayGoals?.ToString() ?? "—", data.EntrantName(fixture.Away) });
            foreach (int bye in day.ByeTeams)
                yield return (null, new[] { data.Teams[bye], "", "", "BYE" });
        }
    }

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

    private string Players()
    {
        var roster = data.Roster(team);
        if (roster.Count == 0) return "No players available.";
        return string.Join("\n", roster.OrderBy(entry => entry.Key)
            .Select(entry => $"{entry.Key:00}  {entry.Value}"));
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
