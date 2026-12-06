# Phase 5A Steamworks integration

Counter Attack keeps EOS for lobby discovery, P2P traffic, and reconnects. Steamworks supplies local base-game and DLC licenses for explicitly configured Steam players. The current friend build keeps all bundled content available offline and over EOS. It can be built, launched and shared without a Steam account or an upload.

## Source and build modes

| Mode | Provider | Content and login |
| --- | --- | --- |
| Unity Editor | Existing Editor-only mock | Existing opt-in entitlement controls and EOS Device ID login |
| Default player build | Existing non-commercial configuration | All bundled content available and EOS Device ID login |
| Player with `COUNTERATTACK_STEAM` | `SteamEntitlementProvider` | Explicit base-game license check and Phase 3/4 DLC enforcement. Steam-to-EOS production login is a Phase 5B acceptance gate. |

Steamworks.NET is pinned to [2025.162.1](https://github.com/rlabrecque/Steamworks.NET/releases/tag/2025.162.1) via Unity Package Manager, with the resolved Git SHA in `Packages/packages-lock.json`. EOS v6.2.0 references Steam interface constants removed in Steamworks.NET 2025.163.0 and newer. The pinned release retains them. The package supplies Windows x64 `steam_api64.dll` and the universal macOS `steam_api.bundle`. The wrapper adds the `STEAMWORKS_NET` compilation symbol. The build remains in friend mode unless the separate `COUNTERATTACK_STEAM` symbol is selected. [Steamworks.NET installation](https://steamworks.github.io/installation/).

The wrapper may generate an ignored root-level `steam_appid.txt` with Spacewar ID 480 for its own examples. Counter Attack never uses it to select a provider or identify a product. Keep this file local and out of packages distributed to testers or uploaded to Steam. The Steam player build preprocessor rejects missing product mappings, invalid placeholder IDs, unsupported target architectures and copies of `steam_appid.txt` in StreamingAssets. The default macOS and Windows build scripts require no new arguments.

### Product mapping

For Phase 5B only, create `Assets/Resources/steam-product-mapping.json` with the numeric App IDs assigned by Valve. The following format shows field names using `null` placeholders. Those values intentionally fail validation.

```json
{
  "base_app_id": null,
  "eos_ticket_identity": "epiconlineservices",
  "dlc": {
    "international_teams": null,
    "players_expansion": null,
    "kits_expansion": null
  }
}
```

The mapping must cover every bundled product, use distinct nonzero App IDs, and exclude Spacewar 480. The internal catalog is unchanged. International Teams remains a single launch product covering all squads, cards and kits, with derived access to International matches and the World Cup campaign. App IDs are public identifiers. Store no passwords, ticket data, publisher keys or Epic portal credentials in the mapping.

## Ownership and lifecycle

- `SteamPlatformRuntime` creates one process-lifetime callback pump only in the explicitly selected Steam player mode. `SteamPlatform` owns initialization, launch-through-Steam using the configured ID, context validation, main-thread callbacks and shutdown. Invalid or unavailable Steam launch state gives an explicit error and exits the Steam player at startup. Later recoverable availability changes refresh ownership without interrupting active matches.
- `SteamEntitlementProvider` implements `IEntitlementProvider` and `IBaseGameAuthorizationProvider`. It validates the active app context and signed-in Steam user, queries license ownership, then checks the identity again before publishing the complete snapshot. Missing configuration, initialization failure, sign-out or a partial read produces **Unknown**. A confirmed missing license produces **NotOwned**. The pre-existing Editor mock and non-commercial base authorization remain independent.
- For bundled content, the provider uses `ISteamApps.BIsSubscribedApp` against the exact configured base and DLC App IDs. Valve documents this as a client ownership check for related apps including DLC. `BIsDlcInstalled` additionally checks installation, and `BIsSubscribed` has special behavior when the app calls `SteamAPI_RestartAppIfNecessary`. License checks need neither a per-DLC download nor a permanent local ownership cache. Real positive and negative base-license cases must be checked in 5B, including Steam initialization that refuses an unlicensed app. These are client-side checks. [Steam ISteamApps](https://partner.steamgames.com/doc/api/ISteamApps), [Steam DLC configuration](https://partner.steamgames.com/doc/store/application/dlc#configuration).
- The manager refreshes at startup, entry to setup scenes, creation or commit of new local content, EOS lobby setup, and the multiplayer Draft agreement. Focus regain, overlay close, DLC install and Steam connection callbacks also request a refresh. The game pumps callbacks per frame and queries ownership at these boundaries. A callback is a refresh hint. In particular, refunds and account changes can be observed through subsequent queries even without a dedicated callback.
- Phase 4 continues to calculate shared gameplay and International Teams grants and per-seat generic kit grants. Steam players use a separate frontend compatibility fingerprint. Ordinary friend builds retain the Phase 4 frontend fingerprint and existing Device IDs. The checkpoint fingerprint and save schema stay the same. Phase 4 packets still carry entitlement claims and EOS identities. Steam user IDs and tickets stay local to the Steam and EOS authentication integration. A previously recorded match can keep its content and an active match keeps its frozen permissions.
- `SteamStoreNavigation.Open(entitlementId, purchase)` resolves the base game or a DLC to its configured App ID. It reports when the product, Steam session or overlay is unavailable. The purchase option opens the Steam cart interface. Phase 6 can bind those results to the existing game UI. [Steam store overlay API](https://partner.steamgames.com/doc/api/ISteamFriends#ActivateGameOverlayToStore).
- `SteamEosTicketSource.RequestAsync` prepares a disposable client ticket for 5B. It requests a Web API session ticket with the configured EOS identity, correlates the Steam callback to the handle, applies timeout and cancellation, and converts the returned bytes to hex for `EOS_Connect_Login`. The current EOS Device ID flow continues to handle matchmaking. Dispose the lease when EOS is finished with the ticket and request a replacement on the future EOS renewal path. The default identity string is `epiconlineservices`, and the actual value must match the Epic portal configuration exactly. [Steam ticket API](https://partner.steamgames.com/doc/api/ISteamUser#GetAuthTicketForWebApi), [EOS credential types](https://dev.epicgames.com/docs/api-ref/enums/eos-e-external-credential-type).

## Phase 5B handoff for the project owner

You can postpone every portal step until you want real Steam ownership testing. Continue using the ordinary builds to share the game with friends.

1. **Register the base game.** Sign in to Steamworks as the project owner. Complete onboarding if needed, obtain or use the existing Steam Direct app credit, and create the Counter Attack base application. Record its App ID. Leave the game unreleased. [Steam Direct fee and app credits](https://partner.steamgames.com/doc/gettingstarted/appfee).
2. **Create and grant the DLC licenses.** From the base app’s associated packages and applications, select **Add New DLC** for International Teams, Extra Player Cards and Kits Expansion. Keep International Teams together. Record all three DLC App IDs and add them to the intended development/test packages. Prepare two Steam users with the app license. Give one only the base game, and grant selected DLCs to the other. Avoid automatic developer grants on the base-only account or disable the relevant license during the test. [Valve DLC configuration and testing](https://partner.steamgames.com/doc/store/application/dlc#testing).
3. **Configure a private Steam build.** Put the real IDs into the mapping above. Add `COUNTERATTACK_STEAM` under **Scripting Defines** on a dedicated Unity Build Profile for the test player target. Keep the ordinary build profile and friend handoffs without this define. Configure the matching Steam depots, packages and OS-specific launch options. Only after approval, upload Windows and macOS test builds and set them live on a private beta branch. Add no `steam_appid.txt` to the upload. Verify each test account can install and launch from its Steam library. [Valve build branches](https://partner.steamgames.com/doc/store/application/branches), [Testing on Steam](https://partner.steamgames.com/doc/store/testing).
4. **Configure a private Epic identity-provider setup.** In the Epic Developer Portal select the Counter Attack product and open **Product Settings → Identity Providers**. Add Steam credentials for the base game App ID in the test environment. Set the Steam Session Ticket identity to the exact value in the mapping then open **Product Settings → Sandboxes → Identity Providers** for the test sandbox and enable the Steam provider there. Check the game client’s policy permits the existing EOS Connect and online services. Enter any publisher credential requested by Epic into the portal itself. Share the public App IDs, ticket identity string and confirmation of setup with the implementation team. [Epic identity-provider management](https://dev.epicgames.com/docs/epic-online-services/eos-fundamentals/identity-provider-management).
5. **Validate Steam-to-EOS before switching the default login.** Wire the prepared ticket source into EOS Connect’s Steam path, validate the original Device ID and Steam-account linking flow with disposable test users, then prove returning Steam users get their original EOS Product User ID. Handle first login deliberately, preserve saved checkpoint associations, and validate renewal and cancellation. Avoid enabling a production identity switch until the account-linking and save-resume checks pass.
6. **Run the acceptance checks.** Launch from each installed private Steam build. Confirm a base-only account can use base content, a failed Steam login stays unavailable, and all DLC licenses resolve correctly. Buy/grant and remove test licenses, refresh, and test that World Cup requires personal International Teams ownership. Run two-peer EOS setups with each ownership split, revoke a grant during setup and during an active match, and verify generic kits and reconnect behavior. Verify both private builds show the expected menu version. Recheck a normal friend build with Steam closed.
7. **Choose the release trust policy.** EOS authenticates the peer. Remote DLC claims are still reported by that peer. If verified claims are required for launch, Phase 7 needs a trusted service that validates the Steam ticket, base and DLC licenses, and the binding to the authenticated EOS participant. It can return session-bound ownership without running the football simulation. Keep all publisher Web API secrets on trusted infrastructure. [Steam authentication and ownership](https://partner.steamgames.com/doc/features/auth).

## Verification status

Phase 5A covers repository changes and automated test doubles. Real Steam license queries, Steam-authenticated EOS peers, real overlay navigation, and account linking depend on the 5B configuration. A real Windows or macOS Steam release is gated on successful native and portal verification plus the project owner’s release decision.

Unity 6000.5.3f1 compiled cleanly. The focused EditMode runs below passed with zero failures and zero skips. They used Steam test doubles. The last row is a live EOS Device ID test on this Mac, with the local EOS cache correction already present before Phase 5A.

| EditMode filter | Passed | Native XML run |
| --- | ---: | --- |
| `SteamIntegrationTests` | 27 | `20261205T180105596Z` |
| `DlcContentClassificationTests` | 5 | `20261205T151933848Z` |
| `EntitlementEngineTests` | 9 | `20261205T151946793Z` |
| `OfflineDlcEnforcementTests` | 6 | `20261205T181214965Z` |
| `OnlineSessionEntitlementTests` | 36 | `20261205T180118330Z` |
| `ResumeBootstrapRequiresTheAuthenticatedPeerAndMatchingAcknowledgement` | 1 | `20261205T152046804Z` |
| `PhaseFourKeepsThePreviousCheckpointCatalogReadable` | 1 | `20261205T152059511Z` |
| `OnlineSetupChannelEditorTests` | 26 | `20261205T152111433Z` |
| `EOSProbeSessionReuseEditorTests` | 1 | `20261205T180210853Z` |

Native XML and per-test progress are under `TestResults/GameplayRegression/Runs/`.

The Windows x64 cross-build on macOS emitted the PE executable, Steam API DLL, and EOS DLL. Unity's build report returned success, but the EOS asynchronous post-build hook separately failed when trying to execute its Windows-only `EOSBootstrapperTool.exe` on macOS. Treat that output as a native packaging check. Build the distributable on Windows with `Documentation/Setup/BuildOnlineGameWindows.ps1 -Launch`. Report run `20261205T180908Z-phase5a-StandaloneWindows64`.

The normal macOS friend package built with zero errors and warnings. It contains both native libraries, has bundle version `0.14.7`, and includes neither a product mapping nor a development App ID file. Local output `Build/Phase5A/Mac/Counterattack.app`. Report run `20261205T181507Z-phase5a-StandaloneOSX`. Packaged launch, the rendered menu version, and a live two-player packaged match remain manual verification.
