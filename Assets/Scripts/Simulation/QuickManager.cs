using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A CPU manager that answers from numbers instead of a search. It ranks the actions the game itself lists as
/// legal, so it cannot break a rule, and it plans a Movement Phase as one team: each move is the one that helps
/// the whole position most, given the moves already made.
/// </summary>
public sealed partial class QuickManager
{
    private readonly struct Move
    {
        public readonly PlayerToken token;
        public readonly HexCell target;
        public readonly float gain;
        public Move(PlayerToken token, HexCell target, float gain) { this.token = token; this.target = target; this.gain = gain; }
    }

    /// <summary>What this manager was bred with.</summary>
    private readonly ManagerTactics own;
    /// <summary>The same, changed for the score and the time left. Every choice uses these.</summary>
    private ManagerTactics tactics;
    private readonly Dictionary<int, ManagerTactics> forTheScore = new();
    /// <summary>Behind with little time left: everybody tackles.</summary>
    private bool chasing;
    private readonly System.Random random;
    /// <summary>Who should finish the attack that is going on. Null while the opponents attack.</summary>
    public PlayerToken Finisher { get; private set; }
    private Move planned;
    // Movement Phases in a row that this team started without another action between them.
    private int movesInARow;
    private const float Tiring = .82f;
    // A choice that changed nothing must not be repeated for ever.
    private long lastSituation;
    private int looksSinceChoice;
    /// <summary>The game may need a few frames to show the effect of an input.</summary>
    private const int LooksBeforeAnotherChoice = 4;
    private readonly HashSet<RoomActionCandidateKey> tried = new();
    // Opening an action only shows its targets. One that led nowhere is not opened again until the board changes.
    private readonly HashSet<RoomActionType> opened = new();
    private long openedOnBoard;
    // Who already got a new place in this set piece. The next moves go to others, so that the opponents have to answer each.
    private readonly HashSet<PlayerToken> placed = new();
    /// <summary>Where the player on the ball has been in this run.</summary>
    private readonly HashSet<HexCell> trodden = new();

    private readonly struct RoomActionCandidateKey : IEquatable<RoomActionCandidateKey>
    {
        private readonly RoomActionType type;
        private readonly RoomDecisionStep step;
        private readonly string key;
        private readonly PlayerToken token;
        private readonly HexCell hex;
        public RoomActionCandidateKey(RoomActionCandidate action)
        {
            type = action.actionType; step = action.step; key = action.key;
            token = action.targetToken != null ? action.targetToken : action.actor; hex = action.targetHex;
        }
        public bool Equals(RoomActionCandidateKey other) => type == other.type && step == other.step && key == other.key
            && ReferenceEquals(token, other.token) && ReferenceEquals(hex, other.hex);
        public override bool Equals(object other) => other is RoomActionCandidateKey key && Equals(key);
        public override int GetHashCode() => ((int)type * 397 ^ (int)step) * 397 ^ (key?.GetHashCode() ?? 0)
            ^ (token is null ? 0 : token.GetHashCode()) ^ (hex is null ? 0 : hex.GetHashCode() * 31);
    }

    public QuickManager(ManagerTactics tactics, int seed)
    {
        own = this.tactics = tactics ?? new ManagerTactics();
        random = new System.Random(seed);
    }

    /// <param name="situation">Changes whenever the board, the stage or the listed actions change.</param>
    public RoomActionCandidate Choose(MatchManager match, bool home, IReadOnlyList<RoomActionCandidate> listed, long situation)
    {
        Reason = Weighed = Notes = null;
        considered.Clear();
        if (listed == null || listed.Count == 0) return null;
        if (!SettingUp(match)) placed.Clear();
        long boardNow = Board(match);
        if (boardNow != openedOnBoard) { opened.Clear(); openedOnBoard = boardNow; }
        if (home != (match.teamInAttack == MatchManager.TeamInAttack.Home)) movesInARow = 0;
        if (situation != lastSituation) { tried.Clear(); lastSituation = situation; }
        else if (++looksSinceChoice < LooksBeforeAnotherChoice) return null;
        var open = new List<RoomActionCandidate>(listed.Count);
        foreach (var action in listed)
            if (action != null && action.isExecutableNow && !tried.Contains(new RoomActionCandidateKey(action))) open.Add(action);
        if (open.Count == 0)
        {
            // Every option was tried without effect. Start again rather than stop playing.
            tried.Clear();
            foreach (var action in listed) if (action != null && action.isExecutableNow) open.Add(action);
            if (open.Count == 0) return null;
        }
        var chosen = open.Count == 1 ? open[0] : Rank(match, home, open);
        if (chosen.step == RoomDecisionStep.ChooseActionType)
        {
            opened.Add(chosen.actionType);
            if (chosen.actionType == RoomActionType.StartMovement) movesInARow++;
        }
        // Only a ball that is really played ends the run of movement phases. Opening a pass is not enough.
        else if (Ball(chosen.actionType) || chosen.actionType == RoomActionType.Shot) movesInARow = 0;
        tried.Add(new RoomActionCandidateKey(chosen));
        looksSinceChoice = 0;
        if (IsTed) RememberTheRun(match, chosen);
        if (explains) Weighed = Compare(match, home, chosen);
        return chosen;
    }

    private static long Board(MatchManager match)
    {
        unchecked
        {
            long hash = match.totalCompletedActions * 31L + (int)match.teamInAttack;
            void Add(HexCell hex) => hash = hash * 1000003 + (hex == null ? -1 : hex.coordinates.x * 1000 + hex.coordinates.z);
            Add(match.ball.GetCurrentHex());
            foreach (var token in match.playerTokenManager.allTokens) Add(token == null ? null : token.GetCurrentHex());
            return hash;
        }
    }

    private RoomActionCandidate Rank(MatchManager match, bool home, List<RoomActionCandidate> open)
    {
        foreach (var action in open)
            if (action.actionType == RoomActionType.Roll || action.actionType == RoomActionType.SetupMove && !string.IsNullOrEmpty(action.setupTeam)) return action;
        AdaptToTheScore(match, home);
        var board = new TacticalBoard(match, tactics);
        if (SettingUp(match)) board.WaitsToTakeIt(TakerAt(match, board));
        bool attacking = home == (match.teamInAttack == MatchManager.TeamInAttack.Home);
        string plan = PlanTheAttack(board, attacking);
        later = IsTed ? OnceTheBallIsCollected(match, board, attacking) : board;
        var choice = Answer(match, board, open, attacking);
        if (choice.step == RoomDecisionStep.ChooseActionType || choice.step == RoomDecisionStep.ChooseTarget && Ball(choice.actionType)) Reason ??= plan;
        return choice;
    }

    /// <summary>
    /// Every attack has a plan: a way to a player who can finish. It is looked for again at each choice, because the defence
    /// has moved, and it only changes when another way is clearly better.
    /// </summary>
    private string PlanTheAttack(TacticalBoard board, bool attacking)
    {
        if (!attacking) { Finisher = null; return null; }
        if (!board.possession) return null;
        board.Favour(Finisher);
        var route = board.Route(out float chance);
        Finisher = chance > 0f ? route[^1] : null;
        board.Favour(Finisher);
        return Finisher == null ? "no way to a finish yet" : $"plan: {string.Join(" to ", route.ConvertAll(player => player.playerName))} to finish, {chance * 100f:0.0}%";
    }

    private RoomActionCandidate Answer(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open, bool attacking)
    {
        return Interruption(match, board, open, attacking)
            ?? Header(match, board, open, attacking)
            ?? HighPassMove(match, board, open, attacking)
            ?? FirstTimePassStep(match, board, open)
            ?? ShotTarget(match, board, open)
            ?? PassTarget(match, board, open)
            ?? LineUpForThePenalty(match, board, open, attacking)
            ?? (MovementIsOpen(open) ? TeamMove(match, later, open, attacking) : null)
            ?? Kind(match, board, open)
            ?? Taker(match, open)
            ?? KeeperMove(match, later, open, attacking)
            ?? TeamMove(match, later, open, attacking)
            ?? Leave(open)
            ?? open[random.Next(open.Count)];
    }

    /// <summary>
    /// From about 25 minutes before the end the score matters, and fully in the last 15. A team that is behind brings more
    /// players forward and presses with everybody, but does not shoot from worse places. A team that is ahead takes fewer
    /// risks with the ball. It goes on attacking: nothing that makes it want to score is changed.
    /// </summary>
    private void AdaptToTheScore(MatchManager match, bool home)
    {
        const float from = .28f, fully = .17f;
        var stats = match.gameData?.stats;
        int lead = (stats?.homeTeamStats?.totalGoals ?? 0) - (stats?.awayTeamStats?.totalGoals ?? 0);
        if (!home) lead = -lead;
        int step = lead == 0 ? 0 : Mathf.RoundToInt(4f * Mathf.Clamp01((from - MatchLeft(match)) / (from - fully)));
        chasing = lead < 0 && step == 4;
        if (step == 0) { tactics = own; return; }
        int key = lead > 0 ? step : -step;
        if (forTheScore.TryGetValue(key, out tactics)) return;
        var changed = new ManagerTactics { name = own.name, generation = own.generation, values = new Dictionary<string, float>(own.values) };
        void Change(Tactic tactic, float factor) => changed[tactic] = own[tactic] * Mathf.Lerp(1f, factor, step / 4f);
        if (lead < 0)
        {
            Change(Tactic.RestDefence, .3f);
            Change(Tactic.GoalSide, .6f);
            Change(Tactic.Boldness, 1.6f);
            Change(Tactic.LossFear, .7f);
            Change(Tactic.Press, 1.5f);
            Change(Tactic.TackleWill, 1.5f);
            Change(Tactic.CardFear, .4f);
        }
        else
        {
            Change(Tactic.BallSafety, 1.2f);
            Change(Tactic.LossFear, 1.3f);
            Change(Tactic.RestDefence, 1.3f);
        }
        tactics = forTheScore[key] = changed;
    }

    /// <summary>Movement was chosen and its players are listed, next to the actions it could still be changed for.</summary>
    private bool MovementIsOpen(List<RoomActionCandidate> open)
        => opened.Contains(RoomActionType.StartMovement) && Has(open, RoomActionType.StartMovement, RoomDecisionStep.ChooseActor);

    private static RoomActionCandidate Leave(List<RoomActionCandidate> open)
    {
        foreach (var action in open) if (action.isForfeit) return action;
        return null;
    }

    private static RoomActionCandidate Key(List<RoomActionCandidate> open, string key)
    {
        foreach (var action in open) if (action.key == key) return action;
        return null;
    }

    private static bool Has(List<RoomActionCandidate> open, RoomActionType type, RoomDecisionStep step)
    {
        foreach (var action in open) if (action.actionType == type && action.step == step) return true;
        return false;
    }

    private static HexCell Target(RoomActionCandidate action)
        => action.targetHex != null ? action.targetHex : action.targetToken != null ? action.targetToken.GetCurrentHex() : null;

    private static PlayerToken Player(RoomActionCandidate action) => action.targetToken != null ? action.targetToken : action.actor;

    private RoomActionCandidate Best(List<RoomActionCandidate> open, Func<RoomActionCandidate, float?> score)
    {
        considered.Clear();
        RoomActionCandidate best = null;
        float highest = float.MinValue;
        foreach (var action in open)
        {
            float? value = score(action);
            if (value == null) continue;
            if (explains) Consider(action, default, value.Value);
            if (value <= highest) continue;
            highest = value.Value;
            best = action;
        }
        return best;
    }

    // ---- Yes or no questions during play ----

