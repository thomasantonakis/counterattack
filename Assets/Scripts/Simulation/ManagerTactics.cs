using System;
using System.Collections.Generic;

/// <summary>What a manager can vary. Every value is a multiplier around 1, so breeding can treat them alike.</summary>
public enum Tactic
{
    /// <summary>Worth of being closer to the opposing goal.</summary>
    Progress,
    /// <summary>Worth of standing where a shot is possible.</summary>
    ShotThreat,
    /// <summary>How far opponents near a receiver lower that receiver's worth.</summary>
    Openness,
    /// <summary>Worth of a second and third passing option.</summary>
    Support,
    /// <summary>Price of losing the ball.</summary>
    LossFear,
    ShotUrge,
    PassUrge,
    FirstTimeUrge,
    HighPassUrge,
    LongBallUrge,
    MoveUrge,
    DribbleUrge,
    /// <summary>Players kept behind the ball while attacking.</summary>
    RestDefence,
    /// <summary>Players kept between the ball and the own goal while defending.</summary>
    GoalSide,
    /// <summary>Worth of reaching the player on the ball to tackle.</summary>
    Press,
    /// <summary>Worth of reaching a loose ball.</summary>
    LooseBall,
    /// <summary>Gain a player needs before it is worth moving that player.</summary>
    Patience,
    TackleWill,
    /// <summary>Price of a booking or a sending-off.</summary>
    CardFear,
    NutmegWill,
    SnapshotWill,
    /// <summary>How far the goalkeeper stands off the goal line.</summary>
    KeeperDepth,
    /// <summary>How readily the goalkeeper dives at the feet of a dribbler in reach.</summary>
    DiveWill,
    /// <summary>How firmly players keep to their place in the team's formation, which moves with the ball.</summary>
    Shape,
    /// <summary>How much team-mates avoid standing next to each other.</summary>
    Spacing,
    /// <summary>How much the team avoids leaving the ball where an opponent can run up and tackle.</summary>
    BallSafety,
    /// <summary>How much of that care the team gives up near the opposing goal, to take on defenders there.</summary>
    Boldness,
    /// <summary>Worth of a way to a finish over the next passes, next to what the player on the ball has now.</summary>
    Planning,
    /// <summary>How much the defence trusts the offside line when a player steps up or stays behind.</summary>
    OffsideTrap,
    /// <summary>Worth of a free place in the box that somebody can run to for a snapshot. Attackers look for it, defenders close it.</summary>
    BoxRuns,
    /// <summary>How far the goalkeeper comes out while the ball is far away, to reach long balls first.</summary>
    KeeperSweeps,
    /// <summary>How far the back four stays from halfway while the ball is in the other half. Higher leaves less room behind it.</summary>
    LineDepth,
    /// <summary>How firmly the back four holds the line so far in front of the box that the main shooter cannot reach it in one run.</summary>
    HoldLine,
    /// <summary>What having the ball is worth when a long ball may give it away. Losing it that way costs as much as losing it to a tackle.</summary>
    KeepBall
}

/// <summary>One manager: a name and one number per tactic. This is what the league keeps, breeds and drops.</summary>
[Serializable]
public sealed class ManagerTactics
{
    public const float Lowest = .05f, Highest = 6f;
    public static readonly int Count = Enum.GetValues(typeof(Tactic)).Length;

    /// <summary>Which version of the CPU plays. Every later one adds to the one before, and an earlier one never changes how it plays.</summary>
    public const int MikeBassett = 1, TedLasso = 2, Carletto = 3;

    public string name = "Baseline";
    /// <summary>A manager that was saved without this is a Mike Bassett.</summary>
    public int generation = MikeBassett;
    /// <summary>By name, so that a saved manager still loads after tactics are added or removed.</summary>
    public Dictionary<string, float> values = new();

    [NonSerialized] private float[] fast;

    public float this[Tactic tactic]
    {
        get
        {
            if (fast == null) Prepare();
            return fast[(int)tactic];
        }
        set
        {
            if (fast == null) Prepare();
            values[tactic.ToString()] = fast[(int)tactic] = Math.Max(Lowest, Math.Min(Highest, value));
        }
    }

    private void Prepare()
    {
        var read = new float[Count];
        for (int i = 0; i < Count; i++)
            read[i] = values.TryGetValue(((Tactic)i).ToString(), out float value)
                ? Math.Max(Lowest, Math.Min(Highest, value)) : 1f;
        fast = read;
    }
}
