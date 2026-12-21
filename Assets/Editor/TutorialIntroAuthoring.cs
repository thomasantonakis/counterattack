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
        Undo.RegisterCreatedObjectUndo(intro.tutorial.gameObject, "Add tutorial button");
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
        var about = menu.transform.Find("AboutButton");
        if (about != null)
        {
            intro.tutorial = Object.Instantiate(about.GetComponent<Button>(), menu.transform);
            intro.tutorial.name = "TutorialButton";
            intro.tutorial.transform.SetSiblingIndex(4);
            intro.tutorial.onClick = new Button.ButtonClickedEvent();
            intro.tutorial.GetComponentInChildren<TMP_Text>().text = "Tutorial";
        }
        else
        {
            intro.tutorial = Control(menu.transform, "Tutorial", 0, 0);
        }
        var panel = Box(root, "Introduction", 0, 0, 0, 0);
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.gameObject.AddComponent<Image>().color = new Color32(12, 31, 48, 255);
        intro.panel = panel.gameObject;
        var area = Box(panel, "Cards", -760, 0, 864, 1296);
        intro.fruin = Card<PlayerCard>(area, "Cards/PlayerCard");
        intro.mikhailov = Card<GoalkeeperCard>(area, "Cards/GKPlayerCard");
        intro.bakker = Card<RefereePreviewCard>(area, "RoomPresentation/RefereeCard");
        intro.heading = Label(panel, "Heading", 530, 405, 1320, 230, 92);
        intro.body = Label(panel, "Explanation", 530, 0, 1320, 550, 62);
        intro.next = Control(panel, "Next", 830, -510);
        intro.startDraft = Control(panel, "Start Draft", 830, -510);
        intro.exit = Control(panel, "Exit", 205, -510);
        intro.highlight = Box(panel, "Highlight", 0, 0, 80, 80);
        foreach (var side in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
        {
            var edge = Box(intro.highlight, "Edge", 0, 0, Mathf.Abs(side.x) * 4, Mathf.Abs(side.y) * 4);
            edge.anchorMin = Vector2.Max(side, Vector2.zero);
            edge.anchorMax = Vector2.one + Vector2.Min(side, Vector2.zero);
            var image = edge.gameObject.AddComponent<Image>();
            image.color = Color.yellow;
            image.raycastTarget = false;
        }
        var player = intro.fruin;
        var keeper = intro.mikhailov;
        var referee = new SerializedObject(intro.bakker);
        var leniency = (TMP_Text)referee.FindProperty("leniencyValue").objectReferenceValue;
        intro.lessons = new[]
        {
            Step("Fruin • Pace", "Count the hexes Fruin can move in a normal move. His pace of 4 gives him four steps.", player.paceValueText),
            Step("Dribbling", "When a defender tackles, Fruin uses dribbling to keep the ball.", player.dribblingValueText),
            Step("Heading", "Fruin has 6 for heading. Aim a high pass at him to make the most of his strength in the air.", player.headingValueText),
            Step("High pass", "This rating helps Fruin deliver an accurate ball over defenders.", player.highPassValueText),
            Step("Resilience", "A high rating helps Fruin avoid injury after a foul.", player.resilienceValueText),
            Step("Shooting", "Fruin adds shooting to his roll when he shoots at goal.", player.shootingValueText),
            Step("Tackling", "With only 1 for tackling, Fruin is a poor choice to win the ball back.", player.tacklingValueText),
            Step("Mikhailov • Aerial", "The goalkeeper uses aerial ability to compete for high balls.", keeper.aerialValueText),
            Step("Dribbling", "Mikhailov has only 1 for dribbling. Pass before a forward can challenge him.", keeper.dribblingValueText),
            Step("Pace", "Pace determines how far Mikhailov can move in a normal move.", keeper.paceValueText),
            Step("Resilience", "Resilience helps the keeper withstand fouls.", keeper.resilienceValueText),
            Step("Saving", "Mikhailov uses saving to stop shots. A rating of 6 makes him a strong shot stopper.", keeper.savingValueText),
            Step("Handling", "After a save, handling helps the keeper hold the ball and prevent a rebound.", keeper.handlingValueText),
            Step("High pass", "Mikhailov can send the ball over the press to a teammate upfield.", keeper.highPassValueText),
            Step("Bakker • Leniency", "Bakker is the referee. His leniency of 4 affects whether a foul earns a booking.", leniency),
            Step("The pitch", "Each hex is one space. Count adjacent hexes to measure movement and look for clear paths between teammates."),
            Step("Zones of influence", "A defender threatens the six surrounding hexes. A ground pass through one of them risks interception."),
            Step("Final thirds", "The areas nearest each goal are the final thirds. When final-third movement is offered, reposition players there to cover a run or create space. Now choose your squad.")
        };
        var font = intro.tutorial.GetComponentInChildren<TMP_Text>().font;
        foreach (var label in panel.GetComponentsInChildren<TMP_Text>(true))
            if (!label.transform.IsChildOf(area)) label.font = font;
        intro.startDraft.gameObject.SetActive(false);
        intro.panel.SetActive(false);
        return intro;
    }

    private static TutorialIntro.Lesson Step(string title, string explanation, TMP_Text target = null)
    {
        return new TutorialIntro.Lesson { title = title, explanation = explanation, target = target?.rectTransform };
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
