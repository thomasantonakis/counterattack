using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(TMP_Dropdown))]
public sealed class NationalKitDropdownPreview : MonoBehaviour
{
    private const int JerseyNumber = 10;

    [SerializeField] private RectTransform captionHome;
    [SerializeField] private RectTransform captionAway;
    [SerializeField] private RawImage outsideHome;
    [SerializeField] private RawImage outsideAway;
    [SerializeField] private KitTokenPreview tokenPreview;

    private (TokenKitPreset Home, TokenKitPreset Away)[] options;
    private Transform paintedPopup;
    private RenderTexture homeTarget;
    private RenderTexture awayTarget;

    internal void Bind((TokenKitPreset Home, TokenKitPreset Away)[] kits)
    {
        options = kits;
        paintedPopup = null;
    }

    internal void Select(int index)
    {
        var kits = options[index];
        PaintThumbnail(captionHome, kits.Home);
        PaintThumbnail(captionAway, kits.Away);
        PaintToken(outsideHome, kits.Home, ref homeTarget);
        PaintToken(outsideAway, kits.Away, ref awayTarget);
    }

    private void LateUpdate()
    {
        if (options == null) return;

        // TMP clones the authored item for each option when the popup opens.
        var popup = transform.Find("Dropdown List");
        if (popup == null || popup == paintedPopup || !popup.gameObject.activeSelf) return;
        var content = popup.Find("Viewport/Content");
        if (content == null) return;

        paintedPopup = popup;
        for (int i = 0; i < options.Length && i + 1 < content.childCount; i++)
        {
            var row = content.GetChild(i + 1);
            PaintThumbnail(row.Find(captionHome.name), options[i].Home);
            PaintThumbnail(row.Find(captionAway.name), options[i].Away);
        }
    }

    private static void PaintThumbnail(Transform thumbnail, TokenKitPreset kit) =>
        TokenFaceUiRenderer.Render(thumbnail.GetComponentInChildren<RawImage>(),
            thumbnail.GetComponentInChildren<TMP_Text>(), kit?.Style, JerseyNumber);

    private void PaintToken(RawImage image, TokenKitPreset kit, ref RenderTexture target)
    {
        image.enabled = kit != null;
        if (kit == null) return;

        if (target == null) target = tokenPreview.CreateTarget();
        tokenPreview.Render(kit.Style, "10", target);
        image.texture = target;
        image.color = Color.white;
    }

    private void OnDestroy()
    {
        if (Application.isPlaying)
        {
            Destroy(homeTarget);
            Destroy(awayTarget);
        }
        else
        {
            DestroyImmediate(homeTarget);
            DestroyImmediate(awayTarget);
        }
    }
}
