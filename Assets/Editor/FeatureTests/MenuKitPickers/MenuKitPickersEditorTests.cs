using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Category("MenuKitPickers")]
public sealed class MenuKitPickersEditorTests
{
    private static readonly MethodInfo Bind = typeof(KitDropdownPreview)
        .GetMethod("Bind", BindingFlags.Static | BindingFlags.NonPublic);

    [Test]
    public void BlueAgainstBlueUsesOutfieldSlotNamesInSetupAndPause()
    {
        const string expected = "Home outfield too similar to Away Outfield.";
        var blue = TokenKitCatalog.GetPresetByIdOrAlias("Everton");
        var similarity = TokenKitCatalog.GetSimilarityBreakdown(blue.Id, blue.Id);
        Assert.That(CreateNewGameManager.ValidateSelectedKits(blue, blue, null, null, similarity),
            Is.EqualTo(expected));

        var root = new GameObject("Pause kit validation");
        root.SetActive(false);
        bool previousEnforcement = OfflineContentAccess.Enabled;
        try
        {
            OfflineContentAccess.Enabled = false;
            var menu = root.AddComponent<PauseMenuManager>();
            menu.editHomeKitDropdown = CreateDropdown("Home");
            menu.editAwayKitDropdown = CreateDropdown("Away");

            TMP_Dropdown CreateDropdown(string name)
            {
                var child = new GameObject(name, typeof(RectTransform), typeof(TMP_Dropdown));
                child.transform.SetParent(root.transform, false);
                var dropdown = child.GetComponent<TMP_Dropdown>();
                dropdown.options.Add(new TMP_Dropdown.OptionData(blue.DisplayName));
                return dropdown;
            }

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var selected = new[] { blue };
            typeof(PauseMenuManager).GetField("editHomeKitPresets", flags).SetValue(menu, selected);
            typeof(PauseMenuManager).GetField("editAwayKitPresets", flags).SetValue(menu, selected);
            var validation = typeof(PauseMenuManager).GetMethod("ValidateEditKitSelection", flags);
            var args = new object[] { null };
            Assert.That(validation.Invoke(menu, args), Is.False);
            Assert.That(args[0], Is.EqualTo(expected));
        }
        finally
        {
            OfflineContentAccess.Enabled = previousEnforcement;
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void KeeperClashNamesTheTwoSlots()
    {
        var keeper = TokenKitCatalog.GetPresetByIdOrAlias("gk1");
        var outfield = TokenKitCatalog.GetAllPresets().First(kit =>
            !kit.Id.StartsWith("gk", System.StringComparison.OrdinalIgnoreCase)
            && TokenKitCatalog.GetSimilarityBreakdown(keeper.Id, kit.Id).IsClash);

        Assert.That(CreateNewGameManager.ValidateSelectedKits(null, outfield, keeper, null, default),
            Is.EqualTo("Home GK too similar to Away Outfield."));
    }

    [TestCase("CreateNewGameScene", 128f)]
    [TestCase("CampaignSetup", 128f)]
    [TestCase("Room", 62f)]
    [TestCase("OnlineRoom", 62f)]
    [TestCase("OnlineRoomProof", 62f)]
    public void AuthoredPickersShowFaceAndIndependentTokenWithCompactHoverRows(string sceneName, float height)
    {
        var setup = EditorSceneManager.GetSceneManagerSetup();
        Assert.That(SceneManager.GetActiveScene().isDirty, Is.False);
        try
        {
            var scene = EditorSceneManager.OpenScene($"Assets/Scenes/{sceneName}.unity", OpenSceneMode.Single);
            var pickers = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<KitDropdownPreview>(true)).ToArray();
            Assert.That(pickers, Has.Length.EqualTo(4));
            var pauseMenu = height == 62f ? Object.FindAnyObjectByType<PauseMenuManager>(FindObjectsInactive.Include) : null;
            if (pauseMenu != null)
            {
                var backLabel = pauseMenu.editSettingsBackButton.GetComponentsInChildren<TMP_Text>(true)
                    .Single(label => label.text == "BACK");
                Assert.That(backLabel.fontSizeMax, Is.EqualTo(56f));
            }

            var presets = TokenKitCatalog.GetAllPresets().Take(2).ToArray();
            var targets = new RenderTexture[4];
            for (int i = 0; i < pickers.Length; i++)
            {
                var picker = pickers[i];
                var dropdown = picker.GetComponent<TMP_Dropdown>();
                bool keeper = dropdown.name.Contains("GK") || dropdown.name.Contains("goalkeeper");
                string sampleNumber = keeper ? "1" : "10";
                bool interactable = dropdown.interactable;
                var fields = new SerializedObject(picker);
                var caption = (RectTransform)fields.FindProperty("captionThumbnail").objectReferenceValue;
                var item = (RectTransform)fields.FindProperty("itemThumbnail").objectReferenceValue;
                var outside = (RawImage)fields.FindProperty("outsidePreview").objectReferenceValue;
                var rig = (KitTokenPreview)fields.FindProperty("tokenPreview").objectReferenceValue;
                var camera = rig.GetComponentInChildren<Camera>(true);

                Assert.That(dropdown.captionText.enabled || dropdown.itemText.enabled, Is.False, dropdown.name);
                Assert.That(caption.rect.height * caption.localScale.y, Is.EqualTo(height).Within(0.01f), dropdown.name);
                var dropdownRect = (RectTransform)dropdown.transform;
                float authoredHeight = height == 62f ? dropdownRect.rect.height : dropdown.GetComponent<LayoutElement>().preferredHeight;
                Assert.That(authoredHeight, Is.EqualTo(height).Within(0.01f), dropdown.name);
                Assert.That(((RectTransform)item.parent).rect.height, Is.EqualTo(64f), dropdown.name);
                Assert.That(item.rect.height * item.localScale.y, Is.EqualTo(60f), dropdown.name);
                Assert.That(camera.orthographic, Is.True);
                Assert.That(camera.transform.localEulerAngles.x, Is.EqualTo(45f).Within(0.01f));
                Assert.That(outside.raycastTarget, Is.False);
                Assert.That(outside.transform.IsChildOf(dropdown.transform), Is.False);
                if (height == 62f)
                {
                    Assert.That(outside.rectTransform.rect.height, Is.EqualTo(62f));
                    Assert.That(((RectTransform)dropdown.transform.parent).rect.height, Is.EqualTo(62f));
                    var row = dropdownRect.parent;
                    Assert.That(outside.transform.GetSiblingIndex(), Is.LessThan(dropdownRect.GetSiblingIndex()));
                    float ArrowX(TMP_Dropdown control)
                    {
                        var arrow = (RectTransform)control.transform.Find("Arrow");
                        return row.parent.InverseTransformPoint(arrow.TransformPoint(arrow.rect.center)).x;
                    }
                    Assert.That(ArrowX(dropdown), Is.EqualTo(ArrowX(pauseMenu.editBallColorDropdown)).Within(0.1f));
                }

                var hitArea = item.parent.GetComponent<Image>();
                Assert.That(hitArea.raycastTarget, Is.True);
                Assert.That(hitArea.GetComponent<Toggle>(), Is.Not.Null);
                var highlight = hitArea.GetComponent<KitDropdownRowHighlight>();
                highlight.OnPointerEnter(null);
                Assert.That(hitArea.color.a, Is.EqualTo(0.32f).Within(0.01f));
                highlight.OnPointerExit(null);
                Assert.That(hitArea.color.a, Is.Zero);

                dropdown.ClearOptions();
                dropdown.AddOptions(presets.Select(preset => preset.DisplayName).ToList());
                dropdown.SetValueWithoutNotify(i % presets.Length);
                Bind.Invoke(null, new object[] { dropdown, presets, sampleNumber, 0 });
                Assert.That(dropdown.interactable, Is.EqualTo(interactable));
                Assert.That(dropdown.options.Select(option => option.text), Is.EqualTo(presets.Select(preset => preset.DisplayName)));
                Assert.That(caption.GetComponentInChildren<TMP_Text>(true).text, Is.EqualTo(sampleNumber));
                Assert.That(rig.GetComponentInChildren<TextMeshPro>(true).text, Is.EqualTo(sampleNumber));
                Assert.That(outside.texture, Is.InstanceOf<RenderTexture>());
                Assert.That(outside.enabled, Is.True);
                Assert.That(rig.gameObject.activeSelf, Is.False);
                targets[i] = (RenderTexture)outside.texture;
            }

            Assert.That(targets.Distinct().Count(), Is.EqualTo(4));
        }
        finally
        {
            if (setup.Length == 0)
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            else
                EditorSceneManager.RestoreSceneManagerSetup(setup);
        }
    }
}
