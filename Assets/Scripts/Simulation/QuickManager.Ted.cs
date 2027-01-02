using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What Ted Lasso does that Mike Bassett does not. Everything here comes from the match of 29 December and is only used when
/// the manager is of that generation, so that Mike keeps playing exactly as he did.
/// </summary>
public sealed partial class QuickManager
{
    private bool IsTed => tactics.generation >= ManagerTactics.TedLasso;

    // The board that players are moved on: with a loose ball, who will have it counts and not only where it lies.
    private TacticalBoard later;

    // ---- Who gets the ball next ----

    /// <summary>
    /// Whoever collects a loose ball decides whose attack it is. When an opponent gets there before anybody of the own team can,
    /// the ball is already theirs, and the team moves to defend against that.
    /// </summary>
    private TacticalBoard OnceTheBallIsCollected(MatchManager match, TacticalBoard board, bool attacking)
    {
        if (board.possession || SettingUp(match) || match.longBallManager?.isActivated == true || match.highPassManager?.isActivated == true
            || match.shotManager?.headerManager?.isActivated == true) return board;
        foreach (var (attacks, range, unmoved) in NextRuns(match))
        {
            if (Collector(match, board, attacks, range, unmoved) is not { } collector) continue;
            return attacks == attacking ? board : board.CollectedBy(collector);
        }
        return board;
    }

    /// <summary>The parts of the movement phases that are still to come, in order: which team runs, how far, and whether only who has not moved.</summary>
    private static IEnumerable<(bool attacks, int range, bool unmoved)> NextRuns(MatchManager match)
    {
        const int anyDistance = int.MaxValue;
        var movement = match.movementPhaseManager;
        if (movement.isActivated && !match.finalThirdManager.isActivated)
        {
            if (movement.isMovementPhaseAttack) yield return (true, anyDistance, true);
            if (!movement.isMovementPhase2f2) yield return (false, anyDistance, movement.isMovementPhaseDef);
            yield return (true, movement.TwoForTwoRange, true);
        }
        yield return (true, anyDistance, false);
        yield return (false, anyDistance, false);
    }

    /// <summary>The player of one team who can be at the loose ball in this part, and does the most with it.</summary>
    private static TacticalBoard.Piece Collector(MatchManager match, TacticalBoard board, bool attacks, int range, bool unmoved)
    {
        TacticalBoard.Piece best = null;
        float most = float.MinValue;
        foreach (var piece in attacks ? board.attackers : board.defenders)
        {
            var movement = match.movementPhaseManager;
            if (unmoved && (movement.movedTokens.Contains(piece.token) || movement.stunnedTokens.Contains(piece.token))) continue;
            int run = Mathf.Min(range, piece.token.pace), away = TacticalBoard.Distance(piece.hex, board.ballHex);
            if (away > run || !match.CanTokenCollectHangingPass(piece.token)) continue;
            if (!Reach(board, piece.token, run).Contains(board.ballHex)) continue;
            float does = run - away + piece.token.dribbling;
            if (does > most) (most, best) = (does, piece);
        }
        return best;
    }

    /// <summary>Until an opponent has it, a defender who stops next to the ball still rolls for it.</summary>
    private float StillLoose(TacticalBoard board, TacticalBoard.Piece piece, HexCell to)
        => !piece.attacks && MatchManager.Instance.movementPhaseManager.isMovementPhaseDef && TacticalBoard.Distance(to, board.ballHex) == 1
            ? piece.steal * .5f * tactics[Tactic.LooseBall] : 0f;

    /// <summary>How much it counts for a defender that the attack leads to less from the new place.</summary>
    private const float TheAttackStopped = 1f;

    // ---- The back line as one ----

    private readonly Dictionary<PlayerToken, HexCell> steppingUp = new();
    private int steppingUpAt = -1;
    /// <summary>What Ted compared at the last choice besides the listed actions, for a person who follows the match.</summary>
    public string Notes { get; private set; }

    /// <summary>
    /// The first of three defenders who step up leaves nobody offside, and neither does the second. So the step is judged for
    /// everybody who has to take it together, and once it is started it is finished.
    /// </summary>
    private Move StepUpTogether(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open, Move best, float now)
    {
        var movement = match.movementPhaseManager;
        bool freeMoves = match.finalThirdManager.isActivated;
        if (!movement.isActivated && !freeMoves) { steppingUp.Clear(); return best; }
        var free = new HashSet<PlayerToken>();
        foreach (var action in open) if (action.step == RoomDecisionStep.ChooseActor && Player(action) != null) free.Add(Player(action));
        bool withTheBall = false;
        foreach (var player in free) withTheBall |= board.Find(player) is { attacks: true };
        if (!withTheBall && (freeMoves || !board.possession)) { steppingUp.Clear(); return best; }
        int phase = match.totalCompletedActions * 4 + (freeMoves ? 0 : movement.isMovementPhaseAttack ? 1 : movement.isMovementPhaseDef ? 2 : 3);
        if (phase != steppingUpAt) { steppingUp.Clear(); steppingUpAt = phase; }
        foreach (var (player, to) in steppingUp)
            if (free.Contains(player) && to.GetOccupyingToken() == null)
            {
                steppingUp.Remove(player);
                return new Move(player, to, 1f);
            }
        steppingUp.Clear();

        int left = movement.isMovementPhaseDef ? movement.DefendingMoveLimit - movement.defendersMoved
            : movement.isMovementPhaseAttack ? movement.AttackingMoveLimit - movement.attackersMoved : movement.TwoForTwoMoveLimit - movement.attackersMovedIn2f2;
        if (withTheBall) return LineWithTheBall(board, free, freeMoves ? free.Count : left, freeMoves ? FinalThirdManager.StandardMovementRange
            : movement.isMovementPhase2f2 ? movement.TwoForTwoRange : 0, freeMoves, best, now);
        if (left < 2) return best;
        int Depth(HexCell hex) => hex.coordinates.x * board.direction;
        int deepest = 0;
        foreach (var piece in board.defenders) if (!piece.keeper) deepest = Mathf.Max(deepest, Depth(piece.hex));
        float most = best.gain;
        Dictionary<PlayerToken, HexCell> plan = null;
        for (int line = deepest - 1; line >= Mathf.Max(0, Depth(board.ballHex)); line--)
        {
            if (StepTo(board.defenders, board, free, line, left, 0, Depth) is not { Count: > 1 } moves) break;
            var after = board.After(moves);
            if (after.Offside <= board.Offside) continue;
            float gain = now - after.Value(null, null);
            foreach (var (player, to) in moves)
            {
                var piece = board.Find(player);
                gain += board.ShapeCost(piece, piece.hex) - board.ShapeCost(piece, to);
            }
            // Each of these moves could also be somebody else's.
            const float others = .5f;
            float better = gain - others * best.gain * (moves.Count - 1);
            if (explains) Notes += $"{moves.Count} players to column {line * board.direction}, offside {board.Offside} to {after.Offside}, {gain * 100f:+0.0;-0.0}; ";
            if (better <= most) continue;
            most = better;
            plan = moves;
        }
        if (plan == null) return best;
        foreach (var (player, to) in plan) steppingUp[player] = to;
        foreach (var (player, to) in plan)
        {
            steppingUp.Remove(player);
            return new Move(player, to, most);
        }
        return best;
    }

    /// <summary>
    /// The owner, 10:58 and 17:48: with the ball the back players go up too, together. That leaves less room behind the attack when the ball is
    /// lost, and once the last of them is up, the opponents who wait in front are offside.
    /// </summary>
    private Move LineWithTheBall(TacticalBoard board, HashSet<PlayerToken> free, int left, int range, bool freeMoves, Move best, float now)
    {
        const float ballIsLost = .35f, eachColumn = .008f, others = .5f;
        const int room = 5;
        if (board.holder?.keeper == true) return best;
        int Depth(HexCell hex) => -hex.coordinates.x * board.direction;
        int deepest = 0;
        foreach (var piece in board.attackers) if (!piece.keeper) deepest = Mathf.Max(deepest, Depth(piece.hex));
        int near = Mathf.Max(0, Depth(board.ballHex) + room);
        float most = best.gain, price = LossPrice(board, board.ballHex);
        Dictionary<PlayerToken, HexCell> plan = null;
        for (int line = deepest - 1; line >= Mathf.Max(0, Depth(board.ballHex)); line--)
        {
            if (StepTo(board.attackers, board, free, line, left, range, Depth) is not { Count: > 0 } moves || board.holder != null && moves.ContainsKey(board.holder.token)) break;
            var after = board.After(moves);
            float gain = after.Value(null, null) - now + ballIsLost * (price - LossPrice(after, board.ballHex))
                + eachColumn * (Mathf.Max(near, deepest) - Mathf.Max(near, line));
            // A free move costs nobody else a move.
            float better = freeMoves ? gain : gain - others * best.gain * (moves.Count - 1);
            if (explains) Notes += $"{moves.Count} players up to column {-line * board.direction}, price {price:0.00} to {LossPrice(after, board.ballHex):0.00}, {gain * 100f:+0.0;-0.0}; ";
            if (better <= most) continue;
            most = better;
            plan = moves;
        }
        if (plan == null) return best;
        foreach (var (player, to) in plan) steppingUp[player] = to;
        foreach (var (player, to) in plan)
        {
            steppingUp.Remove(player);
            return new Move(player, to, most);
        }
        return best;
    }

