using NUnit.Framework;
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
    }

    [TearDown]
    public void Cleanup()
    {
        if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
    }

    [Test]
    public void ExitRestoresMenuAndRestartReturnsToFruin()
    {
        intro.Open();
        intro.Advance();
        Assert.AreSame(intro.fruin.dribblingValueText.transform, intro.highlight.parent);
        intro.Close();
        Assert.IsTrue(intro.menu.activeSelf);
        Assert.IsFalse(intro.panel.activeSelf);
        intro.Open();
        Assert.AreSame(intro.fruin.paceValueText.transform, intro.highlight.parent);
        Assert.AreEqual("Fruin", intro.fruin.playerNameText.text);
    }

    [Test]
    public void OnlyFinalLessonCanRequestDraftOnce()
    {
        int requests = 0;
        intro.DraftRequested += () => requests++;
        intro.Open();
        for (int step = 0; step < 17; step++)
        {
            intro.RequestDraft();
            Assert.Zero(requests);
            Assert.IsTrue(intro.next.gameObject.activeSelf);
            Assert.AreEqual(step < 15, intro.highlight.gameObject.activeSelf);
            if (step == 7) Assert.AreSame(intro.mikhailov.aerialValueText.transform, intro.highlight.parent);
            if (step == 14) Assert.IsTrue(intro.bakker.gameObject.activeSelf);
            intro.Advance();
        }
        Assert.AreEqual("Final thirds", intro.heading.text);
        Assert.IsTrue(intro.startDraft.gameObject.activeSelf);
        intro.RequestDraft();
        intro.RequestDraft();
        Assert.AreEqual(1, requests);
    }
}
