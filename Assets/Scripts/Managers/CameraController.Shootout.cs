using UnityEngine;

public partial class CameraController
{
    private const float ShootoutCameraHeight = 8.5f;
    private const float ShootoutCameraPitch = 40f;
    private bool shootoutCameraActive;
    private PlayerToken trackedShooter;
    private Vector3 approachStart;
    private Pose previousKickPose;
    private float previousKickVerticalShift;
    private float acquisitionTime;
    private float celebrationArrivalTime;
    private Pose celebrationWideStart;
    private float celebrationWideStartShift;
    private bool capturingWideShot;
    private DuelResolutionPanelController dockedRollPanel;

    private bool UpdateShootoutCamera()
    {
        var match = MatchManager.Instance;
        if (match == null || match.gameObject.scene != gameObject.scene
            || match.currentState is not (MatchManager.GameState.PenaltyShootoutSetup
                or MatchManager.GameState.PenaltyShootoutTransition
                or MatchManager.GameState.PenaltyShootoutKickExecution
                or MatchManager.GameState.PenaltyShootoutComplete))
        {
            SetShootoutPanelDock(null);
            if (shootoutCameraActive)
            {
                shootoutCameraActive = false;
                trackedShooter = null;
                celebrationArrivalTime = 0f;
                capturingWideShot = false;
                ApplyProjectionShift(projectionShift);
                orbitPivot = ClampOrbitPivotToPitch(GetOrbitPivotForView(transform.position, transform.rotation));
                SyncOrbitStateFromTransform();
            }
            return false;
        }

        var shootout = PenaltyShootoutManager.ActiveShootout;
        if (shootout == null) shootout = match.OnlineShootoutManager;
        if (shootout == null || shootout.hexGrid == null || (!shootout.isActive && !shootout.isComplete)) return false;

        shootoutCameraActive = true;
        adaptivePreset = 0;
        if (onlinePresentationHeld || match.IsPauseMenuOpen) return true;
        float deltaTime = Time.deltaTime;

        if (shootout.isComplete)
        {
            SetShootoutPanelDock(null);
            FrameShootoutCelebration(shootout, match.OnlineMatchComplete, deltaTime);
            return true;
        }

        PlayerToken shooter = shootout.currentShooter;
        if (shooter == null) return true; // Keep the previous shot through the result.

        bool readyToKick = match.currentState == MatchManager.GameState.PenaltyShootoutKickExecution;
        if (trackedShooter != shooter)
        {
            trackedShooter = shooter;
            approachStart = shooter.transform.position;
            previousKickPose = new Pose(transform.position, transform.rotation);
            previousKickVerticalShift = verticalProjectionShift;
            acquisitionTime = 0f;
        }

        acquisitionTime += deltaTime;
        Vector3 spot = shootout.ShootoutSpot;
        Vector3 goal = shootout.ShootoutGoal;
        Vector3 kickPosition = shootout.ShootoutCameraBase + Vector3.up * ShootoutCameraHeight;
        Quaternion kickRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(goal - spot, Vector3.up), Vector3.up)
            * Quaternion.Euler(ShootoutCameraPitch, 0f, 0f);

        if (readyToKick)
        {
            // Lock the view before dice input and hold it through the shot and result.
            transform.SetPositionAndRotation(kickPosition, kickRotation);
            SetShootoutPanelDock(DuelResolutionPanelController.Instance);
            var instructions = match.OnlineInstructionMonitor ?? GameDebugMonitor.Instance;
            CenterShootoutAction(spot, goal, instructions != null ? instructions.InstructionPanelRect : null);
            return true;
        }

