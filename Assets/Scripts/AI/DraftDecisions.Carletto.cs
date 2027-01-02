using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// How Carletto drafts and picks his eleven, from the owner's rules of 1 January 2027. The other managers keep the Sophisticated draft.
/// A 6 always counts, a good dribbler is taken when one is found, and a player can be taken so that the other manager does not get him.
/// </summary>
public static partial class DraftDecisions
{
    public const int GoodDribbler = 5;
    private const int GoodTackler = 5, ManyTacklers = 3;

    public static bool HasGoodDribbler(IEnumerable<Player> players) => players.Any(player => player.Dribbling >= GoodDribbler);

    public static DraftAction ChooseCarlettoOutfielder(DraftContext context)
    {
        var best = CarlettoScores(context).OrderByDescending(score => score.value).ThenBy(score => score.player.Name, StringComparer.Ordinal).FirstOrDefault();
        return best.player == null ? default : new DraftAction(DraftProfile.Sophisticated, best.player, context.Team, GetRosterPanelName(context.Team));
    }

    public static string DescribeCarlettoDecision(DraftContext context) => "Carletto's draft: " + string.Join(", ", CarlettoScores(context)
        .OrderByDescending(score => score.value).Select(score => $"{score.player.Name} {FormatScore(score.own)} for us, {FormatScore(score.denied)} kept from them"));

    /// <summary>What each player on the table adds to the own team, and what the other team loses when it cannot have that player.</summary>
    public static List<(Player player, float own, float denied, float value)> CarlettoScores(DraftContext context)
    {
        // The other manager still gets the best of the players who are left, so only the difference to that one is taken away.
        const float denying = .6f;
        var visible = context?.VisiblePlayers ?? new List<Player>();
        var own = Gains(context?.RosterPlayers, context?.RivalPlayers, visible);
        var theirs = Gains(context?.RivalPlayers, context?.RosterPlayers, visible);
        var scores = new List<(Player, float, float, float)>();
        for (int i = 0; i < visible.Count; i++)
        {
            float next = 0f;
            for (int other = 0; other < visible.Count; other++) if (other != i) next = Math.Max(next, theirs[other]);
            float denied = visible.Count < 2 ? 0f : Math.Max(0f, theirs[i] - next);
            scores.Add((visible[i], own[i], denied, own[i] + denying * denied));
        }
        return scores;
    }

    private static List<float> Gains(IReadOnlyList<Player> roster, IReadOnlyList<Player> against, IReadOnlyList<Player> candidates)
    {
        const float firstDribbler = 12f, againstTacklers = 6f, onTheBench = .25f;
        var team = (roster ?? new List<Player>()).ToList();
        bool needsDribbler = !HasGoodDribbler(team);
        bool manyTacklers = (against ?? new List<Player>()).Count(player => player.Tackling >= GoodTackler) >= ManyTacklers;
        // The first good dribbler changes the plan. Both squads are judged by the new one, or the team would look worse with him.
        float throughTheAir = BestEleven(team, needsDribbler, out _), onTheGround = needsDribbler ? BestEleven(team, false, out _) : throughTheAir;
        var gains = new List<float>();
        foreach (var candidate in candidates)
        {
            team.Add(candidate);
            bool first = needsDribbler && candidate.Dribbling >= GoodDribbler;
            float gain = BestEleven(team, needsDribbler && !first, out var eleven) - (first ? onTheGround : throughTheAir);
            team.RemoveAt(team.Count - 1);
            if (!eleven.Any(starter => starter.Player == candidate)) gain += onTheBench * GetRoleScore(candidate, GetBestRole(candidate));
            if (first) gain += firstDribbler + (manyTacklers ? againstTacklers : 0f);
            gains.Add(gain + GetOverallQualityAdjustment(candidate));
        }
        return gains;
    }

