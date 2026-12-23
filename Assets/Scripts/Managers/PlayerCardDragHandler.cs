using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class PlayerCardDragHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    private PlayerSlotDropHandler highlightedSlot;
    private CanvasGroup canvasGroup;
    private LayoutElement layoutElement;
    private Transform originalParent;
    private Vector3 originalPosition;
    private Vector3 mouseOffset;  // To store the offset between the mouse and the slot's position
    // Placeholder to keep the grid structure while dragging
    private GameObject placeholder;
    private DraftManager draftManager;
    private float lastClickTime = float.NegativeInfinity;
    private bool isDragging;
    private bool originalIgnoreLayout;
    private const float doubleClickThreshold = 0.25f;  // Max time between clicks for a double click

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        layoutElement = GetComponent<LayoutElement>();
        // Find DraftManager in the scene when the slot is created
        draftManager = FindAnyObjectByType<DraftManager>();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        // Room previews share the draft card prefab, but have no draft interactions.
        if (draftManager == null || !draftManager.isActiveAndEnabled || canvasGroup == null || layoutElement == null) return;
        if (draftManager.currentSettings is TutorialDraftSettings lesson && !lesson.Accepts(GetComponent<PlayerCard>())) return;
        isDragging = true;
        // Save original parent and position
        originalParent = transform.parent;
        originalPosition = transform.position;
        originalIgnoreLayout = layoutElement != null && layoutElement.ignoreLayout;
        // Calculate the offset between the mouse position and the slot's position
        RectTransformUtility.ScreenPointToWorldPointInRectangle(
            GetComponent<RectTransform>(),
            eventData.position,
            eventData.pressEventCamera,
            out Vector3 globalMousePos
        );
        mouseOffset = transform.position - globalMousePos;

        // Create a placeholder in the grid to maintain the structure
        placeholder = new GameObject("Placeholder");
        var layoutElementPlaceholder = placeholder.AddComponent<LayoutElement>();
        layoutElementPlaceholder.preferredWidth = layoutElement.preferredWidth;
        layoutElementPlaceholder.preferredHeight = layoutElement.preferredHeight;

        // Insert the placeholder at the same position as the original card
        placeholder.transform.SetParent(originalParent, false);
        placeholder.transform.SetSiblingIndex(transform.GetSiblingIndex());

        // Make the card semi-transparent while dragging
        canvasGroup.alpha = 0.6f;
        canvasGroup.blocksRaycasts = false;  // Disable raycasts so other objects can receive events

        // Ignore layout to prevent the remaining cards from being rearranged
        layoutElement.ignoreLayout = true;

        // Move card to the root canvas level for easier dragging
        transform.SetParent(transform.root, true);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (draftManager == null || !draftManager.isActiveAndEnabled) return;
        // Detect double-click
        if (Time.time - lastClickTime < doubleClickThreshold)
        {
            PlayerCard playerCard = GetComponent<PlayerCard>();
            HandleDoubleClick(playerCard);
        }

        lastClickTime = Time.time;
    }

    private void HandleDoubleClick(PlayerCard card)
    {
        if (card == null || draftManager == null || !draftManager.isActiveAndEnabled) return;
        if (draftManager.currentSettings is TutorialDraftSettings)
        {
            draftManager.TryTutorialPick(card);
            return;
        }
        Debug.Log($"Double-click detected on {gameObject.name}");

        // Double-click is the "quick pick" interaction:
        // place this card into the next available slot for whichever team is currently drafting.
        string validRosterPanel = draftManager.GetCurrentTeamTurn() == "Home" ? "HomeRoster" : "AwayRoster";
        // Get the valid panel transform
        GameObject panelObject = GameObject.Find(validRosterPanel);
        if (panelObject == null) return;
        Transform validPanel = panelObject.transform;
        // Find the next available slot in the valid roster
        PlayerSlotDropHandler nextAvailableSlot = draftManager.FindNextAvailableSlot(validPanel.name);

        if (nextAvailableSlot != null)
        {
            // Assign the card to the found slot in the valid roster
            nextAvailableSlot.UpdateSlot(card);
            draftManager.CardAssignedToSlot(card);

            // Destroy the card from the draft panel after assigning to the slot
            Destroy(card.gameObject);
        }
        else
        {
            Debug.LogWarning("No available slots found for double-clicked card.");
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isDragging) return;
        PlayerSlotDropHandler.TrackDropTarget(ref highlightedSlot, eventData);
        // Update the slot's position to follow the pointer, maintaining the offset
        RectTransformUtility.ScreenPointToWorldPointInRectangle(
            GetComponent<RectTransform>(),
            eventData.position,
            eventData.pressEventCamera,
            out Vector3 globalMousePos
        );
        transform.position = globalMousePos + mouseOffset;
    }

    private void OnDisable() => PlayerSlotDropHandler.ClearDropTarget(ref highlightedSlot);

    public void OnEndDrag(PointerEventData eventData)
    {
        PlayerSlotDropHandler.ClearDropTarget(ref highlightedSlot);
        if (!isDragging) return;
        isDragging = false;
        // Reset transparency and raycast settings
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;
        }

        // Check if dropped on a valid slot
        if (transform.parent == transform.root)
        {
            // If not dropped on a valid slot, return to the original position and parent
            transform.SetParent(originalParent, false);
            transform.SetSiblingIndex(placeholder.transform.GetSiblingIndex());
            transform.position = originalPosition;
        }

        // Destroy the placeholder
        Destroy(placeholder);

        // Restore layout handling after drag ends
        if (layoutElement != null)
        {
            layoutElement.ignoreLayout = originalIgnoreLayout;
        }
    }
}