    private RoomActionCandidate Interruption(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open, bool attacking)
    {
        var movement = match.movementPhaseManager;
        var tackle = Key(open, "T");
        if (tackle?.actionType == RoomActionType.Tackle)
        {
            var tackler = movement.selectedDefender != null ? movement.selectedDefender : movement.selectedToken;
            var stay = Key(open, "N");
            if (IsTed && stay == null && planned.token == tackler && planned.target != null)
                foreach (var action in open)
                    if (action.targetHex == planned.target)
                    {
                        planned = default;
                        return action;
                    }
            if (stay == null || tackler == null || board.holder == null) return tackle;
            return WantsTackle(match, board, tackler) ? tackle : stay;
        }
        var dive = Key(open, "D");
        if (dive?.actionType == RoomActionType.GoalkeeperSave)
        {
            if (dive.executionCommand == "outside_box_goalkeeper_shot_hands") return Key(open, "B") ?? dive;
            return Key(open, "N") is { } hold && !WantsDive(match, board) ? hold : dive;
        }

        var foul = Key(open, "F");
        if (foul?.actionType == RoomActionType.Foul)
        {
            var advantage = Key(open, "A");
            bool close = board.holder != null && board.OpenShot(board.holder.token, board.ballHex) > .3f;
            return advantage != null && (close || (IsTed ? GoesOnAfterTheFoul(match, board) : PlaysOn(match, board))) ? advantage : foul;
        }

        var nutmeg = Key(open, "N");
        if (nutmeg?.actionType == RoomActionType.Nutmeg)
        {
            var leave = Key(open, "X");
            int skill = board.holder?.token.dribbling ?? 0;
            return leave == null || skill * tactics[Tactic.NutmegWill] >= 5f || Enclosed(board) ? nutmeg : leave;
        }
        if (Has(open, RoomActionType.Nutmeg, RoomDecisionStep.ChooseTarget))
            return Best(open, a => a.actionType == RoomActionType.Nutmeg ? -a.targetToken?.tackling : null);

        var carryOn = Key(open, "X");
        if (carryOn?.actionType == RoomActionType.ContinueWithoutShot)
        {
            var shoot = Key(open, "S");
            HexCell better = null;
            if (shoot != null && WantsSnapshot(match, board, out better)) return shoot;
            if (better != null)
                foreach (var action in open)
                    if (action.actionType == RoomActionType.StartMovement && action.step == RoomDecisionStep.ChooseTarget && action.targetHex == better) return action;
            // [X] ends the run. While there is pace left, another step may lead to a better place.
            return Has(open, RoomActionType.StartMovement, RoomDecisionStep.ChooseTarget) ? TeamMove(match, board, open, attacking) ?? carryOn : carryOn;
        }
        if (Key(open, "V") is { } collect) return collect;

        // A duel winner may step to a neighbouring hex.
        if (movement != null && movement.isWaitingForReposition)
        {
            var piece = PieceOf(board, open);
            if (piece == null) return null;
            // A step into the goal scores. It is only offered in the goal this team attacks.
            if (piece == board.holder && Best(open, a => a.targetHex != null && a.targetHex.isInGoal != 0 ? 1f : null) is { } scores) return scores;
            float now = piece.attacks ? board.Value(null, null) : -board.Value(null, null);
            // With the ball the step is worth what can be done next from there, and not only the hex.
            bool onTheBall = piece == board.holder, justWon = movement.IsSuccessfulTackleRepositionPendingForDecision;
            float before = onTheBall ? NextFrom(board, piece, piece.hex, justWon) : 0f;
            float Step(HexCell hex) => onTheBall
                ? NextFrom(board, piece, hex, justWon) - before - StolenAfterStep(board, piece, hex, movement.repositionLoser)
                : Gain(board, piece, hex, now);
            var best = Best(open, a => a.targetHex == null ? null : Step(a.targetHex));
            return best != null && (Leave(open) == null || Step(best.targetHex) > 0f) ? best : Leave(open);
        }
        if (Has(open, RoomActionType.Block, RoomDecisionStep.ChooseTarget) || Has(open, RoomActionType.Block, RoomDecisionStep.ChooseActor))
            return Block(match, board, open);
        return null;
    }

    /// <summary>
    /// A snapshot costs one point of shooting, and one defender may step into its way. Carrying on can lead to a better
    /// angle or to a full shot, but the ball can be lost first: to a defender next to the path, or to a tackle before the
    /// team may shoot. While there is pace left the dribbler looks at every hex in reach and shoots from the best one.
    /// </summary>
    private bool WantsSnapshot(MatchManager match, TacticalBoard board, out HexCell better)
    {
        const float worthTrying = .05f, spaceClosed = .8f;
        better = null;
        if (board.holder == null) return false;
        var player = board.holder.token;
        float now = board.Snapshot(player, board.ballHex), ahead = 0f;
        var movement = match.movementPhaseManager;
        if (movement.isDribblerRunning && movement.remainingDribblerPace > 0)
            foreach (var hex in board.ballHex.GetNeighbors(match.hexGrid))
            {
                if (IsTed || hex.isOutOfBounds || hex.isInGoal != 0 || hex.GetOccupyingToken() != null) continue;
                float there = RunSnapshot(match, board, hex, movement.remainingDribblerPace - 1);
                if (there > ahead) { ahead = there; better = hex; }
            }
        if (IsTed && movement.isDribblerRunning && movement.remainingDribblerPace > 0) better = RunToAnAngle(board, player, movement.remainingDribblerPace, now, out ahead);
        string corner = board.CornersAreWelcome ? ", and a corner is likely" : "";
        Reason = $"worth {now * 100f:0}% now, {ahead * 100f:0}% from a better angle{corner}";
        // The same player and the same kind of shot, so only the chance decides. The owner, 31 December: a shot at once leaves the shooter his
        // run for a rebound, a loose ball or a save that is spilled. That is worth a point or two, so a run has to bring more.
        const float runForTheRebound = .015f;
        if (ahead > now + (IsTed ? runForTheRebound : 0f)) return false;
        better = null;
        float later = (1f - board.TackleRisk(player, board.ballHex)) * spaceClosed * (board.ShotAfterAnswer(player, board.ballHex, 0) + board.CornerHope);
        Reason = $"worth {now * 100f:0}% now, {later * 100f:0}% with a full shot later{corner}";
        // The owner's rule: with good headers against poor hands, shoot on sight.
        if (board.CornersAreWelcome && now > 0f) return true;
        now *= tactics[Tactic.SnapshotWill];
        return now >= worthTrying && now >= later;
    }

    /// <summary>What the best snapshot is worth that the player on the ball can still dribble to over this hex.</summary>
    private static float RunSnapshot(MatchManager match, TacticalBoard board, HexCell over, int paceLeft)
        => over.coordinates.x * board.direction + paceLeft < 12 ? 0f // The box starts at 12 or further.
            : board.SnapshotInRun(board.holder.token, over, paceLeft, match.hexGrid) * (1f - board.DribbleDanger(over));

    private float SnapshotAhead(MatchManager match, TacticalBoard board, HexCell over, int paceLeft)
        => RunSnapshot(match, board, over, paceLeft) * tactics[Tactic.SnapshotWill];

    /// <summary>The defence answers a snapshot with the move that leaves the shooter least.</summary>
    private RoomActionCandidate Block(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open)
    {
        var shooter = board.holder?.token != null ? board.holder.token : match.LastTokenToTouchTheBallOnPurpose;
        bool places = Has(open, RoomActionType.Block, RoomDecisionStep.ChooseTarget);
        float? Left(RoomActionCandidate action)
        {
            if (action.actionType != RoomActionType.Block) return null;
            // The hexes are listed without the player who was chosen for them.
            var mover = action.actor != null ? action.actor : action.targetHex != null ? match.shotManager.tokenMoveforDeflection : null;
            if (mover == null || board.Find(mover) is not { attacks: false } piece) return null;
            float least = float.MaxValue;
            if (action.targetHex != null) least = board.SnapshotAfter(shooter, piece, action.targetHex);
            else if (places) return null;
            else
                foreach (var hex in match.shotManager.GetValidSnapshotBlockerDestinationsForDecisionPreview(mover))
                    least = Mathf.Min(least, board.SnapshotAfter(shooter, piece, hex));
            // Between equal moves, the one closest to the line.
            return -least - .0001f * AwayFromShot(board, action.targetHex ?? piece.hex);
        }
        return shooter == null ? null : Best(open, Left);
    }

    // ---- Care and courage ----

    /// <summary>0 while the team builds up, 1 from the edge of the opposing box on.</summary>
    private static float Forward(TacticalBoard board, HexCell hex) => Mathf.Clamp01((hex.coordinates.x * board.direction - 2f) / 8f);

    /// <summary>
    /// What having the ball here loses to the tackles that may follow before the team acts again. The team keeps the ball
    /// while it builds up and takes more risks near the opposing goal. Who has a good snapshot from here does not have to
    /// wait for the tackles.
    /// </summary>
    private float RiskOf(TacticalBoard board, PlayerToken player, HexCell hex) => RiskOf(board, player, hex, board.Tackled(player, hex));

    /// <summary>Who loses the ball loses all that it was worth, everywhere on the pitch. Only what the opponents gain from it counts less further forward.</summary>
    private float RiskOf(TacticalBoard board, PlayerToken player, HexCell hex, float tackled)
    {
        float care = Care(board, hex);
        // What a place is worth already has the tackles in it that are usual there. In 30 matches a movement phase lost the
        // ball in the own half once in twenty, and beyond halfway three times in ten. Half of that is counted here, so that a free player still comes first.
        const float usual = .15f;
        tackled = Mathf.Max(0f, tackled - usual * Mathf.InverseLerp(-6f, 6f, hex.coordinates.x * board.direction));
        return (1f - Mathf.Clamp01(board.Snapshot(player, hex) * tactics[Tactic.SnapshotWill] / .12f)) * tackled
            * (Mathf.Max(1f, care) * board.Worth(player, hex)
                + tactics[Tactic.LossFear] * Mathf.Max(care * SteadyLossPrice(hex.coordinates.x * board.direction), LossPrice(board, hex)));
    }

    /// <summary>How far the player on the ball can still run after the next step.</summary>
    private static int StepsAfter(PlayerToken player)
    {
        var movement = MatchManager.Instance.movementPhaseManager;
        if (!movement.isMovementPhaseAttack && !movement.isMovementPhase2f2) return 0;
        return Mathf.Max(0, (movement.isDribblerRunning ? movement.remainingDribblerPace : movement.isMovementPhase2f2 ? 2 : player.pace) - 1);
    }

    /// <summary>
    /// What the tackles cost a player who steps here and can still run on. One step rarely gets out of a tackler's reach, but the
    /// whole run may, so the best place that is left counts, with what the way back gives up and the defenders next to it.
    /// </summary>
    private float RiskAhead(TacticalBoard board, PlayerToken player, HexCell to, int steps)
    {
        float least = RiskOf(board, player, to);
        if (least <= 0f || steps <= 0) return least;
        float here = board.Worth(player, to), care = Mathf.Max(1f, Care(board, to));
        foreach (var hex in HexGridUtils.GetReachableHexes(MatchManager.Instance.hexGrid, to, steps).reachableHexes)
        {
            if (hex == to || hex.isInGoal != 0) continue;
            float cost = care * Mathf.Max(0f, here - board.Worth(player, hex));
            if (cost >= least) continue;
            cost += board.DribbleDanger(hex) * tactics[Tactic.LossFear] * (LossPrice(board, hex) + here * .5f);
            if (cost < least) least = Mathf.Min(least, cost + RiskOf(board, player, hex));
        }
        return least;
    }

    /// <summary>
    /// The chance that a receiver loses the ball to a tackle. The attack moves before the defence, so the receiver first runs
    /// with the steps that are left to where fewer can follow. A place further back is worth less, so running away has its price.
    /// </summary>
    private float TackledAfterARun(TacticalBoard board, PlayerToken player, HexCell hex, int steps)
    {
        // Running away is counted here, so a tackler further away is not taken more lightly than a close one.
        float kept = 1f - board.TackledWhereTheyStand(player, hex);
        if (kept >= 1f || steps <= 0) return 1f - kept;
        float here = board.Worth(player, hex);
        foreach (var to in HexGrid.GetHexesInRange(MatchManager.Instance.hexGrid, hex, steps))
        {
            if (to == null || to == hex || to.isOutOfBounds || to.isInGoal != 0 || to.isAttackOccupied || to.isDefenseOccupied) continue;
            float left = Mathf.Min(1f, board.Worth(player, to) / here);
            if (left <= kept) continue;
            kept = Mathf.Max(kept, left * (1f - board.TackledWhereTheyStand(player, to)) * (1f - .5f * board.DribbleDanger(to)));
        }
        return 1f - kept;
    }

    /// <summary>How much more than its plain worth the ball counts here: a lot in the build-up, little near the opposing goal.</summary>
    private float Care(TacticalBoard board, HexCell hex) => tactics[Tactic.BallSafety] * Mathf.Lerp(2.5f, .5f, tactics[Tactic.Boldness] * Forward(board, hex))
        * Mathf.Max(.15f, 1.2f - .9f * tactics[Tactic.Boldness] * Forward(board, hex));

    /// <summary>A free step into the reach of an opponent gives that opponent a steal. Staying gives nobody one, and the beaten player gets none.</summary>
    private float StolenAfterStep(TacticalBoard board, TacticalBoard.Piece piece, HexCell hex, PlayerToken beaten)
    {
        if (hex == piece.hex) return 0f;
        float kept = 1f;
        foreach (var other in piece.attacks ? board.defenders : board.attackers)
            if (other.token != beaten && TacticalBoard.Distance(other.hex, hex) == 1)
                kept *= 1f - other.steal;
        return (1f - kept) * (board.Worth(piece.token, hex) + tactics[Tactic.LossFear] * LossPrice(board, hex));
    }

