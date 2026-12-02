using System;
using System.Collections.Generic;
using System.Linq;

namespace CounterAttack.Online
{
    public sealed partial class OnlineDraftAuthority
    {
        private bool goalkeeperPhase;
        private List<OnlineDraftCard> pool=new(),outfieldPool=new();
        private bool FreeSelection=>goalkeeperPhase || settings.draft!="Regular";
        private bool Repeatable=>goalkeeperPhase?settings.gkDraft=="Arcade":settings.draft=="Arcade";
        private bool ArcadePoolOpen=>Repeatable && (phase=="pick" || phase=="review" && !(homeReady && awayReady));
        private static IOrderedEnumerable<OnlineDraftCard> RankKeepers(IEnumerable<OnlineDraftCard> cards)=>cards.OrderByDescending(c=>c.saving).ThenByDescending(c=>c.handling).ThenByDescending(c=>c.pace).ThenByDescending(c=>c.aerial).ThenByDescending(c=>c.name);
        private static IOrderedEnumerable<OnlineDraftCard> RankOutfield(IEnumerable<OnlineDraftCard> cards)=>cards.OrderByDescending(c=>c.shooting+c.dribbling+c.pace+c.tackling+c.heading).ThenByDescending(c=>c.shooting).ThenByDescending(c=>c.pace).ThenByDescending(c=>c.dribbling).ThenByDescending(c=>c.tackling).ThenByDescending(c=>c.name);
        private bool StageFull(OnlineDraftCard[] roster)=>roster.Where((_,i)=>(i is 0 or 11)==goalkeeperPhase).All(c=>c!=null);
        private void BeginOutfield()
        {
            goalkeeperPhase=false;homeReady=awayReady=false;homeRoll=awayRoll=0;round=1;turn=OnlineTeam.Home;
            if(settings.draft=="Regular")phase="roll";
            else{pool=outfieldPool;phase=settings.draft=="Arcade"?"pick":"roll";}
        }
        private void InitializeInternational(OnlineDraftCard[] all)
        {
            for(int team=0;team<2;team++)
            {
                var roster = team == 0 ? home : away;
                string name = team == 0 ? settings.homeTeamName : settings.awayTeamName;
                var internationalRoster = BuildInternationalRoster(all, name, roster.Length);
                Array.Copy(internationalRoster, roster, roster.Length);
            }
            phase="review";
        }

        internal static OnlineDraftCard[] BuildInternationalRoster(OnlineDraftCard[] all, string name, int size)
        {
            var roster = new OnlineDraftCard[size];
            var selected = all.Where(card =>
                string.Equals(card.type?.Trim(), "World Cup", StringComparison.OrdinalIgnoreCase)
                && string.Equals(card.country?.Trim(), name?.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
            var keepers = RankKeepers(selected.Where(card => card.goalkeeper)).Take(2).ToArray();
            var players = selected.Where(card => !card.goalkeeper)
                .OrderBy(card => card.squadNumber <= 0)
                .ThenBy(card => card.squadNumber <= 0 ? int.MaxValue : card.squadNumber)
                .ThenBy(card => card.name).ToArray();
            if (keepers.Length != 2 || players.Length < size - 2)
                throw new ArgumentException("International roster is incomplete: " + name);

            roster[0] = keepers[0];
            roster[11] = keepers[1];
            var assigned = new HashSet<string>();
            foreach (var card in players)
            {
                int index = card.squadNumber - 1;
                if (index < 0 || index >= roster.Length || index is 0 or 11 || roster[index] != null) continue;
                roster[index] = card;
                assigned.Add(card.id);
            }
            foreach (var card in players.Where(card => !assigned.Contains(card.id)))
            {
                int index = Array.FindIndex(roster, entry => entry == null);
                if (index < 0) break;
                roster[index] = card;
            }
            return roster;
        }
    }
}
