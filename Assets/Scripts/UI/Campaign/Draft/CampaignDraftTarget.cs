using UnityEngine;
using UnityEngine.EventSystems;

public sealed class CampaignDraftTarget : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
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
        draggedPlayer = Player;
        Menu?.BeginDrag(draggedPlayer, Jersey, eventData);
    }
    public void OnDrag(PointerEventData eventData) => Menu?.MoveDrag(eventData);
    public void OnEndDrag(PointerEventData eventData)
    {
        draggedPlayer = null;
        Menu?.EndDrag();
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (Menu == null || Jersey == 0) return;
        var source = eventData.pointerDrag?.GetComponent<CampaignDraftTarget>();
        if (source == null || source.Menu != Menu) return;
        if (source.Jersey == 0) Menu.Pick(source.draggedPlayer, Jersey);
        else Menu.Swap(source.Jersey, Jersey);
    }
}