    /// <summary>
    /// What the winner of a duel can do next from this hex: the best pass from there, or going on with the ball. Whoever has just
    /// won the ball plays or runs before anybody can tackle. A dribbler who got past a tackler may meet the next one first.
    /// </summary>
    private float NextFrom(TacticalBoard board, TacticalBoard.Piece winner, HexCell hex, bool justWon)
    {
        var there = board.AfterFreeStep(hex);
        float tackled = justWon ? TackledAfterARun(there, winner.token, hex, winner.token.pace)
            : IsTed ? there.TackledWhereTheyStand(winner.token, hex, HasMoved) : there.Tackled(winner.token, hex);
        float goesOn = ThrowValue(there, hex, winner.token, tackled), pass = 0f;
        if (IsTed && justWon) goesOn = Mathf.Max(goesOn, RunValue(there, winner.token));
        foreach (var mate in there.attackers)
            if (mate != there.holder && (!mate.keeper || IsTed) && !mate.offside && TacticalBoard.Distance(hex, mate.hex) <= TacticalBoard.GroundRange)
                pass = Mathf.Max(pass, PassValue(there, mate.hex, mate.token));
        return Mathf.Max(goesOn, justWon ? pass : pass * (1f - tackled)) + .1f * goesOn;
    }

    /// <summary>What a team that has the ball now gives up with a long ball that does not arrive.</summary>
    private float GivenAway(TacticalBoard board)
    {
        if (board.holder == null) return 0f;
        // Trapped in front of the own goal, a ball played far away is no longer thrown away: the next tackle there costs more.
        const float sureTrap = .2f;
        float tackled = board.Tackled(board.holder.token, board.ballHex);
        float trapped = Mathf.InverseLerp(-6f, -11f, board.ballHex.coordinates.x * board.direction) * Mathf.Clamp01(tackled / sureTrap);
        float care = Care(board, board.ballHex);
        // Nobody gives away a ball that is about to be lost there anyway.
        return (IsTed ? 1f - trapped * tackled : 1f) * tactics[Tactic.KeepBall] * Mathf.Lerp(care, Mathf.Min(1f, care), trapped) * board.Worth(board.holder.token, board.ballHex);
    }

    /// <summary>
    /// What this player can make of the ball near the opposing goal: a good dribbler gets past defenders, and more easily
    /// past weak tacklers. So the ball goes to the best dribbler, on the side where the best tacklers are not.
    /// </summary>
    private float TakeOn(TacticalBoard board, PlayerToken player, HexCell hex)
    {
        float forward = Forward(board, hex);
        return forward <= 0f || player.IsGoalKeeper ? 0f
            : .05f * tactics[Tactic.Boldness] * forward * (1f - board.TackleRisk(player, hex)) * (.4f + .1f * player.dribbling);
    }

    private bool WantsTackle(MatchManager match, TacticalBoard board, PlayerToken tackler)
    {
        float gain = TackleGain(match, board, tackler, tackler.GetCurrentHex(), out float wins);
        Reason = $"{tackler.playerName} on {board.holder.token.playerName}, wins {wins * 100f:0}%, worth {gain:+0.00;-0.00} against standing off";
        return gain >= 0f;
    }

    /// <summary>Why the last choice was made, for the replay. Null when there is nothing to explain.</summary>
    public string Reason { get; private set; }

    // ---- What else was considered, for a person who follows the match ----

    /// <summary>Keep what else was looked at for <see cref="Weighed"/>. It costs time, so league matches do without it.</summary>
    public bool explains;
    /// <summary>
    /// The last choice next to the best ones that were not taken, each with the CPU's own score. Null when the choice was
    /// not made by comparing.
    /// </summary>
    public string Weighed { get; private set; }

    private readonly List<(RoomActionCandidate action, Move move, float value)> considered = new();

    private void Consider(RoomActionCandidate action, Move move, float value) => considered.Add((action, move, value));

    private string Compare(MatchManager match, bool home, RoomActionCandidate chosen)
    {
        const int shown = 4;
        if (chosen.isForfeit && considered.Count > 0)
        {
            var top = considered[0];
            foreach (var other in considered) if (other.value > top.value) top = other;
            return $"nothing else gains enough. The best was {Describe(match, top.action, top.move, Forward())} {Score(top.value)}";
        }
        int taken = considered.FindIndex(x => x.action != null ? ReferenceEquals(x.action, chosen) : x.move.token == Player(chosen));
        if (taken < 0 || considered.Count < 2) return null;
        var first = considered[taken];
        considered.RemoveAt(taken);
        int count = considered.Count + 1;
        considered.Sort((a, b) => b.value.CompareTo(a.value));
        int forward = Forward();
        int Forward() => (home ? match.homeTeamDirection : match.awayTeamDirection) == MatchManager.TeamAttackingDirection.LeftToRight ? 1 : -1;
        string Score(float value) => (value * 100f).ToString("+0.0;-0.0", System.Globalization.CultureInfo.InvariantCulture);
        var others = new List<string>();
        foreach (var other in considered)
        {
            string line = $"{Describe(match, other.action, other.move, forward)} {Score(other.value)}";
            if (!others.Contains(line)) others.Add(line);
            if (others.Count == shown - 1) break;
        }
        return $"{Describe(match, first.action, first.move, forward)} {Score(first.value)}, best of {count}. Then: {string.Join("; ", others)}";
    }

    private static string Describe(MatchManager match, RoomActionCandidate action, Move move, int forward)
    {
        string Way(HexCell from, HexCell to)
        {
            int along = (to.coordinates.x - from.coordinates.x) * forward, far = TacticalBoard.Distance(from, to);
            return $"{far} {(far == 1 ? "hex" : "hexes")} {(Mathf.Abs(along) * 2 < far ? "across" : along > 0 ? "forward" : "back")}";
        }
        if (action == null) return move.target == null ? $"{move.token.playerName} to the duel" : $"{move.token.playerName} {Way(move.token.GetCurrentHex(), move.target)}";
        if (action.step == RoomDecisionStep.ChooseActionType || action.targetHex == null && Player(action) == null
            || Ball(action.actionType) && (Target(action) == null || match.ball.GetCurrentHex() == null))
            return System.Text.RegularExpressions.Regex.Replace(action.actionType.ToString(), "(?<!^)([A-Z])", " $1").ToLowerInvariant();
        var target = Target(action);
        var there = target != null ? target.GetOccupyingToken() : null;
        if (Ball(action.actionType)) return there != null ? "to " + there.playerName : "into space, " + Way(match.ball.GetCurrentHex(), target);
        if (action.targetHex != null && action.actor != null) return $"{action.actor.playerName} {Way(action.actor.GetCurrentHex(), action.targetHex)}";
        return Player(action) != null ? Player(action).playerName : $"hex {action.targetHex.coordinates.x}, {action.targetHex.coordinates.z}";
    }

    /// <summary>A dive can hold the ball, but a foul there is a penalty. If the keeper waits, the next step asks again.</summary>
    private bool WantsDive(MatchManager match, TacticalBoard board)
    {
        if (board.holder == null || board.defendingKeeper == null) return true;
        const float penaltyGoal = .75f, laterChance = .05f;
        var keeper = board.defendingKeeper.token;
        int reach = match.movementPhaseManager?.goalKeeperManager != null ? match.movementPhaseManager.goalKeeperManager.CalculateGoalkeeperWallPenalty(keeper, board.ballHex) : 0;
        var duel = ExpectedStatsCalculator.CalculateGroundDuelExpectationWithDefenderSkill(board.holder.token, keeper, keeper.saving, reach);
        float chance = board.OpenShot(board.holder.token, board.ballHex) + laterChance;
        float strict = Mathf.Clamp01((7 - match.refereeLeniency) / 6f);
        float cards = CardPrice(match, board, board.defendingKeeper, keeper.isBooked ? strict : 0f, keeper.isBooked ? 0f : strict);
        return (duel.defenderWinProbability + .5f * duel.tieProbability) * chance * tactics[Tactic.DiveWill]
            >= duel.defenderFoulProbability * (Mathf.Max(0f, penaltyGoal - chance) + cards);
    }

    /// <summary>The player on the ball has no free hex to step to. Only a nutmeg or a pass gets the ball out.</summary>
    private static bool Enclosed(TacticalBoard board)
    {
        if (board.holder == null) return false;
        foreach (var hex in board.ballHex.GetNeighbors(MatchManager.Instance.hexGrid))
            if (hex != null && !hex.isOutOfBounds && hex.GetOccupyingToken() == null) return false;
        return true;
    }

    /// <summary>
    /// What a tackle from this hex is worth to the defending team, compared with only standing there.
    /// Standing there blocks passes and crowds the player on the ball, and may steal the ball if that player runs on.
    /// Winning the ball starts an attack from that place. Losing the duel lets the player past a stunned tackler.
    /// </summary>
    private float TackleGain(MatchManager match, TacticalBoard board, PlayerToken tackler, HexCell from)
        => TackleGain(match, board, tackler, from, out _);

    private float TackleGain(MatchManager match, TacticalBoard board, PlayerToken tackler, HexCell from, out float wins)
    {
        wins = 0f;
        var piece = board.Find(tackler);
        if (piece == null || board.holder == null) return 0f;
        var holder = board.holder.token;
        bool fromBehind = board.ballHex.IsDangerousTacklingPosition(
            holder.isHomeTeam ? match.homeTeamDirection : match.awayTeamDirection, from);
        // Outside the own penalty box the goalkeeper can only use the feet, and that counts as tackling 0.
        bool hands = GoalKeeperManager.IsOwnPenaltyHex(tackler, board.ballHex);
        var duel = ExpectedStatsCalculator.CalculateGroundDuelExpectationWithDefenderSkill(holder, tackler,
            !tackler.IsGoalKeeper ? tackler.tackling : hands ? tackler.saving : 0, 0, fromBehind ? 2 : 1);

        wins = duel.defenderWinProbability;

        const float runsOn = .3f, penaltyGoal = .75f;
        float now = board.Value(piece, from);
        float won = board.AfterTackle(piece, from, true).ValueAfterFreeStep(board.ballHex, match.hexGrid);
        float lost = -board.AfterTackle(piece, from, false).ValueAfterFreeStep(from, match.hexGrid);
        float stay = -now + runsOn * piece.steal * (won + now);

        float strict = Mathf.Clamp01((7 - match.refereeLeniency) / 6f);
        float sentOff = tackler.isBooked ? (fromBehind ? 1f : strict) : fromBehind ? strict : 0f;
        float booked = tackler.isBooked ? 0f : fromBehind ? 1f - strict : strict;
        bool penalty = board.ballHex.isInPenaltyBox != 0 && board.ballHex.coordinates.x * board.direction > 0;
        float foul = -Mathf.Max(now + .04f, penalty ? penaltyGoal : 0f) - CardPrice(match, board, piece, sentOff, booked);

        float gain = tactics[Tactic.TackleWill] * duel.defenderWinProbability * (won - stay)
            + duel.attackerWinProbability * (lost - stay)
            + duel.tieProbability * (.5f * (won + lost) - stay)
            + duel.defenderFoulProbability * (foul - stay);
        if (IsTed && fromBehind) gain -= ClearlyBetterFromBehind * MatchLeft(match);
        // The owner's rules: whoever builds up near their own penalty box is always tackled by a forward in reach, even with
        // the odds against it. The prize is the ball next to the opposing goal. A team that is behind near the end tackles
        // with everybody, except in front of its own goal. Everyone else weighs the odds.
        const int finalThird = 8;
        int upField = board.ballHex.coordinates.x * board.direction;
        bool always = upField <= -finalThird && IsForward(board, piece) || chasing && !piece.keeper && upField < finalThird;
        return always ? Mathf.Max(gain, .1f * Mathf.Max(0f, won - stay)) : gain;
    }

    /// <summary>7, 9, 10 and 11. A substitute has another number, and counts while among the four furthest forward.</summary>
    private static bool IsForward(TacticalBoard board, TacticalBoard.Piece piece)
    {
        int number = piece.token.jerseyNumber;
        if (number <= 11) return IsForwardNumber(number);
        if (piece.keeper) return false;
        float Forward(TacticalBoard.Piece other) => -board.direction * other.token.GetCurrentHex().coordinates.x;
        int ahead = 0;
        foreach (var other in piece.attacks ? board.attackers : board.defenders)
            if (!other.keeper && other != piece && Forward(other) > Forward(piece)) ahead++;
        return ahead < 4;
    }

