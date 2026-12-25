using UnityEngine;

/// <summary>
/// Real-world time for the match clock, decision timers and result panels. Normally this is
/// Unity's unscaled time. An unattended match sets a fixed step, so a frame advances these
/// timers and token and ball movement by the same amount however fast it was computed.
/// </summary>
public static class GameClock
{
    // Unity shortens frames above Time.maximumDeltaTime, so stepping raises that limit.
    private const float LongestFrame = 3f;
    // Thinking is charged in shorter frames, as other waits may end meanwhile.
    private const float LongestThinkingFrame = 0.3f;
    private static float step, startTime, normalMaximumDeltaTime;
    private static double startScaledTime;
    private static int plannedFrame = -1;
    private static bool plannedByThinking;

    public static bool IsStepped => step > 0f;
    public static float DeltaTime => IsStepped ? Time.deltaTime : Time.unscaledDeltaTime;
    public static float Now => IsStepped
        ? (float)(startTime + Time.timeAsDouble - startScaledTime)
        : Time.unscaledTime;

    public static void StartStepping(float secondsPerFrame)
    {
        if (!(secondsPerFrame > 0f)) throw new System.ArgumentOutOfRangeException(nameof(secondsPerFrame));
        startTime = Now;
        startScaledTime = Time.timeAsDouble;
        if (!IsStepped) normalMaximumDeltaTime = Time.maximumDeltaTime;
        step = secondsPerFrame;
        Time.maximumDeltaTime = LongestFrame + step;
        plannedFrame = -1;
        NextFrameTakesOneStep();
    }

    // captureDeltaTime sets the next frame's duration, for movement and WaitForSeconds too.
    public static void NextFrameTakesOneStep()
    {
        if (IsStepped && plannedFrame != Time.frameCount) Time.captureDeltaTime = step;
    }

    /// <summary>
    /// Says that nothing will happen here for <paramref name="seconds"/>. The next frame of an
    /// unattended match then covers that time at once, rounded up to whole steps, so it ends
    /// exactly when it would have ended step by step. The shortest wait of a frame decides.
    /// Does nothing in a normal game.
    /// </summary>
    public static void SkipAhead(float seconds)
    {
        if (!IsStepped) return;
        bool planned = plannedFrame == Time.frameCount;
        if (planned && plannedByThinking) return;
        int longest = Mathf.Max(1, Mathf.FloorToInt(LongestFrame / step + 0.001f));
        int steps = Mathf.Clamp(Mathf.CeilToInt(seconds / step - 0.001f), 1, longest);
        // The extra 10 microseconds keep rounding from leaving a last sliver for another frame.
        float next = steps == 1 ? step : steps * step + 0.00001f;
        Time.captureDeltaTime = planned ? Mathf.Min(Time.captureDeltaTime, next) : next;
        plannedFrame = Time.frameCount;
        plannedByThinking = false;
    }

    /// <summary>
    /// How long a movement lasts at normal speed when every frame adds its share until <paramref name="seconds"/>
    /// have passed, which includes the rounding up to whole frames.
    /// </summary>
    public static float SecondsInWholeFrames(float seconds)
    {
        int frames = 0;
        for (float share = 0f; share < 1f; frames++) share += step / seconds;
        return frames * step;
    }

    /// <summary>
    /// Seconds until something moving in a straight line arrives, or until <paramref name="changes"/>
    /// is true for its position. Checked step by step, so a long frame cannot jump over the change.
    /// </summary>
    public static float SecondsUntil(Vector3 position, Vector3 target, float speed, System.Func<Vector3, bool> changes)
    {
        if (!IsStepped) return 0f;
        float seconds = 0f;
        do
        {
            position = Vector3.MoveTowards(position, target, speed * step);
            seconds += step;
        }
        while (seconds + step <= LongestFrame && Vector3.Distance(position, target) >= 0.001f && !changes(position));
        return seconds;
    }

    /// <summary>
    /// Runs CPU thinking for up to <paramref name="longestMilliseconds"/> in one frame and charges
    /// the next frame with the frames the same thinking would have filled at normal speed.
    /// </summary>
    /// <param name="work">Advances the thinking a little; false when it is finished.</param>
    /// <returns>False when the thinking is finished.</returns>
    public static bool ThinkAhead(System.Func<bool> work, float normalMillisecondsPerFrame, float longestMilliseconds)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        double frameStarted = 0;
        float charged = 0f;
        bool unfinished;
        while (true)
        {
            unfinished = work();
            double now = watch.Elapsed.TotalMilliseconds;
            if (unfinished && now - frameStarted < normalMillisecondsPerFrame) continue;
            charged += Mathf.Max(step, (float)(now - frameStarted) / 1000f);
            frameStarted = now;
            if (!unfinished || now >= longestMilliseconds || charged + step > LongestThinkingFrame) break;
        }
        Time.captureDeltaTime = Mathf.Min(charged, LongestThinkingFrame);
        plannedFrame = Time.frameCount;
        plannedByThinking = true;
        return unfinished;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void StopStepping()
    {
        if (IsStepped)
        {
            Time.captureDeltaTime = 0f;
            Time.maximumDeltaTime = normalMaximumDeltaTime;
        }
        step = 0f;
    }
}
