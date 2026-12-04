using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class CampaignPrematchPanel : MonoBehaviour
{
    [SerializeField] private TMP_Text homeTitle, awayTitle, status;
    [SerializeField] private CampaignFormationSlot[] homeSlots, awaySlots;
    [SerializeField] private Button cancel, playMatch;

    private int[] home, away;
    private Dictionary<int, CampaignRosterPlayer> homeRoster, awayRoster;
    private IReadOnlyDictionary<int, CampaignPlayerStatistics> homeStats, awayStats;
    private bool humanHome;
    private int selected = -1;
    private Action<int[], int[]> play;
    private GameObject previousSelection;

    private void Awake()
    {
        cancel.onClick.AddListener(Close);
        playMatch.onClick.AddListener(() =>
        {
            if (playMatch.interactable) play?.Invoke(home, away);
        });
    }

    internal void Show(string homeName, string awayName, int homeTeam, int awayTeam, CampaignMatchDayProgress progress,
        CampaignFixture fixture, Action<int[], int[]> onPlay)
    {
        humanHome = homeTeam == CampaignDraft.HumanTeamIndex;
        home = humanHome ? progress.Lineup(homeTeam) : progress.PlanMatchSquad(fixture, homeTeam);
        away = humanHome ? progress.PlanMatchSquad(fixture, awayTeam) : progress.Lineup(awayTeam);
        homeRoster = progress.Roster(homeTeam);
        awayRoster = progress.Roster(awayTeam);
        homeStats = progress.PlayerStatistics(homeTeam);
        awayStats = progress.PlayerStatistics(awayTeam);
        homeTitle.text = humanHome ? $"{homeName} · Your squad" : $"{homeName} · Projected squad";
        awayTitle.text = humanHome ? $"{awayName} · Projected squad" : $"{awayName} · Your squad";
        play = onPlay;
        selected = -1;
        previousSelection = EventSystem.current?.currentSelectedGameObject;
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
        Render();
        cancel.Select();
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
    }

    internal void SetTossInProgress(bool value)
    {
        if (value) EndDrag();
        cancel.interactable = !value;
        playMatch.interactable = !value && HasStartingElevens;
        GetComponent<CanvasGroup>().interactable = !value;
        if (!value) playMatch.Select();
    }

    internal void ShowError(string message) => status.text = message;

    public void Close()
    {
        if (!cancel.interactable) return;
        EndDrag();
        play = null;
        gameObject.SetActive(false);
        EventSystem.current?.SetSelectedGameObject(
            previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);
        previousSelection = null;
        MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
    }

    internal bool CanDrag(bool isHome, int index) => gameObject.activeInHierarchy && cancel.interactable
        && isHome == humanHome && Human[index] > 0;

    internal bool CanSwap(bool isHome, int source, int target) => CanDrag(isHome, source) && source != target
        && CampaignDraft.IsGoalkeeperJersey(source + 1) == CampaignDraft.IsGoalkeeperJersey(target + 1)
        && (source >= 11 || target < 11 || Human[target] != 0);

    internal void Select(bool isHome, int index)
    {
        if (isHome != humanHome || !cancel.interactable) return;
        if (selected >= 0 && CanSwap(isHome, selected, index))
        {
            Swap(isHome, selected, index);
            return;
        }
        selected = selected == index || Human[index] == 0 ? -1 : index;
        Render();
    }

    internal void Swap(bool isHome, int source, int target)
    {
        if (!CanSwap(isHome, source, target)) return;
        (Human[source], Human[target]) = (Human[target], Human[source]);
        selected = -1;
        Render();
    }

    private void EndDrag()
    {
        foreach (var slot in humanHome ? homeSlots : awaySlots)
            slot.GetComponent<PlayerSlotDragHandler>().OnEndDrag(null);
    }

    private int[] Human => humanHome ? home : away;
    private bool HasStartingElevens => home.Take(11).All(jersey => jersey > 0) && away.Take(11).All(jersey => jersey > 0);

    private void Render()
    {
        RenderSide(homeSlots, home, homeRoster, homeStats, humanHome ? selected : -1);
        RenderSide(awaySlots, away, awayRoster, awayStats, humanHome ? -1 : selected);
        playMatch.interactable = HasStartingElevens;
        status.text = playMatch.interactable ? "Drag an eligible player to swap positions. Dimmed players are unavailable."
            : "Both teams need eleven eligible starters to play.";
    }

    private static void RenderSide(CampaignFormationSlot[] slots, int[] lineup,
        Dictionary<int, CampaignRosterPlayer> roster, IReadOnlyDictionary<int, CampaignPlayerStatistics> statistics, int selected)
    {
        var unavailableJerseys = roster.Keys.Except(lineup).OrderBy(jersey => jersey).ToList();
        for (int index = 0; index < slots.Length; index++)
        {
            int jersey = lineup[index];
            bool unavailable = jersey <= 0;
            if (unavailable && unavailableJerseys.Count > 0)
            {
                bool keeperSlot = CampaignDraft.IsGoalkeeperJersey(index + 1);
                int missingIndex = unavailableJerseys.FindIndex(number => CampaignDraft.IsGoalkeeperJersey(number) == keeperSlot);
                if (missingIndex < 0) missingIndex = 0;
                jersey = unavailableJerseys[missingIndex];
                unavailableJerseys.RemoveAt(missingIndex);
            }

            roster.TryGetValue(jersey, out var card);
            bool tired = !unavailable && statistics.TryGetValue(jersey, out var stats) && stats.IsTired(jersey);
            slots[index].Render(jersey, card, index == selected, unavailable, tired);
        }
    }
}
