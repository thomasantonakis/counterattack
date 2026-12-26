using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

/// <summary>Outcome and timings of one unattended CPU vs CPU match.</summary>
[Serializable]
public sealed class CpuMatchReport
{
    [Serializable]
    public sealed class TimeSplit
    {
        /// <summary>Seconds charged to the match clock.</summary>
        public double matchClock;
        /// <summary>Game seconds, including periods when the match clock is stopped.</summary>
        public double game;
        /// <summary>Real seconds this machine needed.</summary>
        public double real;
        public int frames;

        public void Add(double charged, double gameSeconds, double realSeconds)
        {
            matchClock += charged;
            game += gameSeconds;
            real += realSeconds;
            frames++;
        }
    }

    public bool finished;
    public string stopReason = string.Empty;
    public string homeTeam, awayTeam;
    public int homeGoals, awayGoals;
    /// <summary>The side ("Home" or "Away") that had too few players left to go on.</summary>
    public string abandonedBy;
    /// <summary>Moments a person should look at.</summary>
    public List<CpuMatchReview.Flag> flags;
    public MatchManager.TeamStats homeStats, awayStats;
    public int seed, halfMinutes, halves;
    public float gameSecondsPerFrame;
    public double realSeconds, gameSeconds;
    public int completedActions;
    public TimeSplit thinking = new(), movement = new(), other = new();
    /// <summary>What "other" consists of, by the panel or match state it was spent in.</summary>
    public SortedDictionary<string, TimeSplit> otherByState = new();
    /// <summary>
    /// Real time that slow frames took beyond their game time. A normally paced match would have
    /// charged this to the clock too, so it shows how far the two clocks can differ.
    /// </summary>
    public double slowFrameSecondsNotCharged;
    public int homeDecisions, awayDecisions, otherDecisions;
    public double averageDecisionRealMilliseconds, longestDecisionRealMilliseconds;
    /// <summary>Dice the game rolled by itself after the normal roll countdown.</summary>
    public int automaticRolls;
    /// <summary>Choices the game made because a decision timer expired. Expected to be zero.</summary>
    public int automaticFallbacks;
    public int rejectedInputs, errorCount;
    public List<string> firstErrors = new();
    public List<string> recentDecisions = new();
    // Filled only when the match did not finish.
    public string stuckManager, stuckTeam, stuckInstruction, stuckState, stuckDecisionText, stuckStatus;
    public string savePath;

    [JsonIgnore] public string Summary => (finished ? "FINISHED" : "STOPPED") + $" {homeTeam} {homeGoals}-{awayGoals} {awayTeam}"
        + $" in {realSeconds / 60:0.0} real min; game time {gameSeconds / 60:0.0} min; decisions {homeDecisions}/{awayDecisions};"
        + $" clock: thinking {thinking.matchClock:0}s, movement {movement.matchClock:0}s, other {other.matchClock:0}s"
        + (string.IsNullOrEmpty(abandonedBy) ? string.Empty : $"; {abandonedBy} had too few players left")
        + (finished ? string.Empty : $"; {stopReason}; waiting for {WaitingFor}");
    [JsonIgnore] public string WaitingFor => finished || stuckManager == null ? null : $"{stuckTeam} in {stuckManager}: {stuckInstruction}";

    public void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, JsonConvert.SerializeObject(this, Formatting.Indented));
    }
}
