using System.Collections.Generic;
using System.Linq;

public partial class MatchManager
{
    /// <summary>
    /// Settles every change a team must make before play can go on: a second injury, or a goalkeeper who left the pitch.
    /// Only unattended matches call this. With a person at the controls the substitution menu waits for them.
    /// </summary>
    public void SettleForcedChanges()
    {
        if (!isPauseMenuOpen || playerTokenManager == null) return;
        bool settled = false;
        foreach (bool home in new[] { true, false })
        {
            if (IsEmergencyGoalkeeperNominationRequiredForTeam(home))
            {
                settled |= NominateEmergencyGoalkeeper(Weakest(GetEmergencyGoalkeeperNominees(home)), out _);
                continue;
            }
            if (IsGoalkeeperReplacementRequired(home))
            {
                var outfield = GetPlayingTokensForTeam(home).Where(token => !token.IsGoalKeeper && token.GetCurrentHex() != null).ToList();
                settled |= TryApplySubstitution(outfield.FirstOrDefault(token => token.requiresSubstitution) ?? Weakest(outfield),
                    GetAvailableBenchGoalkeeper(home), out _);
            }
            foreach (var injured in GetPlayingTokensForTeam(home).Where(token => token.requiresSubstitution).ToList())
                settled |= TryApplySubstitution(injured, injured.IsGoalKeeper ? GetAvailableBenchGoalkeeper(home)
                    : playerTokenManager.GetAvailableBenchTokens(home).Where(token => !token.IsGoalKeeper && !token.isSentOff)
                        .OrderByDescending(OutfieldSkill).ThenBy(token => token.jerseyNumber).FirstOrDefault(), out _);
        }
        if (!settled || HasGoalkeeperActionPending || HasPlayingTokensRequiringSubstitution()) return;
        var menu = FindAnyObjectByType<PauseMenuManager>();
        if (menu != null) menu.ResumeGame();
        else SetPauseMenuOpen(false);
    }

    /// <summary>The player on the ball stays, so the team keeps its attack.</summary>
    private PlayerToken Weakest(List<PlayerToken> players) => players
        .OrderBy(token => token.GetCurrentHex() == ball?.GetCurrentHex())
        .ThenBy(OutfieldSkill).ThenBy(token => token.jerseyNumber).FirstOrDefault();

    private static int OutfieldSkill(PlayerToken token) =>
        token.pace + token.dribbling + token.highPass + token.resilience + token.heading + token.shooting + token.tackling;
}