    public static bool IsForwardNumber(int number) => number is 7 or 9 or 10 or 11;

    /// <summary>
    /// What the cards of a foul cost, in goals. Cards hardly matter for an ordinary player. They do for a player who is
    /// much better than the rest of the team, and less and less towards the end of the match.
    /// </summary>
    private float CardPrice(MatchManager match, TacticalBoard board, TacticalBoard.Piece player, float sentOff, float booked)
        => tactics[Tactic.CardFear] * MatchLeft(match) * ((IsTed ? OneManLess : .05f) + 2f * Importance(board, player)) * sentOff
            + tactics[Tactic.CardFear] * MatchLeft(match) * (.05f + 2f * Importance(board, player)) * .15f * booked;

    /// <summary>0 for a player no better than the team's average, 1 for one who stands out. A goalkeeper always counts.</summary>
    private static float Importance(TacticalBoard board, TacticalBoard.Piece player)
    {
        if (player.keeper) return 1f;
        float Skill(PlayerToken token) => token.pace + token.dribbling + token.tackling + token.shooting + token.heading + token.highPass;
        float sum = 0f, squares = 0f;
        int count = 0;
        foreach (var piece in player.attacks ? board.attackers : board.defenders)
        {
            if (piece.keeper) continue;
            float skill = Skill(piece.token);
            sum += skill; squares += skill * skill; count++;
        }
        float average = sum / count, spread = Mathf.Sqrt(Mathf.Max(0f, squares / count - average * average));
        // Half a spread above the average is still ordinary.
        return spread < .5f ? 0f : Mathf.Clamp01((Skill(player.token) - average) / spread - .5f);
    }

    /// <summary>The part of the match still to play. A player sent off early is missed for longer.</summary>
    private static float MatchLeft(MatchManager match)
    {
        var settings = match.gameData?.gameSettings;
        if (settings == null || settings.halfDuration <= 0 || settings.numberOfHalfs <= 0) return 1f;
        double halves = match.CurrentHalf - 1 + match.OnlineRegulationSeconds / (settings.halfDuration * 60.0);
        return Mathf.Clamp((float)(1.0 - halves / settings.numberOfHalfs), .05f, 1f);
    }

    private static TacticalBoard.Piece PieceOf(TacticalBoard board, List<RoomActionCandidate> open)
    {
        foreach (var action in open) if (action.actor != null) return board.Find(action.actor);
        return null;
    }

    /// <summary>After a foul in the opposing half: a free kick lets the defence get in order. Out of reach of the tacklers it is better to go on.</summary>
    private static bool PlaysOn(MatchManager match, TacticalBoard board)
    {
        const float risky = .4f;
        if (board.holder == null || board.ballHex.coordinates.x * board.direction <= 0) return false;
        // Only a defender who can still move in this phase can run up and tackle.
        var movement = match.movementPhaseManager;
        bool CannotMove(PlayerToken token) => movement.isActivated && (movement.movedTokens.Contains(token) || movement.stunnedTokens.Contains(token));
        if (board.TackleRisk(board.holder.token, board.ballHex, CannotMove) < risky) return true;
        // The fouled player has a free step first.
        foreach (var hex in board.ballHex.GetNeighbors(match.hexGrid))
            if (hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && !hex.isAttackOccupied && !hex.isDefenseOccupied
                && hex.coordinates.x * board.direction > 0 && board.TackleRisk(board.holder.token, hex, CannotMove) < risky) return true;
        return false;
    }

    private static float AwayFromShot(TacticalBoard board, HexCell hex)
    {
        var (x, z) = TacticalBoard.Plane(hex);
        var (bx, bz) = TacticalBoard.Plane(board.ballHex);
        float gx = 18.5f * .8660254f * board.direction, dx = gx - bx, dz = -bz;
        float along = Mathf.Clamp01(((x - bx) * dx + (z - bz) * dz) / Mathf.Max(.01f, dx * dx + dz * dz));
        float ax = x - bx - along * dx, az = z - bz - along * dz;
        return Mathf.Sqrt(ax * ax + az * az);
    }

    private static float ShotChance(MatchManager match, TacticalBoard board, string kind)
    {
        var shooter = board.holder?.token != null ? board.holder.token : match.LastTokenToTouchTheBallOnPurpose;
        if (shooter == null || !board.ballHex.CanShootFrom || board.ballHex.coordinates.x * board.direction <= 0) return 0f;
        return match.shotManager.TryCalculateBestExpectedGoalsPreview(shooter, board.ballHex, kind,
            out float chance, out _, out _, out _) ? Mathf.Max(0f, chance) : 0f;
    }

    // ---- Which kind of action ----

    private RoomActionCandidate Kind(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open)
    {
        bool any = false;
        foreach (var action in open) any |= action.step == RoomDecisionStep.ChooseActionType && !string.IsNullOrEmpty(action.key)
            && !opened.Contains(action.actionType);
        if (!any) return null;
        bool restart = match.currentState == MatchManager.GameState.FreeKickExecution;
        return Best(open, action =>
        {
            if (action.step == RoomDecisionStep.ChooseActionType && opened.Contains(action.actionType)) return null;
            if (action.step != RoomDecisionStep.ChooseActionType && !(action.step == RoomDecisionStep.Confirm && !string.IsNullOrEmpty(action.key))) return null;
            switch (action.actionType)
            {
                case RoomActionType.Shot:
                    if (action.step == RoomDecisionStep.Confirm) return 10f;
                    float shot = tactics[Tactic.ShotUrge] * ShotChance(match, board, restart ? "freeKick" : "fullPower");
                    return IsTed && IsTheLastAction(match) && shot > 0f ? 5f + shot : shot;
                case RoomActionType.StartMovement:
                    if (IsTed && ThrowIn is { isWaitingForOptionalMovementDecision: true }) return 0f;
                    // The longer the team only moves, the better the defence is placed.
                    // In the end any kick is better than another phase in which nobody gets anywhere.
                    float moving = MoveValue(board);
                    if (IsCarletto && board.possession && ShotChance(match, board, "fullPower") is var full && full > 0f && ShootsRatherThanRuns(board, full)
                        && open.Exists(other => other.actionType == RoomActionType.Shot)) moving = Mathf.Min(moving, .9f * full);
                    return tactics[Tactic.MoveUrge] * moving * (moving > 0f ? Mathf.Pow(Tiring, movesInARow) : 1f) - .01f * Mathf.Max(0, movesInARow - 4);
                case RoomActionType.GroundPass:
                    // After a loose ball the rules only allow a short one.
                    int range = IsTed && match.groundBallManager != null ? Mathf.Min(TacticalBoard.GroundRange, match.groundBallManager.imposedDistance) : TacticalBoard.GroundRange;
                    return tactics[Tactic.PassUrge] * BestPass(board, range, 1f);
                case RoomActionType.FirstTimePass:
                    return tactics[Tactic.FirstTimeUrge] * (IsTed ? BestFirstTimePass(board) : BestPass(board, TacticalBoard.FirstTimeRange, 1f));
                case RoomActionType.HighPass:
                    float cross = tactics[Tactic.HighPassUrge] * BestCross(board, TacticalBoard.HighRange, 8);
                    if (restart && DangerousFreeKick(match, board))
                        foreach (var (landing, _) in HeadersOnTheRun(match, board, board.holder?.token))
                            cross = Mathf.Max(cross, tactics[Tactic.HighPassUrge] * CrossValue(board, landing, null, 8));
                    return IsTed && cross > 0f && match.freeKickManager?.isCornerKick == true ? cross * HeaderFirst : cross;
                case RoomActionType.LongBall:
                    return tactics[Tactic.LongBallUrge] * BestLongBall(match, board);
                case RoomActionType.GoalkeeperKick:
                    return tactics[Tactic.HighPassUrge] * .8f * BestCross(board, 40, 8) + .01f;
                case RoomActionType.QuickThrow:
                    return tactics[Tactic.PassUrge] * BestPass(board, TacticalBoard.GroundRange, 1f) - .02f;
                case RoomActionType.ThrowIn:
                    return IsTed && !SomebodyToThrowTo(match, board) ? -1f : 1f;
                case RoomActionType.FinalThird:
                    return .02f;
                case RoomActionType.FreeKick:
                    return action.isForfeit ? -1f : 0f;
                case RoomActionType.ContinueWithoutShot:
                    return .1f;
                default:
                    return action.isForfeit ? -1f : 0f;
            }
        });
    }

    /// <summary>What carrying the ball and moving the team can bring from here.</summary>
    private float MoveValue(TacticalBoard board)
    {
        if (!board.possession) return 5f;
        var player = board.holder.token;
        float stay = board.Worth(player, board.ballHex) * board.RoomAround(board.ballHex);
        // The goalkeeper does not run with the ball, but can be tackled like everybody else, and in front of the goal.
        if (player.IsGoalKeeper) return stay - RiskOf(board, player, board.ballHex);
        stay += TakeOn(board, player, board.ballHex) + NextIfKept(board, player, board.ballHex, board.Tackled(player, board.ballHex)) - RiskOf(board, player, board.ballHex);
        float best = stay;
        foreach (var hex in Reach(board, player, player.pace))
        {
            int steps = TacticalBoard.Distance(board.ballHex, hex);
            if (steps == 0) continue;
            // Defenders answer afterwards, and every step near one can lose the ball.
            float value = board.Worth(player, hex) * board.RoomAround(hex) * (1f - .5f * board.DribbleDanger(hex)) * tactics[Tactic.DribbleUrge]
                + TakeOn(board, player, hex) + NextIfKept(board, player, hex, board.Tackled(player, hex)) - RiskOf(board, player, hex);
            if (value > best) best = value;
        }
        // A dribble into the box can end with a snapshot before anybody tackles.
        float move = .5f * (stay + best) + .01f, snapshot = .7f * SnapshotAhead(MatchManager.Instance, board, board.ballHex, player.pace);
        // Without a snapshot ahead a movement phase can cost more than it brings, and then a clearance is better.
        return snapshot > 0f ? Mathf.Max(move, snapshot) : move;
    }

    /// <summary>What the team can do next once this player has the ball here.</summary>
    private float Next(TacticalBoard board, PlayerToken player, HexCell hex) => tactics[Tactic.Planning] * board.PlanFrom(player, hex);

    /// <summary>What comes next needs the ball. The defenders move and tackle first, unless this player can shoot at once.</summary>
    private float NextIfKept(TacticalBoard board, PlayerToken player, HexCell hex, float tackled)
        => Next(board, player, hex) * (board.OpenShot(player, hex) >= ShootsAtOnce ? 1f : 1f - tackled);

    private const float ShootsAtOnce = .1f;

    /// <summary>
    /// A pass counts for the whole attack: the chance that it arrives, times the chance that the receiver keeps the ball, times
    /// what can follow from there. A risky pass is right when a great chance is behind it.
    /// </summary>
    private float PassValue(TacticalBoard board, HexCell target, PlayerToken receiver)
    {
        float through = board.PassChance(target);
        if (through <= 0f) return -2f;
        float worth;
        PlayerToken gets = receiver;
        int stepsLeft = receiver == null ? 0 : receiver.pace;
        if (receiver != null) worth = board.Worth(receiver, target) * board.RoomAround(target);
        else
        {
            // A pass into space needs a team-mate who gets there first.
            TacticalBoard.Piece runner = null;
            int run = int.MaxValue, chase = int.MaxValue, nearest = 50;
            foreach (var piece in board.attackers)
            {
                if (piece.keeper && !(IsTed && board.GoalkeeperMayFetch(target)) || piece == board.holder || piece.offside) continue;
                int distance = TacticalBoard.Distance(piece.hex, target);
                nearest = Mathf.Min(nearest, distance);
                if (distance <= piece.token.pace && distance < run) { run = distance; runner = piece; }
            }
            // The goalkeeper takes a free step when the ball comes into the box.
            bool intoTheBox = target.isInPenaltyBox == board.direction && board.ballHex.isInPenaltyBox != board.direction;
            foreach (var piece in board.defenders) chase = Mathf.Min(chase, TacticalBoard.Distance(piece.hex, target) - (piece.keeper && intoTheBox ? 1 : 0));
            // If the ball must be played and nobody gets there, it goes towards a team-mate.
            if (runner == null || chase <= 1) return -1f - .01f * nearest;
            // The player on the ball gets there just as soon, and takes the ball along instead of fetching it.
            if (board.holder != null && TacticalBoard.Distance(board.holder.hex, target) <= run && board.holder.token.pace > 0
                && MatchManager.Instance.groundBallManager?.isKickoffPass != true && !ThrowsNow(MatchManager.Instance, board)) return -1f - .01f * nearest;
            if (runner.keeper && !GetsClear(board, runner.token, target, runner.token.pace - run)) return -1f - .01f * nearest;
            worth = board.Worth(runner.token, target) * board.RoomAround(target) * .85f;
            gets = runner.token;
            stepsLeft = gets.pace - run;
        }
        float tackled = TackledAfterARun(board, gets, target, stepsLeft);
        // Whoever has to fetch the ball first only gets a shot after the run inside the box.
        bool fetches = IsCarletto && receiver == null && target.isInPenaltyBox == 0;
        worth += TakeOn(board, gets, target) + (fetches ? Next(board, gets, target) * (1f - tackled) : NextIfKept(board, gets, target, tackled));
        // Of two hexes in the box that are as good the nearer one: the goalkeeper has a free step when the ball comes in.
        const float eachStepInTheBox = .005f;
        if (IsTed && receiver == null && target.isInPenaltyBox == board.direction) worth -= eachStepInTheBox * (gets.pace - stepsLeft);
        // Who can shoot at once does not wait for the tackle. Everybody else has to get through a Movement Phase first.
        // After a kick-off nothing is won yet, so the ball goes to somebody out of reach and the team builds up from there.
        if (fetches || board.OpenShot(gets, target) < ShootsAtOnce)
            worth -= RiskOf(board, gets, target, tackled) * (MatchManager.Instance.groundBallManager?.isKickoffPass == true ? 6f : 1f);
        return through * worth - (1f - through) * tactics[Tactic.LossFear] * LossPrice(board, board.CutOutAt(target));
    }

