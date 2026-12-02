using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class CampaignFormationSlot : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private CampaignHubMenu menu;
    [SerializeField] private int index;

    internal bool CanDrag => menu.CanDragFormation;

    internal bool CanReceive(CampaignFormationSlot source) =>
        source != null && source.menu == menu && menu.CanSwapFormation(source.index, index);

    internal void Receive(CampaignFormationSlot source)
    {
        if (CanReceive(source)) menu.SwapFormation(source.index, index);
    }

    internal void SetDragging(bool dragging) => transform.Find("Online Drop Border").gameObject.SetActive(dragging);

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) menu.SelectLineupSlot(index);
    }

    internal void Render(int jersey, CampaignRosterPlayer card, bool selected, int matchesOut)
    {
        var wrapper = transform.Find("ContentWrapper");
        wrapper.Find("Jersey#").GetComponent<TMP_Text>().text = jersey.ToString();
        wrapper.Find("PlayerNameInSlot").GetComponent<TMP_Text>().text = (selected ? "▶ " : "") + card.name
            + (matchesOut > 0 ? $" (Out {matchesOut})" : "");
        bool keeper = CampaignDraft.IsGoalkeeperJersey(jersey);
        Set("Pace", card.pace);
        Set("Dribbling", card.dribbling);
        Set("Heading", keeper ? card.aerial : card.heading);
        Set("HighPass", card.highPass);
        Set("Resilience", card.resilience);
        Set("Shooting", keeper ? card.saving : card.shooting);
        Set("Tackling", keeper ? card.handling : card.tackling);
        GetComponent<PlayerSlotDropHandler>().RefreshSlotBadges(wrapper);

        void Set(string attribute, int rating) =>
            wrapper.Find(attribute + "InSlot").GetComponent<TMP_Text>().text = rating.ToString();
    }
}
