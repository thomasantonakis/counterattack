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
}
