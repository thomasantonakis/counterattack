# Phase 3 offline DLC enforcement handoff

## Current task

Implement the approved offline entitlement rules behind an opt-in Unity Editor test control. Keep normal packaged access and all online behavior as before. Update this document as implementation and verification progress.

## Approved behavior

- The International Teams DLC covers all 18 squads, their cards and both kits. One entitlement governs International Match and new World Cup campaigns.
- New offline setups exclude unowned or unknown card pools. Paid kits and national teams remain visible with a locked or temporarily unavailable label.
- Purchases refresh open setup screens. At Start, evaluate current ownership again. Active matches may finish after revocation.
- Existing saves may continue locally with their recorded content, including future fixtures in the same World Cup. Resume never grants ownership or enables additional paid selections.
- Phase 4 owns online permissions. [EOS session permission design and verification](EntitlementEngine.md#phase-4-eos-session-permissions).

## Work status

- [x] Traced ownership, offline and online setup, Campaign draft and save continuation entry points.
- [x] Implement the Editor test control and offline access policy.
- [x] Connect offline Match Setup, Campaign creation and draft pools.
- [x] Verify saved World Cup continuation and existing-kit selection policy. A live Room walkthrough is still pending.
- [x] Compile and run focused Unity tests. Ship the changes on PR #78.

Branch: `feature/dlc-content-classification`, PR #78. Starting commit: `14cfb4a1c13da12da60821a914c8ad4f0792b881`. Preserve the existing local font and EOS asset changes.

## Implementation notes

Use **Tools → Counter Attack → Entitlements → Enforce DLC in offline setup** to opt in. The flag defaults off and is compiled out of standalone enforcement. With the mock ready, toggle individual DLCs to test purchase and refund. Use the existing unavailable ownership simulation and Refresh for the outage case.

Match Setup uses the authored status and dropdown controls. Locked options remain inspectable and Start validates ownership. Campaign creation and new-season slots validate current ownership, while existing save loading, fixture generation and continuation use the original paths. An offline match commits its selected pools on Create, and a Campaign draft validates the completed roster again before saving a new campaign. Pause settings can retain a saved kit and validate a newly selected one. Online Setup keeps the existing selection rules and wire data.

## Verification progress

- Unity 6000.5.3f1 compiled with zero C# errors. EditMode fixture `OfflineDlcEnforcementTests` passed 6 cases with zero failures and zero skips. Native results: `TestResults/GameplayRegression/Runs/20261205T122551438Z/results.xml`.
- The fixture covers the offline versus online setup boundary, live grant/revoke and unknown states, World Cup entry, base and expansion draft pools, existing kit changes, and a disposable World Cup save after revocation.
- Resume remains outside the new-slot checks. No save schema or EOS change was introduced. Packaged and live paired smoke checks remain pending.

## Manual verification follow-up

- The owner verified that entitlement checkboxes update live and apply the expected restrictions.
- The owner elected to skip the live EOS match for this phase. Packaged smoke testing and a full active-match finish after revocation remain unverified.
- During offline setup, the owner reported a two-row Regular kit list. The picker reused the height assigned for International's two kit choices. The follow-up restores the authored Regular scroll window and adds a round-trip test.
