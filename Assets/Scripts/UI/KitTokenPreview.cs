using TMPro;
using UnityEngine;

public sealed class KitTokenPreview : MonoBehaviour
{
    [SerializeField] private Camera previewCamera;
    [SerializeField] private PlayerTokenVisuals tokenVisuals;
    [SerializeField] private TextMeshPro jerseyNumber;

    private TokenStyleDefinition renderedStyle;

    internal RenderTexture Render(TokenStyleDefinition style)
    {
        if (style == null) return null;

        var target = previewCamera.targetTexture;
        if (renderedStyle != style || !target.IsCreated())
        {
            tokenVisuals.ApplyStyle(style);
            tokenVisuals.ApplyNumberStyle(jerseyNumber, style);
            jerseyNumber.ForceMeshUpdate();
            previewCamera.Render();
            renderedStyle = style;
        }

        return target;
    }
}