        SetShootoutPanelDock(null);
        Pose target = GetShootoutWalkPose(shooter.transform.position, approachStart, spot, kickPosition, kickRotation);
        float blend = Mathf.SmoothStep(0f, 1f, acquisitionTime / .75f);
        Vector3 retreat = previousKickPose.position - (previousKickPose.rotation * Vector3.forward) * 2f
            * Mathf.Sin(blend * Mathf.PI);
        transform.SetPositionAndRotation(
            Vector3.Lerp(retreat, target.position, blend),
            Quaternion.Slerp(previousKickPose.rotation, target.rotation, blend));
        ApplyProjectionShift(0f, Mathf.Lerp(previousKickVerticalShift, 0f, blend));
        return true;
    }

    private void CenterShootoutAction(Vector3 spot, Vector3 goal, RectTransform instructions)
    {
        Camera camera = GetComponent<Camera>();
        if (camera.pixelHeight <= 0) return;

        float lower = GetOverlayEdge(instructions, top: true, camera.pixelRect.yMin);
        float upper = GetOverlayEdge(dockedRollPanel != null ? dockedRollPanel.Panel : null,
            top: false, camera.pixelRect.yMax);
        float screenBottom = camera.pixelRect.yMin;
        float lowerEdge = (lower - screenBottom) / camera.pixelHeight;
        float upperEdge = (upper - screenBottom) / camera.pixelHeight;
        float gapCenter = (lowerEdge + upperEdge) * .5f;
        float goalY = camera.WorldToViewportPoint(goal).y;
        float actionCenter = (camera.WorldToViewportPoint(spot).y + goalY) * .5f;

        // Favor the shooter-to-goal center, with enough room below to see the arc.
        Vector3 arcTip = spot - (goal - spot).normalized * 3.04f;
        float arcY = camera.WorldToViewportPoint(arcTip).y;
        float lift = gapCenter - actionCenter;
        float keepArcVisible = lowerEdge + .015f - arcY;
        float keepGoalVisible = upperEdge - .025f - goalY;
        lift = Mathf.Min(Mathf.Max(lift, keepArcVisible), keepGoalVisible);
        ApplyProjectionShift(0f, verticalProjectionShift - 2f * lift);
    }

    private static float GetOverlayEdge(RectTransform rect, bool top, float fallback)
    {
        if (rect == null || !rect.gameObject.activeInHierarchy) return fallback;
        Canvas canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector3 point = rect.TransformPoint(0f, top ? rect.rect.yMax : rect.rect.yMin, 0f);
        return RectTransformUtility.WorldToScreenPoint(uiCamera, point).y;
    }

    private static Pose GetShootoutWalkPose(Vector3 shooter, Vector3 start, Vector3 spot,
        Vector3 kickPosition, Quaternion kickRotation)
    {
        Vector3 route = Vector3.ProjectOnPlane(spot - start, Vector3.up);
        Vector3 travel = route.sqrMagnitude > .01f ? route.normalized : kickRotation * Vector3.forward;
        float progress = route.sqrMagnitude > .01f ? Vector3.Dot(shooter - start, route) / route.sqrMagnitude : 1f;
        float orbit = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.36f, .83f, progress));
        float settle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.78f, 1f, progress));

        // Dolly back from near the midpoint, then arc behind on a wider view.
        Vector3 front = travel * Mathf.Lerp(Mathf.Clamp(route.magnitude * .6f, 6.5f, 9f), 6f,
            Mathf.InverseLerp(0f, .3f, progress));
        Vector3 rear = Vector3.ProjectOnPlane(kickPosition - spot, Vector3.up);
        Vector3 trackingPosition = shooter + Vector3.Slerp(front, rear, orbit)
            + Vector3.up * Mathf.Lerp(3.1f, 3.8f, orbit);
        Vector3 position = Vector3.Lerp(trackingPosition, kickPosition, settle);
        Quaternion trackingRotation = Quaternion.LookRotation(shooter + Vector3.up * .32f - position, Vector3.up);
        return new Pose(position, Quaternion.Slerp(trackingRotation, kickRotation, settle));
    }

    private void FrameShootoutCelebration(PenaltyShootoutManager shootout, bool matchComplete, float deltaTime)
    {
        if (!shootout.TryGetCelebrationFraming(out Vector3 focus, out bool arrived)) return;

        celebrationArrivalTime = arrived ? celebrationArrivalTime + deltaTime : 0f;
        GetAdaptivePresetPose(2, out Vector3 widePosition, out Quaternion wideRotation);
        // Keep both touchlines and both goals in view, including on narrow game windows.
        var camera = GetComponent<Camera>();
        if (camera != null)
        {
            float halfVertical = Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
            widePosition.y = Mathf.Max(widePosition.y, 16f / (halfVertical * Mathf.Max(.1f, camera.aspect)));
        }

        if (matchComplete || celebrationArrivalTime >= PenaltyShootoutManager.CelebrationHoldSeconds)
        {
            if (!capturingWideShot)
            {
                capturingWideShot = true;
                celebrationWideStart = new Pose(transform.position, transform.rotation);
                celebrationWideStartShift = projectionShift;
            }
            float blend = matchComplete ? 1f : Mathf.SmoothStep(0f, 1f,
                (celebrationArrivalTime - PenaltyShootoutManager.CelebrationHoldSeconds) / PenaltyShootoutManager.WideShotSeconds);
            transform.SetPositionAndRotation(Vector3.Lerp(celebrationWideStart.position, widePosition, blend),
                Quaternion.Slerp(celebrationWideStart.rotation, wideRotation, blend));
            ApplyProjectionShift(celebrationWideStartShift * (1f - blend));
            return;
        }

        Vector3 towardCorner = (shootout.CelebrationCorner - shootout.ShootoutSpot).normalized;
        Vector3 position = focus - towardCorner * 6f + Vector3.up * 4f;
        Quaternion rotation = Quaternion.LookRotation(focus - position, Vector3.up);
        float follow = 1f - Mathf.Exp(-4f * deltaTime);
        transform.SetPositionAndRotation(Vector3.Lerp(transform.position, position, follow),
            Quaternion.Slerp(transform.rotation, rotation, follow));
        ApplyProjectionShift(Mathf.Lerp(projectionShift, 0f, follow), Mathf.Lerp(verticalProjectionShift, 0f, follow));
    }

    private void SetShootoutPanelDock(DuelResolutionPanelController panel)
    {
        if (dockedRollPanel != panel)
        {
            if (dockedRollPanel != null) dockedRollPanel.SetShootoutDock(false);
            dockedRollPanel = panel;
        }
        if (dockedRollPanel != null) dockedRollPanel.SetShootoutDock(true);
    }
}
