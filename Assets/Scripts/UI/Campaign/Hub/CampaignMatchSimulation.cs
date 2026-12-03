using System;
using System.Collections.Generic;
using System.Linq;

public enum CampaignMatchEventKind { Goal, YellowCard, RedCard, Injury, Substitution }

public sealed class CampaignMatchEvent
{
    public CampaignMatchEventKind Kind { get; set; }
    public int Minute { get; set; }
    public string MinuteLabel { get; set; }
    public int Team { get; set; }
    public int Jersey { get; set; }
    public string PlayerLabel { get; set; }
    public int? AssistJersey { get; set; }
    public int? SubstituteJersey { get; set; }
    public int MatchesOut { get; set; }
    public bool Penalty { get; set; }
}

internal sealed class CampaignMatchSimulation
{
    private enum ChanceKind { DirectShot, BlockedSnapshot, Dribble, BlockedDribble, Header }

    private static readonly ChanceKind[] ChanceKinds = (ChanceKind[])Enum.GetValues(typeof(ChanceKind));

    internal sealed class Side
    {
        public readonly int Team;
        public readonly Dictionary<int, CampaignRosterPlayer> Roster;
        public readonly int[] Starters;
        public readonly HashSet<int> Appearances;
        public readonly HashSet<int> InitialStarters;
        public readonly HashSet<int> Booked = new();
        private readonly List<int> bench;

        public Side(int team, Dictionary<int, CampaignRosterPlayer> roster, int[] lineup)
        {
            Team = team;
            Roster = roster;
            Starters = lineup.Take(11).ToArray();
            InitialStarters = Starters.Where(jersey => jersey > 0).ToHashSet();
            Appearances = new HashSet<int>(InitialStarters);
            bench = lineup.Skip(11).Where(jersey => jersey > 0).ToList();
        }

        public int Saving => Starters[0] == 0 ? 0 : Roster[Starters[0]].saving;
        public IEnumerable<int> Outfield => Starters.Skip(1).Where(jersey => jersey > 0);

        public int? Remove(int jersey, bool substitute)
        {
            int position = Array.IndexOf(Starters, jersey);
            int replacement = substitute ? ClosestReplacement(Roster, jersey, bench) : 0;
            Starters[position] = replacement;
            if (replacement == 0) return null;
            bench.Remove(replacement);
            Appearances.Add(replacement);
            return replacement;
        }
    }

    private const int RefereeLeniency = 3; // Castolo, also used in played campaign fixtures.
    private readonly Func<int, int> roll;

    public List<CampaignMatchEvent> Events { get; } = new();

    public CampaignMatchSimulation(Func<int, int> roll) => this.roll = roll;

    public void Regulation(Side home, Side away)
    {
        var chances = ChanceKinds.SelectMany(kind => new[] { (home, away, kind), (away, home, kind) }).ToArray();
        for (int i = chances.Length - 1; i > 0; i--)
        {
            int j = roll(i + 1);
            (chances[i], chances[j]) = (chances[j], chances[i]);
        }

        for (int i = 0; i < chances.Length; i++)
        {
            var (attack, defence, kind) = chances[i];
            Chance(attack, defence, kind, i * 9 + 1 + roll(9));
        }
    }

    public void ExtraTime(Side home, Side away)
    {
        bool homeFirst = roll(2) == 0;
        var first = homeFirst ? home : away;
        var second = homeFirst ? away : home;
        Chance(first, second, ChanceKinds[roll(ChanceKinds.Length)], 91 + roll(15));
        Chance(second, first, ChanceKinds[roll(ChanceKinds.Length)], 106 + roll(15));
    }

    private void Chance(Side attack, Side defence, ChanceKind kind, int minute)
    {
        switch (kind)
        {
            case ChanceKind.DirectShot: Shot(attack, defence, minute, snapshot: false, blocked: false); break;
            case ChanceKind.BlockedSnapshot: Shot(attack, defence, minute, snapshot: true, blocked: true); break;
            case ChanceKind.Dribble: Dribble(attack, defence, minute, blocked: false); break;
            case ChanceKind.BlockedDribble: Dribble(attack, defence, minute, blocked: true); break;
            case ChanceKind.Header: Header(attack, defence, minute); break;
        }
    }

