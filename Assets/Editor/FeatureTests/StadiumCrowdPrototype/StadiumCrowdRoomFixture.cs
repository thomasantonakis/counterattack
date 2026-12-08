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

        var section = crowd.Sections.Single(StadiumCrowdController.SupportsAmbientPrototype);
        var properties = new MaterialPropertyBlock();
        StadiumCrowdReaction CurrentReaction()
        {
            section.spectators.GetPropertyBlock(properties);
            return (StadiumCrowdReaction)properties.GetVector(StadiumCrowdController.ReactionId).y;
        }

        IEnumerator Expect(StadiumCrowdReaction reaction)
            => WaitForCrowd(() => CurrentReaction() == reaction, reaction.ToString());

        Assert.That(CurrentReaction(), Is.EqualTo(StadiumCrowdReaction.Ambient));
        Assert.That(properties.GetVector(StadiumCrowdController.AmbientId).x, Is.EqualTo(1f));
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
        yield return Expect(StadiumCrowdReaction.Angry);
        yield return Expect(StadiumCrowdReaction.Ambient);

        var goalFlow = match.goalFlowManager;
        int goalSide = match.homeTeamDirection == MatchManager.TeamAttackingDirection.LeftToRight ? 1 : -1;
        var goal = board.cells.First(cell => cell.isInGoal == goalSide);
        match.gameData.gameLog.LogEvent(shooter, MatchManager.ActionType.GoalScored);
        goalFlow.StartGoalFlow(shooter, goal);

        yield return Expect(StadiumCrowdReaction.Cheer);
        yield return WaitForCrowd(() => !goalFlow.ShouldFlashInstructionColors() && goalFlow.isActivated,
            "players returning after the goal");
        Assert.That(CurrentReaction(), Is.EqualTo(StadiumCrowdReaction.Cheer));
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
