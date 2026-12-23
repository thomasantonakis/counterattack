using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class PostMatchRatingView : MonoBehaviour
{
    [Serializable] public sealed class PlayerRow { public Button button; public TMP_Text rank, player, team, rating; }
    [SerializeField] private PlayerRow[] rows;
    [SerializeField] private TMP_Text pageLabel, detail;
    [SerializeField] private Button previous, next;
    private readonly List<(Button button, UnityAction callback)> listeners = new();
    private IReadOnlyList<PostMatchRatingData.Row> players = Array.Empty<PostMatchRatingData.Row>();
    private MatchManager.GameData data;
    [Serializable]
    public sealed class Column
    {
        public TMP_Text heading;
        public PlayerRow[] slots;
    }
    [SerializeField] private Column home, away;
    private readonly Dictionary<Button, PostMatchRatingData.Row> displayed = new();
    private PostMatchRatingData.Row selected;
    private PostMatchRatingData.Row[] extra = Array.Empty<PostMatchRatingData.Row>();
    private int page;

    public void ConfigureColumns(Column left, Column right) { home = left; away = right; }
    private bool HasColumns => home?.heading != null && away?.heading != null;
    public void Configure(PlayerRow[] authoredRows, TMP_Text paging, TMP_Text breakdown, Button before, Button after)
    { rows = authoredRows; pageLabel = paging; detail = breakdown; previous = before; next = after; }
    public void Show(MatchManager.GameData match, IReadOnlyList<RoomTokenSnapshot> roster)
    {
        data = match; players = PostMatchRatingData.BuildForMatch(match, roster); page = 0;
        selected = players.FirstOrDefault();
        // Keep legacy entries with unknown team identity accessible outside the team lists.
        extra = HasColumns ? players.Where(p => p.Side == "Unassigned").ToArray() : players.ToArray();
        Bind(); Render();
    }
    private void OnEnable() { Bind(); Render(); }
    private void OnDisable() => Unbind();
    private void Bind()
    {
        Unbind();
        if (rows == null) return;
        BindRows(rows);
        if (HasColumns) { BindRows(home.slots); BindRows(away.slots); }
        Listen(previous, () => { page = Math.Max(0, page - 1); Render(); });
        Listen(next, () => { page++; Render(); });
    }

    private void BindRows(PlayerRow[] items)
    {
        foreach (var row in items)
            Listen(row.button, () =>
            {
                if (!displayed.TryGetValue(row.button, out var player)) return;
                selected = player;
                Render();
            });
    }
    private void Listen(Button button, UnityAction callback)
    { if (button == null) return; button.onClick.AddListener(callback); listeners.Add((button, callback)); }
    private void Unbind()
    { foreach (var listener in listeners) if (listener.button != null) listener.button.onClick.RemoveListener(listener.callback); listeners.Clear(); }
    private void Render()
    {
        if (rows == null || rows.Length == 0 || pageLabel == null) return;
        displayed.Clear();
        if (HasColumns)
        {
            var report = GetComponentInParent<AuroraReport>(true);
            home.heading.text = data?.gameSettings?.homeTeamName ?? "Home";
            away.heading.text = data?.gameSettings?.awayTeamName ?? "Away";
            home.heading.color = report ? report.Home : Color.white;
            away.heading.color = report ? report.Away : Color.white;
            // BuildForMatch has already ranked the players, including NR and tie breaks.
            RenderRows(home.slots, players.Where(p => p.Side == "Home"), 0);
            RenderRows(away.slots, players.Where(p => p.Side == "Away"), 0);
        }
        int pages = Math.Max(1, (extra.Length + rows.Length - 1) / rows.Length);
        page = Math.Clamp(page, 0, pages - 1);
        RenderRows(rows, extra.Skip(page * rows.Length), page * rows.Length);
        pageLabel.transform.parent.gameObject.SetActive(extra.Length > rows.Length);
        pageLabel.text = $"{extra.Length} players · Page {page + 1}/{pages}";
        previous.interactable = page > 0;
        next.interactable = page + 1 < pages;
        detail.text = selected == null ? "No player statistics recorded."
            : selected.Name + " · " + selected.DisplayRating + "\n" + selected.Breakdown;
    }

    private void RenderRows(PlayerRow[] slots, IEnumerable<PostMatchRatingData.Row> source, int offset)
    {
        int i = 0;
        foreach (var player in source.Take(slots.Length))
        {
            var row = slots[i];
            row.button.gameObject.SetActive(true);
            displayed[row.button] = player;
            row.rank.text = (offset + i + 1).ToString();
            row.player.text = player.Jersey > 0 ? player.Jersey + "  " + player.Name : player.Name;
            if (row.team) row.team.text = player.Side == "Home" ? data?.gameSettings?.homeTeamName ?? "Home"
                : player.Side == "Away" ? data?.gameSettings?.awayTeamName ?? "Away" : "Unassigned";
            row.rating.text = player.DisplayRating;
            row.button.targetGraphic.color = HasColumns
                ? (player == selected ? new Color(.12f,.36f,.38f) : i % 2 == 0 ? new Color(.15f,.14f,.23f) : new Color(.11f,.10f,.19f))
                : (player == selected ? new Color(.83f,.91f,.95f) : i % 2 == 0 ? new Color(.92f,.95f,.97f) : new Color(.97f,.98f,.99f));
            i++;
        }
        for (; i < slots.Length; i++) slots[i].button.gameObject.SetActive(false);
    }
}
