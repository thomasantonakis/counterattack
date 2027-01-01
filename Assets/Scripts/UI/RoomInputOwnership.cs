using UnityEngine;

/// <summary>Presentation owns physical input; inspection never suspends AI or actions.</summary>
public static class RoomInputOwnership
{
    public static bool IntroActive => RoomMatchIntro.Instance != null && RoomMatchIntro.Instance.IsHoldingMatch;
    public static bool CardOpen => RoomInspectionCard.Instance != null && RoomInspectionCard.Instance.IsOpen;
    public static bool BlocksHover => RoomLoadingScreen.IsVisible || IntroActive || CardOpen || RulesViewer.IsOpen;
    public static bool BlocksCamera => RoomLoadingScreen.IsVisible || IntroActive || RulesViewer.IsOpen;
    public static bool ReservePauseEscape => EndHalfPanel.BlocksInput || RoomLoadingScreen.IsVisible || IntroActive || RulesViewer.ReserveEscape || RoomMatchIntro.Instance?.IsConsumingSkipRelease == true;

    public static bool ConsumeKey(KeyPressData key, bool physical, PlayerToken hovered)
    {
        if (key == null || key.isConsumed) return key?.isConsumed == true;
        if (physical && RoomLoadingScreen.IsVisible) { key.Consume(nameof(RoomLoadingScreen)); return true; }
        if (RulesViewer.IsOpen && physical) { key.Consume(nameof(RulesViewer)); return true; }
        if (IntroActive || RoomMatchIntro.Instance?.IsConsumingSkipRelease == true)
        {
            if (key.key == KeyCode.Escape) RoomMatchIntro.Instance.Skip();
            key.Consume(nameof(RoomMatchIntro)); return true;
        }
        if (GameInputManager.IsPresentationModalActive) return false;
        if (key.ctrl && key.key == KeyCode.L && MatchManager.Instance?.difficulty_level == 1)
        {
            key.Consume(nameof(MovementPhaseManager));
            return true;
        }
        if (key.ctrl && key.shift && key.key is KeyCode.S or KeyCode.H)
        {
            key.Consume(nameof(RoomHexEligibilityOverlay)); return true;
        }
        if (key.key == KeyCode.Space && RoomInspectionCard.Instance != null)
        {
            var inspection = RoomInspectionCard.Instance;
            if (!physical || !inspection.TryToggleHoveredReferee(Input.mousePosition)) inspection.Toggle(hovered);
            key.Consume(nameof(RoomInspectionCard)); return true;
        }
        if (!physical || !CardOpen) return false;
        if (key.key == KeyCode.Escape) return false;
        var camera = RoomInspectionCard.Instance.CameraController;
        if (camera != null && camera.TryHandlePresetKey(key)) return true;
        key.Consume(nameof(RoomInspectionCard)); return true;
    }
}
