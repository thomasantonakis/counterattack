using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class RestartTakerEditorTests
{
    private GameObject root;
    private MatchManager previousMatch;
    private MatchManager match;
    private HexGrid grid;
    private Ball ball;
    private PlayerToken keeper;
    private PlayerToken outfielder;

    [SetUp]
    public void SetUp()
    {
        previousMatch = MatchManager.Instance;
        root = new GameObject("Restart taker fixture");
        root.SetActive(false);
        match = root.AddComponent<MatchManager>();
        MatchManager.Instance = match;
        match.playerTokenManager = root.AddComponent<PlayerTokenManager>();
        grid = root.AddComponent<HexGrid>();
        grid.cells = new HexCell[grid.GridWidth, grid.GridHeight];
        ball = root.AddComponent<Ball>();
        keeper = AddAttacker(0, true);
        outfielder = AddAttacker(1, false);
        ball.SetCurrentHex(keeper.currentHex);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(root);
        MatchManager.Instance = previousMatch;
    }

    [TestCase(false)]
    [TestCase(true)]
    public void SetPieceOffersOnlyOutfieldTakersAtBothSelectionStages(bool corner)
    {
        var restart = root.AddComponent<FreeKickManager>();
        restart.matchManager = match;
        restart.hexGrid = grid;
        restart.ball = ball;
        restart.finalThirdManager = root.AddComponent<FinalThirdManager>();
        restart.isActivated = true;
        restart.isCornerKick = corner;
        restart.isWaitingForKickerSelection = true;

        Assert.That(restart.OnlineSetPiecePlayers, Is.EqualTo(new[] { outfielder }));
        Assert.That(restart.OnlineSetPieceCanSkip, Is.EqualTo(!corner));
        if (corner)
        {
            Assert.That(restart.GetInstructions(), Does.Not.Contain("[X]"));
            Invoke(restart, "OnKeyReceived", SkipKey());
            Assert.That(restart.isWaitingForKickerSelection, Is.True);
            Assert.That(restart.IsResolvingSetup, Is.False);
        }
        Invoke(restart, "OnClickReceived", keeper, keeper.currentHex);
        Assert.That(restart.isWaitingForKickerSelection, Is.True);
        Assert.That(restart.IsResolvingSetup, Is.False);

        ball.SetCurrentHex(outfielder.currentHex);
        Invoke(restart, "CalculatePotentialKickers");
        restart.isWaitingForKickerSelection = false;
        restart.isWaitingForFinalKickerSelection = true;
        Assert.That(restart.OnlineSetPiecePlayers, Is.EqualTo(new[] { outfielder }));
        Invoke(restart, "OnClickReceived", keeper, keeper.currentHex);
        Assert.That(restart.selectedKicker, Is.Null);
        Assert.That(restart.isWaitingForFinalKickerSelection, Is.True);
    }

    [Test]
    public void OnlineCornerRejectsSkipEvenWithAnOutfielderNextToTheBall()
    {
        var restart = root.AddComponent<FreeKickManager>();
        restart.matchManager = match;
        restart.hexGrid = grid;
        restart.ball = ball;
        restart.isActivated = true;
        restart.isCornerKick = true;
        restart.isWaitingForKickerSelection = true;
        match.currentState = MatchManager.GameState.FreeKickKickerSelect;
        Invoke(match, "RegisterOnlineAuthorityScope");

        Assert.That(restart.OnlineSetPieceStage, Is.EqualTo("initial"));
        Assert.That(restart.OnlineSetPiecePlayers, Does.Contain(outfielder));
        Assert.That(restart.TryExecuteOnlineSetPiece(OnlineSetPieceIntent.Skip), Is.False);
        Assert.That(restart.TryExecuteOnlineSetPiece(OnlineSetPieceIntent.Player, keeper), Is.False);
        Assert.That(restart.OnlineSetPieceStage, Is.EqualTo("initial"));
        Assert.That(restart.selectedKicker, Is.Null);
    }

    [Test]
    public void GoalkeeperIsStillAnEligibleSetupMover()
    {
        var restart = root.AddComponent<FreeKickManager>();
        restart.matchManager = match;
        restart.hexGrid = grid;
        restart.ball = ball;
        restart.isActivated = true;
        restart.isWaitingForSetupPhase = true;
        match.currentState = MatchManager.GameState.FreeKickAttGK;
        Invoke(restart, "CalculatePotentialKickers");

        Assert.That(restart.OnlineSetPiecePlayers, Is.EqualTo(new[] { keeper }));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void GoalkeeperAloneAtTheSpotRequiresAnOutfieldReplacementBeforeExecution(bool corner)
    {
        var restart = root.AddComponent<FreeKickManager>();
        restart.matchManager = match;
        restart.hexGrid = grid;
        restart.ball = ball;
        restart.isActivated = true;
        restart.isCornerKick = corner;
        restart.isWaitingForKickerSelection = true;
        outfielder.SetCurrentHex(AddHex(4));
        Assert.That(restart.OnlineSetPieceCanSkip, Is.EqualTo(!corner));

        Invoke(restart, "BeginFinalKickerSelection");
        Assert.That(restart.selectedKicker, Is.Null);
        Assert.That(restart.OnlineSetPieceStage, Is.EqualTo("initial"));
        Assert.That(restart.OnlineSetPieceCanSkip, Is.False);
        Assert.That(restart.OnlineSetPiecePlayers, Is.EqualTo(new[] { outfielder }));
        restart.finalThirdManager = root.AddComponent<FinalThirdManager>();
        Invoke(restart, "OnKeyReceived", SkipKey());
        Assert.That(restart.isWaitingForKickerSelection, Is.True);
        Assert.That(restart.isWaitingForExecution, Is.False);
    }

    [TestCase(MatchManager.TeamInAttack.Home)]
    [TestCase(MatchManager.TeamInAttack.Away)]
    public void ThrowInExcludesGoalkeeperFromTakersAndRejectsTheirClick(MatchManager.TeamInAttack team)
    {
        keeper.isHomeTeam = outfielder.isHomeTeam = team == MatchManager.TeamInAttack.Home;
        var restart = root.AddComponent<ThrowInManager>();
        restart.awardedTeam = team;
        restart.isActivated = true;
        restart.isWaitingForTakerSelection = true;

        Assert.That(restart.OnlineThrowInTakers, Is.EqualTo(new[] { outfielder }));
        Assert.That(restart.GetInstructions(), Does.Not.Contain("[X]"));
        Invoke(restart, "OnKeyReceived", SkipKey());
        Invoke(restart, "OnClickReceived", keeper, keeper.currentHex);
        Assert.That(restart.selectedThrower, Is.Null);
        Assert.That(restart.isWaitingForTakerSelection, Is.True);
    }

    [Test]
    public void MatchPenaltyOffersOutfieldTakersAndRejectsGoalkeeperClick()
    {
        var restart = root.AddComponent<PenaltyKickManager>();
        restart.Configure(match, grid, ball, null, null);
        restart.isActivated = true;
        restart.isWaitingForKickerSelection = true;

        Assert.That(restart.OnlinePenaltyPlayers, Is.EqualTo(new[] { outfielder }));
        Assert.That(restart.GetInstructions(), Does.Not.Contain("[X]"));
        Invoke(restart, "OnKeyReceived", SkipKey());
        Invoke(restart, "OnKeyReceived", new KeyPressData(KeyCode.Return, false, false, false));
        Invoke(restart, "OnClickReceived", keeper, keeper.currentHex);
        Assert.That(restart.selectedKicker, Is.Null);
        Assert.That(restart.isWaitingForKickerSelection, Is.True);
    }

    [Test]
    public void GoalkeeperCanStillReceiveAThrowIn()
    {
        keeper.isHomeTeam = outfielder.isHomeTeam = true;
        var restart = root.AddComponent<ThrowInManager>();
        restart.hexGrid = grid;
        restart.throwInHex = outfielder.currentHex;
        restart.selectedThrower = outfielder;
        restart.awardedTeam = MatchManager.TeamInAttack.Home;
        restart.isActivated = true;
        restart.isWaitingForHeaderTarget = true;

        Assert.That(restart.OnlineThrowInTargets, Does.Contain(keeper.currentHex));
    }

    private PlayerToken AddAttacker(int z, bool goalkeeper)
    {
        var hex = AddHex(z);
        var player = new GameObject(goalkeeper ? "Goalkeeper" : "Outfield player");
        player.transform.SetParent(root.transform);
        var token = player.AddComponent<PlayerToken>();
        typeof(PlayerToken).GetField("_isGk", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(token, goalkeeper);
        token.SetCurrentHex(hex);
        token.isAttacker = true;
        hex.isAttackOccupied = true;
        match.playerTokenManager.allTokens.Add(token);
        return token;
    }

    private HexCell AddHex(int z)
    {
        var cell = new GameObject($"Hex 0, {z}");
        cell.transform.SetParent(root.transform);
        var hex = cell.AddComponent<HexCell>();
        hex.SetCoordinates(0, z);
        grid.cells[grid.GridWidth / 2, z + grid.GridHeight / 2] = hex;
        return hex;
    }

    private static KeyPressData SkipKey() => new(KeyCode.X, false, false, false);

    private static void Invoke(MonoBehaviour manager, string method, params object[] args)
    {
        manager.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, args);
    }
}
