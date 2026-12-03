using UnityEngine;
using UnityEngine.EventSystems;

public sealed class CampaignFixtureReportRow : MonoBehaviour, IPointerEnterHandler,
    IPointerExitHandler, IPointerClickHandler
{
    internal CampaignTableView Table { private get; set; }
    internal CampaignFixtureReport Report { get; set; }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (Report != null) Table.Preview(this);
    }

    public void OnPointerExit(PointerEventData eventData) => Table?.EndPreview(this);

    public void OnPointerClick(PointerEventData eventData)
    {
        if (Report != null && eventData.button == PointerEventData.InputButton.Left)
            Table.Pin(this);
    }
}

public sealed class CampaignFixtureReport
{
    public readonly string Score, Home, Away;

    public CampaignFixtureReport(string score, string home, string away) =>
        (Score, Home, Away) = (score, home, away);
}
