using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Explicit edit-mode authoring. Never runs automatically on reload or Play.</summary>
public static class GameplayAudioEditorTools
{
    public const string LibraryPath = "Assets/Audio/GameplayAudioLibrary.asset";

    public static string AuthorLoadedScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode before authoring audio.");
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        bool room = scene.path == "Assets/Scenes/Room.unity";
        if (!room && scene.path != "Assets/Scenes/MainMenu.unity") throw new InvalidOperationException("Only Room or MainMenu is supported.");
        if (UnityEngine.Object.FindAnyObjectByType<GameplayAudioDirector>() != null) throw new InvalidOperationException("Audio rig already exists; inspect before changing it.");
        var canvas = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include)
            .FirstOrDefault(c => c.isRootCanvas && c.name == (room ? "MainCanvas" : "MainMenuCanvas"));
        if (canvas == null) throw new InvalidOperationException("Expected scene Canvas was not found.");
        var pause = room ? UnityEngine.Object.FindAnyObjectByType<PauseMenuManager>() : null;
        Transform parent = room ? pause?.editSettingsPanel?.transform.Find("MenuCard_PauseSettings/WhiteBkg/ButtonsPanel") : canvas.transform;
        if (parent == null) throw new InvalidOperationException("Game Settings content was not found.");

        var library = AssetDatabase.LoadAssetAtPath<GameplayAudioLibrary>(LibraryPath);
        if (library == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Audio")) AssetDatabase.CreateFolder("Assets", "Audio");
            library = ScriptableObject.CreateInstance<GameplayAudioLibrary>();
            library.pools = Enum.GetValues(typeof(GameplayAudioPool)).Cast<GameplayAudioPool>()
                .Select(kind => new GameplayAudioLibrary.Pool { kind = kind }).ToArray();
            AssetDatabase.CreateAsset(library, LibraryPath);
        }

        var root = new GameObject("GameplayAudio");
        Undo.RegisterCreatedObjectUndo(root, "Author gameplay audio");
        var director = root.AddComponent<GameplayAudioDirector>();
        director.library = library;
        director.stadiumActive = room;
        director.homeChatter = Source(root.transform, "HomeChatter");
        director.awayChatter = Source(root.transform, "AwayChatter");
        director.homeChatterNext = Source(root.transform, "HomeChatterNext");
        director.awayChatterNext = Source(root.transform, "AwayChatterNext");
        director.homeChant = Source(root.transform, "HomeChant");
        director.awayChant = Source(root.transform, "AwayChant");
        director.homeReaction = Source(root.transform, "HomeReaction");
        director.awayReaction = Source(root.transform, "AwayReaction");
        director.whistle = Source(root.transform, "Whistle");
        director.gameEffects = Source(root.transform, "GameEffects");
        director.music = Source(root.transform, "Music");

        var panel = Rect("AudioSettings", parent, new Vector2(390, 310));
        Undo.RegisterCreatedObjectUndo(panel.gameObject, "Author audio settings");
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1f, 0.5f);
        panel.anchoredPosition = new Vector2(-24f, 0f);
        var background = panel.gameObject.AddComponent<UnityEngine.UI.Image>();
        background.color = new Color(0.04f, 0.09f, 0.13f, 0.98f);
        var view = panel.gameObject.AddComponent<GameplayAudioSettingsView>();
        ConfigureSliders(view, room, director, pause);
        foreach (var selectable in parent.GetComponentsInChildren<UnityEngine.UI.Selectable>(true))
        {
            if (selectable.GetComponent<GameplayAudioHoverFeedback>() != null) continue;
            var hover = Undo.AddComponent<GameplayAudioHoverFeedback>(selectable.gameObject);
            hover.director = director;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        return scene.path + ": audio rig and three local controls authored; scene requires save_all.";
    }

    /// <summary>Explicit migration: preserve the Main Menu root placement chosen by the designer.</summary>
    public static string UpdateLoadedSettings()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Requires edit mode.");
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        bool room = scene.path == "Assets/Scenes/Room.unity";
        if (!room && scene.path != "Assets/Scenes/MainMenu.unity") throw new InvalidOperationException("Only Room or MainMenu is supported.");
        var view = UnityEngine.Object.FindAnyObjectByType<GameplayAudioSettingsView>(FindObjectsInactive.Include);
        var director = UnityEngine.Object.FindAnyObjectByType<GameplayAudioDirector>();
        var pause = room ? UnityEngine.Object.FindAnyObjectByType<PauseMenuManager>(FindObjectsInactive.Include) : null;
        if (view == null || director == null) throw new InvalidOperationException("Inspect the existing audio rig first.");
        ConfigureSliders(view, room, director, pause);
        EditorSceneManager.MarkSceneDirty(scene);
        return scene.path + ": audio sliders configured; save through Editor.";
    }

    private static void ConfigureSliders(GameplayAudioSettingsView view, bool room, GameplayAudioDirector director, PauseMenuManager pause)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/Buttons/SliderButton.prefab");
        if (prefab == null) throw new InvalidOperationException("The Game Setup slider prefab is missing.");

        var panel = (RectTransform)view.transform;
        Undo.RecordObject(panel, "Fit audio sliders");
        Undo.RecordObject(view, "Bind audio sliders");
        foreach (Transform child in panel.Cast<Transform>().ToArray()) Undo.DestroyObjectImmediate(child.gameObject);

        if (room)
        {
            Transform content = pause.editSettingsPanel.transform.Find("MenuCard_PauseSettings/WhiteBkg/ButtonsPanel");
            if (panel.parent != content) Undo.SetTransformParent(panel, content, "Move audio into Match Settings");
            LayoutRoomSettings(content, panel);
        }
        else
        {
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 510);
            var title = Label("Title", panel, "AUDIO MIXER", Vector2.zero, new Vector2(478, 34));
            Place(title.rectTransform, new Vector2(0, -12), new Vector2(478, 34));
            title.fontSize = 23;
            title.alignment = TextAlignmentOptions.MidlineLeft;
        }

        var categories = new[] { GameplayAudioCategory.Game, GameplayAudioCategory.Music, GameplayAudioCategory.Stadium };
        string[] labels = { "Game Volume", "Menu Volume", "Stadium Volume" };
        view.rows = new GameplayAudioSettingsView.Row[categories.Length];
        Color ink = room ? new Color32(30, 69, 89, 255) : Color.white;
        for (int i = 0; i < categories.Length; i++)
        {
            GameplayAudioCategory category = categories[i];
            var row = (GameObject)PrefabUtility.InstantiatePrefab(prefab, panel);
            Undo.RegisterCreatedObjectUndo(row, "Author volume slider");
            PrefabUtility.UnpackPrefabInstance(row, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            row.name = category + "AudioRow";
            Place((RectTransform)row.transform, new Vector2(0, room ? -i * 63 : -61 - i * 76),
                new Vector2(room ? 936 : 478, 62));
            row.GetComponent<HorizontalLayoutGroup>().enabled = false;

            var label = row.transform.Find("Label").GetComponent<TMP_Text>();
            label.text = labels[i];
            label.color = ink;
            label.fontSize = room ? 30 : 24;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            Place(label.rectTransform, new Vector2(room ? -310 : -145, 0), new Vector2(room ? 310 : 188, 62));

            var box = (RectTransform)row.transform.Find("SliderBox");
            float width = room ? 600 : 274;
            Place(box, new Vector2(room ? 168 : 102, 0), new Vector2(width, 62));
            var slider = box.GetComponentInChildren<Slider>();
            var sliderRect = (RectTransform)slider.transform;
            sliderRect.sizeDelta = new Vector2(width - 62, sliderRect.sizeDelta.y);
            slider.minValue = 0;
            slider.maxValue = GameplayAudioPreferences.MaximumLevel;
            slider.wholeNumbers = true;
            slider.SetValueWithoutNotify(GameplayAudioPreferences.DefaultLevel);

            var value = box.Find("SliderText").GetComponent<TMP_Text>();
            value.GetComponent<ContentSizeFitter>().enabled = false;
            value.rectTransform.sizeDelta = new Vector2(50, 0);
            value.color = ink;
            value.fontSize = room ? 30 : 24;
            value.alignment = TextAlignmentOptions.MidlineRight;
            value.raycastTarget = false;
            value.text = GameplayAudioPreferences.DefaultLevel.ToString();
            Undo.AddComponent<GameplayAudioHoverFeedback>(slider.gameObject).director = director;
            view.rows[i] = new GameplayAudioSettingsView.Row { category = category, slider = slider, valueText = value };
        }

        EditorUtility.SetDirty(view);
    }

    private static void LayoutRoomSettings(Transform content, RectTransform audio)
    {
        float y = 0;
        foreach (string field in new[] { "Tiebreaker", "PlayerAssistance", "Weather", "FixtureLighting",
                     "BallColor", "HomeKit", "AwayKit", "HomeGKKit", "AwayGKKit" })
        {
            var row = (RectTransform)content.Find("Edit" + field + "DropdownRow");
            MoveRow(row, y);
            y -= 63;
        }

        Place(audio, new Vector2(0, y - 7), new Vector2(936, 188));
        var background = audio.GetComponent<Image>();
        if (background != null)
        {
            Undo.RecordObject(background, "Hide Room audio group background");
            background.enabled = false;
        }
        MoveRow((RectTransform)content.Find("DisplaySettings"), y - 203);
    }

    private static void MoveRow(RectTransform row, float y)
    {
        Undo.RecordObject(row, "Tighten Match Settings spacing");
        row.anchoredPosition = new Vector2(row.anchoredPosition.x, y);
        PrefabUtility.RecordPrefabInstancePropertyModifications(row);
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
    }

    private static AudioSource Source(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        return source;
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.gameObject.layer = parent.gameObject.layer;
        rect.sizeDelta = size;
        return rect;
    }

    private static TextMeshProUGUI Label(string name, Transform parent, string text, Vector2 position, Vector2 size)
    {
        var rect = Rect(name, parent, size);
        rect.anchoredPosition = position;
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = TMP_Settings.defaultFontAsset;
        label.fontSize = 21;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.text = text;
        label.raycastTarget = false;
        return label;
    }
}
