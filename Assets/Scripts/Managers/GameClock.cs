using UnityEngine;

/// <summary>
/// Real-world time for the match clock, decision timers and result panels. Normally this is
/// Unity's unscaled time. An unattended match sets a fixed step, so a frame advances these
/// timers and token and ball movement by the same amount however fast it was computed.
/// </summary>
public static class GameClock
{
    private static float step, startTime;
    private static int startFrame;

    public static bool IsStepped => step > 0f;
    public static float DeltaTime => IsStepped ? step : Time.unscaledDeltaTime;
    public static float Now => IsStepped
        ? (float)(startTime + (Time.frameCount - startFrame) * (double)step)
        : Time.unscaledTime;

    public static void StartStepping(float secondsPerFrame)
    {
        if (!(secondsPerFrame > 0f)) throw new System.ArgumentOutOfRangeException(nameof(secondsPerFrame));
        startTime = Now;
        startFrame = Time.frameCount;
        step = secondsPerFrame;
        // Movement and WaitForSeconds use scaled time, which this drives.
        Time.captureDeltaTime = secondsPerFrame;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void StopStepping()
    {
        if (IsStepped) Time.captureDeltaTime = 0f;
        step = 0f;
    }
}
