# Entitlement engine and multiplayer session permissions

The DLC catalog defines packages. The existing card and kit metadata identifies package membership, and the Phase 1 inspector derives each international team from a complete squad and its home and away kits. The catalog has 18 complete national squads and 18 home/away kit pairs. World Cup selects its field dynamically. All 114 active kits are classified. The 78 non-national presets comprise 30 base kits and 48 kits in `kits_expansion`. The tools-only kit matrix input is outside runtime catalog loading.

## Architecture and API

`EntitlementManager.Instance` is a Unity-session service. It initializes before the first scene, survives scene switches and resets on entry to a new Play session even when domain reload is disabled. Unity code calls it on the main thread. A public constructor supports isolated tests and future composition with a distributor provider.

| API | Use |
| --- | --- |
| `Catalog` | Read-only catalog definitions keyed by entitlement ID |
| `Status`, `IsReady`, `LastError`, `ProviderName` | Inspect initialization or availability |
| `InitializeAsync()`, `RefreshEntitlementsAsync()` | Initialize and request an updated snapshot |
| `GetOwnership(id)`, `IsOwned(id)`, `GetOwnedEntitlements()` | Query one entitlement or read a confirmed snapshot |
| `OwnershipChanged`, `StatusChanged` | Observe snapshot and availability updates |
| `GetPlayerOwnership`, `GetGoalkeeperOwnership`, `GetDraftCardOwnership`, `GetKitOwnership` | Resolve an existing content record's entitlement |
| `TryGetInternationalTeamEntitlement`, `GetInternationalTeamOwnership` | Query a country with a validated squad and kit pair |

`IEntitlementProvider` exposes asynchronous initialization and refresh, a complete owned-entitlement snapshot when ready, a per-ID query, explicit availability and error state, and a change notification. Future providers should translate distributor product IDs before publishing their snapshot. Consumers query the manager. The manager serializes provider operations and uses a cached set for synchronous lookups. Providers publish notifications on the Unity main thread.

### Ownership semantics

- **Owned** means base-game authorization or confirmed provider ownership of a catalogued DLC. The current bootstrap assumes the running base game is authorized. A future production bootstrap must supply the actual base authorization result.
- **NotOwned** means a ready provider omitted the catalogued DLC from its complete ownership snapshot, or the base-game authorization decision was negative.
- **Unknown** covers pending initialization, failed or unavailable ownership, and invalid or missing IDs. Those metadata issues produce a diagnostic. When refresh fails, the manager withdraws previous DLC confirmations and reports its failure status.
- A malformed bundled product catalog fails initialization. Unclassified content rows remain diagnostics and do not invalidate otherwise complete product definitions.
- Standalone builds exclude the mock and Editor controls. With the current standalone configuration, the manager reports **Unavailable** and confirms no DLC. Normal non-commercial standalone builds leave DLC enforcement disabled. The development base-game authorization still applies.

## Unity testing controls

Open **Tools → Counter Attack → Entitlements**. The window shows the active provider, readiness, error details and the live ownership result beside each catalog entry. The mock starts with the base game only. Use **All DLCs owned** or **Base game only** for presets. Configure a custom state by checking individual DLCs to simulate purchases and clearing them to simulate refunds. Changes publish immediately while the provider is ready.

Use **Refresh** to simulate re-reading the configured grants. Check **Simulate unavailable ownership** and refresh to test losing the ownership service. Clear the toggle and refresh to recover. To simulate an initialization failure or latency, configure the failure or delay and press **Initialize**. The button resets provider initialization while preserving the mock's selected grants. These controls are session-local. Starting Play Mode starts a new mock session.

Example queries from a diagnostic or future consumer:

```csharp
var entitlements = EntitlementManager.Instance;
await entitlements.InitializeAsync();
var outfielder = entitlements.GetPlayerOwnership(player);
var goalkeeper = entitlements.GetGoalkeeperOwnership(keeper);
var kitStatus = entitlements.GetKitOwnership(kit);
var countryStatus = entitlements.GetInternationalTeamOwnership("Argentina");
```

## Phase 3 status

PR #78 includes catalog classification, an Editor mock, and Editor-only entitlement enforcement for new offline match and Campaign setup. World Cup and International Match use `international_teams`. Existing saves can continue with recorded content. The new Campaign roster is checked again when it is committed, and the pause kit selector permits keeping a recorded kit. [Phase 3 implementation and verification](OfflineDlcEnforcement.md).

The bundled catalog classifies all 469 outfield cards, 52 goalkeeper cards and 114 runtime kits. The separate tools-only kit matrix is outside runtime entitlement checks. A standalone provider, real base authorization, rollout settings, packaged smoke testing and a live active-match revocation walkthrough remain outstanding. The existing offline checks treat unavailable DLC as locked and preserve access to existing saves. [Content inventory](DlcContentClassification.md).

## Phase 4 EOS session permissions

