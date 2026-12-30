using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public sealed class GoalCelebration : MonoBehaviour
{
    [SerializeField] RectTransform timer, instructions, thinking, stats;
    [SerializeField] Texture2D plain, vertical, horizontal, sleeved, single, roma;

    readonly HashSet<string> delivered = new();
    readonly Queue<TokenKitPreset> pending = new();
    readonly Vector3[] corners = new Vector3[4];
    RawImage picture;
    Material palette;
    float elapsed;
    const float Duration = 4f;

    void OnEnable()
    {
        picture = GetComponent<RawImage>();
        picture.enabled = false;
        if (!palette) palette = new Material(picture.material);
        picture.material = palette;
        GameplayAudioEvents.GoalConfirmed += Celebrate;
    }

    void OnDisable()
    {
        GameplayAudioEvents.GoalConfirmed -= Celebrate;
        pending.Clear();
        Hide();
    }

    void OnDestroy()
    {
        if (palette) Destroy(palette);
    }

    void Celebrate(GameplayAudioEvents.GoalCue cue)
    {
        if (cue.Source.gameObject.scene != gameObject.scene || !delivered.Add(cue.IncidentId)) return;
        var settings = cue.Source.gameData?.gameSettings;
        if (settings == null) return;
        var kit = TokenKitCatalog.GetPresetByIdOrAlias(cue.HomeScored ? settings.homeKit : settings.awayKit);
        pending.Enqueue(kit ?? TokenKitCatalog.GetMatchStartingOutfieldKit(cue.HomeScored));
    }

    public Texture2D Artwork(TokenStyleFamily family) => family switch
    {
        TokenStyleFamily.VerticalStripes => vertical,
        TokenStyleFamily.HorizontalStripes => horizontal,
        TokenStyleFamily.Sleeved => sleeved,
        TokenStyleFamily.SingleStriped => single,
        TokenStyleFamily.Roma => roma,
        _ => plain
    };

    // Visible bounds measured in the original 1920 x 1080 transparent exports.
    public static Rect Crop(TokenStyleFamily family)
    {
        var (left, height) = family switch
        {
            TokenStyleFamily.VerticalStripes => (27, 860),
            TokenStyleFamily.HorizontalStripes => (0, 866),
            TokenStyleFamily.Sleeved => (0, 852),
            TokenStyleFamily.SingleStriped => (22, 852),
            TokenStyleFamily.Roma => (27, 866),
            _ => (23, 866)
        };
        return new Rect(left / 1920f, 0, 1109 / 1920f, height / 1080f);
    }

    public static Vector4 Stripe(TokenStyleDefinition style)
    {
        // The source already has Ajax's broad vertical stripe, including all folds.
        if (style.family != TokenStyleFamily.SingleStriped ||
            (Mathf.Approximately(style.stripeDirectionDegrees, 90) && Mathf.Approximately(style.stripeWidth, .7f)))
            return Vector4.zero;
        float angle = style.stripeDirectionDegrees * Mathf.Deg2Rad;
        return new Vector4(Mathf.Sin(angle), Mathf.Cos(angle), .24f * style.stripeWidth, 0);
    }

    public static void ApplyKit(Material material, TokenKitPreset kit, Texture2D plainArt)
    {
        var style = kit.Style;
        material.SetColor("_Body", style.bodyColor);
        material.SetColor("_Trim", style.family is TokenStyleFamily.SingleStriped or TokenStyleFamily.Roma
            ? style.accentColor : style.ringColor);
        material.SetVector("_Stripe", Stripe(style));
        // Horizontal styles store the five bands in top-to-bottom order.
        material.SetVector("_Pattern", new Vector4(
            style.family == TokenStyleFamily.VerticalStripes ? 1 : 0,
            style.family == TokenStyleFamily.HorizontalStripes ? 1 : 0,
            style.family == TokenStyleFamily.Roma ? 1 : 0, 0));
        material.SetColor("_Band0", style.leftStripeColor);
        material.SetColor("_Band1", style.leftMidStripeColor);
        material.SetColor("_Band2", style.centerStripeColor);
        material.SetColor("_Band3", style.rightMidStripeColor);
        material.SetColor("_Band4", style.rightStripeColor);
        material.SetColor("_Bottom", style.ringColor);
        material.SetColor("_Shorts", kit.ShortsColor);
        material.SetTexture("_Plain", plainArt);
        Vector2 offset = Crop(TokenStyleFamily.Plain).max - Crop(kit.Style.family).max;
        material.SetVector("_PlainOffset", new Vector4(offset.x, offset.y, 0, 0));
    }

    Rect BoundsOf(RectTransform panel)
    {
        panel.GetWorldCorners(corners);
        var parent = transform.parent;
        Vector2 min = parent.InverseTransformPoint(corners[0]);
        Vector2 max = parent.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    public static Rect Fit(Rect canvas, float right, float bottom, float top, float aspect, float seconds)
    {
        float width = Mathf.Clamp(right - canvas.xMin, 0, canvas.width);
        float height = Mathf.Clamp(top - bottom, 0, width / aspect);
        float progress = Mathf.Clamp01(Mathf.Min(seconds, Duration - seconds) / .5f);
        float y = Mathf.SmoothStep(canvas.yMin - height - 8, bottom, progress);
        return new Rect(canvas.xMin + (width - height * aspect) / 2, y, height * aspect, height);
    }

    void LateUpdate()
    {
        if (picture.enabled && (elapsed += Time.unscaledDeltaTime) >= Duration) Hide();
        if (!picture.enabled)
        {
            if (pending.Count == 0) return;
            var kit = pending.Dequeue();
            var source = Artwork(kit.Style.family);
            if (!source) return;
            ApplyKit(palette, kit, plain);
            picture.texture = source;
            picture.uvRect = Crop(kit.Style.family);
            picture.enabled = true;
            elapsed = 0;
        }

        Rect canvas = ((RectTransform)transform.parent).rect;
        float bottom = BoundsOf(instructions).yMax;
        float top = BoundsOf(timer).yMin;
        if (thinking.gameObject.activeInHierarchy)
        {
            Rect box = BoundsOf(thinking);
            if (box.center.y < canvas.center.y) bottom = Mathf.Max(bottom, box.yMax);
            else top = Mathf.Min(top, box.yMin);
        }
        float right = stats.gameObject.activeInHierarchy ? BoundsOf(stats).xMin : canvas.xMax;
        Rect uv = picture.uvRect;
        float aspect = picture.texture.width * uv.width / (picture.texture.height * uv.height);
        var area = Fit(canvas, right, bottom + 8, top, aspect, elapsed);
        picture.rectTransform.sizeDelta = area.size;
        picture.rectTransform.anchoredPosition = area.position - canvas.min;
    }

    void Hide()
    {
        if (!picture) return;
        picture.enabled = false;
        picture.texture = null;
    }
}
