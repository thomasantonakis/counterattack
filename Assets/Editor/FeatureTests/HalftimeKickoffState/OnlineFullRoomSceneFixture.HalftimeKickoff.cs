using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed partial class OnlineFullRoomSceneFixture
{
    public IEnumerator RunHalftimeKickoffAfterClockInspectorEdit()
    {
        yield return RunOfflineNativeRoom(ApplicationManager.HotSeatGameMode);
        var match = MatchManager.Instance;
        PlaceResetFormations(match);
        match.gameData.gameSettings.numberOfHalfs = 2;

        Time.timeScale = 4f;
        typeof(MatchManager).GetMethod("BeginHalfEndFlow", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(match, null);
        Assert.That(match.currentState, Is.EqualTo(MatchManager.GameState.HalfTime));

        float deadline = Time.realtimeSinceStartup + 15f;
        while (match.currentHalf == 1 && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(match.currentHalf, Is.EqualTo(2));
        Assert.That(match.currentState, Is.EqualTo(MatchManager.GameState.HalfTime));

        // Queue the edit against the Inspector snapshot from the formation reset.
        using var inspector = new SerializedObject(match);
        inspector.FindProperty(nameof(MatchManager.useFastClock)).boolValue = true;

        while (match.currentState == MatchManager.GameState.HalfTime && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(match.currentState, Is.EqualTo(MatchManager.GameState.PostGoalKickOffSetup));
        Assert.That(match.isClockRunning, Is.True);

        inspector.ApplyModifiedPropertiesWithoutUndo();
        Assert.That(match.useFastClock, Is.True, "The clock speed setting remains editable.");
        Assert.That(match.currentState, Is.EqualTo(MatchManager.GameState.PostGoalKickOffSetup));
        Assert.That(match.isClockRunning, Is.True);
        Assert.That(match.OnlineBetweenHalves, Is.False);
        Assert.That(match.GetClockDisplayText(), Is.EqualTo("45:00"));

        var input = Object.FindAnyObjectByType<GameInputManager>();
        Assert.That(input.TryExecuteSyntheticKeyPress("Return", "Halftime setup", out var error), Is.True, error);
        Assert.That(input.TryExecuteSyntheticKeyPress("Return", "Halftime setup", out error), Is.True, error);
        Assert.That(match.currentState, Is.EqualTo(MatchManager.GameState.KickOffTakerSelection));

        var taker = match.playerTokenManager.allTokens.First(token => token.isPlaying && token.isAttacker && !token.IsGoalKeeper);
        // The kickoff handler starts the pass without marking the synthetic click consumed.
        input.TryExecuteSyntheticTokenClick(taker, "Halftime kickoff", out _);
        deadline = Time.realtimeSinceStartup + 8f;
        while (!match.groundBallManager.isKickoffPass && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(match.groundBallManager.isKickoffPass, Is.True);
        Assert.That(match.ball.GetCurrentHex().coordinates, Is.EqualTo(Vector3Int.zero));
        Assert.That(match.ball.GetCurrentHex().GetOccupyingToken(), Is.SameAs(taker));
    }
}
