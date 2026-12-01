using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Category("CampaignSetup")]
public sealed class CampaignSetupEditorTests
{
    [TestCase(400, 50, 25)]
    [TestCase(399, 50, 24)]
    [TestCase(512, 63, 31)]
    [TestCase(63, 8, 3)]
    public void CapacityRequiresCompleteOutfieldAndGoalkeeperPools(int outfield, int goalkeepers, int expected)
    {
        Assert.That(CampaignSetupRules.TeamCapacity(outfield, goalkeepers), Is.EqualTo(expected));
    }

    [Test]
    public void TeamCountsRespectFormatAndCapacity()
    {
        foreach (var format in new[] { CampaignFormat.League, CampaignFormat.Season })
        {
            Assert.That(CampaignSetupRules.TeamCounts(format, 7), Is.EqualTo(new[] { 4, 5, 6, 7 }));
            Assert.That(CampaignSetupRules.TeamCounts(format, 3), Is.Empty);
        }

        foreach (var format in new[] { CampaignFormat.KnockoutCup, CampaignFormat.GroupAndKnockoutCup })
        {
            Assert.That(CampaignSetupRules.TeamCounts(format, 7), Is.Empty);
            Assert.That(CampaignSetupRules.TeamCounts(format, 14), Is.EqualTo(new[] { 8 }));
            Assert.That(CampaignSetupRules.TeamCounts(format, 26), Is.EqualTo(new[] { 8, 16 }));
            Assert.That(CampaignSetupRules.TeamCounts(format, 32), Is.EqualTo(new[] { 8, 16, 32 }));
        }

        Assert.That(CampaignSetupRules.TeamCounts(CampaignFormat.WorldCup, 15), Is.Empty);
        Assert.That(CampaignSetupRules.TeamCounts(CampaignFormat.WorldCup, 32), Is.EqualTo(new[] { 16 }));
    }

    [TestCase(4, 4, 4, 0)]
    [TestCase(5, 4, 3, 1)]
    [TestCase(7, 4, 1, 3)]
    [TestCase(8, 8, 8, 0)]
    [TestCase(14, 8, 2, 6)]
    [TestCase(16, 16, 16, 0)]
    [TestCase(24, 16, 8, 8)]
    [TestCase(26, 16, 6, 10)]
    public void SeasonCupDrawAccountsForEveryTeamOnce(int teams, int round, int direct, int qualifiers)
    {
        var qualification = SeasonCupQualification.ForTeams(teams);
        Assert.That(qualification.MainRoundSize, Is.EqualTo(round));
        var draw = qualification.Draw(new System.Random(15));
        Assert.That(draw.DirectEntries, Has.Count.EqualTo(direct));
        Assert.That(draw.QualifyingMatches, Has.Count.EqualTo(qualifiers));
        var all = draw.DirectEntries.Concat(draw.QualifyingMatches.SelectMany(match => new[] { match.First, match.Second }));
        Assert.That(all, Is.EquivalentTo(Enumerable.Range(0, teams)));
    }

    [Test]
    public void ValidationRejectsUnqualifiedCountsAndIncorrectRules()
    {
        var setup = ValidLeagueSetup();
        Assert.That(CampaignSetupRules.Validate(setup, 7), Is.Empty);

        setup.TeamCount = 8;
        Assert.That(CampaignSetupRules.Validate(setup, 7), Does.Contain("available team count"));
        setup.TeamCount = 7;

        setup.AwayGoals = true;
        Assert.That(CampaignSetupRules.Validate(setup, 7), Does.Contain("Home & Away"));
        setup.AwayGoals = false;

        setup.Format = CampaignFormat.WorldCup;
        setup.TeamCount = 16;
        setup.LeagueSchedule = CampaignLeagueSchedule.DoubleRoundRobin;
        setup.KnockoutSchedule = CampaignKnockoutSchedule.Knockout;
        setup.StandingsTieBreaker = null;
        setup.MatchTieBreaker = CampaignMatchTieBreaker.Penalties;
        Assert.That(CampaignSetupRules.Validate(setup, 26), Does.Contain("single round robin"));
        setup.LeagueSchedule = CampaignLeagueSchedule.SingleRoundRobin;
        Assert.That(CampaignSetupRules.Validate(setup, 26), Is.Empty);
    }

    [Test]
    public void ValidationRejectsDuplicateOutfieldKitsAndKeeperClashes()
    {
        var setup = ValidLeagueSetup();
        setup.ThirdKitId = setup.HomeKitId;
        Assert.That(CampaignSetupRules.Validate(setup, 7), Does.Contain("already selected"));

        var keeper = TokenKitCatalog.GetPresetByIdOrAlias("gk1");
        var similarOutfield = new TokenKitPreset("test-outfield", "Outfield", keeper.Style);
        Assert.That(CampaignSetupRules.FindKitClash(new[] { similarOutfield, keeper }), Does.Contain("clash"));
    }

