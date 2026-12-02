using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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
    [SerializeField] private TMP_Text[] lineupSlots;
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
    private Dictionary<int, string> playerRoster;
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
        details.SetActive(false);
        menuCard.SetActive(true);
        if (data != null) menuButtons[0].Select();
    }

    public void ShowPage(int index)
    {
        if (data == null || index < 0 || index >= menuButtons.Length) return;
        menuCard.SetActive(false);
        details.SetActive(true);
        page = (Page)index;
        pageTitle.text = PageName(page);
        message.text = string.Empty;
        selectedSlot = -1;
        if (page == Page.Lineup)
        {
            playerRoster = data.Roster(CampaignDraft.HumanTeamIndex);
            lineup = data.EditDefaultLineup();
        }
        Render();
        scroll.verticalNormalizedPosition = 1f;
        details.transform.Find("Back to Hub").GetComponent<Button>().Select();
    }

    public void ChangeTeam(int direction)
    {
        if (data == null || data.Teams.Count == 0) return;
        team = (team + direction + data.Teams.Count) % data.Teams.Count;
        Render();
        scroll.verticalNormalizedPosition = 1f;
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
            (lineup[index], lineup[selectedSlot]) = (lineup[selectedSlot], lineup[index]);
            selectedSlot = -1;
        }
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
        scroll.gameObject.SetActive(!lineupMode && !showStats);
        if (showStats) statsTable.Show();
        else statsTable.Hide();
        bool filter = page == Page.Rosters && data.Teams.Count > 0;
        teamFilter.SetActive(filter);
        if (filter) teamLabel.text = data.Teams[team];
        if (lineupMode) RenderLineup();
        else if (!showStats) body.text = Content();
    }

    private void RenderLineup()
    {
        for (int index = 0; index < lineupSlots.Length; index++)
        {
            int jersey = lineup[index];
            string player = playerRoster.TryGetValue(jersey, out string name) ? name : "—";
            lineupSlots[index].text = $"{(selectedSlot == index ? "▶ " : "")}{jersey:00}  {player}";
        }
        saveLineup.interactable = playerRoster.Count == CampaignDraft.SquadSize && !lineup.SequenceEqual(data.EditDefaultLineup());
        if (playerRoster.Count == 0) message.text = "The squad is unavailable for this campaign.";
    }

    private string Content() => page switch
    {
        Page.Schedule => Schedule(),
        Page.Standings => Standings(),
        Page.TeamStats => TeamStats(),
        Page.Play or Page.Simulate => NextMatch(),
        _ => Players()
    };

    private string NextMatch()
    {
        var next = data.NextPlayerFixture();
        var action = page == Page.Play ? "Playing matches" : "Match simulation";
        string fixture = next.HasValue
            ? $"{CampaignHubData.DayName(next.Value.Day)}\n{data.FixtureName(next.Value.Fixture)}"
            : "No scheduled opponent is available.";
        return $"{fixture}\n\n{action} will be available when campaign match progression is connected.";
    }

    private string Schedule()
    {
        if (data.MatchDays.Length == 0) return "There is no calendar for this campaign.";
        var output = new StringBuilder();
        foreach (var day in data.MatchDays)
        {
            output.AppendLine(CampaignHubData.DayName(day));
            foreach (var fixture in day.Fixtures) output.AppendLine(data.FixtureName(fixture));
            if (day.ByeTeams.Length > 0)
                output.AppendLine($"Bye · {string.Join(", ", day.ByeTeams.Select(index => data.Teams[index]))}");
            output.AppendLine();
        }
        return output.ToString();
    }

    private string Standings()
    {
        if (!CampaignSetupRules.HasLeagueStage(save.Setup.Format)) return "Standings are available for leagues and group stages.";
        if (data.Teams.Count == 0) return "No teams available.";
        var output = new StringBuilder();
        output.AppendLine("Played / Won / Drawn / Lost / Goal difference / Points");
        if (data.Groups.Length == 0) AppendStandings(output, Enumerable.Range(0, data.Teams.Count));
        else
        {
            for (int group = 0; group < data.Groups.Length; group++)
            {
                output.AppendLine().AppendLine($"Group {(char)('A' + group)}");
                AppendStandings(output, data.Groups[group]);
            }
        }
        return output.ToString();
    }

    private void AppendStandings(StringBuilder output, IEnumerable<int> teams)
    {
        foreach (int index in teams.OrderBy(index => data.Teams[index], StringComparer.OrdinalIgnoreCase))
            output.AppendLine($"{data.Teams[index]}   ·   0 / 0 / 0 / 0 / 0 / 0");
    }

    private string TeamStats() => data.Teams.Count == 0 ? "No teams available."
        : "Played / Goals for / Goals against / Yellow cards / Red cards\n\n" +
            string.Join("\n", data.Teams.Select(name => $"{name}   ·   0 / 0 / 0 / 0 / 0"));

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
