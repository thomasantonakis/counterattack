using NUnit.Framework;

[Category("ExperiencedTimeouts")]
public sealed class ExperiencedTimeoutEditorTests
{
    [Test]
    public void ExpiredDecisionHoldsForHalfSecondAndReleasesAfterCommit()
    {
        var timing = new DecisionTimingService();
        int commits = 0;
        timing.BeginRegistration();
        timing.Register("choice", DecisionKind.SelectNextAction, "Home", 3, true, fallback: () =>
        {
            commits++;
            timing.EndDecision("choice");
        });
        timing.EndRegistration();

        timing.Advance(15f);
        Assert.That(timing.AdvanceFallback(15f), Is.False);
        Assert.That(timing.HoldsMatchClock, Is.True);
        Assert.That(timing.AdvanceFallback(.25f), Is.False);
        Assert.That(timing.AdvanceFallback(.25f), Is.True);
        Assert.That(timing.HoldsMatchClock, Is.False);
        Assert.That(timing.AdvanceFallback(10f), Is.False);
        Assert.That(commits, Is.EqualTo(1));
    }

    [Test]
    public void TargetExpiryWaitsForPlayerCommit()
    {
        var timing = new DecisionTimingService();
        timing.BeginRegistration();
        timing.Register("target", DecisionKind.ThrowInTarget, "Away", 3, true, budgetDuringStoppage: true);
        timing.EndRegistration();
        timing.GameClockStopped = true;

        timing.Advance(10f);
        Assert.That(timing.Current.expired, Is.True);
        Assert.That(timing.AdvanceFallback(120f), Is.False);
        Assert.That(timing.HoldsMatchClock, Is.True);
        timing.EndDecision("target");
        Assert.That(timing.HoldsMatchClock, Is.False);
    }

    [Test]
    public void CompletedMovementDoesNotApplyAnExpiredFallback()
    {
        var timing = new DecisionTimingService();
        timing.BeginRegistration();
        timing.Register("move", DecisionKind.HighPassDefenderMovement, "Away", 3, true,
            fallback: () => Assert.Fail("Movement already resolved this decision."));
        timing.EndRegistration();
        timing.ContinuationInProgress = true;

        timing.Advance(10f);
        Assert.That(timing.Current.expired, Is.True);
        Assert.That(timing.AdvanceFallback(1f), Is.False);
        Assert.That(timing.HoldsMatchClock, Is.False);
        timing.EndDecision("move");
        timing.ContinuationInProgress = false;
        Assert.That(timing.AdvanceFallback(1f), Is.False);
    }

    [Test]
    public void ManualCommitDuringBufferDoesNotApplyStaleFallback()
    {
        var timing = new DecisionTimingService();
        timing.BeginRegistration();
        timing.Register("choice", DecisionKind.SelectNextAction, "Home", 3, true,
            fallback: () => Assert.Fail("The player committed during the buffer."));
        timing.EndRegistration();
        timing.Advance(15f);
        timing.AdvanceFallback(0f);
        timing.EndDecision("choice");

        Assert.That(timing.AdvanceFallback(.5f), Is.False);
        Assert.That(timing.HoldsMatchClock, Is.False);
    }
    [Test]
    public void BannerShowsZeroDuringGraceAndPublishesIt()
    {
        var root = new UnityEngine.GameObject("Timing banner test", typeof(UnityEngine.RectTransform));
        root.SetActive(false);
        try
        {
            var banner = root.AddComponent<MatchEventBannerController>();
            banner.timingVisibility = root.AddComponent<UnityEngine.CanvasGroup>();
            banner.timingCaption = root.AddComponent<TMPro.TextMeshProUGUI>();
            var icon = new UnityEngine.GameObject("Timing icon", typeof(UnityEngine.UI.Image));
            icon.transform.SetParent(root.transform);
            banner.timingIcon = icon.GetComponent<UnityEngine.UI.Image>();

            var timing = new DecisionTimingService();
            timing.BeginRegistration();
            timing.Register("choice", DecisionKind.SelectNextAction, "Home", 3, true,
                fallback: () => timing.EndDecision("choice"));
            timing.EndRegistration();

            timing.Advance(14.75f);
            banner.SetTimingStatus(timing);
            Assert.That(timing.IsFallbackGraceActive, Is.False);
            Assert.That(banner.timingCaption.text, Does.Contain(.3f.ToString("0.0")));

            timing.Advance(.25f);
            timing.AdvanceFallback(.25f);
            banner.SetTimingStatus(timing);
            Assert.That(timing.IsFallbackGraceActive, Is.True);
            Assert.That(banner.CaptureOnlinePublication().timerCaption, Does.Contain("Grace period"));

            timing.AdvanceFallback(.5f);
            banner.SetTimingStatus(timing);
            Assert.That(timing.IsFallbackGraceActive, Is.False);
            Assert.That(banner.IsTimingVisible, Is.False);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
