using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CampaignStatsTable : MonoBehaviour
{
    [SerializeField] private TMP_Dropdown teamDropdown;
    [SerializeField] private TMP_Text[] headings;
    [SerializeField] private TMP_Text[] cells;
    [SerializeField] private TMP_Text pageNumber;
    [SerializeField] private Button previous;
    [SerializeField] private Button next;

    private CampaignHubData data;
    private readonly CampaignStatsSort sort = new();
    private int page;
    private const int Columns = 7;

    public static readonly string[] Labels = { "Jersey #", "Player (Team)", "Apps", "Goals", "Assists", "Yellow", "Red" };

    public void Initialize(CampaignHubData campaign)
    {
        data = campaign;
        teamDropdown.ClearOptions();
        teamDropdown.AddOptions(new[] { "All Teams" }.Concat(data.Teams).ToList());
        teamDropdown.SetValueWithoutNotify(0);
        teamDropdown.RefreshShownValue();
        CreateNewGameManager.FitDropdownTemplateToOptions(teamDropdown);
    }

    public void Show()
    {
        gameObject.SetActive(true);
        Render();
    }

    public void Hide() => gameObject.SetActive(false);

    public void ChangeTeam(int _)
    {
        page = 0;
        Render();
    }

    public void SortColumn(int column)
    {
        sort.Click((CampaignStatsColumn)column);
        page = 0;
        Render();
    }

    public void ChangePage(int step)
    {
        page += step;
        Render();
    }

    private void Render()
    {
        if (data == null) return;
        int? team = teamDropdown.value == 0 ? null : teamDropdown.value - 1;
        var rows = sort.Order(data.PlayerStats(team)).ToArray();
        int pageSize = cells.Length / Columns;
        int pageCount = Mathf.Max(1, (rows.Length + pageSize - 1) / pageSize);
        page = Mathf.Clamp(page, 0, pageCount - 1);
        previous.interactable = page > 0;
        next.interactable = page + 1 < pageCount;
        pageNumber.text = rows.Length == 0 ? "No players" : $"Page {page + 1} of {pageCount}";

        for (int column = 0; column < Columns; column++)
        {
            string arrow = sort.Column == (CampaignStatsColumn)column ? sort.Descending ? " ▼" : " ▲" : "";
            headings[column].text = Labels[column] + arrow;
        }

        for (int i = 0; i < pageSize; i++)
        {
            int index = page * pageSize + i;
            var first = cells[i * Columns];
            first.transform.parent.gameObject.SetActive(index < rows.Length);
            if (index >= rows.Length) continue;
            var row = rows[index];
            first.text = row.Jersey.ToString();
            cells[i * Columns + 1].text = $"{row.Player} ({row.Team})";
            cells[i * Columns + 2].text = row.Stats.Appearances.ToString();
            cells[i * Columns + 3].text = row.Stats.Goals.ToString();
            cells[i * Columns + 4].text = row.Stats.Assists.ToString();
            cells[i * Columns + 5].text = row.Stats.YellowCards.ToString();
            cells[i * Columns + 6].text = row.Stats.RedCards.ToString();
        }
    }
}