    /// <summary>
    /// The owner, 22:00: "I expect Murphy to win the following tackle, so I give him a passing option". A tackle that is won ends the phase, and one
    /// that is lost does not take the other moves away. So as many players move first as there are moves nobody needs for a tackle.
    /// </summary>
    private Move BeforeTheTackle(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open, Move best)
    {
        var movement = match.movementPhaseManager;
        if (!movement.isActivated || !movement.isMovementPhaseDef || match.finalThirdManager.isActivated || !board.possession || board.holder == null
            || best.token == null || board.Find(best.token) is not { attacks: false, keeper: false } tackler) return best;
        var from = best.target ?? tackler.hex;
        if (TacticalBoard.Distance(from, board.ballHex) != 1 || TackleGain(match, board, tackler.token, from, out float wins) <= 0f) return best;
        var others = new List<TacticalBoard.Piece>();
        int tacklers = 0;
        foreach (var action in open)
        {
            if (action.step != RoomDecisionStep.ChooseActor || Player(action) is not { } player || board.Find(player) is not { keeper: false } piece) continue;
            if (piece == tackler || TacticalBoard.Distance(piece.hex, board.ballHex) - 1 <= player.pace) tacklers++;
            else others.Add(piece);
        }
        if (movement.DefendingMoveLimit - movement.defendersMoved <= tacklers) return best;
        var won = board.AfterTackle(tackler, from, true);
        float now = -board.Value(null, null), then = won.Value(null, null), price = LossPrice(board, board.ballHex);
        // Moves for the defence can also be made after a tackle that is lost, and are not needed after one that is won. So only what helps the
        // counter-attack has to come first, and it takes away the last of the moves that would be left for the defence.
        // Nobody in 10,035 lost balls of the CPU matches had such a player, so this is not counted but estimated: alone against the goalkeeper.
        const float alone = .2f;
        float outlet = 0f;
        foreach (var mate in won.attackers) if (!mate.keeper && mate != won.holder) outlet = Mathf.Max(outlet, won.Outlet(mate.hex, mate.token.pace));
        var defends = new List<float>();
        var offers = new List<Move>();
        foreach (var piece in others)
        {
            float guards = 0f;
            Move offer = new(null, null, float.MinValue);
            foreach (var hex in Reach(board, piece.token, piece.token.pace))
            {
                if (hex == piece.hex || hex == from || hex.isInGoal != 0 || TacticalBoard.Distance(hex, board.ballHex) <= 1 || GoesBack(match, board, piece, hex)) continue;
                float guard = Gain(board, piece, hex, now);
                guards = Mathf.Max(guards, guard);
                // A ball won with a free man in front is worth what the same ball costs the team that loses it.
                float counter = LossPrice(board.After(new Dictionary<PlayerToken, HexCell> { [piece.token] = hex }), board.ballHex) - price
                    + alone * Mathf.Max(0f, won.Outlet(hex, piece.token.pace) - outlet);
                float attack = wins * (Gain(won, won.Find(piece.token), hex, then) + counter), gain = attack + (1f - wins) * guard;
                if (counter > Price(match) && attack > Price(match) && gain > offer.gain && (from == tackler.hex || Around(tackler.token, tackler.hex, tackler.token.pace, hex).Contains(from))) offer = new Move(piece.token, hex, gain);
            }
            defends.Add(guards);
            if (offer.token != null) offers.Add(offer);
        }
        defends.Sort((a, b) => b.CompareTo(a));
        int spare = movement.DefendingMoveLimit - movement.defendersMoved - tacklers;
        float later = (1f - wins) * (spare <= defends.Count ? defends[spare - 1] : 0f);
        Move first = new(null, null, Price(match));
        foreach (var offer in offers)
        {
            if (explains) Notes += $"{offer.token.playerName} {offer.target.coordinates.x},{offer.target.coordinates.z} {(offer.gain - later) * 100f:+0.0;-0.0}; ";
            if (offer.gain - later > first.gain) first = new Move(offer.token, offer.target, offer.gain - later);
        }
        if (first.token == null) return best;
        considered.RemoveAll(other => other.move.token != best.token);
        if (explains) Consider(null, first, first.gain);
        if (explains) Notes += $"{best.token.playerName} tackles after that and wins {wins * 100f:0}%; ";
        return first;
    }

    /// <summary>Where everybody deeper than this line goes to end on it, or null if they cannot all do that.</summary>
    private Dictionary<PlayerToken, HexCell> StepTo(List<TacticalBoard.Piece> team, TacticalBoard board, HashSet<PlayerToken> free, int line, int left, int range,
        System.Func<HexCell, int> depth)
    {
        var moves = new Dictionary<PlayerToken, HexCell>();
        foreach (var piece in team)
        {
            if (piece.keeper || depth(piece.hex) <= line) continue;
            if (moves.Count == left || !free.Contains(piece.token)) return null;
            HexCell to = null;
            int run = int.MaxValue;
            foreach (var hex in Reach(board, piece.token, range > 0 ? range : piece.token.pace))
            {
                if (hex == null || depth(hex) != line || hex == board.ballHex || moves.ContainsValue(hex) || GoesBack(MatchManager.Instance, board, piece, hex)) continue;
                int distance = TacticalBoard.Distance(piece.hex, hex);
                if (distance < run) (run, to) = (distance, hex);
            }
            if (to == null) return null;
            moves[piece.token] = to;
        }
        return moves;
    }

    // ---- The free step at a first-time pass ----

    private static bool StepsForAPass(MatchManager match)
        => match.firstTimePassManager is { isActivated: true } pass && pass.currentTargetHex != null
            && (pass.isWaitingForAttackerSelection || pass.isWaitingForDefenderSelection);

    /// <summary>
    /// The owner, 9:59: "I would have placed the first-time pass a hex forward from Ferraro and moved Ferraro to the target." One player of the
    /// attack takes a free step before the ball is on its way, so a hex next to a team-mate counts as if he already stood there.
    /// </summary>
    private float FirstTimeValue(TacticalBoard board, HexCell target, PlayerToken receiver)
    {
        const float freeHex = .004f;
        float best = PassValue(board, target, receiver);
        if (receiver != null) return best;
        foreach (var piece in board.attackers)
        {
            if (piece.keeper || piece == board.holder || piece.offside || TacticalBoard.Distance(piece.hex, target) != 1) continue;
            var stepped = board.After(new Dictionary<PlayerToken, HexCell> { [piece.token] = target });
            if (stepped.Find(piece.token) is not { offside: false }) continue;
            float there = PassValue(stepped, target, piece.token), feet = PassValue(board, piece.hex, piece.token);
            bool forward = (target.coordinates.x - piece.hex.coordinates.x) * board.direction > 0;
            // From a hex further on he still gets to every place he could run to before, so it is worth at least as much when the pass is as safe.
            if (forward && feet > there && stepped.PassChance(target) >= board.PassChance(piece.hex)
                && stepped.TackledWhereTheyStand(piece.token, target) <= board.TackledWhereTheyStand(piece.token, piece.hex)) there = feet + freeHex - .1f * (feet - there);
            best = Mathf.Max(best, there);
        }
        return best;
    }

    /// <summary>The best first-time pass, to a team-mate's feet or to a hex he can step to.</summary>
    private float BestFirstTimePass(TacticalBoard board)
    {
        float best = BestPass(board, TacticalBoard.FirstTimeRange, 1f);
        foreach (var piece in board.attackers)
        {
            if (piece.keeper || piece == board.holder || piece.offside || TacticalBoard.Distance(board.ballHex, piece.hex) > TacticalBoard.FirstTimeRange + 1) continue;
            foreach (var hex in piece.hex.GetNeighbors(MatchManager.Instance.hexGrid))
                if (hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && !hex.isAttackOccupied && !hex.isDefenseOccupied && hex != board.ballHex
                    && TacticalBoard.Distance(board.ballHex, hex) <= TacticalBoard.FirstTimeRange) best = Mathf.Max(best, FirstTimeValue(board, hex, null));
        }
        return best;
    }

    /// <summary>Out of this movement phase: whoever has moved already, or is still beaten.</summary>
    private static bool HasMoved(PlayerToken token)
        => MatchManager.Instance.movementPhaseManager is { isActivated: true } movement && (movement.movedTokens.Contains(token) || movement.stunnedTokens.Contains(token));

    /// <summary>
    /// After a foul: play on, or take the free kick? The owner, 45+: with the fouled player injured, maybe take the foul. So what the player on the
    /// ball can still do, with the numbers he has now and the defenders who can still move, is compared with a free kick from here. By then
    /// the defence is in order.
    /// </summary>
    private bool GoesOnAfterTheFoul(MatchManager match, TacticalBoard board)
    {
        const float inOrder = .85f;
        if (board.holder == null) return false;
        var player = board.holder.token;
        float On(HexCell hex)
        {
            var there = board.AfterFreeStep(hex);
            return ThrowValue(there, hex, player, there.TackledWhereTheyStand(player, hex, HasMoved));
        }
        float freeKick = inOrder * ThrowValue(board.AfterFreeStep(board.ballHex), board.ballHex, player, 0f), on = On(board.ballHex);
        // The step goes to a free hex around the player who made the foul.
        if (match.movementPhaseManager.selectedDefender is { } fouled && fouled.GetCurrentHex() != null)
            foreach (var hex in fouled.GetCurrentHex().GetNeighbors(match.hexGrid))
                if (hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && !hex.isAttackOccupied && !hex.isDefenseOccupied) on = Mathf.Max(on, On(hex));
        if (explains) Notes += $"plays on {on * 100f:+0.0;-0.0}, free kick {freeKick * 100f:+0.0;-0.0}; ";
        return on > freeKick;
    }

