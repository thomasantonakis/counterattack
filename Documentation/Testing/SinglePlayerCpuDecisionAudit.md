# Single Player CPU decision audit

Keep human input available during CPU turns until Single Player can advance every CPU-owned decision within a bounded time. This audit traces source at `bed497df`. Unity tests and hands-off matches remain pending.

## Decisions that need work

| Decision | Finding |
| --- | --- |
| Forced substitution for an injured goalkeeper | Play waits for confirmation of the bench keeper. The CPU receives a text summary without an executable confirmation. [MatchManager](../../Assets/Scripts/Managers/MatchManager.cs#L7336) |
| Replace a sent-off goalkeeper | The team must choose an outfielder to remove and confirm the bench keeper. The substitution panel can apply the change, but the CPU has neither an outfielder choice nor a confirmation. [MatchManager](../../Assets/Scripts/Managers/MatchManager.cs#L7342) · [SubstitutionMenuManager](../../Assets/Scripts/UI/SubstitutionMenuManager.cs#L870) |
| Nominate an emergency goalkeeper | The board input handler accepts a click on an eligible outfielder. The CPU receives a text summary without player candidates. [MatchManager](../../Assets/Scripts/Managers/MatchManager.cs#L7348) · [GameInputManager](../../Assets/Scripts/Managers/GameInputManager.cs#L1238) |
| Commit the CPU's shootout order | Use the existing automatically sorted list in descending Shooting order. The current sort breaks ties by descending jersey number. The gap is ownership and submission. Today the shared panel exposes both orders for editing and submits both when the human clicks Start. The human should be able to set their own order and start the shootout with the CPU's automatically sorted order. [Default order](../../Assets/Scripts/Managers/PenaltyShootoutManager.cs#L670) · [Order setup](../../Assets/Scripts/Managers/PenaltyShootoutManager.cs#L115) · [Start button](../../Assets/Scripts/UI/PenaltyShootoutOrderPanelController.cs#L130) |
| Shootout penalty aiming | Select the target automatically for both teams during a penalty shootout and advance to the shot roll. Regular penalties during regulation and extra time retain the aiming decision. The current shootout flow starts a penalty shot with a target-selection stage, while the combined shootout stakes and shot prompt suppresses CPU decisions. The decision timer also excludes shootout shot targets from its target fallback. [Stakes message](../../Assets/Scripts/UI/GameDebugMonitor.cs#L458) · [Suppression](../../Assets/Scripts/UI/GameDebugMonitor.cs#L734) · [Timing registration](../../Assets/Scripts/Managers/DecisionTimingRegistrations.cs#L115) |

## Goalkeeper choices to verify hands-off

- **Quick Throw or activate Final Thirds after a held save.** The CPU has both Q and K candidates. Q automatically enters committed ground-pass target selection. Verify the CPU completes the throw or Final Thirds branch and reaches the next live decision. [ShotManager](../../Assets/Scripts/Managers/ShotManager.cs#L5005) · [MatchManager](../../Assets/Scripts/Managers/MatchManager.cs#L5970)
- **Rush for a High Pass.** The defending CPU has X to decline, G to challenge from its current hex when legal, and a destination candidate for each reachable rush hex. Verify all branches clear the rush prompt and advance to the aerial continuation. [HighPassManager](../../Assets/Scripts/Managers/HighPassManager.cs#L2638) · [RoomDecisionManager](../../Assets/Scripts/Managers/RoomDecisionManager.cs#L3436)

## Shared routing and recovery risks

- The monitor combines active managers and assigns the snapshot to the first non-neutral team. A parent prompt can mask an interruption owned by the other side. The CPU dispatch guard checks the combined snapshot's team. Verify ownership against the live decision before using it to gate human input. [Prompt aggregation](../../Assets/Scripts/UI/GameDebugMonitor.cs#L464) · [Team resolution](../../Assets/Scripts/UI/GameDebugMonitor.cs#L831) · [Dispatch guard](../../Assets/Scripts/Managers/RoomDecisionManager.cs#L26)
- An empty candidate list produces a message. Rejected input can be reevaluated into the same choice. The manager records its execution fingerprint before dispatch and has no general check that a consumed input advanced play. Decision timers help only where a fallback is registered and can run. [Candidate handling](../../Assets/Scripts/Managers/RoomDecisionManager.cs#L934) · [Execution](../../Assets/Scripts/Managers/RoomDecisionManager.cs#L1010) · [Timer fallbacks](../../Assets/Scripts/Managers/DecisionTimingService.cs#L186)

## Reuse the Experienced Player Assistance fallbacks

For matches with at least one human, use the existing Experienced Player Assistance fallback commands as the safety net when the CPU cannot make progress within the allowed time. The current decision timer registers those commands only at Experienced (assistance level 3). Reuse the commands for CPU recovery and verify when they can run under each supported assistance setting. Many choices already have one. For example, the held-save prompt can activate Final Thirds, and the High Pass goalkeeper can decline the rush. Verify that the fallback still applies to the current decision and that executing it advances play. Target selection for standard passes, First Time Passes, High Passes and Long Balls has timing registrations without a fallback command. Those prompts need a legal target or a recovery path permitted by the rules. [Experienced fallback registration](../../Assets/Scripts/Managers/DecisionTimingRegistration.cs#L20) · [DecisionTimingRegistrations](../../Assets/Scripts/Managers/DecisionTimingRegistrations.cs#L5) · [DecisionTimingService](../../Assets/Scripts/Managers/DecisionTimingService.cs#L186)

## Before enabling the input lock

- Inventory reachable decisions by live owner, legal choices and expected continuation. Cover normal play, nested interruptions, restarts, transitions and resumed saves.
- Verify that shootout kicks for either team progress from setup through automatic aiming to the shot roll without a target click. Verify that regular penalties in regulation and extra time still offer target selection.
- Drive the real Single Player paths with the CPU on either side. Use deterministic boards and rigged rolls to exercise the flagged decisions and their continuations. Verify that a stale or rejected choice can recover without human input. Exercise the existing fallback commands with the CPU stalled, and verify recovery separately for target prompts without a fallback.
- Measure elapsed time from prompt readiness to accepted, observable progress. Include candidate enumeration, analysis and dispatch so improving ranking speed does not hide a stalled transition. Set and verify a completion bound before gating input.
- Prove each CPU-owned prompt advances within that bound with human gameplay input withheld. Also verify the human can act as soon as ownership returns.
