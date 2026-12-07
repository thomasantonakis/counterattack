using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(TMP_Dropdown))]
public sealed class KitDropdownPreview : MonoBehaviour
{
    [SerializeField] private RectTransform captionThumbnail;
    [SerializeField] private RectTransform itemThumbnail;
    [SerializeField] private TMP_Text captionStatus;
    [SerializeField] private TMP_Text itemStatus;

    private TMP_Dropdown dropdown;
    private IReadOnlyList<TokenKitPreset> presets;
    private int firstKitIndex;
    private string sampleNumber;
    private TMP_FontAsset numberFont;
    private Transform paintedPopup;
    private int paintedValue = -1;

    internal static void Bind(TMP_Dropdown dropdown, IReadOnlyList<TokenKitPreset> presets,
        string sampleNumber, int firstKitIndex = 0)
    {
        if (dropdown == null || !dropdown.TryGetComponent(out KitDropdownPreview preview)) return;

        preview.dropdown = dropdown;
        preview.presets = presets;
        preview.firstKitIndex = firstKitIndex;
        preview.sampleNumber = sampleNumber;
        if (preview.numberFont == null)
            preview.numberFont = preview.itemThumbnail.GetComponentInChildren<TMP_Text>(true).font;
        preview.Refresh();
    }

    internal static void BindById(TMP_Dropdown dropdown, IEnumerable<string> ids, bool goalkeeper)
    {
        Bind(dropdown, ids.Select(TokenKitCatalog.GetPresetByIdOrAlias).ToArray(), goalkeeper ? "1" : "10");
    }

    internal static void Refresh(TMP_Dropdown dropdown)
    {
        if (dropdown != null && dropdown.TryGetComponent(out KitDropdownPreview preview))
            preview.Refresh();
    }

    private void Refresh()
    {
        paintedValue = -1;
        paintedPopup = null;
        LateUpdate();
    }

    // The country selector reuses the kit control's layout and still displays country names.
    internal void UseTextLabels()
    {
        var control = GetComponent<TMP_Dropdown>();
        control.captionText.enabled = true;
        control.itemText.enabled = true;
        captionThumbnail.gameObject.SetActive(false);
        itemThumbnail.gameObject.SetActive(false);
        captionStatus.enabled = false;
        itemStatus.enabled = false;
        enabled = false;
    }

    internal void MatchLayout(KitDropdownPreview source)
    {
        var control = GetComponent<TMP_Dropdown>();
        var sourceControl = source.GetComponent<TMP_Dropdown>();
        GetComponent<LayoutElement>().preferredHeight = source.GetComponent<LayoutElement>().preferredHeight;
        CopyHeight(control.template, sourceControl.template);

        var item = (RectTransform)itemThumbnail.parent;
        var sourceItem = (RectTransform)source.itemThumbnail.parent;
        CopyHeight(item, sourceItem);
        CopyHeight((RectTransform)item.parent, (RectTransform)sourceItem.parent);

        captionThumbnail.localScale = source.captionThumbnail.localScale;
        itemThumbnail.localScale = source.itemThumbnail.localScale;
        captionStatus.rectTransform.offsetMin = source.captionStatus.rectTransform.offsetMin;
        itemStatus.rectTransform.offsetMin = source.itemStatus.rectTransform.offsetMin;
    }

    private static void CopyHeight(RectTransform target, RectTransform source) =>
        target.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, source.rect.height);

    private void LateUpdate()
    {
        if (presets == null) return;

        if (paintedValue != dropdown.value)
        {
            paintedValue = dropdown.value;
            Paint(captionThumbnail, captionStatus, paintedValue);
        }

        // TMP clones the authored item once per option after the list opens.
        var popup = dropdown.transform.Find("Dropdown List");
        if (popup == paintedPopup || popup == null || !popup.gameObject.activeSelf) return;

        var content = popup.Find("Viewport/Content");
        if (content == null) return;

        paintedPopup = popup;
        // The first child is TMP's original template item.
        for (int i = 0; i < dropdown.options.Count && i + 1 < content.childCount; i++)
        {
            var row = content.GetChild(i + 1);
            Paint(row.Find(itemThumbnail.name), row.Find(itemStatus.name).GetComponent<TMP_Text>(), i);
        }
    }

    private void Paint(Transform thumbnail, TMP_Text status, int optionIndex)
    {
        int kitIndex = optionIndex - firstKitIndex;
        var preset = kitIndex >= 0 && kitIndex < presets.Count ? presets[kitIndex] : null;
        thumbnail.gameObject.SetActive(preset?.Style != null);
        status.text = string.Empty;
        if (preset?.Style == null || optionIndex >= dropdown.options.Count) return;

        var face = thumbnail.GetComponentInChildren<RawImage>(true);
        var number = thumbnail.GetComponentInChildren<TMP_Text>(true);
        face.color = Color.white;
        face.texture = TokenFacePreviewUtility.GetOrCreateFaceTexture(preset.Style, 64);
        number.text = sampleNumber;
        TokenFacePreviewUtility.ApplyNumberStyle(number, preset.Style,
            CreateNewGameManager.PreviewPlainNumberFontSize, CreateNewGameManager.PreviewVerticalNumberFontSize,
            defaultFont: numberFont);

        string label = dropdown.options[optionIndex].text;
        foreach (string suffix in StatusSuffixes)
        {
            if (!label.EndsWith(suffix, StringComparison.Ordinal)) continue;
            status.text = "<space=72px>" + suffix.TrimStart();
            break;
        }
    }

    private static readonly string[] StatusSuffixes =
    {
        OfflineContentAccess.LockedSuffix, OfflineContentAccess.SharedSuffix, OfflineContentAccess.UnavailableSuffix
    };
}