    [Test]
    public void SetupSceneFiltersOptionsAndValidatesWithoutLaunchingDraft()
    {
        const string path = "Assets/Scenes/CampaignSetup.unity";
        Assert.That(EditorBuildSettings.scenes.Any(scene => scene.path == path && scene.enabled), Is.True);
        Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
        var original = SceneManager.GetActiveScene();
        string originalPath = original.path;
        Assert.That(original.isDirty, Is.False);

        try
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var menu = UnityEngine.Object.FindAnyObjectByType<CampaignSetupMenu>();
            var fields = new SerializedObject(menu);
            TMP_Dropdown Dropdown(string name) => (TMP_Dropdown)fields.FindProperty(name).objectReferenceValue;
            var status = (TMP_Text)fields.FindProperty("status").objectReferenceValue;
            var cupSummary = (TMP_Text)fields.FindProperty("seasonCupSummary").objectReferenceValue;
            var initialize = typeof(CampaignSetupMenu).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic);
            void Initialize(CampaignFormat format, int capacity) => initialize.Invoke(menu, new object[] { format, capacity });

            var draft = GameObject.Find("PlayMatchButton").GetComponent<Button>();
            var back = GameObject.Find("BackButton").GetComponent<Button>();
            Assert.That(back.onClick.GetPersistentTarget(0), Is.SameAs(menu));
            Assert.That(back.onClick.GetPersistentMethodName(0), Is.EqualTo(nameof(menu.Back)));
            Assert.That(draft.onClick.GetPersistentTarget(0), Is.SameAs(menu));
            Assert.That(draft.onClick.GetPersistentMethodName(0), Is.EqualTo(nameof(menu.GoToDraft)));
            draft.onClick.SetPersistentListenerState(0, UnityEventCallState.EditorAndRuntime);

            var dropdowns = new[] { "teamCount", "knockoutSchedule", "awayGoals", "homeKit", "awayKit", "thirdKit", "goalkeeperKit" };
            foreach (string field in dropdowns)
                Dropdown(field).onValueChanged.SetPersistentListenerState(0, UnityEventCallState.EditorAndRuntime);

            Initialize(CampaignFormat.WorldCup, 15);
            draft.onClick.Invoke();
            Assert.That(status.text, Does.Contain("needs at least 16"));
            Assert.That(menu.ValidatedSetup, Is.Null);
            Initialize(CampaignFormat.WorldCup, 26);
            Assert.That(Dropdown("teamCount").options.Select(option => option.text), Is.EqualTo(new[] { "16" }));
            Assert.That(Dropdown("leagueSchedule").interactable, Is.False);
            Assert.That(Dropdown("knockoutSchedule").interactable, Is.False);
            Assert.That(Dropdown("standingsTieBreaker").gameObject.activeInHierarchy, Is.False);

            Initialize(CampaignFormat.Season, 26);
            Dropdown("teamCount").value = 20;
            Assert.That(cupSummary.text, Does.Contain("8 random byes, 8 qualifying matches"));
            var knockout = Dropdown("knockoutSchedule");
            var awayGoals = Dropdown("awayGoals");
            knockout.value = 1;
            Assert.That(awayGoals.gameObject.activeInHierarchy, Is.True);
            awayGoals.value = 1;
            knockout.value = 0;
            Assert.That(awayGoals.gameObject.activeInHierarchy, Is.False);
            Assert.That(awayGoals.value, Is.Zero);

            draft.onClick.Invoke();
            Assert.That(status.text, Does.Contain("Choose home"));
            Assert.That(menu.ValidatedSetup, Is.Null);

            void ChooseKit(string field, string id)
            {
                var dropdown = Dropdown(field);
                string label = TokenKitCatalog.GetPresetByIdOrAlias(id).DisplayName;
                int index = dropdown.options.FindIndex(option => option.text == label);
                Assert.That(index, Is.Positive);
                dropdown.value = index;
            }

            ChooseKit("homeKit", "juvea");
            ChooseKit("awayKit", "juvea");
            Assert.That(Dropdown("awayKit").value, Is.Zero);
            Assert.That(status.text, Does.Contain("already selected"));
            ChooseKit("awayKit", "021");
            ChooseKit("thirdKit", "022");
            ChooseKit("goalkeeperKit", "gk1");

            Canvas.ForceUpdateCanvases();
            var common = (RectTransform)GameObject.Find("CommonSettings").transform;
            LayoutRebuilder.ForceRebuildLayoutImmediate(common);
            Assert.That(Dropdown("thirdKit").captionText.rectTransform.rect.width,
                Is.GreaterThan(Dropdown("thirdKit").captionText.preferredWidth));

            draft.onClick.Invoke();
            Assert.That(menu.ValidatedSetup.TeamCount, Is.EqualTo(24));
            Assert.That(menu.ValidatedSetup.PlayerAssistance, Is.EqualTo(2));
            Assert.That(menu.ValidatedSetup.CupDraw.DirectEntries, Has.Count.EqualTo(8));
            Assert.That(menu.ValidatedSetup.CupDraw.QualifyingMatches, Has.Count.EqualTo(8));
            Assert.That(status.text, Does.Contain("Setup validated"));
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(scene));
        }
        finally
        {
            if (string.IsNullOrEmpty(originalPath))
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            else
                EditorSceneManager.OpenScene(originalPath, OpenSceneMode.Single);
        }
    }

    private static CampaignSetup ValidLeagueSetup() => new CampaignSetup
    {
        Format = CampaignFormat.League,
        TeamCount = 7,
        LeagueSchedule = CampaignLeagueSchedule.SingleRoundRobin,
        StandingsTieBreaker = CampaignStandingsTieBreaker.AmongTyingTeamsFirst,
        PlayerAssistance = 2,
        HomeKitId = "juvea",
        AwayKitId = "021",
        ThirdKitId = "022",
        GoalkeeperKitId = "gk1"
    };
}