    /// <summary>
    /// Before a first-time pass one player of each team may go one hex. Everybody's real step is compared, on the board as it will be when
    /// the ball has arrived: what the attack can do from there, and whether the pass still gets through.
    /// </summary>
    private RoomActionCandidate FirstTimePassStep(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open)
    {
        if (!IsTed || !StepsForAPass(match)) return null;
        var target = match.firstTimePassManager.currentTargetHex;
        var receiver = board.WhoGets(target);
        // Nobody of the attack gets there. Then the usual comparison of places is all there is.
        if (receiver == null) return null;
        // Whoever has to fetch the ball first uses up a part of the run.
        const float fetched = .85f;
        float lost = tactics[Tactic.LossFear] * LossPrice(board, board.CutOutAt(target));
        var arrived = board.PassedTo(target, receiver);
        float kept = receiver.hex == target ? 1f : fetched;
        // Nobody of the defence moves again before a run with a shot. Everything else needs one more action, and can still be answered.
        float atOnce = arrived.RunAndShot(), threat = atOnce > 0f ? atOnce : arrived.GoalThreat(null, null);
        float now = Attack(board, kept * (arrived.Value(null, null) + TheAttackStopped * threat));
        float Attack(TacticalBoard passing, float worth)
        {
            float through = passing.PassChance(target);
            return through * worth - (1f - through) * lost;
        }
        float Step(TacticalBoard.Piece piece, HexCell to)
        {
            var moved = board.After(new Dictionary<PlayerToken, HexCell> { [piece.token] = to });
            float worth;
            if (piece.attacks && (piece == receiver || to == target))
            {
                var gets = moved.WhoGets(target);
                if (gets == null) return float.MinValue;
                var there = moved.PassedTo(target, gets);
                float runs = there.RunAndShot();
                worth = (gets.hex == target ? 1f : fetched) * (there.Value(null, null) + TheAttackStopped * (runs > 0f ? runs : there.GoalThreat(null, null)));
            }
            else
            {
                var mover = arrived.Find(piece.token);
                // Whoever stays behind the runner, and too far from the box to get into the shot, changes nothing.
                const int intoTheShot = 9;
                bool behind = Mathf.Max(piece.hex.coordinates.x * board.direction, to.coordinates.x * board.direction)
                    < Mathf.Min(intoTheShot, target.coordinates.x * board.direction - 1);
                float then = piece.attacks || atOnce > 0f && behind ? threat : atOnce > 0f ? moved.PassedTo(target, moved.Find(receiver.token)).RunAndShot() : arrived.GoalThreat(mover, to);
                worth = kept * (arrived.Value(mover, to) + TheAttackStopped * then);
            }
            float better = Attack(moved, worth) - now;
            return (piece.attacks ? better : -better) + board.ShapeCost(piece, piece.hex) - board.ShapeCost(piece, to);
        }

        RoomActionCandidate choice;
        bool places = false;
        foreach (var action in open) places |= action.targetHex != null && action.actor != null;
        if (places)
        {
            var steps = new Dictionary<HexCell, float>();
            choice = Best(open, action => action.targetHex == null || board.Find(action.actor) is not { } piece ? null
                : steps[action.targetHex] = Step(piece, action.targetHex));
            return choice == null || Leave(open) != null && steps[choice.targetHex] <= Price(match) ? Leave(open) : choice;
        }
        considered.Clear();
        var best = new Move(null, null, float.MinValue);
        choice = null;
        foreach (var action in open)
        {
            if (action.step != RoomDecisionStep.ChooseActor || Player(action) == null || board.Find(Player(action)) is not { } piece) continue;
            var own = new Move(piece.token, null, float.MinValue);
            foreach (var to in Reach(board, piece.token, 1))
            {
                if (to == null || to == piece.hex || to.isOutOfBounds || to.isInGoal != 0 || to.GetOccupyingToken() != null) continue;
                float gain = Step(piece, to);
                if (gain > own.gain) own = new Move(piece.token, to, gain);
            }
            if (own.target == null) continue;
            if (explains) Consider(null, own, own.gain);
            if (own.gain > best.gain) (best, choice) = (own, action);
        }
        return choice == null || Leave(open) != null && best.gain <= Price(match) ? Leave(open) : choice;
    }

    // ---- Running back ----

    /// <summary>
    /// The owner, 22:42 and 24:07: with too few players behind the ball, the moves go to whoever has a chance to get to the player on the ball
    /// before the shot, now or in one of the next phases. Not always the last man: his pace counts as much as his place. Who cannot get there
    /// any more only goes back to his place in the team, and that can wait.
    /// </summary>
    private static float RunsBack(TacticalBoard board, TacticalBoard.Piece piece, HexCell to)
    {
        const int enough = 3;
        const float worth = .06f, canWait = .6f;
        if (!board.possession || board.holder == null || board.holder.keeper) return 0f;
        int behind = 0;
        foreach (var other in board.defenders)
            if (!other.keeper && other.hex.coordinates.x * board.direction >= board.ballHex.coordinates.x * board.direction) behind++;
        if (behind >= enough) return 0f;
        float missing = (enough - behind) / (float)enough, here = CatchesHim(board, piece, piece.hex), there = CatchesHim(board, piece, to);
        float place = board.ShapeCost(piece, piece.hex) - board.ShapeCost(piece, to);
        return missing * (worth * (there * there - here * here) - canWait * (1f - there) * Mathf.Max(0f, place));
    }

    /// <summary>
    /// How near this defender comes to the player on the ball, who runs at goal and shoots at the end of the last run. From 0, out of reach, to 1.
    /// </summary>
    private static float CatchesHim(TacticalBoard board, TacticalBoard.Piece piece, HexCell hex)
    {
        const float outOfReach = 8f, shootsAt = 13f * .8660254f;
        var (bx, bz) = TacticalBoard.Plane(board.ballHex);
        var (x, z) = TacticalBoard.Plane(hex);
        float dx = shootsAt * board.direction - bx, dz = -bz * .5f, length = Mathf.Max(.1f, Mathf.Sqrt(dx * dx + dz * dz)), margin = float.MinValue;
        int pace = Mathf.Max(1, board.holder.token.pace);
        for (int run = 0; run == 0 || run * pace < length; run++)
        {
            float part = Mathf.Min(1f, run * pace / length), px = bx + part * dx - x, pz = bz + part * dz - z;
            margin = Mathf.Max(margin, run * piece.token.pace + 1f - Mathf.Sqrt(px * px + pz * pz));
        }
        return Mathf.Clamp01(1f + margin / outOfReach);
    }

    // ---- Nobody runs back and forth ----

    private readonly List<(PlayerToken player, HexCell from, HexCell ball, MatchManager.TeamInAttack attack, int at)> lastRuns = new();
    private const int RemembersActions = 3;

    private void RememberTheRun(MatchManager match, RoomActionCandidate chosen)
    {
        var movement = match.movementPhaseManager;
        if (chosen.step == RoomDecisionStep.ChooseActor) trodden.Clear();
        if (chosen.step != RoomDecisionStep.ChooseTarget || chosen.targetHex == null || chosen.actionType != RoomActionType.StartMovement
            || !movement.isActivated || match.finalThirdManager.isActivated || movement.selectedToken is not { } player || player.GetCurrentHex() == match.ball.GetCurrentHex()) return;
        lastRuns.RemoveAll(run => match.totalCompletedActions - run.at is < 0 or > RemembersActions);
        lastRuns.Add((player, player.GetCurrentHex(), match.ball.GetCurrentHex(), match.teamInAttack, match.totalCompletedActions));
    }

    /// <summary>
    /// The owner's rule: whoever ran somewhere without the ball does not run back to a place he left in the last three phases, as long as the same
    /// team attacks and the ball is still in the same area. Nothing has happened that he could not have known. To the ball he may always go.
    /// </summary>
    private bool GoesBack(MatchManager match, TacticalBoard board, TacticalBoard.Piece piece, HexCell to)
    {
        const int aRun = 2, aLongRun = 4;
        // The goalkeeper follows the ball, so for him only a ball that lies still is the same.
        int sameArea = piece.keeper ? 1 : 7;
        if (!IsTed || TacticalBoard.Distance(piece.hex, to) < aRun || TacticalBoard.Distance(to, board.ballHex) <= 1) return false;
        foreach (var (player, from, ball, attack, at) in lastRuns)
            if (player == piece.token && attack == match.teamInAttack && match.totalCompletedActions - at is >= 0 and <= RemembersActions
                && TacticalBoard.Distance(from, to) <= (TacticalBoard.Distance(from, piece.hex) >= aLongRun ? 2 : 1) && TacticalBoard.Distance(ball, board.ballHex) <= sameArea) return true;
        return false;
    }

    // ---- The way back ----

    /// <summary>
    /// A back pass the goalkeeper has to fetch, because he stands too far away for a pass to feet. What it is worth has in it whether he then
    /// has the pace left to back off from the tackles.
    /// </summary>
    private float BackPassToRunOnTo(TacticalBoard board, int range)
    {
        float best = float.MinValue;
        if (board.attackingKeeper is not { } keeper || keeper == board.holder || !board.GoalkeeperMayFetch(board.ballHex)
            || TacticalBoard.Distance(board.ballHex, keeper.hex) <= range) return best;
        foreach (var hex in HexGrid.GetHexesInRange(MatchManager.Instance.hexGrid, board.ballHex, range))
            if (hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.GetOccupyingToken() == null && board.WhoGets(hex) == keeper)
                best = Mathf.Max(best, PassValue(board, hex, null));
        return best;
    }

    /// <summary>
    /// The owner's rule: a back pass is the wrong decision when the goalkeeper, once he has the ball, does not have the pace left to get
    /// where nobody can tackle him.
    /// </summary>
    private static bool GetsClear(TacticalBoard board, PlayerToken player, HexCell from, int steps)
    {
        foreach (var hex in Around(player, from, steps, null))
            if ((hex == from || board.DribbleDanger(hex) <= 0f) && board.TackledWhereTheyStand(player, hex) <= 0f) return true;
        return false;
    }

    /// <summary>Where a player can be from here in so many steps, while this hex is taken by somebody else.</summary>
    private static HashSet<HexCell> Around(PlayerToken player, HexCell from, int steps, HexCell taken)
    {
        var seen = new HashSet<HexCell> { from };
        var edge = new List<HexCell>(seen);
        for (int step = 0; step < steps; step++)
        {
            var next = new List<HexCell>();
            foreach (var at in edge)
                foreach (var hex in at.GetNeighbors(MatchManager.Instance.hexGrid))
                    if (hex != null && hex != taken && !hex.isOutOfBounds && hex.isInGoal == 0 && (hex.GetOccupyingToken() == null || hex.GetOccupyingToken() == player)
                        && seen.Add(hex)) next.Add(hex);
            edge = next;
        }
        return seen;
    }

