using CounterAttack.Online;
using NUnit.Framework;

public sealed class RoomHandCursorEditorTests
{
    [TestCase(true, "home-kit")]
    [TestCase(false, "away-kit")]
    [TestCase(null, null)]
    public void HotSeatHandFollowsTheInstructionSide(bool? instructionHome, string expectedKit)
    {
        var settings = new MatchManager.GameSettings
        {
            gameMode = ApplicationManager.HotSeatGameMode,
            homeKit = "home-kit",
            awayKit = "away-kit",
            homeTeamControl = "CPU"
        };

        Assert.That(OnlineRoomPointers.ResolveOfflineKit(settings, instructionHome), Is.EqualTo(expectedKit));
    }

    [TestCase("Human", "CPU", false, "home-kit")]
    [TestCase("CPU", "Human", true, "away-kit")]
    [TestCase(null, null, false, "home-kit")]
    public void SinglePlayerHandStaysWithTheHumanDuringTheCpuTurn(
        string homeControl, string awayControl, bool instructionHome, string expectedKit)
    {
        var settings = new MatchManager.GameSettings
        {
            gameMode = ApplicationManager.SinglePlayerGameMode,
            homeKit = "home-kit",
            awayKit = "away-kit",
            homeTeamControl = homeControl,
            awayTeamControl = awayControl
        };

        Assert.That(OnlineRoomPointers.ResolveOfflineKit(settings, instructionHome), Is.EqualTo(expectedKit));
    }
}
