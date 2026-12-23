using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Pick = TutorialDraftScenario.Pick;
using Team = TutorialDraftScenario.Team;

[CustomEditor(typeof(TutorialDraftScenario))]
public sealed class TutorialDraftScenarioEditor : Editor
{
    private TutorialDraftScenario Scenario => (TutorialDraftScenario)target;
    private int round;
    private string search = "";
    private string[][] catalog;
    private static readonly string[] Tabs = Enumerable.Range(1, 7).Select(i => i.ToString()).ToArray();

    [MenuItem("Tools/Tutorial/Edit Draft")]
    private static void Open()
    {
        Selection.activeObject = Resources.Load<TutorialDraftScenario>("TutorialDraftScenario");
        EditorGUIUtility.PingObject(Selection.activeObject);
    }

    private void OnEnable()
    {
        catalog = Resources.Load<TextAsset>("outfield_players").text
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Skip(1).Select(line => line.Split(',').Select(field => field.Trim()).ToArray())
            .OrderBy(fields => fields[0]).ToArray();
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var messages = serializedObject.FindProperty("beforeRoll");
        EditorGUILayout.LabelField("Before the first roll", EditorStyles.boldLabel);
        int count = EditorGUILayout.IntSlider("Panels", messages.arraySize, 1, 3);
        if (messages.arraySize != count) messages.arraySize = count;
        for (int i = 0; i < messages.arraySize; i++)
            EditorGUILayout.PropertyField(messages.GetArrayElementAtIndex(i), new GUIContent($"Panel {i + 1}"));
        serializedObject.ApplyModifiedProperties();
        EditorGUILayout.Space();
        try { Scenario.ValidateScenario(); }
        catch (InvalidOperationException error)
        {
            EditorGUILayout.HelpBox(error.Message, MessageType.Error);
            DrawDefaultInspector();
            return;
        }

        var all = Scenario.rounds.SelectMany(r => r.picks).ToArray();
        foreach (var pick in all)
            if (!catalog.Any(row => row[0] == pick.player))
                EditorGUILayout.HelpBox($"Unknown player {pick.player}. Choose a replacement.", MessageType.Error);

        EditorGUILayout.LabelField("Round", EditorStyles.boldLabel);
        round = GUILayout.Toolbar(round, Tabs);
        var picks = Scenario.rounds[round].picks;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Deal • left to right", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
            if (GUILayout.Button("Clear", GUILayout.Width(50))) search = "";
        }
        EditorGUILayout.LabelField("Search by player, country or pack. Used players swap places.", EditorStyles.wordWrappedMiniLabel);
        var options = catalog.Where(row => new[] { row[0], row[1], row.Last() }
            .Any(value => value.IndexOf(search.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)).ToArray();
        var labels = options.Select(row =>
        {
            int used = Array.FindIndex(all, p => p.player == row[0]);
            return $"{row[0]} · {row[1]} · {row.Last()}" + (used < 0 ? "" : $" (round {used / 4 + 1})");
        }).ToArray();
        var dealt = picks.OrderBy(p => p.displayPosition).ToArray();
        for (int i = 0; i < dealt.Length; i++)
        {
            var pick = dealt[i];
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label((i + 1).ToString(), GUILayout.Width(15));
                int index = Array.FindIndex(options, row => row[0] == pick.player);
                var rect = EditorGUILayout.GetControlRect(GUILayout.MinWidth(60));
                if (EditorGUI.DropdownButton(rect, new GUIContent(pick.player), FocusType.Keyboard, EditorStyles.popup))
                {
                    var menu = new GenericMenu();
                    if (options.Length == 0) menu.AddDisabledItem(new GUIContent("No matches"));
                    for (int j = 0; j < options.Length; j++)
                    {
                        string player = options[j][0];
                        menu.AddItem(new GUIContent(labels[j]), j == index,
                            () => Change("Choose draft card", () => ReplacePlayer(all, pick, player)));
                    }
                    menu.DropDown(rect);
                }
                if (Arrow("<", i > 0)) Change("Move dealt card", () => SwapDisplay(pick, dealt[i - 1]));
                if (Arrow(">", i < 3)) Change("Move dealt card", () => SwapDisplay(pick, dealt[i + 1]));
            }
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Pick order", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Moving a pick keeps the deal fixed. Choosing an occupied shirt exchanges assignments. Home picks first.", EditorStyles.wordWrappedMiniLabel);
        var slots = all.OrderBy(p => p.team).ThenBy(p => p.shirt).ToArray();
        var destinations = slots.Select(DestinationLabel).ToArray();
        for (int i = 0; i < picks.Length; i++)
        {
            var pick = picks[i];
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label($"{i + 1}. {pick.player}", EditorStyles.boldLabel);
                    if (Arrow("↑", i > 0 && (round != 0 || i != 1 || pick.team == Team.Home)))
                        Change("Move pick earlier", () => MovePick(picks, i, i - 1));
                    if (Arrow("↓", i < 3 && (round != 0 || i != 0 || picks[1].team == Team.Home)))
                        Change("Move pick later", () => MovePick(picks, i, i + 1));
                }
                int selection = EditorGUILayout.Popup(Array.IndexOf(slots, pick), destinations);
                var other = slots[selection];
                if (pick != other)
                {
                    if ((pick == all[0] && other.team == Team.Away) || (other == all[0] && pick.team == Team.Away))
                        EditorUtility.DisplayDialog("Home picks first", "Choose a home shirt for the first pick.", "OK");
                    else Change("Exchange assignments", () => SwapAssignments(pick, other));
                }
                EditorGUILayout.LabelField("Coaching", EditorStyles.miniLabel);
                string text = EditorGUILayout.TextArea(pick.coaching, EditorStyles.textArea, GUILayout.MinHeight(44));
                if (text != pick.coaching)
                {
                    Undo.RecordObject(target, "Edit coaching");
                    pick.coaching = text;
                    EditorUtility.SetDirty(target);
                }
            }
        }
        EditorGUILayout.HelpBox("Review coaching and swap instructions after changing the lineup.", MessageType.Info);
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("swaps"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("completion"));
        serializedObject.ApplyModifiedProperties();
    }

    private static bool Arrow(string label, bool enabled)
    {
        using (new EditorGUI.DisabledScope(!enabled))
            return GUILayout.Button(label, GUILayout.Width(28));
    }

    private void Change(string action, Action edit)
    {
        Undo.RecordObject(target, action);
        edit();
        EditorUtility.SetDirty(target);
        Repaint();
    }

    // Unity parses a trailing #number as a Shift shortcut in popup menus.
    internal static string DestinationLabel(Pick pick) => $"{pick.team} · Jersey {pick.shirt}";

    internal static void ReplacePlayer(Pick[] all, Pick pick, string player)
    {
        var existing = Array.Find(all, p => p.player == player);
        if (existing != null) existing.player = pick.player;
        pick.player = player;
    }

    internal static void SwapDisplay(Pick a, Pick b) =>
        (a.displayPosition, b.displayPosition) = (b.displayPosition, a.displayPosition);

    internal static void MovePick(Pick[] picks, int a, int b) =>
        (picks[a], picks[b]) = (picks[b], picks[a]);

    internal static void SwapAssignments(Pick a, Pick b)
    {
        (a.team, b.team) = (b.team, a.team);
        (a.shirt, b.shirt) = (b.shirt, a.shirt);
    }
}
