using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed partial class OfflineDraftPresentationFixture
{
    public IEnumerator RunRandomPicks(string scenario)
    {
        yield return OpenDraft("Hot Seat", true);
        var draft = Object.FindAnyObjectByType<DraftManager>();
        var ui = Object.FindAnyObjectByType<DraftUIManager>();
        PlayerCard[] Cards() => draft.draftPanel.GetComponentsInChildren<PlayerCard>();
        if (scenario == "Parity")
        {
            var roster = draft.draftPool.Take(13).ToList();
            var context = new DraftDecisions.DraftContext(Cards().Select(c => c.assignedPlayer),
                roster, "Away", 7, 7, 4, 0);
            foreach (var profile in new[] { DraftDecisions.DraftProfile.Greedy, DraftDecisions.DraftProfile.Sophisticated })
                Assert.AreSame(DraftDecisions.ChooseOutfielder(profile, context).SelectedPlayer,
                    DraftDecisions.ChooseHotSeatOutfielder(profile, context).SelectedPlayer);
            CollectionAssert.AreEqual(
                DraftDecisions.BuildSophisticatedStarterAssignments(roster).Select(a => (a.JerseyNumber, a.Player)),
                DraftDecisions.BuildHotSeatStarters(roster).Select(a => (a.JerseyNumber, a.Player)));
            yield break;
        }
        var slots = new[] { draft.homeTeamPanel, draft.awayTeamPanel }
            .SelectMany(panel => panel.GetComponentsInChildren<PlayerSlotDropHandler>())
            .Where(s => !s.IsGoalkeeperRosterSlot()).ToArray();
        int Count() => slots.Count(s => s.IsSlotPopulated());
        string manual = null;
        if (scenario is "Partial" or "Failure")
        {
            var card = Cards().First();
            manual = card.assignedPlayer.Name;
            draft.homeTeamPanel.GetComponentsInChildren<PlayerSlotDropHandler>().Single(s => s.GetJerseyNumber() == 2).UpdateSlot(card);
            draft.CardAssignedToSlot(card);
            Object.Destroy(card.gameObject);
            yield return null;
        }

        var pool = draft.draftPool.ToArray();
        var original = Cards();
        var originalPlayers = original.Select(c => c.assignedPlayer).ToArray();
        var turn = draft.GetCurrentTeamTurn();
        int initial = Count();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        ui.OnRandomDraftButtonPressed();
        if (scenario == "Repeated") ui.OnRandomDraftButtonPressed();
        Assert.IsTrue(draft.IsRandomPicking);
        var overlay = GameObject.Find("Drafting(Clone)");
        var ball = overlay.GetComponentsInChildren<UnityEngine.UI.RawImage>().Single();
        Assert.AreEqual(Color.white, ball.color);
        Assert.AreEqual("Drafting", overlay.GetComponentsInChildren<TMPro.TMP_Text>().Single().text);
        Assert.AreEqual(initial, Count());
        yield return null;
        var events = EventSystem.current;
        foreach (float x in new[] { .01f, .5f, .99f })
        foreach (float y in new[] { .01f, .5f, .99f })
        {
            var hits = new System.Collections.Generic.List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = new Vector2(Screen.width*x, Screen.height*y) }, hits);
            Assert.IsNotEmpty(hits);
            Assert.IsTrue(hits[0].gameObject.transform.IsChildOf(overlay.transform), $"Unblocked click at {x}, {y}");
        }
        var previous = ball.transform.localRotation;
        int animated = 0;
        int visibleSteps = 0;
        double last = 0, longest = 0;
        bool interrupted = false;
        while (draft.IsRandomPicking)
        {
            Assert.Less(watch.Elapsed.TotalSeconds, 90);
            Assert.IsFalse(ui.startGameButton.interactable);
            if (previous != ball.transform.localRotation) animated++;
            previous = ball.transform.localRotation;
            if (Count() > initial && Count() < slots.Length) visibleSteps++;
            if (scenario == "Failure" && !interrupted && draft.GetCurrentBatchNumber() > 1)
            {
                interrupted = true;
                foreach (var card in Cards()) card.gameObject.SetActive(false);
            }
            if (scenario == "Leave" && Count() > initial)
            {
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    "Assets/Scenes/MainMenu.unity", new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
                Assert.IsTrue(overlay == null && draft == null);
                yield break;
            }
            yield return null;
            double now = watch.Elapsed.TotalMilliseconds;
            longest = System.Math.Max(longest, now - last);
            last = now;
        }
        Debug.Log($"HotSeat333 {scenario} total={last:F1}ms longest={longest:F1}ms animated={animated}");
        Assert.IsTrue(overlay == null || !overlay.activeInHierarchy);
        Assert.Greater(animated, 1);
        Assert.Greater(visibleSteps, 0);
        if (scenario == "Failure")
        {
            Assert.IsTrue(interrupted);
            CollectionAssert.AreEqual(original, Cards());
            CollectionAssert.AreEqual(originalPlayers, Cards().Select(c => c.assignedPlayer));
            CollectionAssert.AreEqual(pool, draft.draftPool);
            Assert.AreEqual(turn, draft.GetCurrentTeamTurn());
            Assert.AreEqual(initial, Count());
            Assert.IsTrue(ui.randomDraftButton.interactable);
            Assert.IsFalse(ui.startGameButton.interactable);
            Assert.IsTrue(slots.Any(s => s.name == "Home-2-" + manual));
            yield break;
        }
        Assert.AreEqual(slots.Length, Count());
        var names = slots.Select(s => s.transform.Find("ContentWrapper/PlayerNameInSlot").GetComponent<TMPro.TMP_Text>().text).ToArray();
        CollectionAssert.AllItemsAreUnique(names);
        if (manual != null) CollectionAssert.Contains(names, manual);
        Assert.IsTrue(ui.startGameButton.interactable);
    }
}
