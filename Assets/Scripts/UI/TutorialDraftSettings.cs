using System.Collections.Generic;
using System.Linq;

// Scoped to the Draft scene so returning to the menu discards the tutorial.
public sealed class TutorialDraftSettings : GameSettings
{
    private static readonly string[] Cards =
    {
        "Fruin", "Longo", "Stewart", "Kalla",
        "Ruiz", "Denier", "Gortz", "Patras",
        "Baez", "Ferraro", "Rusu", "Marell",
        "Gaham", "Petersen", "Sang", "Buzek",
        "André Noruega", "Walton", "Pavlovic", "Wilson",
        "Vladoiu", "Kanaras", "Muirhead", "Littlewood",
        "Yaneva", "Bank", "Ribeiro", "O'Connor"
    };

    public TutorialDraftSettings()
    {
        gameMode = ApplicationManager.SinglePlayerGameMode;
        draft = "Regular";
        gkDraft = "Deal";
        squadSize = "16";
        referee = "Bakker - 4";
        includeTabletopia = includeTabletopiaGK = true;
        homeTeamName = "Your team";
        awayTeamName = "Opponent";
        homeTeamControl = "Human";
        awayTeamControl = "CPU";
        homeRoomPersona = "AskHuman";
        awayRoomPersona = "1 step";
        homeKit = "blue";
        awayKit = "red";
    }

    public List<Player> CreateDeck(List<Player> players)
    {
        return Cards.Select(name => players.Single(player => player.Name == name)).ToList();
    }
}
