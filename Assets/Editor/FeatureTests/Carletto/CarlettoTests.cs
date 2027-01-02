using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>Carletto's first round: draft and line-up, ending the half, and the opponents' best finisher.</summary>
[Category("Carletto")]
public sealed partial class CarlettoTests : GafferMoments
{
    private static QuickManager Manager(int generation) => new(new ManagerTactics { name = "Tested", generation = generation }, 1) { explains = true };

    [Test]
    public void HeIsTheThirdManager()
    {
        Assert.That(AIManager.Gaffers[ManagerTactics.Carletto - 1], Is.EqualTo("Carletto"));
        Assert.That(AIManager.GafferGeneration(" carletto "), Is.EqualTo(ManagerTactics.Carletto));
        Assert.That(AIManager.IsCodexTacticianPersonaName("Carletto"), Is.True);
    }

    // ---- Draft and line-up ----

    private static Player Man(string name, int pace, int dribbling, int heading, int highPass, int resilience, int shooting, int tackling) => new(new Dictionary<string, string>
    {
        ["Name"] = name, ["Nationality"] = "", ["Type"] = "TableTopia", ["Pace"] = pace.ToString(), ["Dribbling"] = dribbling.ToString(), ["Heading"] = heading.ToString(),
        ["HighPass"] = highPass.ToString(), ["High Pass"] = highPass.ToString(), ["Resilience"] = resilience.ToString(), ["Shooting"] = shooting.ToString(), ["Tackling"] = tackling.ToString()
    });

    private static DraftDecisions.DraftContext Table(IEnumerable<Player> visible, IEnumerable<Player> own = null, IEnumerable<Player> theirs = null)
        => new(visible, own, "Away", 1, 7, 2, 24) { RivalPlayers = (theirs ?? new Player[0]).ToList() };

    /// <summary>The squad Ted Lasso had against the owner on 30 December 2026.</summary>
    private static List<Player> TedsSquad() => new()
    {
        Man("Ferraro", 6, 2, 4, 4, 5, 3, 4), Man("Sang", 5, 2, 4, 6, 6, 1, 5), Man("Denier", 4, 1, 5, 6, 5, 2, 6), Man("Petersen", 4, 2, 4, 5, 6, 2, 6),
        Man("Delgado", 5, 4, 4, 5, 5, 2, 3), Man("Ulisses", 5, 3, 2, 6, 4, 5, 2), Man("Manolis", 4, 2, 5, 6, 6, 3, 5), Man("Dionte", 4, 2, 6, 4, 5, 3, 4),
        Man("Cuzman", 4, 4, 3, 5, 6, 5, 3), Man("Moriuchi", 6, 3, 2, 6, 5, 3, 1), Man("Poulsen", 4, 5, 2, 5, 4, 4, 1), Man("Volkova", 4, 3, 5, 4, 5, 3, 4),
        Man("Bertans", 4, 4, 3, 4, 4, 5, 2), Man("Gowman", 4, 2, 5, 4, 4, 4, 3)
    };

    [Test]
    public void TheGoodDribblerPlaysAndTedLeavesHimOut()
    {
        var eleven = DraftDecisions.BuildCarlettoStarters(TedsSquad());
        TestContext.WriteLine(string.Join(", ", eleven.Select(a => $"{a.JerseyNumber} {a.Player.Name}")));
        Assert.That(eleven.Select(a => a.JerseyNumber), Is.EquivalentTo(Enumerable.Range(2, 10)));
        Assert.That(eleven.Select(a => a.Player.Name), Does.Contain("Poulsen").And.Contain("Denier").And.Contain("Petersen").And.Contain("Dionte"));
        Assert.That(DraftDecisions.BuildSophisticatedStarterAssignments(TedsSquad()).Select(a => a.Player.Name), Does.Not.Contain("Poulsen"));
    }

