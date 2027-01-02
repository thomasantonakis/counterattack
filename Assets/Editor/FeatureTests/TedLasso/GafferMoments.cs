using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>Puts a CPU manager on the exact board of a moment from a match, and lets it choose as the game would ask it.</summary>
public abstract class GafferMoments
{
    protected GoalkeeperBoxEntryFixture board;

    [SetUp] public void SetUp() => board = new GoalkeeperBoxEntryFixture();
    [TearDown] public void TearDown() => board.Dispose();


    protected Dictionary<string, PlayerToken> players;
    protected int side;


    /// <summary>A hex of the match. With side -1 the whole board is turned round.</summary>
    protected HexCell At(int x, int z) => side > 0 ? board.Hex(x, z) : board.Hex(-x, x % 2 == 0 ? -z : -z - 1);
    protected (int x, int z) Real(HexCell hex)
    {
        var (x, z) = (hex.coordinates.x, hex.coordinates.z);
        return side > 0 ? (x, z) : (-x, x % 2 == 0 ? -z : -z - 1);
    }

    /// <summary>The board of one step of the match, as Documentation/Setup/LiveMatch records it. The person attacks to the right.</summary>
    protected void Moment(int side, bool cpuAttacks, (int x, int z) ball, string places, string squads)
    {
        this.side = side;
        board.Board(side);
        board.match.playerTokenManager.allTokens.Clear();
        foreach (var hex in board.grid.cells) { hex.occupyingToken = null; hex.isAttackOccupied = hex.isDefenseOccupied = false; }
        board.match.teamInAttack = cpuAttacks ? MatchManager.TeamInAttack.Away : MatchManager.TeamInAttack.Home;
        players = new Dictionary<string, PlayerToken>();
        foreach (var entry in squads.Split(' '))
        {
            var (shirt, n) = (entry.Split(':')[0], entry.Split(':')[1].Split(',').Select(int.Parse).ToArray());
            int number = int.Parse(shirt.Substring(1));
            var token = players[shirt] = board.Token(shirt, shirt[0] == 'H', number == 1, number);
            token.isAttacker = shirt[0] == 'A' == cpuAttacks;
            (token.pace, token.dribbling, token.tackling, token.heading, token.highPass) = (n[0], n[1], n[2], n[3], n[4]);
            (token.shooting, token.saving, token.aerial, token.handling) = (n[5], n[6], n[7], n[8]);
        }
        foreach (var entry in places.Split(' '))
        {
            var at = entry.Split(':')[1].Split(',').Select(int.Parse).ToArray();
            board.Place(players[entry.Split(':')[0]], At(at[0], at[1]));
        }
        GoalkeeperBoxEntryFixture.Invoke(board.grid, "LoadPrecomputedShootingPaths");
        var ballHex = At(ball.x, ball.z);
        board.ball.PlaceAtCell(ballHex);
        board.match.attackHasPossession = ballHex.GetOccupyingToken() is { } holder && holder.isAttacker;
        if (board.match.attackHasPossession) board.match.SetLastToken(ballHex.GetOccupyingToken());
    }

    protected static RoomActionCandidate Key(string key, RoomActionType type) => new()
        { manager = nameof(MatchManager), actionType = type, step = RoomDecisionStep.ChooseActionType, key = key, isExecutableNow = true };

    protected static RoomActionCandidate[] FreePlay() => new[] { Key("P", RoomActionType.GroundPass), Key("C", RoomActionType.HighPass),
        Key("L", RoomActionType.LongBall), Key("M", RoomActionType.StartMovement) };

    protected RoomActionCandidate Choose(QuickManager manager, IEnumerable<RoomActionCandidate> offered, long situation = 1)
    {
        var chosen = manager.Choose(board.match, false, offered.ToList(), situation);
        if (manager.Notes != null) TestContext.WriteLine("   " + manager.Notes);
        TestContext.WriteLine($"{chosen.actionType} {chosen.key} {(chosen.targetHex == null ? "" : Real(chosen.targetHex).ToString())}: {manager.Weighed}");
        return chosen;
    }

    /// <summary>The CPU's part of a movement phase, as the game offers it.</summary>
    protected void MovementPhase(QuickManager manager, int moves, bool attacks, params string[] movedAlready) => MovementPhase(manager, false, moves, attacks, movedAlready);

    protected PlayerToken tackledWithoutMoving;

