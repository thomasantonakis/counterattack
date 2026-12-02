using UnityEngine;
using UnityEngine.EventSystems;

public sealed class CampaignDraftTarget : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    internal CampaignDraftMenu Menu { get; set; }
    internal Player Player { get; set; }
    internal int Jersey { get; set; }
    private Player lastClickedPlayer;
    private Player draggedPlayer;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || Menu == null) return;
        if (Jersey != 0) Menu.ClickJersey(Jersey);
        else
        {
            var clicked = Player;
            bool doubleClick = eventData.clickCount >= 2 && lastClickedPlayer == clicked;
            lastClickedPlayer = doubleClick ? null : clicked;
            Menu.SelectPlayer(clicked, doubleClick);
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (Jersey != 0) return;
        draggedPlayer = Player;
        Menu?.BeginDrag(draggedPlayer, eventData);
    }
    public void OnDrag(PointerEventData eventData)
    {
        if (Jersey == 0) Menu?.MoveDrag(eventData);
    }
    public void OnEndDrag(PointerEventData eventData)
    {
        if (Jersey != 0) return;
        draggedPlayer = null;
        Menu?.EndDrag();
    }

    internal bool CanDragRosterSlot() => Menu != null && Menu.CanDragRosterSlot(Jersey);

    internal bool CanReceiveDrop(CampaignDraftTarget source)
    {
        if (Menu == null || Jersey == 0 || source == null || source.Menu != Menu) return false;
        return source.Jersey == 0 ? Menu.CanPick(source.draggedPlayer, Jersey)
            : Menu.CanSwap(source.Jersey, Jersey);
    }

    internal void ReceiveDrop(CampaignDraftTarget source)
    {
        if (!CanReceiveDrop(source)) return;
        if (source.Jersey == 0) Menu.Pick(source.draggedPlayer, Jersey);
        else Menu.Swap(source.Jersey, Jersey);
    }
}
