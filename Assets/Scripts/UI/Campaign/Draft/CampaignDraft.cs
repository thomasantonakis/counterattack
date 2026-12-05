using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CounterAttack.Online;

public sealed class CampaignDraft
{
    public const int SquadSize = 18;
    public const int Rounds = 16;
    public const int HumanTeamIndex = 0;

    private static readonly string[] OpponentNames =
    {
        "Spreadsheet Spartans", "SC Ontario", "Midwest Bruins FC", "AS Romans", "Aurora FC",
        "Wasatch Woodpeckers FC", "FCD Vignareal", "AFC Sheffield", "Dynamo Giffen IF", "Priory Thistle",
        "Jedi Knights FC", "FC Grün-Weiß Galoppa", "FC Paços de Ferreira", "Willen Hatters",
        "Pingu Family FC", "ES Val Baugeois", "Winfield Wanderers", "Bielsismo", "Swanley Wanderers",
        "Zenit Belgica", "Uzice United", "Athens Hounds", "Football Fortunes", "FC Caley", "Warsaw Snapshooters"
    };

    private const string ReserveOpponentName = "Squidward Tentacles";

    public sealed class Team
    {
        private readonly Player[] players = new Player[SquadSize];
        private readonly Goalkeeper[] keepers;
        public string Name { get; }
        public int Picks { get; private set; }

        internal Team(string name, IEnumerable<Goalkeeper> deal)
        {
            Name = name;
            keepers = DraftManager.GetGoalkeeperDealOrder(deal).ToArray();
        }

        public Goalkeeper GoalkeeperAt(int jersey) => jersey == 1 ? keepers[0] : jersey == 12 ? keepers[1] : null;
        public Player OutfielderAt(int jersey) => players[jersey - 1];
        public IEnumerable<Player> Outfielders => players.Where(player => player != null);

        internal int FirstOutfieldVacancy()
        {
            for (int jersey = 2; jersey <= SquadSize; jersey++)
                if (jersey != 12 && OutfielderAt(jersey) == null)
                    return jersey;
            return 0;
        }

        internal void Assign(Player player, int jersey)
        {
            players[jersey - 1] = player;
            Picks++;
        }

        internal void ArrangeCpuRoster()
        {
            var starters = DraftDecisions.BuildSophisticatedStarterAssignments(Outfielders);
            var startingPlayers = new HashSet<Player>(starters.Select(assignment => assignment.Player));
            var bench = Outfielders.Where(player => !startingPlayers.Contains(player)).ToArray();
            Array.Clear(players, 0, players.Length);
            foreach (var assignment in starters)
                players[assignment.JerseyNumber - 1] = assignment.Player;
            foreach (var player in bench)
                players[FirstOutfieldVacancy() - 1] = player;
        }

        internal void Swap(int first, int second)
        {
            if (IsGoalkeeperJersey(first))
                (keepers[0], keepers[1]) = (keepers[1], keepers[0]);
            else
                (players[first - 1], players[second - 1]) = (players[second - 1], players[first - 1]);
        }
    }

    private readonly Team[] teams;
    private readonly int[] firstRound;
    private readonly List<Player> available;
    private int picksMade;
    public IReadOnlyList<Team> Teams { get; }
    public IReadOnlyList<int> FirstRoundOrder { get; }
    public IReadOnlyList<Player> Available { get; }
    public int Round => Math.Min(Rounds, picksMade / teams.Length + 1);
    public int PositionInRound => IsComplete ? teams.Length : picksMade % teams.Length + 1;
    public bool IsComplete => picksMade == teams.Length * Rounds;
    public bool IsConfirmed { get; private set; }
    public int CurrentTeamIndex => IsComplete ? -1 : firstRound[(picksMade / teams.Length + picksMade % teams.Length) % teams.Length];

