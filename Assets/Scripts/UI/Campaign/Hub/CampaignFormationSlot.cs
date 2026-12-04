using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class CampaignFormationSlot : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private CampaignHubMenu menu;
    [SerializeField] private int index;

    [SerializeField] private CampaignPrematchPanel prematch;
    [SerializeField] private bool home;

    internal bool CanDrag => prematch != null ? prematch.CanDrag(home, index) : menu.CanDragFormation;

    internal bool CanReceive(CampaignFormationSlot source)
    {
        if (source == null || source.prematch != prematch) return false;
        return prematch != null ? source.home == home && prematch.CanSwap(home, source.index, index)
            : source.menu == menu && menu.CanSwapFormation(source.index, index);
    }

    internal void Receive(CampaignFormationSlot source)
    {
        if (!CanReceive(source)) return;
        if (prematch != null) prematch.Swap(home, source.index, index);
        else menu.SwapFormation(source.index, index);
    }

    internal void SetDragging(bool dragging) => transform.Find("Online Drop Border").gameObject.SetActive(dragging);

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (prematch != null) prematch.Select(home, index);
        else menu.SelectLineupSlot(index);
    }

    internal void Render(int jersey, CampaignRosterPlayer card, bool selected, bool unavailable = false, bool tired = false)
    {
        var wrapper = transform.Find("ContentWrapper");
        wrapper.Find("Jersey#").GetComponent<TMP_Text>().text = card == null ? "–" : jersey.ToString();
        wrapper.Find("PlayerNameInSlot").GetComponent<TMP_Text>().text = card == null ? "Unavailable"
            : (selected ? "▶ " : "") + card.name + (tired ? " · Tired" : "");
        bool keeper = CampaignDraft.IsGoalkeeperJersey(jersey);
        Set("Pace", card?.pace);
        Set("Dribbling", card?.dribbling);
        Set("Heading", keeper ? card?.aerial : card?.heading);
        Set("HighPass", card?.highPass);
        Set("Resilience", card?.resilience);
        Set("Shooting", keeper ? card?.saving : card?.shooting);
        Set("Tackling", keeper ? card?.handling : card?.tackling);
        GetComponent<PlayerSlotDropHandler>().RefreshSlotBadges(wrapper);
        foreach (var graphic in wrapper.GetComponentsInChildren<Graphic>(true))
            graphic.CrossFadeAlpha(unavailable ? 0.45f : 1f, 0f, true);

        void Set(string attribute, int? rating) =>
            wrapper.Find(attribute + "InSlot").GetComponent<TMP_Text>().text = rating?.ToString() ?? "–";
    }
}
