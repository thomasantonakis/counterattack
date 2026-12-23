#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Authoring only. The regular Room save service owns snapshots and session history.
public static class TutorialRecording
{
    const string Menu = "Tools/Tutorial Recording/";
    public static bool Armed;
    public static string Root => Path.Combine(Application.persistentDataPath, "SavedGames", "__TutorialRecording");
    public static bool Owns(string path) => !string.IsNullOrEmpty(path) &&
        Path.GetFullPath(path).StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => Armed = false;

    [MenuItem(Menu + "Capture Next Tutorial Draft")]
    static void Arm()
    {
        if (!Application.isPlaying) { Debug.LogWarning("Enter Play Mode first."); return; }
        Armed = true;
        Debug.Log("The next tutorial toss will create a fresh recording folder and open Hot Seat.");
    }

    public static string Start(string root, string json)
    {
        string folder = Path.Combine(root, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        string seed = Path.Combine(folder, "Start.json");
        File.WriteAllText(seed, json);
        return Fork(seed);
    }

    public static string Fork(string seed)
    {
        if (!RoomSaveService.CreateLoadedRunCopy(seed, out string run, out string error))
            throw new IOException(error);
        return run;
    }

    [MenuItem(Menu + "Open Start or Checkpoint")]
    static void Open()
    {
        if (!Application.isPlaying || SceneManager.GetActiveScene().name != "MainMenu" || RoomLoadingScreen.IsVisible)
        {
            Debug.LogWarning("Return to MainMenu in Play Mode first.");
            return;
        }
        string path = EditorUtility.OpenFilePanel("Choose Start or a checkpoint", Root, "json");
        if (string.IsNullOrEmpty(path)) return;
        if (!Owns(path) || Path.GetDirectoryName(Path.GetDirectoryName(path)) != Root ||
            !(Path.GetFileName(path) == "Start.json" || Path.GetFileName(path).StartsWith("Checkpoint-")))
        {
            Debug.LogWarning("Choose Start.json or Checkpoint-*.json inside a recording folder.");
            return;
        }
        ApplicationManager.EnsureInstanceExists();
        var app = ApplicationManager.Instance;
        app.BeginTutorialRoom(Fork(path));
        app.PrepareRoomLaunchWithRegularFormation();
        if (Path.GetFileName(path) == "Start.json") app.PrepareDraftRoomIntro();
        RoomLoadingScreen.OpenRoom();
    }

    [MenuItem(Menu + "Save Checkpoint")]
    static void Checkpoint() => Save(false);

    [MenuItem(Menu + "Finish Recording")]
    static void Finish() => Save(true);

    static void Save(bool final)
    {
        var match = MatchManager.Instance;
        string run = ApplicationManager.Instance?.GetLastSavedFilePath();
        if (!Application.isPlaying || match == null || !Owns(run) ||
            Path.GetFileName(Path.GetDirectoryName(run)) != "PlaySessions" ||
            string.IsNullOrEmpty(match.gameData?.playSessionId))
        {
            EditorUtility.DisplayDialog("Tutorial recording", "Open a tutorial recording in Room first.", "OK");
            return;
        }
        TutorialRecordingWindow.ShowFor(match, run, final);
    }

    public static string NextPath(string folder, string name, bool final)
    {
        string prefix = final ? "Final-" : "Checkpoint-";
        name = name.Trim();
        if (name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) name = name[..^5].Trim();
        if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) name = name[prefix.Length..].Trim();
        if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            name.IndexOfAny("\\:*?\"<>|".ToCharArray()) >= 0 || name.Any(char.IsControl))
            throw new ArgumentException("Enter a filename without folders or special characters.");
        string stem = Path.Combine(folder, prefix + name);
        string path = stem + ".json";
        for (int copy = 2; File.Exists(path) || Directory.Exists(path); copy++)
            path = $"{stem} ({copy}).json";
        return path;
    }

    public static string FlushPending(MatchManager match, string run, ref string pending)
    {
        if (pending == null || !match.CanCreateRuntimeSnapshot(out _)) return null;
        string name = pending;
        pending = null;
        return Write(match, run, name, false);
    }

    public static string Write(MatchManager match, string run, string name, bool final)
    {
        if (match != MatchManager.Instance || run != ApplicationManager.Instance.GetLastSavedFilePath() ||
            string.IsNullOrEmpty(match.gameData.playSessionId) ||
            JObject.Parse(File.ReadAllText(run)).Value<string>("playSessionId") != match.gameData.playSessionId)
            throw new InvalidOperationException("The recording changed. Reopen the recorder.");
        string path = NextPath(Path.GetDirectoryName(Path.GetDirectoryName(run)), name, final);
        if (final)
        {
            string json = Export(match).ToString(Formatting.Indented);
            using var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write));
            writer.Write(json);
        }
        else
        {
            const string key = "currentGameSettings";
            bool had = PlayerPrefs.HasKey(key);
            string previous = PlayerPrefs.GetString(key);
            try
            {
                if (!RoomSaveService.SaveToPath(match, path, false, out _, out string reason))
                    throw new InvalidOperationException(reason);
            }
            finally
            {
                if (had) PlayerPrefs.SetString(key, previous);
                else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }
        Debug.Log($"Recorded {match.gameData.events.Count} events in {path}");
        return path;
    }

    // A final take is evidence, never a resumable save. Capture even outside a save window.
    public static JObject Export(MatchManager match)
    {
        var data = match.gameData;
        int previous = 0;
        foreach (var entry in data.events)
        {
            if (entry.sequenceNumber <= previous || (entry.kind == "dice.roll" && entry.dice == null))
                throw new InvalidDataException($"Check recording event {entry.sequenceNumber}");
            previous = entry.sequenceNumber;
        }
        return JObject.FromObject(new {
            data.playSessionId, data.playSessionStartedUtc, data.sourceSavePath, data.inheritedEventSequence,
            data.gameSettings, data.rosters, data.openingSetup, data.eventLogSchemaVersion,
            data.events, finalBoard = match.CreateRuntimeSnapshot(),
            consumedInputs = data.events.Count(e => e.input?.consumed == true),
            diceCount = data.events.Count(e => e.dice != null)
        });
    }
}
#endif
