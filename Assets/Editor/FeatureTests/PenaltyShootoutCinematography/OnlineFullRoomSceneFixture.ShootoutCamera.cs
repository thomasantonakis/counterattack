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
        Assert.That(panel.Panel.anchoredPosition.x, Is.GreaterThan(0f));
        float attack = board.match.gameData.penaltyShootoutSetup.useRightGoal ? 1f : -1f;
        Vector3 shooter = manager.currentShooter.transform.position;
        Vector3 keeper = manager.currentDefendingGoalkeeper.transform.position;
        Assert.That((shooter.x - camera.transform.position.x) * attack, Is.GreaterThan(0f));
        foreach (Vector3 point in new[] { shooter, keeper })
        {
            Vector3 viewport = camera.WorldToViewportPoint(point);
            Assert.That(viewport.z, Is.GreaterThan(0f));
            Assert.That(viewport.x, Is.InRange(.02f, .49f));
            Assert.That(viewport.y, Is.InRange(.02f, .98f));
        }
    }
}
