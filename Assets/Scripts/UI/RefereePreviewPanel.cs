using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class RefereePreviewPanel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    private const string YellowKitId = "gk6";
    // Default yellow authored on the offline referee preview.
    private static readonly Color OfflineYellow = new Color32(239, 231, 124, 255);
    // Light blue, pink, green, orange, black.
    private static readonly string[] AlternativeKitIds = { "gk4", "gk5", "gk2", "gk3", "gk1" };

    [SerializeField] private CanvasGroup visibility;
    [SerializeField] private TMP_Text refereeName;
    [SerializeField] private TMP_Text leniencyValue;
    [SerializeField] private Image leniencyBadge;
    [SerializeField] private RefereePreviewCard previewCard;
    [SerializeField] private MatchManager match;
    [SerializeField] private RoomInspectionCard roomInspection;
    [SerializeField] private DraftManager draft;

    private string displayedSetting;
    private (string home, string away, string homeKeeper, string awayKeeper, string refereeKit) displayedKits;
    private Image background;
    private TokenKitInstructionPalette defaultPalette;
    private bool initialized;
    private bool hasReferee;
    private bool hovered;

    private void Awake() => Refresh();
    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        // Both managers expose the settings used by the local, online and spectator views.
        var roomSettings = match != null ? match.gameData?.gameSettings : null;
        var draftSettings = draft != null ? draft.currentSettings : null;
        string setting = roomSettings?.referee ?? draftSettings?.referee;
        RefreshPalette(roomSettings != null
            ? (roomSettings.homeKit, roomSettings.awayKit, roomSettings.homeGKKit, roomSettings.awayGKKit, roomSettings.refereeKit)
            : (draftSettings?.homeKit, draftSettings?.awayKit, draftSettings?.homeGKKit, draftSettings?.awayGKKit, null));

        if (initialized && setting == displayedSetting) return;
        initialized = true;
        displayedSetting = setting;
        hasReferee = TryReadReferee(setting, out string label, out string country, out int leniency);
        visibility.alpha = hasReferee ? 1f : 0f;
        visibility.blocksRaycasts = hasReferee;
        if (!hasReferee)
        {
            if (roomInspection != null) roomInspection.CloseReferee();
            else previewCard.gameObject.SetActive(false);
            return;
        }

        refereeName.text = label;
        leniencyValue.text = leniency.ToString(CultureInfo.InvariantCulture);
        leniencyBadge.color = MatchStatsUI.GetInspectionAttributeColor(leniency);
        previewCard.Display(label, country, leniency);
        if (roomInspection == null) previewCard.gameObject.SetActive(hovered);
    }

    private void RefreshPalette((string home, string away, string homeKeeper, string awayKeeper, string refereeKit) kits)
    {
        if (kits == displayedKits) return;
        displayedKits = kits;
        if (background == null)
        {
            background = GetComponent<Image>();
            defaultPalette = new TokenKitInstructionPalette(background.color, refereeName.color);
        }

        string kit = ResolveRoomKit(kits.home, kits.away, kits.homeKeeper, kits.awayKeeper, kits.refereeKit);
        var preset = TokenKitCatalog.GetPresetByIdOrAlias(kit);
        var palette = preset == null ? defaultPalette : TokenKitCatalog.GetInstructionPalette(preset.Style);
        background.color = palette.Primary;
        refereeName.color = palette.Secondary;
    }

    internal static string SelectOfflineKit(string home, string away, string homeKeeper, string awayKeeper) =>
        SelectKit(home, away, homeKeeper, awayKeeper, OfflineYellow);

    public static string ResolveRoomKit(string homeId, string awayId, string homeKeeperId, string awayKeeperId, string preferred)
    {
        var home = TokenKitCatalog.GetPresetByIdOrAlias(homeId);
        var away = TokenKitCatalog.GetPresetByIdOrAlias(awayId);
        string homeKeeper = TokenKitCatalog.GetPresetByIdOrAlias(homeKeeperId)?.Id;
        string awayKeeper = TokenKitCatalog.GetPresetByIdOrAlias(awayKeeperId)?.Id;

        bool IsEligible(string id)
        {
            if (id == null || id == homeKeeper || id == awayKeeper
                || id == home?.Id || id == away?.Id
                || (id != YellowKitId && System.Array.IndexOf(AlternativeKitIds, id) < 0))
            {
                return false;
            }

            var preset = TokenKitCatalog.GetPresetByIdOrAlias(id);
            return preset != null
                && !TokenKitCatalog.GetSimilarityBreakdown(preset, home).IsClash
                && !TokenKitCatalog.GetSimilarityBreakdown(preset, away).IsClash
                && (id != YellowKitId
                    || (!ClashesWithYellow(home, OfflineYellow) && !ClashesWithYellow(away, OfflineYellow)));
        }

        string preferredId = TokenKitCatalog.GetPresetByIdOrAlias(preferred)?.Id;
        if (IsEligible(preferredId)) return preferredId;
        if (IsEligible(YellowKitId)) return YellowKitId;
        return System.Array.Find(AlternativeKitIds, IsEligible);
    }

    private static string SelectKit(string homeId, string awayId, string homeKeeperId, string awayKeeperId, Color yellow)
    {
        var home = TokenKitCatalog.GetPresetByIdOrAlias(homeId);
        var away = TokenKitCatalog.GetPresetByIdOrAlias(awayId);
        string homeKeeper = TokenKitCatalog.GetPresetByIdOrAlias(homeKeeperId)?.Id;
        string awayKeeper = TokenKitCatalog.GetPresetByIdOrAlias(awayKeeperId)?.Id;
        bool IsAvailable(string id) => id != homeKeeper && id != awayKeeper;
        if (IsAvailable(YellowKitId) && !ClashesWithYellow(home, yellow) && !ClashesWithYellow(away, yellow))
            return YellowKitId;

        string leastSimilar = null;
        float lowestClash = float.PositiveInfinity;
        foreach (string id in AlternativeKitIds)
        {
            if (!IsAvailable(id)) continue;
            var candidate = TokenKitCatalog.GetPresetByIdOrAlias(id);
            if (candidate == null) continue;
            var homeClash = TokenKitCatalog.GetSimilarityBreakdown(candidate, home);
            var awayClash = TokenKitCatalog.GetSimilarityBreakdown(candidate, away);
            if (!homeClash.IsClash && !awayClash.IsClash) return id;

            float clash = Mathf.Max(PeakSimilarity(homeClash), PeakSimilarity(awayClash));
            if (clash >= lowestClash) continue;
            leastSimilar = id;
            lowestClash = clash;
        }

        return leastSimilar ?? YellowKitId;
    }

    private static bool ClashesWithYellow(TokenKitPreset kit, Color yellow)
    {
        if (kit == null) return false;
        Color primary = kit.Style.bodyColor;
        if (TokenKitCatalog.GetColorSimilarity(yellow, primary) > TokenKitCatalog.KitComponentClashThreshold)
            return true;

        // Compare hue as well so saturated gold and yellow kits (such as Brazil) also conflict.
        Color.RGBToHSV(yellow, out float yellowHue, out _, out _);
        Color.RGBToHSV(primary, out float hue, out float saturation, out float value);
        return saturation >= .2f && value >= .5f && Mathf.Abs(hue - yellowHue) <= .035f;
    }

    private static float PeakSimilarity(TokenKitSimilarityBreakdown similarity) =>
        Mathf.Max(similarity.OverallScore, Mathf.Max(similarity.BodyColorSimilarity, similarity.TopFaceSimilarity));

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        if (roomInspection == null && hasReferee) previewCard.gameObject.SetActive(true);
    }

    public void OnPointerExit(PointerEventData eventData) => ClearHover();
    private void OnDisable() => ClearHover();

    private void ClearHover()
    {
        hovered = false;
        if (roomInspection == null && previewCard != null) previewCard.gameObject.SetActive(false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && eventData.clickCount == 2)
            TryToggleRoomPreview();
    }

    public bool TryToggleRoomPreview(Vector2? boardPointer = null)
    {
        if (!isActiveAndEnabled || (!hovered && !(boardPointer.HasValue
            && MainRefereeToken.Instance?.IsHovered(boardPointer.Value) == true)) || !hasReferee || roomInspection == null
            || RoomInputOwnership.ReservePauseEscape || RulesViewer.IsOpen
            || GameInputManager.IsPresentationModalActive) return false;

        roomInspection.ToggleReferee();
        return true;
    }

    public static bool TryReadReferee(string setting, out string label, out string country, out int leniency)
    {
        label = country = string.Empty;
        leniency = 0;
        int separator = setting?.LastIndexOf(" - ", StringComparison.Ordinal) ?? -1;
        if (separator < 0 || !int.TryParse(setting.AsSpan(separator + 3), NumberStyles.None,
                CultureInfo.InvariantCulture, out leniency) || leniency is < 2 or > 5) return false;

        label = setting.Substring(0, separator);
        country = label switch
        {
            "Webster" => "Scotland",
            "Castolo" => "Brazil",
            "Bakker" => "Netherlands",
            "Read" => "England",
            _ => string.Empty
        };
        return country.Length > 0;
    }
}
