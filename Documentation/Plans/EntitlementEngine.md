# Phase 2 entitlement engine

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
- Standalone builds exclude the mock and Editor controls. With the current standalone configuration, the manager reports **Unavailable** and confirms no DLC. Gameplay currently remains independent of the engine, including saves, setup, Campaign and EOS.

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

## Phase 3 integration points

Game Setup can query card and kit ownership for available selections. Campaign can combine international team ownership and its existing tournament requirements. Save loading needs an explicit compatibility policy before any gating is introduced. Platform builds need a real provider and validated base authorization before any commercial enforcement ships. Decide how temporary service outages should affect access before turning on enforcement. `Unknown` represents an ownership check without a current answer. Only a verified ownership response can confirm revocation.

Future online policy can take the local player's confirmed ownership from this service, verified remote ownership from a separate session input, and calculate temporary session permissions in a separate layer. Session permissions should never alter the local provider or ownership snapshot. There is no remote ownership data or permission exchange in this phase.

## Files

- `Assets/Scripts/GamePlay/Entitlements/` adds the interface and status types, central manager, and Editor-only mock.
- `Assets/Scripts/GamePlay/ContentEntitlementCatalog.cs` adds bundled catalog validation and reuses the card and kit inspector for team associations.
- `Assets/Editor/EntitlementTestingWindow.cs` adds the Unity developer controls.
- `Assets/Editor/FeatureTests/EntitlementEngine/` contains the focused fixture and verification checklist.
- Unity metadata accompanies the new scripts and folders.
