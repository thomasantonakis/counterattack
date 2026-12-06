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
    private const int PoolRowCount = 24;
    private const float RowPitch = 72;
    private static CampaignSetup pendingSetup;
    private static Action pendingReturn;
    private Action returnFromDraft;
    private static readonly string[] HeadingNames = { "NameHeader", "NatHeader", "PaceHeader", "DrHeader", "H/AHeader",
        "HPHeader", "ResHeader", "Sh/SvHeader", "Tac/HanHeader" };
    private static readonly string[] HeadingLabels = { "Name", "Nat", "Pac", "Drb", "Hea", "HP", "Res", "Sht", "Tck" };
    private static readonly string[] FilterNames = { "NameFilter", "NatFilter", "PaceFilter", "DrFilter", "H/AFilter",
        "HPFilter", "ResFilter", "Sh/SvFilter", "Tac/HanFilter" };
    private static readonly string[] Cells = { "PaceCell", "DrCell", "H/ACell", "HPCell", "ResCell", "Sh/SvCell", "Tac/HanCell" };

    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text humanName;
    [SerializeField] private TMP_Text turn;
    [SerializeField] private TMP_Text progress;
    [SerializeField] private TMP_Text instructions;
    [SerializeField] private TMP_Text dragLabel;
    [SerializeField] private Button confirm;
    [SerializeField] private GameObject playerTable;
    [SerializeField] private Transform poolTemplate;
    [SerializeField] private Transform rivalTemplate;
    [SerializeField] private PlayerSlotDropHandler[] roster;
    [SerializeField] private MenuConfirmation discardPrompt;
    [SerializeField] private Transform humanAveragePanel;
    [SerializeField] private ScrollRect poolScroll;

    private CampaignSaveStore saveStore;
    private CampaignSetup setup;
    private CampaignDraft draft;
    private Transform[] poolRows;
    private Transform[] rivalRows;
    private Player selectedPlayer;
    private int selectedJersey;
    private readonly Dictionary<string, string> filters = new();
    private FreeDraftTableFilterField[] filterFields;
    private Player[] filteredPool = Array.Empty<Player>();
    private int sortColumn = -1;
    private bool ascending;
    private Coroutine cpuRoutine;
    private const float CpuPickInterval = 0.06f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCampaign()
    {
        pendingSetup = null;
        pendingReturn = null;
    }

    public static void Open(CampaignSetup config, Action onDiscard = null)
    {
        if (!CampaignDraft.NeedsDraft(config.Format)) return;
        pendingSetup = config;
        pendingReturn = onDiscard;
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        SceneManager.LoadScene(SceneName);
    }

    private void Start()
    {
        setup = pendingSetup;
        returnFromDraft = pendingReturn;
        pendingSetup = null;
        pendingReturn = null;
        if (setup == null)
        {
            turn.text = "Open Campaign Draft from Campaign Setup.";
            playerTable.SetActive(false);
            confirm.gameObject.SetActive(false);
            return;
        }

        if (OfflineContentAccess.Enabled && setup.TeamCount > CampaignSetupRules.AvailableTeamCapacity())
        {
            turn.text = "The available draft pool changed. Return to Campaign Setup.";
            playerTable.SetActive(false);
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
        poolRows = Enumerable.Range(0, PoolRowCount).Select(_ => CreateRow(poolTemplate)).ToArray();
        rivalRows = new Transform[draft.Teams.Count];
        foreach (int teamIndex in draft.FirstRoundOrder)
            if (teamIndex != CampaignDraft.HumanTeamIndex)
                rivalRows[teamIndex] = CreateRow(rivalTemplate);
        BindFilters();
        poolScroll.onValueChanged.AddListener(_ => RenderPoolRows());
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

    private void BindFilters()
    {
        var row = playerTable.transform.Find("FilterRow");
        var columns = DraftManager.FreeDraftFilterOrder;
        filterFields = new FreeDraftTableFilterField[columns.Length];
        for (int index = 0; index < columns.Length; index++)
        {
            string key = columns[index];
            bool numeric = index >= 2;
            string initial = numeric ? ">=1" : string.Empty;
            filters[key] = initial;
            var field = NamedChild(row, FilterNames[index]).GetComponent<FreeDraftTableFilterField>();
            field.Configure(UpdateFilter, FocusAdjacentFilter, key, numeric, initial, numeric ? ">=1" : "Filter");
            filterFields[index] = field;
        }
    }

    private void UpdateFilter(string column, string value)
    {
        filters[column] = value;
        ResetPoolScroll();
    }

    private void FocusAdjacentFilter(string column, int direction)
    {
        int index = Array.IndexOf(DraftManager.FreeDraftFilterOrder, column);
        filterFields[(index + direction + filterFields.Length) % filterFields.Length].FocusInput();
    }

    public void SortBy(int column)
    {
        if (sortColumn != column)
        {
            sortColumn = column;
            ascending = false;
        }
        else if (!ascending)
            ascending = true;
        else
            sortColumn = -1;

        var header = playerTable.transform.Find("HeaderRow");
        for (int index = 0; index < HeadingNames.Length; index++)
            NamedChild(header, HeadingNames[index]).GetComponentInChildren<TMP_Text>().text =
                HeadingLabels[index] + (sortColumn == index ? ascending ? " ^" : " v" : string.Empty);
        ResetPoolScroll();
    }

    private void ResetPoolScroll()
    {
        selectedPlayer = null;
        poolScroll.StopMovement();
        poolScroll.content.anchoredPosition = Vector2.zero;
        RefreshPool();
    }

    private void RefreshPool()
    {
        if (draft == null || draft.IsComplete) return;
        var candidates = draft.Available.Select(DraftManager.FreeDraftCandidateView.FromPlayer)
            .Where(candidate => DraftManager.CandidateMatchesFreeDraftFilters(candidate, key => filters[key]));
        var sorted = sortColumn < 0
            ? DraftManager.SortFreeDraftCandidatesByDefault(candidates)
            : DraftManager.SortFreeDraftCandidates(candidates, DraftManager.FreeDraftFilterOrder[sortColumn], ascending);
        filteredPool = sorted.Select(candidate => candidate.SourcePlayer).ToArray();
        var content = poolScroll.content;
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            Mathf.Max(poolScroll.viewport.rect.height, filteredPool.Length * RowPitch));
        RenderPoolRows();
    }

    private void RenderPoolRows()
    {
        if (poolRows == null) return;
        int first = Mathf.Max(0, Mathf.FloorToInt(poolScroll.content.anchoredPosition.y / RowPitch));
        for (int index = 0; index < poolRows.Length; index++)
        {
            var row = (RectTransform)poolRows[index];
            int poolIndex = first + index;
            row.gameObject.SetActive(poolIndex < filteredPool.Length);
            if (poolIndex >= filteredPool.Length) continue;
            row.anchoredPosition = new Vector2(0, -poolIndex * RowPitch);
            var player = filteredPool[poolIndex];
            var target = row.GetComponent<CampaignDraftTarget>();
            if (target.Player == player) continue;
            target.Player = player;
            WriteCell(row, "NameCell", player.Name);
            WriteCell(row, "NatCell", DraftManager.AbbreviateNationality(player.Country));
            for (int stat = 0; stat < Cells.Length; stat++)
                WriteCell(row, Cells[stat], Attribute(player, stat).ToString(), Attribute(player, stat));
        }
    }

    private void RefreshRival(int teamIndex)
    {
        var team = draft.Teams[teamIndex];
        var row = rivalRows[teamIndex];
        row.gameObject.SetActive(true);
        WriteAverage(row, team.Name, team);
        WriteCell(row, "PicksCell", $"{team.Picks}/{CampaignDraft.Rounds}");
    }

    private static void WriteAverage(Transform row, string label, CampaignDraft.Team team)
    {
        WriteCell(row, "NameCell", label);
        WriteCell(row, "NatCell", string.Empty);
        for (int stat = 0; stat < Cells.Length; stat++)
        {
            float average = team.Picks == 0 ? 0f : (float)team.Outfielders.Average(player => Attribute(player, stat));
            WriteCell(row, Cells[stat], team.Picks == 0 ? "—" : average.ToString("0.0", CultureInfo.InvariantCulture), average);
        }
    }

    private static Transform NamedChild(Transform parent, string name) =>
        parent.Cast<Transform>().First(child => child.name == name);

    private static int Attribute(Player player, int index) => index switch
    {
        0 => player.Pace, 1 => player.Dribbling, 2 => player.Heading, 3 => player.HighPass,
        4 => player.Resilience, 5 => player.Shooting, _ => player.Tackling
    };

    private static void WriteCell(Transform row, string name, string text, float rating = 0f)
    {
        var cell = NamedChild(row, name);
        cell.GetComponentInChildren<TMP_Text>(true).text = text;
        var badge = cell.Find("Badge");
        if (badge != null)
            badge.GetComponent<Image>().color = rating > 0 ? MatchStatsUI.GetInspectionAttributeColor(rating) : Color.clear;
    }

    internal void BeginDrag(Player player, PointerEventData pointer)
    {
        if (!CanInteract() || draft.IsComplete || draft.CurrentTeamIndex != 0 || player == null) return;
        dragLabel.text = player.Name;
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

    internal bool CanDragRosterSlot(int jersey) => CanInteract() && !draft.IsConfirmed && draft.HasHumanPlayerAt(jersey);

    internal bool CanSwap(int first, int second) => CanInteract() && draft.CanSwapHumanJerseys(first, second);

    internal bool CanPick(Player player, int jersey) => CanInteract() && player != null
        && draft.CurrentTeamIndex == CampaignDraft.HumanTeamIndex && !CampaignDraft.IsGoalkeeperJersey(jersey)
        && !draft.HasHumanPlayerAt(jersey) && draft.Available.Contains(player);

    public void Swap(int first, int second)
    {
        if (!CanInteract() || !draft.SwapHumanJerseys(first, second)) return;
        roster[second - 1].SwapSlotData(roster[first - 1].gameObject);
        selectedJersey = 0;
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
            if (!rivalRows[index].gameObject.activeSelf) RefreshRival(index);
        playerTable.SetActive(!complete);
        DraftManager.UpdateTeamAverages(roster, humanAveragePanel);
        confirm.gameObject.SetActive(complete);
        confirm.interactable = !draft.IsConfirmed;
        if (complete)
        {
            turn.text = draft.IsConfirmed ? "Roster confirmed" : "Review your roster";
            progress.text = "18 players";
            instructions.text = draft.IsConfirmed ? string.Empty
                : "Drag between matching positions or select two jerseys to swap.";
            return;
        }

        turn.text = draft.CurrentTeamIndex == 0 ? "Your pick" : $"{draft.Teams[draft.CurrentTeamIndex].Name} is picking";
        progress.text = $"Round {draft.Round}/{CampaignDraft.Rounds} · Pick {draft.PositionInRound}/{draft.Teams.Count}";
        instructions.text = draft.CurrentTeamIndex == 0
            ? "Drag a card to a jersey or double-click it to pick." : string.Empty;
        RefreshPool();
    }

    private bool CanRearrange => draft != null && draft.IsComplete && !draft.IsConfirmed;
    private bool CanInteract() => draft != null && !discardPrompt.IsOpen;

    public void Confirm()
    {
        if (!confirm.interactable || !CanInteract() || (!draft.IsConfirmed && !draft.Confirm())) return;
        try
        {
            var slot = (saveStore ??= new CampaignSaveStore()).Create(setup, draft, out var save);
            confirm.interactable = false;
            CampaignSession.Open(slot, save);
        }
        catch (Exception error) when (CampaignSaveStore.IsSaveError(error))
        {
            instructions.text = error is System.IO.InvalidDataException && OfflineContentAccess.Enabled
                ? error.Message : "Could not save campaign. Select Confirm to retry.";
            Debug.LogWarning(error.Message);
        }
    }

    public void Back()
    {
        if (setup == null)
        {
            MainMenuManager.ReturnToCampaignMenu();
            return;
        }
        EndDrag();
        discardPrompt.Show(returnFromDraft ?? (() => CampaignSetupMenu.ReturnFromDraft(setup)));
    }
}
