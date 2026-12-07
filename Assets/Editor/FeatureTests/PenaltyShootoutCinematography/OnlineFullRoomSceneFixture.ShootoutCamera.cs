using System.Collections;
using System.Linq;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;

public sealed partial class OnlineFullRoomSceneFixture
{
    public IEnumerator RunShootoutCamera(bool rightGoal)
        => RunNativeShootoutRollsAndPause(homePauses: true, guestCheck: "camera", rightGoal: rightGoal);

    private static void AssertShootoutLineup(OnlineGroundPassBoard board)
    {
        var lineup = board.tokens.Where(token => token.isPlaying).ToArray();
        Assert.That(lineup.Length, Is.EqualTo(22));
        foreach (PlayerToken token in lineup)
        {
            Assert.That(token.GetCurrentHex(), Is.Not.Null);
            Assert.That(token.GetCurrentHex().coordinates.x, Is.Zero);
            Assert.That(token.GetCurrentHex().GetOccupyingToken(), Is.SameAs(token));
        }
        Assert.That(lineup.Select(token => token.GetCurrentHex()).Distinct().Count(), Is.EqualTo(lineup.Length));
    }

    private static void AssertShootoutKickFrame(OnlineGroundPassBoard board, Camera camera)
    {
        var manager = board.match.OnlineShootoutManager;
        var panel = Object.FindAnyObjectByType<DuelResolutionPanelController>();
        Assert.That(panel.visuals.activeInHierarchy, Is.True);
        float attack = board.match.gameData.penaltyShootoutSetup.useRightGoal ? 1f : -1f;
        Vector3 cameraHex = board.grid.GetHexCenterForCoordinates(new Vector3Int(2 * (int)attack, 0, 0));
        Assert.That(camera.transform.position.x, Is.EqualTo(cameraHex.x).Within(.001f));
        Assert.That(camera.transform.position.z, Is.EqualTo(cameraHex.z).Within(.001f));
        Vector3 horizontal = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
        Assert.That(Vector3.Distance(horizontal, Vector3.right * attack), Is.LessThan(.001f));
        Assert.That(camera.transform.position.y, Is.EqualTo(cameraHex.y + 8.5f).Within(.001f));
        Assert.That(camera.transform.forward.y, Is.EqualTo(-Mathf.Sin(40f * Mathf.Deg2Rad)).Within(.001f));
        Assert.That(camera.transform.right.y, Is.EqualTo(0f).Within(.001f));

        var overlay = ScreenBounds(panel.Panel);
        var scoreboard = ScreenBounds((RectTransform)board.liveScoreboard.transform);
        Assert.That(overlay.Overlaps(scoreboard), Is.False);
        Assert.That(overlay.yMax, Is.LessThan(camera.pixelRect.yMax));
        Assert.That(overlay.xMin, Is.GreaterThanOrEqualTo(camera.pixelRect.xMin));
        Assert.That(overlay.xMax, Is.LessThanOrEqualTo(camera.pixelRect.xMax));
        Assert.That(overlay.yMin, Is.GreaterThan(camera.pixelRect.yMin + camera.pixelHeight * 2f / 3f));
        Assert.That(overlay.height, Is.GreaterThan(camera.pixelHeight * .20f));
        var instructions = board.match.OnlineInstructionMonitor.instructionText.GetComponentInParent<UnityEngine.UI.Image>().rectTransform;
        float lower = instructions.gameObject.activeInHierarchy ? ScreenBounds(instructions).yMax : camera.pixelRect.yMin;
        Vector3 spot = board.grid.GetHexCenterForCoordinates(new Vector3Int(14 * (int)attack, 0, 0));
        Vector3 goal = board.grid.GetHexCenterForCoordinates(new Vector3Int(20 * (int)attack, 0, 0));
        float actionCenter = (camera.WorldToScreenPoint(spot).y + camera.WorldToScreenPoint(goal).y) * .5f;
        float gapCenter = (overlay.yMin + lower) * .5f;
        Assert.That(actionCenter, Is.InRange(gapCenter - 1f, gapCenter + (overlay.yMin - lower) * .18f));
        foreach (Vector3 point in new[] { manager.currentShooter.transform.position, manager.currentDefendingGoalkeeper.transform.position })
        {
            Vector3 screenPoint = camera.WorldToScreenPoint(point);
            Assert.That(screenPoint.z, Is.GreaterThan(0f));
            Assert.That(screenPoint.x, Is.EqualTo(camera.pixelRect.center.x).Within(1f));
            Assert.That(screenPoint.y, Is.InRange(lower, overlay.yMin));
        }
        string arcName = attack > 0f ? "Right Penalty Arc" : "Left Penalty Arc";
        var arc = board.match.OnlinePitchLines.GetComponentsInChildren<MeshRenderer>()
            .Single(renderer => renderer.name == arcName);
        Bounds arcBounds = arc.bounds;
        foreach (float x in new[] { arcBounds.min.x, arcBounds.max.x })
        foreach (float z in new[] { arcBounds.min.z, arcBounds.max.z })
        {
            Vector3 point = camera.WorldToScreenPoint(new Vector3(x, arcBounds.center.y, z));
            Assert.That(point.z, Is.GreaterThan(0f));
            Assert.That(point.x, Is.InRange(camera.pixelRect.xMin, camera.pixelRect.xMax));
            Assert.That(point.y, Is.InRange(lower, overlay.yMin));
        }
    }

