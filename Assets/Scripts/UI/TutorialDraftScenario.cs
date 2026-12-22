using System;
using System.Linq;
using UnityEngine;

public sealed class TutorialDraftScenario : ScriptableObject
{
    public enum Team { Home, Away }

    [Serializable]
    public class Pick
    {
        public string player;
        public Team team;
        [Range(2, 16)] public int shirt;
        [Range(1, 4)] public int displayPosition;
        [TextArea] public string coaching;
    }

    [Serializable]
    public class Round
    {
        [Tooltip("Four picks in turn order. Display position controls the deal independently.")]
        public Pick[] picks;
    }

    [Serializable]
    public class Swap
    {
        public int fromShirt, toShirt;
        [TextArea] public string coaching;
    }

    [TextArea(2, 5)] public string[] beforeRoll;
    public Round[] rounds;
    public Swap[] swaps;
    [TextArea] public string completion;

    public void ValidateScenario()
    {
        if (beforeRoll == null || beforeRoll.Length < 1 || beforeRoll.Length > 3 || beforeRoll.Any(string.IsNullOrWhiteSpace))
            throw new InvalidOperationException("Enter one to three coaching messages before the first roll.");
        if (rounds.Length != 7 || rounds.Any(r => r.picks.Length != 4 ||
            !r.picks.Select(p => p.displayPosition).OrderBy(n => n).SequenceEqual(Enumerable.Range(1, 4))))
            throw new InvalidOperationException("Each of seven rounds needs display positions 1 through 4.");
        var picks = rounds.SelectMany(r => r.picks).ToArray();
        if (picks[0].team != Team.Home || picks.Select(p => p.player).Distinct().Count() != 28)
            throw new InvalidOperationException("Home must pick first and all 28 cards must be unique.");
        foreach (Team team in Enum.GetValues(typeof(Team)))
            if (!picks.Where(p => p.team == team).Select(p => p.shirt).OrderBy(n => n)
                .SequenceEqual(Enumerable.Range(2, 15).Where(n => n != 12)))
                throw new InvalidOperationException($"{team} needs one pick per outfield shirt.");
        if (swaps.Any(s => s.fromShirt == s.toShirt || !Outfield(s.fromShirt) || !Outfield(s.toShirt)))
            throw new InvalidOperationException("Each swap needs two different outfield shirts.");
    }

    private static bool Outfield(int shirt) => shirt >= 2 && shirt <= 16 && shirt != 12;
}
