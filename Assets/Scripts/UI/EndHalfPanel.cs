using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class EndHalfPanel : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler
{
    [SerializeField] private RectTransform card;
    [SerializeField] private Button accept, refuse;
    [SerializeField] private TMP_Text question, details;
    private static EndHalfPanel current;
    private static int closedFrame = -1;
    public static bool BlocksInput => current != null || closedFrame == Time.frameCount;
    private Action<bool> answer;
    private RectTransform stats;
    private Vector2 offset;
    private RectTransform Root => (RectTransform)transform;

    public static void Show(string prompt, int home, int away, int remaining, bool responder,
        int seconds, Action<bool> submit)
    {
        if (current == null)
        {
            var sidebar = FindAnyObjectByType<MatchStatsUI>();
            if (sidebar == null) return;
            current = Instantiate(Resources.Load<EndHalfPanel>("UI/EndHalfPanel"), sidebar.transform.parent, false);
            current.stats = (RectTransform)sidebar.transform;
            current.accept.onClick.AddListener(() => current?.Submit(true));
            current.refuse.onClick.AddListener(() => current?.Submit(false));
            EventSystem.current?.SetSelectedGameObject(null);
        }
        current.answer = responder ? submit : null;
        current.accept.interactable = current.refuse.interactable = responder;
        current.question.text = prompt;
        string status = responder ? "" : "\nWaiting for the defending manager";
        string time = seconds > 0 ? $"     {seconds}s" : "";
        current.details.text = $"{home} - {away}     {remaining} added action{(remaining == 1 ? "" : "s")} left{time}{status}";
    }

    private void Submit(bool accepted) => answer?.Invoke(accepted);

    public static void Hide()
    {
        if (current == null) return;
        closedFrame = Time.frameCount;
        current.gameObject.SetActive(false);
        Destroy(current.gameObject);
        current = null;
    }

    private void Update()
    {
        if (Input.GetKeyUp(KeyCode.Escape)) Submit(false);
        else if (Input.GetKeyUp(KeyCode.Return) || Input.GetKeyUp(KeyCode.KeypadEnter)) Submit(true);
    }

    public void OnInitializePotentialDrag(PointerEventData e)
    {
        var hit = e.pointerPressRaycast.gameObject;
        if (e.button != PointerEventData.InputButton.Left || hit == null
            || !hit.transform.IsChildOf(card) || hit.GetComponentInParent<Button>() != null)
        {
            // Keep the original button press intact, even when the pointer moves.
            e.pointerDrag = null;
            return;
        }
        e.useDragThreshold = false;
    }

    public void OnBeginDrag(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, e.pressPosition, e.pressEventCamera, out var point);
        offset = card.anchoredPosition - point;
    }

    public void OnDrag(PointerEventData e)
    {
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, e.position, e.pressEventCamera, out var point))
            card.anchoredPosition = point + offset;
        LateUpdate();
    }

    private void LateUpdate()
    {
        var bounds = Root.rect;
        float right = Mathf.Clamp(stats.offsetMin.x + bounds.xMax, bounds.xMin, bounds.xMax);
        float scale = Mathf.Min(0.56f, (right - bounds.xMin) / card.rect.width, bounds.height / card.rect.height);
        card.localScale = Vector3.one * scale;
        var half = card.rect.size * (scale * 0.5f);
        var position = card.anchoredPosition;
        card.anchoredPosition = new Vector2(Mathf.Clamp(position.x, bounds.xMin + half.x, right - half.x),
            Mathf.Clamp(position.y, bounds.yMin + half.y, bounds.yMax - half.y));
    }
}
