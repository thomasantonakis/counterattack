using System.Collections.Generic;
using System.Linq;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

[Category("PostMatchRecoveries")]
public sealed class PostMatchRecoveriesEditorTests
{
    [Test]
    public void MapShowsOnlyRecordedPossessionWinsAndRespectsTeamAndPeriod()
    {
        var home = Action(1, 1, "Home", "BallRecovery", -8);
        var away = Action(2, 2, "Away", "InterceptionSuccess", 8);
        var kickoff = new GameplayEvent
        {
            sequenceNumber = 3, kind = "possession.changed", currentHalf = 2,
            currentGameState = "KickOffTakerSelection", sourceHex = new RoomHexCoordinates()
        };
        var postGoal = Action(4, 1, "Away", "KickOff", 0);
        var offPitch = Action(5, 1, "Away", "BallRecovery", 25);
        var correction = Action(6, 1, "Away", "BallRecovery", 4);
        correction.result.details["value"] = "-1";
        var data = Data(home, home, away, kickoff, postGoal, offPitch, correction);

        var recoveries = PostMatchPitchData.BuildRecoveries(data);
        Assert.That(recoveries.Select(point => point.Team),
            Is.EqualTo(new[] { PostMatchLeaderboard.Team.Home, PostMatchLeaderboard.Team.Away }));
        Assert.That(recoveries[0].Position.x, Is.EqualTo(recoveries[1].Position.x).Within(.0001f));
        Assert.That(PostMatchPitchData.BuildRecoveries(data, PostMatchLeaderboard.Team.Home).Count, Is.EqualTo(1));
        Assert.That(PostMatchPitchData.BuildRecoveries(data, half: PostMatchPitchData.Half.Second).Single().Team,
            Is.EqualTo(PostMatchLeaderboard.Team.Away));
        Assert.That(PostMatchPitchData.BuildRecoveries(Data(kickoff)), Is.Empty);
    }

    [Test]
    public void OnlineReportRoundTripsRecoveryLocationAndPeriod()
    {
        var eventLog = new[] { Action(1, 4, "Away", "InterceptionSuccess", 12) };
        var receiver = new OnlineFullTimeReport.Receiver("match", 1);
        foreach (var part in OnlineFullTimeReport.Encode("match", 1, eventLog, extraTimeHomeAttacksRight: false))
            Assert.That(receiver.Accept(part), Is.True);

        var data = Data(receiver.Events.ToArray());
        data.extraTimeOpeningSetup = new MatchOpeningSetup { homeAttacksLeftToRight = receiver.ExtraTimeHomeAttacksRight.Value };
        var recovery = PostMatchPitchData.BuildRecoveries(data, half: PostMatchPitchData.Half.SecondExtraTime).Single();
        Assert.That(recovery.Team, Is.EqualTo(PostMatchLeaderboard.Team.Away));
        Assert.That(recovery.Position.x, Is.EqualTo(30f / 36f).Within(.0001f));
    }

    [Test]
    public void AuthoredDropdownDefaultsToHeatmapAndRestoresPlayersAfterRecoveryView()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PostMatchReportEditorTools.PrefabPath);
        var root = Object.Instantiate(prefab);
        try
        {
            var view = root.GetComponentInChildren<PostMatchPitchView>(true);
            var markers = view.GetComponentsInChildren<PostMatchPitchMarker>(true);
            var dropdown = view.GetComponentsInChildren<PostMatchDropdown>(true).Single(d => d.name == "ViewDropdown");
            var snapshot = new GameplayEvent
            {
                kind = "snapshot.action_boundary", sequenceNumber = 1, currentHalf = 1,
                snapshot = new GameplaySnapshotSummary
                {
                    tokens = new List<GameplayTokenStateSummary>
                    {
                        new() { tokenKey = "Home:2", status = "playing", hex = new RoomHexCoordinates() }
                    }
                }
            };
            view.Show(Data(snapshot, Action(2, 1, "Home", "BallRecovery", 4)), PostMatchLeaderboard.Team.Both, null, reset: true);

            Assert.That(dropdown.captionText.text, Is.EqualTo("Heatmap"));
            Assert.That(markers.Count(marker => marker.gameObject.activeSelf), Is.EqualTo(1));
            dropdown.value = 1;
            Assert.That(dropdown.captionText.text, Is.EqualTo("Recovery spots"));
            Assert.That(markers.All(marker => !marker.gameObject.activeSelf), Is.True);
            dropdown.value = 0;
            Assert.That(markers.Count(marker => marker.gameObject.activeSelf), Is.EqualTo(1));
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static MatchManager.GameData Data(params GameplayEvent[] events) => new() { events = events.ToList() };

    private static GameplayEvent Action(int sequence, int half, string side, string action, int x) => new()
    {
        kind = "stats.action", sequenceNumber = sequence, currentHalf = half,
        actorTokenKey = $"{side}:2", sourceHex = new RoomHexCoordinates { x = x },
        result = new GameplayEventResult { action = action }
    };
}
