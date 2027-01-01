using System.Collections;
using UnityEngine.EventSystems;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class DraftManager
{
    private GameObject drafting;
    public bool IsRandomPicking => drafting != null;

    public void BeginHotSeatPicks(DraftUIManager ui)
    {
        if (IsRandomPicking || !CanCompleteRegularDraftWithConfiguredProfile()) return;
        drafting = Instantiate(Resources.Load<GameObject>("UI/Drafting"), transform);
        // The transparent, full-screen graphic absorbs pointer input. Clear keyboard focus too.
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        ui.randomDraftButton.interactable = false;
        StartCoroutine(RunHotSeatPicks(ui));
    }

    private IEnumerator RunHotSeatPicks(DraftUIManager ui)
    {
        // Give the card a rendered frame before reading or changing the rosters.
        yield return null;
        System.Action restore = null;
        var picks = PickRemaining();
        System.Exception failure = null;
        while (true)
        {
            try
            {
                restore ??= CaptureDraft();
                if (!picks.MoveNext()) break;
            }
            catch (System.Exception error)
            {
                failure = error;
                break;
            }
            yield return picks.Current;
        }

        if (!this || !ui || gameObject.scene != SceneManager.GetActiveScene()) yield break;
        try
        {
            if (failure != null)
            {
                Debug.LogWarning($"Random Picks failed: {failure}");
                restore?.Invoke();
            }
        }
        finally
        {
            drafting.SetActive(false);
            Destroy(drafting);
            drafting = null;
            ui.CheckIfDraftIsComplete();
            if (failure != null) ui.draftMetaText.text = "Random Picks failed. Draft restored. Please try again.";
        }
    }

    private IEnumerator PickRemaining()
    {
        var ai = FindAnyObjectByType<AIManager>();
        while (!IsDraftComplete())
        {
            var team = currentTeamTurn;
            var context = CreateRegularDraftContext(GetVisibleRegularDraftCards(), team);
            var profile = AIManager.ResolveDraftProfile(ai.ResolveDraftPersona(currentSettings, team));
            // DraftContext materializes both lists. Player data stays read-only during evaluation.
            var choice = Task.Run(() => DraftDecisions.ChooseHotSeatOutfielder(profile, context));
            while (!choice.IsCompleted) yield return null;
            var decision = choice.GetAwaiter().GetResult();
            if (!isActiveAndEnabled || gameObject.scene != SceneManager.GetActiveScene() ||
                currentTeamTurn != team || !decision.IsValid || IsDraftComplete())
                throw new System.InvalidOperationException("Draft turn changed or no legal pick.");

            var card = FindVisibleRegularDraftCard(GetVisibleRegularDraftCards(), decision.SelectedPlayer);
            var slot = FindNextAvailableOutfieldSlot(decision.RosterPanelName, 0);
            if (!card || !slot || slot.IsSlotPopulated() || slot.transform.parent != GetRosterPanel(team).transform)
                throw new System.InvalidOperationException("Card or roster slot unavailable.");

            slot.UpdateSlot(card);
            card.gameObject.SetActive(false);
            CardAssignedToSlot(card);
            yield return null;
        }

        foreach (var child in draftPanel.transform.Cast<Transform>().ToArray())
            child.SetParent(drafting.transform, false);

        // All selections, including manual picks, participate in the final XI.
        foreach (var team in new[] { "Home", "Away" })
        {
            var roster = GetOutfieldRosterPlayers(team);
            var plan = Task.Run(() => DraftDecisions.BuildHotSeatStarters(roster));
            while (!plan.IsCompleted) yield return null;
            if (!isActiveAndEnabled || gameObject.scene != SceneManager.GetActiveScene())
                throw new System.OperationCanceledException();
            ArrangeSophisticatedRoster(team, plan.GetAwaiter().GetResult());
            yield return null;
        }
        ReviewSophisticatedGoalkeeperStarter("Home", false);
        ReviewSophisticatedGoalkeeperStarter("Away", false);
        postDraftGoalkeeperReviewComplete = true;
        RefreshRosterAverages();
    }

    private System.Action CaptureDraft()
    {
        var pool = draftPool.ToList();
        var turn = (currentTeamTurn, currentBatchStarter, currentBatchNumber, currentBatchSize,
            cardsAssignedThisRound, isHomeFirstInNextRound, postDraftGoalkeeperReviewComplete);
        var slots = new[] { homeTeamPanel, awayTeamPanel }
            .SelectMany(panel => panel.GetComponentsInChildren<PlayerSlotDropHandler>())
            .Select(slot => (slot, player: slot.IsGoalkeeperRosterSlot() ? null : FindOutfieldPlayerInSlot(slot),
                keeper: slot.IsGoalkeeperRosterSlot() ? FindGoalkeeperInSlot(slot) : null)).ToList();

        // Later batches reuse these views. Preserve gaps left by manual picks as well as players.
        var originals = GetVisibleRegularDraftCards().Select(card =>
            (card, card.assignedPlayer, ((RectTransform)card.transform).anchoredPosition)).ToArray();
        return () =>
        {
            draftPool = pool;
            (currentTeamTurn, currentBatchStarter, currentBatchNumber, currentBatchSize,
                cardsAssignedThisRound, isHomeFirstInNextRound, postDraftGoalkeeperReviewComplete) = turn;
            foreach (var child in draftPanel.transform.Cast<Transform>().ToArray())
            {
                if (originals.Any(item => item.card.transform == child)) continue;
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            foreach (var (card, player, position) in originals)
            {
                card.transform.SetParent(draftPanel.transform, false);
                card.transform.SetAsLastSibling();
                ((RectTransform)card.transform).anchoredPosition = position;
                card.UpdatePlayerCard(player);
                card.gameObject.SetActive(true);
            }
            foreach (var (slot, player, keeper) in slots)
            {
                if (keeper != null) slot.UpdateGoalkeeperSlot(keeper);
                else if (player != null) slot.UpdatePlayerSlot(player);
                else slot.ClearSlot();
            }
            RefreshRosterAverages();
        };
    }
}
