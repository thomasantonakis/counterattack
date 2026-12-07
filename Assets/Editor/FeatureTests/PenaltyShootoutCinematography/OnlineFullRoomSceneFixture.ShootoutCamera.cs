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
        Vector3 cameraHex = board.grid.GetHexCenterForCoordinates(new Vector3Int(4 * (int)attack, 0, 0));
        Assert.That(camera.transform.position.x, Is.EqualTo(cameraHex.x).Within(.001f));
        Assert.That(camera.transform.position.z, Is.EqualTo(cameraHex.z).Within(.001f));
        Assert.That(Vector3.Distance(camera.transform.forward, Vector3.right * attack), Is.LessThan(.001f));
        Assert.That(Vector3.Distance(camera.transform.up, Vector3.up), Is.LessThan(.001f));

        var overlay = ScreenBounds(panel.Panel);
        var scoreboard = ScreenBounds((RectTransform)board.liveScoreboard.transform);
        Assert.That(overlay.center.x, Is.EqualTo(camera.pixelRect.center.x).Within(1f));
        Assert.That(overlay.yMax, Is.LessThan(scoreboard.yMin));
        Assert.That(overlay.xMin, Is.GreaterThanOrEqualTo(camera.pixelRect.xMin));
        Assert.That(overlay.xMax, Is.LessThanOrEqualTo(camera.pixelRect.xMax));
        Assert.That(overlay.yMin, Is.GreaterThan(camera.pixelRect.center.y));
        foreach (Vector3 point in new[] { manager.currentShooter.transform.position, manager.currentDefendingGoalkeeper.transform.position })
        {
            Vector3 screenPoint = camera.WorldToScreenPoint(point);
            Assert.That(screenPoint.z, Is.GreaterThan(0f));
            Assert.That(screenPoint.x, Is.EqualTo(camera.pixelRect.center.x).Within(1f));
            Assert.That(screenPoint.y, Is.InRange(camera.pixelRect.yMin, overlay.yMin));
        }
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
