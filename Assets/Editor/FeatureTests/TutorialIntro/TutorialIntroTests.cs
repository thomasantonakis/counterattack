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
    public void ExitRestoresMenuAndRestartReturnsToFruin()
    {
        intro.tutorial.onClick.Invoke();
        intro.next.onClick.Invoke();
        Assert.AreSame(intro.fruin.dribblingValueText.transform, intro.highlight.parent);
        intro.exit.onClick.Invoke();
        Assert.IsTrue(intro.menu.activeSelf);
        Assert.IsFalse(intro.panel.activeSelf);
        intro.tutorial.onClick.Invoke();
        Assert.AreSame(intro.fruin.paceValueText.transform, intro.highlight.parent);
        Assert.AreEqual("Fruin", intro.fruin.playerNameText.text);
    }

    [Test]
    public void OnlyFinalLessonOffersDraft()
    {
        intro.tutorial.onClick.Invoke();
        for (int step = 0; step < 17; step++)
        {
            intro.startDraft.onClick.Invoke();
            Assert.IsTrue(intro.panel.activeSelf);
            Assert.IsFalse(intro.startDraft.gameObject.activeSelf);
            Assert.IsTrue(intro.next.gameObject.activeSelf);
            Assert.AreEqual(step < 15, intro.highlight.gameObject.activeSelf);
            if (step == 7) Assert.AreSame(intro.mikhailov.aerialValueText.transform, intro.highlight.parent);
            if (step == 14) Assert.IsTrue(intro.bakker.gameObject.activeSelf);
            intro.next.onClick.Invoke();
        }
        Assert.AreEqual("Final thirds", intro.heading.text);
        Assert.IsTrue(intro.startDraft.gameObject.activeSelf);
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
        CollectionAssert.AreEqual(new[] { "Fruin", "Longo", "Stewart", "Kalla" },
            manager.draftPool.Take(4).Select(player => player.Name));
        Assert.AreEqual("O'Connor", manager.draftPool.Last().Name);
    }
}
