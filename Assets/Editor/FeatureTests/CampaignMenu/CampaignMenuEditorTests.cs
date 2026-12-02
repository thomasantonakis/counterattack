using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Category("CampaignMenu")]
public sealed class CampaignMenuEditorTests
{
    [Test]
    public void CampaignAndBackSwitchTheAuthoredMenuOnTheSameCard()
    {
        const string menuPath = "Assets/Scenes/MainMenu.unity";
        var original = SceneManager.GetActiveScene();
        string originalPath = original.path;
        Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
        Assert.That(original.isDirty, Is.False);

        try
        {
            var scene = EditorSceneManager.OpenScene(menuPath, OpenSceneMode.Single);
            var menu = Object.FindAnyObjectByType<MainMenuManager>();
            var card = GameObject.Find("MenuCard_MainMenu").transform;
            var white = card.Find("WhiteBkg");
            var mainHeader = white.Find("HeaderPanel").gameObject;
            var campaignHeader = white.Find("CampaignHeader").gameObject;
            var main = white.Find("ButtonsPanel").gameObject;
            var campaign = white.Find("CampaignOptions").gameObject;
            var entry = main.transform.Find("CampaignButton").GetComponent<Button>();
            var back = campaign.transform.Find("BackToMainMenuButton").GetComponent<Button>();

            Assert.That(entry.onClick.GetPersistentTarget(0), Is.SameAs(menu));
            Assert.That(entry.onClick.GetPersistentMethodName(0), Is.EqualTo(nameof(menu.PlayCampaignMode)));
            Assert.That(back.onClick.GetPersistentTarget(0), Is.SameAs(menu));
            Assert.That(back.onClick.GetPersistentMethodName(0), Is.EqualTo(nameof(menu.BackFromCampaign)));
            Assert.That(main.activeInHierarchy && mainHeader.activeInHierarchy, Is.True);
            Assert.That(campaign.activeSelf || campaignHeader.activeSelf, Is.False);

            menu.PlayCampaignMode();
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(scene));
            Assert.That(main.activeSelf || mainHeader.activeSelf, Is.False);
            Assert.That(campaign.activeInHierarchy && campaignHeader.activeInHierarchy, Is.True);
            Assert.That(campaignHeader.transform.Find("TitleText").GetComponent<TMP_Text>().text, Is.EqualTo("Campaign"));

            var rows = campaign.GetComponentsInChildren<Button>();
            Assert.That(rows.Select(row => row.transform.Find("MaskContainer/Text (TMP)").GetComponent<TMP_Text>().text),
                Is.EqualTo(new[] { "League", "Season (League with Cup)", "Knockout Cup",
                    "Group and Knockout Cup", "World Cup", "Load Campaign", "Back to Main Menu" }));
            Assert.That(rows.All(row => row.IsInteractable()), Is.True);
            Assert.That(rows[5].onClick.GetPersistentTarget(0), Is.SameAs(menu));
            Assert.That(rows[5].onClick.GetPersistentMethodName(0), Is.EqualTo(nameof(menu.OpenCampaignSaves)));
            for (int format = 0; format < 5; format++)
            {
                var button = rows[format];
                Assert.That(button.onClick.GetPersistentTarget(0), Is.SameAs(menu));
                Assert.That(button.onClick.GetPersistentMethodName(0), Is.EqualTo(nameof(menu.OpenCampaignSetup)));
                var arguments = new SerializedObject(button)
                    .FindProperty("m_OnClick.m_PersistentCalls.m_Calls.Array.data[0].m_Arguments");
                Assert.That(arguments.FindPropertyRelative("m_IntArgument").intValue, Is.EqualTo(format));
            }

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)card);
            var bounds = ((RectTransform)card).rect;
            foreach (var row in rows)
            {
                var rect = (RectTransform)row.transform;
                var corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                Assert.That(corners.All(corner => bounds.Contains(card.InverseTransformPoint(corner))),
                    Is.True, row.name);
            }

            menu.BackFromCampaign();
            Assert.That(main.activeInHierarchy && mainHeader.activeInHierarchy, Is.True);
            Assert.That(campaign.activeSelf || campaignHeader.activeSelf, Is.False);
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
