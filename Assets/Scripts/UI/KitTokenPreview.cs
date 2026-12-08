using TMPro;
using UnityEngine;

public sealed class KitTokenPreview : MonoBehaviour
{
    [SerializeField] private Camera previewCamera;
    [SerializeField] private PlayerTokenVisuals tokenVisuals;
    [SerializeField] private TextMeshPro jerseyNumber;

    internal RenderTexture CreateTarget() => new RenderTexture(previewCamera.targetTexture.descriptor)
    {
        name = "Kit picker token",
        hideFlags = HideFlags.HideAndDontSave
    };

    internal void Render(TokenStyleDefinition style, string sampleNumber, RenderTexture target)
    {
        var previousTarget = previewCamera.targetTexture;
        try
        {
            gameObject.SetActive(true);
            tokenVisuals.ApplyStyle(style);
            jerseyNumber.text = sampleNumber;
            tokenVisuals.ApplyNumberStyle(jerseyNumber, style);
            jerseyNumber.ForceMeshUpdate();
            previewCamera.targetTexture = target;
            previewCamera.Render();
        }
        finally
        {
            previewCamera.targetTexture = previousTarget;
            gameObject.SetActive(false);
        }
    }
}