    protected void MovementPhase(QuickManager manager, bool home, int moves, bool attacks, params string[] movedAlready)
    {
        tackledWithoutMoving = null;
        var movement = board.movement;
        movement.isActivated = true;
        (movement.isMovementPhaseAttack, movement.isMovementPhaseDef) = (attacks, !attacks);
        movement.movedTokens.Clear();
        foreach (string shirt in movedAlready) movement.movedTokens.Add(players[shirt]);
        var ball = board.ball.GetCurrentHex();
        RoomActionCandidate Offer(PlayerToken player, HexCell hex) => new() { manager = nameof(MovementPhaseManager), targetHex = hex,
            actionType = RoomActionType.StartMovement, step = hex == null ? RoomDecisionStep.ChooseActor : RoomDecisionStep.ChooseTarget,
            actor = player, targetToken = hex == null ? player : null, isExecutableNow = true };
        RoomActionCandidate End() => new() { manager = nameof(MatchManager), actionType = RoomActionType.Decline, key = "X",
            step = RoomDecisionStep.InterruptionChoice, isExecutableNow = true, isForfeit = true };
        int situation = 0;
        var waiting = players.Values.Where(p => p.isHomeTeam == home && !movement.movedTokens.Contains(p)).ToList();
        while (moves-- > 0)
        {
            var chosen = manager.Choose(board.match, home, waiting.Select(p => Offer(p, null)).Append(End()).ToList(), ++situation);
            string weighed = manager.Weighed;
            if (manager.Notes != null) TestContext.WriteLine("   " + manager.Notes);
            if (chosen.isForfeit) { TestContext.WriteLine("stops: " + weighed); break; }
            var player = chosen.actor;
            movement.selectedToken = player;
            var hexes = HexGridUtils.GetReachableHexes(board.match.hexGrid, player.GetCurrentHex(), player.pace).reachableHexes
                .Where(hex => hex != ball || board.match.CanTokenCollectHangingPass(player));
            var offers = hexes.Select(hex => Offer(player, hex)).Append(End());
            if (!attacks && !player.IsGoalKeeper && board.match.attackHasPossession && TacticalBoard.Distance(player.GetCurrentHex(), ball) == 1)
                offers = offers.Append(new RoomActionCandidate { manager = nameof(MovementPhaseManager), actionType = RoomActionType.Tackle, key = "T",
                    step = RoomDecisionStep.InterruptionChoice, isExecutableNow = true });
            chosen = manager.Choose(board.match, home, offers.ToList(), ++situation);
            if (chosen.isForfeit) break;
            if (chosen.key == "T") { tackledWithoutMoving = player; TestContext.WriteLine($"{player.playerName} tackles without moving, {weighed}"); break; }
            TestContext.WriteLine($"{player.playerName}: {Real(player.GetCurrentHex())} to {Real(chosen.targetHex)}, {weighed}");
            board.Place(player, chosen.targetHex);
            // A defender who picks up a loose ball ends the phase, and the moves that are left are gone.
            if (!attacks && !board.match.attackHasPossession && chosen.targetHex == ball) break;
            waiting.Remove(player);
            movement.movedTokens.Add(player);
            if (attacks) movement.attackersMoved++; else movement.defendersMoved++;
        }
    }

    /// <summary>The game's own throw-in manager, on the board. It is destroyed with the test.</summary>
    protected ThrowInManager Throws(string taker)
    {
        var throws = new GameObject("Throw-ins").AddComponent<ThrowInManager>();
        throws.isActivated = true;
        throws.selectedThrower = taker == null ? null : players[taker];
        return throws;
    }

    [TearDown]
    public void RemoveThrowIns()
    {
        foreach (var throws in Object.FindObjectsByType<ThrowInManager>()) if (throws.name == "Throw-ins") Object.DestroyImmediate(throws.gameObject);
    }

    protected List<RoomActionCandidate> ThrowsToFeet(int range = 6)
    {
        var from = board.ball.GetCurrentHex();
        return HexGrid.GetHexesInRange(board.match.hexGrid, from, range).Where(hex => hex != null && hex != from && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.GetOccupyingToken()?.isAttacker != false)
            .Select(hex => new RoomActionCandidate { manager = nameof(GroundBallManager), actionType = RoomActionType.GroundPass, step = RoomDecisionStep.ChooseTarget, targetHex = hex, isExecutableNow = true }).ToList();
    }
}