    /// <summary>
    /// What the opponents make of a ball that is lost here, in goals. Of 599 balls lost to a tackle or a cut-out pass, nine in ten
    /// in front of the own box became a shot in the next two and a half minutes, six in ten at the edge of the own third, one in six
    /// just short of halfway and almost none beyond it. Three shots in ten were goals.
    /// </summary>
    private float LossPrice(TacticalBoard board, HexCell where)
    {
        int forward = where.coordinates.x * board.direction;
        if (IsTed) return CounterAttackPrice(forward, board.FreeRunners(where));
        for (int k = 1; k < BecameGoals.Length; k++)
        {
            var (near, more) = BecameGoals[k - 1];
            var (far, less) = BecameGoals[k];
            if (forward <= far) return Mathf.Max(SteadyLossPrice(forward), Mathf.Lerp(more, less, Mathf.InverseLerp(near, far, forward)));
        }
        return SteadyLossPrice(forward);
    }

    private static readonly (int forward, float goals)[] BecameGoals = { (-15, .26f), (-10, .22f), (-7, .17f), (-4, .12f), (-1, .05f) };

    /// <summary>The gentle price that care in the build-up multiplies. Near the opposing goal a loss hardly costs more than the attack.</summary>
    private static float SteadyLossPrice(int forward)
        => forward <= 0 ? .055f - .05f * Mathf.Max(-18, forward) / 36f : Mathf.Lerp(.055f, .012f, forward / 12f);

    /// <summary>
    /// A pass that costs more than it brings counts with its cost, so that a clearance can be better. With nobody to play to it costs this
    /// much: more than most movement phases, but after many of them in a row the ball is played all the same.
    /// </summary>
    private const float NobodyToPlayTo = -.1f;

    private float BestPass(TacticalBoard board, int range, float scale)
    {
        float best = NobodyToPlayTo;
        foreach (var piece in board.attackers)
        {
            if (piece == board.holder || piece.offside || piece.keeper && !IsTed) continue;
            if (TacticalBoard.Distance(board.ballHex, piece.hex) > range) continue;
            best = Mathf.Max(best, PassValue(board, piece.hex, piece.token));
        }
        if (IsTed) best = Mathf.Max(best, Mathf.Max(BackPassToRunOnTo(board, range), PassToShootFrom(board, range)));
        return best * scale;
    }

    private float CrossValue(TacticalBoard board, HexCell target, PlayerToken receiver, int needed)
    {
        var passer = board.holder?.token;
        float accurate = passer == null ? .5f : ExpectedStatsCalculator.CalculateAttributeCheckSuccessProbability(passer.highPass, 0, needed);
        TacticalBoard.Piece winner = null;
        int run = int.MaxValue;
        foreach (var piece in board.attackers)
        {
            if (piece.keeper || piece == board.holder || piece.offside) continue;
            int distance = piece.token == receiver ? 0 : TacticalBoard.Distance(piece.hex, target);
            if (distance <= 3 && distance < run) { run = distance; winner = piece; }
        }
        if (winner == null) return -.05f;
        if (IsTed && target.CanHeadFrom && target.coordinates.x * board.direction > 0) return HeaderAtGoal(board, target, receiver, accurate);
        // Everybody within two hexes jumps. While the ball is in the air one more defender runs three hexes to it.
        const int jumps = 2, runs = 3;
        float win = 1f, runner = 0f;
        foreach (var piece in board.defenders)
        {
            int distance = TacticalBoard.Distance(piece.hex, target);
            if (distance > jumps + runs) continue;
            float strength = Mathf.Clamp(.5f + .06f * ((piece.keeper ? piece.token.aerial : piece.token.heading) - winner.token.heading), .15f, .85f);
            if (distance <= jumps) win *= 1f - strength;
            else runner = Mathf.Max(runner, strength);
        }
        win = Mathf.Max(.15f, win * (1f - runner));
        float worth = board.Worth(winner.token, target) + Next(board, winner.token, target);
        if (target.CanHeadFrom && target.coordinates.x * board.direction > 0) worth += .12f * tactics[Tactic.ShotThreat] * winner.token.heading / 5f;
        else
        {
            // A header that cannot go at goal needs somebody free to go to. Bringing the ball down between defenders seldom works.
            const int headed = 6;
            const float alone = .3f;
            float next = alone * worth;
            foreach (var mate in board.attackers)
                if (!mate.keeper && mate != winner && TacticalBoard.Distance(mate.hex, target) is > 0 and <= headed)
                    next = Mathf.Max(next, (mate.worth + Next(board, mate.token, mate.hex)) * board.RoomAround(mate.hex));
            if (IsCarletto && MatchManager.Instance.freeKickManager?.isActivated == true) next = Mathf.Max(next, HeadedIntoSpace(board, winner, target));
            worth = Mathf.Min(worth, next);
        }
        return accurate * win * worth - (1f - accurate * win) * (tactics[Tactic.LossFear] * .5f * LossPrice(board, target) + GivenAway(board));
    }

    private float BestCross(TacticalBoard board, int range, int needed)
    {
        float best = NobodyToPlayTo;
        foreach (var piece in board.attackers)
        {
            if (piece == board.holder || piece.offside || piece.keeper) continue;
            int distance = TacticalBoard.Distance(board.ballHex, piece.hex);
            if (distance > range || distance < 4) continue;
            best = Mathf.Max(best, CrossValue(board, piece.hex, piece.token, needed));
        }
        return best;
    }

    // ---- Where the ball goes ----

    private RoomActionCandidate PassTarget(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open)
    {
        foreach (var action in open)
            if (action.step == RoomDecisionStep.Confirm && Target(action) != null) return action;
        bool any = false;
        foreach (var action in open) any |= action.step == RoomDecisionStep.ChooseTarget && Ball(action.actionType);
        if (!any) return null;
        // At a throw-in keeping the ball comes first.
        const float keepsIt = .2f;
        bool throws = ThrowsNow(match, board);
        return Best(open, action =>
        {
            var target = Target(action);
            if (action.step != RoomDecisionStep.ChooseTarget || target == null || !Ball(action.actionType)) return null;
            var receiver = target.GetOccupyingToken();
            return action.actionType switch
            {
                RoomActionType.HighPass or RoomActionType.GoalkeeperKick => CrossValue(board, target, receiver, 8),
                RoomActionType.LongBall => LongBallValue(board, target),
                RoomActionType.ThrowIn => receiver == null ? -1f : ThrowValue(board, target, receiver, TackledAfterARun(board, receiver, target, receiver.pace)),
                RoomActionType.FirstTimePass when IsTed => FirstTimeValue(board, target, receiver),
                _ => PassValue(board, target, receiver) + (throws ? keepsIt * SafeThrow(board, target) : 0f)
            };
        });
    }

    private float ThrowValue(TacticalBoard board, HexCell target, PlayerToken receiver, float tackled)
        => board.Worth(receiver, target) * board.RoomAround(target) + TakeOn(board, receiver, target)
            + NextIfKept(board, receiver, target, tackled) - RiskOf(board, receiver, target, tackled);

    private static bool Ball(RoomActionType type) => type is RoomActionType.GroundPass or RoomActionType.FirstTimePass
        or RoomActionType.QuickThrow or RoomActionType.HighPass or RoomActionType.GoalkeeperKick or RoomActionType.LongBall
        or RoomActionType.ThrowIn;

    /// <summary>A long ball falls into space, so it goes where a team-mate arrives before the defenders.</summary>
    private float LongBallValue(TacticalBoard board, HexCell target)
    {
        int run = 99, chase = 99;
        PlayerToken runner = null;
        foreach (var piece in board.attackers)
        {
            if (piece.keeper || piece == board.holder || piece.offside) continue;
            int distance = TacticalBoard.Distance(piece.hex, target);
            if (distance < run) { run = distance; runner = piece.token; }
        }
        foreach (var piece in board.defenders) chase = Mathf.Min(chase, TacticalBoard.Distance(piece.hex, target));
        if (runner == null) return -1f;
        float lost = tactics[Tactic.LossFear] * LossPrice(board, target) + GivenAway(board);
        // The goalkeeper answers a long ball with one run, and claims every ball in reach.
        if (board.KeeperReaches(null, target)) return -lost;
        // That run also brings the goalkeeper closer. Whoever is not there in the first movement phase finds the ball gone.
        if (run > runner.pace && board.defendingKeeper is { } sweeper && TacticalBoard.Distance(sweeper.hex, target) <= 2 * sweeper.token.pace)
            return -lost;
        float first = Mathf.Clamp01(.5f + .12f * (chase - run)) * (run <= runner.pace ? 1f : .4f);
        // A ball that misses its target still falls somewhere near, where the race is open.
        const float nearlyThere = .4f;
        float arrives = board.holder == null ? .5f : TacticalBoard.LongBallArrives(board.holder.token.highPass, board.ballHex, target);
        first *= arrives + nearlyThere * (1f - arrives);
        return first * (board.Worth(runner, target) + Next(board, runner, target)) - (1f - first) * lost;
    }

    /// <summary>The rules ask for six hexes to every team-mate, so there may be nowhere to play it.</summary>
    private float? BestLongBall(MatchManager match, TacticalBoard board)
    {
        float? best = null;
        foreach (var hex in match.hexGrid.cells)
        {
            if (hex == null || hex.isOutOfBounds || hex.coordinates.x * board.direction < board.ballHex.coordinates.x * board.direction) continue;
            bool legal = true;
            foreach (var piece in board.attackers) if (TacticalBoard.Distance(piece.hex, hex) < 6) { legal = false; break; }
            if (legal) foreach (var piece in board.defenders) if (TacticalBoard.Distance(piece.hex, hex) < 2) { legal = false; break; }
            if (!legal) continue;
            float value = LongBallValue(board, hex);
            if (best != null && value <= best) continue;
            // An opponent next to the ball closes everything behind.
            if (IsTed && !match.longBallManager.ValidateLongBallTargetForPreview(hex).isValid) continue;
            best = value;
        }
        return best;
    }

    private RoomActionCandidate ShotTarget(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open)
    {
        bool shot = Has(open, RoomActionType.Shot, RoomDecisionStep.ChooseTarget);
        if (!shot && !Has(open, RoomActionType.PenaltyKick, RoomDecisionStep.ChooseTarget)) return null;
        var keeper = board.defendingKeeper;
        var shots = match.shotManager;
        return Best(open, action =>
        {
            if (action.targetHex == null) return null;
            if (shot && shots.TryCalculateExpectedGoalsPreview(board.holder?.token ?? match.LastTokenToTouchTheBallOnPurpose,
                    board.ballHex, action.targetHex, "fullPower", out float chance, out _, out _, out _) && chance >= 0f)
                return chance + .001f * (float)random.NextDouble();
            return (keeper == null ? 0 : TacticalBoard.Distance(keeper.hex, action.targetHex)) + (float)random.NextDouble();
        });
    }

    // ---- In the air ----

