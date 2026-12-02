using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class CampaignDraftMenu : MonoBehaviour
{
    public const string SceneName = "CampaignDraft";
    private const int PageSize = 20;
    private static CampaignSetup pendingSetup;
    private static readonly string[] Cells = { "PaceCell", "DrCell", "H/ACell", "HPCell", "ResCell", "Sh/SvCell", "Tac/HanCell" };

    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text humanName;
    [SerializeField] private TMP_Text turn;
    [SerializeField] private TMP_Text progress;
    [SerializeField] private TMP_Text instructions;
    [SerializeField] private TMP_Text pageLabel;
    [SerializeField] private TMP_Text dragLabel;
    [SerializeField] private Button previousPage;
    [SerializeField] private Button nextPage;
    [SerializeField] private Button confirm;
    [SerializeField] private GameObject paging;
    [SerializeField] private GameObject playerTable;
    [SerializeField] private TMP_InputField nameFilter;
    [SerializeField] private Transform poolTemplate;
    [SerializeField] private Transform rivalTemplate;
    [SerializeField] private PlayerSlotDropHandler[] roster;
    [SerializeField] private MenuConfirmation discardPrompt;
    [SerializeField, Min(1)] private float reviewSeconds = 60f;

    private CampaignSetup setup;
    private CampaignDraft draft;
    private Transform[] poolRows;
    private Transform[] rivalRows;
    private Player selectedPlayer;
    private int selectedJersey;
    private int page;
    private int sortColumn;
    private bool ascending = true;
    private double reviewDeadline;
    private Coroutine cpuRoutine;
    private const float CpuPickInterval = 0.06f;

    public static void Open(CampaignSetup config)
    {
        if (!CampaignDraft.NeedsDraft(config.Format)) return;
        pendingSetup = config;
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        SceneManager.LoadScene(SceneName);
    }

    private void Start()
    {
        setup = pendingSetup;
        pendingSetup = null;
        if (setup == null)
        {
            turn.text = "Open Campaign Draft from Campaign Setup.";
            playerTable.SetActive(false);
            paging.SetActive(false);
            confirm.gameObject.SetActive(false);
            return;
        }

        Initialize(setup, CampaignDraft.FromCatalog(setup, new System.Random()));
    }

    internal void Initialize(CampaignSetup config, CampaignDraft state)
    {
        setup = config;
        draft = state;
        title.text = $"{CampaignSetupRules.FormatName(setup.Format)} Draft";
        humanName.text = setup.TeamName;
        poolRows = Enumerable.Range(0, PageSize).Select(_ => CreateRow(poolTemplate)).ToArray();
        rivalRows = draft.Teams.Skip(1).Select(_ => CreateRow(rivalTemplate)).ToArray();
        for (int index = 0; index < roster.Length; index++)
        {
            var target = roster[index].GetComponent<CampaignDraftTarget>();
            target.Menu = this;
            target.Jersey = index + 1;
            var team = draft.Teams[0];
            var goalkeeper = team.GoalkeeperAt(index + 1);
            var outfielder = team.OutfielderAt(index + 1);
            if (goalkeeper != null) roster[index].UpdateGoalkeeperSlot(goalkeeper);
            else if (outfielder != null) roster[index].UpdatePlayerSlot(outfielder);
        }
        foreach (var row in poolRows) row.GetComponent<CampaignDraftTarget>().Menu = this;
        Refresh();
        StartCpuTurns();
    }

    private static Transform CreateRow(Transform template)
    {
        return Instantiate(template.gameObject, template.parent, false).transform;
    }

    public void ChangeSearch(string _)
    {
        page = 0;
        selectedPlayer = null;
        if (draft != null) RefreshPool();
    }

    public void SortBy(int column)
    {
        ascending = sortColumn != column ? column < 2 : !ascending;
        sortColumn = column;
        ChangeSearch(string.Empty);
    }

    public void PreviousPage() { page = Math.Max(0, page - 1); RefreshPool(); }
    public void NextPage() { page++; RefreshPool(); }

    private void RefreshPool()
    {
        if (draft == null || draft.IsComplete) return;
        string search = nameFilter.text.Trim();
        IEnumerable<Player> players = draft.Available.Where(player =>
            player.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
            || player.Country.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
            || DraftManager.AbbreviateNationality(player.Country).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0);
        players = sortColumn switch
        {
            0 => ascending ? players.OrderBy(player => player.Name) : players.OrderByDescending(player => player.Name),
            1 => ascending ? players.OrderBy(player => player.Country) : players.OrderByDescending(player => player.Country),
            _ => ascending ? players.OrderBy(player => Attribute(player, sortColumn - 2))
                : players.OrderByDescending(player => Attribute(player, sortColumn - 2))
        };
        var filtered = players.ToArray();
        int pages = Math.Max(1, (filtered.Length + PageSize - 1) / PageSize);
        page = Math.Min(page, pages - 1);
        var visible = filtered.Skip(page * PageSize).Take(PageSize).ToArray();
        for (int index = 0; index < poolRows.Length; index++)
        {
            var row = poolRows[index];
            row.gameObject.SetActive(index < visible.Length);
            if (index >= visible.Length) continue;
            var player = visible[index];
            row.GetComponent<CampaignDraftTarget>().Player = player;
            WriteCell(row, "NameCell", player.Name);
            WriteCell(row, "NatCell", DraftManager.AbbreviateNationality(player.Country));
            WriteCell(row, "TypeCell", player.Type);
            for (int stat = 0; stat < Cells.Length; stat++)
                WriteCell(row, Cells[stat], Attribute(player, stat).ToString(), Attribute(player, stat));
        }
        pageLabel.text = $"{page + 1} / {pages}";
        previousPage.interactable = page > 0;
        nextPage.interactable = page + 1 < pages;
    }

    private void RefreshRival(int teamIndex)
    {
        var team = draft.Teams[teamIndex];
        var row = rivalRows[teamIndex - 1];
        row.gameObject.SetActive(true);
        WriteCell(row, "NameCell", team.Name);
        WriteCell(row, "NatCell", string.Empty);
        WriteCell(row, "TypeCell", $"{team.Picks}/{CampaignDraft.Rounds}");
        for (int stat = 0; stat < Cells.Length; stat++)
        {
            float average = team.Picks == 0 ? 0f : (float)team.Outfielders.Average(player => Attribute(player, stat));
            WriteCell(row, Cells[stat], team.Picks == 0 ? "—" : average.ToString("0.0", CultureInfo.InvariantCulture), average);
        }
    }

    private static int Attribute(Player player, int index) => index switch
    {
        0 => player.Pace, 1 => player.Dribbling, 2 => player.Heading, 3 => player.HighPass,
        4 => player.Resilience, 5 => player.Shooting, _ => player.Tackling
    };

    private static void WriteCell(Transform row, string name, string text, float rating = 0f)
    {
        var cell = row.Cast<Transform>().First(child => child.name == name);
        cell.GetComponentInChildren<TMP_Text>(true).text = text;
        var badge = cell.Find("Badge");
        if (badge != null)
            badge.GetComponent<Image>().color = rating > 0 ? MatchStatsUI.GetInspectionAttributeColor(Mathf.RoundToInt(rating)) : Color.clear;
    }

    internal void BeginDrag(Player player, int jersey, PointerEventData pointer)
    {
        if (!CanInteract()) return;
        if (jersey == 0 && !draft.IsComplete && draft.CurrentTeamIndex == 0 && player != null)
            dragLabel.text = player.Name;
        else if (jersey != 0 && CanRearrange)
            dragLabel.text = $"No. {jersey}";
        else
            return;

        dragLabel.transform.SetAsLastSibling();
        dragLabel.gameObject.SetActive(true);
        MoveDrag(pointer);
    }

    internal void MoveDrag(PointerEventData pointer)
    {
        if (!dragLabel.gameObject.activeSelf) return;
        var parent = (RectTransform)dragLabel.transform.parent;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, pointer.position, pointer.pressEventCamera, out var local))
            dragLabel.rectTransform.anchoredPosition = local + new Vector2(32, -40);
    }

    internal void EndDrag() => dragLabel.gameObject.SetActive(false);

    public void SelectPlayer(Player player, bool autoAssign)
    {
        if (!CanInteract() || draft.IsComplete || draft.CurrentTeamIndex != 0 || !draft.Available.Contains(player)) return;
        if (autoAssign) Pick(player, 0);
        else
        {
            selectedPlayer = player;
            instructions.text = $"Select a jersey for {player.Name}.";
        }
    }

    public void Pick(Player player, int jersey)
    {
        if (!CanInteract() || !draft.TryHumanPick(player, jersey)) return;
        var team = draft.Teams[0];
        if (jersey == 0)
            jersey = Enumerable.Range(1, CampaignDraft.SquadSize).Single(number => team.OutfielderAt(number) == player);
        roster[jersey - 1].UpdatePlayerSlot(player);
        EndDrag();
        selectedPlayer = null;
        Refresh();
        StartCpuTurns();
    }

    public void ClickJersey(int jersey)
    {
        if (!CanInteract()) return;
        if (!draft.IsComplete)
        {
            if (selectedPlayer != null) Pick(selectedPlayer, jersey);
            return;
        }

        if (!CanRearrange) return;
        if (selectedJersey == 0)
        {
            selectedJersey = jersey;
            instructions.text = $"Select another jersey to swap with No. {jersey}.";
        }
        else
        {
            Swap(selectedJersey, jersey);
            selectedJersey = 0;
            Refresh();
        }
    }

    public void Swap(int first, int second)
    {
        if (!CanInteract() || !CanRearrange || !draft.SwapHumanJerseys(first, second)) return;
        foreach (int jersey in new[] { first, second })
        {
            var team = draft.Teams[0];
            if (CampaignDraft.IsGoalkeeperJersey(jersey)) roster[jersey - 1].UpdateGoalkeeperSlot(team.GoalkeeperAt(jersey));
            else roster[jersey - 1].UpdatePlayerSlot(team.OutfielderAt(jersey));
        }
        selectedJersey = 0;
        EndDrag();
        Refresh();
    }

    private void StartCpuTurns()
    {
        if (cpuRoutine == null && !draft.IsComplete && draft.CurrentTeamIndex != 0)
            cpuRoutine = StartCoroutine(PickCpuTurns());
    }

    private IEnumerator PickCpuTurns()
    {
        while (!draft.IsComplete && draft.CurrentTeamIndex != 0)
        {
            yield return new WaitForSecondsRealtime(CpuPickInterval);
            while (discardPrompt.IsOpen) yield return null;
            int acting = draft.CurrentTeamIndex;
            var context = draft.GetCpuPickContext();
            var decision = Task.Run(() => CampaignDraft.ChooseCpuPlayer(context));
            while (!decision.IsCompleted || discardPrompt.IsOpen) yield return null;
            if (decision.IsFaulted)
            {
                Debug.LogException(decision.Exception);
                instructions.text = "The CPU could not evaluate the available players.";
                break;
            }
            if (!draft.TryCpuPick(acting, decision.Result))
            {
                instructions.text = "The CPU could not select an available player.";
                break;
            }
            RefreshRival(acting);
            Refresh();
        }
        cpuRoutine = null;
    }

    private void Refresh()
    {
        bool complete = draft.IsComplete;
        for (int index = 1; index < draft.Teams.Count; index++)
            if (!rivalRows[index - 1].gameObject.activeSelf) RefreshRival(index);
        playerTable.SetActive(!complete);
        paging.SetActive(!complete);
        confirm.gameObject.SetActive(complete);
        confirm.interactable = !draft.IsConfirmed;
        if (complete)
        {
            if (reviewDeadline == 0) reviewDeadline = Time.unscaledTimeAsDouble + reviewSeconds;
            turn.text = draft.IsConfirmed ? "Roster confirmed" : "Review your roster";
            instructions.text = draft.IsConfirmed ? string.Empty
                : CanRearrange ? "Drag between matching positions or select two jerseys to swap." : "Roster editing time has ended.";
            RefreshTimer();
            return;
        }

        turn.text = draft.CurrentTeamIndex == 0 ? "Your pick" : $"{draft.Teams[draft.CurrentTeamIndex].Name} is picking";
        progress.text = $"Round {draft.Round}/{CampaignDraft.Rounds} · Pick {draft.PositionInRound}/{draft.Teams.Count}";
        instructions.text = draft.CurrentTeamIndex == 0
            ? "Drag a card to a jersey or double-click it to pick." : string.Empty;
        RefreshPool();
    }

    private bool CanRearrange => draft != null && draft.IsComplete && !draft.IsConfirmed && Time.unscaledTimeAsDouble < reviewDeadline;
    private bool CanInteract() => draft != null && !discardPrompt.IsOpen;
    private void Update()
    {
        if (draft != null && draft.IsComplete && !draft.IsConfirmed) RefreshTimer();
    }

    private void RefreshTimer()
    {
        int seconds = Math.Max(0, (int)Math.Ceiling(reviewDeadline - Time.unscaledTimeAsDouble));
        progress.text = draft.IsConfirmed ? "18 players confirmed" : $"{seconds / 60}:{seconds % 60:00} to rearrange";
        if (!draft.IsConfirmed && seconds == 0)
            instructions.text = "Roster editing time has ended. Confirm your roster.";
    }

    public void Confirm()
    {
        if (!CanInteract() || !draft.Confirm()) return;
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        Refresh();
    }

    public void Back()
    {
        if (setup == null)
        {
            MainMenuManager.ReturnToCampaignMenu();
            return;
        }
        EndDrag();
        discardPrompt.Show(() => CampaignSetupMenu.ReturnFromDraft(setup));
    }
}
