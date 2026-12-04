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

    private const int StartingCount = 11;
    private int[] home, away;
    private int[] homeUnavailable, awayUnavailable;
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
        CompactBench(home);
        CompactBench(away);
        homeUnavailable = progress.PreferredLineup(homeTeam).Except(home).ToArray();
        awayUnavailable = progress.PreferredLineup(awayTeam).Except(away).ToArray();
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
        && (target < StartingCount || Human[target] > 0)
        && CampaignDraft.IsGoalkeeperJersey(Human[source]) == CampaignDraft.IsGoalkeeperJersey(
            target < StartingCount ? target + 1 : Human[target]);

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
        CompactBench(Human);
        selected = -1;
        Render();
    }

    private void EndDrag()
    {
        foreach (var slot in humanHome ? homeSlots : awaySlots)
            slot.GetComponent<PlayerSlotDragHandler>().OnEndDrag(null);
    }

    private int[] Human => humanHome ? home : away;
    private bool HasStartingElevens => home.Take(StartingCount).All(jersey => jersey > 0)
        && away.Take(StartingCount).All(jersey => jersey > 0);

    private static void CompactBench(int[] lineup)
    {
        int next = StartingCount;
        for (int index = StartingCount; index < lineup.Length; index++)
            if (lineup[index] > 0)
                lineup[next++] = lineup[index];
        Array.Clear(lineup, next, lineup.Length - next);
    }

    private void Render()
    {
        RenderSide(homeSlots, home, homeUnavailable, homeRoster, homeStats, humanHome ? selected : -1);
        RenderSide(awaySlots, away, awayUnavailable, awayRoster, awayStats, humanHome ? -1 : selected);
        playMatch.interactable = HasStartingElevens;
        status.text = playMatch.interactable ? "Drag an eligible player to swap positions. Dimmed players are unavailable."
            : "Both teams need eleven eligible starters to play.";
    }

    private static void RenderSide(CampaignFormationSlot[] slots, int[] lineup, int[] unavailableJerseys,
        Dictionary<int, CampaignRosterPlayer> roster, IReadOnlyDictionary<int, CampaignPlayerStatistics> statistics, int selected)
    {
        // Reserve bench rows for the dimmed players before displaying any overflow in an incomplete XI.
        int nextBench = Array.FindIndex(lineup, StartingCount, jersey => jersey <= 0);
        int benchVacancies = nextBench < 0 ? 0 : lineup.Length - nextBench;
        int overflow = Math.Max(0, unavailableJerseys.Length - benchVacancies);
        int nextUnavailable = overflow;
        int nextOverflow = 0;
        for (int index = 0; index < slots.Length; index++)
        {
            int jersey = lineup[index];
            bool unavailable = jersey <= 0;
            if (unavailable && index >= StartingCount && nextUnavailable < unavailableJerseys.Length)
                jersey = unavailableJerseys[nextUnavailable++];
            else if (unavailable && index < StartingCount && nextOverflow < overflow)
                jersey = unavailableJerseys[nextOverflow++];

            roster.TryGetValue(jersey, out var card);
            bool tired = !unavailable && statistics.TryGetValue(jersey, out var stats) && stats.IsTired(jersey);
            slots[index].Render(jersey, card, index == selected, unavailable, tired);
        }
    }
}
