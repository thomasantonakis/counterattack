using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class AIManager : MonoBehaviour
{
    public static AIManager Instance { get; private set; }

    public enum Persona
    {
        Greedy,
        Sophisticated
    }

    /// <summary>
    /// The CPU that learns in the league (<see cref="QuickManager"/>). It answers at once instead of searching.
    /// </summary>
    /// <remarks>The first version that got a name. A clearly stronger version gets the name of a better manager and is added to <see cref="Gaffers"/>.</remarks>
    public const string GafferPersona = "Mike Bassett";

    /// <summary>The managers a person can play against, from the first to the best. The place in the list is their <see cref="ManagerTactics.generation"/>, from 1.</summary>
    public static readonly string[] Gaffers = { GafferPersona, "Ted Lasso", "Carletto" };

    /// <summary>What Mike Bassett was called before. A match saved under one of these names goes on against him.</summary>
    private static readonly string[] EarlierGafferNames = { "The Gaffer" };

    public static bool IsGaffer(string personaName) => GafferGeneration(personaName) > 0;

    /// <summary>Which of the <see cref="Gaffers"/> this is, from 1. 0 for everybody else.</summary>
    public static int GafferGeneration(string personaName)
    {
        string name = personaName?.Trim();
        if (System.Array.Exists(EarlierGafferNames, earlier => string.Equals(name, earlier, System.StringComparison.OrdinalIgnoreCase))) return ManagerTactics.MikeBassett;
        return System.Array.FindIndex(Gaffers, gaffer => string.Equals(name, gaffer, System.StringComparison.OrdinalIgnoreCase)) + 1;
    }

    /// <summary>The name of the one who plays for this team, or null.</summary>
    public static string GafferOf(MatchManager.GameSettings settings, string team)
        => IsGaffer(settings, team) ? Gaffers[GafferGeneration(ResolveRoomPersonaName(settings, team)) - 1] : null;

    public static bool IsGaffer(MatchManager.GameSettings settings, string team)
        => ResolveRoomPersona(settings, team) == RoomPersona.CodexTactician && IsGaffer(ResolveRoomPersonaName(settings, team));

    public enum RoomPersona
    {
        AskHuman,
        CodexTactician
    }

    public enum CodexTacticianDifficulty
    {
        Easy,
        Medium,
        Hard,
        UltraHard
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public DraftDecisions.DraftAction GetDraftDecision(GameSettings settings, IEnumerable<Player> visiblePlayers, string currentTeamTurn)
    {
        Persona persona = ResolveDraftPersona(settings, currentTeamTurn);
        DraftDecisions.DraftProfile profile = ResolveDraftProfile(persona);
        return DraftDecisions.ChooseOutfielder(profile, visiblePlayers, currentTeamTurn);
    }

    /// <summary>Carletto and everybody after him have their own draft and line-up.</summary>
    public static bool DraftsLikeCarletto(GameSettings settings, string team)
    {
        string manager = string.Equals(team, "Away", System.StringComparison.OrdinalIgnoreCase) ? settings?.awayRoomPersona : settings?.homeRoomPersona;
        return GafferGeneration(string.IsNullOrWhiteSpace(manager) ? settings?.defaultRoomPersona : manager) >= ManagerTactics.Carletto;
    }

    public DraftDecisions.DraftAction GetDraftDecision(GameSettings settings, DraftDecisions.DraftContext context)
    {
        if (DraftsLikeCarletto(settings, context?.Team)) return DraftDecisions.ChooseCarlettoOutfielder(context);
        Persona persona = ResolveDraftPersona(settings, context?.Team);
        DraftDecisions.DraftProfile profile = ResolveDraftProfile(persona);
        return DraftDecisions.ChooseOutfielder(profile, context);
    }

    public string DescribeDraftDecision(GameSettings settings, IEnumerable<Player> visiblePlayers, Player selectedPlayer, string currentTeamTurn)
    {
        Persona persona = ResolveDraftPersona(settings, currentTeamTurn);
        DraftDecisions.DraftProfile profile = ResolveDraftProfile(persona);
        DraftDecisions.DraftContext context = new DraftDecisions.DraftContext(visiblePlayers, null, currentTeamTurn, 0, 0, 0, 0);
        return $"AI manager selected persona '{persona}' for {currentTeamTurn} draft turn. {DraftDecisions.DescribeOutfielderDecision(profile, context, selectedPlayer)}";
    }

    public string DescribeDraftDecision(GameSettings settings, DraftDecisions.DraftContext context, Player selectedPlayer)
    {
        if (DraftsLikeCarletto(settings, context?.Team)) return DraftDecisions.DescribeCarlettoDecision(context);
        Persona persona = ResolveDraftPersona(settings, context?.Team);
        DraftDecisions.DraftProfile profile = ResolveDraftProfile(persona);
        return $"AI manager selected persona '{persona}' for {context?.Team} draft turn. {DraftDecisions.DescribeOutfielderDecision(profile, context, selectedPlayer)}";
    }

    public Persona ResolveDraftPersona(GameSettings settings, string currentTeamTurn)
    {
        // A Codex Tactician-controlled match team must also control its own
        // single-player draft.  Draft difficulty does not change the legality
        // or squad-building objective, so all Codex levels use the complete
        // sophisticated roster/formation evaluator rather than falling back to
        // a separate (and potentially human) draft setting.
        string roomPersonaName = string.Equals(currentTeamTurn, "Away", System.StringComparison.OrdinalIgnoreCase)
            ? settings?.awayRoomPersona
            : settings?.homeRoomPersona;
        if (string.IsNullOrWhiteSpace(roomPersonaName))
        {
            roomPersonaName = settings?.defaultRoomPersona;
        }
        if (IsCodexTacticianPersonaName(roomPersonaName))
        {
            return Persona.Sophisticated;
        }

        string personaName = string.Equals(currentTeamTurn, "Away", System.StringComparison.OrdinalIgnoreCase)
            ? settings?.awayDraftPersona
            : settings?.homeDraftPersona;

        if (string.IsNullOrWhiteSpace(personaName))
        {
            personaName = settings?.defaultDraftPersona;
        }

        if (System.Enum.TryParse(personaName, true, out Persona persona))
        {
            return persona;
        }

        return Persona.Greedy;
    }

    public static RoomPersona ResolveRoomPersona(MatchManager.GameSettings settings, string expectedTeam)
    {
        // Older Hot Seat saves can retain CPU personas from the creation UI.
        // The mode owns control of both teams throughout regulation and extra time.
        if (string.Equals(settings?.gameMode, ApplicationManager.HotSeatGameMode, System.StringComparison.OrdinalIgnoreCase))
            return RoomPersona.AskHuman;

        string personaName = string.Equals(expectedTeam, "Away", System.StringComparison.OrdinalIgnoreCase)
            ? settings?.awayRoomPersona
            : string.Equals(expectedTeam, "Home", System.StringComparison.OrdinalIgnoreCase)
                ? settings?.homeRoomPersona
                : settings?.defaultRoomPersona;

        if (string.IsNullOrWhiteSpace(personaName))
        {
            personaName = settings?.defaultRoomPersona;
        }

        if (TryParseRoomPersona(personaName, out RoomPersona persona))
        {
            return persona;
        }

        return RoomPersona.AskHuman;
    }

    public static CodexTacticianDifficulty ResolveCodexTacticianDifficulty(
        MatchManager.GameSettings settings,
        string expectedTeam)
    {
        string personaName = ResolveRoomPersonaName(settings, expectedTeam);
        if (personaName.IndexOf("ultra", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return CodexTacticianDifficulty.UltraHard;
        }

        if (personaName.IndexOf("easy", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return CodexTacticianDifficulty.Easy;
        }

        if (personaName.IndexOf("hard", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return CodexTacticianDifficulty.Hard;
        }

        return CodexTacticianDifficulty.Medium;
    }

    public static string FormatRoomPersona(RoomPersona persona)
    {
        return persona switch
        {
            RoomPersona.CodexTactician => CodexTacticianProvider.DisplayName,
            _ => persona.ToString()
        };
    }

    private static bool TryParseRoomPersona(string personaName, out RoomPersona persona)
    {
        persona = RoomPersona.AskHuman;
        if (string.IsNullOrWhiteSpace(personaName))
        {
            return false;
        }

        string normalizedPersonaName = personaName.Trim();
        if (IsCodexTacticianPersonaName(normalizedPersonaName))
        {
            persona = RoomPersona.CodexTactician;
            return true;
        }

        // Older saves may still name one of the retired CPU modes. Keep those
        // teams CPU-controlled by routing them through Codex Tactician.
        if (normalizedPersonaName.StartsWith("CPU-Random", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalizedPersonaName, "Random", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalizedPersonaName, "1 step", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalizedPersonaName, "1step", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalizedPersonaName, "one step", System.StringComparison.OrdinalIgnoreCase)
            || normalizedPersonaName.StartsWith("1 step ", System.StringComparison.OrdinalIgnoreCase)
            || normalizedPersonaName.StartsWith("CPU-1 step", System.StringComparison.OrdinalIgnoreCase))
        {
            persona = RoomPersona.CodexTactician;
            return true;
        }

        return System.Enum.TryParse(normalizedPersonaName, true, out persona);
    }

    public static bool IsCodexTacticianPersonaName(string personaName)
    {
        if (string.IsNullOrWhiteSpace(personaName))
        {
            return false;
        }

        string normalized = personaName.Trim();
        return IsGaffer(normalized)
            || normalized.StartsWith("Codex Tactician", System.StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith("CPU-Codex Tactician", System.StringComparison.OrdinalIgnoreCase);
    }

    private static string ResolveRoomPersonaName(MatchManager.GameSettings settings, string expectedTeam)
    {
        string personaName = string.Equals(expectedTeam, "Away", System.StringComparison.OrdinalIgnoreCase)
            ? settings?.awayRoomPersona
            : string.Equals(expectedTeam, "Home", System.StringComparison.OrdinalIgnoreCase)
                ? settings?.homeRoomPersona
                : settings?.defaultRoomPersona;
        return string.IsNullOrWhiteSpace(personaName)
            ? settings?.defaultRoomPersona ?? string.Empty
            : personaName;
    }

    internal static DraftDecisions.DraftProfile ResolveDraftProfile(Persona persona)
    {
        return persona switch
        {
            Persona.Greedy => DraftDecisions.DraftProfile.Greedy,
            Persona.Sophisticated => DraftDecisions.DraftProfile.Sophisticated,
            _ => DraftDecisions.DraftProfile.Greedy
        };
    }
}
