using System;
using System.Collections.Generic;
using System.Linq;
using Role = DraftDecisions.StarterRole;

public sealed class CampaignStartingLineup
{
    public string Formation { get; set; }
    public int[] Jerseys { get; set; }
    public int ChangesFromStrongest { get; set; }
    public int[] RotatedIn { get; set; }
}

internal sealed class CampaignRotationPlanner
{
    private static readonly (string Name, Role[] Roles)[] Formations =
    {
        ("4-2-3-1", new[] { Role.Fullback, Role.Fullback, Role.Centerback, Role.Centerback, Role.CentralMidfielder,
            Role.Winger, Role.CentralMidfielder, Role.Striker, Role.AttackingMidfielder, Role.Winger }),
        ("3-5-2", new[] { Role.Centerback, Role.Centerback, Role.Centerback, Role.Fullback, Role.CentralMidfielder,
            Role.Fullback, Role.CentralMidfielder, Role.Striker, Role.AttackingMidfielder, Role.Striker }),
        ("3-4-3", new[] { Role.Centerback, Role.Centerback, Role.Centerback, Role.Fullback, Role.CentralMidfielder,
            Role.Winger, Role.CentralMidfielder, Role.Striker, Role.Fullback, Role.Winger }),
        ("4-4-2", new[] { Role.Fullback, Role.Fullback, Role.Centerback, Role.Centerback, Role.CentralMidfielder,
            Role.Winger, Role.CentralMidfielder, Role.Striker, Role.Striker, Role.Winger })
    };

    private const int OutfieldSlots = 10;
    private const int JerseyBits = 5;
    private const int SlotMasks = 1 << OutfieldSlots;
    private const int JerseyMask = (1 << JerseyBits) - 1;
    private static readonly float[] RoleCeilings = Enum.GetValues(typeof(Role)).Cast<Role>()
        .Select(role => DraftDecisions.GetRoleScore(new Player
        {
            Pace = 6, Heading = 6, Tackling = 6, Shooting = 6, Resilience = 6, Dribbling = 6, HighPass = 6
        }, role)).ToArray();

    private readonly int[] preference;
    private readonly float[][] ratings;
    private readonly HashSet<int> strongest;
    private readonly int[] keepers;

    public CampaignRotationPlanner(Dictionary<int, CampaignRosterPlayer> roster, int[] preference)
    {
        this.preference = preference;
        ratings = new float[CampaignDraft.SquadSize + 1][];
        foreach (int jersey in preference.Where(jersey => !CampaignDraft.IsGoalkeeperJersey(jersey)))
        {
            var card = roster[jersey];
            var player = new Player { Name = card.name, Pace = card.pace, Heading = card.heading, Tackling = card.tackling,
                Shooting = card.shooting, Resilience = card.resilience, Dribbling = card.dribbling, HighPass = card.highPass };
            ratings[jersey] = RoleCeilings.Select((ceiling, role) =>
                100f * DraftDecisions.GetRoleScore(player, (Role)role) / ceiling).ToArray();
        }

        keepers = preference.Where(CampaignDraft.IsGoalkeeperJersey)
            .OrderByDescending(jersey => roster[jersey].saving)
            .ThenByDescending(jersey => roster[jersey].handling)
            .ThenByDescending(jersey => roster[jersey].pace)
            .ThenByDescending(jersey => roster[jersey].aerial).ToArray();
        strongest = Outfield(Optimize(preference.Where(jersey => ratings[jersey] != null).ToArray(),
            null, 0).Slots).ToHashSet();
    }

    public (CampaignStartingLineup Selection, int[] MatchSquad) Plan(
        IReadOnlyDictionary<int, CampaignPlayerStatistics> stats, int targetChanges, bool protectForCup = false)
    {
        bool Available(int jersey) => !stats.TryGetValue(jersey, out var player) || player.CanPlay(jersey);
        var availableOutfield = preference.Where(jersey => ratings[jersey] != null && Available(jersey)).ToArray();
        var plan = Optimize(availableOutfield, stats, targetChanges, protectForCup);
        int[] starters = new[] { keepers.FirstOrDefault(Available) }.Concat(Outfield(plan.Slots)).ToArray();
        var selected = starters.ToHashSet();
        var bench = preference.Where(jersey => Available(jersey) && !selected.Contains(jersey)
            && !CampaignDraft.IsGoalkeeperJersey(jersey));
        int[] matchSquad = starters.Concat(new[] { keepers.FirstOrDefault(jersey => Available(jersey) && !selected.Contains(jersey)) })
            .Concat(bench).Take(CampaignDraft.SquadSize).ToArray();
        return (new CampaignStartingLineup
        {
            Formation = plan.Formation,
            Jerseys = starters,
            ChangesFromStrongest = plan.Changes,
            RotatedIn = starters.Skip(1).Where(jersey => jersey > 0 && !strongest.Contains(jersey)).ToArray()
        }, matchSquad);
    }

