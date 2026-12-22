using System;
using System.Collections;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunTutorialRecording(bool repeat)
    {
        StartAutomaticMovementOpening(1);
        var previous = ApplicationManager.Instance;
        var property = typeof(ApplicationManager).GetProperty(nameof(ApplicationManager.Instance));
        const string key = "currentGameSettings";
        bool had = PlayerPrefs.HasKey(key);
        string preference = PlayerPrefs.GetString(key);
        string folder = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString("N"));
        try
        {
            var app = Child("Recording test").AddComponent<ApplicationManager>();
            property.SetValue(null, app);
            string run = TutorialRecording.Start(folder, JsonConvert.SerializeObject(new { gameSettings = new TutorialDraftSettings() }));
            string seed = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(run)), "Start.json");
            string original = File.ReadAllText(seed);
            var first = JsonConvert.DeserializeObject<MatchManager.GameData>(File.ReadAllText(run));
            Assert.AreEqual("Hot Seat", first.gameSettings.gameMode);
            Assert.AreEqual("Human", first.gameSettings.awayTeamControl);
            app.SetActiveSaveFilePath(run);
            match.gameData.playSessionId = first.playSessionId;
            match.gameData.sourceSavePath = seed;
            match.gameData.gameSettings = first.gameSettings;
            Subscribe(match);
            Subscribe(movement);
            match.isHalfExpired = true;
            match.isClockRunning = false;
            Assert.IsTrue(match.TryEnterExtraActionsRollBeforeRestart(null));
            const string label = "PreKick Off and Pass.json";
            string pending = repeat ? label : null;
            if (repeat)
            {
                Assert.Throws<ArgumentException>(() => TutorialRecording.NextPath(folder, "../bad", false));
                Assert.IsNull(TutorialRecording.FlushPending(match, run, ref pending));
                Assert.AreEqual(label, pending);
            }
            input.SimulateKeyDataPress(KeyCode.Alpha4, shift: true, ctrl: true);
            string earlier = repeat ? TutorialRecording.FlushPending(match, run, ref pending) : null;
            Assert.IsNull(pending);
            string before = repeat ? File.ReadAllText(earlier) : null;
            Assert.IsTrue(input.TryExecuteSyntheticTokenClick(attacker, "Recording", out string reason), reason);
            Assert.AreSame(attacker, movement.selectedToken);
            string checkpoint = Path.Combine(Path.GetDirectoryName(seed), "Checkpoint-test.json");
            if (repeat)
            {
                Assert.AreEqual("Checkpoint-PreKick Off and Pass.json", Path.GetFileName(earlier));
                Assert.IsNull(TutorialRecording.FlushPending(match, run, ref pending));
                checkpoint = TutorialRecording.Write(match, run, label, false);
                Assert.AreEqual("Checkpoint-PreKick Off and Pass (2).json", Path.GetFileName(checkpoint));
                Assert.AreEqual(before, File.ReadAllText(earlier));
                Assert.Greater(JObject.Parse(File.ReadAllText(checkpoint))["events"].Count(),
                    JObject.Parse(before)["events"].Count());
            }
            else Assert.IsTrue(RoomSaveService.SaveToPath(match, checkpoint, false, out _, out reason), reason);
            Assert.AreEqual(run, app.GetLastSavedFilePath());
            string saved = File.ReadAllText(checkpoint);
            match.ResolveGameplayDiceRoll("discarded", actor: attacker);
            string retry = TutorialRecording.Fork(checkpoint);
            app.SetActiveSaveFilePath(retry);
            match.gameData = JsonConvert.DeserializeObject<MatchManager.GameData>(File.ReadAllText(retry));
            Assert.AreNotEqual(first.playSessionId, match.gameData.playSessionId);
            Assert.AreEqual(match.gameData.events.Last().sequenceNumber, match.gameData.inheritedEventSequence);
            Invoke(match, "ApplyRuntimeSnapshot", match.gameData.runtimeSnapshot);
            Assert.AreSame(attacker, movement.selectedToken);
            Assert.IsTrue(match.gameData.events.Any(e => e.input?.consumed == true && e.input.ctrl && e.input.shift));
            Assert.AreEqual(4, match.gameData.events.Single(e => e.dice?.context == "stoppage_extra_actions").dice.roll);
            var target = grid.highlightedHexes.First(hex => hex != ball.GetCurrentHex());
            Assert.IsTrue(input.TryExecuteSyntheticHexClick(target, "Recording", out reason), reason);
            yield return Until(() => attacker.currentHex == target && !movement.isPlayerMoving, "recorded move");
            Assert.IsFalse(match.CanCreateRuntimeSnapshot(out _));
            Assert.IsTrue(RollInputOverride.TryParse(new KeyPressData(KeyCode.Alpha4, true, true, false), out var forced));
            match.ResolveGameplayDiceRoll("kept", forced, attacker);
            JObject take = TutorialRecording.Export(match);
            var clicks = take["events"].Where(e => (string)e["kind"] == "input.click").ToArray();
            Assert.AreEqual(2, clicks.Length);
            Assert.IsTrue(clicks.All(e => (bool)e["input"]["consumed"]));
            Assert.IsNotEmpty((string)clicks[0]["actorTokenKey"]);
            Assert.AreEqual(target.coordinates.x, (int)clicks[1]["targetHex"]["x"]);
            Assert.IsTrue(take["finalBoard"]["tokens"].Any(t => (string)t["tokenKey"] == (string)clicks[0]["actorTokenKey"]
                && (int)t["currentHex"]["x"] == target.coordinates.x && (int)t["currentHex"]["z"] == target.coordinates.z));
            Assert.AreEqual(4, (int)take["events"].Single(e => e["dice"] is JObject dice && (string)dice["context"] == "kept")["dice"]["roll"]);
            StringAssert.DoesNotContain("discarded", take.ToString());
            Assert.AreEqual(saved, File.ReadAllText(checkpoint));
            Assert.AreEqual(original, File.ReadAllText(seed));
            Assert.AreNotEqual(run, TutorialRecording.Fork(seed));
        }
        finally
        {
            property.SetValue(null, previous);
            if (had) PlayerPrefs.SetString(key, preference);
            else PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }
}
