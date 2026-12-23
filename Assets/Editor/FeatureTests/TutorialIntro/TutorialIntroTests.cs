using NUnit.Framework;
using System.Linq;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class TutorialIntroTests
{
    private Scene preview;
    private TutorialIntro intro;

    [SetUp]
    public void BuildPanel()
    {
        preview = EditorSceneManager.NewPreviewScene();
        var canvas = new GameObject("Canvas", typeof(Canvas));
        SceneManager.MoveGameObjectToScene(canvas, preview);
        var menu = new GameObject("Options", typeof(RectTransform));
        menu.transform.SetParent(canvas.transform, false);
        intro = TutorialIntroAuthoring.Build(canvas.transform, menu);
        typeof(TutorialIntro).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(intro, null);
    }

    [TearDown]
    public void Cleanup()
    {
        if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
    }

    [Test]
    public void ExitRestoresMenuAndRestartReturnsToFirstLesson()
    {
        var lessons = TutorialIntroLessons.Create(intro);
        intro.tutorial.onClick.Invoke();
        intro.next.onClick.Invoke();
        Assert.AreEqual(lessons[1].title, intro.heading.text);
        intro.back.onClick.Invoke();
        Assert.AreEqual(lessons[0].title, intro.heading.text);
        Assert.IsFalse(intro.back.interactable);
        intro.next.onClick.Invoke();
        intro.exit.onClick.Invoke();
        Assert.IsTrue(intro.menu.activeSelf);
        Assert.IsFalse(intro.panel.activeSelf);
        intro.tutorial.onClick.Invoke();
        Assert.AreEqual(lessons[0].title, intro.heading.text);
        Assert.AreEqual("Fruin", intro.fruin.playerNameText.text);
    }

    [Test]
    public void OnlyFinalLessonOffersDraft()
    {
        intro.tutorial.onClick.Invoke();
        var lessons = TutorialIntroLessons.Create(intro);
        for (int step = 0; step < lessons.Length - 1; step++)
        {
            intro.startDraft.onClick.Invoke();
            Assert.IsTrue(intro.panel.activeSelf);
            Assert.IsFalse(intro.startDraft.gameObject.activeSelf);
            Assert.IsTrue(intro.next.gameObject.activeSelf);
            Assert.AreEqual(lessons[step].target != null, intro.highlight.gameObject.activeSelf);
            if (lessons[step].target == intro.mikhailov.dribblingValueText.rectTransform)
            {
                var value = intro.mikhailov.dribblingValueText;
                var badge = value.transform.parent.Find(value.name + "Badge").GetComponent<UnityEngine.UI.Image>();
                Assert.AreEqual(MatchStatsUI.GetInspectionAttributeColor(1), badge.color);
            }

            intro.next.onClick.Invoke();
        }
        Assert.AreEqual(lessons.Last().title, intro.heading.text);
        Assert.IsTrue(intro.startDraft.gameObject.activeSelf);
    }

    [Test]
    public void PhotosFollowTheirLessonAndRefereeUsesAuthoredFrame()
    {
        var x = intro.highlight.anchoredPosition.x;
        var size = intro.highlight.sizeDelta;
        Assert.AreEqual("Pitch", intro.pitch.texture.name);
        Assert.AreEqual("ZOI", intro.zonesOfInfluence.texture.name);
        Assert.AreEqual("F3", intro.finalThirds.texture.name);
        intro.tutorial.onClick.Invoke();
        var photos = new[] { intro.pitch, intro.zonesOfInfluence, intro.finalThirds };
        int shown = 0;
        foreach (var lesson in TutorialIntroLessons.Create(intro))
        {
            if (lesson.target == intro.leniency.rectTransform)
            {
                Assert.IsTrue(intro.bakker.gameObject.activeSelf);
                Assert.AreEqual(size, intro.highlight.sizeDelta);
                Assert.AreEqual(x, intro.highlight.anchoredPosition.x);
            }
            foreach (var photo in photos)
                Assert.AreEqual(photo == lesson.photo, photo.gameObject.activeSelf);
            if (lesson.photo == intro.pitch)
            {
                var pitch = intro.pitch.rectTransform;
                var area = (RectTransform)pitch.parent;
                var body = intro.body.rectTransform;
                float right = area.anchoredPosition.x + pitch.anchoredPosition.x + pitch.rect.xMax;
                Assert.GreaterOrEqual(body.anchoredPosition.x + body.rect.xMin - right, 80f);
                Assert.AreEqual(1222f / 952f, pitch.rect.width / pitch.rect.height, 0.001f);
            }
            if (lesson.photo != null) shown++;
            intro.next.onClick.Invoke();
        }
        Assert.AreEqual(3, shown);
    }

    [Test]
    public void ReorderedLessonsKeepDesignerGeometryAndFollowTheirOwnTargets()
    {
        ((RectTransform)intro.transform.parent).sizeDelta = new Vector2(3840, 2160);
        var frame = intro.highlight;
        frame.anchoredPosition = new Vector2(-41, 90);
        var size = new Vector2(704, 108);
        frame.sizeDelta = size;
        var targets = new[] { intro.fruin.shootingValueText, intro.fruin.paceValueText,
            intro.leniency, intro.mikhailov.handlingValueText };
        var lessons = TutorialIntroLessons.Create(intro);
        var reordered = targets.Select(value => lessons.Single(step => step.target == value.rectTransform)).ToArray();
        typeof(TutorialIntro).GetField("lessons", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(intro, reordered);
        intro.tutorial.onClick.Invoke();
        foreach (var value in targets)
        {
            var row = value == intro.leniency ? value.rectTransform : (RectTransform)value.transform.parent.parent;
            Assert.IsTrue(row.gameObject.activeInHierarchy);
            Assert.AreEqual(-41, frame.anchoredPosition.x);
            Assert.AreEqual(size, frame.sizeDelta);
            Assert.That(frame.TransformPoint(frame.rect.center).y,
                Is.EqualTo(row.TransformPoint(row.rect.center).y).Within(.1f));
            intro.next.onClick.Invoke();
        }
    }

    [Test]
    public void TutorialUsesSevenBatchesFromTheRealCatalog()
    {
        var manager = intro.gameObject.AddComponent<DraftManager>();
        manager.currentSettings = new TutorialDraftSettings();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(DraftManager).GetMethod("LoadPlayersFromCSV", flags).Invoke(manager, new object[] { "outfield_players" });
        typeof(DraftManager).GetMethod("CreateDraftPool", flags).Invoke(manager, null);
        Assert.AreEqual(7, manager.GetTotalBatchCount());
        Assert.AreEqual(28, manager.draftPool.Select(player => player.Name).Distinct().Count());
        var scenario = Resources.Load<TutorialDraftScenario>("TutorialDraftScenario");
        CollectionAssert.AreEqual(scenario.rounds.SelectMany(r => r.picks.OrderBy(p => p.displayPosition))
            .Select(p => p.player), manager.draftPool.Select(player => player.Name));
    }
}