    // ---- A loose ball that is ours for certain ----

    /// <summary>
    /// A defender who picks up the ball ends the phase, and nobody else can get there before. So everybody else who has something to do
    /// for the attack that follows goes first, and the ball is picked up with the last move.
    /// </summary>
    private Move BeforeThePickUp(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open, Move best)
    {
        var movement = match.movementPhaseManager;
        if (!movement.isActivated || !movement.isMovementPhaseDef || match.finalThirdManager.isActivated || board.possession || best.target != board.ballHex
            || movement.DefendingMoveLimit - movement.defendersMoved < 2 || board.Find(best.token) is not { attacks: false } fetches) return best;
        var ours = board.CollectedBy(fetches, TacticalBoard.FirstTimeRange);
        float now = ours.Value(null, null);
        Move first = new(null, null, Price(match));
        foreach (var action in open)
        {
            if (action.step != RoomDecisionStep.ChooseActor || Player(action) is not { } player || player == best.token) continue;
            if (ours.Find(player) is not { keeper: false } piece) continue;
            foreach (var hex in Reach(board, player, player.pace))
            {
                // Whoever stops next to the ball rolls for it, and that can end the phase as well.
                if (hex == piece.hex || hex.isInGoal != 0 || TacticalBoard.Distance(hex, board.ballHex) <= 1 || GoesBack(match, board, piece, hex)) continue;
                float gain = Gain(ours, piece, hex, now);
                if (gain > first.gain && Around(best.token, best.token.GetCurrentHex(), best.token.pace, hex).Contains(board.ballHex)) first = new Move(player, hex, gain);
            }
        }
        if (first.token == null) return best;
        // What the others would do for the defence is no longer the question.
        considered.RemoveAll(other => other.move.token != best.token);
        if (explains) Consider(null, first, first.gain);
        if (explains) Notes += $"{best.token.playerName} picks the ball up with the last move; ";
        return first;
    }

    /// <summary>
    /// The owner, 31 December: "Poulsen was a better choice to pick up the ball, has a +1 dribbling." What the opponents make of it when they
    /// tackle whoever collects it here, after the steps that player has left.
    /// </summary>
    private float LosesItAgain(TacticalBoard board, TacticalBoard.Piece piece)
        => !piece.attacks || piece.keeper ? 0f : RiskOf(board, piece.token, board.ballHex,
            TackledAfterARun(board, piece.token, board.ballHex, piece.token.pace - TacticalBoard.Distance(piece.hex, board.ballHex)));

    /// <summary>
    /// Near his own goal a loose ball that no opponent reaches in one run belongs to the goalkeeper, unless a team-mate is there first. When it is
    /// too far for this phase he goes towards it, and picks it up in the next one.
    /// </summary>
    private float FetchesAFreeBall(MatchManager match, TacticalBoard board, TacticalBoard.Piece keeper, HexCell to)
    {
        const int finalThird = 8;
        const float his = .3f;
        int own = keeper.attacks ? -board.direction : board.direction, away = TacticalBoard.Distance(keeper.hex, board.ballHex);
        if (board.possession || board.expected || board.ballHex.coordinates.x * own < finalThird || away > 2 * keeper.token.pace) return 0f;
        foreach (var piece in keeper.attacks ? board.defenders : board.attackers) if (TacticalBoard.Distance(piece.hex, board.ballHex) <= piece.token.pace) return 0f;
        foreach (var mate in keeper.attacks ? board.attackers : board.defenders)
            if (mate != keeper && match.CanTokenCollectHangingPass(mate.token) && TacticalBoard.Distance(mate.hex, board.ballHex) <= Mathf.Min(away, mate.token.pace)) return 0f;
        int left = TacticalBoard.Distance(to, board.ballHex);
        return left >= away ? 0f : his * (away - left) / away;
    }

    // ---- A pass for a snapshot ----

    /// <summary>
    /// The owner, 31 December, about a run from the byline: "Ted should have compared". The team-mate was marked on the way to his feet, and the
    /// hex next to him was open: 25 in 100 instead of 14. So the space around everybody who is close to the box is looked at as well.
    /// </summary>
    private float PassToShootFrom(TacticalBoard board, int range)
    {
        const int around = 3, nearTheBox = 9, box = 12;
        float best = NobodyToPlayTo;
        var looked = new HashSet<HexCell>();
        foreach (var mate in board.attackers)
        {
            if (mate == board.holder || mate.keeper || mate.offside || mate.hex.coordinates.x * board.direction < nearTheBox) continue;
            foreach (var hex in HexGrid.GetHexesInRange(MatchManager.Instance.hexGrid, mate.hex, Mathf.Min(around, mate.token.pace)))
                if (hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.coordinates.x * board.direction >= box && hex.GetOccupyingToken() == null
                    && TacticalBoard.Distance(board.ballHex, hex) <= range && looked.Add(hex)) best = Mathf.Max(best, PassValue(board, hex, null));
        }
        return best;
    }

    // ---- Throw-ins ----

    private ThrowInManager throwIns;
    private bool lookedForThrowIns;

    /// <summary>The throw-in that is being taken, or null. In 144 matches nobody was within reach at 39 of Ted Lasso's 43.</summary>
    private ThrowInManager ThrowIn
    {
        get
        {
            if (!lookedForThrowIns) (throwIns, lookedForThrowIns) = (UnityEngine.Object.FindAnyObjectByType<ThrowInManager>(), true);
            return throwIns != null && throwIns.isActivated ? throwIns : null;
        }
    }

    /// <summary>
    /// The owner: "bring a player to take the throw in that is far and a good dribbler. This way you keep your nearest players close by, and bring a
    /// good dribbler back into the game". The taker is put on the ball from anywhere, and the nearest three stay to receive it.
    /// </summary>
    private RoomActionCandidate ThrowInTaker(List<RoomActionCandidate> open, HexCell ball)
    {
        const int receivers = 3, far = 12;
        const float eachHex = .1f;
        var players = open.FindAll(action => Player(action)?.GetCurrentHex() != null && !Player(action).IsGoalKeeper);
        int Away(RoomActionCandidate action) => TacticalBoard.Distance(Player(action).GetCurrentHex(), ball);
        players.Sort((a, b) => Away(a).CompareTo(Away(b)));
        if (players.Count <= receivers) return null;
        players.RemoveRange(0, receivers);
        return Best(players, action => Player(action).dribbling + eachHex * Mathf.Min(far, Away(action)));
    }

    /// <summary>What a team-mate on this hex offers the taker: within reach of a throw, with an open lane and nobody close.</summary>
    private float ThrowTo(TacticalBoard board, HexCell hex)
        => TacticalBoard.Distance(hex, board.ballHex) > ThrowIn.maxThrowDistance ? 0f : board.PassChance(hex) * board.RoomAround(hex);

    private const int ThrowRange = 6;
    private PlayerToken thrower;
    private HexCell thrownFrom;

    /// <summary>The throw-in manager is done as soon as the throw to feet is chosen, and only then the hex is asked for.</summary>
    private bool ThrowsNow(MatchManager match, TacticalBoard board)
    {
        if (!IsTed) return false;
        if (ThrowIn is { } throws && throws.selectedThrower != null) (thrower, thrownFrom) = (throws.selectedThrower, board.ballHex);
        return thrower != null && board.holder?.token == thrower && board.ballHex == thrownFrom
            && (ThrowIn != null || match.groundBallManager is { isActivated: true, imposedDistance: ThrowRange });
    }

    /// <summary>
    /// How likely the team still has the ball after a throw to this hex and the answer of the opponents. A team-mate who stands there can keep it
    /// or play it straight back to the taker. A team-mate who runs to it has to stay clear of tackles with the pace that is left.
    /// </summary>
    private float SafeThrow(TacticalBoard board, HexCell hex)
    {
        if (hex == null || hex == board.ballHex || hex.isOutOfBounds || hex.isInGoal != 0 || TacticalBoard.Distance(hex, board.ballHex) > ThrowRange) return 0f;
        var standing = hex.GetOccupyingToken();
        if (standing != null && (standing == thrower || board.Find(standing) is not { attacks: true, offside: false } mate || mate.keeper && !IsCarletto)) return 0f;
        var gets = board.WhoGets(hex);
        if (gets == null || gets.keeper && !IsCarletto || gets.token == thrower) return 0f;
        if (standing == null) foreach (var piece in board.defenders) if (TacticalBoard.Distance(piece.hex, hex) <= 1) return 0f;
        float arrives = board.PassChance(hex);
        if (arrives <= 0f) return 0f;
        float keeps = 1f - TackledAfterARun(board, gets.token, hex, gets.token.pace - TacticalBoard.Distance(gets.hex, hex));
        if (standing != null && thrower != null) keeps = Mathf.Max(keeps, arrives * (1f - TackledAfterARun(board, thrower, board.ballHex, thrower.pace)));
        return arrives * keeps;
    }

    /// <summary>
    /// The owner, 31 December: "If no teammates are in reach of the pass, check if they can play the short pass and any team mates can pick the ball up
    /// and stay safe in the open play MP. If not use the extra MP of TI and pass the ball to teammate and back to the taker".
    /// </summary>
    private bool SomebodyToThrowTo(MatchManager match, TacticalBoard board)
    {
        const float goodEnough = .7f;
        // Another phase would use up the last action, and then there is no throw at all.
        if (ThrowIn is not { isWaitingForOptionalMovementDecision: true } || IsTheLastAction(match) || !ThrowsNow(match, board)) return true;
        float best = 0f;
        HexCell to = null;
        foreach (var hex in HexGrid.GetHexesInRange(match.hexGrid, board.ballHex, ThrowRange))
            if (SafeThrow(board, hex) is var safe && safe > best) (best, to) = (safe, hex);
        if (explains) Notes += to == null ? "no throw is safe; " : $"safest throw {to.coordinates.x},{to.coordinates.z} {best * 100f:0}%; ";
        return best >= goodEnough;
    }