    public CampaignDraft(string humanName, int teamCount, IEnumerable<Player> outfielders,
        IEnumerable<Goalkeeper> goalkeepers, Random random, CampaignFormat format = CampaignFormat.League)
    {
        available = outfielders.ToList();
        var goalkeeperDeck = goalkeepers.ToArray();
        if (teamCount < 4 || available.Count < teamCount * Rounds || goalkeeperDeck.Length < teamCount * 2)
            throw new ArgumentException("The selected clubs need 16 outfielders and two goalkeepers each.");

        firstRound = Enumerable.Range(0, teamCount).ToArray();
        Shuffle(firstRound, random);
        FirstRoundOrder = Array.AsReadOnly(firstRound);
        Shuffle(goalkeeperDeck, random);
        teams = new Team[teamCount];
        var opponentNames = DrawOpponentNames(humanName, teamCount, format, random);
        for (int index = 0; index < teams.Length; index++)
        {
            string teamName = index == HumanTeamIndex ? humanName : opponentNames[index - 1];
            teams[index] = new Team(teamName, goalkeeperDeck.Skip(index * 2).Take(2));
        }
        Teams = Array.AsReadOnly(teams);
        Available = available.AsReadOnly();
    }

    public static bool NeedsDraft(CampaignFormat format) => format != CampaignFormat.WorldCup;

    public static CampaignDraft FromCatalog(CampaignSetup setup, Random random)
    {
        var cards = OfflineContentAccess.LoadCampaignDraftPool();
        Dictionary<string, string> Fields(OnlineDraftCard card) => new Dictionary<string, string>
        {
            ["Name"] = card.name, ["Nationality"] = card.country, ["Type"] = card.type,
            ["entitlement_id"] = card.EntitlementId,
            ["Pace"] = card.pace.ToString(), ["Dribbling"] = card.dribbling.ToString(),
            ["Heading"] = card.heading.ToString(), ["HighPass"] = card.highPass.ToString(),
            ["Resilience"] = card.resilience.ToString(), ["Shooting"] = card.shooting.ToString(),
            ["Tackling"] = card.tackling.ToString(), ["Aerial"] = card.aerial.ToString(),
            ["Saving"] = card.saving.ToString(), ["Handling"] = card.handling.ToString()
        };
        return new CampaignDraft(setup.TeamName, setup.TeamCount,
            cards.Where(card => !card.goalkeeper).Select(card => new Player(Fields(card))),
            cards.Where(card => card.goalkeeper).Select(card => new Goalkeeper(Fields(card))), random, setup.Format);
    }

    public bool TryHumanPick(Player player, int jersey = 0)
    {
        return CurrentTeamIndex == HumanTeamIndex && TryPick(player, jersey);
    }

    public DraftDecisions.DraftContext GetCpuPickContext()
    {
        int team = CurrentTeamIndex;
        if (team <= HumanTeamIndex) return null;
        return new DraftDecisions.DraftContext(available, teams[team].Outfielders,
            "Away", Round, Rounds, teams.Length - picksMade % teams.Length, 0);
    }

    public static Player ChooseCpuPlayer(DraftDecisions.DraftContext context)
    {
        // Single Player's Codex Tactician uses the Sophisticated squad evaluator.
        return DraftDecisions.ChooseOutfielderFromFullPool(context).SelectedPlayer;
    }

    public bool TryCpuPick(int team, Player player)
    {
        return team > HumanTeamIndex && team == CurrentTeamIndex && TryPick(player, 0);
    }

    public bool HasHumanPlayerAt(int jersey) => ValidJersey(jersey)
        && (IsGoalkeeperJersey(jersey) ? teams[HumanTeamIndex].GoalkeeperAt(jersey) != null
            : teams[HumanTeamIndex].OutfielderAt(jersey) != null);

    public bool CanSwapHumanJerseys(int first, int second) =>
        !IsConfirmed && HasHumanPlayerAt(first) && ValidJersey(second) && first != second
        && IsGoalkeeperJersey(first) == IsGoalkeeperJersey(second);