    [Test]
    public void HeTakesTheDribblerWhenOneIsFoundAndTheQuickerOfTwo()
    {
        var soares = Man("Soares", 5, 5, 3, 6, 4, 4, 1);
        var poulsen = Man("Poulsen", 4, 5, 2, 5, 4, 4, 1);
        var others = new[] { Man("Manolis", 4, 2, 5, 6, 6, 3, 5), Man("Ferraro", 6, 2, 4, 4, 5, 3, 4) };
        string Pick(params Player[] table) => DraftDecisions.ChooseCarlettoOutfielder(Table(table)).SelectedPlayer.Name;
        Assert.That(Pick(others[0], poulsen, others[1]), Is.EqualTo("Poulsen"));
        Assert.That(Pick(poulsen, soares, others[0], others[1]), Is.EqualTo("Soares"));
    }

    [Test]
    public void TheDribblerWhoShootsIsTheNumberTen()
    {
        var squad = TedsSquad();
        squad.Add(Man("Gortz", 4, 5, 4, 6, 5, 5, 2));
        Assert.That(DraftDecisions.BuildCarlettoStarters(squad).Single(a => a.Player.Name == "Gortz").JerseyNumber, Is.EqualTo(10));
    }

    [Test]
    public void ADribblerIsWorthMoreAgainstManyTacklers()
    {
        var poulsen = Man("Poulsen", 4, 5, 2, 5, 4, 4, 1);
        float Own(params int[] tackling) => DraftDecisions.CarlettoScores(Table(new[] { poulsen }, null,
            tackling.Select((value, i) => Man("T" + i, 4, 2, 3, 4, 5, 2, value)))).Single().own;
        Assert.That(Own(5, 6, 5), Is.GreaterThan(Own(5, 3, 2)));
    }

    [TestCase("shooting")] [TestCase("heading")] [TestCase("tackling")] [TestCase("dribbling")] [TestCase("pace")]
    public void ASixCountsMoreThanOnePointMore(string attribute)
    {
        Player With(int value)
        {
            var man = Man("Somebody", 4, 3, 3, 4, 4, 3, 3);
            if (attribute == "shooting") man.Shooting = value;
            else if (attribute == "heading") man.Heading = value;
            else if (attribute == "tackling") man.Tackling = value;
            else if (attribute == "dribbling") man.Dribbling = value;
            else man.Pace = value;
            return man;
        }
        float Worth(int value) => DraftDecisions.CarlettoScores(Table(new[] { With(value) })).Single().own;
        Assert.That(Worth(6), Is.GreaterThan(Worth(5) + 1f));
        // From 3 to 4 nothing special happens, so a six has to bring more than that step.
        Assert.That(Worth(6) - Worth(5), Is.GreaterThan(Worth(4) - Worth(3)));
    }

    [Test]
    public void HeKeepsAPlayerFromTheOtherManagerWhenThatIsWorthMore()
    {
        // Both teams are complete. Only the other one has no dribbler, and for the own team the two players are nearly the same.
        var own = TedsSquad().Take(10).Append(Man("Baez", 5, 5, 5, 6, 3, 5, 3)).Append(Man("Terto", 5, 5, 4, 5, 4, 5, 2)).Append(Man("Soares", 5, 5, 3, 6, 4, 4, 1)).ToList();
        var theirs = TedsSquad().Where(player => player.Dribbling < 5).ToList();
        var poulsen = Man("Wilson", 4, 5, 2, 5, 4, 4, 1);
        var plain = Man("Kerr", 5, 3, 3, 5, 5, 3, 3);
        var scores = DraftDecisions.CarlettoScores(Table(new[] { plain, poulsen }, own, theirs));
        foreach (var (player, mine, denied, value) in scores) TestContext.WriteLine($"{player.Name}: own {mine}, denied {denied}, value {value}");
        Assert.That(scores.Single(s => s.player == poulsen).denied, Is.GreaterThan(5f));
        Assert.That(DraftDecisions.ChooseCarlettoOutfielder(Table(new[] { plain, poulsen }, own, theirs)).SelectedPlayer, Is.EqualTo(poulsen));
    }