    private void Shot(Side attack, Side defence, int minute, bool snapshot, bool blocked,
        int passer = 0, bool penalty = false)
    {
        int shooter = Draw(attack, player => player.shooting, passer);
        if (shooter == 0) return;
        int die = D6();
        if ((snapshot || penalty) && die == 1) return;
        int score = GameplayScore.Total(attack.Roster[shooter].shooting, die, modifier: snapshot ? -1 : 0);
        if (blocked)
        {
            int blocker = Draw(defence, player => player.tackling);
            if (blocker != 0 && score <= defence.Roster[blocker].tackling + D6()) return;
        }
        if (defence.Starters[0] != 0 && score <= defence.Saving + D6() - (penalty ? 2 : 0)) return;

        int assist = penalty ? 0 : passer != 0 ? passer : Pick(attack.Outfield.Where(jersey => jersey != shooter).ToArray());
        var goal = Add(CampaignMatchEventKind.Goal, attack, shooter, minute);
        goal.Penalty = penalty;
        if (assist != 0) goal.AssistJersey = assist;
    }

    private void Dribble(Side attack, Side defence, int minute, bool blocked)
    {
        int dribbler = Draw(attack, player => player.dribbling);
        if (dribbler == 0) return;
        int tackler = Draw(defence, player => player.tackling);
        if (tackler != 0)
        {
            int defenceDie = D6();
            if (defenceDie == 1)
            {
                if (D6() >= attack.Roster[dribbler].resilience)
                {
                    var injury = Add(CampaignMatchEventKind.Injury, attack, dribbler, minute);
                    injury.SubstituteJersey = attack.Remove(dribbler, substitute: true);
                }
                if (D6() >= RefereeLeniency)
                {
                    Add(CampaignMatchEventKind.YellowCard, defence, tackler, minute);
                    if (!defence.Booked.Add(tackler))
                    {
                        Add(CampaignMatchEventKind.RedCard, defence, tackler, minute);
                        defence.Remove(tackler, substitute: false);
                    }
                }
                Shot(attack, defence, minute, snapshot: false, blocked: false, passer: dribbler, penalty: true);
                return;
            }

            if (attack.Roster[dribbler].dribbling + D6() <= defence.Roster[tackler].tackling + defenceDie) return;
        }
        Shot(attack, defence, minute, snapshot: true, blocked: blocked, passer: dribbler);
    }

    private void Header(Side attack, Side defence, int minute)
    {
        int passer = Draw(attack, player => player.highPass);
        if (passer == 0 || !HighPassManager.IsAccurate(attack.Roster[passer].highPass, D6())) return;
        int header = Draw(attack, player => player.heading, passer);
        if (header == 0) return;
        int defender = Draw(defence, player => player.heading);
        int die = D6();
        if (die == 1) return;
        int score = attack.Roster[header].heading + die;
        if (defender != 0 && score <= defence.Roster[defender].heading + D6()) return;
        int keeper = defence.Starters[0];
        if (keeper != 0 && score <= defence.Roster[keeper].aerial + D6()) return;
        Add(CampaignMatchEventKind.Goal, attack, header, minute).AssistJersey = passer;
    }

    internal static int ClosestReplacement(Dictionary<int, CampaignRosterPlayer> roster, int jersey, IEnumerable<int> bench)
    {
        bool keeper = CampaignDraft.IsGoalkeeperJersey(jersey);
        var player = roster[jersey];
        return bench.Where(candidate => CampaignDraft.IsGoalkeeperJersey(candidate) == keeper)
            .OrderBy(candidate => Distance(player, roster[candidate], keeper)).FirstOrDefault();
    }

    private static int Distance(CampaignRosterPlayer player, CampaignRosterPlayer candidate, bool keeper)
    {
        int common = Math.Abs(player.pace - candidate.pace) + Math.Abs(player.dribbling - candidate.dribbling)
            + Math.Abs(player.highPass - candidate.highPass) + Math.Abs(player.resilience - candidate.resilience);
        return common + (keeper
            ? Math.Abs(player.aerial - candidate.aerial) + Math.Abs(player.saving - candidate.saving)
                + Math.Abs(player.handling - candidate.handling)
            : Math.Abs(player.heading - candidate.heading) + Math.Abs(player.shooting - candidate.shooting)
                + Math.Abs(player.tackling - candidate.tackling));
    }

    private CampaignMatchEvent Add(CampaignMatchEventKind kind, Side side, int jersey, int minute)
    {
        var entry = new CampaignMatchEvent { Kind = kind, Team = side.Team, Jersey = jersey, Minute = minute };
        Events.Add(entry);
        return entry;
    }

    private int Draw(Side side, Func<CampaignRosterPlayer, int> attribute, int excluded = 0) =>
        Pick(side.Outfield.Where(jersey => jersey != excluded)
            .OrderByDescending(jersey => attribute(side.Roster[jersey])).Take(3).ToArray());

    private int Pick(int[] candidates) => candidates.Length == 0 ? 0 : candidates[roll(candidates.Length)];
    private int D6() => 1 + roll(6);
}
