using System.Linq;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class DraftPlayerTableEditorTests
{
    [Test]
    public void CampaignOfflineAndOnlinePlayerTablesHaveNineColumnsWithoutType()
    {
        var original = SceneManager.GetActiveScene();
        string originalPath = original.path;
        Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
        Assert.That(original.isDirty, Is.False);
        try
        {
            foreach (var sceneName in new[] { "CampaignDraft", "FreeDraft", "Draft" })
            {
                EditorSceneManager.OpenScene($"Assets/Scenes/{sceneName}.unity", OpenSceneMode.Single);
                const FindObjectsInactive includeInactive = FindObjectsInactive.Include;
                bool online = sceneName == "Draft";
                string tableName = online ? "OnlineFreeDraftTable" : "FreeDraftTable";
                var table = Object.FindObjectsByType<RectTransform>(includeInactive)
                    .Single(candidate => candidate.name == tableName);
                var headers = table.Find("HeaderRow");
                var filters = table.Find("FilterRow");
                var content = table.Find("ScrollView/Viewport/Content");

                Assert.That(headers.childCount, Is.EqualTo(9), sceneName);
                Assert.That(filters.childCount, Is.EqualTo(9), sceneName);
                Assert.That(headers.Find("TypeHeader"), Is.Null, sceneName);
                Assert.That(filters.Find("TypeFilter"), Is.Null, sceneName);
                Assert.That(content.Cast<Transform>().All(row => row.childCount == 9 && row.Find("TypeCell") == null),
                    Is.True, sceneName);

                if (online)
                {
                    var view = Object.FindObjectsByType<OnlineDraftView>(includeInactive).Single();
                    Assert.That(view.poolFilters, Has.Length.EqualTo(9));
                    Assert.That(view.poolHeaders, Has.Length.EqualTo(9));
                    Assert.That(view.poolRows.All(row => row.poolCells.Length == 9), Is.True);
                }
            }
        }
        finally
        {
            if (string.IsNullOrEmpty(originalPath))
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            else
                EditorSceneManager.OpenScene(originalPath, OpenSceneMode.Single);
        }
    }
}