    [Test]
    public void OverManyDraftsHeHasADribblerAlmostAlways()
    {
        var pool = Resources.Load<TextAsset>("outfield_players").text.Split('\n').Skip(1).Select(line => line.Trim().Split(','))
            .Where(c => c.Length > 9 && c[9] == "TableTopia").Select(c => { int N(int i) => int.Parse(c[i]); return Man(c[0], N(2), N(3), N(4), N(5), N(6), N(7), N(8)); }).ToList();
        Assert.That(pool, Has.Count.EqualTo(96));
        const int drafts = 40;
        var starts = new int[2];
        var sixes = new int[2];
        int offered = 0, withHim = 0;
        for (int seed = 0; seed < drafts; seed++)
        {
            var random = new System.Random(seed);
            var cards = pool.OrderBy(_ => random.Next()).Take(28).ToList();
            var squads = new[] { new List<Player>(), new List<Player>() };
            for (int batch = 0; batch < 7; batch++)
            {
                var table = cards.Skip(batch * 4).Take(4).ToList();
                for (int pick = 0; pick < 4; pick++)
                {
                    int team = (pick + batch + seed) % 2;
                    var context = new DraftDecisions.DraftContext(table, squads[team], team == 0 ? "Home" : "Away", batch + 1, 7, 4 - pick, 24 - batch * 4) { RivalPlayers = squads[1 - team] };
                    var chosen = (team == 0 ? DraftDecisions.ChooseCarlettoOutfielder(context) : DraftDecisions.ChooseOutfielder(DraftDecisions.DraftProfile.Sophisticated, context)).SelectedPlayer;
                    Assert.That(table.Remove(chosen), Is.True);
                    squads[team].Add(chosen);
                }
            }
            var elevens = new[] { DraftDecisions.BuildCarlettoStarters(squads[0]), DraftDecisions.BuildSophisticatedStarterAssignments(squads[1]) };
            for (int team = 0; team < 2; team++)
            {
                Assert.That(elevens[team], Has.Count.EqualTo(10));
                starts[team] += elevens[team].Count(a => a.Player.Dribbling >= 5);
                sixes[team] += elevens[team].Count(a => new[] { a.Player.Pace, a.Player.Dribbling, a.Player.Heading, a.Player.Shooting, a.Player.Tackling }.Max() >= 6);
            }
            if (!cards.Any(player => player.Dribbling >= 5)) continue;
            offered++;
            if (elevens[0].Any(a => a.Player.Dribbling >= 5)) withHim++;
        }
        TestContext.WriteLine($"{drafts} drafts. Good dribblers who start: Carletto {starts[0]}, the others' draft {starts[1]}. Starters with a six: {sixes[0]} and {sixes[1]}. With a dribbler {withHim} of {offered}.");
        Assert.That(withHim, Is.GreaterThanOrEqualTo(offered * 95 / 100));
        Assert.That(starts[0], Is.GreaterThan(starts[1]));
        Assert.That(sixes[0], Is.GreaterThanOrEqualTo(sixes[1]));
    }

    [Test]
    public void OnlyCarlettoDraftsThisWay()
    {
        bool Own(string manager) => AIManager.DraftsLikeCarletto(new GameSettings { awayRoomPersona = manager, homeRoomPersona = "AskHuman" }, "Away");
        Assert.That(Own("Carletto"), Is.True);
        Assert.That(Own("Ted Lasso") || Own("Mike Bassett") || Own("AskHuman") || Own(null), Is.False);
        Assert.That(AIManager.DraftsLikeCarletto(new GameSettings { awayRoomPersona = "Carletto", homeRoomPersona = "AskHuman" }, "Home"), Is.False);
    }

    // ---- Ending the half ----

    /// <summary>Stoppage time on a real board. The CPU is the away team and attacks to the left when side is 1.</summary>
    private void AddedTime(int side, bool cpuAttacks, (int x, int z) ball, int actions, int cpuGoals = 0, int personGoals = 0, int half = 1, string places = Spread)
    {
        Moment(side, cpuAttacks, ball, places, LiveSquads);
        var match = board.match;
        match.gameData.gameSettings.numberOfHalfs = 2;
        match.gameData.stats.awayTeamStats.totalGoals = cpuGoals;
        match.gameData.stats.homeTeamStats.totalGoals = personGoals;
        match.currentHalf = half;
        match.isHalfExpired = match.extraActionsDetermined = true;
        match.extraActionsRemaining = actions;
    }