    private (string Formation, ulong Slots, int Changes) Optimize(int[] candidates,
        IReadOnlyDictionary<int, CampaignPlayerStatistics> stats, int targetChanges, bool protectForCup = false)
    {
        // At fixed squad size, prioritize a full XI, then avoiding fourth starts, then the
        // requested number of changes. In league fixtures, spread the second consecutive
        // starts before too many players need to be rested at once.
        var best = (Formation: Formations[0].Name, Slots: 0UL, Changes: 0);
        var bestRank = (Count: -1, AvoidFourthStarts: 0, NearTarget: 0, RestPressure: 0, Score: 0f);
        int maxChanges = stats == null ? 0 : candidates.Count(jersey => !strongest.Contains(jersey));

        foreach (var formation in Formations)
        {
            var plans = new Candidate[(maxChanges + 1) * SlotMasks];
            plans[0] = new Candidate(0, 0, 0, 0, true);
            foreach (int jersey in candidates)
            {
                int extra = stats != null && !strongest.Contains(jersey) ? 1 : 0;
                int streak = stats != null && stats.TryGetValue(jersey, out var player) ? player.Consecutive : 0;
                int tired = streak >= 3 ? 1 : 0;
                int pressure = streak == 2 && targetChanges > 2 ? 1 : 0;
                float fatigue = streak == 2 && protectForCup && extra == 0 ? 15f
                    : streak == 1 && targetChanges > 2 ? 5f : 0f;
                for (int changes = maxChanges - extra; changes >= 0; changes--)
                for (int mask = SlotMasks - 2; mask >= 0; mask--)
                {
                    var current = plans[changes * SlotMasks + mask];
                    if (!current.Valid) continue;
                    int seenRoles = 0;
                    for (int slot = 0; slot < OutfieldSlots; slot++)
                    {
                        int bit = 1 << slot;
                        if ((mask & bit) != 0) continue;
                        int role = (int)formation.Roles[slot];
                        if ((seenRoles & (1 << role)) != 0) continue;
                        seenRoles |= 1 << role;
                        int index = (changes + extra) * SlotMasks + (mask | bit);
                        var existing = plans[index];
                        float score = current.Score + ratings[jersey][role] - fatigue;
                        int totalTired = current.Tired + tired;
                        int totalPressure = current.Pressure + pressure;
                        if (existing.Valid &&
                            (-totalTired, -totalPressure, score).CompareTo((-existing.Tired, -existing.Pressure, existing.Score)) <= 0)
                            continue;
                        plans[index] = new Candidate(current.Slots | ((ulong)jersey << (slot * JerseyBits)),
                            score, totalTired, totalPressure, true);
                    }
                }
            }

            for (int changes = 0; changes <= maxChanges; changes++)
            for (int mask = 0; mask < SlotMasks; mask++)
            {
                var candidate = plans[changes * SlotMasks + mask];
                if (!candidate.Valid) continue;
                int count = 0;
                for (int bits = mask; bits != 0; bits &= bits - 1) count++;
                var rank = (count, -candidate.Tired, -Math.Abs(changes - targetChanges), -candidate.Pressure, candidate.Score);
                if (rank.CompareTo(bestRank) <= 0) continue;
                best = (formation.Name, candidate.Slots, changes);
                bestRank = rank;
            }
        }

        return best;
    }

    private static IEnumerable<int> Outfield(ulong slots)
    {
        for (int slot = 0; slot < OutfieldSlots; slot++)
            yield return (int)(slots >> (slot * JerseyBits)) & JerseyMask;
    }

    private readonly struct Candidate
    {
        public readonly ulong Slots;
        public readonly float Score;
        public readonly int Tired;
        public readonly int Pressure;
        public readonly bool Valid;
        public Candidate(ulong slots, float score, int tired, int pressure, bool valid) =>
            (Slots, Score, Tired, Pressure, Valid) = (slots, score, tired, pressure, valid);
    }
}