    public bool SwapHumanJerseys(int first, int second)
    {
        if (!CanSwapHumanJerseys(first, second)) return false;
        teams[HumanTeamIndex].Swap(first, second);
        return true;
    }

    public bool Confirm()
    {
        if (!IsComplete || IsConfirmed) return false;
        for (int team = HumanTeamIndex + 1; team < teams.Length; team++)
            teams[team].ArrangeCpuRoster();
        IsConfirmed = true;
        return true;
    }

    public static bool IsGoalkeeperJersey(int jersey) => jersey == 1 || jersey == 12;

    private bool TryPick(Player player, int jersey)
    {
        if (player == null) return false;
        var team = teams[CurrentTeamIndex];
        if (jersey == 0) jersey = team.FirstOutfieldVacancy();
        if (!ValidJersey(jersey) || IsGoalkeeperJersey(jersey) || team.OutfielderAt(jersey) != null
            || !available.Remove(player))
            return false;
        team.Assign(player, jersey);
        picksMade++;
        return true;
    }

    private static bool ValidJersey(int jersey) => jersey >= 1 && jersey <= SquadSize;

    private static string[] DrawOpponentNames(string humanName, int teamCount, CampaignFormat format, Random random)
    {
        string playerName = NormalizeClubName(humanName);
        var candidates = OpponentNames.Where(name => !NamesClash(playerName, NormalizeClubName(name))).ToList();
        if (teamCount == OpponentNames.Length + 1 && candidates.Count < OpponentNames.Length
            && format is CampaignFormat.League or CampaignFormat.Season)
            candidates.Add(ReserveOpponentName);

        var names = candidates.ToArray();
        Shuffle(names, random);
        var drawn = names.Take(teamCount - 1).ToList();
        // Keep larger catalogs playable if they can field more clubs than the name pool.
        for (int number = 1; drawn.Count < teamCount - 1; number++)
        {
            string name = $"Team {number}";
            if (!NamesClash(playerName, NormalizeClubName(name)))
                drawn.Add(name);
        }
        return drawn.ToArray();
    }

    private static string NormalizeClubName(string name)
    {
        string normalized = (name ?? string.Empty).Normalize(NormalizationForm.FormD)
            .ToLowerInvariant().Replace("ß", "ss").Replace(".", string.Empty);
        normalized = Regex.Replace(normalized, @"\p{M}", string.Empty);
        normalized = Regex.Replace(normalized, @"[^\p{L}\p{N}]+", " ").Trim();
        normalized = Regex.Replace(normalized, @"^(?:afc|as|es|fc|fcd|sc) | (?:afc|fc|if|sc)$", string.Empty);
        return normalized.Replace(" ", string.Empty);
    }

    private static bool NamesClash(string first, string second)
    {
        if (first == second) return true;
        if (first.Length > second.Length) (first, second) = (second, first);

        int lengthDifference = second.Length - first.Length;
        // A short truncation such as Roma/Romans still looks like the same club.
        if (lengthDifference == 2 && first.Length >= 4 && second.StartsWith(first, StringComparison.Ordinal))
            return true;
        if (lengthDifference > 1) return false;

        int mismatch = 0;
        while (mismatch < first.Length && first[mismatch] == second[mismatch])
            mismatch++;

        // Allow one insertion, deletion, substitution, or adjacent transposition.
        if (first.Length < second.Length)
            return first.Substring(mismatch) == second.Substring(mismatch + 1);
        if (first.Substring(mismatch + 1) == second.Substring(mismatch + 1))
            return true;
        return mismatch + 1 < first.Length
            && first[mismatch] == second[mismatch + 1]
            && first[mismatch + 1] == second[mismatch]
            && first.Substring(mismatch + 2) == second.Substring(mismatch + 2);
    }

    private static void Shuffle<T>(T[] values, Random random)
    {
        for (int index = values.Length - 1; index > 0; index--)
        {
            int other = random.Next(index + 1);
            (values[index], values[other]) = (values[other], values[index]);
        }
    }
}
