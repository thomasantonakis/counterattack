using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class AuroraReport : MonoBehaviour
{
    public RectTransform panel, header;
    public TMP_Text score, homeScorers, awayScorers, message;
    public Graphic[] homeAccents, awayAccents;
    public Row[] comparisons;
    public ScrollRect scroll;

    public enum Metric
    {
        Shots, OnTarget, Blocked, Assists, GroundPasses, AerialPasses, Distance, Possession,
        GroundDuels, AirDuels, Yellow, Injuries, Recoveries, Dribbles, Tackles,
        Corners, OffTarget, Red, Goals = 19 // Preserve the serialized Goals ID.
    }

    [System.Serializable]
    public class Row
    {
        public TMP_Text home, away;
        public RectTransform left, right;
        public Metric metric;
        [System.NonSerialized] public float homeRate, awayRate;
    }

    public static readonly Color Mint = new Color32(113,255,224,255);
    public Color Home { get; private set; } = Mint;
    public Color Away { get; private set; } = Mint;

    private bool ratesReady;

    void OnEnable()
    {
        Fit();
        if (Application.isPlaying) BindBars();
    }
    void OnRectTransformDimensionsChange() => Fit();

    void Fit()
    {
        if (!panel) return;
        var size = ((RectTransform)transform).rect.size;
        float scale = Mathf.Min(size.x / 1680, size.y / 1080);
        if (scale <= 0) return;
        panel.localScale = Vector3.one * scale;
        panel.sizeDelta = size / scale;
        ResizeHeader();
    }

    void ResizeHeader()
    {
        float width = panel.sizeDelta.x * .34f;
        float Height(TMP_Text t) => t.GetPreferredValues(t.text, width, Mathf.Infinity).y;
        float lines = Mathf.Max(Height(homeScorers), Height(awayScorers));
        header.GetComponent<LayoutElement>().preferredHeight = 174 + Mathf.Max(50, lines);
    }

    static Color Accent(Color kit)
    {
        Color.RGBToHSV(kit, out float h, out float s, out _);
        Color accent = Color.HSVToRGB(h, Mathf.Min(.62f, s), 1);
        return accent.grayscale < .6f ? Color.Lerp(accent, Color.white, .34f) : accent;
    }

    public void Present(MatchManager.GameData data)
    {
        Fit();
        var settings = data?.gameSettings;
        Home = Accent(TokenKitCatalog.ResolveInstructionPalette(settings?.homeKit, Color.cyan, Color.white).Primary);
        Away = Accent(TokenKitCatalog.ResolveInstructionPalette(settings?.awayKit, new Color(1,.48f,.3f), Color.white).Primary);
        foreach (var graphic in homeAccents) graphic.color = Home;
        foreach (var graphic in awayAccents) graphic.color = Away;
        if (!Application.isPlaying) return;
        StopAllCoroutines();
        StartCoroutine(RevealScore());
        BindBars();
    }

    private void BindBars()
    {
        if (comparisons == null) return;
        foreach (var row in comparisons)
        {
            if (!row.left || !row.right) continue;
            // Room can open directly with the authored preview and no match data.
            // Capture its widths once, before the first animation resets them.
            if (!ratesReady)
            {
                row.homeRate = row.left.localScale.x;
                row.awayRate = row.right.localScale.x;
            }
            var target = row.left.GetComponentInParent<Selectable>(true);
            if (!target) continue;
            if (!target.TryGetComponent<BarReplay>(out var replay))
                replay = target.gameObject.AddComponent<BarReplay>();
            replay.Bind(row);
        }
        ratesReady = true;
    }

    // The existing labels and values remain serialized. Only split pairs, rates and
    // expected values need different formatting from the original match report.
    public void ShowComparisons(MatchManager.TeamStats home, MatchManager.TeamStats away)
    {
        foreach (var row in comparisons)
        {
            row.homeRate = ShowValue(row.metric, row.home, home, away);
            row.awayRate = ShowValue(row.metric, row.away, away, home);
            SetBars(row, 1);
        }
        ratesReady = true;
    }

    static float ShowValue(Metric metric, TMP_Text label, MatchManager.TeamStats team, MatchManager.TeamStats other)
    {
        if (team == null || other == null)
        {
            label.text = "";
            return 0;
        }

        float Rate(int made, int attempts, string counts)
        {
            float rate = attempts > 0 ? Mathf.Clamp01((float)made / attempts) : 0;
            label.text = attempts > 0 ? $"{counts}  {rate:0%}" : $"{counts}  —";
            return rate;
        }

        string Expected(int made, float expected)
        {
            float rounded = Mathf.Round(expected * 100f) / 100f;
            return $"{made} / {rounded:0.00}  ({made - rounded:+0.00;-0.00;0.00})";
        }

        switch (metric)
        {
            case Metric.Shots: label.text = team.totalShots.ToString(); break;
            case Metric.OnTarget: label.text = team.totalShotsOnTarget.ToString(); break;
            case Metric.Corners: label.text = team.totalCorners.ToString(); break;
            case Metric.Blocked: label.text = team.totalShotsBlocked.ToString(); break;
            case Metric.OffTarget: label.text = team.totalShotsOffTarget.ToString(); break;
            case Metric.Yellow: label.text = team.totalYellowCards.ToString(); break;
            case Metric.Red: label.text = team.totalRedCards.ToString(); break;
            case Metric.Injuries: label.text = team.totalInjuries.ToString(); break;
            case Metric.GroundPasses:
                return Rate(team.totalPassesCompleted, team.totalPassesAttempted,
                    $"{team.totalPassesCompleted}/{team.totalPassesAttempted}");
            case Metric.AerialPasses:
                return Rate(team.totalAerialPassesCompleted, team.totalAerialPassesAttempted,
                    $"{team.totalAerialPassesCompleted}/{team.totalAerialPassesTargeted}/{team.totalAerialPassesAttempted}");
            case Metric.GroundDuels:
                return Rate(team.totalGroundDuelsWon, team.totalGroundDuelsInvolved,
                    $"{team.totalGroundDuelsWon}/{team.totalGroundDuelsInvolved}");
            case Metric.AirDuels:
                return Rate(team.totalAerialChallengesWon, team.totalAerialChallengesInvolved,
                    $"{team.totalAerialChallengesWon}/{team.totalAerialChallengesInvolved}");
            case Metric.Possession:
                int total = team.totalPossessionWon + other.totalPossessionWon;
                return total > 0 ? (float)team.totalPossessionWon / total : .5f;
            case Metric.Goals: label.text = Expected(team.totalGoals, team.totalXGoals); break;
            case Metric.Recoveries: label.text = Expected(team.totalPossessionWon, team.totalXRecoveries); break;
            case Metric.Dribbles: label.text = Expected(team.totalDribblesMade, team.totalXDribbles); break;
            case Metric.Tackles: label.text = Expected(team.totalTacklesMade, team.totalXTackles); break;
        }
        return 0;
    }

    static void SetBars(Row row, float progress)
    {
        if (!row.left || !row.right) return;
        row.left.localScale = new Vector3(row.homeRate * progress, 1, 1);
        row.right.localScale = new Vector3(row.awayRate * progress, 1, 1);
    }

    // The authored row owns the hover area and follows the Stats tab's active state.
    private sealed class BarReplay : MonoBehaviour, IPointerEnterHandler
    {
        private Row row;
        private float elapsed;

        public void Bind(Row comparison)
        {
            row = comparison;
            Restart();
        }

        private void OnEnable() => Restart();
        public void OnPointerEnter(PointerEventData eventData) => Restart();

        private void Restart()
        {
            if (row == null) return;
            elapsed = 0;
            SetBars(row, 0);
        }

        private void Update()
        {
            const float duration = .65f;
            if (row == null || elapsed >= duration) return;
            elapsed += Time.unscaledDeltaTime;
            SetBars(row, Mathf.SmoothStep(0, 1, elapsed / duration));
        }
    }

    IEnumerator RevealScore()
    {
        for (float time = 0;; time += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0, 1, time / .65f);
            score.transform.localScale = Vector3.one * Mathf.Lerp(.78f, 1, t);
            if (t >= 1) yield break;
            yield return null;
        }
    }
}
