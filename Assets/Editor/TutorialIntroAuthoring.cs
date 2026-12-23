using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class TutorialIntroAuthoring
{
    [MenuItem("Tools/Tutorial/Add introduction to MainMenu")]
    public static void Install()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.name != "MainMenu" || Object.FindAnyObjectByType<TutorialIntro>(FindObjectsInactive.Include))
            throw new System.InvalidOperationException("Open MainMenu without an existing tutorial first.");
        var manager = new SerializedObject(Object.FindAnyObjectByType<MainMenuManager>());
        var menu = (GameObject)manager.FindProperty("mainMenuOptions").objectReferenceValue;
        var intro = Build(GameObject.Find("MainMenuCanvas").transform, menu);
        Undo.RegisterCreatedObjectUndo(intro.gameObject, "Add tutorial");
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
    }

    public static TutorialIntro Build(Transform canvas, GameObject menu)
    {
        var root = Box(canvas, "Tutorial", 0, 0, 0, 0);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        var intro = root.gameObject.AddComponent<TutorialIntro>();
        intro.menu = menu;
        intro.tutorial = Control(root, "Tutorial", 244, 194);
        var launcher = (RectTransform)intro.tutorial.transform;
        launcher.anchorMin = launcher.anchorMax = Vector2.zero;
        launcher.localScale = Vector3.one * .78f;
        var shade = Box(root, "Backdrop", 0, 0, 0, 0);
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = Vector2.one;
        shade.gameObject.AddComponent<Image>().color = new Color32(0, 0, 0, 130);
        intro.backdrop = shade.gameObject;
        var panel = Box(root, "Introduction", 0, 0, 0, 0);
        panel.anchorMin = Vector2.one * .125f;
        panel.anchorMax = Vector2.one * .875f;
        panel.gameObject.AddComponent<Image>().color = new Color32(12, 31, 48, 255);
        intro.panel = panel.gameObject;
        intro.content = Box(panel, "Content", 0, 0, 2480, 1340);
        var area = Box(intro.content, "Cards", -760, 0, 864, 1296);
        AddPhotos(intro);
        intro.fruin = Card<PlayerCard>(area, "Cards/PlayerCard");
        intro.mikhailov = Card<GoalkeeperCard>(area, "Cards/GKPlayerCard");
        intro.bakker = Card<RefereePreviewCard>(area, "RoomPresentation/RefereeCard");
        intro.heading = Label(intro.content, "Heading", 530, 405, 1320, 230, 92);
        intro.body = Label(intro.content, "Explanation", 530, 0, 1320, 550, 62);
        intro.next = Control(intro.content, "Next", 830, -510);
        intro.startDraft = Control(intro.content, "Start Draft", 830, -510);
        intro.back = Control(intro.content, "Back", 205, -510);
        intro.exit = Control(panel, "X", -86, -86);
        var close = (RectTransform)intro.exit.transform;
        close.anchorMin = close.anchorMax = Vector2.one;
        close.sizeDelta = new Vector2(114, 114);
        intro.exit.GetComponentInChildren<TMP_Text>().rectTransform.sizeDelta = close.sizeDelta;
        intro.highlight = Box(area, "Highlight", 0, 255, 688, 120);
        foreach (var side in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
        {
            var edge = Box(intro.highlight, "Edge", 0, 0, Mathf.Abs(side.x) * 7, Mathf.Abs(side.y) * 7);
            edge.anchorMin = Vector2.Max(side, Vector2.zero);
            edge.anchorMax = Vector2.one + Vector2.Min(side, Vector2.zero);
            var image = edge.gameObject.AddComponent<Image>();
            image.color = Color.yellow;
            image.raycastTarget = false;
        }
        var referee = new SerializedObject(intro.bakker);
        intro.leniency = (TMP_Text)referee.FindProperty("leniencyValue").objectReferenceValue;
        var sample = menu.GetComponentInChildren<TMP_Text>(true);
        var font = sample != null ? sample.font : TMP_Settings.defaultFontAsset;
        intro.tutorial.GetComponentInChildren<TMP_Text>().font = font;
        intro.backdrop.SetActive(false);
        intro.highlight.gameObject.SetActive(false);
        foreach (var label in panel.GetComponentsInChildren<TMP_Text>(true))
            if (!label.transform.IsChildOf(area)) label.font = font;
        intro.startDraft.gameObject.SetActive(false);
        intro.panel.SetActive(false);
        return intro;
    }

    public static void AddPhotos(TutorialIntro intro)
    {
        var area = Box(intro.content, "Pitch photos", -670, 0, 1110, 1296);
        intro.pitch = Photo(area, "The pitch");
        intro.zonesOfInfluence = Photo(area, "Zones of influence");
        intro.finalThirds = Photo(area, "Final thirds");
        intro.pitch.texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Photos/Pitch.png");
        intro.zonesOfInfluence.texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Photos/ZOI.png");
        intro.finalThirds.texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Photos/F3.png");
        intro.pitch.rectTransform.anchoredPosition = new Vector2(-95, 0);
        if (intro.pitch.texture)
            intro.pitch.rectTransform.sizeDelta = new Vector2(area.rect.width,
                area.rect.width * intro.pitch.texture.height / intro.pitch.texture.width);
    }

    private static RawImage Photo(Transform area, string name)
    {
        var image = Box(area, name, 0, 0, 1110, 740).gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.gameObject.SetActive(false);
        return image;
    }

    private static T Card<T>(Transform parent, string path) where T : Component
    {
        var card = (GameObject)PrefabUtility.InstantiatePrefab(Resources.Load<GameObject>("UI/" + path), parent);
        var rect = (RectTransform)card.transform;
        rect.anchorMin = rect.anchorMax = Vector2.one * .5f;
        rect.anchoredPosition = Vector2.zero;
        rect.localScale = Vector3.one * 2;
        PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
        card.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(card);
        return card.GetComponent<T>();
    }

    private static RectTransform Box(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
        return rect;
    }

    private static TMP_Text Label(Transform parent, string name, float x, float y, float width, float height, float size)
    {
        var label = Box(parent, name, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }

    private static Button Control(Transform parent, string name, float x, float y)
    {
        var rect = Box(parent, name, x, y, 520, 145);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = new Color32(25, 110, 97, 255);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        Label(rect, "Label", 0, 0, 500, 140, 62).text = name;
        return button;
    }
}
