using System;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BannerIllustrationTests
{
    [Test]
    public void EveryQueuedBannerSlidesInHoldsThenLeavesBeforeTheNextBanner()
    {
        var root = new GameObject("IllustrationTest", typeof(RectTransform));
        root.SetActive(false);
        try
        {
            var panel = root.AddComponent<MatchEventBannerController>();
            panel.visibility = root.AddComponent<CanvasGroup>();
            T Child<T>() where T : Graphic
            {
                var go = new GameObject(typeof(T).Name, typeof(RectTransform));
                go.transform.SetParent(root.transform, false);
                return go.AddComponent<T>();
            }
            panel.icon = Child<Image>();
            panel.caption = Child<TextMeshProUGUI>();
            var image = panel.illustration = Child<RawImage>();
            var rect = image.rectTransform;
            rect.anchoredPosition = new Vector2(32, 1190);
            var rest = rect.anchoredPosition;
            root.SetActive(true);
            var events = (MatchBannerEvent[])Enum.GetValues(typeof(MatchBannerEvent));
            foreach (var kind in events) panel.Enqueue(kind, "");
            foreach (var kind in events)
            {
                Assert.AreEqual(kind, panel.CurrentEvent);
                Assert.IsTrue(image.enabled);
                Assert.IsFalse(image.raycastTarget);
                Assert.IsNotNull(image.texture);
                Assert.Less(rect.anchoredPosition.x, -rect.rect.width);
                panel.Advance(.25f);
                Assert.Less(rect.anchoredPosition.x, rest.x);
                panel.Advance(.25f);
                Assert.AreEqual(rest, rect.anchoredPosition);
                panel.Advance(3f);
                Assert.AreEqual(rest, rect.anchoredPosition);
                panel.Advance(.25f);
                Assert.Less(rect.anchoredPosition.x, rest.x);
                panel.Advance(.25f);

            }
            Assert.IsFalse(image.enabled);
            Assert.IsFalse(panel.IsShowing);
            panel.Enqueue(MatchBannerEvent.Foul, "");
            panel.Advance(.25f);
            panel.Clear();
            Assert.IsFalse(image.enabled);
            Assert.AreEqual(rest, rect.anchoredPosition);
            Assert.IsNull(image.texture);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }
}
