using System;
using System.IO;
using System.Reflection;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed class FirstManualCheckpointTests
{
    [TestCase("new-match", true)]
    [TestCase("loaded-setup", true)]
    [TestCase("deleted-checkpoint", true)]
    [TestCase("named-checkpoint", false)]
    [TestCase("loaded-legacy-checkpoint", false)]
    public void SaveInPlaceRequestsANameOnlyWhenTheMatchHasNoCheckpoint(string scenario, bool expectedNeedsName)
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var instanceProperty = typeof(ApplicationManager).GetProperty(nameof(ApplicationManager.Instance));
        var previousApp = ApplicationManager.Instance;
        var host = new GameObject("Isolated save context");
        host.SetActive(false);

        try
        {
            var app = host.AddComponent<ApplicationManager>();
            instanceProperty.SetValue(null, app);
            Directory.CreateDirectory(folder);
            string checkpointPath = Path.Combine(folder, "Match.json");
            var checkpoint = new JObject { ["gameSettings"] = new JObject() };
            bool hasSnapshot = scenario is "named-checkpoint" or "loaded-legacy-checkpoint" or "deleted-checkpoint";
            checkpoint["runtimeSnapshot"] = hasSnapshot ? new JObject() : JValue.CreateNull();
            if (scenario is "named-checkpoint" or "deleted-checkpoint")
                checkpoint["saveKind"] = "Manual";

            string original = checkpoint.ToString();
            File.WriteAllText(checkpointPath, original);
            string activePath = checkpointPath;
            if (scenario is "loaded-setup" or "loaded-legacy-checkpoint" or "deleted-checkpoint")
                Assert.That(RoomSaveService.CreateLoadedRunCopy(checkpointPath, out activePath, out string error), Is.True, error);
            if (scenario == "deleted-checkpoint")
                File.Delete(checkpointPath);
            app.SetActiveSaveFilePath(activePath);

            Assert.That(RoomSaveService.NeedsSaveName(), Is.EqualTo(expectedNeedsName));
            // Without a MatchManager, an existing checkpoint reaches snapshot validation.
            Assert.That(RoomSaveService.SaveInPlace(null, out string savedPath, out string message,
                out bool needsName), Is.False);
            Assert.That(needsName, Is.EqualTo(expectedNeedsName), message);
            Assert.That(message, Is.EqualTo(expectedNeedsName ? "Enter a save name." : "MatchManager is not available."));
            Assert.That(savedPath, Is.Empty);
            Assert.That(app.GetLastSavedFilePath(), Is.EqualTo(activePath));
            if (scenario == "deleted-checkpoint")
                Assert.That(File.Exists(checkpointPath), Is.False);
            else
                Assert.That(File.ReadAllText(checkpointPath), Is.EqualTo(original));
        }
        finally
        {
            instanceProperty.SetValue(null, previousApp);
            UnityEngine.Object.DestroyImmediate(host);
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }
}
