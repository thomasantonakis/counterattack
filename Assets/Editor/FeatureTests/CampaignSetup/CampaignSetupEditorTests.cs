using System;
using System.IO;
using System.Collections.Generic;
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

        var groupFormat = CampaignFormat.GroupAndKnockoutCup;
        Assert.That(CampaignSetupRules.TeamCounts(groupFormat, 7), Is.Empty);
        Assert.That(CampaignSetupRules.TeamCounts(groupFormat, 14), Is.EqualTo(new[] { 8 }));
        Assert.That(CampaignSetupRules.TeamCounts(groupFormat, 26), Is.EqualTo(new[] { 8, 16 }));
        Assert.That(CampaignSetupRules.TeamCounts(groupFormat, 32), Is.EqualTo(new[] { 8, 16, 32 }));

        Assert.That(CampaignSetupRules.TeamCounts(CampaignFormat.KnockoutCup, 14), Is.EqualTo(Enumerable.Range(8, 7)));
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
        setup.TeamName = "   ";
        Assert.That(CampaignSetupRules.Validate(setup, 7), Does.Contain("team name"));
        setup.TeamName = "Counterattack FC";

        setup.Format = CampaignFormat.WorldCup;
        setup.TeamCount = 16;
        setup.LeagueSchedule = CampaignLeagueSchedule.DoubleRoundRobin;
        setup.KnockoutSchedule = CampaignKnockoutSchedule.Knockout;
        setup.StandingsTieBreaker = null;
        setup.MatchTieBreaker = CampaignMatchTieBreaker.Penalties;
        Assert.That(CampaignSetupRules.Validate(setup, 26), Does.Contain("single round robin"));
        setup.LeagueSchedule = CampaignLeagueSchedule.SingleRoundRobin;
        Assert.That(CampaignSetupRules.Validate(setup, 26), Does.Contain("international team"));
    }

    [Test]
    public void ValidationRejectsDuplicateOutfieldKitsAndKeeperClashes()
    {
        var setup = ValidLeagueSetup();
        setup.AIDifficulty = "Unavailable";
        Assert.That(CampaignSetupRules.Validate(setup, 7), Does.Contain("AI difficulty"));
        setup.AIDifficulty = "Mike Bassett";
        setup.ThirdKitId = setup.HomeKitId;
        Assert.That(CampaignSetupRules.Validate(setup, 7), Does.Contain("already selected"));

        var keeper = TokenKitCatalog.GetPresetByIdOrAlias("gk1");
        var similarOutfield = new TokenKitPreset("test-outfield", "Outfield", keeper.Style);
        Assert.That(CampaignSetupRules.FindKitClash(new[] { similarOutfield, keeper }), Does.Contain("clash"));
    }

    [Test]
    [Category("CpuOnlyKit")]
    public void CampaignOutfieldPickersExcludeTheReservedKit()
    {
        var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/CampaignSetup.unity");
        try
        {
            var menu = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CampaignSetupMenu>(true)).Single();
            var initialize = typeof(CampaignSetupMenu).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic);
            initialize.Invoke(menu, new object[] { CampaignFormat.League, 26 });
            var fields = new SerializedObject(menu);
            foreach (string field in new[] { "homeKit", "awayKit", "thirdKit" })
            {
                var dropdown = (TMP_Dropdown)fields.FindProperty(field).objectReferenceValue;
                Assert.That(dropdown.options.Any(option => option.text.StartsWith("Squid")), Is.False, field);
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    [Test]
    [Category("MenuKitPickers")]
    public void SetupSceneFiltersOptionsAndValidatesWithoutLaunchingDraft()
    {
        const string path = "Assets/Scenes/CampaignSetup.unity";
        Assert.That(EditorBuildSettings.scenes.Any(scene => scene.path == path && scene.enabled), Is.True);
        Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
        var original = SceneManager.GetActiveScene();
        string originalPath = original.path;
        Assert.That(original.isDirty, Is.False);
        bool previousEnforcement = OfflineContentAccess.Enabled;
        var previousRandom = UnityEngine.Random.state;

        try
        {
            OfflineContentAccess.Enabled = false;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var menu = UnityEngine.Object.FindAnyObjectByType<CampaignSetupMenu>();
            var fields = new SerializedObject(menu);
            TMP_Dropdown Dropdown(string name) => (TMP_Dropdown)fields.FindProperty(name).objectReferenceValue;
            var teamName = (TMP_InputField)fields.FindProperty("teamName").objectReferenceValue;
            Assert.That(teamName.transform.parent.GetSiblingIndex(), Is.Zero);
            Assert.That(((TMP_Text)teamName.placeholder).text, Is.EqualTo("Team Name*"));
            var common = (RectTransform)teamName.transform.parent.parent;
            var commonLayout = common.GetComponent<VerticalLayoutGroup>();
            var status = (TMP_Text)fields.FindProperty("status").objectReferenceValue;
            var cupSummary = (TMP_Text)fields.FindProperty("seasonCupSummary").objectReferenceValue;
            var initialize = typeof(CampaignSetupMenu).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic);
            void Initialize(CampaignFormat format, int capacity) => initialize.Invoke(menu, new object[] { format, capacity });

            var draft = GameObject.Find("PlayMatchButton").GetComponent<Button>();
            var back = GameObject.Find("BackButton").GetComponent<Button>();
            Assert.That(back.onClick.GetPersistentTarget(0), Is.SameAs(menu));
            Assert.That(back.onClick.GetPersistentMethodName(0), Is.EqualTo(nameof(menu.Back)));
            Assert.That(draft.targetGraphic.raycastTarget, Is.True);
            Assert.That(((RectTransform)draft.transform).rect.width, Is.Positive);
            Assert.That(draft.animator.runtimeAnimatorController.name, Is.EqualTo("AlternativeButton"));
            Assert.That(draft.onClick.GetPersistentTarget(0), Is.SameAs(menu));
            Assert.That(draft.onClick.GetPersistentMethodName(0), Is.EqualTo(nameof(menu.GoToDraft)));
            draft.onClick.SetPersistentListenerState(0, UnityEventCallState.EditorAndRuntime);

            var dropdowns = new[] { "teamCount", "leagueSchedule", "knockoutSchedule", "awayGoals", "homeKit", "awayKit", "thirdKit", "goalkeeperKit", "internationalTeam" };
            foreach (string field in dropdowns)
                Dropdown(field).onValueChanged.SetPersistentListenerState(0, UnityEventCallState.EditorAndRuntime);

            void ChooseOption(string field, string label)
            {
                var dropdown = Dropdown(field);
                int index = dropdown.options.FindIndex(option => option.text == label);
                Assert.That(index, Is.GreaterThanOrEqualTo(0), label);
                dropdown.value = index;
            }

            void ChooseKit(string field, string id) =>
                ChooseOption(field, TokenKitCatalog.GetPresetByIdOrAlias(id).DisplayName);

            Initialize(CampaignFormat.WorldCup, 15);
            draft.onClick.Invoke();
            Assert.That(status.text, Does.Contain("needs at least 16"));
            Assert.That(menu.ValidatedSetup, Is.Null);
            UnityEngine.Random.InitState(7615);
            var initialCountries = new HashSet<string>();
            for (int attempt = 0; attempt < 6; attempt++)
            {
                Initialize(CampaignFormat.WorldCup, 26);
                draft.onClick.Invoke();
                Assert.That(menu.ValidatedSetup, Is.Not.Null, status.text);
                var setup = menu.ValidatedSetup;
                initialCountries.Add(setup.InternationalTeam);
                bool orangeClashes = TokenKitCatalog.GetSimilarityBreakdown(setup.HomeKitId, "gk3").IsClash
                    || TokenKitCatalog.GetSimilarityBreakdown(setup.AwayKitId, "gk3").IsClash;
                if (!orangeClashes)
                    Assert.That(setup.GoalkeeperKitId, Is.EqualTo("gk3"), setup.InternationalTeam);
            }
            Assert.That(initialCountries.Count, Is.GreaterThan(1));
            Assert.That(draft.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("Confirm Setup"));
            Assert.That(Dropdown("teamCount").options.Select(option => option.text), Is.EqualTo(new[] { "16" }));
            Assert.That(Dropdown("leagueSchedule").interactable, Is.False);
            Assert.That(Dropdown("knockoutSchedule").interactable, Is.False);
            Assert.That(Dropdown("standingsTieBreaker").gameObject.activeInHierarchy, Is.False);

            foreach (string field in new[] { "homeKit", "awayKit", "thirdKit" })
                Assert.That(Dropdown(field).gameObject.activeInHierarchy, Is.False, field);
            Assert.That(Dropdown("goalkeeperKit").gameObject.activeInHierarchy, Is.True);
            Assert.That(teamName.transform.parent.gameObject.activeSelf, Is.False);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(common);
            var firstVisibleRow = common.Cast<RectTransform>().First(row => row.gameObject.activeSelf);
            float firstRowTop = common.InverseTransformPoint(firstVisibleRow.TransformPoint(firstVisibleRow.rect.max)).y;
            Assert.That(common.rect.yMax - firstRowTop, Is.EqualTo(commonLayout.padding.top).Within(0.1f));
            Assert.That(Dropdown("internationalTeam").options.Select(option => option.text), Is.EqualTo(
                CreateNewGameManager.LoadWorldCupNationalities().Distinct().OrderBy(name => name, StringComparer.OrdinalIgnoreCase)));
            Assert.That(Dropdown("matchTieBreaker").options.Select(option => option.text),
                Is.EqualTo(new[] { "Extra Time and Penalties", "Penalties" }));
            ChooseOption("internationalTeam", "USA");
            Dropdown("goalkeeperKit").value = 0;
            Assert.That(teamName.text, Is.Empty);
            draft.onClick.Invoke();
            Assert.That(status.text, Is.EqualTo("Choose a goalkeeper kit."));
            var home = TokenKitCatalog.GetPresetByIdOrAlias("usa");
            var away = TokenKitCatalog.GetPresetByIdOrAlias("usaa");
            var keeper = TokenKitCatalog.GetAllPresets().First(kit => CampaignSetupRules.IsGoalkeeperKit(kit)
                && !TokenKitCatalog.GetSimilarityBreakdown(home.Id, kit.Id).IsClash
                && !TokenKitCatalog.GetSimilarityBreakdown(away.Id, kit.Id).IsClash);
            ChooseKit("goalkeeperKit", keeper.Id);
            draft.onClick.Invoke();
            Assert.That(menu.ValidatedSetup, Is.Not.Null, status.text);
            Assert.That(menu.ValidatedSetup.InternationalTeam, Is.EqualTo("USA"));
            Assert.That(menu.ValidatedSetup.TeamName, Is.EqualTo("USA"));
            Assert.That(menu.ValidatedSetup.HomeKitId, Is.EqualTo("usa"));
            Assert.That(menu.ValidatedSetup.AwayKitId, Is.EqualTo("usaa"));
            Assert.That(menu.ValidatedSetup.ThirdKitId, Is.Null);
            VerifyWorldCupSave(menu.ValidatedSetup);
            VerifyWorldCupKitPreviews(Dropdown("internationalTeam"), Dropdown("goalkeeperKit"));

            foreach (var format in new[] { CampaignFormat.League, CampaignFormat.KnockoutCup,
                CampaignFormat.GroupAndKnockoutCup, CampaignFormat.Season })
            {
                Initialize(format, 26);
                Assert.That(Dropdown("homeKit").options[Dropdown("homeKit").value].text,
                    Is.EqualTo(TokenKitCatalog.GetPresetByIdOrAlias("Ajax").DisplayName));
                Assert.That(Dropdown("awayKit").options[Dropdown("awayKit").value].text,
                    Is.EqualTo(TokenKitCatalog.GetPresetByIdOrAlias("Juventus").DisplayName));
                Assert.That(Dropdown("thirdKit").options[Dropdown("thirdKit").value].text,
                    Is.EqualTo(TokenKitCatalog.GetPresetByIdOrAlias("Betis").DisplayName));
                Assert.That(Dropdown("goalkeeperKit").options[Dropdown("goalkeeperKit").value].text,
                    Is.EqualTo(TokenKitCatalog.GetPresetByIdOrAlias("gk3").DisplayName));
            }

            Assert.That(draft.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("Go to Draft"));
            Assert.That(teamName.transform.parent.gameObject.activeSelf, Is.True);
            Assert.That(Dropdown("internationalTeam").gameObject.activeInHierarchy, Is.False);
            Assert.That(Dropdown("thirdKit").gameObject.activeInHierarchy, Is.True);
            Dropdown("teamCount").value = 20;
            Assert.That(cupSummary.text, Does.Contain("8 random byes, 8 qualifying matches"));
            var knockout = Dropdown("knockoutSchedule");
            var awayGoals = Dropdown("awayGoals");
            Assert.That(knockout.options.Count, Is.EqualTo(1));
            Dropdown("leagueSchedule").value = 1;
            knockout.value = 1;
            Assert.That(awayGoals.gameObject.activeInHierarchy, Is.True);
            awayGoals.value = 1;
            Dropdown("leagueSchedule").value = 0;
            Assert.That(knockout.options.Count, Is.EqualTo(1));
            Assert.That(knockout.value, Is.Zero);
            Assert.That(awayGoals.gameObject.activeInHierarchy, Is.False);
            Assert.That(awayGoals.value, Is.Zero);

            draft.onClick.Invoke();
            Assert.That(status.text, Is.EqualTo("Enter your team name."));
            teamName.text = "Counterattack FC";
            Dropdown("homeKit").value = 0;

            draft.onClick.Invoke();
            Assert.That(status.text, Does.Contain("Choose home"));
            Assert.That(menu.ValidatedSetup, Is.Null);

            foreach (string field in new[] { "awayKit", "thirdKit", "goalkeeperKit" })
                Dropdown(field).value = 0;
            ChooseKit("homeKit", "Everton");
            ChooseKit("awayKit", "Everton");
            Assert.That(Dropdown("awayKit").value, Is.Zero);
            Assert.That(status.text, Does.Contain("already selected"));
            ChooseKit("awayKit", "ManU");
            ChooseKit("thirdKit", "Palmeiras");
            ChooseKit("goalkeeperKit", "gk1");

            Canvas.ForceUpdateCanvases();
            var competition = (RectTransform)GameObject.Find("CompetitionSettings").transform.Find("List");
            LayoutRebuilder.ForceRebuildLayoutImmediate(common);
            LayoutRebuilder.ForceRebuildLayoutImmediate(competition);
            Assert.That(common.GetComponent<VerticalLayoutGroup>().spacing, Is.EqualTo(20));
            Assert.That(competition.GetComponent<VerticalLayoutGroup>().spacing, Is.EqualTo(20));
            foreach (var column in new[] { competition, common })
                foreach (var dropdown in column.GetComponentsInChildren<TMP_Dropdown>())
                    Assert.That(dropdown.GetComponent<RectTransform>().rect.height,
                        Is.EqualTo(dropdown.TryGetComponent<KitDropdownPreview>(out _) ? 128f : 84f).Within(0.1f), dropdown.name);

            var kitPreview = Dropdown("thirdKit").transform.parent.Find("KitPreview/Face").GetComponent<RawImage>();
            Assert.That(kitPreview.texture, Is.InstanceOf<RenderTexture>());
            Assert.That(kitPreview.rectTransform.rect.height, Is.EqualTo(128).Within(0.1f));
            Assert.That(kitPreview.rectTransform.rect.width, Is.EqualTo(128).Within(0.1f));
            var awayPreview = (RectTransform)Dropdown("awayKit").transform.parent.Find("KitPreview/Face");
            float gap = common.InverseTransformPoint(awayPreview.TransformPoint(awayPreview.rect.min)).y
                - common.InverseTransformPoint(kitPreview.rectTransform.TransformPoint(kitPreview.rectTransform.rect.max)).y;
            Assert.That(gap, Is.EqualTo(20).Within(0.1f));

            float RightEdge(RectTransform rect) =>
                common.InverseTransformPoint(rect.TransformPoint(rect.rect.max)).x;
            float ArrowCenter(TMP_Dropdown dropdown)
            {
                var arrow = (RectTransform)dropdown.transform.Find("Arrow");
                return common.InverseTransformPoint(arrow.TransformPoint(arrow.rect.center)).x;
            }
            var difficulty = Dropdown("aiDifficulty");
            Assert.That(difficulty.options.ConvertAll(option => option.text), Is.EqualTo(new[] { "Mike Bassett", "Ted Lasso", "Carletto" }));
            difficulty.value = 1;
            float expectedArrow = ArrowCenter(difficulty);
            foreach (string field in new[] { "homeKit", "awayKit", "thirdKit", "goalkeeperKit" })
            {
                var dropdown = Dropdown(field);
                var rect = (RectTransform)dropdown.transform;
                var preview = (RectTransform)rect.parent.Find("KitPreview/Face");
                float dropdownLeft = common.InverseTransformPoint(rect.TransformPoint(rect.rect.min)).x;
                Assert.That(dropdownLeft - RightEdge(preview), Is.Positive, field);
                Assert.That(ArrowCenter(dropdown), Is.EqualTo(expectedArrow).Within(0.1f), field);
            }
            Assert.That(Dropdown("thirdKit").captionText.enabled, Is.False);
            var inputRect = (RectTransform)teamName.transform;
            float inputLeft = common.InverseTransformPoint(inputRect.TransformPoint(inputRect.rect.min)).x;
            foreach (var dropdown in common.GetComponentsInChildren<TMP_Dropdown>())
            {
                if (dropdown.TryGetComponent<KitDropdownPreview>(out _)) continue;
                var rect = (RectTransform)dropdown.transform;
                Assert.That(common.InverseTransformPoint(rect.TransformPoint(rect.rect.min)).x,
                    Is.EqualTo(inputLeft).Within(0.1f), dropdown.name);
            }

            draft.onClick.Invoke();
            Assert.That(menu.ValidatedSetup.TeamCount, Is.EqualTo(24));
            Assert.That(menu.ValidatedSetup.PlayerAssistance, Is.EqualTo(2));
            Assert.That(menu.ValidatedSetup.AIDifficulty, Is.EqualTo("Ted Lasso"));
            Assert.That(menu.ValidatedSetup.CupDraw.DirectEntries, Has.Count.EqualTo(8));
            Assert.That(menu.ValidatedSetup.CupDraw.QualifyingMatches, Has.Count.EqualTo(8));
            Assert.That(status.text, Does.Contain("Setup validated"));
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(scene));
        }
        finally
        {
            UnityEngine.Random.state = previousRandom;
            OfflineContentAccess.Enabled = previousEnforcement;
            if (string.IsNullOrEmpty(originalPath))
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            else
                EditorSceneManager.OpenScene(originalPath, OpenSceneMode.Single);
        }
    }

    private static void VerifyWorldCupKitPreviews(TMP_Dropdown dropdown, TMP_Dropdown goalkeeperKit)
    {
        var preview = dropdown.GetComponent<NationalKitDropdownPreview>();
        var fields = new SerializedObject(preview);
        var outsideHome = (RawImage)fields.FindProperty("outsideHome").objectReferenceValue;
        var outsideAway = (RawImage)fields.FindProperty("outsideAway").objectReferenceValue;
        Assert.That(outsideHome.texture, Is.InstanceOf<RenderTexture>());
        Assert.That(outsideAway.texture, Is.InstanceOf<RenderTexture>().And.Not.SameAs(outsideHome.texture));
        AssertVisibleToken(outsideHome);
        AssertVisibleToken(outsideAway);
        Canvas.ForceUpdateCanvases();
        Assert.That(((RectTransform)dropdown.transform).rect.height,
            Is.EqualTo(((RectTransform)goalkeeperKit.transform).rect.height).Within(0.1f));
        Assert.That(dropdown.template.rect.height, Is.EqualTo(480f).Within(0.1f));
        Assert.That(outsideHome.transform.parent.GetSiblingIndex(), Is.LessThan(dropdown.transform.GetSiblingIndex()));
        Assert.That(outsideAway.transform.parent.GetSiblingIndex(), Is.LessThan(dropdown.transform.GetSiblingIndex()));

        const string homeName = "HomeKitThumbnail";
        const string awayName = "AwayKitThumbnail";
        Texture Face(Transform parent, string name) =>
            parent.Find(name).GetComponentInChildren<RawImage>().texture;
        var home = TokenKitCatalog.GetPresetByIdOrAlias("usa");
        var away = TokenKitCatalog.GetPresetByIdOrAlias("usaa");
        var homeTexture = TokenFacePreviewUtility.GetOrCreateFaceTexture(home.Style);
        var awayTexture = TokenFacePreviewUtility.GetOrCreateFaceTexture(away.Style);
        Assert.That(dropdown.captionText.text, Is.EqualTo("USA"));
        Assert.That(Face(dropdown.transform, homeName), Is.SameAs(homeTexture));
        Assert.That(Face(dropdown.transform, awayName), Is.SameAs(awayTexture));

        // TMP initializes the menu's popup tween in Start, which Edit Mode skips.
        const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(TMP_Dropdown).GetMethod("Start", privateInstance).Invoke(dropdown, null);
        try
        {
            dropdown.Show();
            Canvas.ForceUpdateCanvases();
            var popup = (RectTransform)dropdown.transform.Find("Dropdown List");
            Assert.That(popup, Is.Not.Null);
            Assert.That(popup.rect.height, Is.EqualTo(480f).Within(0.1f));
            var content = popup.Find("Viewport/Content");
            Assert.That(content.childCount, Is.EqualTo(dropdown.options.Count + 1));
            typeof(NationalKitDropdownPreview).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(preview, null);
            var usa = content.GetChild(dropdown.value + 1);
            Assert.That(Face(usa, homeName), Is.SameAs(homeTexture));
            Assert.That(Face(usa, awayName), Is.SameAs(awayTexture));
            var france = content.GetChild(dropdown.options.FindIndex(option => option.text == "France") + 1);
            Assert.That(Face(france, homeName), Is.Not.Null.And.Not.SameAs(homeTexture));
            Assert.That(Face(france, awayName), Is.Not.Null.And.Not.SameAs(awayTexture));
        }
        finally
        {
            // TMP normally defers destruction until the end of a Play Mode frame.
            foreach (string fieldName in new[] { "m_Dropdown", "m_Blocker" })
            {
                var field = typeof(TMP_Dropdown).GetField(fieldName, privateInstance);
                var generated = (GameObject)field.GetValue(dropdown);
                field.SetValue(dropdown, null);
                if (generated != null) UnityEngine.Object.DestroyImmediate(generated);
            }
        }
    }

    private static void AssertVisibleToken(RawImage image)
    {
        Assert.That(image.isActiveAndEnabled, Is.True);
        Assert.That(image.color, Is.EqualTo(Color.white));
        var target = (RenderTexture)image.texture;
        Assert.That(target.IsCreated(), Is.True);
        var previous = RenderTexture.active;
        var sample = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        try
        {
            RenderTexture.active = target;
            sample.ReadPixels(new Rect(target.width / 2, target.height / 7, 1, 1), 0, 0);
            Assert.That(sample.GetPixel(0, 0).a, Is.GreaterThan(.9f));
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(sample);
        }
    }

    private static void VerifyWorldCupSave(CampaignSetup setup)
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var store = new CampaignSaveStore(folder);
            Guid slot = store.Create(setup, null, out _);
            CampaignSave loaded = store.Load(slot);

            Assert.That(loaded.Setup.TeamName, Is.EqualTo("USA"));
            Assert.That(loaded.Setup.InternationalTeam, Is.EqualTo("USA"));
            Assert.That(loaded.Calendar.Teams[0], Is.EqualTo("USA"));
            Assert.That(loaded.Calendar.Teams, Has.Length.EqualTo(16));
            Assert.That(loaded.Calendar.Teams.Concat(loaded.Calendar.ExcludedCountries),
                Is.EquivalentTo(CreateNewGameManager.LoadWorldCupNationalities().Distinct()));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    private static CampaignSetup ValidLeagueSetup() => new CampaignSetup
    {
        Format = CampaignFormat.League,
        TeamCount = 7,
        TeamName = "Counterattack FC",
        LeagueSchedule = CampaignLeagueSchedule.SingleRoundRobin,
        StandingsTieBreaker = CampaignStandingsTieBreaker.AmongTyingTeamsFirst,
        PlayerAssistance = 2,
        HomeKitId = "juvea",
        AwayKitId = "021",
        ThirdKitId = "022",
        GoalkeeperKitId = "gk1"
    };
}
