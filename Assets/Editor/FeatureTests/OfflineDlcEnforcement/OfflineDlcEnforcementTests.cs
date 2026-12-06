using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public sealed class OfflineDlcEnforcementTests
{
    private EntitlementManager manager;
    private MockEntitlementProvider mock;
    private bool previousMode;
    private string[] previousGrants;
    private bool previousUnavailable;
    private bool previousFailure;
    private int previousDelay;
    private EntitlementAvailability previousStatus;

    [SetUp]
    public void SetUp()
    {
        manager = EntitlementManager.Instance;
        mock = manager.DevelopmentProvider;
        previousMode = OfflineContentAccess.Enabled;
        previousGrants = manager.Catalog.Keys.Where(mock.IsSelected).ToArray();
        previousUnavailable = mock.SimulateUnavailable;
        previousFailure = mock.FailInitialization;
        previousDelay = mock.InitializationDelayMilliseconds;
        previousStatus = manager.Status;
        mock.FailInitialization = false;
        mock.InitializationDelayMilliseconds = 0;
        mock.SimulateUnavailable = false;
        mock.SetAllOwned(false);
        manager.RefreshEntitlementsAsync().GetAwaiter().GetResult();
        OfflineContentAccess.Enabled = true;
    }

    [TearDown]
    public void TearDown()
    {
        OfflineContentAccess.Enabled = previousMode;
        mock.SetAllOwned(false);
        foreach (string id in previousGrants) mock.SetOwned(id, true);
        mock.SimulateUnavailable = previousUnavailable;
        mock.FailInitialization = previousFailure;
        if (previousStatus == EntitlementAvailability.Ready || previousStatus == EntitlementAvailability.Unavailable)
            manager.RefreshEntitlementsAsync().GetAwaiter().GetResult();
        else
        {
            mock.ResetInitialization();
            if (previousStatus == EntitlementAvailability.Failed)
                manager.InitializeAsync().GetAwaiter().GetResult();
        }
        mock.InitializationDelayMilliseconds = previousDelay;
    }

    [Test]
    public void OfflineSetupKeepsLockedOptionsVisibleAndRefreshesCardPoolsAndStart()
    {
        WithSetup(ApplicationManager.HotSeatGameMode, setup =>
        {
            Assert.That(setup.matchTypeDropdown.options[1].text, Is.EqualTo("International" + OfflineContentAccess.LockedSuffix));
            Assert.That(setup.homeInternationalTeamDropdown.options, Has.Count.EqualTo(18));
            Assert.That(setup.homeInternationalTeamDropdown.options.All(option => option.text.EndsWith(OfflineContentAccess.LockedSuffix)), Is.True);
            Assert.That(setup.homeKitDropdown.options.Any(option => option.text.EndsWith(OfflineContentAccess.LockedSuffix)), Is.True);
            Assert.That(setup.includeNonTabletopiaToggle.interactable || setup.includeNonTabletopiaGKToggle.interactable, Is.False);
            Assert.That(setup.includeInternationalsToggle.interactable || setup.includeInternationalsGKToggle.interactable, Is.False);

            mock.SetOwned(OfflineContentAccess.ExtraPlayers, true);
            Assert.That(setup.includeNonTabletopiaToggle.interactable && setup.includeNonTabletopiaGKToggle.interactable, Is.True);
            setup.includeNonTabletopiaToggle.SetIsOnWithoutNotify(true);
            setup.includeNonTabletopiaGKToggle.SetIsOnWithoutNotify(true);
            mock.SetOwned(OfflineContentAccess.ExtraPlayers, false);
            var proposed = setup.CaptureOnlineSetupDraft();
            Assert.That(proposed.includeNonTabletopia || proposed.includeNonTabletopiaGK, Is.False);

            mock.SetOwned(OfflineContentAccess.InternationalTeams, true);
            Assert.That(setup.includeInternationalsToggle.interactable && setup.includeInternationalsGKToggle.interactable, Is.True);
            Assert.That(setup.matchTypeDropdown.options[1].text, Is.EqualTo("International"));
            setup.matchTypeDropdown.SetValueWithoutNotify(1);
            Invoke(setup, "OnMatchTypeChanged");
            Assert.That((string)Invoke(setup, "OfflineSelectionError"), Is.Empty);
            Assert.That(setup.CaptureOnlineSetupDraft().homeTeamName, Is.EqualTo("France"));

            mock.SetOwned(OfflineContentAccess.InternationalTeams, false);
            Assert.That(setup.createGameButton.interactable, Is.False);
            Assert.That((string)Invoke(setup, "OfflineSelectionError"), Does.Contain("requires DLC ownership"));
            mock.SimulateUnavailable = true;
            manager.RefreshEntitlementsAsync().GetAwaiter().GetResult();
            Assert.That(setup.matchTypeDropdown.options[1].text, Does.EndWith(OfflineContentAccess.UnavailableSuffix));
            Assert.That((string)Invoke(setup, "OfflineSelectionError"), Does.Contain("temporarily unavailable"));
        });
    }

    [Category("CpuOnlyKit")]
    [TestCase(ApplicationManager.HotSeatGameMode)]
    [TestCase(ApplicationManager.SinglePlayerGameMode)]
    public void NewOfflineMatchStartsRedHomeAndBlueAwayAndReloadPreservesSelections(string mode)
    {
        WithSetup(mode, setup =>
        {
            Assert.That(setup.homeKitDropdown.options.Any(option => option.text.StartsWith("Squid")), Is.False);
            Assert.That(setup.awayKitDropdown.options.Any(option => option.text.StartsWith("Squid")), Is.False);
            var starting = setup.CaptureOnlineSetupDraft();
            AssertStartingOutfieldKits(starting.homeKit, starting.awayKit);
            Assert.That((string)Invoke(setup, "OfflineSelectionError"), Is.Empty);

            starting.homeKit = "Palmeiras";
            starting.awayKit = "Chelsea";
            Invoke(setup, "ApplySavedKitSelections", starting);
            setup.ReloadKitSelectionUi();
            var restored = setup.CaptureOnlineSetupDraft();
            Assert.That(restored.homeKit, Is.EqualTo("Palmeiras"));
            Assert.That(restored.awayKit, Is.EqualTo("Chelsea"));
        });
    }

    [Test]
    public void NewOnlineHostStartsRedHomeAndBlueAway()
    {
        var settings = CounterAttack.Online.OnlineModeMenu.HostDefaults();
        AssertStartingOutfieldKits(settings.homeKit, settings.awayKit);
        Assert.That(CounterAttack.Online.OnlineSetupRules.Validate(settings, allowUnnamedTeams: true), Is.Empty);
    }

    private static void AssertStartingOutfieldKits(string homeId, string awayId)
    {
        var home = TokenKitCatalog.GetPresetByIdOrAlias(homeId);
        var away = TokenKitCatalog.GetPresetByIdOrAlias(awayId);
        Assert.That(home.DisplayName, Is.EqualTo("Red"));
        Assert.That(away.DisplayName, Is.EqualTo("Blue"));
        Assert.That(home.EntitlementId, Is.EqualTo(EntitlementManager.BaseGame));
        Assert.That(away.EntitlementId, Is.EqualTo(EntitlementManager.BaseGame));
    }

    [Test]
    [Category("CpuOnlyKit")]
    public void OnlineSetupRetainsItsCatalogAndOptionsWithOfflineEnforcementEnabled()
    {
        WithSetup(ApplicationManager.OnlineGameMode, setup =>
        {
            Assert.That(setup.matchTypeDropdown.options[1].text, Is.EqualTo("International"));
            Assert.That(setup.homeInternationalTeamDropdown.options.All(option => !option.text.EndsWith(OfflineContentAccess.LockedSuffix)), Is.True);
            Assert.That(setup.homeKitDropdown.options.Any(option => option.text == "Argentina"), Is.True);
            Assert.That(setup.homeKitDropdown.options.Any(option => option.text == "Squid"), Is.False);
            Assert.That(setup.awayKitDropdown.options.Any(option => option.text == "Squid"), Is.False);
            Assert.That((string)Invoke(setup, "OfflineSelectionError"), Is.Empty);
        });
    }

    [Test]
    public void WorldCupMenuUpdatesAfterGrantAndRevocation()
    {
        var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/MainMenu.unity");
        try
        {
            var menu = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MainMenuManager>(true)).Single();
            var worldCup = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Button>(true))
                .Single(button => button.name == "WorldCupButton");
            Invoke(menu, "Start");
            try
            {
                Invoke(menu, "ShowCampaignMenu", true);
                Assert.That(worldCup.interactable, Is.False);
                mock.SetOwned(OfflineContentAccess.InternationalTeams, true);
                Assert.That(worldCup.interactable, Is.True);
                mock.SetOwned(OfflineContentAccess.InternationalTeams, false);
                Assert.That(worldCup.interactable, Is.False);
            }
            finally
            {
                Invoke(menu, "OnDestroy");
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    [Test]
    public void NewCampaignDraftExcludesUnownedCardsFromBothPools()
    {
        var setup = new CampaignSetup { Format = CampaignFormat.League, TeamName = "Test FC", TeamCount = 4 };
        var baseDraft = CampaignDraft.FromCatalog(setup, new System.Random(5));
        Assert.That(baseDraft.Available, Has.Count.EqualTo(96));
        Assert.That(baseDraft.Teams.All(team => team.GoalkeeperAt(1).EntitlementId == EntitlementManager.BaseGame
            && team.GoalkeeperAt(12).EntitlementId == EntitlementManager.BaseGame), Is.True);

        mock.SetOwned(OfflineContentAccess.ExtraPlayers, true);
        var expandedDraft = CampaignDraft.FromCatalog(setup, new System.Random(5));
        Assert.That(expandedDraft.Available, Has.Count.EqualTo(181));
        Assert.That(expandedDraft.Available.Any(player => player.EntitlementId == OfflineContentAccess.ExtraPlayers), Is.True);
    }

    [Test]
    public void RevokedWorldCupSaveCanContinueButCannotCreateAnother()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ca-offline-dlc-" + Guid.NewGuid().ToString("N"));
        var store = new CampaignSaveStore(directory);
        var setup = new CampaignSetup
        {
            Format = CampaignFormat.WorldCup, TeamCount = 16, TeamName = "Argentina", InternationalTeam = "Argentina",
            HomeKitId = "arg", AwayKitId = "args", GoalkeeperKitId = "gk1"
        };

        try
        {
            mock.SetOwned(OfflineContentAccess.InternationalTeams, true);
            Guid slot = store.Create(setup, null, out var created);
            mock.SetOwned(OfflineContentAccess.InternationalTeams, false);

            Assert.Throws<InvalidDataException>(() => store.Create(setup, null, out _));
            var resumed = store.Load(slot);
            Assert.That(resumed.Calendar.Teams, Is.EqualTo(created.Calendar.Teams));
            Assert.That(new CampaignHubData(resumed).Roster(0), Has.Count.EqualTo(18));
            var progress = new CampaignMatchDayProgress(resumed, new System.Random(5).Next);
            Assert.That(progress.Advance(), Is.True);
            Assert.That(progress.PendingPlayerMatch, Is.Not.Null);
            store.Save(slot, resumed);
            Assert.That(store.Load(slot).CurrentMatchDay, Is.EqualTo(resumed.CurrentMatchDay));

            mock.SimulateUnavailable = true;
            manager.RefreshEntitlementsAsync().GetAwaiter().GetResult();
            Assert.That(store.Load(slot).Setup.Format, Is.EqualTo(CampaignFormat.WorldCup));
            Assert.Throws<InvalidDataException>(() => store.Create(setup, null, out _));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public void ExistingMatchKitCanStayButUnownedReplacementCannotBeSelected()
    {
        var kit = TokenKitCatalog.GetAllPresets().First(preset => preset.EntitlementId == "kits_expansion");
        var replacement = TokenKitCatalog.GetAllPresets().First(preset => preset.Id != kit.Id
            && preset.EntitlementId == "kits_expansion");
        Assert.That(OfflineContentAccess.KitChangeError(kit, kit.Id), Is.Empty);
        Assert.That(OfflineContentAccess.KitChangeError(replacement, kit.Id), Does.Contain("requires DLC ownership"));
        mock.SetOwned("kits_expansion", true);
        Assert.That(OfflineContentAccess.KitChangeError(replacement, kit.Id), Is.Empty);
    }

    [Test]
    public void BaseGameCanCreateAndAdvanceAClubCampaign()
    {
        var setup = new CampaignSetup
        {
            Format = CampaignFormat.League, TeamName = "Test FC", TeamCount = 4,
            LeagueSchedule = CampaignLeagueSchedule.SingleRoundRobin,
            StandingsTieBreaker = CampaignStandingsTieBreaker.AmongTyingTeamsFirst,
            PlayerAssistance = 2,
            HomeKitId = "Liverpool", AwayKitId = "Palmeiras", ThirdKitId = "Chelsea", GoalkeeperKitId = "gk1"
        };
        Assert.That(CampaignSetupRules.Validate(setup, CampaignSetupRules.AvailableTeamCapacity()), Is.Empty);
        setup.ThirdKitId = "Atleti";
        Assert.That(CampaignSetupRules.Validate(setup, CampaignSetupRules.AvailableTeamCapacity()), Does.Contain("requires DLC ownership"));
        setup.ThirdKitId = "Chelsea";

        var draft = CampaignDraft.FromCatalog(setup, new System.Random(5));
        while (!draft.IsComplete)
        {
            int team = draft.CurrentTeamIndex;
            var card = draft.Available[0];
            Assert.That(team == 0 ? draft.TryHumanPick(card) : draft.TryCpuPick(team, card), Is.True);
        }
        Assert.That(draft.Confirm(), Is.True);

        var directory = Path.Combine(Path.GetTempPath(), "ca-offline-dlc-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new CampaignSaveStore(directory);
            Guid slot = store.Create(setup, draft, out _);
            var progress = new CampaignMatchDayProgress(store.Load(slot), _ => 0);
            Assert.That(progress.Advance(), Is.True);
            Assert.That(progress.PendingPlayerMatch, Is.Not.Null);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [TestCase(0, 1)]
    [TestCase(1, 0)]
    public void FixtureUsesOwnedHumanKitsAndRendersCpuDlcKit(int home, int away)
    {
        var setup = new CampaignSetup { Format = CampaignFormat.League, HomeKitId = "Lyon Home", GoalkeeperKitId = "gk1" };
        var matchKits = typeof(CampaignRoomMatch).Assembly.GetType("CampaignMatchKits", true);
        var select = matchKits.GetMethod("SelectWithRandom", BindingFlags.Static | BindingFlags.NonPublic);
        var kits = ((string Home, string Away, string HomeKeeper, string AwayKeeper, string Referee))
            select.Invoke(null, new object[] { setup, new[] { "Test FC", "AFC Sheffield" }, home, away, new System.Random(5) });

        string humanKit = home == 0 ? kits.Home : kits.Away;
        string cpuKit = home == 0 ? kits.Away : kits.Home;
        Assert.That(OfflineContentAccess.KitError(TokenKitCatalog.GetPresetByIdOrAlias(humanKit)), Is.Empty);
        Assert.That(OfflineContentAccess.KitError(TokenKitCatalog.GetPresetByIdOrAlias(home == 0 ? kits.HomeKeeper : kits.AwayKeeper)), Is.Empty);
        Assert.That(cpuKit, Is.EqualTo("Atleti"));
        var opponent = TokenKitCatalog.GetPresetByIdOrAlias(cpuKit);
        Assert.That(manager.GetKitOwnership(opponent), Is.EqualTo(EntitlementOwnership.NotOwned));
        var root = new GameObject("Campaign kit render test");
        root.SetActive(false);
        try
        {
            var match = root.AddComponent<MatchManager>();
            match.gameData = new MatchManager.GameData
            {
                gameSettings = new MatchManager.GameSettings { homeKit = kits.Home, awayKit = kits.Away }
            };
            var body = new GameObject("CPU token", typeof(MeshRenderer));
            body.transform.SetParent(root.transform, false);
            var decal = new GameObject("TopDecal", typeof(MeshRenderer));
            decal.transform.SetParent(body.transform, false);
            var token = body.AddComponent<PlayerToken>();
            token.isHomeTeam = home != 0;
            Invoke(match, "ApplyCurrentKitStyleToToken", token);
            var colors = new MaterialPropertyBlock();
            body.GetComponent<MeshRenderer>().GetPropertyBlock(colors);
            Assert.That((Color32)colors.GetColor("_BaseColor"), Is.EqualTo((Color32)opponent.Style.bodyColor));
            Assert.That(decal.GetComponent<MeshRenderer>().sharedMaterial?.name,
                Is.EqualTo($"TokenDecal_{opponent.Style.GetCacheKey()}"));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Category("CpuOnlyKit")]
    [TestCase("editHomeKitDropdown", "homeKit", "Atleti")]
    [TestCase("editAwayKitDropdown", "awayKit", "Atleti")]
    public void PauseKitDropdownMarksAndRejectsAnUnownedReplacement(string dropdownField, string settingsField, string kitId)
    {
        var previousMatch = MatchManager.Instance;
        var root = new GameObject("Pause kit test");
        root.SetActive(false);
        try
        {
            var match = root.AddComponent<MatchManager>();
            var menu = root.AddComponent<PauseMenuManager>();
            foreach (string field in new[] { "editHomeKitDropdown", "editAwayKitDropdown", "editHomeGKKitDropdown", "editAwayGKKitDropdown" })
            {
                var control = new GameObject(field, typeof(RectTransform));
                control.transform.SetParent(root.transform, false);
                typeof(PauseMenuManager).GetField(field).SetValue(menu, control.AddComponent<TMP_Dropdown>());
            }

            var settings = new MatchManager.GameSettings
            {
                homeKit = "Liverpool", awayKit = "Everton", homeGKKit = "gk1", awayGKKit = "gk2",
                weatherConditions = "Clear", ballColor = "White"
            };
            MatchManager.Instance = match;
            match.gameData = new MatchManager.GameData { gameSettings = settings };
            Invoke(menu, "RefreshEditSettingsControls", false);
            var dropdown = (TMP_Dropdown)typeof(PauseMenuManager).GetField(dropdownField).GetValue(menu);
            Assert.That(dropdown.options.Any(option => option.text.StartsWith("Squid")), Is.False);
            var replacement = TokenKitCatalog.GetPresetByIdOrAlias(kitId);
            Assert.That(manager.GetKitOwnership(replacement), Is.EqualTo(EntitlementOwnership.NotOwned));
            int locked = dropdown.options.FindIndex(option => option.text == replacement.DisplayName + OfflineContentAccess.LockedSuffix);
            Assert.That(locked, Is.GreaterThanOrEqualTo(0));
            int current = dropdown.value;
            var fieldInfo = typeof(MatchManager.GameSettings).GetField(settingsField);
            object previousKit = fieldInfo.GetValue(settings);
            dropdown.SetValueWithoutNotify(locked);
            Invoke(menu, "OnEditSettingsDropdownChanged", locked);
            Assert.That(fieldInfo.GetValue(settings), Is.EqualTo(previousKit));
            Assert.That(dropdown.value, Is.EqualTo(current));
        }
        finally
        {
            MatchManager.Instance = previousMatch;
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    [Category("CpuOnlyKit")]
    public void OnlineSetupAndPauseCannotOfferTheReservedKit()
    {
        var setup = CounterAttack.Online.OnlineModeMenu.HostDefaults();
        setup.awayKit = "Squid";
        Assert.That(CounterAttack.Online.OnlineSetupRules.Validate(setup, allowUnnamedTeams: true),
            Does.Contain("available outfield kit"));
        var roomSettings = typeof(CounterAttack.Online.OnlineModeMenu).Assembly.GetType("CounterAttack.Online.OnlineRoomSettings");
        var fieldType = roomSettings.GetNestedType("Field", BindingFlags.NonPublic);
        var options = roomSettings.GetMethod("Options", BindingFlags.NonPublic | BindingFlags.Static);
        var matchSettings = new MatchManager.GameSettings { matchType = "Regular", awayKit = "Squid" };
        foreach (string name in new[] { "HomeKit", "AwayKit" })
        {
            var kits = (System.Collections.Generic.IEnumerable<(string value, string label)>)
                options.Invoke(null, new[] { Enum.Parse(fieldType, name), (object)matchSettings });
            Assert.That(kits.Select(kit => kit.value), Does.Not.Contain("Squid"));
        }
    }

    private static void WithSetup(string mode, Action<CreateNewGameManager> verify)
    {
        var previousApp = ApplicationManager.Instance;
        string previousMode = previousApp?.SelectedRoomGameMode;
        ApplicationManager.EnsureInstanceExists();
        var app = ApplicationManager.Instance;
        app.SetSelectedRoomGameMode(mode);
        var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/CreateNewGameScene.unity");
        try
        {
            var setup = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CreateNewGameManager>(true)).Single();
            setup.includeTabletopiaToggle.SetIsOnWithoutNotify(true);
            setup.includeTabletopiaGKToggle.SetIsOnWithoutNotify(true);
            foreach (string method in new[] { "SetDropDownOptions", "ConfigurePlayerAssistanceDropdown",
                         "InitializeInternationalTeamSelectionUi", "InitializeKitSelectionUi", "OnMatchTypeChanged",
                         "BindOfflineEntitlements" })
                Invoke(setup, method);
            try
            {
                verify(setup);
            }
            finally
            {
                Invoke(setup, "OnDestroy");
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            if (previousApp != null) app.SetSelectedRoomGameMode(previousMode);
            else UnityEngine.Object.DestroyImmediate(app.gameObject);
        }
    }

    private static object Invoke(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
}
