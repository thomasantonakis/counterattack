using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

[Category("CpuInputAcceptance")]
public sealed class CpuInputAcceptanceTests
{
    [TestCase("FreeKickManager", "FreeKickManager", true, true)]
    [TestCase("FreeKickManager", "HighPassManager", true, true)]
    [TestCase("FreeKickManager", "GroundBallManager", true, true)]
    [TestCase("FreeKickManager", "LongBallManager", true, true)]
    [TestCase("FreeKickManager", "HighPassManager", false, false)]
    [TestCase("FreeKickManager", "MovementPhaseManager", true, false)]
    [TestCase("MovementPhaseManager", "HighPassManager", true, false)]
    [TestCase("MatchManager, HighPassManager", "HighPassManager", false, true)]
    [TestCase("", "HighPassManager", true, false)]
    public void OnlyTheAskedManagerOrTheFreeKickPassMayAnswer(string asked, string candidate, bool freeKick, bool allowed)
        => Assert.That(RoomDecisionManager.IsAskedManager(asked, candidate, freeKick), Is.EqualTo(allowed));

    /// <summary>A CPU that chose to run was only offered the next steps and [X], so it could never shoot during the run.</summary>
    [Test]
    public void ASnapshotIsOfferedDuringARun([Values(true, false)] bool curated)
    {
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var root = new GameObject("Snapshot during a run");
        root.SetActive(false);
        try
        {
            var decisions = root.AddComponent<RoomDecisionManager>();
            var step = root.AddComponent<HexCell>();
            typeof(RoomDecisionManager).GetField("executionLockActionType", hidden).SetValue(decisions, RoomActionType.StartMovement);
            var context = new RoomDecisionContext { manager = nameof(MovementPhaseManager) };
            context.AddHexActionCandidate(nameof(MovementPhaseManager), RoomActionType.StartMovement, RoomDecisionStep.ChooseTarget, step, "Next step");
            context.AddKeyActionCandidate(nameof(MovementPhaseManager), RoomActionType.Shot, RoomDecisionStep.InterruptionChoice, "S", "Snapshot");
            context.AddKeyActionCandidate(nameof(MovementPhaseManager), RoomActionType.ContinueWithoutShot,
                RoomDecisionStep.InterruptionChoice, "X", "Continue", isForfeit: true);
            var offered = (List<RoomActionCandidate>)typeof(RoomDecisionManager).GetMethod("BuildTacticalExecutableCandidatesCore", hidden)
                .Invoke(decisions, new object[] { new GameplayInstructionSnapshot { manager = context.manager }, context, curated });
            Assert.That(offered.Select(action => action.key), Does.Contain("S").And.Contain("X"));
            Assert.That(offered.Any(action => action.targetHex == step), Is.True, "the run may also go on");
        }
        finally { Object.DestroyImmediate(root); }
    }

    /// <summary>
    /// With pace left the better chance decides, whatever the planner scored. [X] ends the run, so carrying on is the best
    /// step, and [X] is pressed only without pace.
    /// </summary>
    [TestCase(RoomActionType.Shot, .30f, .20f, true, "shoots")]
    [TestCase(RoomActionType.Shot, .10f, .26f, true, "steps")]
    [TestCase(RoomActionType.Shot, .10f, .26f, false, "shoots")]
    [TestCase(RoomActionType.ContinueWithoutShot, .10f, .26f, true, "steps")]
    [TestCase(RoomActionType.ContinueWithoutShot, .10f, .26f, false, "ends")]
    public void TheBetterChanceDecidesWhileThereIsPace(RoomActionType planned, float now, float later, bool paceLeft, string expected)
    {
        var root = new GameObject("Snapshot or carry on");
        root.SetActive(false);
        try
        {
            var decisions = root.AddComponent<RoomDecisionManager>();
            var hex = root.AddComponent<HexCell>();
            RoomAITacticalEvaluation Ranked(RoomActionType type, RoomDecisionStep step, HexCell target, float goals) => new()
            {
                candidate = new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = type, step = step, targetHex = target },
                explanation = new RoomAICandidateExplanation { expectedGoals = goals, isSnapshotDecision = target == null }
            };
            var shoot = Ranked(RoomActionType.Shot, RoomDecisionStep.InterruptionChoice, null, now);
            var end = Ranked(RoomActionType.ContinueWithoutShot, RoomDecisionStep.InterruptionChoice, null, later);
            var best = Ranked(RoomActionType.StartMovement, RoomDecisionStep.ChooseTarget, hex, -1f);
            var first = planned == RoomActionType.Shot ? shoot : end;
            var decision = new RoomAIProviderDecision { selectedEvaluation = first, selectedCandidate = first.candidate };
            decision.rankedCandidates.AddRange(new[] { shoot, end });
            if (paceLeft)
                decision.rankedCandidates.AddRange(new[] { best, Ranked(RoomActionType.StartMovement, RoomDecisionStep.ChooseTarget, hex, -1f) });
            typeof(RoomDecisionManager).GetMethod("ApplyRunningSnapshotDecision", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(decisions, new object[] { decision });
            Assert.That(decision.selectedEvaluation, Is.SameAs(expected == "shoots" ? shoot : expected == "steps" ? best : end));
            Assert.That(decision.selectedCandidate, Is.SameAs(decision.selectedEvaluation.candidate));
        }
        finally { Object.DestroyImmediate(root); }
    }

    /// <summary>The route that was planned before the snapshot was offered must not replace the chosen snapshot.</summary>
    [TestCase(RoomActionType.Shot, 0)]
    [TestCase(RoomActionType.StartMovement, 1)]
    public void AChosenSnapshotEndsThePlannedRoute(RoomActionType chosen, int stepsLeft)
    {
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var root = new GameObject("Planned route");
        root.SetActive(false);
        try
        {
            var decisions = root.AddComponent<RoomDecisionManager>();
            var route = (List<RoomHexCoordinates>)typeof(RoomDecisionManager).GetField("pendingDribbleRoute", hidden).GetValue(decisions);
            route.Add(new RoomHexCoordinates { x = 15, z = 0 });
            var decision = new RoomAIProviderDecision
            {
                selectedCandidate = new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = chosen }
            };
            typeof(RoomDecisionManager).GetMethod("ApplyRunningSnapshotDecision", hidden).Invoke(decisions, new object[] { decision });
            Assert.That(route.Count, Is.EqualTo(stepsLeft));
            Assert.That(decision.selectedCandidate.actionType, Is.EqualTo(chosen));
        }
        finally { Object.DestroyImmediate(root); }
    }
}