    private RoomActionCandidate Header(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open, bool attacking)
    {
        var headers = match.shotManager?.headerManager;
        if (headers == null || !headers.isActivated) return null;
        // The free step of the goalkeeper while the header is on its way. Mike takes it for another question about who jumps, and stays.
        if (IsTed && match.movementPhaseManager?.goalKeeperManager?.isActivated == true) return null;
        if (headers.isWaitingForHeadedBackPassChoice) return Key(open, "F") ?? open[0];
        if (headers.isWaitingForAttackerSelection || headers.isWaitingForDefenderSelection)
        {
            var jumping = headers.isWaitingForAttackerSelection ? headers.attackerWillJump : headers.defenderWillJump;
            var confirm = Key(open, "Enter");
            var everyone = Key(open, "A");
            if (IsTed && !attacking && confirm != null && !AtGoal(board, board.ballHex))
            {
                BestJump(board, board.ballHex, out var jump);
                foreach (var action in open)
                    if (string.IsNullOrEmpty(action.key) && Player(action) is { } next && !jumping.Contains(next) && jump.Exists(piece => piece.token == next)) return action;
                return confirm;
            }
            if (jumping.Count == 0 && everyone != null) return everyone;
            if (jumping.Count >= 2 && confirm != null) return confirm;
            return Best(open, a => Player(a) == null || !string.IsNullOrEmpty(a.key) ? null
                    : Player(a).IsGoalKeeper ? Player(a).aerial : Player(a).heading) ?? confirm;
        }
        if (headers.isWaitingForControlOrHeaderDecision || headers.isWaitingForControlOrHeaderDecisionDef)
        {
            var side = attacking ? board.defenders : board.attackers;
            int nearest = 99;
            foreach (var piece in side) nearest = Mathf.Min(nearest, TacticalBoard.Distance(piece.hex, board.ballHex));
            bool goalward = attacking && board.ballHex.CanHeadFrom;
            return nearest > 2 && !goalward && !HeadsItOn(headers, board, attacking) ? Key(open, "B") : Key(open, "H");
        }
        if (headers.isWaitingForHeaderAtGoal)
        {
            var keeper = board.defendingKeeper;
            return Best(open, a => a.targetHex == null ? null
                : (keeper == null ? 0 : TacticalBoard.Distance(keeper.hex, a.targetHex)) - .5f * TacticalBoard.Distance(board.ballHex, a.targetHex)
                    + .2f * (float)random.NextDouble());
        }
        if (headers.isWaitingForHeaderTargetSelection)
        {
            var (won, reach) = AfterTheDuel(headers, board, attacking);
            return Best(open, a =>
            {
                var target = Target(a);
                if (target == null) return null;
                float value = HeadedPass(headers, won, target, reach, out bool sure);
                return sure ? 10f + value : value;
            });
        }
        return Best(open, a => Player(a) == null ? null : Player(a).heading);
    }

    /// <summary>The board with the winner of the header on the ball, and who of the team can run to which hex with how many steps left.</summary>
    private (TacticalBoard won, Dictionary<HexCell, List<(TacticalBoard.Piece piece, int left)>> reach) AfterTheDuel(HeaderManager headers, TacticalBoard board, bool attacking)
    {
        var won = board;
        if (!attacking)
        {
            var winner = headers.challengeWinner == null ? null : board.Find(headers.challengeWinner);
            if (winner == null || winner.attacks) winner = ClosestToTheBall(board, board.defenders);
            if (winner != null) won = board.AfterTackle(winner, board.ballHex, true);
        }
        var reach = new Dictionary<HexCell, List<(TacticalBoard.Piece, int)>>();
        foreach (var piece in won.attackers)
        {
            if (piece.keeper || piece.offside || piece.beaten || !MatchManager.Instance.CanTokenCollectHangingPass(piece.token)) continue;
            var (hexes, steps) = HexGridUtils.GetReachableHexes(MatchManager.Instance.hexGrid, piece.token.GetCurrentHex(), piece.token.pace);
            foreach (var hex in hexes)
            {
                if (!reach.TryGetValue(hex, out var there)) reach[hex] = there = new List<(TacticalBoard.Piece, int)>();
                there.Add((piece, piece.token.pace - steps[hex].distance));
            }
        }
        return (won, reach);
    }

    private static TacticalBoard.Piece ClosestToTheBall(TacticalBoard board, List<TacticalBoard.Piece> team)
    {
        TacticalBoard.Piece closest = null;
        foreach (var piece in team)
            if (!piece.keeper && (closest == null || TacticalBoard.Distance(piece.hex, board.ballHex) < TacticalBoard.Distance(closest.hex, board.ballHex))) closest = piece;
        return closest;
    }

    /// <summary>
    /// The owner's rule: a header that has to be a pass goes where a team-mate, or the one who won it, surely has the ball first.
    /// That is at the feet of a team-mate, or on a hex one of them reaches in the next movement phase, which this team starts,
    /// when no opponent who stayed on the ground stands next to it. Among those the whole attack decides.
    /// </summary>
    private float HeadedPass(HeaderManager headers, TacticalBoard board, HexCell target,
        Dictionary<HexCell, List<(TacticalBoard.Piece piece, int left)>> reach, out bool sure)
    {
        // The ball is freed from a crowd, so it goes to somebody who can get away with it.
        const float dribbles = .01f;
        sure = false;
        float lost = tactics[Tactic.LossFear] * LossPrice(board, target) + GivenAway(board);
        foreach (var piece in board.attackers)
        {
            if (piece.hex != target || piece.token.GetCurrentHex() != target) continue;
            if (piece.offside) return -lost;
            sure = true;
            return dribbles * piece.token.dribbling + ThrowValue(board, target, piece.token, TackledAfterARun(board, piece.token, target, piece.token.pace));
        }
        float kept = 1f;
        int chase = 99;
        foreach (var piece in board.defenders)
        {
            int distance = TacticalBoard.Distance(piece.hex, target);
            chase = Mathf.Min(chase, distance);
            if (distance == 1 && !piece.beaten && !headers.attackerWillJump.Contains(piece.token) && !headers.defenderWillJump.Contains(piece.token)) kept *= 1f - piece.steal;
        }
        if (reach.TryGetValue(target, out var runners))
        {
            var (gets, left) = runners[0];
            foreach (var (piece, steps) in runners)
                if (piece.token.dribbling + .5f * steps > gets.token.dribbling + .5f * left) (gets, left) = (piece, steps);
            sure = kept >= 1f;
            return kept * (dribbles * gets.token.dribbling + ThrowValue(board, target, gets.token, TackledAfterARun(board, gets.token, target, left))) - (1f - kept) * lost;
        }
        // Nobody of the team gets there in one movement phase, so the opponents have the next go.
        int run = 99;
        foreach (var piece in board.attackers)
            if (!piece.keeper) run = Mathf.Min(run, TacticalBoard.Distance(piece.hex, target));
        return -lost * (1f - .4f * kept * Mathf.Clamp01(.5f + .12f * (chase - run)));
    }

    /// <summary>
    /// Nobody challenges the header. Bringing the ball down needs a nine with the dribbling. A header that surely stays with the
    /// team needs no roll.
    /// </summary>
    private bool HeadsItOn(HeaderManager headers, TacticalBoard board, bool attacking)
    {
        const int headed = 6, needed = 9, dieSides = 6;
        var winner = ClosestToTheBall(board, attacking ? board.attackers : board.defenders);
        if (winner == null) return false;
        var (won, reach) = AfterTheDuel(headers, board, attacking);
        float down = Mathf.Clamp01((dieSides + 1f - needed + winner.token.dribbling) / dieSides);
        // A ball that is not brought down falls loose near the player.
        const float falls = .5f;
        float brings = down * ThrowValue(won, board.ballHex, winner.token, TackledAfterARun(won, winner.token, board.ballHex, winner.token.pace))
            - (1f - down) * falls * (tactics[Tactic.LossFear] * LossPrice(won, board.ballHex) + GivenAway(won));
        foreach (var hex in HexGrid.GetHexesInRange(MatchManager.Instance.hexGrid, board.ballHex, headed))
        {
            if (hex == null || hex == board.ballHex || hex.isOutOfBounds || hex.isInGoal != 0 || won.defenders.Exists(piece => piece.hex == hex)) continue;
            if (HeadedPass(headers, won, hex, reach, out bool sure) > brings && sure) return true;
        }
        return false;
    }

    private RoomActionCandidate HighPassMove(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open, bool attacking)
    {
        var high = match.highPassManager;
        if (high == null || !high.isActivated) return null;
        var landing = high.currentTargetHex;
        if (high.isWaitingForDefGKChallengeDecision) return Key(open, "G") ?? Key(open, "X");
        if (!high.isWaitingForAttackerSelection && !high.isWaitingForDefenderSelection || landing == null) return null;
        if (IsTed && !attacking && !AtGoal(board, landing) && RunWhileItIsInTheAir(board, landing, open) is { } run) return run;
        if (high.isWaitingForAttackerMove || high.isWaitingForDefenderMove)
            return Best(open, a => a.targetHex == null ? null : -TacticalBoard.Distance(a.targetHex, landing));
        // Bring the best header of the ball who is not there yet but can get close.
        var best = Best(open, a =>
        {
            var player = Player(a);
            if (player == null || player.GetCurrentHex() == null) return null;
            int distance = TacticalBoard.Distance(player.GetCurrentHex(), landing);
            if (distance <= 1 || distance > 5) return -distance;
            return 10f + player.heading - distance;
        });
        if (best == null) return Leave(open);
        int away = TacticalBoard.Distance(Player(best).GetCurrentHex(), landing);
        return away > 1 && away <= 5 || Leave(open) == null ? best : Leave(open);
    }

    // ---- Before a kick-off ----

    /// <summary>
    /// Where the players of one team wait for a kick-off. They get there for free, so nothing is left for the first
    /// movement phase: the front four are on the halfway line, a midfielder is on the ball, and the back four are as high as
    /// the opponents' main shooter allows. The team that kicks off keeps them deeper, out of reach, for the first pass, and
    /// its best dribbler of the middle waits behind the ball, so that nobody has to run there to collect it.
    /// </summary>
    public Dictionary<PlayerToken, HexCell> KickoffPlaces(MatchManager match, bool home)
    {
        var places = new Dictionary<PlayerToken, HexCell>();
        var board = new TacticalBoard(match, tactics);
        bool kicks = home == (match.teamInAttack == MatchManager.TeamInAttack.Home);
        var team = kicks ? board.attackers : board.defenders;
        int forward = kicks ? board.direction : -board.direction;
        // After a goal the spot itself stays empty until the taker is chosen. The nearest player is.
        bool spotIsOpen = match.currentState == MatchManager.GameState.KickOffSetup;
        PlayerToken main = null;
        foreach (var piece in kicks ? board.defenders : board.attackers)
            if (!piece.keeper && (main == null || piece.token.shooting > main.shooting)) main = piece.token;
        int line = kicks ? -8 : -Mathf.Clamp(11 - (main != null ? main.pace : 5), 4, 8), front = kicks ? 0 : -1;
        foreach (var piece in team)
        {
            if (piece.keeper) continue;
            (int x, int z)? place = board.Number(piece) switch
            {
                2 => (line, -8), 3 => (line, 8), 4 => (line, 3), 5 => (line, -3), 6 => (-4, kicks ? 0 : -3),
                7 => (front, -9), 8 => kicks ? (spotIsOpen ? 0 : -1, 0) : (-4, 3), 9 => (front, 4), 10 => (front, -4), 11 => (front, 9),
                _ => null
            };
            if (place is { } at) places[piece.token] = match.hexGrid.GetHexCellAt(new Vector3Int(at.x * forward, 0, at.z * forward));
        }
        if (!kicks) return places;
        PlayerToken behind = null, dribbler = null;
        foreach (var piece in team)
        {
            if (piece.keeper || !places.ContainsKey(piece.token)) continue;
            int number = board.Number(piece);
            if (number == 6) behind = piece.token;
            if (number is 6 or 8 or 10 && (dribbler == null || piece.token.dribbling > dribbler.dribbling
                || piece.token.dribbling == dribbler.dribbling && number == 6)) dribbler = piece.token;
        }
        if (behind != null && dribbler != behind) (places[behind], places[dribbler]) = (places[dribbler], places[behind]);
        return places;
    }

    // ---- Who takes a restart ----

