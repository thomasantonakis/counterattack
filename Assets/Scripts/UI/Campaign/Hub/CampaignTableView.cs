using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public sealed class CampaignTableView : MonoBehaviour
{
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private TMP_Text bandTemplate;
    [SerializeField] private RectTransform rowTemplate;
    [SerializeField] private RectTransform matchReport;
    [SerializeField] private TMP_Text reportScore, reportHome, reportAway, reportEvents, reportHomeTitle, reportAwayTitle;
    [SerializeField] private ScrollRect reportScroll;

    private IReadOnlyDictionary<string[], System.Func<CampaignFixtureReport>> reports;

    private const float RowPitch = 42f;
    private static readonly Color32 EvenRow = new(11, 24, 33, 255);
    private static readonly Color32 OddRow = new(26, 48, 60, 255);
    private static readonly Color32 Header = new(38, 77, 91, 255);

    private readonly List<(RectTransform Row, RectTransform Band)> visible = new();
    private readonly List<(string Band, string[] Cells, Color32 Color)> entries = new();
    private float[] widths;
    private int firstVisible = -1;

    private void OnEnable() => scroll.onValueChanged.AddListener(OnScroll);
    private void OnDisable() => scroll.onValueChanged.RemoveListener(OnScroll);

    public void Show(string[] headings, float[] columnWidths, IEnumerable<(string Band, string[] Cells)> rows, int firstRow = 0,
        IReadOnlyDictionary<string[], System.Func<CampaignFixtureReport>> fixtureReports = null)
    {
        CloseReport();
        reports = fixtureReports;
        widths = columnWidths;
        entries.Clear();
        if (headings != null) entries.Add((null, headings, Header));
        int stripe = 0;
        foreach (var row in rows)
        {
            if (row.Band != null) stripe = 0;
            entries.Add((row.Band, row.Cells, row.Band != null || stripe++ % 2 == 0 ? EvenRow : OddRow));
        }

        gameObject.SetActive(true);
        scroll.StopMovement();
        Canvas.ForceUpdateCanvases();
        float offset = firstRow * RowPitch;
        float height = Mathf.Max(entries.Count * RowPitch, offset + scroll.viewport.rect.height);
        scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        scroll.content.anchoredPosition = new Vector2(0, offset);
        firstVisible = -1;
        RenderVisible();
    }

    public void Hide()
    {
        CloseReport();
        gameObject.SetActive(false);
    }

    private void OnScroll(Vector2 _) => RenderVisible();

    private void Update()
    {
        if (matchReport != null && matchReport.gameObject.activeSelf
            && Keyboard.current?.escapeKey.wasPressedThisFrame == true) CloseReport();
    }

    internal void OpenReport(CampaignFixtureReport report)
    {
        if (matchReport == null) return;
        scroll.StopMovement();
        scroll.enabled = false;
        matchReport.gameObject.SetActive(true);
        reportScore.text = report.Score;
        reportHomeTitle.text = report.HomeTitle;
        reportAwayTitle.text = report.AwayTitle;
        reportHome.text = report.HomeSquad;
        reportEvents.text = report.Events;
        reportAway.text = report.AwaySquad;
        Canvas.ForceUpdateCanvases();
        float contentHeight = Mathf.Max(reportHome.preferredHeight, reportEvents.preferredHeight, reportAway.preferredHeight);
        reportScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            Mathf.Max(reportScroll.viewport.rect.height, contentHeight + 24f));
        reportScroll.verticalNormalizedPosition = 1f;
    }

    public void CloseReport()
    {
        if (matchReport != null) matchReport.gameObject.SetActive(false);
        scroll.enabled = true;
    }

    private void RenderVisible()
    {
        int start = Mathf.Max(0, Mathf.FloorToInt(scroll.content.anchoredPosition.y / RowPitch));
        if (start == firstVisible) return;
        firstVisible = start;
        int needed = Mathf.CeilToInt(scroll.viewport.rect.height / RowPitch) + 1;
        while (visible.Count < needed)
            visible.Add((Instantiate(rowTemplate, scroll.content, false),
                Instantiate((RectTransform)bandTemplate.transform.parent, scroll.content, false)));

        for (int i = 0; i < visible.Count; i++)
        {
            int index = start + i;
            var (row, band) = visible[i];
            bool inRange = i < needed && index < entries.Count;
            bool showBand = inRange && entries[index].Band != null;
            if (row.TryGetComponent(out CampaignFixtureReportRow trigger))
            {
                trigger.Table = this;
                System.Func<CampaignFixtureReport> report = null;
                if (inRange && !showBand) reports?.TryGetValue(entries[index].Cells, out report);
                trigger.Report = report;
            }
            row.gameObject.SetActive(inRange && !showBand);
            band.gameObject.SetActive(showBand);
            if (!inRange) continue;

            var entry = entries[index];
            if (showBand)
            {
                Position(band, index, RowPitch - 2f);
                band.GetComponentInChildren<TMP_Text>().text = entry.Band;
            }
            else
            {
                Position(row, index, RowPitch - 2f);
                row.GetComponent<Image>().color = entry.Color;
                RenderCells(row, entry.Cells);
            }
        }
    }

    private static void Position(RectTransform rect, int index, float height)
    {
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(1, 1);
        rect.pivot = new Vector2(0, 1);
        rect.sizeDelta = new Vector2(0, height);
        rect.anchoredPosition = new Vector2(0, -index * RowPitch);
    }

    private void RenderCells(RectTransform row, string[] values)
    {
        float start = 0;
        for (int i = 0; i < row.childCount; i++)
        {
            var cell = (RectTransform)row.GetChild(i);
            cell.gameObject.SetActive(i < values.Length);
            if (i >= values.Length) continue;
            cell.anchorMin = new Vector2(start, 0);
            start += widths[i];
            cell.anchorMax = new Vector2(start, 1);
            cell.offsetMin = new Vector2(8, 0);
            cell.offsetMax = new Vector2(-8, 0);
            cell.GetComponent<TMP_Text>().text = values[i];
        }
    }
}