    // Nobody of the away team is near the home box on the left.
    private const string Spread = "H1:-16,0 H2:-8,-8 H3:-8,8 H4:-8,-3 H5:-8,3 H6:-3,0 H7:2,8 H8:0,2 H9:5,0 H10:2,-2 H11:2,-8 "
        + "A1:16,0 A2:8,-8 A3:8,8 A4:9,3 A5:9,-3 A6:4,1 A7:1,-10 A8:3,4 A9:-1,3 A10:1,-4 A11:1,10";

    [Test]
    public void WithTheBallHeOffersOnlyWhenAGoalIsOutOfReach([Values(1, -1)] int side)
    {
        // On the edge of the own box. One action is a pass at most, two are enough for a pass and a header.
        AddedTime(side, true, (9, 3), 1);
        Assert.That(Manager(ManagerTactics.Carletto).OffersToEndTheHalf(board.match, false), Is.True);
        AddedTime(side, true, (1, -4), 2);
        Assert.That(Manager(ManagerTactics.Carletto).OffersToEndTheHalf(board.match, false), Is.False);
        // A shot is possible from where the ball is.
        AddedTime(side, true, (-13, 0), 1, places: Spread.Replace("A9:-1,3", "A9:-13,0"));
        Assert.That(Manager(ManagerTactics.Carletto).OffersToEndTheHalf(board.match, false), Is.False);
    }

    [Test]
    public void InTheLastActionAHeaderNeedsSomebodyInTheBox([Values(1, -1)] int side)
    {
        AddedTime(side, true, (1, -4), 1);
        Assert.That(Manager(ManagerTactics.Carletto).OffersToEndTheHalf(board.match, false), Is.True);
        AddedTime(side, true, (1, -4), 1, places: Spread.Replace("A9:-1,3", "A9:-12,0"));
        Assert.That(Manager(ManagerTactics.Carletto).OffersToEndTheHalf(board.match, false), Is.False);
    }

    [Test]
    public void WithoutTheBallHeAcceptsWhenHeCannotWinItAndScore([Values(1, -1)] int side)
    {
        AddedTime(side, false, (2, -2), 1);
        Assert.That(Manager(ManagerTactics.Carletto).AcceptsTheEnd(board.match, false), Is.True, "the last action is theirs");
        AddedTime(side, false, (2, -2), 2);
        Assert.That(Manager(ManagerTactics.Carletto).AcceptsTheEnd(board.match, false), Is.True, "one action left after winning it, and nobody in the box");
        AddedTime(side, false, (2, -2), 3);
        Assert.That(Manager(ManagerTactics.Carletto).AcceptsTheEnd(board.match, false), Is.False, "two actions are enough");
    }

    [TestCase(1, 0, 2, true)]
    [TestCase(1, 0, 4, true)]
    [TestCase(1, 0, 1, false)]
    [TestCase(1, 0, 3, false)]
    [TestCase(1, 1, 2, false)]
    [TestCase(0, 1, 2, false)]
    public void AheadInTheLastHalfHeAlwaysTakesTheWin(int goals, int against, int half, bool ends)
    {
        AddedTime(1, false, (2, -2), 5, goals, against, half);
        Assert.That(Manager(ManagerTactics.Carletto).AcceptsTheEnd(board.match, false), Is.EqualTo(ends));
        AddedTime(1, true, (1, -4), 5, goals, against, half);
        Assert.That(Manager(ManagerTactics.Carletto).OffersToEndTheHalf(board.match, false), Is.EqualTo(ends));
    }

    [Test]
    public void MikeAndTedDecideToPlayOn([Values(ManagerTactics.MikeBassett, ManagerTactics.TedLasso)] int generation)
    {
        AddedTime(1, true, (9, 3), 1, 1, 0, 2);
        Assert.That(Manager(generation).OffersToEndTheHalf(board.match, false), Is.False);
        AddedTime(1, false, (2, -2), 1, 1, 0, 2);
        Assert.That(Manager(generation).AcceptsTheEnd(board.match, false), Is.False);
    }

    // ---- The best finisher ----

