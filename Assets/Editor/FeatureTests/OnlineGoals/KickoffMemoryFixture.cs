using System.Collections;
using System.Linq;
using CounterAttack.Online;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunKickoffMemory(int side)
    {
        var authority = OnlineGroundBoard(side, true, false, out var protocol, out _);
        yield return AttachLegacyGoalFlow();
        using var pause = new OnlineSharedPause(protocol, match);
        pause.Capture(authority);
        var flow = match.goalFlowManager;
        Time.timeScale = 4;
        yield return flow.MoveTeamsToHalfTimeResetFormation(true);
        var originalHome = match.homeTeamDirection;
        var originalAway = match.awayTeamDirection;
        var replica = new OnlineGroundPassReplica(protocol.MatchId);

        void Confirm(bool homeTakes, int row)
        {
            match.teamInAttack = homeTakes ? MatchManager.TeamInAttack.Home : MatchManager.TeamInAttack.Away;
            match.currentState = MatchManager.GameState.PostGoalKickOffSetup;
            match.kickoffManager.StartPostGoalKickoffSetupPhase();
            Place(attacker, Hex(-7 * side, row));
            Place(defender, Hex(7 * side, row));
            OnlineAccepted(authority, "home", protocol.LastAcceptedSequence(OnlineTeam.Home)+1, "kickoff.confirm");
            OnlineAccepted(authority, "away", protocol.LastAcceptedSequence(OnlineTeam.Away)+1, "kickoff.confirm");
        }

        Assert.That(JsonConvert.DeserializeObject<MatchManager.GameData>("{}").kickoffFormations, Is.Null);
        Confirm(true, 5);
        yield return flow.MoveTeamsToHalfTimeResetFormation(false);
        Assert.That(attacker.currentHex, Is.Not.SameAs(Hex(-7 * side, 5)));
        Confirm(false, 7);
        flow.StartGoalFlow(defender, Hex(-19 * side), false);
        yield return WaitForLegacyGoalReset();
        Assert.That(attacker.currentHex, Is.SameAs(Hex(-7 * side, 5)));
        Assert.That(defender.currentHex, Is.SameAs(Hex(7 * side, 5)));
        Confirm(true, 9);
        match.gameData.kickoffFormations = JsonConvert.DeserializeObject<KickoffFormationMemory>(
            JsonConvert.SerializeObject(match.gameData.kickoffFormations));
        match.homeTeamDirection = originalAway;
        match.awayTeamDirection = originalHome;
        foreach (bool home in new[] { false, true })
        {
            yield return flow.MoveTeamsToHalfTimeResetFormation(home);
            int row = home ? -10 : -8;
            Assert.That(attacker.currentHex, Is.SameAs(Hex(7 * side, row)));
            Assert.That(defender.currentHex, Is.SameAs(Hex(-7 * side, row)));
            Assert.That(replica.Apply(authority.Capture()), Is.True);
            foreach (var token in new[] { attacker, defender })
            {
                var remote = replica.State.tokens.Single(t => t.id == OnlineRollPublication.ActorId(token));
                Assert.That(new Vector3Int(remote.x, 0, remote.z), Is.EqualTo(token.currentHex.coordinates));
            }
        }

        var replacement = Token("Replacement", true, false, 14);
        replacement.MarkAsBench();
        match.SetSubstitutionsAvailable(true);
        Assert.That(match.RegisterSubstitution(attacker, replacement, out var error), Is.True, error);
        attacker.MarkSubbedOff();
        replacement.MarkSubbedOn();
        Place(replacement, Hex(11 * side, 4));
        defender.MarkSentOff();
        yield return flow.MoveTeamsToHalfTimeResetFormation(false);
        Assert.That(replacement.currentHex, Is.SameAs(Hex(7 * side, -8)));
        Assert.That(Hex(-7 * side, -8).GetOccupyingToken(), Is.Null);
    }
}
