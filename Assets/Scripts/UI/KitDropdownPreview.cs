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
    [SerializeField] private RawImage outsidePreview;
    [SerializeField] private KitTokenPreview tokenPreview;

    private TMP_Dropdown dropdown;
    private IReadOnlyList<TokenKitPreset> presets;
    private int firstKitIndex;
    private string sampleNumber;
    private TMP_FontAsset numberFont;
    private Transform paintedPopup;
    private int paintedValue = -1;
    private RenderTexture outsideTarget;
    private TokenStyleDefinition outsideStyle;
    private string outsideNumber;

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
        if (itemThumbnail.parent.TryGetComponent(out KitDropdownRowHighlight highlight))
            highlight.enabled = false;
        enabled = false;
    }

    private void OnDestroy()
    {
        if (outsideTarget == null) return;
        if (Application.isPlaying) Destroy(outsideTarget);
        else DestroyImmediate(outsideTarget);
    }

    private void LateUpdate()
    {
        if (presets == null) return;

        if (paintedValue != dropdown.value)
        {
            paintedValue = dropdown.value;
            Paint(captionThumbnail, captionStatus, paintedValue);
        }
        PaintOutside(StyleForOption(paintedValue));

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
        var style = StyleForOption(optionIndex);
        thumbnail.gameObject.SetActive(style != null);
        status.text = string.Empty;
        if (style == null) return;

        var face = thumbnail.GetComponentInChildren<RawImage>(true);
        var number = thumbnail.GetComponentInChildren<TMP_Text>(true);
        face.color = Color.white;
        face.texture = TokenFacePreviewUtility.GetOrCreateFaceTexture(style, 64);
        number.text = sampleNumber;
        TokenFacePreviewUtility.ApplyNumberStyle(number, style,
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

    private TokenStyleDefinition StyleForOption(int optionIndex)
    {
        int kitIndex = optionIndex - firstKitIndex;
        return optionIndex < dropdown.options.Count && kitIndex >= 0 && kitIndex < presets.Count
            ? presets[kitIndex]?.Style
            : null;
    }

    private void PaintOutside(TokenStyleDefinition style)
    {
        if (outsidePreview == null || tokenPreview == null) return;
        if (style == null)
        {
            if (outsidePreview.enabled) outsidePreview.enabled = false;
            return;
        }

        if (outsideTarget == null) outsideTarget = tokenPreview.CreateTarget();
        if (outsideStyle != style || outsideNumber != sampleNumber || !outsideTarget.IsCreated())
        {
            tokenPreview.Render(style, sampleNumber, outsideTarget);
            outsideStyle = style;
            outsideNumber = sampleNumber;
        }

        if (outsidePreview.texture != outsideTarget) outsidePreview.texture = outsideTarget;
        if (!outsidePreview.enabled) outsidePreview.enabled = true;
    }

    private static readonly string[] StatusSuffixes =
    {
        OfflineContentAccess.LockedSuffix, OfflineContentAccess.SharedSuffix, OfflineContentAccess.UnavailableSuffix
    };
}