- `OnlineSessionEntitlements` reads from `EntitlementManager`, validates a remote `OnlineOwnershipReport`, and exposes `Current`, `Agreed` and `Frozen`. Each instance belongs to one EOS pairing. `OnlineSessionPermissions` exposes the participant identities, `BaseAuthorized`, `Ownership`, `CanSelect`, `InternationalAvailable` and `EligibleCards`. The match configuration and draft use those same permissions.
- Catalog entries can specify `multiplayer_policy`. Base authorization always requires both seats. `players_expansion` and `international_teams` use `EitherParticipantOwns`. `kits_expansion` uses `IndividualOwnership`. `BothParticipantsOwn` and `HostOwns` are available for future package policies. A shared card pool includes only cards permitted for both seats. For either-participant sharing, a confirmed owner grants access, two confirmed nonowners deny access, and any remaining combination stays unknown.
- The one International Teams entitlement covers all 18 squads, 288 outfield cards, 36 goalkeepers and 36 national kits. Either seat may choose any of the 18 teams through the existing International setup. National kit selections follow the same shared grant. Generic kits are validated for the selecting seat, and the existing kit resolver and renderer use the published kit IDs on both machines. World Cup remains a local campaign governed by the same product.
- The Editor-only EOS enforcement toggle applies to the pairing if either seat enables it. With enforcement disabled, all bundled content remains available. Base authorization is checked in both modes. Unknown ownership with valid base authorization permits a standard match when its selected content and eligible draft capacity allow it.
- In Regular setup, Tabletopia is the base source. Extra Player Cards enables both Non Tabletopia controls. International Teams enables both Internationals controls. The host clears unavailable sources in the synchronized setup. When a cleared source was the last one for outfielders or goalkeepers, it restores Tabletopia for that group.
- Setup uses a lock for unowned content, a chain link for content shared by the opponent, and an hourglass for unavailable ownership. Kit edits wait for entitlement agreement. Each seat's Regular kit picker preserves the opponent's selected goalkeeper kit and uses the existing clash feedback when a selection is incompatible.

### Packet flow and lifecycle

1. EOS Connect supplies Product User IDs. Existing EOS lobby admission, socket and peer checks reserve the seats. Setup uses the existing reliable ordered P2P channel and checks the match ID and host nonce on receipt.
2. Each seat sends its policy version, revision, provider availability, base authorization, enforcement opt-in and known owned DLC IDs. The receiver rejects invalid, unknown, duplicate or stale claims. Each computes and acknowledges the same agreement digest over both reports in host–guest order and the pairing identifiers. The compatibility fingerprint covers the complete card and kit metadata, DLC catalog and policy version.
3. Changes in setup generate a new report and invalidate confirmations. The host validates selections and both draft pools before advancing. Start proposes the acknowledged agreement and current setup revision. The guest rechecks its provider and reserves the exact setup and agreement. The host rechecks its provider, revision and proposal before committing. The guest validates the resulting setup transition against its reservation. An in-flight proposal expires after ten seconds. An ownership update arriving after the guest's acknowledgement is ordered after that seat's commitment to the proposal.
4. The Draft transition freezes the permissions before the host randomizes or deals any cards. The host filters the existing catalog while preserving its order. Its existing Draft authority publishes the offers and lineups, and the guest checks incoming references against the eligible IDs. Ownership is sampled during setup, and purchases, refunds and outages during Draft or Room leave the frozen match playable. Back to Setup discards the old draft, rotates the nonce and calculates new permissions.
5. EOS reconnect within the same running session keeps the frozen agreement and authoritative draft. Reconnecting before Draft exchanges fresh claims. Explicit departure, terminal teardown and a different lobby discard session state. The original-manager saved checkpoint path treats saved content as a continuation, checks base authorization and preserves its recorded roster and kit IDs. Historical permissions cannot be reconstructed after a cold resume because they are in-memory only. Existing save files require no conversion.

### Compatibility and trust

Frontend wire version is `session-wire-v10`. Earlier manager builds cannot pair safely with this version, including with Editor enforcement off. Room simulation and save schemas keep their existing contracts. Checkpoint reads and writes keep the gameplay-only catalog fingerprint used before Phase 4, while new EOS setup compares the entitlement-aware fingerprint. Spectator admission uses its existing path.

EOS authenticates peer identity. Ownership reports remain self-reported development information. A modified client can claim DLC it lacks, and a modified host can bypass host-side setup validation. The agreement digest detects disagreement between normal peers. It serves no purchase-verification or DRM function. The session API receives ownership through `IOnlineParticipantOwnership`. Phase 5 can populate the local manager via a Steam provider, supply a real base authorization decision, and replace reported remote claims with an authenticated, independently verified snapshot in session composition. Any publisher-side credential belongs in trusted infrastructure.

## Development and two-machine EOS verification

Use **Tools → Counter Attack → Entitlements** on each Editor. Start Play Mode manually on each machine with distinct EOS identities, then configure the grants in that instance's window. Enable **Enforce DLC in EOS setup (both seats)** on either Editor. The existing checkbox, refresh and outage controls update only that Editor's provider. A normal packaged build has no mock controls. Use the same commit, catalog and EOS environment on both machines.