    /// <summary>Before the throw somebody has to come within reach. The first one counts most, and a second gives the taker a choice.</summary>
    private float ComesForTheThrow(TacticalBoard board, TacticalBoard.Piece piece, HexCell to)
    {
        const float firstOne = .1f, another = .03f;
        float first = 0f, second = 0f;
        foreach (var mate in board.attackers)
        {
            if (mate == piece || mate.keeper && !IsCarletto || mate == board.holder || mate.token == ThrowIn.selectedThrower) continue;
            float offers = ThrowTo(board, mate.hex);
            if (offers > first) (first, second) = (offers, first);
            else if (offers > second) second = offers;
        }
        float With(HexCell hex)
        {
            float offers = ThrowTo(board, hex);
            return offers > first ? firstOne * offers + another * first : firstOne * first + another * Mathf.Max(second, offers);
        }
        return With(to) - With(piece.hex);
    }

    // ---- A tackle without moving ----

    /// <summary>Next to the ball already, but another hex next to it gives a better tackle, such as one that is not from behind.</summary>
    private Move FromABetterSide(MatchManager match, TacticalBoard board, TacticalBoard.Piece piece, float fromHere)
    {
        const float worthTheRun = .01f;
        Move best = new(null, null, Mathf.Max(0f, fromHere) + worthTheRun);
        foreach (var hex in Reach(board, piece.token, piece.token.pace))
        {
            if (hex == piece.hex || hex.isInGoal != 0 || TacticalBoard.Distance(hex, board.ballHex) != 1) continue;
            float tackle = TackleGain(match, board, piece.token, hex);
            if (tackle > best.gain) best = new Move(piece.token, hex, tackle);
        }
        return best.target == null ? best : new Move(best.token, best.target, tactics[Tactic.Press] * best.gain);
    }

    // ---- The price of a lost ball ----

    /// <summary>
    /// What the opponents make of a ball that is lost here, in goals, by how many of their runners are free. Counted from 10,035 lost balls in
    /// 479 full matches: a goal within two and a half minutes. In front of the own goal it does not matter who is free. Beyond halfway
    /// three free runners make it four times as dear, and people punish it more than these managers did.
    /// </summary>
    private static float CounterAttackPrice(int forward, float free)
    {
        const float covered = 1f, open = 3f;
        int k = 1;
        while (k < CounterGoals.Length - 1 && forward > CounterGoals[k].forward) k++;
        var (near, far) = (CounterGoals[k - 1], CounterGoals[k]);
        float along = Mathf.InverseLerp(near.forward, far.forward, forward);
        return Mathf.Lerp(Mathf.Lerp(near.covered, far.covered, along), Mathf.Lerp(near.open, far.open, along), Mathf.InverseLerp(covered, open, free));
    }

    private static readonly (int forward, float covered, float open)[] CounterGoals = { (-16, .3f, .3f), (-12, .28f, .28f), (-10, .235f, .235f), (-8, .16f, .16f),
        (-6, .12f, .12f), (-4, .07f, .09f), (-1, .04f, .045f), (2, .015f, .04f), (9, .008f, .04f), (18, .007f, .045f) };

    // ---- Corners ----

    /// <summary>
    /// The owner's rule: the best headers go up for a corner. Whoever is quick and heads badly is worth more behind, against the counter-attack.
    /// The owner first called eight of ten too offensive, and then set the limit: "2 players back is not a catastrophe, given that CK gives us 6+1 moves. We
    /// need 2 good headers, at least one shooter nearby and let's use the best chances to finish the attack (goal or miss)".
    /// </summary>
    private float ForTheCorner(MatchManager match, TacticalBoard board, TacticalBoard.Piece piece, HexCell hex)
    {
        const float eachHeading = .1f, eachShooting = .08f, nobodyBehind = 1.5f;
        const int averageHeading = 3, averageShooting = 3, stays = 4, atLeast = 2;
        if (piece.keeper || match.freeKickManager?.isCornerKick != true) return 0f;
        if (!piece.attacks) return -HeadersAgainst(board, piece, hex);
        int Forward(HexCell at) => at.coordinates.x * board.direction;
        float worth = 0f;
        if (Forward(hex) > stays)
        {
            int back = 0;
            foreach (var mate in board.attackers) if (!mate.keeper && mate != piece && mate != board.taker && Forward(mate.hex) <= stays) back++;
            int missing = atLeast - back;
            if (missing > 0) worth -= nobodyBehind;
        }
        // The owner, 31 December: "good headers should be positioned near the penalty spot, and good shooters with enough pace to get the ball, dribble
        // in the box and snapshot". The shooters wait on the side of the kick, where a short pass gets to them.
        const int spot = 14, shortSide = 5, near = 2, far = 6;
        const float job = .2f, first = .3f;
        float Near(int z)
        {
            var middle = match.hexGrid.GetHexCellAt(new Vector3Int(spot * board.direction, 0, z));
            return middle == null ? 0f : Mathf.InverseLerp(far, near, TacticalBoard.Distance(hex, middle));
        }
        bool box = hex.isInPenaltyBox == board.direction;
        float does = CornerJob(match, board, piece) switch
        {
            Job.Heads when box && hex.CanHeadFrom => job * .5f + eachHeading * (piece.token.heading - averageHeading) + job * Near(0),
            Job.Shoots when box => job * .5f + eachShooting * (piece.token.shooting - averageShooting) + job * Near(shortSide * (int)Mathf.Sign(board.ballHex.coordinates.z)),
            Job.StaysBehind when Forward(hex) <= stays => job,
            _ => 0f
        };
        return worth + does + (does > 0f && needed.Contains(piece.token) ? first : 0f);
    }

    private enum Job { None, Shoots, Heads, StaysBehind }
    private readonly Dictionary<PlayerToken, Job> cornerJobs = new();
    private readonly HashSet<PlayerToken> needed = new();
    private TacticalBoard cornerJobsOn;

    /// <summary>
    /// Everybody but the taker gets a job before anybody moves: the two best headers, two shooters with pace for the short corner, another header when enough
    /// are left behind. One by one Marell, the best header, never went up. The two headers and one shooter come first, because there are only six moves.
    /// </summary>
    private Job CornerJob(MatchManager match, TacticalBoard board, TacticalBoard.Piece piece)
    {
        if (cornerJobsOn != board)
        {
            const int headers = 2, shooters = 2, most = 4, average = 4, shoots = 4;
            cornerJobsOn = board;
            cornerJobs.Clear();
            needed.Clear();
            var team = board.attackers.FindAll(mate => !mate.keeper && mate != board.taker);
            int waiting = board.defenders.FindAll(opponent => !opponent.keeper && opponent.hex.coordinates.x * board.direction <= 0).Count;
            void Give(Job job, int upTo, int first, System.Func<TacticalBoard.Piece, float> suits)
            {
                team.Sort((a, b) => suits(b).CompareTo(suits(a)));
                for (int k = 0; k < upTo && team.Count > 0 && suits(team[0]) > 0f; k++)
                {
                    cornerJobs[team[0].token] = job;
                    if (k < first) needed.Add(team[0].token);
                    team.RemoveAt(0);
                }
            }
            // Whoever is quick and heads badly is worth more behind, against the counter-attack.
            float Heads(TacticalBoard.Piece mate) => mate.token.heading - .2f * Mathf.Max(0, mate.token.pace - average);
            Give(Job.Heads, headers, headers, Heads);
            Give(Job.Shoots, shooters, 1, mate => mate.token.shooting < shoots || mate.token.pace < average ? 0f
                : mate.token.shooting + .3f * mate.token.pace - .3f * mate.token.heading);
            Give(Job.Heads, team.Count - Mathf.Min(most, waiting + 1), 0, Heads);
            foreach (var mate in team) cornerJobs[mate.token] = Job.StaysBehind;
        }
        return cornerJobs.TryGetValue(piece.token, out var job) ? job : Job.None;
    }

    /// <summary>
    /// The owner: "the best High Pass attribute with bad heading and shooting and dribbling attributes should be marked as the taker". Whoever heads or
    /// shoots well is needed in the box. A free kick can go at goal, so there the shooting still counts for the taker.
    /// </summary>
    private float TakesIt(MatchManager match, PlayerToken player)
    {
        const float neededElsewhere = .25f;
        return IsTed && match.freeKickManager?.isCornerKick == true
            ? player.highPass - neededElsewhere * (player.heading + player.shooting + player.dribbling)
            : player.highPass + player.shooting;
    }

    /// <summary>
    /// The owner, 31 December: "Ted is fully covering the short passes, but ignores the HP options." What the headers of a corner are worth to the
    /// opponents when this defender stands there: the best one, and a part of the others, because only one of them gets the ball.
    /// </summary>
    private static float HeadersAgainst(TacticalBoard board, TacticalBoard.Piece moved, HexCell to)
    {
        const float accurate = .7f, shot = .8f, others = .5f;
        const int cross = 15;
        float best = 0f, all = 0f;
        foreach (var piece in board.attackers)
        {
            if (piece.keeper || piece == board.taker || !piece.hex.CanHeadFrom || piece.hex.isInPenaltyBox != board.direction
                || TacticalBoard.Distance(piece.hex, board.ballHex) > cross) continue;
            float goal = accurate * shot * HeaderChance(board, piece.hex, piece.token, moved, to).goal;
            all += goal;
            best = Mathf.Max(best, goal);
        }
        return best + others * (all - best);
    }

    // ---- Penalties ----

    private readonly Dictionary<PlayerToken, HexCell> penaltyPlaces = new();
    private bool linedUp;

