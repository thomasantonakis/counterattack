using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Looks through a recorded match for moments a person should see: what broke, what looks odd, and what is simply
/// worth watching. It reads the recording only, so it changes nothing in the match.
/// </summary>
public static class CpuMatchReview
{
    public const int Broken = 3, Odd = 2, Watch = 1;
    // Measured in full matches: the longest pause is 9 s, after a goal, and the managers make up to 160 choices before the
    // ball moves. Times are those of play itself, without the time a person would take to think.
    private const double LongPause = 15, LeadsToGoal = 45;
    private const int BallAtRest = 170, FinalThird = 8, SameChoice = 4, OneSided = 5;

    [Serializable]
    public sealed class Flag
    {
        /// <summary>The step of the recording to look at.</summary>
        public int step;
        public int half;
        /// <summary>Seconds on the clock of the half.</summary>
        public double clock;
        public int level;
        public string kind, text;
    }

    public static List<Flag> Find(CpuMatchRecording match, int errors = 0)
    {
        var flags = new List<Flag>();
        var steps = match.steps;
        if (steps.Count == 0) return flags;
        void Add(int step, int level, string kind, string text) => flags.Add(new Flag { step = step, half = steps[step].h,
            clock = steps[step].c, level = level, kind = kind, text = text });

        var x = Enumerable.Repeat(CpuMatchRecording.Off, match.players.Count).ToArray();
        int ballX = 0, ballStep = 0, home = 0, away = 0, same = 0, sameStart = 0, idle = 0;
        string lastChoice = null;
        // The last tackle or steal, and the last time a goalkeeper stayed on the line: they matter if a goal follows.
        (int step, bool home, string name, bool high) won = (-1, false, null, false);
        (int step, bool home) stayed = (-1, false);
        (string name, bool home) tackler = (null, false);
        bool wasTackle = false;

        // Which way the home team attacks: away from its own goalkeeper.
        int HomeDirection()
        {
            for (int i = 0; i < x.Length; i++)
                if (match.players[i].keeper && x[i] != CpuMatchRecording.Off && Math.Abs(x[i]) > 5) return match.players[i].home == x[i] < 0 ? 1 : -1;
            return 1;
        }

        for (int i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            if (i > 0 && step.h == steps[i - 1].h && step.t - steps[i - 1].t > LongPause)
                Add(i - 1, Odd, "pause", $"Nothing happened for {step.t - steps[i - 1].t:0} seconds");
            for (int k = 0; step.m != null && k + 2 < step.m.Count; k += 3) x[step.m[k]] = step.m[k + 1];
            bool halfEnds = i == steps.Count - 1 || steps[i + 1].h != step.h;
            if (step.b != null || halfEnds)
            {
                if (idle > BallAtRest) Add(ballStep, Odd, "ball at rest", $"The ball did not move while the managers made {idle} choices");
                ballStep = i;
                idle = 0;
            }
            if (step.b != null && step.b[0] != CpuMatchRecording.Off) ballX = step.b[0];
            if (step.m != null || step.b != null) { same = 0; lastChoice = null; }
            foreach (string note in step.e ?? new List<string>())
            {
                char kind = note[0];
                string text = note.Substring(1);
                bool isHome = kind == 'H';
                if (kind == 'H' || kind == 'A')
                {
                    if (++idle == CpuMatchWatchdog.LongestRest) Add(ballStep, Broken, "circles", "The managers go on choosing, but the ball never moves again");
                    if (note != lastChoice) { lastChoice = note; same = 1; sameStart = i; }
                    else if (++same == SameChoice) Add(sameStart, Odd, "repeats", $"{Manager(match, isHome)} makes the same choice again and again: {Plain(text)}");
                    int forward = HomeDirection() * (isHome ? 1 : -1);
                    if (text.Contains("without tackling") && ballX * forward >= FinalThird)
                    {
                        int open = text.LastIndexOf('('), on = text.IndexOf(" on ", Math.Max(open, 0), StringComparison.Ordinal);
                        string name = open >= 0 && on > open ? text.Substring(open + 1, on - open - 1) : null;
                        var forwardPlayer = match.players.Find(p => p.name == name && p.home == isHome && QuickManager.IsForwardNumber(p.number));
                        if (forwardPlayer != null) Add(i, Odd, "stood off", $"{name} did not tackle a player who builds up near their own box");
                    }
                    if (text.StartsWith("Press [N]") && text.Contains("dive")) stayed = (i, isHome);
                }
                else if (kind == 'D')
                {
                    // Three dice in a row, one for each opponent next to a pass, are not the same choice again.
                    (same, lastChoice) = (0, null);
                    wasTackle = text.StartsWith("movement tackle defender") || text.StartsWith("movement ball interception");
                    if (wasTackle)
                    {
                        int open = text.LastIndexOf('('), close = text.LastIndexOf(')');
                        string name = open >= 0 && close > open ? text.Substring(open + 1, close - open - 1) : null;
                        int player = match.players.FindIndex(p => p.name == name);
                        if (player >= 0)
                        {
                            tackler = (name, match.players[player].home);
                            won = (i, tackler.home, name, ballX * HomeDirection() * (tackler.home ? 1 : -1) >= FinalThird);
                        }
                    }
                }
                else if (kind == 'E')
                {
                    if (text.Contains("RED CARD")) Add(i, Watch, "red card", Plain(text));
                    else if (text.StartsWith("PENALTY")) Add(i, Watch, "penalty", Plain(text));
                }
                else if (kind == 'G')
                {
                    bool homeScored = text == match.homeTeam;
                    int before = home - away;
                    if (homeScored) home++; else away++;
                    int after = home - away;
                    bool Recent(int since) => since >= 0 && steps[since].h == step.h && step.t - steps[since].t <= LeadsToGoal;
                    if (Recent(stayed.step) && stayed.home != homeScored)
                        Add(stayed.step, Odd, "keeper stayed", $"{Manager(match, stayed.home)}'s goalkeeper did not dive, and a goal followed");
                    if (Recent(won.step) && won.home == homeScored && won.high)
                        Add(won.step, Watch, "won high", $"A duel by {won.name} near the opposing goal led to a goal");
                    if (step.h == match.halves && step.c >= match.halfMinutes * 60 - 120 && Math.Sign(before) != Math.Sign(after))
                        Add(i, Watch, "late goal", $"A goal at the end changed the result to {home}-{away}");
                    stayed.step = won.step = -1;
                }
            }
        }
        int last = steps.Count - 1;
        if (Math.Abs(home - away) >= OneSided) Add(last, Watch, "one-sided", $"It ended {home}-{away}");
        if (errors > 0) Add(last, Broken, "errors", $"The game reported {errors} error{(errors == 1 ? "" : "s")}");
        if (!match.finished) Add(last, Broken, "froze", $"{match.stopReason}. It was waiting for {match.waitingFor ?? "unknown"}");
        else if (!string.IsNullOrEmpty(match.abandonedBy)) Add(last, Odd, "abandoned", $"{match.abandonedBy} had fewer than 7 players left");
        return flags;
    }

    private static string Manager(CpuMatchRecording match, bool home) => (home ? match.homeManager : match.awayManager) ?? (home ? "Home" : "Away");

    /// <summary>"Press [T] to tackle" reads as "tackle".</summary>
    private static string Plain(string text)
    {
        int to = text.StartsWith("Press [") ? text.IndexOf(" to ", StringComparison.Ordinal) : -1;
        return to < 0 ? text : text.Substring(to + 4);
    }
}
