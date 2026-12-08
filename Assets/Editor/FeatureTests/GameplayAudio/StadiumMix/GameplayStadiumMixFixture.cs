using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunDirectionalStadiumWalla(int side)
    {
        Board(side);
        match.attackHasPossession = true;
        match.homeTeamDirection = side == 1
            ? MatchManager.TeamAttackingDirection.LeftToRight
            : MatchManager.TeamAttackingDirection.RightToLeft;
        var cells = grid.cells.Cast<HexCell>().Where(hex => hex != null && !hex.isOutOfBounds).ToArray();
        HexCell ownThird = cells.First(hex => hex.isInFinalThird == -side && hex.isInPenaltyBox == 0);
        HexCell attackingThird = cells.First(hex => hex.isInFinalThird == side && hex.isInPenaltyBox == 0);
        HexCell attackingBox = cells.First(hex => hex.isInPenaltyBox == side && hex.isInGoal == 0);
        ball.SetCurrentHex(Hex(0));
        using var audio = new GoalAudioRig(root.transform);
        yield return null;
        ball.SetCurrentHex(ownThird);
        yield return null;
        AssertWalla(audio.Director, 0.75f);

        ball.SetCurrentHex(attackingThird);
        yield return null;
        AssertWalla(audio.Director, 0.85f);
        Assert.That(audio.Director.TryPlayChant(true), Is.True);

        ball.SetCurrentHex(attackingBox);
        yield return null;
        AssertWalla(audio.Director, 0.95f);
        Assert.That(audio.Director.homeChant.isPlaying, Is.True);
        Assert.That(audio.Director.TryPlayChant(false), Is.False);
        match.attackHasPossession = false;
        yield return null;
        AssertWalla(audio.Director, 0.75f);
        Assert.That(audio.Director.homeChant.isPlaying, Is.True);
    }

    private static void AssertWalla(GameplayAudioDirector audio, float intensity)
    {
        audio.AdvanceAudio(3f);
        Assert.That(audio.homeChatter.volume + audio.homeChatterNext.volume,
            Is.EqualTo(0.60f * intensity * GameplayAudioConfig.CrowdOutputGain).Within(0.001f));
        Assert.That(audio.awayChatter.volume + audio.awayChatterNext.volume,
            Is.EqualTo(0.40f * intensity * GameplayAudioConfig.CrowdOutputGain).Within(0.001f));
    }

    public IEnumerator RunStadiumPostGoalChant(bool homeScored, string ending)
    {
        Board(1);
        using var audio = new GoalAudioRig(root.transform);
        var director = audio.Director;
        yield return null;
        GameplayAudioEvents.PublishGoalConfirmed(match, homeScored);
        var chant = homeScored ? director.homeChant : director.awayChant;
        var otherChant = homeScored ? director.awayChant : director.homeChant;
        Assert.That(chant.isPlaying, Is.False);
        GameplayAudioEvents.PublishIncident(match, GameplayAudioEvents.IncidentKind.PostGoalReturn, homeScored);
        director.AdvanceAudio(0f);
        Assert.That(chant.clip, Is.SameAs(director.library.Get(GameplayAudioPool.PostGoalChant)[0]));
        Assert.That(chant.isPlaying, Is.True);
        Assert.That(otherChant.isPlaying, Is.False);
        Assert.That(chant.volume, Is.Zero);

        director.AdvanceAudio(GameplayAudioConfig.ChantFadeSeconds);
        float fullChant = chant.volume;
        Assert.That(fullChant, Is.GreaterThan(0f));
        GameplayAudioEvents.PublishIncident(match, GameplayAudioEvents.IncidentKind.KickOff);
        GameplayAudioEvents.PublishIncident(match, GameplayAudioEvents.IncidentKind.DuelWon, !homeScored);
        director.AdvanceAudio(GameplayAudioConfig.ChantInterruptionSeconds);
        Assert.That(chant.volume, Is.EqualTo(fullChant));

        if (ending == "natural")
        {
            chant.time = chant.clip.length - 1f;
            director.AdvanceAudio(0f);
            Assert.That(chant.volume, Is.EqualTo(fullChant * 0.4f).Within(0.001f));
            Assert.That(chant.isPlaying, Is.True);
            yield break;
        }

        if (ending == "penalty")
        {
            match.currentState = MatchManager.GameState.PenaltyKickerSelect;
            director.ObserveMatchAudioState();
            Assert.That(director.whistle.clip, Is.SameAs(director.library.Get(GameplayAudioPool.SetPiecePreparation)[0]));
            Assert.That(director.whistle.volume, Is.EqualTo(GameplayAudioConfig.CrowdOutputGain));
        }
        else
        {
            GameplayAudioEvents.PublishIncident(match, GameplayAudioEvents.IncidentKind.Save, !homeScored);
        }
        director.AdvanceAudio(0.5f);
        Assert.That(chant.volume, Is.EqualTo(fullChant * 0.5f).Within(0.001f));
        director.AdvanceAudio(0.5f);
        Assert.That(chant.isPlaying, Is.False);
        Assert.That(director.homeChatter.isPlaying && director.awayChatter.isPlaying, Is.True);
    }
}
