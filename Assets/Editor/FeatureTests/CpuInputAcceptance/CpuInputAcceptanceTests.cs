using NUnit.Framework;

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
}
