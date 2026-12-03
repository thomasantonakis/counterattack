using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class CampaignCoinTossEditorTests
{
    private Scene scene;
    private CoinTossPanelController coin;
    private Random.State randomState;

    [SetUp]
    public void SetUp()
    {
        randomState = Random.state;
        scene = EditorSceneManager.NewPreviewScene();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CampaignCoinToss.prefab");
        coin = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, scene)).GetComponent<CoinTossPanelController>();
    }

    [TearDown]
    public void TearDown()
    {
        if (coin != null) coin.dicePanel.Close();
        EditorSceneManager.ClosePreviewScene(scene);
        Random.state = randomState;
    }

    [TestCase(true)]
    [TestCase(false)]
    public void OnlyTheHumanRollsByKeyboardAndTheCpuRollsOnItsOwn(bool humanHome)
    {
        Open(humanHome);
        var dice = coin.dicePanel;
        if (humanHome) PressRoll();
        Assert.That(dice.IsAwaitingHomeRoll, Is.EqualTo(!humanHome));
        Assert.That(dice.IsAwaitingAwayRoll, Is.EqualTo(humanHome));
        Assert.That(dice.footer.text, Does.Contain("CPU rolling"));
        Assert.That(dice.footer.text, Does.Not.Contain("[R]"));

        string cpuResult = (humanHome ? dice.awayResult : dice.homeResult).text;
        PressRoll();
        Assert.That((humanHome ? dice.awayResult : dice.homeResult).text, Is.EqualTo(cpuResult));
        Assert.That(dice.IsAwaitingHomeRoll, Is.EqualTo(!humanHome));
        Assert.That(dice.IsAwaitingAwayRoll, Is.EqualTo(humanHome));

        dice.AdvanceRollWait(Time.unscaledTime + 2f);
        Assert.That((humanHome ? dice.awayResult : dice.homeResult).text, Does.StartWith("Roll "));
        if (!humanHome)
        {
            Assert.That(dice.IsAwaitingAwayRoll, Is.True);
            Assert.That(dice.footer.text, Does.Contain("[R]"));
            PressRoll();
        }
        Assert.That(dice.IsAwaitingHomeRoll || dice.IsAwaitingAwayRoll, Is.False);
    }

    [TestCase(true, true, 0)]
    [TestCase(true, false, 1)]
    [TestCase(false, true, 1)]
    [TestCase(false, false, 0)]
    public void CpuPicksEitherDirectionAndHumanGetsKickoff(bool humanHome, bool humanWins, int direction)
    {
        Open(humanHome);
        bool homeWins = humanWins == humanHome;
        coin.dicePanel.Roll(new RollInputOverride { hasOverride = true, roll = homeWins ? 6 : 1 });
        coin.dicePanel.Roll(new RollInputOverride { hasOverride = true, roll = homeWins ? 1 : 6 });
        coin.dicePanel.AdvanceResult(float.PositiveInfinity);

        if (humanWins)
        {
            coin.AdvanceChoices();
            Assert.That(coin.kickoffButton.interactable, Is.True);
            coin.Choose(CoinTossChoice.Kickoff);
            Assert.That(coin.Result, Is.Null);
        }

        // Pick a reproducible seed for each outcome without depending on Unity's specific RNG sequence.
        for (int seed = 0; seed < 100; seed++)
        {
            Random.InitState(seed);
            var beforeDraw = Random.state;
            if (Random.Range(0, 2) != direction) continue;
            Random.state = beforeDraw;
            coin.AdvanceChoices();
            break;
        }

        Assert.That(coin.IsOpen, Is.False);
        Assert.That(coin.Result.coinTossWinnerIsHome, Is.EqualTo(homeWins));
        Assert.That(coin.Result.homeHasFirstHalfKickoff, Is.EqualTo(humanHome));
        Assert.That(coin.Result.DirectionFor(!humanHome), Is.EqualTo(direction == 0
            ? MatchManager.TeamAttackingDirection.LeftToRight : MatchManager.TeamAttackingDirection.RightToLeft));
    }

    private void Open(bool humanHome) => Assert.That(coin.Open(new GameSettings
    {
        gameMode = ApplicationManager.SinglePlayerGameMode,
        homeTeamName = "Home", awayTeamName = "Away", homeKit = "por", awayKit = "belaway",
        homeTeamControl = humanHome ? "Human" : "CPU", awayTeamControl = humanHome ? "CPU" : "Human"
    }), Is.True);

    private void PressRoll() => Assert.That(
        coin.dicePanel.HandleKey(new KeyPressData(KeyCode.R, false, false, false)), Is.True);
}
