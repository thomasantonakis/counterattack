using CounterAttack.Online;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class RoomHandCursorEditorTests
{
    [TestCase(null, true, false)]
    [TestCase("setup", false, false)]
    [TestCase("draft", false, false)]
    [TestCase("setup", true, true)]
    [TestCase("draft", true, true)]
    public void FrontendHandsAreReservedForOnlineSetupAndDraft(string stage, bool online, bool expected)
    {
        Assert.That(OnlineRoomPointers.UsesFrontendHands(stage, online), Is.EqualTo(expected));
    }

    [TestCase("Room")]
    [TestCase("OnlineRoom")]
    public void RoomScenesUseHandsAndHaveNoProjectBallFallback(string scene)
    {
        Assert.That(OnlineRoomPointers.UsesRoomHands(scene), Is.True);
        Assert.That(PlayerSettings.defaultCursor, Is.Null);
        Assert.That(Resources.Load<Texture2D>("ClubGreenCursor"), Is.Not.Null);
    }

    [Test]
    public void HandOverlaySortsAboveTheRoomLoadingScreen()
    {
        var hands = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/HUD/OnlineTeamPointers.prefab");
        var loading = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/RoomLoadingScreen.prefab");

        Assert.That(hands.GetComponent<Canvas>().sortingOrder, Is.GreaterThan(loading.GetComponent<Canvas>().sortingOrder));
    }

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