    private const string LiveSquads = "H1:5,1,0,0,4,0,5,6,2 H2:5,2,5,4,6,2,0,0,0 H3:6,1,3,5,4,1,0,0,0 H4:5,1,5,3,5,4,0,0,0 H5:5,3,4,5,5,3,0,0,0 H6:5,2,3,3,4,3,0,0,0 H7:4,5,2,3,4,5,0,0,0 H8:4,4,1,6,5,4,0,0,0 H9:4,2,1,4,4,6,0,0,0 H10:5,5,1,3,6,4,0,0,0 H11:5,5,3,5,6,5,0,0,0 "
        + "A1:6,1,0,0,3,0,4,6,5 A2:6,2,4,4,4,3,0,0,0 A3:5,2,5,4,6,1,0,0,0 A4:4,1,6,5,6,2,0,0,0 A5:4,2,6,4,5,2,0,0,0 A6:5,4,3,4,5,2,0,0,0 A7:5,3,2,2,6,5,0,0,0 A8:4,2,5,5,6,3,0,0,0 A9:4,2,4,6,4,3,0,0,0 A10:4,4,3,3,5,5,0,0,0 A11:6,3,1,2,6,3,0,0,0";

    // 30 December 2026, added time of the first half, turned round so that the owner attacks to the right. Mbenga (H9) scored his third goal from here.
    private const string MbengaWaits = "H1:-12,0 H2:-3,7 H3:-8,-4 H4:-8,5 H5:-8,1 H6:3,-5 H7:2,-8 H8:2,1 H9:8,0 H10:-2,8 H11:7,5 A1:14,2 A2:-3,11 A3:6,-8 A4:10,2 A5:6,6 A6:-3,8 A7:-7,11 A8:0,-3 A9:-4,-1 A10:-8,7 A11:-2,-8";

    private int NearestTo(string shirt) => players.Values.Where(p => !p.isHomeTeam && !p.IsGoalKeeper)
        .Min(p => TacticalBoard.Distance(p.GetCurrentHex(), players[shirt].GetCurrentHex()));

    private float Threat(int generation)
        => new TacticalBoard(board.match, new ManagerTactics { generation = generation }).FinisherThreat(null, null);

    private bool Offside(string shirt) => new TacticalBoard(board.match, new ManagerTactics { generation = ManagerTactics.Carletto }).Find(players[shirt]).offside;

    [Test]
    public void TheLineStepsUpAndMbengaIsOffside([Values(1, -1)] int side)
    {
        Moment(side, false, (-3, 7), MbengaWaits, LiveSquads);
        float before = Threat(ManagerTactics.Carletto);
        Assert.That(Offside("H9"), Is.False);
        MovementPhase(Manager(ManagerTactics.Carletto), 5, false);
        float after = Threat(ManagerTactics.Carletto);
        TestContext.WriteLine($"threat {before:0.000} to {after:0.000}, nearest {NearestTo("H9")}, offside {Offside("H9")}");
        Assert.That(Offside("H9") || NearestTo("H9") <= 1, Is.True);
        Assert.That(after, Is.LessThan(before * .6f));
    }

    // The same match, 04:01: Denier (A4) stood next to Mbenga, and Ted sent him four hexes away.
    private const string DenierMarksMbenga = "H1:-16,0 H2:-6,-8 H3:-6,7 H4:-7,2 H5:-11,-6 H6:0,-6 H7:6,-11 H8:4,-4 H9:7,-3 H10:0,1 H11:7,2 A1:14,-1 A2:7,7 A3:7,-9 A4:7,-4 A5:7,5 A6:4,3 A7:1,8 A8:1,-6 A9:-7,-1 A10:-4,3 A11:-11,-4";

    [Test]
    public void TheMarkerStaysWithMbenga([Values(1, -1)] int side)
    {
        var nearest = new Dictionary<int, int>();
        foreach (int generation in new[] { ManagerTactics.TedLasso, ManagerTactics.Carletto })
        {
            Moment(side, false, (-6, -8), DenierMarksMbenga, LiveSquads);
            float before = Threat(generation);
            MovementPhase(Manager(generation), 5, false);
            nearest[generation] = NearestTo("H9");
            TestContext.WriteLine($"generation {generation}: threat {before:0.000} to {Threat(generation):0.000}, nearest to Mbenga {nearest[generation]}, offside {Offside("H9")}");
        }
        Assert.That(nearest[ManagerTactics.Carletto], Is.LessThanOrEqualTo(1));
    }

