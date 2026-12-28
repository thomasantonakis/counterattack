using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

/// <summary>
/// Everything needed to watch an unattended match again: where everyone stood, what was chosen and what was rolled.
/// It is a recording, not a second simulation, so it stays exact after the game's code changes and it also shows how a
/// match that stopped got there.
/// </summary>
public sealed class CpuMatchRecording
{
    [Serializable]
    public sealed class Player
    {
        public string name;
        public int number;
        public bool home, keeper;
        /// <summary>For the totals of a duel: tackling, dribbling, heading, shooting, and saving for a goalkeeper.</summary>
        public int tk, dr, hd, sh, sv;
        /// <summary>Pace, to see how much of it a run used.</summary>
        public int pa;
    }

    /// <summary>One change. The names are short because a full match has thousands of them.</summary>
    [Serializable]
    public sealed class Step
    {
        /// <summary>Game seconds since the start, and seconds on the clock of this half.</summary>
        public double t, c;
        public int h;
        /// <summary>Players who moved: player, x, z, and so on. x = <see cref="Off"/> means off the pitch.</summary>
        public List<int> m;
        /// <summary>The ball's new hex.</summary>
        public int[] b;
        /// <summary>The new score.</summary>
        public int[] s;
        /// <summary>
        /// What happened. The first letter says what it is: H or A a choice of the home or away manager, D a die,
        /// G a goal and E any other event. A match that is followed live also has W, the reasons for the H or A after it,
        /// and X, an error of the game.
        /// </summary>
        public List<string> e;
    }

    public const int Off = -99;

    public string homeTeam, awayTeam, homeManager, awayManager, gameVersion;
    public int seed, halfMinutes, halves;
    public List<Player> players = new();
    public List<Step> steps = new();
    public bool finished;
    public string stopReason, waitingFor, abandonedBy;
    /// <summary>Moments to look at. See <see cref="CpuMatchReview"/>.</summary>
    public List<CpuMatchReview.Flag> flags;

    [JsonIgnore] private readonly List<PlayerToken> known = new();
    [JsonIgnore] private readonly List<(int x, int z)> places = new();
    [JsonIgnore] private (int x, int z) ball = (Off, Off);
    [JsonIgnore] private (int home, int away) score = (-1, -1);
    [JsonIgnore] private Step open;

    /// <summary>Notes the dice, the goals and the announcements from now on, until <see cref="StopListening"/>.</summary>
    public void Listen()
    {
        MatchEventAnnouncements.Published += OnAnnouncement;
        GameplayAudioEvents.GoalConfirmed += OnGoal;
        MatchManager.DiceRolled += OnDice;
    }

    public void StopListening()
    {
        MatchEventAnnouncements.Published -= OnAnnouncement;
        GameplayAudioEvents.GoalConfirmed -= OnGoal;
        MatchManager.DiceRolled -= OnDice;
    }

    private void OnAnnouncement(MatchBannerEvent kind, string detail)
        => Note('E', MatchEventAnnouncements.Caption(kind) + (string.IsNullOrEmpty(detail) ? string.Empty : ": " + detail));

    private void OnGoal(GameplayAudioEvents.GoalCue goal) => Note('G', goal.HomeScored ? homeTeam : awayTeam);

    private void OnDice(GameplayDiceRollResult dice, PlayerToken roller, IReadOnlyDictionary<string, string> details)
        => Note('D', $"{dice.context.Replace('_', ' ')}: {(dice.isJackpot ? "star" : dice.roll.ToString())}"
            // Only a steal from a running dribbler can be a foul.
            + (details != null && details.TryGetValue("isDribblerRunning", out string running) && running == "True" ? " while dribbling" : string.Empty)
            + (roller != null ? $" ({roller.playerName})" : string.Empty));

    /// <summary>Adds an event to the change that is being recorded.</summary>
    public void Note(char kind, string text) => (Open.e ??= new List<string>()).Add(kind + text);

    private Step Open => open ??= new Step();

    /// <summary>Compares the pitch with the last look and keeps what changed.</summary>
    public void Look(MatchManager match, double gameSeconds)
    {
        foreach (var token in match.playerTokenManager.allTokens)
        {
            if (token == null || known.Contains(token)) continue;
            known.Add(token);
            places.Add((Off, Off));
            players.Add(new Player { name = token.playerName, number = token.jerseyNumber, home = token.isHomeTeam, keeper = token.IsGoalKeeper,
                tk = token.tackling, dr = token.dribbling, hd = token.IsGoalKeeper ? token.aerial : token.heading, sh = token.shooting, sv = token.saving, pa = token.pace });
        }
        for (int i = 0; i < known.Count; i++)
        {
            var token = known[i];
            // A substitute takes over the token of the player who went off, and is a new player from the next look on.
            if (token != null && token.playerName != players[i].name) known[i] = token = null;
            var place = token != null && token.isPlaying && !token.isSentOff ? Place(token.GetCurrentHex()) : (Off, Off);
            if (place == places[i]) continue;
            places[i] = place;
            (Open.m ??= new List<int>()).AddRange(new[] { i, place.Item1, place.Item2 });
        }
        var ballNow = Place(match.ball.GetCurrentHex());
        if (ballNow != ball)
        {
            ball = ballNow;
            Open.b = new[] { ball.x, ball.z };
        }
        var stats = match.gameData.stats;
        var scoreNow = (stats.homeTeamStats.totalGoals, stats.awayTeamStats.totalGoals);
        if (scoreNow != score)
        {
            score = scoreNow;
            Open.s = new[] { score.home, score.away };
        }
        if (open == null) return;
        open.t = Math.Round(gameSeconds, 2);
        open.c = Math.Round(match.OnlineRegulationSeconds, 1);
        open.h = match.CurrentHalf;
        steps.Add(open);
        open = null;
    }

    private static (int, int) Place(HexCell hex) => hex == null ? (Off, Off) : (hex.coordinates.x, hex.coordinates.z);

    /// <summary>Written as a script, because a page opened from disk may load scripts but not data files.</summary>
    public void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, "showMatch(" + JsonConvert.SerializeObject(this, Formatting.None,
            new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }) + ")");
    }
}