    private RoomActionCandidate Taker(MatchManager match, List<RoomActionCandidate> open)
    {
        if (Has(open, RoomActionType.Kickoff, RoomDecisionStep.ChooseActor) || Has(open, RoomActionType.ThrowIn, RoomDecisionStep.ChooseActor))
        {
            var ball = match.ball.GetCurrentHex();
            if (IsTed && Has(open, RoomActionType.ThrowIn, RoomDecisionStep.ChooseActor) && ThrowInTaker(open, ball) is { } far) return far;
            return Best(open, a => Player(a)?.GetCurrentHex() == null ? null
                : -TacticalBoard.Distance(Player(a).GetCurrentHex(), ball) - (Player(a).IsGoalKeeper ? 50 : 0));
        }
        if (Has(open, RoomActionType.PenaltyKick, RoomDecisionStep.ChooseActor))
            return Best(open, a => Player(a)?.shooting);
        var kick = match.freeKickManager;
        if (kick != null && kick.isActivated && (kick.isWaitingForKickerSelection || kick.isWaitingForFinalKickerSelection))
        {
            var board = IsCarletto ? new TacticalBoard(match, tactics) : null;
            if (board != null && DangerousFreeKick(match, board))
                return Best(open, a => Player(a) == null ? null : kick.isWaitingForFinalKickerSelection ? BestKick(match, board, Player(a)) : StandsOverTheBall(match, board, Player(a)));
            return Best(open, a => Player(a) == null || IsTed && kick.isCornerKick && Player(a).IsGoalKeeper ? null : TakesIt(match, Player(a)));
        }
        return Has(open, RoomActionType.PenaltyKick, RoomDecisionStep.Confirm) ? Key(open, "Enter") : null;
    }

    // ---- Moving players ----

    private RoomActionCandidate KeeperMove(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open, bool attacking)
    {
        // The run at a long ball is offered as hexes without a name on them.
        bool rush = match.longBallManager is { isActivated: true, isWaitingForDefLBMove: true };
        TacticalBoard.Piece keeper = rush ? board.defendingKeeper : null;
        bool stay = false;
        foreach (var action in open)
        {
            if (!rush && action.actor != null && action.actor.IsGoalKeeper && (action.targetHex != null || action.key == "X")) keeper = board.Find(action.actor);
            stay |= action.isForfeit || action.key == "X";
        }
        if (keeper == null) return null;
        // With the ball at his feet he runs like everybody else, and his place in goal can wait.
        if (IsTed && keeper == board.holder && match.movementPhaseManager.isActivated && !match.finalThirdManager.isActivated) return null;
        foreach (var action in open) if (action.targetHex != null && action.actor != keeper.token && !rush) return null;
        // Selected for a run in the movement phase: that place was already compared with every other move of the team.
        if (match.movementPhaseManager.isActivated && planned.token == keeper.token && planned.target != null)
            foreach (var action in open)
                if (action.targetHex == planned.target)
                {
                    planned = default;
                    return action;
                }
        if (BackToTheGoalLine(match, board, keeper, open) is { } line) return line;
        if (PassToRunOutFor(match, board, keeper) is { } space)
        {
            // Close enough already, or one free step makes it so: the goalkeeper picks the ball up in the movement phase.
            var nearer = Best(open, a => a.targetHex == null ? null : -TacticalBoard.Distance(a.targetHex, space));
            if (TacticalBoard.Distance(keeper.hex, space) > keeper.token.pace && nearer != null
                && TacticalBoard.Distance(nearer.targetHex, space) <= keeper.token.pace) return nearer;
            if (TacticalBoard.Distance(keeper.hex, space) <= keeper.token.pace && Key(open, "X") is { } wait) return wait;
        }
        int side = keeper.attacks ? -board.direction : board.direction;
        // A long ball in the air: the goalkeeper keeps close enough to run to it.
        bool claims = match.longBallManager != null && match.longBallManager.isActivated && board.ballHex.GetOccupyingToken() == null
            && !keeper.attacks && (board.KeeperReaches(null, board.ballHex) || rush && NobodyReaches(board, board.ballHex));
        var threat = IsTed && !claims && !keeper.attacks ? ShotThreat(match, board) : default;
        float Away(HexCell hex) => claims ? TacticalBoard.Distance(hex, board.ballHex)
            : threat.shooter != null ? 10f * GoalFrom(board, threat, keeper, hex) + KeeperError(board, hex, side) : KeeperError(board, hex, side);
        var best = Best(open, a => a.targetHex == null ? null : -Away(a.targetHex));
        return best != null && (!stay || Away(best.targetHex) < Away(keeper.hex) - .3f) ? best : Key(open, "X") ?? Leave(open) ?? best;
    }

    /// <summary>The free hex a ground pass is on its way to, if none of the attackers can get there in one run.</summary>
    private static HexCell PassToRunOutFor(MatchManager match, TacticalBoard board, TacticalBoard.Piece keeper)
    {
        var pass = match.groundBallManager;
        if (keeper.attacks || pass == null || !pass.isActivated || pass.currentTargetHex == null
            || match.movementPhaseManager.goalKeeperManager?.isActivated != true || pass.currentTargetHex.GetOccupyingToken() != null) return null;
        return NobodyReaches(board, pass.currentTargetHex) ? pass.currentTargetHex : null;
    }

    /// <summary>None of the attackers can be at this hex after one run.</summary>
    private static bool NobodyReaches(TacticalBoard board, HexCell hex)
    {
        foreach (var piece in board.attackers) if (TacticalBoard.Distance(piece.hex, hex) <= piece.token.pace) return false;
        return true;
    }

    /// <summary>How far a hex is from the goalkeeper's best spot: on the line from the ball to the middle of the goal.</summary>
    private float KeeperError(TacticalBoard board, HexCell hex, int side)
    {
        var (x, z) = TacticalBoard.Plane(hex);
        var (bx, bz) = TacticalBoard.Plane(board.ballHex);
        float gx = 18.6f * .8660254f * side, dx = bx - gx, dz = bz;
        float length = Mathf.Max(.1f, Mathf.Sqrt(dx * dx + dz * dz));
        // While the ball is too far away for a shot, the goalkeeper comes out to reach long balls first.
        const float shotRange = 11f, farAway = 17f, sweeping = 4.2f;
        float depth = 1.2f * tactics[Tactic.KeeperDepth] + .04f * length;
        depth = Mathf.Lerp(depth, Mathf.Max(depth, sweeping * tactics[Tactic.KeeperSweeps]), (length - shotRange) / (farAway - shotRange));
        depth = Mathf.Min(length - 1f, depth);
        float ax = x - (gx + dx / length * depth), az = z - dz / length * depth;
        return Mathf.Sqrt(ax * ax + az * az);
    }

    private RoomActionCandidate TeamMove(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open, bool attacking)
    {
        bool targets = false, players = false;
        foreach (var action in open)
        {
            targets |= action.step == RoomDecisionStep.ChooseTarget && action.targetHex != null;
            players |= action.step == RoomDecisionStep.ChooseActor && Player(action) != null;
        }
        if (!targets && !players) return null;
        float now = board.Value(null, null);
        if (targets)
        {
            var mover = PieceOf(board, open) ?? board.Find(match.movementPhaseManager.selectedToken);
            if (mover == null) return null;
            // A run that comes back to where it was only costs pace and time. Then it is better to stop.
            if (!match.movementPhaseManager.isDribblerRunning || mover != board.holder) trodden.Clear();
            if (mover == board.holder)
            {
                trodden.Add(mover.hex);
                open = open.FindAll(action => action.targetHex == null || !trodden.Contains(action.targetHex));
            }
            if (IsTed && mover == board.holder && match.movementPhaseManager.isActivated && !match.finalThirdManager.isActivated
                && NextStepOfTheRun(match, board, open) is { } step) return step;
            foreach (var action in open)
                if (action.targetHex != null && planned.token == mover.token && action.targetHex == planned.target)
                {
                    planned = default;
                    placed.Add(mover.token);
                    return action;
                }
            float current = mover.attacks ? now : -now;
            bool places = mover.keeper && mover != board.holder && (board.possession || TacticalBoard.Distance(mover.hex, board.ballHex) > mover.token.pace);
            float Better(HexCell hex) => places ? KeeperGain(board, mover, hex, now) : Gain(board, mover, hex, current);
            var best = Best(open, a => a.targetHex == null ? null : Better(a.targetHex));
            if (best == null) return null;
            float gain = Better(best.targetHex);
            if (Leave(open) != null && gain <= Price(match)) return Leave(open);
            placed.Add(mover.token);
            return best;
        }

        var move = BestMove(match, board, open, now);
        if (IsTed) move = BeforeTheTackle(match, board, open, BeforeThePickUp(match, board, open, StepUpTogether(match, board, open, move, now)));
        planned = move;
        if (move.token == null || Leave(open) != null && move.gain <= Price(match)) return Leave(open);
        foreach (var action in open) if (Player(action) == move.token) return action;
        return null;
    }

    /// <summary>
    /// What a better place is worth to a goalkeeper: near the line of the shot when the ball is close, and out of the goal
    /// when it is far away, so that long balls into the box can be claimed.
    /// </summary>
    private float KeeperGain(TacticalBoard board, TacticalBoard.Piece keeper, HexCell to, float now)
    {
        // One player fewer moves elsewhere, so this is for a real step towards the right place.
        float eachHex = .006f * Mathf.Clamp01(tactics[Tactic.KeeperSweeps]);
        int side = keeper.attacks ? -board.direction : board.direction;
        // With an opponent on the ball who can shoot, or can after one run, an empty goal costs far more than closing down wins:
        // in 32 matches a goalkeeper who ran out like that conceded from nine of fourteen such moments.
        const float eachHexOutOfGoal = .06f, smallError = 2f;
        float shotNear = keeper.attacks || !board.possession ? 0f : Mathf.InverseLerp(3f, 7f, board.ballHex.coordinates.x * side);
        float OutOfGoal(HexCell hex) => shotNear * eachHexOutOfGoal * Mathf.Max(0f, KeeperError(board, hex, side) - smallError);
        float gain = eachHex * (KeeperError(board, keeper.hex, side) - KeeperError(board, to, side)) + OutOfGoal(keeper.hex) - OutOfGoal(to);
        if (IsTed && !keeper.attacks) return KeeperGainAgainst(board, keeper, to, now, gain);
        return keeper.attacks ? gain : gain + now - board.Value(keeper, to) + Intercepts(board, keeper, to);
    }

    /// <summary>A defender who stops next to a loose ball rolls for it, which is nearly as good as reaching it.</summary>
    private float Intercepts(TacticalBoard board, TacticalBoard.Piece piece, HexCell to)
        => !board.possession && !piece.attacks && TacticalBoard.Distance(to, board.ballHex) == 1 ? piece.steal * .5f * tactics[Tactic.LooseBall] : 0f;

    private float Price(MatchManager match) => .0002f * tactics[Tactic.Patience];

    private Move BestMove(MatchManager match, TacticalBoard board, List<RoomActionCandidate> open, float now)
    {
        var movement = match.movementPhaseManager;
        bool phase = movement.isActivated && !match.finalThirdManager.isActivated;
        bool settingUp = SettingUp(match), fresh = false;
        if (settingUp) foreach (var action in open) fresh |= Player(action) is { IsGoalKeeper: false } other && !placed.Contains(other);
        considered.Clear();
        Move best = new(null, null, float.MinValue);
        foreach (var action in open)
        {
            var move = BestMoveOf(match, board, action, now, phase, settingUp, fresh);
            if (explains && move.token != null) Consider(null, move, move.gain);
            if (move.gain > best.gain) best = move;
        }
        return best;
    }

