using UnityEngine;

/// <summary>
/// Real-world time for the match clock, decision timers and result panels. Normally this is
/// Unity's unscaled time. An unattended match sets a fixed step, so a frame advances these
/// timers and token and ball movement by the same amount however fast it was computed.
/// </summary>
public static class GameClock
{
    // Unity shortens frames above Time.maximumDeltaTime (a third of a second by default).
    private const float LongestFrame = 0.3f;
    private static float step, startTime;
    private static double startScaledTime;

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
        step = secondsPerFrame;
        NextFrameTakesOneStep();
    }

    // captureDeltaTime sets the next frame's duration, for movement and WaitForSeconds too.
    public static void NextFrameTakesOneStep()
    {
        if (IsStepped) Time.captureDeltaTime = step;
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
            if (!unfinished || now >= longestMilliseconds || charged + step > LongestFrame) break;
        }
        Time.captureDeltaTime = Mathf.Min(charged, LongestFrame);
        return unfinished;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void StopStepping()
    {
        if (IsStepped) Time.captureDeltaTime = 0f;
        step = 0f;
    }
}
