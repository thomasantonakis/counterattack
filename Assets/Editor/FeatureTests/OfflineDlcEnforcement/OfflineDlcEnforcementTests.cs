using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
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

    [Test]
    public void OnlineSetupRetainsItsCatalogAndOptionsWithOfflineEnforcementEnabled()
    {
        WithSetup(ApplicationManager.OnlineGameMode, setup =>
        {
            Assert.That(setup.matchTypeDropdown.options[1].text, Is.EqualTo("International"));
            Assert.That(setup.homeInternationalTeamDropdown.options.All(option => !option.text.EndsWith(OfflineContentAccess.LockedSuffix)), Is.True);
            Assert.That(setup.homeKitDropdown.options.Any(option => option.text == "Argentina"), Is.True);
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
