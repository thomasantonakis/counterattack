using System.Collections.Generic;
using UnityEngine;

/// <summary>Other positions that follow from this one. Ted Lasso looks at them before a choice.</summary>
public sealed partial class TacticalBoard
{
    /// <summary>The ball is still loose, and this is the board as it will be once an opponent has collected it.</summary>
    public bool expected { get; private set; }

    /// <summary>The board once this player has collected the loose ball. The other team attacks if that is a defender.</summary>
    public TacticalBoard CollectedBy(Piece collector)
    {
        var pieces = Copies(piece => piece == collector ? ballHex : piece.hex, !collector.attacks);
        return new TacticalBoard(tactics, collector.attacks ? direction : -direction, ballHex, pieces, true) { expected = true };
    }

    /// <summary>The board after several moves at once.</summary>
    public TacticalBoard After(IReadOnlyDictionary<PlayerToken, HexCell> moves)
        => new(tactics, direction, ballHex, Copies(piece => moves.TryGetValue(piece.token, out var to) ? to : piece.hex, false), possession) { expected = expected };

    /// <summary>How many opponents of the defence the ball cannot be played to, because they stand offside.</summary>
    public int Offside
    {
        get
        {
            int count = 0;
            foreach (var piece in attackers) if (piece.offside) count++;
            return count;
        }
    }

    /// <summary>
    /// The same chance along the path that the game itself draws: an opponent on it blocks the pass, and one next to it rolls. The goalkeeper
    /// also reaches three hexes to each side in the own box. The mover and the receiver cover the hex they stand on.
    /// </summary>
    private float PassChanceByTheRules(HexCell target)
    {
        const int wall = 3;
        var match = MatchManager.Instance;
        var path = GroundPassCommon.CalculateThickPath(match.hexGrid, ballHex, target, match.ball.PhysicalRadius);
        var open = new List<HexCell>(path.Count);
        foreach (var hex in path) if (hex != null && !attackers.Exists(mate => mate.hex == hex)) open.Add(hex);
        float left = 1f;
        foreach (var defender in defenders)
        {
            if (path.Contains(defender.hex)) return 0f;
            bool rolls = false;
            foreach (var hex in open)
                rolls |= Distance(hex, defender.hex) == 1 || defender.keeper && hex.isInPenaltyBox == direction && hex.coordinates.x == defender.hex.coordinates.x
                    && Mathf.Abs(hex.coordinates.z - defender.hex.coordinates.z) <= wall;
            if (rolls) left *= 1f - defender.steal;
        }
        return left;
    }

    /// <summary>Scoring chance of a full shot from here while everybody stays where they are.</summary>
    public float FullShot(PlayerToken shooter, HexCell hex)
    {
        if (OpenShot(shooter, hex) <= 0f || hex.ShootingPaths == null) return 0f;
        ReadShot(shooter, hex, 0);
        return BestTarget(-1, null);
    }

    private List<Piece> Copies(System.Func<Piece, HexCell> place, bool turned)
    {
        var pieces = new List<Piece>(attackers.Count + defenders.Count);
        void Copy(Piece piece) => pieces.Add(new Piece { token = piece.token, hex = place(piece), attacks = piece.attacks != turned, keeper = piece.keeper,
            beaten = piece.beaten, steal = piece.steal });
        foreach (var piece in attackers) Copy(piece);
        foreach (var piece in defenders) Copy(piece);
        return pieces;
    }
}
