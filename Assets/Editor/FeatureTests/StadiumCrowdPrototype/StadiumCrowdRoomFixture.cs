using System.Collections;
using System.Linq;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;

public sealed partial class OnlineFullRoomSceneFixture
{
    public IEnumerator RunStadiumCrowdMatchEvents()
    {
        InitializeFixture();
        SuppressLegacyRoomRunner();
        yield return LoadNativeRoom(Data(16, false, useFrontendSeats: true), false, "stadium-crowd");

        var board = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var match = board.match;
        var crowd = Object.FindAnyObjectByType<StadiumCrowdController>();
        Assert.That(crowd, Is.Not.Null);
        yield return WaitForCrowd(() => crowd.HasAppliedColours, "startup");

        var homeEnd = crowd.Sections.Single(section => !section.upperTier && section.section == 26);
        var awayEnd = crowd.Sections.Single(section => section.upperTier && section.section == 9);
        var properties = new MaterialPropertyBlock();
        StadiumCrowdReaction CurrentReaction(StadiumCrowdSection section, int reactionId)
        {
            section.spectators.GetPropertyBlock(properties);
            return (StadiumCrowdReaction)properties.GetVector(reactionId).y;
        }

        StadiumCrowdReaction Home() => CurrentReaction(homeEnd, StadiumCrowdController.ReactionId);
        StadiumCrowdReaction Away() => CurrentReaction(awayEnd, StadiumCrowdController.AwayReactionId);

        IEnumerator Expect(StadiumCrowdReaction home, StadiumCrowdReaction away = StadiumCrowdReaction.Ambient)
            => WaitForCrowd(() => Home() == home && Away() == away, $"home {home}, away {away}");

        foreach (var section in crowd.Sections)
        {
            section.spectators.GetPropertyBlock(properties);
            Assert.That(properties.GetVector(StadiumCrowdController.AmbientId).x, Is.EqualTo(1f), section.spectators.name);
        }
        Assert.That(Home(), Is.EqualTo(StadiumCrowdReaction.Ambient));
        Assert.That(Away(), Is.EqualTo(StadiumCrowdReaction.Ambient));
        var shooter = board.tokens.First(token => token.isHomeTeam && token.jerseyNumber == 9);
        var keeper = board.tokens.First(token => !token.isHomeTeam && token.IsGoalKeeper);

        match.gameData.gameLog.LogEvent(shooter, MatchManager.ActionType.ShotOffTarget);
        yield return Expect(StadiumCrowdReaction.Disappointment);
        yield return Expect(StadiumCrowdReaction.Ambient);

        match.gameData.gameLog.LogEvent(keeper, MatchManager.ActionType.SaveMade, saveType: "held");
        yield return Expect(StadiumCrowdReaction.Disappointment);
        yield return Expect(StadiumCrowdReaction.Ambient);

        match.gameData.gameLog.LogEvent(shooter, MatchManager.ActionType.GroundDuelWon,
            connectedToken: keeper, tackleType: "foul");
        yield return Expect(StadiumCrowdReaction.Angry, StadiumCrowdReaction.Angry);
        Assert.That(CurrentReaction(awayEnd, StadiumCrowdController.NeutralReactionId),
            Is.EqualTo(StadiumCrowdReaction.Angry));
        yield return Expect(StadiumCrowdReaction.Ambient);

        var goalFlow = match.goalFlowManager;
        int goalSide = match.homeTeamDirection == MatchManager.TeamAttackingDirection.LeftToRight ? 1 : -1;
        var goal = board.cells.First(cell => cell.isInGoal == goalSide);
        match.gameData.gameLog.LogEvent(shooter, MatchManager.ActionType.GoalScored);
        goalFlow.StartGoalFlow(shooter, goal);

        yield return Expect(StadiumCrowdReaction.Cheer);
        yield return WaitForCrowd(() => !goalFlow.ShouldFlashInstructionColors() && goalFlow.isActivated,
            "players returning after the goal");
        Assert.That(Home(), Is.EqualTo(StadiumCrowdReaction.Cheer));
        Assert.That(Away(), Is.EqualTo(StadiumCrowdReaction.Ambient));
        yield return Expect(StadiumCrowdReaction.Leading);
        Assert.That(goalFlow.isActivated, Is.False);
    }

    private static IEnumerator WaitForCrowd(System.Func<bool> condition, string stage)
    {
        float deadline = Time.realtimeSinceStartup + 20f;
        while (!condition() && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(condition(), Is.True, $"Crowd did not reach {stage}.");
    }
}
