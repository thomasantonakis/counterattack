using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Category("HotseatAwayKitThumbnails")]
public sealed class HotseatAwayKitThumbnailsEditorTests
{
    private const BindingFlags InstancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;

    [Test]
    public void AwayOutfielderShowsSelectedAndExpandedKitFacesInHotseat()
    {
        string previousScene = SceneManager.GetActiveScene().path;
        Assert.That(SceneManager.GetActiveScene().isDirty, Is.False);
        var previousApp = ApplicationManager.Instance;
        string previousMode = previousApp != null ? previousApp.SelectedRoomGameMode : null;

        TMP_Dropdown dropdown = null;
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CreateNewGameScene.unity");
            var manager = Object.FindAnyObjectByType<CreateNewGameManager>();
            dropdown = manager.awayKitDropdown;
            var serialized = new SerializedObject(manager);
            var caption = (RawImage)serialized.FindProperty("awayKitCaptionFace").objectReferenceValue;
            var captionNumber = (TMP_Text)serialized.FindProperty("awayKitCaptionNumber").objectReferenceValue;
            var presets = TokenKitCatalog.GetAllPresets().Take(5).ToArray();
            var managerType = typeof(CreateNewGameManager);
            managerType.GetField("availableKitPresets", InstancePrivate).SetValue(manager, presets);
            ApplicationManager.EnsureInstanceExists();
            ApplicationManager.Instance.SetSelectedRoomGameMode(ApplicationManager.HotSeatGameMode);

            var populate = managerType.GetMethod("PopulateKitDropdown", InstancePrivate);
            populate.Invoke(manager, new object[] { dropdown, presets[1].Id });
            Canvas.ForceUpdateCanvases();
            Assert.That(dropdown.captionText.text, Is.EqualTo(presets[1].DisplayName));
            Assert.That(captionNumber.text, Is.EqualTo("10"));
            Assert.That(caption.texture, Is.SameAs(TokenFacePreviewUtility.GetOrCreateFaceTexture(presets[1].Style, 64)));
            Assert.That(caption.rectTransform.rect.height, Is.LessThan(((RectTransform)dropdown.transform).rect.height));

            managerType.GetMethod("SetKitDropdownSelectionWithoutNotify", InstancePrivate)
                .Invoke(manager, new object[] { dropdown, presets[3].Id });
            Assert.That(caption.texture, Is.SameAs(TokenFacePreviewUtility.GetOrCreateFaceTexture(presets[3].Style, 64)));

            // Edit Mode does not run TMP's Start, which initializes the popup tween.
            typeof(TMP_Dropdown).GetMethod("Start", InstancePrivate).Invoke(dropdown, null);
            dropdown.Show();
            managerType.GetMethod("MaintainKitDropdownPopupHeight", InstancePrivate, null, new[] { typeof(TMP_Dropdown) }, null)
                .Invoke(manager, new object[] { dropdown });
            var content = dropdown.transform.Find("Dropdown List/Viewport/Content");
            Assert.That(content, Is.Not.Null);
            Assert.That(content.childCount, Is.EqualTo(presets.Length + 1));
            for (int i = 0; i < presets.Length; i++)
            {
                var row = content.GetChild(i + 1);
                var thumbnail = row.Find("Kit Thumbnail");
                Assert.That(row.Find("Item Label").GetComponent<TMP_Text>().text, Is.EqualTo(presets[i].DisplayName));
                Assert.That(thumbnail.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("10"));
                Assert.That(thumbnail.GetComponentInChildren<RawImage>().texture,
                    Is.SameAs(TokenFacePreviewUtility.GetOrCreateFaceTexture(presets[i].Style, 64)));
            }

            ApplicationManager.Instance.SetSelectedRoomGameMode(ApplicationManager.SinglePlayerGameMode);
            populate.Invoke(manager, new object[] { dropdown, presets[1].Id });
            Assert.That(caption.gameObject.activeInHierarchy, Is.False);
            Assert.That(dropdown.template.Find("Viewport/Content/Item/Kit Thumbnail").gameObject.activeSelf, Is.False);
        }
        finally
        {
            if (dropdown != null)
            {
                // TMP normally defers destruction until the end of a Play Mode frame.
                foreach (string fieldName in new[] { "m_Dropdown", "m_Blocker" })
                {
                    var field = typeof(TMP_Dropdown).GetField(fieldName, InstancePrivate);
                    var generated = (GameObject)field.GetValue(dropdown);
                    field.SetValue(dropdown, null);
                    if (generated != null)
                        Object.DestroyImmediate(generated);
                }
            }

            if (previousApp != null)
                previousApp.SetSelectedRoomGameMode(previousMode);
            else if (ApplicationManager.Instance != null)
                Object.DestroyImmediate(ApplicationManager.Instance.gameObject);

            if (string.IsNullOrEmpty(previousScene))
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            else
                EditorSceneManager.OpenScene(previousScene);
        }
    }
}