    public IEnumerator RunOfflineShootoutResultHold()
    {
        yield return RunShootoutStagingWithSwappedTokens(online: false);
        var match = MatchManager.Instance;
        var manager = PenaltyShootoutManager.ActiveShootout;
        var camera = Object.FindAnyObjectByType<CameraController>().GetComponent<Camera>();
        var shot = match.shotManager;
        var panel = DuelResolutionPanelController.Instance;
        panel.resultSeconds = 20f;
        shot.StartCoroutine(shot.StartShotRoll(new RollInputOverride { hasOverride = true, roll = 1 }));

        float deadline = Time.realtimeSinceStartup + 10f;
        while (manager.homeAttempts == 0 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(manager.homeAttempts, Is.EqualTo(1));
        Assert.That(manager.currentShooter, Is.Null);
        yield return AssertShootoutHeldByResult(manager, match.playerTokenManager.allTokens, camera);
        Assert.That(panel.Dismiss(), Is.True);
        deadline = Time.realtimeSinceStartup + 10f;
        while (!shot.isWaitingForShotRoll && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(shot.isWaitingForShotRoll, Is.True);
        Assert.That(manager.currentShooter.isHomeTeam, Is.False);
    }

    private static IEnumerator AssertShootoutHeldByResult(PenaltyShootoutManager manager,
        System.Collections.Generic.IEnumerable<PlayerToken> roster, Camera camera)
    {
        PlayerToken shooter = manager.currentShooter;
        Assert.That(DuelResolutionPanelController.Instance.IsComplete, Is.True);
        Assert.That(DuelResolutionPanelController.IsVisible, Is.True);
        Vector3 position = camera.transform.position;
        Quaternion rotation = camera.transform.rotation;
        var tokens = roster.Where(token => token.isPlaying).ToArray();
        var positions = tokens.Select(token => token.transform.position).ToArray();
        yield return new WaitForSeconds(.5f);
        Assert.That(manager.isComplete, Is.False);
        Assert.That(manager.currentShooter, Is.SameAs(shooter));
        Assert.That(manager.matchManager.currentState, Is.EqualTo(MatchManager.GameState.PenaltyShootoutKickExecution));
        Assert.That(DuelResolutionPanelController.IsVisible, Is.True);
        Assert.That(camera.transform.position, Is.EqualTo(position));
        Assert.That(camera.transform.rotation, Is.EqualTo(rotation));
        Assert.That(tokens.Select(token => token.transform.position), Is.EqualTo(positions));
    }

    private static Rect ScreenBounds(RectTransform rect)
    {
        Canvas canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector3[] corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        Vector2 min = RectTransformUtility.WorldToScreenPoint(uiCamera, corners[0]);
        Vector2 max = RectTransformUtility.WorldToScreenPoint(uiCamera, corners[2]);
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }
}