    /// <summary>
    /// The owner, 31 December: "On penalties we reposition freely, the whole defense could have lined up in the half way line. 5 players slightly higher and
    /// only the kicker on the spot. If we score, we win, if we do not, we are ready to defend high". Spearman had gone back almost to his own goal.
    /// Before the last minutes the other five wait at the edge of the box, for the ball the goalkeeper does not hold.
    /// </summary>
    private RoomActionCandidate LineUpForThePenalty(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open, bool attacking)
    {
        if (!IsTed || !attacking || !open.Exists(action => action.manager == nameof(PenaltyKickManager) && action.actionType == RoomActionType.SetupMove))
        {
            linedUp = false;
            return null;
        }
        if (!linedUp) (linedUp, _) = (true, PlanThePenalty(match, board, open));
        foreach (var action in open)
        {
            if (action.targetHex == null || match.penaltyKickManager?.selectedToken is not { } selected || !penaltyPlaces.TryGetValue(selected, out var place)) continue;
            penaltyPlaces.Remove(selected);
            return Best(open, a => a.targetHex == null ? null : -TacticalBoard.Distance(a.targetHex, place));
        }
        foreach (var action in open)
            if (action.targetHex == null && Player(action) is { } player && penaltyPlaces.TryGetValue(player, out var goal))
            {
                if (player.GetCurrentHex() != goal) return action;
                penaltyPlaces.Remove(player);
            }
        return Key(open, "Enter");
    }

    private bool PlanThePenalty(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open)
    {
        const float lastMinutes = .06f;
        const int slightlyHigher = 4, edgeOfTheBox = 11, behindTheArc = 8;
        penaltyPlaces.Clear();
        bool late = MatchLeft(match) <= lastMinutes;
        var team = new List<TacticalBoard.Piece>();
        foreach (var action in open)
            if (action.targetHex == null && Player(action) is { IsGoalKeeper: false } player && board.Find(player) is { attacks: true } piece && !team.Contains(piece)) team.Add(piece);
        // The defenders first. When one of them takes the kick, a midfielder goes back for him.
        int Order(TacticalBoard.Piece piece) => board.Number(piece) switch { 2 => 0, 5 => 1, 4 => 2, 3 => 3, 6 => 4, 8 => 5, 7 => 6, 10 => 7, 9 => 8, _ => 9 };
        team.Sort((a, b) => Order(a).CompareTo(Order(b)));
        int[] back = { -8, -3, 3, 8 }, front = { 0, -9, -5, 5, 9 };
        void Place(TacticalBoard.Piece piece, int x, int z)
        {
            var hex = match.hexGrid.GetHexCellAt(new Vector3Int(x * board.direction, 0, z * board.direction));
            if (hex != null) penaltyPlaces[piece.token] = hex;
        }
        // Every one of the four takes the nearest lane that is left, from one side of the field to the other.
        var guards = team.GetRange(0, Mathf.Min(back.Length, team.Count));
        guards.Sort((a, b) => (Side(a) - Side(b)));
        int Side(TacticalBoard.Piece piece) => board.Number(piece) switch { 2 => -8, 5 => -3, 4 => 3, 3 => 8, _ => piece.hex.coordinates.z * board.direction };
        for (int i = 0; i < guards.Count; i++) Place(guards[i], 0, back[i]);
        for (int i = back.Length; i < team.Count && i - back.Length < front.Length; i++)
        {
            int lane = front[i - back.Length];
            Place(team[i], late ? slightlyHigher : lane == 0 ? behindTheArc : edgeOfTheBox, lane);
        }
        return true;
    }

    // ---- Headers at goal ----

    /// <summary>
    /// The owner about a corner: "You have a 6 header in the box ... and you pass to Cuzman". The header comes at once, and after a short corner the defence
    /// moves first. So a short corner has to be clearly better, and not only as good.
    /// </summary>
    private const float HeaderFirst = 1.15f;

    private static readonly (int roll, float chance)[] Rolls = { (1, 1f / 6f), (2, 1f / 6f), (3, 1f / 6f), (4, 1f / 6f), (5, 1f / 6f), (6, 1f / 12f), (50, 1f / 12f) };
    private static readonly Dictionary<(int, int, int, int, int, int), (float wins, float goal)> headers = new();
    private const int Nobody = -99;

    /// <summary>
    /// What a high pass to this hex is worth when the header can go at goal, with the dice of the game: up to two players of each team jump, one
    /// point less from two hexes away, and the goalkeeper saves or jumps, whichever is better. One player of each team runs three hexes first.
    /// </summary>
    private float HeaderAtGoal(TacticalBoard board, HexCell target, PlayerToken receiver, float accurate)
    {
        const float shot = .8f;
        var (wins, goal) = HeaderChance(board, target, receiver, null, null);
        if (goal < 0f) return -.05f;
        return accurate * goal * shot * tactics[Tactic.SnapshotWill] - (1f - accurate * wins) * (tactics[Tactic.LossFear] * .5f * LossPrice(board, target) + GivenAway(board));
    }

    /// <summary>
    /// How often this header is won, and how often it is a goal before the shot itself. During play one player of each team runs three hexes while the ball
    /// is in the air. At a corner nobody does: Ted thought his defenders would still come, and left Stewart free. Below 0 when nobody is there.
    /// </summary>
    private static (float wins, float goal) HeaderChance(TacticalBoard board, HexCell target, PlayerToken receiver, TacticalBoard.Piece moved, HexCell to)
    {
        const int jumps = 2, rush = 3;
        bool corner = MatchManager.Instance.freeKickManager?.isCornerKick == true;
        int runs = corner ? 0 : 3;
        // The best two who are there, and the best of those who can still come.
        (int first, int second) Jumpers(List<TacticalBoard.Piece> team, bool attack)
        {
            int first = Nobody, second = Nobody, comes = Nobody;
            foreach (var piece in team)
            {
                if (piece.keeper || piece == board.holder || piece.offside) continue;
                int distance = piece.token == receiver ? 0 : TacticalBoard.Distance(piece == moved ? to : piece.hex, target), heading = piece.token.heading - (distance == jumps ? 1 : 0);
                if (distance > jumps) { if (distance <= jumps + runs) comes = Mathf.Max(comes, piece.token.heading - (distance == jumps + runs ? 1 : 0)); }
                else if (heading > first) (first, second) = (heading, first);
                else second = Mathf.Max(second, heading);
            }
            if (comes > first) return (comes, first);
            return (first, Mathf.Max(second, comes));
        }
        var ours = Jumpers(board.attackers, true);
        if (ours.first == Nobody) return (0f, -1f);
        var theirs = Jumpers(board.defenders, false);
        var keeper = board.defendingKeeper;
        int saving = keeper == null ? Nobody : keeper.token.saving;
        int reaches = keeper == null ? int.MaxValue : TacticalBoard.Distance(keeper.hex, target);
        // Only the attack counts on a goalkeeper who rushes out three hexes to the header of a corner. Ted's own does not, that is left to Carletto.
        if (corner && moved == null) reaches = Mathf.Max(0, reaches - rush);
        int aerial = reaches > jumps || target.isInPenaltyBox != board.direction ? Nobody : keeper.token.aerial - (reaches == jumps ? 1 : 0);
        var saves = Header(ours, theirs, Nobody, saving);
        var comesOut = aerial == Nobody ? saves : Header(ours, theirs, aerial, Nobody);
        return comesOut.goal < saves.goal ? comesOut : saves;
    }

    /// <summary>The chance to win this header, and to score with it. A one never goes on target, and a goalkeeper who jumped cannot save.</summary>
    private static (float wins, float goal) Header((int first, int second) ours, (int first, int second) theirs, int aerial, int saving)
    {
        var key = (ours.first, ours.second, theirs.first, theirs.second, aerial, saving);
        if (headers.TryGetValue(key, out var known)) return known;
        float Below(int heading, int score)
        {
            if (heading == Nobody) return 1f;
            float below = 0f;
            foreach (var (roll, chance) in Rolls) if (GameplayScore.Total(heading, roll) < score) below += chance;
            return below;
        }
        float wins = 0f, goal = 0f;
        void Best(int heading, int other, bool sameCounts)
        {
            if (heading == Nobody) return;
            foreach (var (roll, chance) in Rolls)
            {
                int score = GameplayScore.Total(heading, roll);
                float best = chance * Below(other, sameCounts ? score + 1 : score) * Below(theirs.first, score) * Below(theirs.second, score) * Below(aerial, score);
                wins += best;
                if (roll > 1) goal += best * (saving == Nobody ? 1f : ExpectedStatsCalculator.CalculateKeeperConcedeProbability(score, saving, 0));
            }
        }
        Best(ours.first, ours.second, true);
        Best(ours.second, ours.first, false);
        return headers[key] = (wins, goal);
    }

    // Goals that a whole match with ten players costs, for an ordinary player.
    private const float OneManLess = .5f;

    /// <summary>
    /// From behind a tackle has to be clearly better than standing in the way, and less and less so towards the end. Stewart, just before half-time and with one
    /// chance in five, went in for 0.03 goals and was sent off: "Cover the passes north, and stand there." Late in the match, to save the result, it is right.
    /// </summary>
    private const float ClearlyBetterFromBehind = .1f;

    /// <summary>
    /// The owner at half-time: a run into the box needs two actions, one for the movement phase and one for the snapshot. With one added action left
    /// only a shot from here still counts.
    /// </summary>
    private static bool IsTheLastAction(MatchManager match) => match.isHalfExpired && match.extraActionsDetermined && match.extraActionsRemaining <= 1;

    // ---- Headers against us ----

    private (PlayerToken token, HexCell hex) underTheBall;

