using System;
using Newtonsoft.Json;

/// <summary>First-half choices, independent of Home/Away roster identity and later runtime snapshots.</summary>
[Serializable]
public sealed class MatchOpeningSetup
{
    public bool coinTossWinnerIsHome;
    public bool homeHasFirstHalfKickoff;
    public bool homeAttacksLeftToRight = true;

    public MatchManager.TeamAttackingDirection DirectionFor(bool home) => home == homeAttacksLeftToRight
        ? MatchManager.TeamAttackingDirection.LeftToRight : MatchManager.TeamAttackingDirection.RightToLeft;

    [JsonIgnore] public MatchManager.TeamInAttack KickoffTeam => homeHasFirstHalfKickoff
        ? MatchManager.TeamInAttack.Home : MatchManager.TeamInAttack.Away;
}

public enum CoinTossPurpose { FirstHalf, ExtraTime, PenaltyShootout }
public enum CoinTossChoice { Kickoff, LeftToRight, RightToLeft, LeftSide, RightSide }

[Serializable]
public sealed class PenaltyShootoutSetup
{
    public bool coinTossWinnerIsHome;
    public bool homeTakesFirstPenalty;
    public bool useRightGoal;
}

/// <summary>A direction always describes the choosing team's attack, never its Home/Away identity.</summary>
public sealed class CoinTossDecision
{
    public bool WinnerIsHome { get; }
    public bool ChoosingHome { get; private set; }
    public bool CanChooseKickoff { get; private set; } = true;
    public MatchOpeningSetup Result { get; private set; }
    public PenaltyShootoutSetup ShootoutResult { get; private set; }
    public CoinTossPurpose Purpose { get; }
    public bool IsComplete => Result != null || ShootoutResult != null;

    public CoinTossDecision(bool winnerIsHome, CoinTossPurpose purpose = CoinTossPurpose.FirstHalf)
    {
        WinnerIsHome = ChoosingHome = winnerIsHome;
        Purpose = purpose;
    }

    public bool Choose(CoinTossChoice choice)
    {
        if (IsComplete) return false;
        if (choice == CoinTossChoice.Kickoff)
        {
            if (!CanChooseKickoff) return false;
            CanChooseKickoff = false;
            ChoosingHome = !WinnerIsHome;
            return true;
        }
        if (Purpose == CoinTossPurpose.PenaltyShootout)
        {
            if (choice != CoinTossChoice.LeftSide && choice != CoinTossChoice.RightSide) return false;
            ShootoutResult = new PenaltyShootoutSetup
            {
                coinTossWinnerIsHome = WinnerIsHome,
                homeTakesFirstPenalty = CanChooseKickoff ? !WinnerIsHome : WinnerIsHome,
                useRightGoal = choice == CoinTossChoice.RightSide
            };
            return true;
        }
        if (choice != CoinTossChoice.LeftToRight && choice != CoinTossChoice.RightToLeft) return false;
        Result = new MatchOpeningSetup
        {
            coinTossWinnerIsHome = WinnerIsHome,
            homeHasFirstHalfKickoff = CanChooseKickoff ? !WinnerIsHome : WinnerIsHome,
            homeAttacksLeftToRight = ChoosingHome == (choice == CoinTossChoice.LeftToRight)
        };
        return true;
    }

    public CoinTossChoice CpuChoice => CanChooseKickoff ? CoinTossChoice.Kickoff
        : Purpose == CoinTossPurpose.PenaltyShootout ? CoinTossChoice.LeftSide
        : ChoosingHome ? CoinTossChoice.LeftToRight : CoinTossChoice.RightToLeft;

    public static bool IsCpuManager(GameSettings settings, bool home) =>
        IsCpuManager(settings?.gameMode, home, home ? settings?.homeTeamControl : settings?.awayTeamControl,
            home ? settings?.homeRoomPersona : settings?.awayRoomPersona);

    internal static bool IsCpuManager(string mode, bool home, string control, string persona)
    {
        if (!string.Equals(mode, ApplicationManager.SinglePlayerGameMode, StringComparison.OrdinalIgnoreCase)) return false;
        if (string.Equals(control, "Human", StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrWhiteSpace(control) && control.StartsWith("CPU", StringComparison.OrdinalIgnoreCase)) return true;
        return AIManager.IsCodexTacticianPersonaName(persona)
            || string.Equals(persona, "Random", StringComparison.OrdinalIgnoreCase)
            || string.Equals(persona, "1step", StringComparison.OrdinalIgnoreCase)
            || string.Equals(persona, "one step", StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrWhiteSpace(persona) && (persona.StartsWith("1 step", StringComparison.OrdinalIgnoreCase)
                || persona.StartsWith("CPU-", StringComparison.OrdinalIgnoreCase)))
            || (!home && string.IsNullOrWhiteSpace(control) && string.IsNullOrWhiteSpace(persona));
    }
}
