using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class PlayerSlotDragHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private PlayerSlotDropHandler highlightedSlot;
    private CanvasGroup canvasGroup;
    private Transform originalParent;
    private int originalSiblingIndex;
    private Vector3 originalPosition;
    private Vector3 originalScale;
    private GameObject placeholder;
    private Vector3 mouseOffset;  // To store the offset between the mouse and the slot's position
    private DraftManager draftManager;
    private bool returnedToPool;

    // Add this for valid roster panel name
    public string validRosterName;  // To check against HomeRoster or AwayRoster

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        // Find DraftManager in the scene when the slot is created
        draftManager = FindAnyObjectByType<DraftManager>();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (draftManager?.currentSettings is TutorialDraftSettings lesson && !lesson.CanDragSlot(name)) return;
        if (TryGetComponent<CampaignDraftTarget>(out var campaign) && !campaign.CanDragRosterSlot())
            return;

        if (TryGetComponent<CampaignFormationSlot>(out var formationSlot) && !formationSlot.CanDrag)
            return;

        // Save original parent, position, and sibling index
        originalParent = transform.parent;
        originalPosition = transform.position;
        originalScale = transform.localScale;
        originalSiblingIndex = transform.GetSiblingIndex();
        // Calculate the offset between the mouse position and the slot's position
        RectTransformUtility.ScreenPointToWorldPointInRectangle(
            GetComponent<RectTransform>(),
            eventData.position,
            eventData.pressEventCamera,
            out Vector3 globalMousePos
        );
        mouseOffset = transform.position - globalMousePos;

        // Assigned players may be rearranged only inside their own roster panel.
        validRosterName = originalParent.name;
        returnedToPool = false;
        Debug.Log($"OnBeginDrag: Slot '{gameObject.name}' starting drag from '{validRosterName}'");

        // Create a placeholder in the original parent (either HomeRoster or AwayRoster)
        placeholder = new GameObject("Placeholder");
        placeholder.transform.SetParent(originalParent, false);  // Explicitly set the correct parent

        // Copy the RectTransform settings from the original slot to the placeholder
        RectTransform placeholderRect = placeholder.AddComponent<RectTransform>();
        RectTransform slotRect = GetComponent<RectTransform>();
        placeholderRect.sizeDelta = slotRect.sizeDelta;
        placeholderRect.pivot = slotRect.pivot;
        placeholderRect.anchorMin = slotRect.anchorMin;
        placeholderRect.anchorMax = slotRect.anchorMax;

        // Add a LayoutElement to the placeholder to match layout behavior
        LayoutElement layoutElement = placeholder.AddComponent<LayoutElement>();
        layoutElement.preferredWidth = slotRect.sizeDelta.x;
        layoutElement.preferredHeight = slotRect.sizeDelta.y;
        placeholder.transform.SetSiblingIndex(originalSiblingIndex);

        // Make the slot semi-transparent while dragging
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0.6f;
            canvasGroup.blocksRaycasts = false;
        }

        if (TryGetComponent<CampaignFormationSlot>(out var formation)) formation.SetDragging(true);

        // Move the slot to the root canvas level for easier dragging
        transform.SetParent(transform.root, true);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (placeholder == null) return;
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
        if (placeholder == null) return;
        PlayerSlotDropHandler.ClearDropTarget(ref highlightedSlot);
        // Reset transparency and raycast settings
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;
        }

        if (TryGetComponent<CampaignFormationSlot>(out var formation))
        {
            formation.SetDragging(false);
            transform.SetParent(originalParent, false);
            transform.SetSiblingIndex(originalSiblingIndex);
            transform.position = originalPosition;
            transform.localScale = originalScale;
            Destroy(placeholder);
            placeholder = null;
            return;
        }

        if (returnedToPool)
        {
            Debug.Log($"OnEndDrag: Slot '{gameObject.name}' returned to pool and cleared.");
            transform.SetParent(originalParent, false);
            transform.SetSiblingIndex(originalSiblingIndex);
            transform.position = originalPosition;
            Destroy(placeholder);
            placeholder = null;
            returnedToPool = false;
            RefreshDraftAverages();
            return;
        }

        // Reparent the slot to the original parent before checking if it's in the valid roster
        transform.SetParent(placeholder.transform.parent, false);

        // Check if dropped in a valid roster panel
        if (!IsDroppedInValidRosterPanel(transform))
        {
            // If dropped outside the valid roster, return to the original position and parent
            Debug.Log($"OnEndDrag: Returning slot '{gameObject.name}' to original position in '{originalParent.name}'");
            transform.SetParent(originalParent, false);
            transform.SetSiblingIndex(originalSiblingIndex);
            transform.position = originalPosition;
        }
        else
        {
            // If valid drop, insert in the new place within the roster
            Debug.Log($"OnEndDrag: Slot '{gameObject.name}' dropped successfully in valid panel '{transform.parent.name}'");
            transform.SetSiblingIndex(placeholder.transform.GetSiblingIndex());
            transform.SetParent(placeholder.transform.parent, false);
        }

        // Destroy the placeholder
        Destroy(placeholder);
        placeholder = null;
        // Trigger slot data updates after dropping to reflect the latest state
        RefreshDraftAverages();
    }

    public void MarkReturnedToPool()
    {
        returnedToPool = true;
    }

    private void RefreshDraftAverages()
    {
        if (draftManager == null)
        {
            return;
        }

        draftManager.UpdateTeamAverages(draftManager.homeTeamPanel.transform, draftManager.homeAveragePanel.transform);
        draftManager.UpdateTeamAverages(draftManager.awayTeamPanel.transform, draftManager.awayAveragePanel.transform);
    }

    private bool IsDroppedInValidRosterPanel(Transform droppedTransform)
    {
        Transform parent = droppedTransform.parent;
        while (parent != null)
        {
            if (parent.name == "HomeRoster" || parent.name == "AwayRoster")
            {
            // Check if it's a valid roster and return true if it matches
                Debug.Log($"IsDroppedInValidRosterPanel: Slot '{droppedTransform.name}' is dropped in valid roster '{parent.name}'. Result: True");
                return parent.name == validRosterName;
            }
            parent = parent.parent;
        }
        Debug.LogWarning($"IsDroppedInValidRosterPanel: Could not detect valid panel for '{droppedTransform.name}', detected '{droppedTransform.parent?.name ?? "None"}' instead.");
        return false;
    }

}
