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
    [SerializeField] private TMP_Text reportScore, reportHomeTitle, reportAwayTitle;
    [SerializeField] private TMP_Text reportHome, reportAway, reportHomeBench, reportAwayBench;
    [SerializeField] private TMP_Text reportHomeGoals, reportAwayGoals, reportHomeIncidents, reportAwayIncidents;
    [SerializeField] private TMP_Text shootoutTitle, reportHomeKicks, reportAwayKicks;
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
    private float reportWidth;
    private CampaignFixtureReport activeReport;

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
        if (matchReport == null || !matchReport.gameObject.activeSelf) return;
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) CloseReport();
        else if (!Mathf.Approximately(reportWidth, reportScroll.viewport.rect.width)) LayoutReport();
    }

    internal void OpenReport(CampaignFixtureReport report)
    {
        if (matchReport == null) return;
        activeReport = report;
        scroll.StopMovement();
        scroll.enabled = false;
        matchReport.gameObject.SetActive(true);
        reportScore.text = report.Score;
        reportHomeTitle.text = report.Home.Title;
        reportAwayTitle.text = report.Away.Title;
        reportHome.text = report.Home.Starters;
        reportAway.text = report.Away.Starters;
        reportHomeBench.text = report.Home.Bench;
        reportAwayBench.text = report.Away.Bench;
        reportHomeGoals.text = report.Home.Goals;
        reportAwayGoals.text = report.Away.Goals;
        reportHomeIncidents.text = report.Home.Incidents;
        reportAwayIncidents.text = report.Away.Incidents;
        Canvas.ForceUpdateCanvases();
        LayoutReport();
        reportScroll.verticalNormalizedPosition = 1f;
    }

    private void LayoutReport()
    {
        const float gap = 28f;
        const float inset = 10f;
        reportWidth = reportScroll.viewport.rect.width;
        float benchTop = inset + Mathf.Max(Fit(reportHome), Fit(reportAway)) + gap;
        float incidentTop = inset + Mathf.Max(Fit(reportHomeGoals), Fit(reportAwayGoals)) + gap;
        if (activeReport.HasShootout)
        {
            string[] home = activeReport.Home.Kicks, away = activeReport.Away.Kicks;
            shootoutTitle.text = home.Length + away.Length > 0 ? "Penalty shootout" : "Penalty shootout · kick history unavailable";
            Move(shootoutTitle, incidentTop);
            float kickTop = incidentTop + Fit(shootoutTitle) + 6f;
            FormatShootoutRows(home, away);
            Move(reportHomeKicks, kickTop);
            Move(reportAwayKicks, kickTop);
            incidentTop = kickTop + Mathf.Max(Fit(reportHomeKicks), Fit(reportAwayKicks)) + gap;
        }
        else
        {
            shootoutTitle.text = "";
            reportHomeKicks.text = "";
            reportAwayKicks.text = "";
            Fit(shootoutTitle);
            Fit(reportHomeKicks);
            Fit(reportAwayKicks);
        }
        Move(reportHomeBench, benchTop);
        Move(reportAwayBench, benchTop);
        Move(reportHomeIncidents, incidentTop);
        Move(reportAwayIncidents, incidentTop);
        float bottom = Mathf.Max(benchTop + Mathf.Max(Fit(reportHomeBench), Fit(reportAwayBench)),
            incidentTop + Mathf.Max(Fit(reportHomeIncidents), Fit(reportAwayIncidents)));
        reportScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            Mathf.Max(reportScroll.viewport.rect.height, bottom + inset));

        static float Fit(TMP_Text label)
        {
            float height = string.IsNullOrEmpty(label.text) ? 0f : label.preferredHeight;
            label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            return height;
        }

        static void Move(TMP_Text label, float top)
        {
            var rect = label.rectTransform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -top);
        }
    }

    private void FormatShootoutRows(string[] home, string[] away)
    {
        int count = Mathf.Max(home.Length, away.Length);
        var homeRows = new string[count];
        var awayRows = new string[count];
        for (int index = 0; index < count; index++)
        {
            string homeKick = index < home.Length ? home[index] : "";
            string awayKick = index < away.Length ? away[index] : "";
            int homeLines = Lines(reportHomeKicks, homeKick);
            int awayLines = Lines(reportAwayKicks, awayKick);
            homeRows[index] = homeKick + new string('\n', Mathf.Max(0, awayLines - homeLines));
            awayRows[index] = awayKick + new string('\n', Mathf.Max(0, homeLines - awayLines));
        }
        reportHomeKicks.text = string.Join("\n", homeRows);
        reportAwayKicks.text = string.Join("\n", awayRows);

        static int Lines(TMP_Text label, string text)
        {
            if (string.IsNullOrEmpty(text)) return 1;
            float width = Mathf.Max(1f, label.rectTransform.rect.width - label.margin.x - label.margin.z);
            float baseline = label.GetPreferredValues("A", width, float.PositiveInfinity).y;
            float lineHeight = label.GetPreferredValues("A\nA", width, float.PositiveInfinity).y - baseline;
            float height = label.GetPreferredValues(text, width, float.PositiveInfinity).y;
            return Mathf.Max(1, Mathf.RoundToInt((height - baseline) / Mathf.Max(1f, lineHeight)) + 1);
        }
    }

    public void CloseReport()
    {
        activeReport = null;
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
