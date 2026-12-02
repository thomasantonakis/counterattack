using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CampaignBracketView : MonoBehaviour
{
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private RectTransform tieTemplate;
    [SerializeField] private RectTransform lineTemplate;
    [SerializeField] private TMP_Text roundTemplate;

    private readonly List<GameObject> generated = new();
    private const float Width = 1362f;
    private const float CardWidth = 133f;
    private const float RowPitch = 77f;

    public void Show(CampaignHubData data)
    {
        gameObject.SetActive(true);
        foreach (var old in generated)
        {
            old.SetActive(false);
            Destroy(old);
        }
        generated.Clear();

        var rounds = data.MatchDays.Where(day => day.Leg == 1 && day.Stage != CampaignStage.ThirdPlace
            && day.Fixtures.Any(fixture => fixture.TieId.HasValue)).ToArray();
        var final = rounds.LastOrDefault(day => day.Stage == CampaignStage.Final)?.Fixtures.FirstOrDefault();
        if (final?.TieId == null)
        {
            Round("No cup bracket is saved.", Width / 2, 0, Width);
            return;
        }

        var fixtures = rounds.SelectMany((day, round) => day.Fixtures.Select(fixture => (fixture, day, round)))
            .Where(entry => entry.fixture.TieId.HasValue)
            .ToDictionary(entry => entry.fixture.TieId.Value);
        var returnLegs = data.MatchDays.Where(day => day.Leg == 2).SelectMany(day => day.Fixtures)
            .Where(fixture => fixture.TieId.HasValue).ToDictionary(fixture => fixture.TieId.Value);
        int outer = Mathf.Max(1, rounds.Length - 1);
        float spacing = (Width - CardWidth) / (outer * 2);
        var placements = new Dictionary<int, Vector2>();

        float sideHeight = Mathf.Pow(2, outer - 1) * RowPitch;
        const float top = 43;
        float finalY = top + sideHeight / 2;

        void Place(CampaignEntrant entrant, int side, int parentRound, float center, float span)
        {
            if (entrant.Kind != CampaignEntrantKind.Winner || !fixtures.TryGetValue(entrant.Index, out var item)
                || item.round >= parentRound) return;

            float x = Width / 2 + side * (rounds.Length - 1 - item.round) * spacing;
            placements[entrant.Index] = new Vector2(x, center);
            Place(item.fixture.Home, side, item.round, center - span / 4, span / 2);
            Place(item.fixture.Away, side, item.round, center + span / 4, span / 2);
        }

        Place(final.Home, -1, rounds.Length - 1, finalY, sideHeight);
        Place(final.Away, 1, rounds.Length - 1, finalY, sideHeight);
        var finalPosition = new Vector2(Width / 2, finalY);
        placements[final.TieId.Value] = finalPosition;
        for (int round = 0; round < rounds.Length - 1; round++)
        {
            float offset = (rounds.Length - 1 - round) * spacing;
            Round(CampaignHubData.RoundName(rounds[round].Stage), Width / 2 - offset, 6, CardWidth);
            Round(CampaignHubData.RoundName(rounds[round].Stage), Width / 2 + offset, 6, CardWidth);
        }
        Round("Final", Width / 2, 6, CardWidth);

        foreach (var (id, position) in placements)
        {
            var fixture = fixtures[id].fixture;
            Connect(fixture.Home, position);
            Connect(fixture.Away, position);
        }
        foreach (var (id, position) in placements)
        {
            returnLegs.TryGetValue(id, out var secondLeg);
            Tie(data, fixtures[id].fixture, secondLeg, position);
        }

        var thirdPlace = data.MatchDays.FirstOrDefault(day => day.Stage == CampaignStage.ThirdPlace)?.Fixtures.FirstOrDefault();
        if (thirdPlace != null)
        {
            Round("Third Place", Width / 2, finalY + 67, CardWidth);
            Tie(data, thirdPlace, null, finalPosition + new Vector2(0, 112));
        }
        float height = Mathf.Max(top + sideHeight, finalY + (thirdPlace == null ? 42 : 150));
        scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        scroll.StopMovement();
        scroll.content.anchoredPosition = Vector2.zero;

        void Connect(CampaignEntrant source, Vector2 destination)
        {
            if (source.Kind != CampaignEntrantKind.Winner || !placements.TryGetValue(source.Index, out var from)) return;
            float direction = Mathf.Sign(destination.x - from.x);
            float edge = from.x + direction * CardWidth / 2;
            float target = destination.x - direction * CardWidth / 2;
            float elbow = (edge + target) / 2;
            Line(Mathf.Min(edge, elbow), from.y, Mathf.Abs(edge - elbow), 2f);
            Line(elbow - 1, Mathf.Min(from.y, destination.y), 2f, Mathf.Abs(from.y - destination.y));
            Line(Mathf.Min(elbow, target), destination.y, Mathf.Abs(target - elbow), 2f);
        }
    }

    public void Hide() => gameObject.SetActive(false);

    private void Tie(CampaignHubData data, CampaignFixture fixture, CampaignFixture second, Vector2 position)
    {
        var card = Add(tieTemplate, position.x - CardWidth / 2, position.y - 28, CardWidth, 56);
        Write("Home", "Home score", fixture.Home, fixture.HomeTeam, fixture.HomeGoals, second?.AwayGoals);
        Write("Away", "Away score", fixture.Away, fixture.AwayTeam, fixture.AwayGoals, second?.HomeGoals);

        void Write(string name, string score, CampaignEntrant entrant, int? team, int? firstGoals, int? secondGoals)
        {
            string label = team.HasValue ? data.Teams[team.Value] : entrant.Kind == CampaignEntrantKind.GroupPlace
                ? $"{(char)('A' + entrant.Index)}{entrant.Place} · {(entrant.Place == 1 ? "Winner" : "Runner-up")}"
                : data.EntrantName(entrant);
            card.Find(name).GetComponent<TMP_Text>().text = label;
            card.Find(score).GetComponent<TMP_Text>().text = second == null ? firstGoals?.ToString() ?? ""
                : $"{firstGoals?.ToString() ?? "–"}/{secondGoals?.ToString() ?? "–"}";
        }
    }

    private void Round(string title, float center, float top, float width) =>
        Add(roundTemplate.rectTransform, center - width / 2, top, width, 35).GetComponent<TMP_Text>().text = title;

    private void Line(float left, float top, float width, float height)
    {
        if (width > 0 && height > 0) Add(lineTemplate, left, top, width, height);
    }

    private RectTransform Add(RectTransform template, float x, float y, float width, float height)
    {
        var element = Instantiate(template, scroll.content, false);
        element.anchoredPosition = new Vector2(x, -y);
        element.sizeDelta = new Vector2(width, height);
        element.gameObject.SetActive(true);
        generated.Add(element.gameObject);
        return element;
    }
}
