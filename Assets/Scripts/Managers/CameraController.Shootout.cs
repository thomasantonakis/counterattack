using UnityEngine;

public partial class CameraController
{
    private const float ShootoutActionShift = .5f;
    private bool shootoutCameraActive;
    private PlayerToken trackedShooter;
    private Vector3 approachStart;
    private Pose previousKickPose;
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
            acquisitionTime = 0f;
        }

        acquisitionTime += deltaTime;
        Vector3 spot = shootout.ShootoutSpot;
        Vector3 goal = shootout.ShootoutGoal;
        Pose target = GetShootoutKickPose(shooter.transform.position, approachStart, spot, goal, readyToKick,
            out float rearFraming);

        if (readyToKick)
        {
            // Lock the view before dice input and hold it through the shot and result.
            transform.SetPositionAndRotation(target.position, target.rotation);
            ApplyProjectionShift(ShootoutActionShift);
            SetShootoutPanelDock(DuelResolutionPanelController.Instance);
            return true;
        }

        SetShootoutPanelDock(null);
        float blend = Mathf.SmoothStep(0f, 1f, acquisitionTime / .75f);
        Vector3 retreat = previousKickPose.position - (previousKickPose.rotation * Vector3.forward) * 2f
            * Mathf.Sin(blend * Mathf.PI);
        transform.SetPositionAndRotation(
            Vector3.Lerp(retreat, target.position, blend),
            Quaternion.Slerp(previousKickPose.rotation, target.rotation, blend));
        ApplyProjectionShift(ShootoutActionShift * rearFraming);
        return true;
    }

    private static Pose GetShootoutKickPose(Vector3 shooter, Vector3 start, Vector3 spot, Vector3 goal,
        bool readyToKick, out float rearFraming)
    {
        Vector3 goalDirection = (goal - spot).normalized;
        Vector3 route = Vector3.ProjectOnPlane(spot - start, Vector3.up);
        Vector3 travel = route.sqrMagnitude > .01f ? route.normalized : goalDirection;
        float progress = route.sqrMagnitude > .01f ? Vector3.Dot(shooter - start, route) / route.sqrMagnitude : 1f;
        rearFraming = readyToKick ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.36f, .83f, progress));
        Vector3 subject = readyToKick ? new Vector3(spot.x, shooter.y, spot.z) : shooter;
        // Look back from the route midpoint, dolly with the player, then arc behind.
        Vector3 front = travel * Mathf.Lerp(Mathf.Clamp(route.magnitude * .5f, 4f, 7f), 3.8f,
            Mathf.InverseLerp(0f, .3f, progress));
        Vector3 behind = goalDirection * -5.7f + Vector3.Cross(Vector3.up, goalDirection) * 1.2f;
        Vector3 offset = Vector3.Slerp(front, behind, rearFraming);
        Vector3 position = subject + offset + Vector3.up * Mathf.Lerp(1.7f, 2.9f, rearFraming);
        Vector3 focus = subject + Vector3.up * .32f + (goal - spot) * (.44f * rearFraming);
        return new Pose(position, Quaternion.LookRotation(focus - position, Vector3.up));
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
        ApplyProjectionShift(Mathf.Lerp(projectionShift, 0f, follow));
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
