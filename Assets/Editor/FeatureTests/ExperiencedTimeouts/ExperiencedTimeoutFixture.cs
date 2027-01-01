using CounterAttack.Online;
using System.Collections;
using System.Linq;
using NUnit.Framework;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunExperiencedActionTimeout(bool passSelected)
    {
        Board(1);
        Place(attacker, Hex(0));
        Place(defender, Hex(-10, 8));
        ball.PlaceAtCell(attacker.currentHex);
        match.SetLastToken(attacker);
        match.difficulty_level = 3;
        match.isClockRunning = true;
        match.currentState = MatchManager.GameState.EndOfMovementPhase;
        match.RefreshAvailableActionsForCurrentState();
        Subscribe(ground);
        Subscribe(movement);

        if (passSelected) LegacyKey("P");
        match.RefreshDecisionTiming();
        var decision = match.DecisionTiming.Current;
        Assert.That(decision.kind, Is.EqualTo(passSelected ? DecisionKind.StandardPassTarget : DecisionKind.SelectNextAction));
        match.AdvanceOnlineAuthorityTime(decision.remaining);
        var atExpiry = match.OnlineRegulationSeconds;

        match.AdvanceOnlineAuthorityTime(.25f);
        Assert.That(match.OnlineRegulationSeconds, Is.EqualTo(atExpiry));
        Assert.That(movement.isActivated, Is.False);

        match.AdvanceOnlineAuthorityTime(.25f);
        if (passSelected)
        {
            Assert.That(match.OnlineRegulationSeconds, Is.EqualTo(atExpiry));
            Assert.That(ground.isAwaitingTargetSelection, Is.True);
            Assert.That(match.DecisionTiming.Current.id, Is.EqualTo(decision.id));
        }
        else
        {
            Assert.That(movement.isActivated && movement.isCommitted, Is.True);
            Assert.That(match.DecisionTiming.HoldsMatchClock, Is.False);
            match.AdvanceOnlineAuthorityTime(.25f);
            Assert.That(match.OnlineRegulationSeconds, Is.GreaterThan(atExpiry));
        }
        yield break;
    }
    public IEnumerator RunFinalThirdBudget(int level, int side)
    {
        Board(side);
        match.difficulty_level = level;
        match.isClockRunning = true;
        Place(attacker, Hex(14 * side));
        Place(defender, Hex(-13 * side, 4));
        ball.PlaceAtCell(attacker.currentHex);
        match.SetLastToken(attacker);
        var mover = Token("F3 mover", true, false, 6);
        var spare = Token("F3 spare", true, false, 7);
        var origin = Hex(-14 * side);
        var spareOrigin = Hex(-15 * side, 4);
        Place(mover, origin);
        Place(spare, spareOrigin);
        var f3 = match.finalThirdManager;
        Subscribe(f3);
        f3.TriggerFinalThirdPhase();
        yield return Until(() => f3.OnlineDecisionStage == "select", "F3 attacker selection");
        match.RefreshDecisionTiming();
        var decision = match.DecisionTiming.Current;
        Assert.That(decision.kind, Is.EqualTo(DecisionKind.FinalThirdAttackingMovement));
        Assert.That(f3.OnlineSelectablePlayers.Length, Is.GreaterThan(1));
        Assert.That(decision.budget, Is.EqualTo((level == 1 ? 18f : level == 2 ? 15f : 10f) * f3.OnlineSelectablePlayers.Length));
        match.AdvanceDecisionTiming(7f);
        input.TryExecuteSyntheticHexClick(origin, "F3 mover", out _);
        yield return Until(() => f3.OnlineDecisionStage == "target", "F3 destination selection");
        match.RefreshDecisionTiming();
        Assert.That(match.DecisionTiming.Current.id, Is.EqualTo(decision.id));
        Assert.That(decision.remaining, Is.LessThanOrEqualTo(decision.budget - 7f));
        int initialCount = f3.OnlineSelectablePlayers.Length;
        match.difficulty_level = level == 3 ? 1 : 3;
        match.RefreshDecisionTiming();
        var switched = match.DecisionTiming.Current;
        Assert.That(switched.id, Is.Not.EqualTo(decision.id));
        Assert.That(switched.remaining, Is.EqualTo(initialCount * (level == 3 ? 18f : 10f)));

        var target = grid.highlightedHexes.First(hex => hex != origin
            && hex.GetOccupyingToken() == null && !hex.isOutOfBounds);
        input.TryExecuteSyntheticHexClick(target, "F3 destination", out _);
        yield return Until(() => f3.OnlineDecisionStage == "select" && mover.currentHex == target, "next F3 selection");
        match.RefreshDecisionTiming();
        Assert.That(match.DecisionTiming.Current.id, Is.EqualTo(switched.id));
        Assert.That(f3.OnlineSelectablePlayers.Length, Is.EqualTo(initialCount - 1));
        match.difficulty_level = 2;
        match.RefreshDecisionTiming();
        Assert.That(match.DecisionTiming.Current.remaining, Is.EqualTo((initialCount - 1) * 15f));
    }

    public IEnumerator RunExperiencedFinalThirdTimeout(string scenario)
    {
        Board(1);
        match.difficulty_level = 3;
        match.isClockRunning = true;
        Place(attacker, Hex(14));
        Place(defender, Hex(-13, 4));
        ball.PlaceAtCell(attacker.currentHex);
        match.SetLastToken(attacker);
        var mover = Token("F3 mover", true, false, 6);
        var spare = Token("F3 spare", true, false, 7);
        var origin = Hex(-14);
        var spareOrigin = Hex(-15, 4);
        Place(mover, origin);
        Place(spare, spareOrigin);
        var f3 = match.finalThirdManager;
        Subscribe(f3);
        f3.TriggerFinalThirdPhase();
        yield return Until(() => f3.OnlineDecisionStage == "select", "F3 attacker selection");
        match.RefreshDecisionTiming();
        var decision = match.DecisionTiming.Current;
        Assert.That(decision.kind, Is.EqualTo(DecisionKind.FinalThirdAttackingMovement));
        Assert.That(f3.OnlineSelectablePlayers.Length, Is.GreaterThan(1));
        Assert.That(decision.budget, Is.EqualTo(10f * f3.OnlineSelectablePlayers.Length));
        bool movementStarted = scenario != "stationary";
        bool onlineInput = scenario == "online-grace";
        bool duringGrace = scenario == "grace" || onlineInput;
        if (onlineInput) Assert.That(f3.TryExecuteOnlineFinalThird(OnlineFinalThirdIntent.SelectPlayer, mover), Is.True);
        else input.TryExecuteSyntheticHexClick(origin, "F3 timeout mover", out _);
        yield return Until(() => f3.OnlineDecisionStage == "target", "F3 selection acknowledged");
        var target = grid.highlightedHexes.First(hex => hex != origin
            && hex.GetOccupyingToken() == null && !hex.isOutOfBounds);
        if (!onlineInput)
        {
            Invoke(f3, "OnHoverReceived", null, target);
            Assert.That(target.HighlightReason, Is.EqualTo("MovementDestinationHover"));
            Invoke(f3, "OnHoverReceived", null, null);
            Assert.That(target.HighlightReason, Is.EqualTo("PaceAvailable"));
        }
        if (duringGrace)
        {
            match.AdvanceDecisionTiming(decision.remaining);
            match.AdvanceDecisionTiming(.25f);
            Assert.That(match.DecisionTiming.HoldsMatchClock, Is.True);
        }
        if (movementStarted)
        {
            if (onlineInput) Assert.That(f3.TryExecuteOnlineFinalThird(OnlineFinalThirdIntent.Move, target: target), Is.True);
            else input.TryExecuteSyntheticHexClick(target, "F3 timeout destination", out _);
            yield return Until(() => IsFinalThirdMoving(f3), "F3 move underway");
        }

        match.AdvanceDecisionTiming(duringGrace ? .25f : decision.remaining);
        Assert.That(decision.expired, Is.True);
        Assert.That(match.DecisionTiming.HoldsMatchClock, Is.EqualTo(!movementStarted));
        if (movementStarted)
        {
            yield return Until(() => !IsFinalThirdMoving(f3), "F3 move completes");
            Assert.That(mover.currentHex, Is.EqualTo(target));
            yield return Until(() =>
            {
                match.RefreshDecisionTiming();
                return match.DecisionTiming.Current?.id == decision.id;
            }, "remaining F3 moves retain the expired allowance");
            match.AdvanceDecisionTiming(0f);
        }

        match.AdvanceDecisionTiming(duringGrace ? 0f : .5f);
        yield return Until(() =>
        {
            match.RefreshDecisionTiming();
            return match.DecisionTiming.Current?.kind == DecisionKind.FinalThirdDefensiveMovement;
        }, "expired attacking F3 gives way to defense");
        Assert.That(mover.currentHex, Is.EqualTo(movementStarted ? target : origin));
        Assert.That(spare.currentHex, Is.EqualTo(spareOrigin));
        Assert.That(match.DecisionTiming.HoldsMatchClock, Is.False);
    }
    private static bool IsFinalThirdMoving(FinalThirdManager manager)
        => (bool)typeof(FinalThirdManager).GetField("isMovingToken", Private).GetValue(manager);
    public IEnumerator RunExperiencedLongKeeperPreview(int side)
    {
        Board(side);
        match.difficulty_level = 3;
        Place(awayGK, Hex(14 * side, -4));
        var rush = longBall.HandleGKLongBallMove();
        Assert.That(rush.MoveNext(), Is.True, "keeper can choose a destination");
        var destinations = longBall.OnlineGoalkeeperDestinations;
        Assert.That(destinations.Length, Is.GreaterThan(1));
        Assert.That(grid.highlightedHexes, Is.EquivalentTo(destinations));
        Assert.That(destinations.All(hex => hex.HighlightReason == "PaceAvailable"), Is.True);

        var hovered = destinations[0];
        Invoke(longBall, "OnHoverReceived", null, hovered);
        Assert.That(hovered.HighlightReason, Is.EqualTo("MovementDestinationHover"));
        Invoke(longBall, "OnHoverReceived", null, destinations[1]);
        Assert.That(hovered.HighlightReason, Is.EqualTo("PaceAvailable"));
        Assert.That(destinations[1].HighlightReason, Is.EqualTo("MovementDestinationHover"));
        yield break;
    }
    public IEnumerator RunExperiencedPassHover(string action)
    {
        Board(1);
        match.difficulty_level = 3;
        Place(attacker, Hex(0));
        Place(defender, Hex(-10, 8));
        Place(Token("Receiver", true, false, 10), Hex(6));
        ball.PlaceAtCell(attacker.currentHex);
        match.SetLastToken(attacker);
        match.currentState = action == "F" ? MatchManager.GameState.EndOfStandardPass : MatchManager.GameState.EndOfMovementPhase;
        match.RefreshAvailableActionsForCurrentState();
        Subscribe(ground);
        Subscribe(ftp);
        Subscribe(high);
        Subscribe(longBall);
        LegacyKey(action);
        var target = action switch
        {
            "P" => ground.GetLegalGroundPassTargetsForDecisionPreview().First(),
            "F" => ftp.GetLegalFirstTimePassTargetsForDecisionPreview().First(),
            "C" => high.GetLegalOnlineHighPassTargets().First(),
            "L" => longBall.GetLegalOnlineLongPassTargets().First(),
            _ => throw new System.ArgumentException(nameof(action))
        };

        input.hoveredHex = target;
        Invoke(input, "RefreshExperiencedPassHover");
        Assert.That(IsLocalOrangeHover(target), Is.True);
        input.hoveredHex = null;
        Invoke(input, "RefreshExperiencedPassHover");
        Assert.That(IsLocalOrangeHover(target), Is.False);
        yield break;
    }

    public IEnumerator RunExperiencedOnlinePassHover(string action)
    {
        Board(1);
        match.difficulty_level = 3;
        var target = Hex(6);
        var publication = new OnlineGroundPassState
        {
            owner = "Home", stage = "target", revision = 2,
            legalActions = new[] { action + ":6:0" }
        };

        OnlineBoardInput BoardInput(OnlineTeam team)
        {
            var board = Add<OnlineGroundPassBoard>();
            board.liveFullRoom = true;
            board.localTeam = team;
            board.match = match;
            board.grid = grid;
            board.tokens = match.playerTokenManager.allTokens.ToArray();
            board.controls = Add<OnlineGroundPassControls>();
            board.controls.Configure(team);
            board.controls.Display(publication);
            var view = Add<OnlineBoardInput>();
            view.board = board;
            view.samplePhysicalInput = false;
            view.enabled = true;
            view.Display(publication);
            return view;
        }

        var sender = BoardInput(OnlineTeam.Home);
        var receiver = BoardInput(OnlineTeam.Away);
        Invoke(sender, "PresentTargetHover", target);
        Assert.That(IsLocalOrangeHover(target), Is.True);
        var pointer = new OnlineRoomPointer();
        Invoke(sender, "CapturePointerHover", pointer);
        Assert.That(pointer.targetRevision, Is.EqualTo(publication.revision));
        Assert.That(pointer.targetX, Is.EqualTo(6));
        Invoke(sender, "PresentTargetHover", new object[] { null });

        Invoke(receiver, "PresentPeerHover", pointer);
        Assert.That((bool)typeof(HexCell).GetField("remoteGoalHover", Private).GetValue(target), Is.True);
        Invoke(receiver, "PresentPeerHover", new object[] { null });
        Assert.That((bool)typeof(HexCell).GetField("remoteGoalHover", Private).GetValue(target), Is.False);
        yield break;
    }

    public IEnumerator RunExperiencedHeaderTargets()
    {
        Board(1);
        match.difficulty_level = 3;
        var header = match.shotManager.headerManager;
        header.isActivated = true;
        header.isWaitingForHeaderTargetSelection = true;
        Invoke(header, "HighlightHexesForHeader", attacker.currentHex, 3);
        var target = grid.highlightedHexes.First();
        Assert.That(target.HighlightReason, Is.Null);
        Subscribe(header);
        Invoke(input, "ApplyHoverTarget", null, target, false);
        Assert.That(target.HighlightReason, Is.EqualTo("HeaderTargetHover"));
        Invoke(input, "ClearHover");
        Assert.That(target.HighlightReason, Is.Null);
        yield break;
    }

    private static bool IsLocalOrangeHover(HexCell target)
        => (bool)typeof(HexCell).GetField("localGoalHover", Private).GetValue(target);
}
