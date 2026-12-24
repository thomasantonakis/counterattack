using System;

/// <summary>
/// Decides when an unattended match has stopped progressing. It only observes: it never
/// submits an action, so a soft lock is always reported and never hidden.
/// </summary>
public sealed class CpuMatchWatchdog
{
    [Serializable]
    public sealed class Limits
    {
        /// <summary>Game seconds without any change at all, while no CPU is thinking.</summary>
        public double stalledGameSeconds = 60;
        /// <summary>Game seconds of activity that never changes the board, score or phase.</summary>
        public double loopingGameSeconds = 300;
        /// <summary>Real seconds for one uninterrupted CPU analysis.</summary>
        public double thinkingRealSeconds = 120;
        /// <summary>Real seconds for the whole match.</summary>
        public double matchRealSeconds = 5400;
    }

    private readonly Limits limits;
    private bool started;
    private long lastActivity, lastBoard;
    private double activityGameSeconds, boardGameSeconds, thinkingSince = -1;

    public CpuMatchWatchdog(Limits limits) => this.limits = limits ?? new Limits();

    /// <param name="activity">Changes with every event, decision or board change.</param>
    /// <param name="board">Changes only with positions, score, phase or completed actions.</param>
    /// <returns>Null while the match is healthy, otherwise why it must stop.</returns>
    public string Observe(long activity, long board, bool thinking, double gameSeconds, double realSeconds)
    {
        if (!started || board != lastBoard) boardGameSeconds = gameSeconds;
        if (!started || board != lastBoard || activity != lastActivity)
        {
            activityGameSeconds = gameSeconds;
            thinkingSince = -1;
        }
        started = true;
        lastActivity = activity;
        lastBoard = board;

        if (thinking)
        {
            if (thinkingSince < 0) thinkingSince = realSeconds;
            // Analysis is progress for the game-time limits; it has its own real-time limit.
            activityGameSeconds = gameSeconds;
            if (realSeconds - thinkingSince >= limits.thinkingRealSeconds)
                return $"CPU analysis did not finish within {limits.thinkingRealSeconds:0} real seconds";
        }
        else
        {
            thinkingSince = -1;
        }

        if (gameSeconds - activityGameSeconds >= limits.stalledGameSeconds)
            return $"Soft lock: nothing changed for {limits.stalledGameSeconds:0} game seconds";
        if (gameSeconds - boardGameSeconds >= limits.loopingGameSeconds)
            return $"Loop: activity without board progress for {limits.loopingGameSeconds:0} game seconds";
        if (realSeconds >= limits.matchRealSeconds)
            return $"Match exceeded {limits.matchRealSeconds:0} real seconds";
        return null;
    }
}
