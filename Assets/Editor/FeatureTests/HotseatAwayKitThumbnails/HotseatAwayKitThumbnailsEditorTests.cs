using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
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

        bool previousEnforcement = OfflineContentAccess.Enabled;
        var ownership = EntitlementManager.Instance;
        var mock = ownership.DevelopmentProvider;
        const string kitDlc = "kits_expansion";
        bool previousGrant = mock.IsSelected(kitDlc);
        bool previousUnavailable = mock.SimulateUnavailable;
        var previousStatus = ownership.Status;
        TMP_Dropdown dropdown = null;
        CreateNewGameManager manager = null;
        EventSystem registeredEventSystem = null;
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CreateNewGameScene.unity");
            OfflineContentAccess.Enabled = false;
            manager = Object.FindAnyObjectByType<CreateNewGameManager>();
            dropdown = manager.awayKitDropdown;
            var view = dropdown.GetComponent<KitDropdownPreview>();
            var previewUpdate = typeof(KitDropdownPreview).GetMethod("LateUpdate", InstancePrivate);
            var captionThumbnail = dropdown.transform.Find("Kit Thumbnail");
            var caption = captionThumbnail.GetComponentInChildren<RawImage>();
            var captionNumber = captionThumbnail.GetComponentInChildren<TMP_Text>();
            var captionStatus = dropdown.transform.Find("Kit Caption Status").GetComponent<TMP_Text>();
            var catalog = TokenKitCatalog.GetAllPresets();
            var presets = catalog.Where(kit => kit.EntitlementId == EntitlementManager.BaseGame).Take(4)
                .Append(catalog.First(kit => kit.EntitlementId == kitDlc)).ToArray();
            var managerType = typeof(CreateNewGameManager);
            managerType.GetField("availableKitPresets", InstancePrivate).SetValue(manager, presets);
            ApplicationManager.EnsureInstanceExists();
            ApplicationManager.Instance.SetSelectedRoomGameMode(ApplicationManager.HotSeatGameMode);

            var configureLayout = managerType.GetMethod("ConfigureKitDropdownPreviewLayout", InstancePrivate);
            configureLayout.Invoke(manager, null);
            var populate = managerType.GetMethod("PopulateKitDropdown", InstancePrivate);
            populate.Invoke(manager, new object[] { dropdown, presets[1].Id });
            Canvas.ForceUpdateCanvases();
            Assert.That(dropdown.captionText.enabled, Is.False);
            Assert.That(dropdown.captionText.text, Is.EqualTo(presets[1].DisplayName));
            Assert.That(captionNumber.text, Is.EqualTo("10"));
            Assert.That(caption.texture, Is.SameAs(TokenFacePreviewUtility.GetOrCreateFaceTexture(presets[1].Style, 64)));
            VerifyScaledPreview(manager, caption, captionNumber, presets[1],
                ((RectTransform)dropdown.transform).rect.height, expectedScale: 1f);

            managerType.GetMethod("SetKitDropdownSelectionWithoutNotify", InstancePrivate)
                .Invoke(manager, new object[] { dropdown, presets[3].Id });
            previewUpdate.Invoke(view, null);
            Assert.That(caption.texture, Is.SameAs(TokenFacePreviewUtility.GetOrCreateFaceTexture(presets[3].Style, 64)));

            managerType.GetMethod("ConfigureKitDropdownNavigation", InstancePrivate)
                .Invoke(manager, new object[] { dropdown });

            // Edit Mode does not run TMP's Start, which initializes the popup tween.
            typeof(TMP_Dropdown).GetMethod("Start", InstancePrivate).Invoke(dropdown, null);
            dropdown.Show();
            managerType.GetMethod("MaintainKitDropdownPopupHeight", InstancePrivate, null, new[] { typeof(TMP_Dropdown) }, null)
                .Invoke(manager, new object[] { dropdown });
            previewUpdate.Invoke(view, null);
            Canvas.ForceUpdateCanvases();
            var content = dropdown.transform.Find("Dropdown List/Viewport/Content");
            Assert.That(content, Is.Not.Null);
            Assert.That(content.childCount, Is.EqualTo(presets.Length + 1));
            var homeItem = (RectTransform)manager.homeKitDropdown.template.Find("Viewport/Content/Item");
            Assert.That(dropdown.template.rect.height, Is.EqualTo(manager.homeKitDropdown.template.rect.height));
            for (int i = 0; i < presets.Length; i++)
            {
                var row = content.GetChild(i + 1);
                var thumbnail = row.Find("Kit Thumbnail");
                var label = row.Find("Item Label").GetComponent<TMP_Text>();
                Assert.That(label.enabled, Is.False);
                Assert.That(label.text, Is.EqualTo(presets[i].DisplayName));
                var rowHeight = ((RectTransform)row).rect.height;
                Assert.That(rowHeight, Is.EqualTo(homeItem.rect.height));
                VerifyScaledPreview(manager, thumbnail.GetComponentInChildren<RawImage>(),
                    thumbnail.GetComponentInChildren<TMP_Text>(), presets[i], rowHeight,
                    expectedScale: homeItem.Find("Kit Thumbnail").localScale.y);
            }

            var option = (RectTransform)content.GetChild(2);
            var hitArea = option.GetComponent<Image>();
            Assert.That(hitArea, Is.Not.Null);
            Assert.That(hitArea.raycastTarget && hitArea.isActiveAndEnabled, Is.True);
            Assert.That(hitArea.color.a, Is.Zero);
            var thumbnailRect = (RectTransform)option.Find("Kit Thumbnail");
            Assert.That(hitArea.rectTransform.rect.Contains(option.InverseTransformPoint(
                thumbnailRect.TransformPoint(thumbnailRect.rect.center))), Is.True);
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hitArea.gameObject),
                Is.SameAs(option.gameObject), "The option's Toggle must handle clicks on the full row.");

            // Register the scene's event system for TMP's pointer handler in Edit Mode.
            if (EventSystem.current == null)
            {
                registeredEventSystem = Object.FindAnyObjectByType<EventSystem>();
                Assert.That(registeredEventSystem, Is.Not.Null);
                typeof(EventSystem).GetMethod("OnEnable", InstancePrivate).Invoke(registeredEventSystem, null);
            }

            var rowRect = hitArea.rectTransform.rect;
            var farEdge = hitArea.rectTransform.TransformPoint(new Vector2(rowRect.xMax - 4f, rowRect.center.y));
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, farEdge)
            };
            Assert.That(RectTransformUtility.RectangleContainsScreenPoint(hitArea.rectTransform, pointer.position));
            int selectedBeforeHover = dropdown.value;
            ExecuteEvents.Execute(hitArea.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.That(hitArea.color.a, Is.GreaterThan(0f), "Hovering the far edge must highlight the full row image.");
            Assert.That(dropdown.value, Is.EqualTo(selectedBeforeHover));
            ExecuteEvents.Execute(hitArea.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Assert.That(hitArea.color.a, Is.Zero);

            manager.includeTabletopiaToggle.SetIsOnWithoutNotify(true);
            manager.includeTabletopiaGKToggle.SetIsOnWithoutNotify(true);
            managerType.GetMethod("BindOfflineEntitlements", InstancePrivate).Invoke(manager, null);
            mock.SimulateUnavailable = false;
            mock.SetOwned(kitDlc, false);
            ownership.RefreshEntitlementsAsync().GetAwaiter().GetResult();
            OfflineContentAccess.Enabled = true;
            var lockedLabel = content.GetChild(presets.Length).Find("Kit Item Status").GetComponent<TMP_Text>();
            AssertStatusSprite(lockedLabel, "Locked");
            Assert.That(content.GetChild(1).Find("Item Label").GetComponent<TMP_Text>().enabled, Is.False);
            managerType.GetMethod("SetKitDropdownSelectionWithoutNotify", InstancePrivate)
                .Invoke(manager, new object[] { dropdown, presets.Last().Id });
            previewUpdate.Invoke(view, null);
            AssertStatusSprite(captionStatus, "Locked");
            mock.SimulateUnavailable = true;
            ownership.RefreshEntitlementsAsync().GetAwaiter().GetResult();
            AssertStatusSprite(lockedLabel, "Unavailable");
            AssertStatusSprite(captionStatus, "Unavailable");
            mock.SetOwned(kitDlc, true);
            mock.SimulateUnavailable = false;
            ownership.RefreshEntitlementsAsync().GetAwaiter().GetResult();
            Assert.That(lockedLabel.text, Is.Empty);
            Assert.That(captionStatus.text, Is.Empty);
            Assert.That(dropdown.captionText.enabled, Is.False);
        }
        finally
        {
            if (registeredEventSystem != null)
                typeof(EventSystem).GetMethod("OnDisable", InstancePrivate).Invoke(registeredEventSystem, null);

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

            if (manager != null)
                typeof(CreateNewGameManager).GetMethod("OnDestroy", InstancePrivate).Invoke(manager, null);
            OfflineContentAccess.Enabled = previousEnforcement;
            mock.SetOwned(kitDlc, previousGrant);
            mock.SimulateUnavailable = previousUnavailable;
            if (previousStatus == EntitlementAvailability.Ready || previousStatus == EntitlementAvailability.Unavailable)
                ownership.RefreshEntitlementsAsync().GetAwaiter().GetResult();
            else
                mock.ResetInitialization();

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
    [TestCase(ApplicationManager.SinglePlayerGameMode)]
    [TestCase(ApplicationManager.OnlineGameMode)]
    public void AwayOutfielderKeepsCompactPreviewsInOtherModes(string mode)
    {
        string previousScene = SceneManager.GetActiveScene().path;
        Assert.That(SceneManager.GetActiveScene().isDirty, Is.False);
        var previousApp = ApplicationManager.Instance;
        string previousMode = previousApp != null ? previousApp.SelectedRoomGameMode : null;

        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CreateNewGameScene.unity");
            var manager = Object.FindAnyObjectByType<CreateNewGameManager>();
            ApplicationManager.EnsureInstanceExists();
            ApplicationManager.Instance.SetSelectedRoomGameMode(mode);
            typeof(CreateNewGameManager).GetMethod("ConfigureKitDropdownPreviewLayout", InstancePrivate)
                .Invoke(manager, null);
            Canvas.ForceUpdateCanvases();

            var dropdown = manager.awayKitDropdown;
            var row = (RectTransform)dropdown.template.Find("Viewport/Content/Item");
            Assert.That(((RectTransform)dropdown.transform).rect.height, Is.EqualTo(84f));
            Assert.That(row.rect.height, Is.EqualTo(64f));
            Assert.That(dropdown.template.rect.height, Is.EqualTo(512f));
            Assert.That(dropdown.transform.Find("Kit Thumbnail").localScale.y, Is.EqualTo(0.5f));
            Assert.That(row.Find("Kit Thumbnail").localScale.y, Is.EqualTo(0.46875f));
            Assert.That(dropdown.captionText.enabled, Is.False);
            Assert.That(dropdown.itemText.enabled, Is.False);
        }
        finally
        {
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

    [Test]
    public void OutsidePreviewRendersRoomTokenBodyForSelectedHotseatKit()
    {
        string previousScene = SceneManager.GetActiveScene().path;
        Assert.That(SceneManager.GetActiveScene().isDirty, Is.False);
        var previousApp = ApplicationManager.Instance;
        string previousMode = previousApp != null ? previousApp.SelectedRoomGameMode : null;

        var preset = new TokenKitPreset("preview-red-body", "Preview red body",
            TokenStyleDefinition.Plain(Color.red, Color.green, Color.white, Color.white));
        var nextPreset = new TokenKitPreset("preview-blue-body", "Preview blue body",
            TokenStyleDefinition.Plain(Color.blue, Color.green, Color.white, Color.white));
        var update = typeof(CreateNewGameManager).GetMethod("UpdateAwayKitPreview", InstancePrivate);
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CreateNewGameScene.unity");
            var manager = Object.FindAnyObjectByType<CreateNewGameManager>();
            var preview = Object.FindAnyObjectByType<KitTokenPreview>();
            var visuals = preview.GetComponentInChildren<PlayerTokenVisuals>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/BlueKitPrefab.prefab");
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(visuals.gameObject), Is.EqualTo(prefab));
            Assert.That(visuals.transform.localScale, Is.EqualTo(prefab.transform.localScale));
            var camera = preview.GetComponentInChildren<Camera>();
            Assert.That(camera.transform.localEulerAngles.x, Is.EqualTo(45f).Within(0.01f));
            Assert.That(camera.orthographic, Is.True);
            Assert.That(camera.orthographicSize, Is.EqualTo(0.39f).Within(0.001f));

            ApplicationManager.EnsureInstanceExists();
            ApplicationManager.Instance.SetSelectedRoomGameMode(ApplicationManager.HotSeatGameMode);
            update.Invoke(manager, new object[] { preset });
            Assert.That(manager.awayKitPreviewImage.texture, Is.InstanceOf<RenderTexture>());
            Assert.That(manager.awayKitPreviewNumberText.enabled, Is.False);
            var target = (RenderTexture)manager.awayKitPreviewImage.texture;
            Assert.That(ReadPreviewPixel(target, 0, 0).a, Is.EqualTo(0f));
            var red = ReadPreviewPixel(target, target.width / 2, target.height / 7);
            Assert.That(red.a, Is.EqualTo(1f));
            Assert.That(red.r, Is.GreaterThan(red.b + 0.1f));

            update.Invoke(manager, new object[] { nextPreset });
            Assert.That(manager.awayKitPreviewImage.texture, Is.SameAs(target));
            var blue = ReadPreviewPixel(target, target.width / 2, target.height / 7);
            Assert.That(blue.a, Is.EqualTo(1f));
            Assert.That(blue.b, Is.GreaterThan(blue.r + 0.1f));

            ApplicationManager.Instance.SetSelectedRoomGameMode(ApplicationManager.SinglePlayerGameMode);
            update.Invoke(manager, new object[] { nextPreset });
            Assert.That(manager.awayKitPreviewImage.texture, Is.InstanceOf<Texture2D>());
            Assert.That(manager.awayKitPreviewNumberText.enabled, Is.True);
        }
        finally
        {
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

    private static Color ReadPreviewPixel(RenderTexture target, int x, int y)
    {
        var previous = RenderTexture.active;
        var sample = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        try
        {
            RenderTexture.active = target;
            sample.ReadPixels(new Rect(x, y, 1, 1), 0, 0);
            return sample.GetPixel(0, 0);
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(sample);
        }
    }

    private static void AssertStatusSprite(TMP_Text label, string expected)
    {
        Assert.That(label.enabled, Is.True);
        label.ForceMeshUpdate(true, true);
        var characters = label.textInfo.characterInfo.Take(label.textInfo.characterCount);
        Assert.That(characters.Where(character => character.isVisible).Select(character => character.textElement)
            .OfType<TMP_SpriteCharacter>().Select(sprite => sprite.name), Is.EqualTo(new[] { expected }));
    }

    private static void VerifyScaledPreview(CreateNewGameManager manager, RawImage face, TMP_Text number,
        TokenKitPreset preset, float availableHeight, float expectedScale)
    {
        typeof(CreateNewGameManager).GetMethod("UpdateKitPreview", InstancePrivate)
            .Invoke(manager, new object[] { manager.awayKitPreviewImage, manager.awayKitPreviewNumberText, preset, "10" });
        Canvas.ForceUpdateCanvases();
        var thumbnail = (RectTransform)face.transform.parent;
        Assert.That(face.rectTransform.rect.size, Is.EqualTo(manager.awayKitPreviewImage.rectTransform.rect.size));
        Assert.That(thumbnail.localScale.x, Is.EqualTo(thumbnail.localScale.y));
        Assert.That(thumbnail.localScale.y, Is.EqualTo(expectedScale));
        Assert.That(face.rectTransform.rect.height * thumbnail.localScale.y, Is.LessThanOrEqualTo(availableHeight));
        Assert.That(number.transform.parent, Is.SameAs(thumbnail));
        Assert.That(number.text, Is.EqualTo("10"));
        Assert.That(number.fontSize, Is.EqualTo(manager.awayKitPreviewNumberText.fontSize));
        Assert.That(number.rectTransform.anchoredPosition, Is.EqualTo(manager.awayKitPreviewNumberText.rectTransform.anchoredPosition));
        Assert.That(face.texture, Is.SameAs(TokenFacePreviewUtility.GetOrCreateFaceTexture(preset.Style, 64)));
    }
}