    /// <summary>
    /// What the defence can expect of a header that cannot go at goal when these players jump. The owner lured a centre back out at 13:53: "I tried to play
    /// the high pass to a hex where Denier would be lured to jump." Denier lost it, could not move in the next phase, and the way was open.
    /// So the duel is weighed against what the attack can do when it wins it. Nobody has to jump.
    /// </summary>
    private float AgainstTheHeader(TacticalBoard board, HexCell landing, List<TacticalBoard.Piece> jump)
    {
        const float wonIt = .04f;
        const int jumps = 2, headed = 6, ahead = 3;
        int Heading(TacticalBoard.Piece piece) => piece.token.heading - (TacticalBoard.Distance(piece.hex, landing) == jumps ? 1 : 0);
        var up = board.attackers.FindAll(piece => !piece.keeper && !piece.offside && TacticalBoard.Distance(piece.hex, landing) <= jumps);
        up.Sort((a, b) => Heading(b).CompareTo(Heading(a)));
        if (up.Count > 2) up.RemoveRange(2, up.Count - 2);
        if (up.Count == 0) return jump.Count > 0 ? wonIt : 0f;
        var ours = (Heading(up[0]), up.Count > 1 ? Heading(up[1]) : Nobody);
        var theirs = (jump.Count > 0 ? Heading(jump[0]) : Nobody, jump.Count > 1 ? Heading(jump[1]) : Nobody);
        float lost = Header(ours, theirs, Nobody, Nobody).wins, won = jump.Count == 0 ? 0f : Header(theirs, ours, Nobody, Nobody).wins;
        float threat = 0f;
        foreach (var mate in board.attackers)
        {
            if (mate.keeper || mate.offside || up.Contains(mate) || TacticalBoard.Distance(mate.hex, landing) > headed) continue;
            // To the feet, or into the space in front of a runner.
            threat = Mathf.Max(threat, board.HeadedTo(mate.hex, mate, jump).GoalThreat(null, null));
            var space = MatchManager.Instance.hexGrid.GetHexCellAt(mate.hex.coordinates + new Vector3Int(ahead * board.direction, 0, 0));
            if (space == null || space.isOutOfBounds || space.isInGoal != 0 || space.isAttackOccupied || space.isDefenseOccupied
                || TacticalBoard.Distance(space, landing) > headed) continue;
            bool first = true;
            foreach (var piece in board.defenders) first &= jump.Contains(piece) || TacticalBoard.Distance(piece.hex, space) > 1;
            if (first) threat = Mathf.Max(threat, board.HeadedTo(space, mate, jump).GoalThreat(null, null));
        }
        return won * wonIt - (lost + .5f * (1f - lost - won)) * threat;
    }

    /// <summary>Who jumps: nobody, the best header, or the best two, whichever is worth most.</summary>
    private float BestJump(TacticalBoard board, HexCell landing, out List<TacticalBoard.Piece> jump)
    {
        const int jumps = 2;
        var near = board.defenders.FindAll(piece => !piece.keeper && TacticalBoard.Distance(piece.hex, landing) <= jumps);
        near.Sort((a, b) => (b.token.heading - (TacticalBoard.Distance(b.hex, landing) == jumps ? 1 : 0)).CompareTo(a.token.heading - (TacticalBoard.Distance(a.hex, landing) == jumps ? 1 : 0)));
        jump = new List<TacticalBoard.Piece>();
        var jumpers = jump;
        float best = AgainstTheHeader(board, landing, jump);
        void Try(params TacticalBoard.Piece[] up)
        {
            var these = new List<TacticalBoard.Piece>(up);
            float value = AgainstTheHeader(board, landing, these);
            if (explains) Notes += $"{string.Join(" and ", these.ConvertAll(piece => piece.token.playerName))} {value * 100f:+0.0;-0.0}; ";
            if (value > best) (best, jumpers) = (value, these);
        }
        if (explains) Notes += $"nobody jumps {best * 100f:+0.0;-0.0}; ";
        for (int i = 0; i < near.Count && i < 3; i++) Try(near[i]);
        if (near.Count > 1) Try(near[0], near[1]);
        jump = jumpers;
        return best;
    }

    private static bool AtGoal(TacticalBoard board, HexCell landing) => landing.CanHeadFrom && landing.coordinates.x * board.direction > 0;

    /// <summary>The run of three hexes while the ball is in the air: to the ball, or next to somebody who would get the header.</summary>
    private RoomActionCandidate RunWhileItIsInTheAir(TacticalBoard board, HexCell landing, List<RoomActionCandidate> open)
    {
        const int runs = 3, follows = 2;
        const float worthARun = .003f;
        if (Has(open, RoomActionType.HighPass, RoomDecisionStep.ChooseTarget) || open.Exists(action => action.targetHex != null))
            return underTheBall.token == null ? null : open.Find(action => action.targetHex == underTheBall.hex);
        underTheBall = default;
        float best = BestJump(board, landing, out _) + worthARun;
        var threats = board.attackers.FindAll(piece => !piece.keeper && !piece.offside);
        threats.Sort((a, b) => (b.hex.coordinates.x * board.direction).CompareTo(a.hex.coordinates.x * board.direction));
        RoomActionCandidate chosen = null;
        foreach (var action in open)
        {
            if (Player(action) is not { IsGoalKeeper: false } player || board.Find(player) is not { attacks: false } piece) continue;
            var reach = Reach(board, player, runs);
            var goals = new List<HexCell> { landing };
            for (int i = 0; i < threats.Count && i < follows; i++) goals.Add(threats[i].hex);
            var tried = new HashSet<HexCell>();
            foreach (var goal in goals)
            {
                HexCell nearest = null;
                foreach (var hex in reach)
                    if (hex != piece.hex && hex.isInGoal == 0 && (nearest == null || TacticalBoard.Distance(hex, goal) < TacticalBoard.Distance(nearest, goal))) nearest = hex;
                if (nearest == null || !tried.Add(nearest) || TacticalBoard.Distance(nearest, goal) > 2) continue;
                float value = BestJump(board.After(new Dictionary<PlayerToken, HexCell> { [player] = nearest }), landing, out _);
                if (value > best) (best, chosen, underTheBall) = (value, action, (player, nearest));
            }
        }
        return chosen ?? Leave(open);
    }

    // ---- Runs with the ball ----

    // The hexes that are left of the run, and where it is now. It is only planned again when something came in between.
    private readonly List<HexCell> run = new();
    private HexCell runIsAt;
    private PlayerToken runner;

    /// <summary>
    /// The owner's rule: decide where to end before the first step, and then take the shortest way. Every place in reach is
    /// judged as the end of the run, by what can be done from there and by the opponents next to the way. The run is empty when
    /// the player already stands best.
    /// </summary>
    private void PlanTheRun(MatchManager match, TacticalBoard board, PlayerToken player, int pace, out float gain)
    {
        const int looksCloser = 10;
        run.Clear();
        (runner, runIsAt) = (player, board.ballHex);
        gain = 0f;
        // Within one run nobody comes back to a hex he has left.
        var ways = Ways(board, player, pace, match.movementPhaseManager.isDribblerRunning ? trodden : null);
        float stay = End(board, player, board.ballHex);
        var ends = new List<(HexCell hex, int steps, float safe, float value)>();
        // A goalkeeper with the ball at his feet only backs off with it.
        bool backs = player.IsGoalKeeper;
        foreach (var (hex, (steps, safe)) in Ends(ways))
            if (!backs || (hex.coordinates.x - board.ballHex.coordinates.x) * board.direction <= 0) ends.Add((hex, steps, safe, AsARun(board, player, hex, steps, safe, End(board, player, hex))));
        ends.Sort((a, b) => b.value.CompareTo(a.value));
        (HexCell hex, int steps) to = default;
        // The place he stands on is judged on the same kind of board as the others. The one of now favours the plan that is already there.
        stay = End(board.AfterFreeStep(board.ballHex), player, board.ballHex);
        for (int i = 0; i < ends.Count && i < looksCloser; i++)
        {
            // From there the lanes to the team-mates and the offside line are different.
            var (hex, steps, safe, _) = ends[i];
            float better = AsARun(board, player, hex, steps, safe, End(board.AfterFreeStep(hex), player, hex)) - stay;
            if (better > gain) (gain, to) = (better, (hex, steps));
        }
        if (explains)
            for (int i = 0; i < ends.Count && i < looksCloser; i++)
                Notes += $"end {ends[i].hex.coordinates.x},{ends[i].hex.coordinates.z} after {ends[i].steps} {(ends[i].value - stay) * 100f:+0.0;-0.0}"
                    + $" then {(AsARun(board, player, ends[i].hex, ends[i].steps, ends[i].safe, End(board.AfterFreeStep(ends[i].hex), player, ends[i].hex)) - stay) * 100f:+0.0;-0.0}; ";
        for (var at = to.hex; at != null && to.steps > 0; at = ways[to.steps--][at].back) run.Insert(0, at);
    }

    /// <summary>The way to a better place for the snapshot than here. The whole way is kept, so the next steps go there too.</summary>
    private HexCell RunToAnAngle(TacticalBoard board, PlayerToken player, int pace, float now, out float ahead)
    {
        ahead = 0f;
        trodden.Add(board.ballHex);
        var ways = Ways(board, player, pace, trodden);
        (HexCell hex, int steps) to = default;
        foreach (var (hex, (steps, safe)) in Ends(ways))
            if (hex.isInPenaltyBox == board.direction && safe * board.Snapshot(player, hex) is var there && there > ahead) (ahead, to) = (there, (hex, steps));
        if (to.hex == null || ahead <= now) return to.hex;
        run.Clear();
        for (var at = to.hex; at != null && to.steps > 0; at = ways[to.steps--][at].back) run.Insert(0, at);
        var first = run[0];
        run.RemoveAt(0);
        (runner, runIsAt) = (player, first);
        return first;
    }

