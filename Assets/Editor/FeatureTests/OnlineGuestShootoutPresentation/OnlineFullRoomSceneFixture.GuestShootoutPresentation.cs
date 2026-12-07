using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;

public sealed partial class OnlineFullRoomSceneFixture
{
    public IEnumerator RunGuestShootoutPresentation(string check)
        => RunNativeShootoutRollsAndPause(homePauses: true, guestCheck: check);

    private static void VerifyGuestShootoutPortraits(OnlineGroundPassReplica replica, OnlineGroundPassBoard board,
        OnlineGroundPassState shooter, OnlineGroundPassState save, OnlineGroundPassState nextShooter)
    {
        var stats = board.match.matchStatsUI;
        Assert.That(stats, Is.Not.Null);
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        var input = Object.FindAnyObjectByType<GameInputManager>();
        var hover = typeof(GameInputManager).GetMethod("PresentOnlineHover", Private);
        ApplyPublication(replica, board, shooter);
        AssertContestants(shooter);
        var bystander = board.tokens.First(token => token.isPlaying && !token.IsGoalKeeper
            && OnlineRollPublication.ActorId(token) != shooter.shootout.shooter);
        hover.Invoke(input, new object[] { bystander, bystander.currentHex });
        AssertContestants(shooter);
        ApplyPublication(replica, board, save);
        AssertContestants(save);
        ApplyPublication(replica, board, nextShooter);
        Assert.That(nextShooter.shootout.shooter, Does.StartWith("away:"));
        AssertContestants(nextShooter);

        void AssertContestants(OnlineGroundPassState state)
        {
            var taker = board.tokens.Single(token => OnlineRollPublication.ActorId(token) == state.shootout.shooter);
            var keeper = board.tokens.Single(token => OnlineRollPublication.ActorId(token) == state.shootout.keeper);
            Assert.That(taker.isHomeTeam, Is.Not.EqualTo(keeper.isHomeTeam));
            Assert.That(CardTokens(taker.isHomeTeam), Is.EqualTo(new[] { taker }), "Shooter's team preview");
            Assert.That(CardTokens(keeper.isHomeTeam), Is.EqualTo(new[] { keeper }), "Saving goalkeeper's team preview");
        }

        IEnumerable<PlayerToken> CardTokens(bool home)
        {
            var field = typeof(MatchStatsUI).GetField(home ? "homeHoverCardAnchor" : "awayHoverCardAnchor", Private);
            var anchor = (RectTransform)field.GetValue(stats);
            return anchor.GetComponentsInChildren<PlayerCard>().Select(card => card.DisplayedToken)
                .Concat(anchor.GetComponentsInChildren<GoalkeeperCard>().Select(card => card.DisplayedToken));
        }
    }

}