    [Test]
    public void ARunnerWithTheBallPutsAWaitingFinisherOnside([Values(1, -1)] int side)
    {
        // Mbenga stands behind the line. The winger with the ball can carry it level with him, or is too far away for that.
        const string line = "H1:-16,0 H2:-8,-8 H3:-8,8 H4:-8,-3 H5:-8,3 H6:-3,0 H7:-4,8 H8:0,2 H9:9,0 H10:-2,-2 "
            + "A1:16,0 A2:6,-8 A3:6,6 A4:6,3 A5:6,-3 A6:2,1 A7:-1,-10 A8:1,4 A9:-3,3 A10:-1,-4 A11:-3,10 ";
        Moment(side, false, (5, -9), line + "H11:5,-9", LiveSquads);
        float near = Threat(ManagerTactics.Carletto);
        Moment(side, false, (-1, -9), line + "H11:-1,-9", LiveSquads);
        float far = Threat(ManagerTactics.Carletto);
        TestContext.WriteLine($"near {near:0.000}, far {far:0.000}");
        Assert.That(near, Is.GreaterThan(3f * far));
    }

    // ---- Free kicks ----

    private static RoomActionCandidate SetUp(PlayerToken player, HexCell hex) => new() { manager = nameof(FreeKickManager), actionType = RoomActionType.FreeKick, targetHex = hex,
        step = hex == null ? RoomDecisionStep.ChooseActor : RoomDecisionStep.ChooseTarget, actor = player, targetToken = hex == null ? player : null, isExecutableNow = true };

    // The CPU attacks to the left in its own matches. H9, A9: shooting 6. The ball is four hexes outside the box, the furthest place a shot is allowed from.
    private const string BeforeTheFreeKick = "H1:-16,1 H2:-12,-8 H3:-12,8 H4:-12,-3 H5:-12,3 H6:-3,0 H7:2,8 H8:0,2 H9:5,0 H10:2,-2 H11:2,-8 "
        + "A1:16,0 A2:8,-8 A3:8,8 A4:9,3 A5:9,-3 A6:2,1 A7:0,-7 A8:3,4 A9:-4,4 A10:-2,-4 A11:-1,8";
    private static readonly (int x, int z) KickOnTheLeft = (-8, 0), KickOnTheRight = (8, 0);

    private void FreeKick(int side, bool cpuAttacks, string places, MatchManager.GameState state, string squads = LiveSquads, (int x, int z)? from = null)
    {
        Moment(side, cpuAttacks, from ?? (cpuAttacks ? KickOnTheLeft : KickOnTheRight), places, squads);
        board.match.freeKickManager.isActivated = true;
        board.match.freeKickManager.isCornerKick = false;
        board.match.currentState = state;
    }

