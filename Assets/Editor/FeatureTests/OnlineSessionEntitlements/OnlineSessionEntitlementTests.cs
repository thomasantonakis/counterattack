using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class OnlineSessionEntitlementTests
{
    private const string Extra = "players_expansion";
    private const string Kits = "kits_expansion";
    private const string International = "international_teams";
    private const string Match = "test-lobby";
    private const string HostId = "host-eos";
    private const string GuestId = "guest-eos";
    private static readonly OnlineCompatibility Compatibility = new(OnlineSessionWire.Version, "rules", "catalog");
    private readonly Queue<(OnlineSessionChannel target, string sender, byte[] packet)> packets = new();
    private OnlineSetupHostChannel host;
    private OnlineSetupGuestChannel guest;
    private MockEntitlementProvider hostMock, guestMock;
    private EntitlementManager hostManager, guestManager;
    private OnlineDraftCard[] cards;
    private double now;

    [TestCase(OnlineSharingPolicy.IndividualOwnership, true, EntitlementOwnership.Owned)]
    [TestCase(OnlineSharingPolicy.IndividualOwnership, false, EntitlementOwnership.Unknown)]
    [TestCase(OnlineSharingPolicy.EitherParticipantOwns, false, EntitlementOwnership.Owned)]
    [TestCase(OnlineSharingPolicy.BothParticipantsOwn, true, EntitlementOwnership.Unknown)]
    [TestCase(OnlineSharingPolicy.HostOwns, false, EntitlementOwnership.Owned)]
    public void SharingPoliciesPreserveUnknown(OnlineSharingPolicy policy, bool hostSelection, EntitlementOwnership expected)
    {
        Assert.That(OnlineSessionPermissions.Evaluate(policy, EntitlementOwnership.Owned,
            EntitlementOwnership.Unknown, hostSelection), Is.EqualTo(expected));
    }

    [Test]
    public void AuthoredHostPoolControlsFollowSharedGrantsAndClearAfterRefund()
    {
        Open();
        WithAuthoredSetup(ui =>
        {
            ui.GetComponent<OnlineSetupView>().Configure(host.Client);
            var paid = new[] { ui.includeNonTabletopiaToggle, ui.includeNonTabletopiaGKToggle,
                ui.includeInternationalsToggle, ui.includeInternationalsGKToggle };
            Assert.That(paid.All(toggle => !toggle.interactable && !toggle.isOn), Is.True);
            Assert.That(ui.includeTabletopiaToggle.interactable && ui.includeTabletopiaGKToggle.interactable, Is.True);

            guestMock.SetOwned(Extra, true);
            Tick();
            Assert.That(paid.Take(2).All(toggle => toggle.interactable), Is.True);
            Assert.That(paid.Skip(2).All(toggle => !toggle.interactable), Is.True);
            hostMock.SetOwned(International, true);
            Tick();
            Assert.That(paid.All(toggle => toggle.interactable), Is.True);
            foreach (var toggle in paid) toggle.isOn = true;
            Pump();
            Assert.That(paid.All(toggle => toggle.isOn), Is.True);
            ui.includeTabletopiaToggle.isOn = false;
            ui.includeTabletopiaGKToggle.isOn = false;
            Pump();

            guestMock.SetOwned(Extra, false);
            hostMock.SetOwned(International, false);
            Tick();
            Assert.That(paid.All(toggle => !toggle.interactable && !toggle.isOn), Is.True);
            var guestSettings = guest.Client.ViewSettings();
            Assert.That(guestSettings.includeTabletopia && guestSettings.includeTabletopiaGK, Is.True);
            Assert.That(guestSettings.includeNonTabletopia || guestSettings.includeNonTabletopiaGK ||
                guestSettings.includeInternationals || guestSettings.includeInternationalsGK, Is.False);
        });
    }

    [Test]
    public void GuestKitSelectedDuringGrantAgreementAppearsOnHostSetup()
    {
        Open();
        WithAuthoredSetup(ui =>
        {
            var view = ui.GetComponent<OnlineSetupView>();
            view.Configure(guest.Client);
            var original = guest.Client.ViewSettings();
            var compatible = TokenKitCatalog.GetAllPresets().First(kit =>
            {
                if (kit.EntitlementId != Kits) return false;
                var proposed = OnlineSetupRules.Copy(original);
                proposed.awayKit = kit.Id;
                return string.IsNullOrEmpty(OnlineSetupRules.Validate(proposed));
            });
            int index = ui.awayKitDropdown.options.FindIndex(option => option.text == compatible.DisplayName + OfflineContentAccess.LockedSuffix);
            Assert.That(index, Is.GreaterThanOrEqualTo(0));
            var label = ui.awayKitDropdown.captionText.GetTextInfo(ui.awayKitDropdown.options[index].text);
            Assert.That(label.characterInfo.Take(label.characterCount).Count(character =>
                character.elementType == TMPro.TMP_TextElementType.Sprite), Is.EqualTo(1));
            guestMock.SetOwned(Kits, true);
            now += 1;
            guest.Tick();
            Assert.That(guest.Entitlements.Agreed, Is.False);
            ui.awayKitDropdown.value = index;
            Assert.That(guest.Client.Dirty, Is.True);
            Assert.That(guest.Client.Pending, Is.False);
            Pump();

            Assert.That(host.Client.Capture().settings.awayKit, Is.EqualTo(compatible.Id));
            view.Configure(host.Client);
            Assert.That(ui.CaptureOnlineSetupDraft().awayKit, Is.EqualTo(compatible.Id));
            Assert.That(ui.awayKitDropdown.captionText.text, Is.EqualTo(compatible.DisplayName));
            Assert.That(ui.homeKitDropdown.captionText.richText && ui.homeKitDropdown.itemText.richText, Is.True);
        });
    }

    private static void WithAuthoredSetup(Action<CreateNewGameManager> test)
    {
        bool createdApp = ApplicationManager.Instance == null;
        ApplicationManager.EnsureInstanceExists();
        var app = ApplicationManager.Instance;
        string originalMode = app.SelectedRoomGameMode;
        Scene scene = default;
        try
        {
            app.SetSelectedRoomGameMode(ApplicationManager.OnlineGameMode);
            scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/CreateNewGameScene.unity");
            var ui = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CreateNewGameManager>(true)).Single();
            foreach (string method in new[] { "SetDropDownOptions", "ConfigurePlayerAssistanceDropdown", "InitializeInternationalTeamSelectionUi", "InitializeKitSelectionUi" })
                typeof(CreateNewGameManager).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null);
            ui.halfDurationSlider.minValue = 15;
            ui.halfDurationSlider.maxValue = 60;
            test(ui);
        }
        finally
        {
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            app.SetSelectedRoomGameMode(originalMode);
            if (createdApp) UnityEngine.Object.DestroyImmediate(app.gameObject);
        }
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public void BothSeatsUseSameDraftEligibility(bool hostOwns, bool guestOwns)
    {
        Open(hostGrants: hostOwns ? new[] { Extra } : null, guestGrants: guestOwns ? new[] { Extra } : null);
        var settings = host.Client.ViewSettings();
        settings.includeNonTabletopia = settings.includeNonTabletopiaGK = true;
        host.Client.Edit(settings);
        Pump();
        ConfirmAndStart();
        var expected = hostOwns || guestOwns;
        Assert.That(host.Entitlements.Frozen.EligibleCards(cards).Any(c => c.EntitlementId == Extra && c.goalkeeper), Is.EqualTo(expected));
        Assert.That(host.Entitlements.Frozen.EligibleCards(cards).Any(c => c.EntitlementId == Extra && !c.goalkeeper), Is.EqualTo(expected));
        Assert.That(guest.Entitlements.Frozen.EligibleCards(cards).Select(c => c.id),
            Is.EqualTo(host.Entitlements.Frozen.EligibleCards(cards).Select(c => c.id)));
        Assert.That(guest.Draft.Capture().available, Is.EqualTo(host.Draft.Capture().available));
        var offers = guest.Draft.Capture().available;
        Assert.That(offers.Any(id => cards.Single(c => c.id == id).EntitlementId == Extra), Is.EqualTo(expected));
        if (guestOwns && !hostOwns) Assert.That(hostManager.IsOwned(Extra), Is.False);
        if (hostOwns && !guestOwns) Assert.That(guestManager.IsOwned(Extra), Is.False);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void GenericKitsAreSelectableByOwnerAndRenderableByOpponent(bool hostOwns)
    {
        Open(hostGrants: hostOwns ? new[] { Kits } : null, guestGrants: hostOwns ? null : new[] { Kits });
        var owner = hostOwns ? host.Client : guest.Client;
        var opponent = hostOwns ? guest.Client : host.Client;
        var settings = owner.ViewSettings();
        var available = TokenKitCatalog.GetAllPresets().Where(k => k.EntitlementId == Kits);
        foreach (var kit in available)
        {
            if (hostOwns) settings.homeKit = kit.Id;
            else settings.awayKit = kit.Id;
            if (string.IsNullOrEmpty(OnlineSetupRules.Validate(settings))) break;
        }
        Assert.That(OnlineSetupRules.Validate(settings), Is.Empty);
        string selectedId = hostOwns ? settings.homeKit : settings.awayKit;
        owner.Edit(settings);
        Pump();

        var otherSettings = opponent.ViewSettings();
        Assert.That(hostOwns ? otherSettings.homeKit : otherSettings.awayKit, Is.EqualTo(selectedId));
        Assert.That(opponent.Entitlements.Current.CanSelect(Kits, opponent.Team), Is.False);
        var preview = new GameObject("Opponent kit preview", typeof(RawImage));
        try
        {
            var preset = TokenKitCatalog.GetPresetByIdOrAlias(selectedId);
            var image = preview.GetComponent<RawImage>();
            TokenFaceUiRenderer.Render(image, null, preset.Style, 8, 24, 20);
            Assert.That(image.texture, Is.Not.Null);
        }
        finally { UnityEngine.Object.DestroyImmediate(preview); }

        var forbidden = opponent.ViewSettings();
        var otherKit = available.First(kit => {
            if (hostOwns) forbidden.awayKit = kit.Id;
            else forbidden.homeKit = kit.Id;
            return string.IsNullOrEmpty(OnlineSetupRules.Validate(forbidden));
        });
        opponent.Edit(forbidden);
        Pump();
        Assert.That(opponent.LastReply, Is.EqualTo(OnlineCommandStatus.IllegalAction));
        Assert.That(hostOwns ? host.Authority.Capture().settings.awayKit : host.Authority.Capture().settings.homeKit,
            Is.Not.EqualTo(otherKit.Id));
    }

    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public void SingleInternationalGrantEnablesEverySquadAndBothKits(bool hostOwns, bool guestOwns)
    {
        Open(hostGrants: hostOwns ? new[] { International } : null, guestGrants: guestOwns ? new[] { International } : null);
        var permissions = guest.Entitlements.Current;
        var nationalCards = permissions.EligibleCards(cards).Where(c => c.EntitlementId == International).ToArray();
        Assert.That(nationalCards.Select(c => c.country).Distinct().Count(), Is.EqualTo(18));
        Assert.That(nationalCards.GroupBy(c => c.country).All(squad => squad.Count(c => c.goalkeeper) == 2 && squad.Count() == 18), Is.True);
        Assert.That(TokenKitCatalog.GetAllPresets().Count(kit => kit.EntitlementId == International
            && permissions.CanSelect(kit.EntitlementId, OnlineTeam.Home) && permissions.CanSelect(kit.EntitlementId, OnlineTeam.Away)), Is.EqualTo(36));
        host.Client.Edit(InternationalSettings(host.Client.ViewSettings()));
        Pump();
        Assert.That(guest.Client.ViewSettings().matchType, Is.EqualTo("International"));
        ConfirmAndStart();
        var state = guest.Draft.Capture();
        Assert.That(state.home.All(c => c.country == state.settings.homeTeamName), Is.True);
        Assert.That(state.away.All(c => c.country == state.settings.awayTeamName), Is.True);
    }

    [Test]
    public void NeitherOwnsInternationalButCanStartRegular()
    {
        Open();
        Assert.That(host.Client.EntitlementError(InternationalSettings(host.Client.ViewSettings())), Does.Contain("requires DLC"));
        Assert.That(guest.Entitlements.Current.InternationalAvailable, Is.False);
        ConfirmAndStart();
    }

    [Test]
    public void OutageKeepsUnknownButDoesNotBlockRegularOrOverrideAConfirmedOwner()
    {
        Open(hostGrants: new[] { Extra });
        guestMock.SimulateUnavailable = true;
        guestManager.RefreshEntitlementsAsync().GetAwaiter().GetResult();
        Tick();
        var permissions = host.Entitlements.Current;
        Assert.That(permissions.Ownership(Extra, OnlineTeam.Away), Is.EqualTo(EntitlementOwnership.Owned));
        Assert.That(permissions.Ownership(International, OnlineTeam.Home), Is.EqualTo(EntitlementOwnership.Unknown));
        Assert.That(host.Client.EntitlementError(InternationalSettings(host.Client.ViewSettings())), Does.Contain("temporarily unavailable"));
        ConfirmAndStart();
    }

    [Test]
    public void BaseAuthorizationAppliesWithDevelopmentEnforcementOff()
    {
        Open(enforce: false, guestBaseAuthorized: false);
        Assert.That(host.Entitlements.Agreed && guest.Entitlements.Agreed, Is.True);
        Assert.That(host.Client.Confirm(host.Client.ViewSettings()), Is.False);
        Assert.That(host.Client.EntitlementError(host.Client.ViewSettings()), Does.Contain("base-game"));
    }

    [Test]
    public void DisabledEnforcementKeepsBundledDraftAndKitsAvailable()
    {
        Open(enforce: false);
        Assert.That(guest.Entitlements.Current.EligibleCards(cards), Is.EqualTo(cards));
        Assert.That(guest.Entitlements.Current.CanSelect(Kits, OnlineTeam.Away), Is.True);
        host.Client.Edit(InternationalSettings(host.Client.ViewSettings()));
        Pump();
        ConfirmAndStart();
        Assert.That(guest.Draft.Capture().settings.matchType, Is.EqualTo("International"));
    }

    [TestCase("unknown")]
    [TestCase("duplicate")]
    [TestCase("bad-version")]
    [TestCase("missing-fields")]
    [TestCase("bad-status")]
    [TestCase("outage-with-grants")]
    [TestCase("stale")]
    [TestCase("wrong-sender")]
    [TestCase("wrong-nonce")]
    [TestCase("wrong-match")]
    public void InvalidOwnershipDoesNotReplaceCurrentAgreement(string problem)
    {
        Open();
        string agreement = host.Entitlements.Current.Agreement;
        var report = new OnlineOwnershipReport { policyVersion = OnlineSessionEntitlements.PolicyVersion, revision = 2,
            availability = EntitlementAvailability.Ready, baseAuthorized = true, enforce = true, owned = new[] { Extra } };
        if (problem == "unknown") report.owned = new[] { "some.other.product" };
        if (problem == "duplicate") report.owned = new[] { Extra, Extra };
        if (problem == "bad-version") report.policyVersion++;
        if (problem == "missing-fields") report.baseAuthorized = null;
        if (problem == "bad-status") report.availability = (EntitlementAvailability)100;
        if (problem == "outage-with-grants") report.availability = EntitlementAvailability.Unavailable;
        if (problem == "stale") report.revision = 1;
        var message = new OnlineSessionMessage { kind = "ownership", ownership = report,
            nonce = problem == "wrong-nonce" ? Guid.NewGuid().ToString("N") : host.Nonce,
            matchId = problem == "wrong-match" ? "another-lobby" : Match };
        foreach (var packet in OnlineSessionWire.Encode(message))
            Assert.That(host.Receive(problem == "wrong-sender" ? "another-account" : GuestId, packet, packet.Length), Is.False);
        Assert.That(host.Entitlements.Current.Agreement, Is.EqualTo(agreement));
        Assert.That(host.Entitlements.Agreed, Is.True);
    }

    [Test]
    public void PurchaseThenRefundDuringStartKeepsBothSeatsInSetup()
    {
        Open();
        guestMock.SetOwned(International, true);
        Tick();
        host.Client.Edit(InternationalSettings(host.Client.ViewSettings()));
        Pump();
        Confirm(host.Client);
        Confirm(guest.Client);
        Assert.That(host.Client.Confirm(host.Client.ViewSettings()), Is.True);
        guestMock.SetOwned(International, false);
        Pump();
        Assert.That(host.Client.Phase, Is.EqualTo("setup"));
        Assert.That(guest.Client.Phase, Is.EqualTo("setup"));
        Assert.That(host.Entitlements.Frozen, Is.Null);
        Assert.That(host.Client.BothReady, Is.False);
        Assert.That(host.Client.EntitlementError(host.Client.ViewSettings()), Does.Contain("requires DLC"));
    }

    [Test]
    public void ActiveDraftSurvivesRevocationAndReconnectButNextDraftRecalculates()
    {
        Open(guestGrants: new[] { International });
        host.Client.Edit(InternationalSettings(host.Client.ViewSettings()));
        Pump();
        ConfirmAndStart();
        string agreement = guest.Entitlements.Frozen.Agreement;
        guestMock.SetOwned(International, false);
        Tick();
        Assert.That(guest.Entitlements.Frozen.InternationalAvailable, Is.True);
        Assert.That(guestManager.GetInternationalTeamOwnership("England"), Is.EqualTo(EntitlementOwnership.NotOwned));

        host.TransportLost();
        guest.TransportLost();
        host.Begin();
        Pump();
        Assert.That(guest.Entitlements.Frozen.Agreement, Is.EqualTo(agreement));
        Assert.That(guest.Draft.Capture().phase, Is.EqualTo("review"));

        Assert.That(guest.Client.ReturnToSetup(), Is.True);
        Pump();
        Assert.That(host.Entitlements.Frozen ?? guest.Entitlements.Frozen, Is.Null);
        Assert.That(guest.Entitlements.Current.InternationalAvailable, Is.False);
    }

    [Test]
    public void SetupReconnectRefreshesBothReportsBeforeAnotherMatch()
    {
        Open(guestGrants: new[] { International });
        string oldNonce = host.Nonce;
        Assert.That(host.Entitlements.Current.InternationalAvailable, Is.True);
        host.TransportLost();
        guest.TransportLost();
        guestMock.SetOwned(International, false);
        host.Begin();
        Pump();
        Assert.That(host.Nonce, Is.Not.EqualTo(oldNonce));
        Assert.That(host.Entitlements.Agreed && guest.Entitlements.Agreed, Is.True);
        Assert.That(host.Entitlements.Current.InternationalAvailable, Is.False);
        ConfirmAndStart();
    }

    [Test]
    public void ACheckpointWithPaidKitsCanResumeAndReconnectAfterRevocation()
    {
        Open(resume: true);
        Tick();
        Assert.That(host.ResumeAcknowledged, Is.True);
        Assert.That(guest.ResumeData.gameSettings.homeKit, Is.EqualTo(TokenKitCatalog.GetAllPresets().First(k => k.EntitlementId == Kits).Id));
        Assert.That(guestManager.IsOwned(Kits), Is.False);
        Assert.That(guest.Draft, Is.Null);

        host.TransportLost();
        guest.TransportLost();
        host.Begin();
        Pump();
        Tick();
        Assert.That(guest.Ready, Is.True);
        Assert.That(guest.ResumeData.rosters.home.Count, Is.EqualTo(16));
    }

    [Test]
    public void GuestCanOptInForBothSeats()
    {
        Open(enforce: false, guestEnforces: true);
        Assert.That(host.Entitlements.Current.Enforce && guest.Entitlements.Current.Enforce, Is.True);
        Assert.That(host.Entitlements.Current.InternationalAvailable, Is.False);
    }

    [Test]
    public void LeavingDoesNotCarryClaimsIntoAnotherOpponentOrPersonalOwnership()
    {
        Open(hostGrants: new[] { International, Extra });
        var personal = guestManager;
        Assert.That(guest.Entitlements.Current.InternationalAvailable, Is.True);
        guest.Leave();
        Pump();
        Assert.That(host.PeerLeft, Is.True);
        Assert.That(host.Entitlements.Current ?? guest.Entitlements.Current, Is.Null);
        Assert.That(personal.GetOwnedEntitlements(), Is.EqualTo(new[] { EntitlementManager.BaseGame }));
        Open(guestIdentity: "different-guest");
        Assert.That(host.Entitlements.Current.GuestAccount, Is.EqualTo("different-guest"));
        Assert.That(host.Entitlements.Current.InternationalAvailable, Is.False);
    }

    private void Open(string[] hostGrants = null, string[] guestGrants = null, bool enforce = true,
        bool guestBaseAuthorized = true, string guestIdentity = GuestId, bool guestEnforces = false, bool resume = false)
    {
        packets.Clear();
        var issues = new List<string>();
        var catalog = ContentEntitlementCatalog.Read(Resources.Load<TextAsset>("dlc-catalog").text, issues);
        cards = OnlineDraftCatalog.Load();
        var inspection = ContentEntitlementCatalog.Inspect(catalog, cards, TokenKitCatalog.GetAllPresets());
        Assert.That(issues, Is.Empty);
        Assert.That(inspection.Issues, Is.Empty);
        var teams = inspection.InternationalTeams;
        hostMock = new MockEntitlementProvider(catalog.Keys);
        guestMock = new MockEntitlementProvider(catalog.Keys);
        foreach (string id in hostGrants ?? Array.Empty<string>()) hostMock.SetOwned(id, true);
        foreach (string id in guestGrants ?? Array.Empty<string>()) guestMock.SetOwned(id, true);
        hostManager = new EntitlementManager(hostMock, catalog, teams);
        guestManager = new EntitlementManager(guestMock, catalog, teams, guestBaseAuthorized);
        hostManager.InitializeAsync().GetAwaiter().GetResult();
        guestManager.InitializeAsync().GetAwaiter().GetResult();
        var protocol = new OnlineMatchProtocol(Match, HostId, guestIdentity, HostId, Compatibility);
        protocol.BindAuthenticatedAccount(HostId, "host-connection", Compatibility);
        var settings = OnlineSetupAgreementEditorTests.Valid();
        settings.draft = "Arcade";
        settings.gkDraft = "Arcade";
        settings = WithCompatibleKits(settings,
            TokenKitCatalog.GetAllPresets().Where(kit => kit.EntitlementId == EntitlementManager.BaseGame),
            TokenKitCatalog.GetAllPresets().Where(kit => kit.EntitlementId == EntitlementManager.BaseGame));
        host = new OnlineSetupHostChannel(protocol, "host-connection", guestIdentity, settings, () => now);
        guest = new OnlineSetupGuestChannel(Match, HostId, Compatibility, OnlineTeam.Home, () => now);
        host.EnableEntitlements(new OnlineSessionEntitlements(hostManager, () => enforce, Match, HostId, guestIdentity, OnlineTeam.Home, true), cards);
        guest.EnableEntitlements(new OnlineSessionEntitlements(guestManager, () => guestEnforces, Match, HostId, guestIdentity, OnlineTeam.Home, false), cards);
        if (resume)
        {
            var recorded = new MatchManager.GameData
            {
                gameSettings = JsonConvert.DeserializeObject<MatchManager.GameSettings>(JsonConvert.SerializeObject(settings)),
                openingSetup = new MatchOpeningSetup(),
                playSessionId = Guid.NewGuid().ToString("N")
            };
            recorded.gameSettings.homeKit = TokenKitCatalog.GetAllPresets().First(k => k.EntitlementId == Kits).Id;
            for (int jersey = 1; jersey <= 16; jersey++)
            {
                recorded.rosters.home.Add(jersey.ToString(), new MatchManager.RosterPlayer());
                recorded.rosters.away.Add(jersey.ToString(), new MatchManager.RosterPlayer());
            }
            typeof(OnlineSetupHostChannel).GetMethod("EnableResume", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(host, new object[] { recorded });
        }
        else host.EnableDraft(s => new OnlineDraftAuthority(protocol, s, host.Entitlements.Frozen.EligibleCards(cards), _ => 0, () => 1));
        host.Outgoing += packet => packets.Enqueue((guest, HostId, packet));
        guest.Outgoing += packet => packets.Enqueue((host, guestIdentity, packet));
        host.Begin();
        Pump();
        Assert.That(host.Entitlements.Agreed && guest.Entitlements.Agreed, Is.True);
    }

    private static GameSettings InternationalSettings(GameSettings settings)
    {
        settings.matchType = settings.draft = settings.gkDraft = "International";
        settings.squadSize = "18";
        settings.homeTeamName = "England";
        settings.awayTeamName = "Germany";
        var kits = TokenKitCatalog.GetAllPresets();
        return WithCompatibleKits(settings, kits.Where(k => k.DisplayName.StartsWith("England", StringComparison.Ordinal)),
            kits.Where(k => k.DisplayName.StartsWith("Germany", StringComparison.Ordinal)));
    }

    private static GameSettings WithCompatibleKits(GameSettings settings,
        IEnumerable<TokenKitPreset> homeKits, IEnumerable<TokenKitPreset> awayKits)
    {
        var keepers = TokenKitCatalog.GetAllPresets().Where(k => k.Id.StartsWith("gk", StringComparison.Ordinal)).ToArray();
        foreach (var home in homeKits.Where(k => !k.Id.StartsWith("gk", StringComparison.Ordinal)))
        foreach (var away in awayKits.Where(k => !k.Id.StartsWith("gk", StringComparison.Ordinal)))
        foreach (var homeKeeper in keepers)
        foreach (var awayKeeper in keepers)
        {
            settings.homeKit = home.Id;
            settings.awayKit = away.Id;
            settings.homeGKKit = homeKeeper.Id;
            settings.awayGKKit = awayKeeper.Id;
            if (string.IsNullOrEmpty(OnlineSetupRules.Validate(settings))) return settings;
        }
        throw new AssertionException("Fixture requires compatible kits.");
    }

    private void ConfirmAndStart()
    {
        Confirm(host.Client);
        Confirm(guest.Client);
        Confirm(host.Client);
        Assert.That(host.Entitlements.Frozen?.Agreement, Is.Not.Null);
        Assert.That(guest.Entitlements.Frozen?.Agreement, Is.EqualTo(host.Entitlements.Frozen.Agreement));
        Assert.That(guest.Draft, Is.Not.Null);
    }

    private void Confirm(OnlineSetupClient client)
    {
        Assert.That(client.Confirm(client.ViewSettings()), Is.True,
            client.EntitlementError(client.ViewSettings()) ?? client.LastReply?.ToString());
        Pump();
    }

    private void Tick()
    {
        now += 1;
        host.Tick();
        guest.Tick();
        Pump();
    }

    private void Pump()
    {
        int remaining = 128;
        while (packets.Count > 0 && remaining-- > 0)
        {
            var (target, sender, packet) = packets.Dequeue();
            target.Receive(sender, packet, packet.Length);
        }
        Assert.That(packets, Is.Empty, "Reliable setup messages should settle.");
    }
}
