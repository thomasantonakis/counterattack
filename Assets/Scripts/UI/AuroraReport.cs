using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class AuroraReport : MonoBehaviour
{
    public RectTransform panel, header;
    public TMP_Text score, homeScorers, awayScorers, message;
    public Graphic[] homeAccents, awayAccents;
    public Row[] comparisons;
    public ScrollRect scroll;

    [System.Serializable]
    public class Row
    {
        public TMP_Text home, away;
        public RectTransform left, right;
        [System.NonSerialized] public float share;
    }

    public static readonly Color Mint = new Color32(113,255,224,255);
    public Color Home { get; private set; } = Mint;
    public Color Away { get; private set; } = Mint;

    void OnEnable() => Fit();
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
        foreach (var row in comparisons)
        {
            float a = First(row.home.text), b = First(row.away.text);
            row.share = a + b > 0 ? a / (a + b) : -1;
        }
        if (!Application.isPlaying) return;
        StopAllCoroutines();
        StartCoroutine(Reveal());
    }

    // Use the rounded quantities shown by the report, including possession percentages.
    static float First(string value)
    {
        float.TryParse(value.Split('/')[0].TrimEnd('%'), NumberStyles.Float,
            CultureInfo.CurrentCulture, out float result);
        return result;
    }

    IEnumerator Reveal()
    {
        for (float time = 0;; time += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0, 1, time / .65f);
            score.transform.localScale = Vector3.one * Mathf.Lerp(.78f, 1, t);
            foreach (var row in comparisons)
            {
                row.left.localScale = new Vector3(Mathf.Max(0, row.share) * t, 1, 1);
                row.right.localScale = new Vector3(row.share < 0 ? 0 : (1 - row.share) * t, 1, 1);
            }
            if (t >= 1) yield break;
            yield return null;
        }
    }
}
