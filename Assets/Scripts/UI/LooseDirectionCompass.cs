using UnityEngine;

/// <summary>Shows the pitch heading of the direction die using six hex-grid bearings.</summary>
public sealed class LooseDirectionCompass : MonoBehaviour
{
    [SerializeField] private RectTransform arrow;
    private const float DegreesPerSecond = 540f;

    public void Begin()
    {
        SetBearing(0f);
        gameObject.SetActive(true);
        enabled = true;
    }

    public void Resolve(int roll)
    {
        enabled = false;
        // The needle points up at zero. Rolls 1–6 are S, SW, NW, N, NE, SE.
        SetBearing(180f - (roll - 1) * 60f);
    }

    public void Hide() => gameObject.SetActive(false);

    private void Update() => SetBearing(arrow.localEulerAngles.z - DegreesPerSecond * Time.unscaledDeltaTime);

    private void SetBearing(float degrees) => arrow.localRotation = Quaternion.Euler(0f, 0f, degrees);
}
