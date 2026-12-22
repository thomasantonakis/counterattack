using System.Collections.Generic;
using System.Linq;

// Scoped to the Draft scene so returning to the menu discards the tutorial.
public sealed class TutorialDraftSettings : GameSettings
{
    private readonly TutorialDraftScenario scenario;

    internal int Page { get; private set; }
    internal int PageCount => scenario.beforeRoll.Length;
    internal bool BeforeRoll => Page < PageCount;
    internal string OpeningMessage => scenario.beforeRoll[Page];
    internal void NextPage() => Page++;

    internal int Index { get; private set; }
    internal int Swaps { get; private set; }
    internal bool Picking => Index < scenario.rounds.Length * 4;
    internal bool Ready => !Picking && Swaps == scenario.swaps.Length;
    private TutorialDraftScenario.Pick Pick => scenario.rounds[Index / 4].picks[Index % 4];
    private TutorialDraftScenario.Swap Swap => scenario.swaps[Swaps];
    internal bool CpuTurn => Picking && Pick.team == TutorialDraftScenario.Team.Away;
    internal string Expected => Pick.player;
    internal int Shirt => Pick.shirt;
    internal string Instruction => Picking ? Pick.coaching : Ready ? scenario.completion : Swap.coaching;

    // Support both the original "Drag ..." lessons and inline "[Drag ...]" prompts.
    internal bool RequiresDrag => Picking && System.Text.RegularExpressions.Regex.IsMatch(
        Pick.coaching ?? string.Empty, @"(?:^|\[)\s*drag\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    internal bool Accepts(PlayerCard card) => Picking && !CpuTurn &&
        card != null && card.assignedPlayer?.Name == Expected;

    internal bool CanDragSlot(string source) => !Picking && !Ready &&
        source.StartsWith($"Home-{Swap.fromShirt}-", System.StringComparison.Ordinal);

    internal bool CanDrop(UnityEngine.GameObject source, string destination)
    {
        if (Picking)
            return Accepts(source.GetComponent<PlayerCard>()) && destination == $"Home-{Shirt}";
        return CanDragSlot(source.name) &&
            destination.StartsWith($"Home-{Swap.toShirt}-", System.StringComparison.Ordinal);
    }

    internal void Picked() => Index++;
    internal void Swapped() => Swaps++;

    public TutorialDraftSettings() : this(UnityEngine.Resources.Load<TutorialDraftScenario>("TutorialDraftScenario")) { }

    public TutorialDraftSettings(TutorialDraftScenario scenario)
    {
        this.scenario = scenario;
        gameMode = ApplicationManager.HotSeatGameMode;
        draft = "Regular";
        gkDraft = "Deal";
        squadSize = "16";
        referee = "Bakker - 4";
        includeTabletopia = includeTabletopiaGK = true;
        homeTeamName = "Your team";
        awayTeamName = "Opponent";
        homeTeamControl = "Human";
        awayTeamControl = "Human";
        homeRoomPersona = "AskHuman";
        awayRoomPersona = "AskHuman";
        halfDuration = 45;
        numberOfHalfs = 2;
        playerAssistance = 2;
        matchType = "Regular";
        tiebreaker = "None";
        weatherConditions = "Clear";
        ballColor = "White";
        homeTeamAbbreviation = "YOU";
        awayTeamAbbreviation = "CPU";
        homeKit = "088";
        awayKit = "021";
        homeGKKit = "gk2";
        awayGKKit = "gk3";
    }

    internal GameSettings RoomSettings()
    {
        var room = (GameSettings)MemberwiseClone();
        room.gameMode = ApplicationManager.SinglePlayerGameMode;
        room.awayTeamControl = "CPU";
        room.awayRoomPersona = "1 step";
        return room;
    }

    public List<Player> CreateDeck(List<Player> players)
    {
        scenario.ValidateScenario();
        return scenario.rounds.SelectMany(round => round.picks.OrderBy(pick => pick.displayPosition))
            .Select(pick => players.Single(player => player.Name == pick.player)).ToList();
    }
}