    private void Place(QuickManager manager, string team, int moves, ref long situation)
    {
        var ball = board.ball.GetCurrentHex();
        var waiting = players.Where(p => p.Key[0] == team[0] && p.Key != team + "1" && p.Value.GetCurrentHex() != ball).Select(p => p.Value).ToList();
        for (int move = 0; move < moves; move++)
        {
            var player = Choose(manager, waiting.Select(p => SetUp(p, null)), ++situation).actor;
            var free = board.grid.cells.Cast<HexCell>().Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.GetOccupyingToken() == null
                && (player.isAttacker || TacticalBoard.Distance(hex, ball) > 2));
            board.Place(player, Choose(manager, free.Select(hex => SetUp(player, hex)), ++situation).targetHex);
            waiting.Remove(player);
            TestContext.WriteLine($"{player.name} (shoots {player.shooting}, high pass {player.highPass}, heads {player.heading}, pace {player.pace}) to {Real(player.GetCurrentHex())}");
        }
    }

    // His own team with a 6 in shooting, a 6 in high passing and a 6 in heading.
    private const string FreeKickSquads = "H1:4,0,0,0,4,0,4,4,4 H2:5,3,4,4,4,3,0,0,0 H3:5,3,4,4,4,3,0,0,0 H4:4,2,5,5,4,2,0,0,0 H5:4,2,6,5,4,2,0,0,0 H6:4,3,4,4,4,3,0,0,0 H7:5,4,2,3,4,4,0,0,0 H8:4,3,4,4,5,3,0,0,0 H9:4,2,2,5,3,6,0,0,0 H10:4,5,2,3,6,4,0,0,0 H11:6,4,2,3,4,4,0,0,0 "
        + "A1:4,0,0,0,4,0,4,4,4 A2:5,3,4,3,4,3,0,0,0 A3:5,3,4,3,4,3,0,0,0 A4:4,2,5,6,4,2,0,0,0 A5:4,2,6,5,4,2,0,0,0 A6:4,3,4,3,4,3,0,0,0 A7:5,4,2,3,4,5,0,0,0 A8:4,3,4,3,6,3,0,0,0 A9:4,2,2,4,3,6,0,0,0 A10:5,5,2,2,4,4,0,0,0 A11:6,4,2,3,4,3,0,0,0";

    [Test]
    public void TheSixInShootingTakesIt([Values(1, -1)] int side)
    {
        FreeKick(side, true, BeforeTheFreeKick, MatchManager.GameState.FreeKickDefineKicker, FreeKickSquads);
        Assert.That(board.ball.GetCurrentHex().CanShootFrom, Is.True, "the kick can go at goal");
        var kick = board.match.freeKickManager;
        kick.isWaitingForKickerSelection = true;
        var carletto = Manager(ManagerTactics.Carletto);
        Assert.That(Choose(carletto, players.Where(p => p.Key[0] == 'A' && p.Key != "A1").Select(p => SetUp(p.Value, null))).actor, Is.EqualTo(players["A9"]));
    }

    [Test]
    public void TooFarOutForAShotTheBestHighPasserTakesIt([Values(1, -1)] int side)
    {
        FreeKick(side, true, BeforeTheFreeKick, MatchManager.GameState.FreeKickDefineKicker, FreeKickSquads, (-7, 0));
        Assert.That(board.ball.GetCurrentHex().CanShootFrom, Is.False);
        board.match.freeKickManager.isWaitingForKickerSelection = true;
        Assert.That(Choose(Manager(ManagerTactics.Carletto), players.Where(p => p.Key[0] == 'A' && p.Key != "A1").Select(p => SetUp(p.Value, null))).actor, Is.EqualTo(players["A8"]));
    }

    [Test]
    public void TwoTakersHeadersAndAShooterTakeTheirPlaces([Values(1, -1)] int side)
    {
        FreeKick(side, true, BeforeTheFreeKick.Replace("A9:-4,4", "A9:-8,0"), MatchManager.GameState.FreeKickAtt1, FreeKickSquads);
        long situation = 0;
        Place(Manager(ManagerTactics.Carletto), "A", 7, ref situation);
        var ball = board.ball.GetCurrentHex();
        var now = new TacticalBoard(board.match, new ManagerTactics { generation = ManagerTactics.Carletto });
        Assert.That(TacticalBoard.Distance(players["A8"].GetCurrentHex(), ball), Is.EqualTo(1), "the high passer over the ball too");
        foreach (string header in new[] { "A4", "A5" })
            {
            bool runs = board.grid.cells.Cast<HexCell>().Any(hex => hex != null && hex.CanHeadFrom && hex.coordinates.x * -side > 0
                && TacticalBoard.Distance(hex, players[header].GetCurrentHex()) <= 3 && TacticalBoard.Distance(hex, ball) <= 15);
            Assert.That(runs && !now.Find(players[header]).offside, Is.True, header + " is onside and runs onto a high pass");
        }
        Assert.That(new[] { "A7", "A10" }.Any(shooter => now.PassChanceByTheRules(players[shooter].GetCurrentHex()) > .6f && !now.Find(players[shooter]).offside
            && Real(players[shooter].GetCurrentHex()).x - players[shooter].pace <= -12), Is.True, "a short pass to somebody who reaches the box");
        Assert.That(players.Count(p => p.Key[0] == 'A' && p.Key != "A1" && Real(p.Value.GetCurrentHex()).x >= -4), Is.GreaterThanOrEqualTo(2), "two stay behind");
    }

    private static RoomActionCandidate[] Kicks() => new[] { Key("P", RoomActionType.GroundPass), Key("C", RoomActionType.HighPass), Key("L", RoomActionType.LongBall), Key("S", RoomActionType.Shot) };

    [TestCase(1, "S")] [TestCase(-1, "S")] [TestCase(1, "P")] [TestCase(-1, "P")] [TestCase(1, "C")] [TestCase(-1, "C")]
    public void TheKickGoesWhereTheDefenceLeavesRoom(int side, string key)
    {
        bool wall = key != "S";
        // Without a wall: the shot. With one, the headers and two shooters out wide are free, and a short pass to a shooter is best. Without those: the cross.
        string defence = wall ? "H1:-17,0 H4:-11,0 H5:-11,-2 H6:-11,1 H7:-12,-1 H8:-12,2 H2:-12,-10 H3:-12,10 " : "H1:-17,4 H4:-13,-5 H5:-13,5 H2:-13,-7 H3:-13,7 H6:-3,0 H7:2,8 H8:0,2 ";
        string shooter = wall ? "A8:-8,0 A9:-8,1" : "A9:-8,0 A8:-8,1";
        FreeKick(side, true, defence + "H9:5,0 H10:2,-2 H11:2,-8 A1:16,0 A2:4,-8 A3:4,8 A6:2,1 A11:-1,8 A4:-12,-5 A5:-12,6 " + (key == "C" ? "A7:5,6 A10:5,-6 " : "A7:-9,7 A10:-9,-7 ") + shooter,
            MatchManager.GameState.FreeKickExecution, FreeKickSquads);
        Assert.That(Choose(Manager(ManagerTactics.Carletto), Kicks()).key, Is.EqualTo(key));
    }

    [Test]
    public void AWallTakesTheShotAndTheHeadersAreMarked([Values(1, -1)] int side)
    {
        const string attack = "H1:-16,0 H2:-2,-8 H3:-2,8 H4:11,-2 H5:11,2 H6:0,0 H7:9,7 H8:-3,2 H9:8,0 H10:8,1 H11:9,-7 "
            + "A1:17,2 A2:12,-9 A3:12,9 A4:12,4 A5:12,-5 A6:2,1 A7:0,-7 A8:3,4 A9:-4,4 A10:-2,-4 A11:-1,8";
        FreeKick(side, false, attack, MatchManager.GameState.FreeKickDef1, FreeKickSquads);
        float Shot() => new TacticalBoard(board.match, new ManagerTactics { generation = ManagerTactics.Carletto }).FreeKickShot(players["H9"], null, null);
        float before = Shot();
        long situation = 0;
        Place(Manager(ManagerTactics.Carletto), "A", 6, ref situation);
        float after = Shot();
        TestContext.WriteLine($"shot {before:0.000} to {after:0.000}");
        Assert.That(before, Is.GreaterThan(.1f));
        Assert.That(after, Is.LessThan(before * .7f));
        foreach (string header in new[] { "H4", "H5" }) Assert.That(NearestTo(header), Is.LessThanOrEqualTo(2), "somebody jumps with " + header);
    }

    [Test]
    public void TheGoalkeeperGoesToTheMiddleOfTheGoalLine([Values(1, -1)] int side)
    {
        const string attack = "H1:-16,0 H9:8,0 H10:8,1 A1:15,4 A4:12,4 A5:12,-5";
        FreeKick(side, false, attack, MatchManager.GameState.FreeKickDefGK1, FreeKickSquads);
        var carletto = Manager(ManagerTactics.Carletto);
        var keeper = players["A1"];
        var skip = new RoomActionCandidate { manager = nameof(FreeKickManager), actionType = RoomActionType.FreeKick, step = RoomDecisionStep.InterruptionChoice, key = "X", actor = keeper, isExecutableNow = true };
        Assert.That(Choose(carletto, new[] { skip, SetUp(keeper, null) }, 1).actor, Is.EqualTo(keeper));
        Assert.That(carletto.Choose(board.match, false, new List<RoomActionCandidate> { skip, SetUp(keeper, null) }, 2).key, Is.Not.EqualTo("X"));
        var free = board.grid.cells.Cast<HexCell>().Where(hex => hex != null && !hex.isOutOfBounds && hex.isInGoal == 0 && hex.GetOccupyingToken() == null);
        Assert.That(Real(Choose(carletto, free.Select(hex => SetUp(keeper, hex)).Append(skip), 3).targetHex), Is.EqualTo((18, 0)));
    }
}
