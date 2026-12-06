using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static partial class CampaignMatchResumeSceneFixture
{
    public static IEnumerator FreshAndRestoredCampaignRoom()
    {
        bool previousEnforcement = OfflineContentAccess.Enabled;
        try
        {
            OfflineContentAccess.Enabled = false;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return AtScene("MainMenu");
            yield return Run(verifyPrematch: false, verifyLoading: true);
            yield return AtScene("MainMenu");
        }
        finally
        {
            OfflineContentAccess.Enabled = previousEnforcement;
        }
    }

    private static void AssertLoadingCard()
    {
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(CampaignSession.HubSceneName));
        var overlay = Object.FindAnyObjectByType<RoomLoadingScreen>();
        Assert.That(overlay, Is.Not.Null);
        var card = overlay.GetComponentInChildren<PlayerCard>();
        Assert.That(card.playerNameText.text, Is.EqualTo("Match"));
        Assert.That(card.transform.Find("Logo").GetComponent<TMP_Text>().text, Is.EqualTo("Loading"));
        Assert.That(card.flagImage.gameObject.activeSelf || card.countryText.gameObject.activeSelf, Is.False);
        Assert.That(card.GetComponentsInChildren<TMP_Text>()
            .Where(text => text.name.EndsWith("Label")).Select(text => text.text),
            Is.EqualTo(new[] { "Crowd", "Pitch", "Players", "Ball", "Referees", "Graphics", "Stats" }));
        var balls = card.GetComponentsInChildren<RawImage>();
        Assert.That(balls.Select(ball => ball.texture.name),
            Is.EqualTo(Enumerable.Repeat("BallTopFace", 7)));
        foreach (var ball in balls)
            Assert.That(ball.GetComponentInParent<Mask>()?.showMaskGraphic, Is.False);

        string directory = SessionState.GetString("CounterAttack.FrameworkResultDirectory", "");
        if (!string.IsNullOrEmpty(directory))
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(directory, "room-loading-screen.png")));
    }
}