    private Move BestMoveOf(MatchManager match, TacticalBoard board, RoomActionCandidate action, float now, bool phase, bool settingUp, bool fresh)
    {
        var movement = match.movementPhaseManager;
        Move best = new(null, null, float.MinValue);
        var player = Player(action);
        if (player == null || action.step != RoomDecisionStep.ChooseActor) return best;
        var piece = board.Find(player);
        if (piece == null) return best;
        int range = !phase ? IsTed && StepsForAPass(match) ? 1 : FinalThirdManager.StandardMovementRange : movement.isMovementPhase2f2 ? 2
            : piece == board.holder ? 1 : player.pace;
        if (piece.keeper && !(IsTed && phase && piece == board.holder))
        {
            // The goalkeeper goes for a loose ball that nobody else reaches first, and otherwise only to a better place in goal.
            if (board.possession || TacticalBoard.Distance(piece.hex, board.ballHex) > range)
            {
                if (settingUp || piece == board.holder) return best;
                if (phase && piece.attacks && KeeperHelpsWithTheThrow(board))
                {
                    foreach (var hex in Reach(board, player, range))
                        if (hex != piece.hex && hex.isInGoal == 0 && KeeperComesForTheThrow(board, piece, hex) is var helps && helps > Mathf.Max(0f, best.gain)) best = new Move(player, hex, helps);
                    return best;
                }
                // While the team attacks, each of its few moves belongs to somebody who can take part.
                const float farOutOfGoal = 6f;
                if (phase && board.possession && piece.attacks && KeeperError(board, piece.hex, -board.direction) < farOutOfGoal) return best;
                // The same while a loose ball far from the goal is still to be won. A run next to it is another matter.
                bool contested = phase && !board.possession && !piece.attacks && TacticalBoard.Distance(piece.hex, board.ballHex) > 2 * player.pace
                    && KeeperError(board, piece.hex, board.direction) < farOutOfGoal;
                if (contested) return best;
                foreach (var hex in Reach(board, player, range))
                {
                    if (hex == piece.hex || hex.isInGoal != 0 || hex == board.ballHex || phase && GoesBack(match, board, piece, hex)) continue;
                    float better = KeeperGain(board, piece, hex, now);
                    if (IsTed && phase) better += FetchesAFreeBall(match, board, piece, hex);
                    if (better > best.gain) best = new Move(player, hex, better);
                }
                return best;
            }
        }
        float current = piece.attacks ? now : -now;
        if (settingUp && !piece.keeper)
        {
            if (fresh && placed.Contains(player)) return best;
            var place = SetUpPlace(match, board, piece, current);
            if (place.gain > best.gain) best = place;
            return best;
        }
        if (phase && board.possession && !board.holder.keeper && !board.expected)
        {
            // A defender next to the ball is asked for a tackle when selected, and an enclosed player for a nutmeg.
            bool nextToBall = !piece.attacks && !piece.keeper && TacticalBoard.Distance(piece.hex, board.ballHex) == 1
                && !movement.IsThrowInTackleWithoutMovingBlocked(player);
            if (nextToBall)
            {
                float tackle = TackleGain(match, board, player, piece.hex);
                if (tackle >= 0f && tactics[Tactic.Press] * tackle > best.gain) best = new Move(player, null, tactics[Tactic.Press] * tackle);
                if (IsTed && FromABetterSide(match, board, piece, tackle) is { target: not null } step && step.gain > best.gain) best = step;
                return best;
            }
            if (piece == board.holder && Enclosed(board))
            {
                // Nobody can kick the ball through defenders on every side. The team gets one phase to help.
                // After that the nutmeg comes first, because four other movers would use up the phase again.
                float nutmeg = movesInARow > 1 ? 1f : .02f;
                if (best.gain < nutmeg && player.pace >= 2 && !movement.isMovementPhase2f2
                    && movement.GetNutmeggableDefenders(player, match.hexGrid).Count > 0) best = new Move(player, null, nutmeg);
                return best;
            }
        }
        if (IsTed && phase && piece == board.holder)
        {
            PlanTheRun(match, board, player, movement.isMovementPhase2f2 ? movement.TwoForTwoRange : player.pace, out float worth);
            return run.Count == 0 ? best : new Move(player, run[0], worth);
        }
        // The taker of a set piece may not touch the ball next. Somebody else has to fetch it.
        bool collects = match.CanTokenCollectHangingPass(player);
        foreach (var hex in Reach(board, player, range))
        {
            if (hex == piece.hex || hex.isInGoal != 0 || hex == board.ballHex && !collects || phase && GoesBack(match, board, piece, hex)) continue;
            float gain = Gain(board, piece, hex, current);
            if (gain > best.gain) best = new Move(player, hex, gain);
        }
        return best;
    }

    /// <summary>The player next to the ball who will take the set piece, by the same choice that is made at the end of the set-up.</summary>
    private TacticalBoard.Piece TakerAt(MatchManager match, TacticalBoard board)
    {
        TacticalBoard.Piece taker = null;
        bool carletto = DangerousFreeKick(match, board);
        float TakesIt(MatchManager match, PlayerToken player) => carletto ? StandsOverTheBall(match, board, player) : this.TakesIt(match, player);
        foreach (var piece in board.attackers)
            if (!piece.keeper && TacticalBoard.Distance(piece.hex, board.ballHex) <= 1
                && (taker == null || TakesIt(match, piece.token) > TakesIt(match, taker.token))) taker = piece;
        return taker;
    }

    /// <summary>The teams take turns to place players before a free kick or a corner.</summary>
    private static bool SettingUp(MatchManager match)
        => match.freeKickManager != null && match.freeKickManager.isActivated && match.currentState is MatchManager.GameState.FreeKickAtt1
            or MatchManager.GameState.FreeKickAtt2 or MatchManager.GameState.FreeKickAtt3 or MatchManager.GameState.FreeKickDef1
            or MatchManager.GameState.FreeKickDef2 or MatchManager.GameState.FreeKickDef3 or MatchManager.GameState.FreeKickAttGK
            or MatchManager.GameState.FreeKickDefGK1 or MatchManager.GameState.FreeKickDefGK2
            or MatchManager.GameState.FreeKickAttMovement3 or MatchManager.GameState.FreeKickDefMovement3;

    /// <summary>
    /// The best new place for one player. During the set-up a player may go anywhere, so first every fourth hex near the
    /// ball is judged and then the hexes around the best one. The last move of a free kick is a normal run of three hexes.
    /// </summary>
    private Move SetUpPlace(MatchManager match, TacticalBoard board, TacticalBoard.Piece piece, float current)
    {
        Move best = new(null, null, float.MinValue);
        // Whoever stays behind is not there for the kick. Their finisher can stand further from the ball than a high pass goes.
        bool staysBehind = piece.attacks && DangerousFreeKick(match, board) && FreeKickJobOf(match, board, piece) == FreeKickJob.StaysBehind;
        void Judge(HexCell hex)
        {
            if (hex == null || hex == piece.hex || hex.isOutOfBounds || hex.isInGoal != 0 || hex.isAttackOccupied || hex.isDefenseOccupied) return;
            int distance = TacticalBoard.Distance(hex, board.ballHex);
            if (distance > TacticalBoard.HighRange && !staysBehind || !piece.attacks && distance <= 2) return;
            float gain = Gain(board, piece, hex, current);
            if (gain > best.gain) best = new Move(piece.token, hex, gain);
        }
        if (match.currentState is MatchManager.GameState.FreeKickAttMovement3 or MatchManager.GameState.FreeKickDefMovement3)
        {
            foreach (var hex in Reach(board, piece.token, 3)) Judge(hex);
            return best;
        }
        foreach (var hex in match.hexGrid.cells)
            if (hex != null && (hex.coordinates.x & 1) == 0 && (hex.coordinates.z & 1) == 0) Judge(hex);
        // The places over the ball are never among every fourth hex.
        if (piece.attacks && DangerousFreeKick(match, board)) foreach (var hex in board.ballHex.GetNeighbors(match.hexGrid)) Judge(hex);
        if (best.target != null) foreach (var hex in best.target.GetNeighbors(match.hexGrid)) Judge(hex);
        return best;
    }

    private static List<HexCell> Reach(TacticalBoard board, PlayerToken player, int range)
        => HexGridUtils.GetReachableHexes(MatchManager.Instance.hexGrid, player.GetCurrentHex(), range).reachableHexes;

    /// <summary>How far from a loose ball the closest player of one team is who may collect it.</summary>
    private static int Nearest(TacticalBoard board, bool attack)
    {
        int nearest = int.MaxValue;
        foreach (var piece in attack ? board.attackers : board.defenders)
            if (!piece.keeper && MatchManager.Instance.CanTokenCollectHangingPass(piece.token))
                nearest = Mathf.Min(nearest, TacticalBoard.Distance(piece.hex, board.ballHex));
        return nearest;
    }

    /// <summary>What a move does for the mover's own team.</summary>
    private float Gain(TacticalBoard board, TacticalBoard.Piece piece, HexCell to, float current)
    {
        float value = board.Value(piece, to);
        float gain = (piece.attacks ? value : -value) - current + board.ShapeCost(piece, piece.hex) - board.ShapeCost(piece, to);
        if (piece.attacks && !piece.keeper && SettingUp(MatchManager.Instance))
        {
            // The kick comes before the next movement phase, so nobody who stands offside then can take part.
            const float outOfIt = .05f;
            gain += outOfIt * ((board.IsOffside(piece.hex) ? 1 : 0) - (board.IsOffside(to) ? 1 : 0));
        }
        if (SettingUp(MatchManager.Instance) && (!piece.attacks || board.taker != null))
        {
            // The ball is not loose. Its taker stays, and nobody else has anything to do there.
            const float needed = .2f;
            if (IsCarletto && piece != board.taker) gain += ForTheFreeKick(MatchManager.Instance, board, piece, to) - ForTheFreeKick(MatchManager.Instance, board, piece, piece.hex);
            if (IsTed && piece != board.taker) gain += ForTheCorner(MatchManager.Instance, board, piece, to) - ForTheCorner(MatchManager.Instance, board, piece, piece.hex);
            return piece == board.taker && TacticalBoard.Distance(to, board.ballHex) > 1 ? gain - needed : gain;
        }
        if (!board.possession)
        {
            // Whoever gets to a loose ball decides what happens next.
            if (to == board.ballHex) return gain + .5f * tactics[Tactic.LooseBall] + .01f * piece.token.dribbling - (IsTed ? LosesItAgain(board, piece) : 0f);
            gain += Intercepts(board, piece, to);
            // Out of everyone's reach it would lie there forever if each player only weighed the own position.
            // So each phase somebody has to come closer than the whole team was.
            // Whoever may not touch it, like the taker of a free kick, has no reason to run there.
            if (!MatchManager.Instance.CanTokenCollectHangingPass(piece.token)) return gain;
            int away = TacticalBoard.Distance(to, board.ballHex), nearest = piece.keeper ? 0 : Nearest(board, piece.attacks);
            // One hex closer is not a run. The whole pace counts, because the opponents run next.
            if (away < nearest) gain += (.2f + .1f * tactics[Tactic.LooseBall])
                * (.4f + .6f * Mathf.Clamp01((nearest - away) / (float)Mathf.Max(1, Mathf.Min(nearest, piece.token.pace))));
            return gain - .002f * tactics[Tactic.LooseBall] * away;
        }
        if (IsTed && ThrowIn != null && piece != board.holder && piece.attacks && !piece.keeper) gain += ComesForTheThrow(board, piece, to);
        if (piece != board.holder && piece.attacks && !piece.keeper && !piece.offside)
        {
            // Somebody who goes away from the opposing goal takes nobody along, and the goalkeeper is already the way back.
            const float eachColumnBack = .003f;
            gain -= eachColumnBack * tactics[Tactic.KeepBall] * Mathf.Max(0, (piece.hex.coordinates.x - to.coordinates.x) * board.direction - 1);
        }
        if (piece == board.holder)
        {
            // The step itself can lose the ball, and it only helps when it leads somewhere better.
            float danger = board.DribbleDanger(to);
            gain = gain * tactics[Tactic.DribbleUrge] - danger * tactics[Tactic.LossFear] * (LossPrice(board, to) + board.holder.worth * .5f)
                + RiskOf(board, piece.token, piece.hex) - RiskAhead(board, piece.token, to, StepsAfter(piece.token))
                + TakeOn(board, piece.token, to) - TakeOn(board, piece.token, piece.hex);
            var movement = MatchManager.Instance.movementPhaseManager;
            if (!movement.isMovementPhaseAttack && !movement.isMovementPhase2f2) return gain;
            int pace = movement.isDribblerRunning ? movement.remainingDribblerPace : movement.isMovementPhase2f2 ? 2 : piece.token.pace;
            float ahead = SnapshotAhead(MatchManager.Instance, board, to, Mathf.Max(0, pace - 1));
            return ahead > 0f ? gain + .8f * (ahead - board.Snapshot(piece.token, piece.hex) * tactics[Tactic.SnapshotWill]) : gain;
        }
        if (board.expected) return gain + StillLoose(board, piece, to);
        // He goes, compared with he stays. Against "nobody was asked" the one who stands best in the way looked good everywhere.
        if (IsTed && !piece.attacks && !piece.keeper) gain += TheAttackStopped * (board.GoalThreat(piece, piece.hex) - board.GoalThreat(piece, to))
            + RunsBack(board, piece, to);
        if (IsCarletto && !piece.attacks && !piece.keeper) gain += KeepsFromTheFinishers(board, piece, to) + SuitsTheRunBack(board, piece, to);
        if (!piece.attacks && !piece.keeper && TacticalBoard.Distance(to, board.ballHex) == 1 && !board.holder.keeper
            && TacticalBoard.Distance(piece.hex, board.ballHex) > 1)
        {
            // A tackle that is not worth its risk can still be declined after the run.
            gain += tactics[Tactic.Press] * Mathf.Max(0f, TackleGain(MatchManager.Instance, board, piece.token, to));
        }
        return gain;
    }
}
