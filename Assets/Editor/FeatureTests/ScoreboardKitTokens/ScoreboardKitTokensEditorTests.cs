using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class ScoreboardKitTokensEditorTests
{
    [Test]
    public void MainScoreboardFitsAndUpdatesBothKitTokens()
    {
        const string roomPath = "Assets/Scenes/Room.unity";
        var previous = SceneManager.GetActiveScene();
        string previousPath = previous.path;
        Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
        Assert.That(previous.isDirty, Is.False);

        var room = previousPath == roomPath ? previous : EditorSceneManager.OpenScene(roomPath, OpenSceneMode.Single);
        try
        {
            var board = room.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<ScoreboardManager>(true))
                .Single(scoreboard => scoreboard.name == "ScoreBoardManager");
            var serialized = new SerializedObject(board);
            var home = (RawImage)serialized.FindProperty("homeKitImage").objectReferenceValue;
            var away = (RawImage)serialized.FindProperty("awayKitImage").objectReferenceValue;
            Assert.That(home, Is.Not.Null);
            Assert.That(away, Is.Not.Null);

            var previousData = board.matchManager.gameData;
            string[] previousText = { board.homeTeamText.text, board.awayTeamText.text, board.homeScoreText.text, board.awayScoreText.text };
            var previousHomeTexture = home.texture;
            var previousAwayTexture = away.texture;
            var previousHomeColor = home.color;
            var previousAwayColor = away.color;
            try
            {
                var data = new MatchManager.GameData();
                data.gameSettings.homeTeamAbbreviation = "WMR";
                data.gameSettings.awayTeamAbbreviation = "MWK";
                data.gameSettings.homeKit = "red_white";
                data.gameSettings.awayKit = "blue";
                board.matchManager.gameData = data;
                var loadTeamNames = typeof(ScoreboardManager).GetMethod("LoadTeamNames", BindingFlags.Instance | BindingFlags.NonPublic);
                loadTeamNames.Invoke(board, null);

                Assert.That(board.homeTeamText.text, Is.EqualTo("WMR"));
                Assert.That(board.awayTeamText.text, Is.EqualTo("MWK"));
                AssertKit(home, data.gameSettings.homeKit);
                AssertKit(away, data.gameSettings.awayKit);
                Assert.That(home.texture, Is.Not.SameAs(away.texture));
                Assert.That(board.homeScoreText.text, Is.EqualTo(previousText[2]));
                Assert.That(board.awayScoreText.text, Is.EqualTo(previousText[3]));

                board.homeScoreText.text = "(1) 3";
                board.awayScoreText.text = "2 (1)";
                Canvas.ForceUpdateCanvases();
                var homeKit = RectSpan(board.transform, home.rectTransform);
                var awayKit = RectSpan(board.transform, away.rectTransform);
                var homeName = TextSpan(board.transform, board.homeTeamText);
                var awayName = TextSpan(board.transform, board.awayTeamText);
                Assert.That(homeKit.y, Is.LessThan(homeName.x));
                Assert.That(homeName.y, Is.LessThan(TextSpan(board.transform, board.homeScoreText).x));
                Assert.That(TextSpan(board.transform, board.awayScoreText).y, Is.LessThan(awayName.x));
                Assert.That(awayName.y, Is.LessThan(awayKit.x));
            }
            finally
            {
                board.matchManager.gameData = previousData;
                board.homeTeamText.text = previousText[0];
                board.awayTeamText.text = previousText[1];
                board.homeScoreText.text = previousText[2];
                board.awayScoreText.text = previousText[3];
                home.texture = previousHomeTexture;
                away.texture = previousAwayTexture;
                home.color = previousHomeColor;
                away.color = previousAwayColor;
            }
        }
        finally
        {
            if (string.IsNullOrEmpty(previousPath))
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            else if (previousPath != roomPath)
                EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
        }
    }

    private static void AssertKit(RawImage image, string kit)
    {
        Assert.That(image.texture, Is.SameAs(TokenFacePreviewUtility.GetOrCreateFaceTexture(TokenKitCatalog.ResolveStyle(kit))));
        Assert.That(image.color, Is.EqualTo(Color.white));
        Assert.That(image.raycastTarget, Is.False);
    }

    private static Vector2 RectSpan(Transform root, RectTransform rect)
    {
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        return new Vector2(root.InverseTransformPoint(corners[0]).x, root.InverseTransformPoint(corners[2]).x);
    }

    private static Vector2 TextSpan(Transform root, TMP_Text text)
    {
        text.ForceMeshUpdate(ignoreActiveState: true);
        Assert.That(text.textInfo.characterCount, Is.EqualTo(text.text.Length));
        Assert.That(text.isTextOverflowing, Is.False, text.text);
        var bounds = text.textBounds;
        Assert.That(bounds.size.x, Is.GreaterThan(0), text.text);
        return new Vector2(root.InverseTransformPoint(text.transform.TransformPoint(bounds.min)).x,
            root.InverseTransformPoint(text.transform.TransformPoint(bounds.max)).x);
    }
}
