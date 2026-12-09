using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class RulesArticleScroll : ScrollRect
{
    // Match the standalone EventSystem's multi-click interval.
    internal const float MultiClickInterval = .3f;

    private RulesViewer viewer;
    private RulesSelectionHighlight highlight;
    private Vector2Int dragAnchor;
    private bool selecting;

    protected override void Awake()
    {
        base.Awake();
        viewer = GetComponentInParent<RulesViewer>();
        highlight = content.GetComponent<RulesSelectionHighlight>();
    }

    protected override void OnDisable()
    {
        selecting = false;
        base.OnDisable();
    }

    public override void OnInitializePotentialDrag(PointerEventData pointer)
    {
        base.OnInitializePotentialDrag(pointer);
        if (pointer.button == PointerEventData.InputButton.Left)
            viewer.CancelLinkOnRepeatedPress(pointer);
    }

    public override void OnBeginDrag(PointerEventData pointer)
    {
        if (pointer.button != PointerEventData.InputButton.Left || !IsActive()) return;

        viewer.ResetArticleClicks();
        if (!RectTransformUtility.RectangleContainsScreenPoint(viewport, pointer.pressPosition, pointer.pressEventCamera))
            return;

        int block = FindClosestBlock(pointer.pressPosition, pointer.pressEventCamera);
        if (block < 0) return;
        selecting = true;
        StopMovement();
        dragAnchor = FindCaret(block, pointer.pressPosition, pointer.pressEventCamera);
        UpdateSelection(pointer);
    }

    public override void OnDrag(PointerEventData pointer)
    {
        if (selecting && pointer.button == PointerEventData.InputButton.Left) UpdateSelection(pointer);
    }

    public override void OnEndDrag(PointerEventData pointer)
    {
        if (selecting && pointer.button == PointerEventData.InputButton.Left)
        {
            UpdateSelection(pointer);
            selecting = false;
        }
    }

    internal bool TryHitText(Vector2 position, Camera camera, out int block, out int character)
    {
        block = -1;
        character = -1;
        if (!RectTransformUtility.RectangleContainsScreenPoint(viewport, position, camera)) return false;

        block = FindClosestBlock(position, camera);
        if (block < 0) return false;
        TMP_Text text = viewer.entries[block].text;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(text.rectTransform, position, camera, out var local))
            return false;

        // Spaces between words are part of the text line.
        var info = text.textInfo;
        int lineIndex = TMP_TextUtilities.FindIntersectingLine(text, position, camera);
        if (lineIndex < 0) return false;
        var line = info.lineInfo[lineIndex];
        for (int i = line.firstCharacterIndex; i <= line.lastVisibleCharacterIndex; i++)
        {
            var glyph = info.characterInfo[i];
            if (local.x < glyph.origin || local.x > glyph.xAdvance) continue;
            character = i;
            return true;
        }

        return false;
    }

    internal void SelectClick(int block, int character, int clickCount)
    {
        var info = viewer.entries[block].text.textInfo;
        int first = character;
        int end = character + 1;
        if (clickCount >= 3)
        {
            first = 0;
            end = info.characterCount;
        }
        else
        {
            for (int i = 0; i < info.wordCount; i++)
            {
                var word = info.wordInfo[i];
                if (character < word.firstCharacterIndex || character > word.lastCharacterIndex) continue;
                first = word.firstCharacterIndex;
                end = word.lastCharacterIndex + 1;
                break;
            }
        }
        highlight.SetRange(viewer.entries, new Vector2Int(block, first), new Vector2Int(block, end));
    }

    internal void ClearSelection() => highlight.Clear();

    internal void CopySelection()
    {
        string selected = highlight.GetSelectedText();
        if (selected.Length > 0) GUIUtility.systemCopyBuffer = selected;
    }

    private void UpdateSelection(PointerEventData pointer)
    {
        int block = FindClosestBlock(pointer.position, pointer.pressEventCamera);
        if (block < 0) return;
        highlight.SetRange(viewer.entries, dragAnchor, FindCaret(block, pointer.position, pointer.pressEventCamera));
    }

    private int FindClosestBlock(Vector2 position, Camera camera)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(content, position, camera, out var local))
            return -1;

        var entries = viewer.entries;
        int first = 0;
        int end = entries.Length;
        // The layout orders article blocks from top to bottom.
        while (first < end)
        {
            int middle = first + (end - first) / 2;
            if (local.y > entries[middle].rect.localPosition.y + entries[middle].rect.rect.yMin)
                end = middle;
            else
                first = middle + 1;
        }

        if (first == 0 || first == entries.Length) return entries.Length == 0 ? -1 : Mathf.Min(first, entries.Length - 1);
        var above = entries[first - 1].rect;
        var below = entries[first].rect;
        float aboveBottom = above.localPosition.y + above.rect.yMin;
        float belowTop = below.localPosition.y + below.rect.yMax;
        return aboveBottom - local.y < local.y - belowTop ? first - 1 : first;
    }

    private Vector2Int FindCaret(int block, Vector2 position, Camera camera)
    {
        TMP_Text text = viewer.entries[block].text;
        var info = text.textInfo;
        if (info.characterCount == 0 ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(text.rectTransform, position, camera, out var local))
            return new Vector2Int(block, 0);

        int lineIndex = TMP_TextUtilities.FindNearestLine(text, position, camera);
        if (lineIndex < 0) return new Vector2Int(block, 0);
        var line = info.lineInfo[lineIndex];
        for (int i = line.firstCharacterIndex; i <= line.lastCharacterIndex; i++)
        {
            var glyph = info.characterInfo[i];
            if (local.x < (glyph.origin + glyph.xAdvance) * .5f) return new Vector2Int(block, i);
        }
        return new Vector2Int(block, line.lastCharacterIndex + 1);
    }
}
