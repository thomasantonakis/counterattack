using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(MatchEventBannerController))]
public sealed class MatchEventBannerInspector : Editor
{
    public override void OnInspectorGUI()
    {
        var panel = (MatchEventBannerController)target;
        serializedObject.Update();
        EditorGUILayout.LabelField("Illustration preview", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("previewEvent"));
        serializedObject.ApplyModifiedProperties();
        bool playing = Application.isPlaying;
        using (new EditorGUI.DisabledScope(!panel.illustration || !panel.isActiveAndEnabled))
        {
            if (GUILayout.Button(playing ? "Play selected event" : "Show selected event"))
                panel.PreviewSelectedEvent();
            if (playing)
            {
                if (GUILayout.Button("Play all 14 events")) panel.PreviewEvents();
            }
            else
            {
                if (GUILayout.Button("Hide preview")) panel.Clear();
                EditorGUILayout.HelpBox("Use Play Mode to see the slide animation or play all events.", MessageType.Info);
            }
        }
        EditorGUILayout.Space();
        serializedObject.Update();
        DrawPropertiesExcluding(serializedObject, "m_Script", "previewEvent");
        serializedObject.ApplyModifiedProperties();
    }
}