- [ ] Start with two base-only managers. Host and join by code, confirm both seats, verify that both Non Tabletopia and both Internationals checkboxes are cleared and disabled. Enter Regular Draft and verify paid cards are absent. Try International and a generic expansion kit and verify setup refuses the selections.
- [ ] Grant Extra Player Cards on the host only, then guest only, then both. Verify both Non Tabletopia controls become available to the host. Enable the extra outfield and goalkeeper sources and verify both seats see the same legally offered cards. Check that the nonowner sees the session sharing message.
- [ ] Grant Kits Expansion to only one seat. Select a compatible expansion kit and verify that both seats render it. Attempt a different paid kit from the nonowner seat and verify the host refuses the change.
- [ ] Grant International Teams on the host only, then guest only, then both. Verify the 18 teams can be selected in either seat and each country offers its two kits. Finish setup and compare both national lineups and kits in Room.
- [ ] Simulate unavailable ownership on one seat and Refresh. Check that a confirmed shared owner still grants access, unavailable DLC is identified separately from locked DLC, and a valid Regular match remains available.
- [ ] Buy and refund International Teams during setup. Check that confirmations reset and a refunded International selection cannot start. In Regular setup, revoke the last grant while its paid sources are selected. Verify both managers see those selections cleared and Tabletopia restored wherever it is the only remaining eligible source. Revoke the grant after Draft starts, reconnect the same original EOS peer, and finish the match. Return to setup and verify the revoked content is blocked.
- [ ] Leave and join a different opponent. Verify no permissions carry over. Enter local setup and verify local ownership governs access. Exercise saved online checkpoint resume with the original managers.
- [ ] On matching normal packages, verify Regular and International setup, Draft and Room with enforcement off. Verify an older build cannot join. Check the packaged main menu displays the release version.

If Editor-to-Editor EOS validation is unavailable, the smallest packaged test option is a private QA-only build target with a compile-time-only fixture provider, fixed simulated grants per QA endpoint and a separate EOS deployment or compatibility partition. The release packaging job should reject that define and exclude the fixture assembly. This phase implements the Editor path and preserves the existing normal packaged flow.

## Automated verification

Unity 6000.5.3f1 compiled cleanly through the running Editor. Channel tests exercise real wire serialization and authenticated-channel dispatch with in-process delivery. The two-machine EOS and packaged menu version checks remain pending.

| EditMode filter | Passed | Failed | Skipped | Native XML run |
| --- | ---: | ---: | ---: | --- |
| `OnlineSessionEntitlementTests` | 35 | 1 | 0 | `20261205T144106942Z` |
| `GuestKitSelectedDuringGrantAgreementAppearsOnHostSetup` | 1 | 0 | 0 | `20261205T144314491Z` |
| `DlcContentClassificationTests` | 5 | 0 | 0 | `20261205T130711774Z` |
| `EntitlementEngineTests` | 9 | 0 | 0 | `20261205T130722209Z` |
| `OfflineDlcEnforcementTests` | 6 | 0 | 0 | `20261205T144153187Z` |
| `PhaseFourKeepsThePreviousCheckpointCatalogReadable` | 1 | 0 | 0 | `20261205T130747079Z` |
| `ResumeBootstrapRequiresTheAuthenticatedPeerAndMatchingAcknowledgement` | 1 | 0 | 0 | `20261205T130757584Z` |
| `OnlineSetupViewEditorTests` | 36 | 0 | 0 | `20261205T135750199Z` |
| `OnlineSetupChannelEditorTests` | 26 | 0 | 0 | `20261205T135630812Z` |

The initial guest kit case checked the inactive TMP template’s sprite counter. The focused rerun verifies the parsed sprite element and the host’s updated kit.

Native XML and per-case progress are retained under `TestResults/GameplayRegression/Runs/`.

The single-Mac live probe `EOSPrivateLobbyEditorTests.DeviceIdentityCanCreateAndDestroyPrivateLobby` failed in the PlayEveryWare macOS native SDK loader before EOS Connect login. Native result run `20261205T135846211Z`. The two-manager EOS check remains pending.

## Files

- `Assets/Scripts/GamePlay/Entitlements/` adds the interface and status types, central manager, and Editor-only mock.
- `Assets/Scripts/GamePlay/ContentEntitlementCatalog.cs` adds bundled catalog validation and reuses the card and kit inspector for team associations.
- `Assets/Editor/EntitlementTestingWindow.cs` adds the Unity developer controls.
- `Assets/Editor/FeatureTests/EntitlementEngine/` contains the focused fixture and verification checklist.
- `Assets/Scripts/Online/OnlineSessionEntitlements.cs` defines the ownership input, policy calculation and session lifetime. The existing setup channel, authority, client, frontend and view apply it.
- `Assets/Editor/FeatureTests/OnlineSessionEntitlements/` contains the Phase 4 fixture and checklist.
- Unity metadata accompanies new scripts and folders.

## Phase 5A Steamworks

Steam ownership integration is separate from the DLC catalog and EOS match authority. Normal friend builds keep existing bundled-content access. See the [Phase 5 architecture and Steamworks/Epic handoff](SteamworksIntegration.md) for the provider, build modes, local checks and remaining portal steps.
