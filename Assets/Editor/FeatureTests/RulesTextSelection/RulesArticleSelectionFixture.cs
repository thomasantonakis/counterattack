using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class RulesViewerPlayModeFixture
{
    public IEnumerator RunArticleSelection()
    {
        GameObject root = OpenIsolated("menu");
        viewer.clearButton.onClick.Invoke();
        viewer.Navigate("index");
        yield return null;

        var article = viewer.article;
        RectTransform viewport = article.viewport;
        var entry = viewer.entries.First(e => e.text.textInfo.wordCount >= 2
            && RectTransformUtility.RectangleContainsScreenPoint(viewport, CharacterPoint(e.text, 0), null));
        var info = entry.text.textInfo;
        var word = info.wordInfo[0];
        Vector2 wordPoint = CharacterPoint(entry.text, word.firstCharacterIndex);
        Vector2 afterWord = CharacterPoint(entry.text, word.lastCharacterIndex, .85f);
        Vector2 beforeWord = CharacterPoint(entry.text, word.firstCharacterIndex, .15f);
        Vector2 blank = new Vector2(ScreenPoint(viewport, viewport.rect.xMax - 4, 0).x, wordPoint.y);
        float readingPosition = article.verticalNormalizedPosition;

        Drag(afterWord, beforeWord);
        Assert.That(article.verticalNormalizedPosition, Is.EqualTo(readingPosition).Within(.0001f));
        Assert.That(SelectedText(), Is.EqualTo(word.GetWord()));

        var sidebar = viewer.entries.First(e => e.contentsButton != null).contentsButton;
        var buttonRect = (RectTransform)sidebar.transform;
        var sidebarPoint = ScreenPoint(buttonRect, buttonRect.rect.center.x, buttonRect.rect.center.y);
        Assert.That(Target<IDragHandler>(sidebarPoint).GetComponent<ScrollRect>(), Is.Not.EqualTo(article));
        Assert.That(Target<IPointerClickHandler>(sidebarPoint), Is.EqualTo(sidebar.gameObject));

        Drag(blank, beforeWord);
        Assert.That(article.verticalNormalizedPosition, Is.EqualTo(readingPosition).Within(.0001f));
        Assert.That(SelectedText(), Does.StartWith(word.GetWord()));

        ClickArticle(wordPoint, 1);
        Assert.That(SelectedText(), Is.Empty);
        ClickArticle(wordPoint, 2);
        Assert.That(SelectedText(), Is.EqualTo(word.GetWord()));
        ClickArticle(wordPoint, 3);
        Assert.That(SelectedText(), Is.EqualTo(entry.text.GetParsedText()));

        Canvas.ForceUpdateCanvases();
        var highlight = article.content.GetComponent<RulesSelectionHighlight>();
        Assert.That(highlight.canvasRenderer.GetMesh().vertexCount, Is.GreaterThanOrEqualTo(4));
        Capture(root, "article-selection", 1600, 900);

        var wheel = new PointerEventData(EventSystem.current) { position = wordPoint, scrollDelta = Vector2.down };
        ExecuteEvents.ExecuteHierarchy(Target<IDragHandler>(wordPoint), wheel, ExecuteEvents.scrollHandler);
        yield return null;
        Assert.That(article.verticalNormalizedPosition, Is.LessThan(readingPosition));

        viewer.Close();
        Assert.That(SelectedText(), Is.Empty);
    }

    private string SelectedText()
    {
        var highlight = viewer.article.content.GetComponent<RulesSelectionHighlight>();
        return (string)typeof(RulesSelectionHighlight).GetMethod("GetSelectedText",
            BindingFlags.Instance | BindingFlags.NonPublic).Invoke(highlight, null);
    }

    private static void Drag(Vector2 start, Vector2 end)
    {
        GameObject target = Target<IDragHandler>(start);
        var pointer = new PointerEventData(EventSystem.current)
        {
            button = PointerEventData.InputButton.Left, pressPosition = start, position = start, clickCount = 1
        };
        ExecuteEvents.Execute(target, pointer, ExecuteEvents.initializePotentialDrag);
        pointer.position = end;
        ExecuteEvents.Execute(target, pointer, ExecuteEvents.beginDragHandler);
        ExecuteEvents.Execute(target, pointer, ExecuteEvents.dragHandler);
        ExecuteEvents.Execute(target, pointer, ExecuteEvents.endDragHandler);
    }

    private static void ClickArticle(Vector2 position, int count)
    {
        var pointer = new PointerEventData(EventSystem.current)
        {
            button = PointerEventData.InputButton.Left, pressPosition = position, position = position, clickCount = count
        };
        ExecuteEvents.Execute(Target<IDragHandler>(position), pointer, ExecuteEvents.initializePotentialDrag);
        ExecuteEvents.Execute(Target<IPointerClickHandler>(position), pointer, ExecuteEvents.pointerClickHandler);
    }

    private static GameObject Target<T>(Vector2 point) where T : IEventSystemHandler
    {
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
        Assert.That(hits, Is.Not.Empty, $"Missing raycast at {point}.");
        return ExecuteEvents.GetEventHandler<T>(hits[0].gameObject);
    }

    private static Vector2 CharacterPoint(TMP_Text text, int index, float fraction = .5f)
    {
        var glyph = text.textInfo.characterInfo[index];
        return ScreenPoint(text.rectTransform, Mathf.Lerp(glyph.origin, glyph.xAdvance, fraction),
            (glyph.ascender + glyph.descender) * .5f);
    }

    private static Vector2 ScreenPoint(RectTransform rect, float x, float y)
        => RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(new Vector3(x, y)));
}