    /// <summary>The best that a player who has just won the ball can run to.</summary>
    private float RunValue(TacticalBoard board, PlayerToken player)
    {
        float best = float.MinValue;
        foreach (var (hex, (steps, safe)) in Ends(Ways(board, player, player.pace)))
            best = Mathf.Max(best, AsARun(board, player, hex, steps, safe, End(board, player, hex)));
        return best;
    }

    private float AsARun(TacticalBoard board, PlayerToken player, HexCell hex, int steps, float safe, float end)
    {
        const float eachStep = .0005f;
        return safe * end - (1f - safe) * tactics[Tactic.LossFear] * LossPrice(board, hex) - eachStep * steps;
    }

    /// <summary>
    /// What a player who ends a run here can do next, or a snapshot at once. The run is over, so everybody who can get there tackles: counted
    /// like a player who can still move on, six in ten runs in the final third ended in a tackle, and Mike's three in ten.
    /// </summary>
    private float End(TacticalBoard board, PlayerToken player, HexCell hex)
    {
        const float shot = .8f;
        return Mathf.Max(ThrowValue(board, hex, player, board.TackledWhereTheyStand(player, hex)), shot * tactics[Tactic.SnapshotWill] * board.Snapshot(player, hex));
    }

    /// <summary>For every number of steps: where the player can be with the ball, how safely, and from which hex.</summary>
    private static List<Dictionary<HexCell, (float safe, HexCell back)>> Ways(TacticalBoard board, PlayerToken player, int pace, HashSet<HexCell> been = null)
    {
        var ways = new List<Dictionary<HexCell, (float safe, HexCell back)>> { new() { [board.ballHex] = (1f, null) } };
        var dangers = new Dictionary<HexCell, float>();
        for (int step = 1; step <= pace; step++)
        {
            var next = new Dictionary<HexCell, (float safe, HexCell back)>();
            foreach (var (from, (soFar, _)) in ways[step - 1])
                foreach (var hex in from.GetNeighbors(MatchManager.Instance.hexGrid))
                {
                    if (hex == null || hex.isOutOfBounds || hex.isInGoal != 0 || hex.GetOccupyingToken() is { } other && other != player || been != null && been.Contains(hex)) continue;
                    if (!dangers.TryGetValue(hex, out float danger)) danger = dangers[hex] = board.DribbleDanger(hex);
                    float safe = soFar * (1f - danger);
                    if (!next.TryGetValue(hex, out var known) || safe > known.safe) next[hex] = (safe, from);
                }
            ways.Add(next);
        }
        return ways;
    }

    /// <summary>Per hex the shortest way, or a longer one that is clearly safer.</summary>
    private static Dictionary<HexCell, (int steps, float safe)> Ends(List<Dictionary<HexCell, (float safe, HexCell back)>> ways)
    {
        const float clearlySafer = .02f;
        var ends = new Dictionary<HexCell, (int steps, float safe)>();
        for (int step = 1; step < ways.Count; step++)
            foreach (var (hex, (safe, _)) in ways[step])
                if (!ways[0].ContainsKey(hex) && (!ends.TryGetValue(hex, out var known) || safe > known.safe + clearlySafer)) ends[hex] = (step, safe);
        return ends;
    }

    private RoomActionCandidate NextStepOfTheRun(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open)
    {
        var player = board.holder.token;
        var movement = match.movementPhaseManager;
        if (runner != player || runIsAt != board.ballHex)
            PlanTheRun(match, board, player, movement.isDribblerRunning ? movement.remainingDribblerPace
                : movement.isMovementPhase2f2 ? movement.TwoForTwoRange : player.pace, out _);
        planned = default;
        if (run.Count == 0) return Leave(open);
        foreach (var action in open)
            if (action.targetHex == run[0])
            {
                runIsAt = run[0];
                run.RemoveAt(0);
                return action;
            }
        return null;
    }

    // ---- The goalkeeper ----

    /// <summary>
    /// Where the ball is going while the goalkeeper is asked for the free step, or null when it is not on its way. It lands only after that step.
    /// </summary>
    private static HexCell OnItsWayTo(MatchManager match)
    {
        if (match.shotManager?.headerManager is { isActivated: true, CommittedHeaderPassTarget: { } headed }) return headed;
        if (match.movementPhaseManager?.goalKeeperManager?.isActivated != true) return null;
        if (match.groundBallManager is { isActivated: true, currentTargetHex: { } passed }) return passed;
        if (match.firstTimePassManager is { isActivated: true, currentTargetHex: { } played }) return played;
        return null;
    }

    /// <summary>The opponent who has the ball or gets it next, where, and how far that player can still run with it before a snapshot.</summary>
    private (PlayerToken shooter, HexCell from, int steps) ShotThreat(MatchManager match, TacticalBoard board)
    {
        const int shootsFrom = 9;
        (PlayerToken shooter, HexCell from, int steps) threat = default;
        // Nobody runs with the ball before a corner or a free kick.
        if (SettingUp(match)) return threat;
        var movement = match.movementPhaseManager;
        if (OnItsWayTo(match) is { } landing)
        {
            foreach (var piece in board.attackers)
            {
                int left = piece.token.pace - TacticalBoard.Distance(piece.hex, landing);
                if (left < 0 || piece.keeper || piece.offside || threat.shooter != null && left <= threat.steps) continue;
                threat = (piece.token, landing, left);
            }
            // At the feet of somebody: the whole run is left.
        }
        else if (board.holder != null && board.possession && !board.holder.keeper)
        {
            var player = board.holder.token;
            int steps = !board.expected ? movement.isActivated && movement.isDribblerRunning ? movement.remainingDribblerPace : player.pace
                : Mathf.Max(0, player.pace - TacticalBoard.Distance(player.GetCurrentHex(), board.ballHex));
            threat = (player, board.ballHex, steps);
        }
        return threat.shooter != null && threat.from.coordinates.x * board.direction + threat.steps >= shootsFrom ? threat : default;
    }

    /// <summary>
    /// The chance of a goal if the goalkeeper stands here: the best that this opponent finds with the steps left, after the
    /// defence has answered the snapshot, or a full shot at once.
    /// </summary>
    private static float GoalFrom(TacticalBoard board, (PlayerToken shooter, HexCell from, int steps) threat, TacticalBoard.Piece keeper, HexCell stands)
    {
        var there = stands == keeper.hex ? board : board.After(new Dictionary<PlayerToken, HexCell> { [keeper.token] = stands });
        // Who has the ball already can shoot before anybody moves again. That counts for itself, also when a run leads to more.
        const float atOnce = .4f;
        float now = board.holder?.token == threat.shooter && !board.expected ? there.FullShot(threat.shooter, threat.from) : 0f;
        float best = now;
        foreach (var hex in ShootingPlaces(board, threat))
        {
            if (hex == stands) continue;
            best = Mathf.Max(best, there.ShotAfterAnswer(threat.shooter, hex, 1));
        }
        return best + atOnce * now;
    }

    private static IEnumerable<HexCell> ShootingPlaces(TacticalBoard board, (PlayerToken shooter, HexCell from, int steps) threat)
    {
        foreach (var hex in HexGrid.GetHexesInRange(MatchManager.Instance.hexGrid, threat.from, threat.steps))
            if (hex != null && !hex.isOutOfBounds && hex.isInPenaltyBox == board.direction && (hex == threat.from || hex.GetOccupyingToken() is not { } other || other == threat.shooter))
                yield return hex;
    }

    // What the hexes around the goalkeeper are worth against this threat, for one look at the board.
    private TacticalBoard guardedOn;
    private readonly Dictionary<HexCell, float> goalFrom = new();
    private (PlayerToken shooter, HexCell from, int steps) guardedAgainst;

    /// <summary>
    /// A run of the goalkeeper in the movement phase. With an opponent near enough to shoot, a place is worth the goals it
    /// saves. A roll for the ball next to it counts with its chance, and with what is left open when it fails.
    /// </summary>
    private float KeeperGainAgainst(TacticalBoard board, TacticalBoard.Piece keeper, HexCell to, float now, float gain)
    {
        const int candidates = 14;
        var match = MatchManager.Instance;
        if (guardedOn != board)
        {
            guardedOn = board;
            goalFrom.Clear();
            guardedAgainst = ShotThreat(match, board);
            if (guardedAgainst.shooter != null)
            {
                var places = Reach(board, keeper.token, keeper.token.pace);
                places.Sort((a, b) => KeeperError(board, a, board.direction).CompareTo(KeeperError(board, b, board.direction)));
                goalFrom[keeper.hex] = GoalFrom(board, guardedAgainst, keeper, keeper.hex);
                if (explains) Notes += $"{guardedAgainst.shooter.playerName} from {guardedAgainst.from.coordinates.x},{guardedAgainst.from.coordinates.z} with {guardedAgainst.steps}, here {goalFrom[keeper.hex]:0.00}; ";
                for (int i = 0; i < places.Count; i++)
                    if (places[i].isInGoal == 0 && (i < candidates || TacticalBoard.Distance(places[i], board.ballHex) == 1))
                    {
                        goalFrom[places[i]] = GoalFrom(board, guardedAgainst, keeper, places[i]);
                        if (explains) Notes += $"{places[i].coordinates.x},{places[i].coordinates.z} {goalFrom[places[i]]:0.00}; ";
                    }
            }
        }
        float rest = now - board.Value(keeper, to);
        // The owner, 0:27: "What do you fear and move the goalkeeper out?" While nobody can shoot, the players in front of him have more to do.
        const float noHurry = .5f;
        if (guardedAgainst.shooter == null) return noHurry * (gain + rest) + (board.expected ? StillLoose(board, keeper, to) : Intercepts(board, keeper, to));
        if (!goalFrom.TryGetValue(to, out float open)) return float.MinValue;
        float wins = board.expected && StillLoose(board, keeper, to) > 0f ? keeper.steal : 0f;
        // Most places are equal against somebody who still has a whole run. Then the usual place on the line to the goal decides.
        return gain + goalFrom[keeper.hex] - (1f - wins) * open;
    }
}
