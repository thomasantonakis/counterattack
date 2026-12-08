using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Image), typeof(Toggle))]
public sealed class KitDropdownRowHighlight : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    private Image background;
    private Color normalColor;
    private Color highlightColor;

    private void OnEnable()
    {
        background = GetComponent<Image>();
        normalColor = background.color;
        highlightColor = GetComponent<Toggle>().colors.highlightedColor;
        highlightColor.a = 0.32f;
    }

    private void OnDisable() => RestoreColor();
    public void OnPointerEnter(PointerEventData eventData) => Highlight();
    public void OnPointerExit(PointerEventData eventData) => RestoreColor();
    public void OnSelect(BaseEventData eventData) => Highlight();
    public void OnDeselect(BaseEventData eventData) => RestoreColor();

    private void Highlight()
    {
        // The template row can receive selection before its first OnEnable in Edit Mode.
        if (background == null) OnEnable();
        background.color = highlightColor;
    }

    private void RestoreColor()
    {
        if (background != null) background.color = normalColor;
    }
}