    public static List<StarterAssignment> BuildCarlettoStarters(IEnumerable<Player> rosterPlayers)
    {
        var players = (rosterPlayers ?? Enumerable.Empty<Player>()).Where(player => player != null).ToList();
        BestEleven(players, !HasGoodDribbler(players), out var eleven);
        return eleven;
    }

    private static readonly int[] Places = Enumerable.Range(0, 1 << 10).Select(taken => Convert.ToString(taken, 2).Count(bit => bit == '1')).ToArray();

    /// <summary>The best way to fill the ten places. Without a good dribbler the team attacks with headers and quick wingers.</summary>
    private static float BestEleven(List<Player> players, bool throughTheAir, out List<StarterAssignment> eleven)
    {
        int seats = FormationSlots.Length, masks = 1 << seats;
        var worth = new float[players.Count, seats];
        for (int p = 0; p < players.Count; p++)
            for (int seat = 0; seat < seats; seat++) worth[p, seat] = CarlettoSlotScore(players[p], FormationSlots[seat], throughTheAir);
        // best[p, taken]: what the players from p on can still add when these places are taken.
        var best = new float[players.Count + 1, masks];
        var choice = new sbyte[players.Count + 1, masks];
        for (int p = players.Count - 1; p >= 0; p--)
            for (int taken = 0; taken < masks; taken++)
            {
                // The players before this one cannot have filled more places than they are.
                if (Places[taken] > p) continue;
                float most = best[p + 1, taken];
                sbyte at = -1;
                for (int seat = 0; seat < seats; seat++)
                {
                    if ((taken & 1 << seat) != 0) continue;
                    float total = worth[p, seat] + best[p + 1, taken | 1 << seat];
                    if (total > most) (most, at) = (total, (sbyte)seat);
                }
                (best[p, taken], choice[p, taken]) = (most, at);
            }
        eleven = new List<StarterAssignment>();
        for (int p = 0, taken = 0; p < players.Count; p++)
        {
            int seat = choice[p, taken];
            if (seat < 0) continue;
            var slot = FormationSlots[seat];
            eleven.Add(new StarterAssignment(players[p], slot.Role, slot.RoleName, slot.JerseyNumber, worth[p, seat]));
            taken |= 1 << seat;
        }
        eleven.Sort((first, second) => first.JerseyNumber.CompareTo(second.JerseyNumber));
        return best[0, 0];
    }

    private static float CarlettoSlotScore(Player player, FormationSlot slot, bool throughTheAir)
    {
        var role = slot.Role;
        bool wing = role == StarterRole.Winger, ten = role == StarterRole.AttackingMidfielder, striker = role == StarterRole.Striker;
        bool middle = role == StarterRole.CentralMidfielder, centre = role == StarterRole.Centerback, back = role == StarterRole.Fullback;
        float score = GetSlotScore(player, slot);
        if (player.Dribbling >= GoodDribbler)
        {
            score += ten ? 9f : wing ? 8f : middle ? 5f : striker ? 2f : 0f;
            // The quicker of two dribblers, and the one who also shoots is the number 10.
            if ((ten || wing) && player.Pace >= 5) score += 2f;
            if (ten && player.Shooting >= 5) score += 3f;
        }
        if (player.Dribbling >= 6) score += ten || wing || middle ? 4f : 0f;
        if (player.Shooting >= 6) score += striker ? 7f : ten ? 5f : wing ? 3f : 0f;
        if (player.Heading >= 6) score += striker ? 6f : centre ? 5f : middle ? 3f : 0f;
        if (player.Tackling >= 6) score += centre ? 6f : middle || back ? 5f : 0f;
        // For the others the plain score already has a price on pace 6.
        if (player.Pace >= 6) score += centre || middle ? 3f : 0f;
        if (!throughTheAir) return score;
        if (player.Heading >= 5) score += striker ? 4f : ten || middle ? 2f : 0f;
        if (player.Pace >= 6 && wing) score += 4f;
        if (player.HighPass >= 6) score += middle || back ? 2f : 0f;
        return score;
    }
}
