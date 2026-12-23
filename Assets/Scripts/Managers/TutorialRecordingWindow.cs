#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// A utility window stays open alongside the Game view for successive checkpoints.
public sealed class TutorialRecordingWindow : EditorWindow
{
    MatchManager match;
    string run, label, queued, saved, error;
    bool final, ready;
    string reason;

    public static void ShowFor(MatchManager owner, string path, bool export)
    {
        var window = GetWindow<TutorialRecordingWindow>(true, "Tutorial recording", true);
        window.minSize = new Vector2(420, 270);
        if (window.run != path || window.match != owner)
        {
            window.run = path;
            window.match = owner;
            window.queued = window.saved = window.error = null;
            window.label = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        }
        if (window.queued == null) window.final = export;
        window.Update();
        window.Focus();
    }

    void Update()
    {
        if (!Application.isPlaying || !match || match != MatchManager.Instance ||
            run != ApplicationManager.Instance?.GetLastSavedFilePath())
        {
            Close();
            return;
        }
        bool canSave = match.CanCreateRuntimeSnapshot(out string why);
        if (ready != canSave || reason != why)
        {
            ready = canSave;
            reason = why;
            Repaint();
        }
        if (ready && queued != null) Commit();
    }

    void Commit()
    {
        try
        {
            string path = queued == null ? TutorialRecording.Write(match, run, label, final)
                : TutorialRecording.FlushPending(match, run, ref queued);
            if (path != null) saved = path;
            error = null;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            Debug.LogException(ex);
        }
        Repaint();
    }

    void OnGUI()
    {
        if (!match || run == null) return;
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(queued != null))
        {
            final = GUILayout.Toolbar(final ? 1 : 0, new[] { "Checkpoint", "Final export" }) == 1;
            label = EditorGUILayout.TextField("Name", label);
        }
        string path;
        try { path = TutorialRecording.NextPath(Path.GetDirectoryName(Path.GetDirectoryName(run)), label, final); }
        catch (ArgumentException ex) { EditorGUILayout.HelpBox(ex.Message, MessageType.Warning); return; }
        EditorGUILayout.LabelField("Next file", Path.GetFileName(path), EditorStyles.wordWrappedLabel);
        if (final)
            EditorGUILayout.HelpBox("Exports the events and current board. This file cannot be resumed.", MessageType.Info);
        else if (!ready)
            EditorGUILayout.HelpBox(reason, MessageType.Warning);
        if (queued != null)
        {
            EditorGUILayout.HelpBox("Queued, not saved yet. Keep playing with this window open. The next resumable position will be saved. Closing cancels.", MessageType.Info);
            if (GUILayout.Button("Cancel queued checkpoint")) queued = null;
        }
        else if (GUILayout.Button(final ? "Export recording" : ready ? "Save checkpoint" : "Queue at next resumable position"))
        {
            error = null;
            if (final || ready) Commit();
            else queued = label;
        }
        if (error != null) EditorGUILayout.HelpBox("Save failed. " + error, MessageType.Error);
        if (saved != null)
        {
            EditorGUILayout.HelpBox("Last saved at " + File.GetLastWriteTime(saved).ToString("HH:mm:ss") +
                "\n" + Path.GetFileName(saved), MessageType.Info);
            if (GUILayout.Button("Show last saved file")) EditorUtility.RevealInFinder(saved);
        }
    }
}
#endif
