using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public sealed partial class OnlineFullRoomSceneFixture
{
    public IEnumerator RunOnlineShootoutScoreboard(bool spectator)
    {
        InitializeFixture();
        SuppressLegacyRoomRunner();
        var data = Data(16, false, useFrontendSeats: true);
        var protocol = NativePresentationProtocol();
        yield return LoadNativeRoom(data, false, protocol.MatchId);
        var host = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var authority = new OnlineGroundPassAuthority(host.match, protocol);
        pause = new OnlineSharedPause(protocol, host.match);
        host.match.gameData.stats.homeTeamStats.totalGoals = 2;
        host.match.gameData.stats.awayTeamStats.totalGoals = 2;
        var ordinary = pause.Capture(authority);
        host.match.gameData.penaltyShootoutSetup = new PenaltyShootoutSetup { homeTakesFirstPenalty = true };
        var shootout = host.match.OnlineShootoutManager;
        shootout.ShowOrderSelection();
        var selecting = pause.Capture(authority);
        Assert.That(selecting.shootout.selecting, Is.True);

        // Set representative kick histories on the host before capturing each publication.
        const BindingFlags members = BindingFlags.Instance | BindingFlags.NonPublic;
        var homeResults = (List<bool>)typeof(PenaltyShootoutManager).GetField("homeResults", members).GetValue(shootout);
        var awayResults = (List<bool>)typeof(PenaltyShootoutManager).GetField("awayResults", members).GetValue(shootout);
        shootout.isActive = true;
        shootout.currentShooter = shootout.awayOrder[0];
        homeResults.Add(true);
        awayResults.Add(false);
        shootout.homeAttempts = shootout.awayAttempts = 1;
        shootout.homeShootoutScore = 1;
        var openingKicks = pause.Capture(authority);
        homeResults.AddRange(new[] { false, true, true, true });
        awayResults.AddRange(new[] { true, true, true, true });
        shootout.homeAttempts = shootout.awayAttempts = 5;
        shootout.homeShootoutScore = shootout.awayShootoutScore = 4;
        shootout.isSuddenDeath = true;
        shootout.currentShooter = shootout.homeOrder[5];
        var suddenDeath = pause.Capture(authority);
        pause.Dispose();
        pause = null;

        OnlineSpectatorStream stream = null;
        OnlineGroundPassReplica replica = null;
        if (spectator)
        {
            session.Dispose();
            session = null;
            app.ClearActiveSaveContext();
            yield return SceneManager.LoadSceneAsync(OnlineModeMenu.SceneName);
            testSpectator = Object.Instantiate(Object.FindAnyObjectByType<OnlineModeMenu>().sessionPrefab);
            typeof(OnlineFrontendSession).GetProperty("IsSpectator", members).SetValue(testSpectator, true);
            stream = new OnlineSpectatorStream(protocol.MatchId);
            PublishSpectator(ordinary);
            yield return WaitForScene("Room");
            var startup = Object.FindAnyObjectByType<OnlineRoomStartup>();
            double deadline = Time.realtimeSinceStartupAsDouble + 15;
            while (startup.Board == null && startup.Failure == null && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Assert.That(startup.Board, Is.Not.Null, startup.Failure);
        }
        else
        {
            yield return LoadPresentationGuest(data, protocol.MatchId, nativeRoom: true);
        }

        var board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var scoreboard = board.gameObject.scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<ScoreboardManager>(true))
            .Single(candidate => candidate.penaltyDots != null);
        if (!spectator)
        {
            replica = new OnlineGroundPassReplica(protocol.MatchId, board.tokens.Select(OnlineRollPublication.ActorId), OnlineFullRoomBootstrap.Catalog);
            ApplyPublication(replica, board, ordinary);
        }
        yield return null;
        yield return null;
        Assert.That(scoreboard.penaltyDots.activeSelf, Is.False);
        Assert.That(scoreboard.timeText.transform.parent.gameObject.activeSelf, Is.True);

        yield return Publish(selecting);
        AssertScore("(2) 0", "0 (2)");
        Assert.That(scoreboard.homePenaltyDots.Select(dot => dot.color), Is.All.EqualTo(scoreboard.pendingPenaltyColor));
        yield return Publish(openingKicks);
        AssertScore("(2) 1", "0 (2)");
        Assert.That(scoreboard.homePenaltyDots[0].color, Is.EqualTo(scoreboard.scoredPenaltyColor));
        Assert.That(scoreboard.awayPenaltyDots[0].color, Is.EqualTo(scoreboard.missedPenaltyColor));
        Assert.That(scoreboard.homePenaltyDots[1].color, Is.EqualTo(scoreboard.pendingPenaltyColor));
        yield return Publish(suddenDeath);
        AssertScore("(2) 4", "4 (2)");
        Assert.That(scoreboard.homePenaltyDots[0].color, Is.EqualTo(scoreboard.missedPenaltyColor));
        Assert.That(scoreboard.awayPenaltyDots[0].color, Is.EqualTo(scoreboard.scoredPenaltyColor));
        Assert.That(scoreboard.homePenaltyDots[4].color, Is.EqualTo(scoreboard.pendingPenaltyColor));
        Assert.That(scoreboard.awayPenaltyDots[4].color, Is.EqualTo(scoreboard.pendingPenaltyColor));

        IEnumerator Publish(OnlineGroundPassState state)
        {
            if (spectator) PublishSpectator(state);
            else ApplyPublication(replica, board, state);
            yield return null;
            yield return null;
        }

        void PublishSpectator(OnlineGroundPassState state)
        {
            Assert.That(OnlineSpectatorRoomWire.TryEncode(state, data.gameSettings, stream.Sequence + 1, out var payload), Is.True);
            foreach (var packet in stream.Encode(payload)) stream.Receive(packet, packet.Length);
            var frontend = typeof(OnlineFrontendSession);
            frontend.GetProperty("SpectatorPublication").SetValue(testSpectator, stream.Latest);
            frontend.GetMethod("FollowSpectatorStage", members).Invoke(testSpectator, null);
        }

        void AssertScore(string home, string away)
        {
            Assert.That(scoreboard.penaltyDots.activeInHierarchy, Is.True);
            Assert.That(scoreboard.timeText.transform.parent.gameObject.activeSelf, Is.False);
            Assert.That(scoreboard.homeScoreText.text, Is.EqualTo(home));
            Assert.That(scoreboard.awayScoreText.text, Is.EqualTo(away));
        }
    }
}
