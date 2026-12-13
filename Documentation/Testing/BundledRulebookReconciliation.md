# Bundled rulebook reconciliation

Audit baseline `28ae51f0eda0418c3f7eff1bfa0de3e045a1d45d`. Source locations below are
lines in `Assets/Docs/Wiki/English/` at that revision. Manager names refer to
`Assets/Scripts/Managers/` unless specified. The audit covers the English article
shipped in the shared RulesViewer. Advanced rules take precedence. Reckless
tackles are excluded. [Prior decisions](../RulesWikiAudit.md),
[handoff](SessionHandoff.md), [gameplay review](GameplayReview.md) and current
feature verification take precedence over historical deferral notes.

**Verdict.** The bundled article and game do not fully reconcile. Several
statements contradict currently reachable behavior or another shipped clause.
Rows marked unverified retain their open scope even where an arithmetic check
or a related fixture is green.

## Rulebook decisions after review

The matrix below describes the original audit baseline. The bundled chapters now
include the following wording corrections approved by the owner.

- An ordinary defensive interception offers a six-hex **Short Standard Pass**.
  This ground pass has ordinary interceptions and leaves the next First Time
  Pass available as a separate action with its own response moves.
- Quick Throws and headed passes are immune in flight. Resolve eligible
  interception attempts only at the landing hex.
- Use the latest keeper landing, contact, wall and distribution rules. Dangerous
  tackle discipline covers tackles from behind. Last-man and reckless tackles
  are outside development scope.
- Regular and goalkeeper High Passes support reachable empty space. The current
  validators also accept a legal occupied teammate hex. If empty space is meant
  to be mandatory in those modes, the occupied-target acceptance is a remaining
  gameplay decision. A corner High Pass requires a teammate on the target hex,
  since the three-hex moves have already occurred before the pass choice.
- Select a free-kick taker before setup when possible. The game reopens selection
  if no eligible attacker is close enough afterward. This can occur after
  offside or illegal handling outside the box. A corner requires an outfield
  taker before setup.
- A fortunate inaccurate Long Pass can offer a Snapshot when a legal recipient
  receives in shooting range.

The refreshed RulesViewer passed the full text comparison and its 11 EditMode
viewer checks. Native evidence is in
[the text comparison](../../TestResults/GameplayRegression/Runs/20261213T095953558Z/results.xml)
and [the viewer fixture](../../TestResults/GameplayRegression/Runs/20261213T100013418Z/results.xml).
The packaged main-menu version check for 0.15.27 is pending.

### Second review pass

| Finding | Bundled wording after the owner’s review |
| --- | --- |
| D01–D02, D04 | Quick Throws and headed passes are immune in flight. A six-hex Short Standard Pass after an interception or from a throw-in uses ground interception rules, skips FTP response moves and enables a subsequent regular FTP on successful reception. |
| D03, D05, D07, D09, D11, D13 | The former last-man section is now Discipline exceptions. The game recognizes optional eligible box entry, keeper wall contact at the closest legal hex, landing-based aerial outcomes, own-box no-booking/yellow discipline and a separate straight red for illegal outside-box handling. |
| D06, A05 | The video game draft, referee selection, inspection cards, clocks and automatic distance measurement replace tabletop instructions. The introductory draft distinction preserves the separate identity of the tabletop setup. |
| D08, D12, A03 | Defensive-movement tackle scatter continues defense without a Snapshot. An eligible attacker may Snapshot after a fortunate inaccurate Long Pass. The combined outside-box, difficult-angle and Snapshot shooting penalty is capped at -2. |
| D10, D14–D17 | Distribution, mandatory stoppages, taker timing, reachable-space targeting and the occupied corner target are reflected in the chapters and Quick Guide. |
| A01–A02, D18–D19 | Both throw-in options use six hex steps. The rules explain how to choose either throw, when to move, ground versus aerial continuation, and when eligible defenders declining a header allows control. The High Pass minimum is expressed in hex steps. |

The new focused Unity cases verify the two requested gameplay boundaries:

- **D08**. Two PlayMode passes. A real defensive tackle ties, scatters to a
  shooting-eligible attacker inside the opposing box, and resumes defensive
  movement. No Snapshot is offered and pressing S does not start one.
  [Native results](../../TestResults/GameplayRegression/Runs/20261213T105246085Z/results.xml).
- **A01**. Four PlayMode passes. The real throw-in flow rejects seven hexes and
  completes at six for both feet and head in each direction. The first run
  recorded three passes and one Pipeline transport reset.
  [Final results](../../TestResults/GameplayRegression/Runs/20261213T105450392Z/results.xml).
  [Initial run](../../TestResults/GameplayRegression/Runs/20261213T105325337Z/results.xml).

Unity compiled cleanly. The final RulesViewer passed the
[article text comparison](../../TestResults/GameplayRegression/Runs/20261213T105537671Z/results.xml)
and [11 EditMode viewer checks](../../TestResults/GameplayRegression/Runs/20261213T105554072Z/results.xml).

## Checklist

- [x] Inventory 11 bundled Markdown files and eight diagram references.
- [x] Record prior decisions and preserve the current gameplay and source wording.
- [x] Identify the current viewer, authoring code and shared scene references.
- [x] Map the complete article by source range, including parallel Quick Guide statements.
- [ ] Execute or inspect deterministic coverage for the open paths identified in the matrix.
- [ ] Verify remaining diagrams on an equivalent board, reversed where applicable.
- [ ] Verify physical desktop controls, viewport rendering and packaged paired play.
- [ ] Decide the wording corrections in the findings register.

**Evidence notation.** **Reconciled** applies to the bounded behavior named in
the row. **Discrepancy** can be established against source or by a native
reproduction, as indicated. **Ambiguous** means the bundled wording admits
different readings. **Unverified** identifies coverage still missing. A named
fixture without a result reference is a test lead. Manager names in unverified
rows identify entry points to investigate. Historical documentation counts are
identified separately from inspected XML and this audit's own execution.

## Findings register

| Priority / ID | Player-facing difference and evidence | Result and recommended correction |
| --- | --- | --- |
| High / D01 | Quick Guide 37 promises Quick Throws cannot be intercepted. Goalkeeper 18 and 106 explicitly allow landing ZOI interception and reject a defender-occupied destination. `GroundPassCommon` 181, 226, 396 and 467 routes Quick Throw through landing-only path evaluation and excludes wall interception. | Source-confirmed. The owned reproducer is `LegacyGroundPassPlayModeTests.GroundPass("quick_throw")`. E11 passed the landing roll prompt and occupied-target rejection. The fixture verifies distant-target preview and uses source inspection for the general flight-path exclusion. Align Quick Guide with landing-only exposure and the occupied-target restriction. |
| High / D02 | Heading 32 and 36 rule out all interceptions. Heading 64 permits eligible landing ZOI interceptions. `HeaderManager.MoveHeaderToTargetSelection` resolves landing and `CheckForHeaderInterception` evaluates eligible defenders. | E13 reproduced two ordered landing interception prompts after a won headed duel. Prior WIKI-009 already settled the rule. Qualify both categorical statements, retaining the airborne-path prohibition. |
| High / D03 | Movement 73–79 still teaches a last-man-specific harsh card test. The game derives harshness from the two from-behind hexes in `MovementPhaseManager.IsCurrentTackleDangerous`, `CompareTackleRolls` and `HandleFoulProcess` (1675, 3100, 3530). An otherwise ordinary front/side foul receives ordinary discipline even if no other defender can recover in time. | Source-confirmed residual wording for settled WIKI-011. Remove the last-man-specific rule and cross-references; retain from-behind and own-box keeper exceptions. |
| High / D04 | Passing 21 lists First Time Pass and line 98 teaches a special six-hex FTP after Any Other Scenario. `MatchManager` 5927–5943 enables the ground pass and disables First Time Pass. Ordinary interception recovery calls `BroadcastAnyOtherScenario()`, which offers the six-hex Short Standard Pass and preserves its range on commit. | Source-confirmed at the action availability gate. Owner confirmed the six-hex Short Standard Pass wording. E11 reproduced the completed interception, range-six offer, disabled FTP, ownership transfer and interception statistics. Correct both passages, keeping the ground interception rules and absence of FTP response moves. |
| High / D05 | Goalkeeper 46 says direct Ground/FTP contact auto-recovers and adjacent contact needs 5/6 or 10+. Goalkeeper 104–106 specifies a wall roll and distinguishes wall, ZOI and FTP intended destination. `GroundPassCommon` 342–419 constructs the wall interaction as a roll, including third-hex penalties and 5 for direct outside FTP keeper contact. | Source-confirmed and supported by recent wall execution below. Consolidate the duplicate goalkeeper interception sections and preserve the intended-destination exception. |
| High / D06 | Getting Started 6–8 and 13–25 specify digital 14/16 outfielders and independent draft variants. Lines 31, 37 and 41 also teach physical deck setup, 15 outfielders and a fixed official online procedure. | Internal conflict visible in the article. The digital precedence sentence settles gameplay intent. Remove or clearly label the legacy paragraphs, preserving WIKI-002. |
| Medium / D07 | Goalkeeper 38 and Heading 17 and 61 say an outside landing uses Heading 0 and a win gives a headed pass. Goalkeeper 40 and Heading 13–15 and 26 give broad catch/goal instructions that can be read to include outside landings and headed passes. | Internal conflict in scope. Contact and stationary keeper XML support the recent inside/outside distinction. Qualify catch, shot and pass outcomes in the earlier summaries. |
| Medium / D08 | Quick Guide 20 says snapshot at any time in the box. Shooting 29 and 50 require an eligible attacking step and prohibit it after defensive-phase tackle reposition into the box. Movement 25 uses the broader wording too. | Source-level contradiction. Preserve the explicit positional and phase exceptions and point the shortcut summary to them. |
| Medium / D09 | Quick Guide 27 grants a move whenever the ball enters the box. Movement 113 calls it compulsory. Goalkeeper 6 qualifies opponent delivery and Movement 149 explicitly allows a decline. `GoalKeeperManager.ShouldGKMoveForPenaltyBox` and its prompted response own the gate. | Source-confirmed wording conflict. State eligible entry and optional move consistently. |
| Medium / D10 | Quick Guide 39–41 presents movement/drop/kick as direct distribution choices. Goalkeeper 17–25 requires Final Thirds before Drop Ball or GK Kick; deferred pickup also has its explicit Q/K branch. | Source conflict. Show the decision order and distinguish a goalkeeper kick while holding from an ordinary high pass after dropping. |
| Medium / D11 | Movement 62 says a keeper can only be sent off for a second yellow or outside-box handling, while Goalkeeper 100 applies ordinary discipline outside the box. `HandleFoulProcess` removes harshness only for an own-box keeper with a penalty foul. | Source-confirmed. Scope the summary to own-box foul discipline and preserve ordinary outside-box foul treatment. |
| Medium / D12 | Passing 82 says play resumes with Movement after a Long Pass. `MatchManager` 5896–5907 permits a shot alongside Movement when an attacking recipient has possession and qualifies. `ShotManager.GetPendingShotProcessType` selects Snapshot in EndOfLongBall. | Source-confirmed. Owner confirmed Snapshot after a fortunate inaccurate Long Pass scatters to an eligible attacker. E14 reproduced accepted Snapshot input after the exact six-hex scatter in both directions. Document that route with its range/possession gates. Keep accurate targeting restrictions and separate keeper/recovery continuations. |
| Medium / D13 | Shooting 71 says always use the closest trajectory contact. Goalkeeper 80 specifies the closest **in-box** contact. `GoalKeeperManager.SelectTrajectoryWallHex` prioritizes legal contact where the same path also intersects an outside hex. | Source-confirmed and supported by the recent wall fixtures. Qualify “closest” in Shooting. |
| Medium / D14 | Quick Guide 142–145 describes booking, injury and an ensuing choice without stating that second injury also forces a stop. `MovementPhaseManager.HandleFoulProcess` 3551–3607 resolves booking then injury before the choice and forces restart for either mandatory outcome. Movement 42 can be read as an injury-first sequence and line 44 repeats the injury check. | Source-confirmed sequencing wording issue. State the two rolls once in their actual order and list both mandatory outcomes. |
| Medium / D15 | Set Pieces 10 and Quick Guide 54 say to select a corner taker without stating the taker must be an outfielder and placement cannot be skipped. Set Pieces 46 reads as immediate free-kick taker placement. `FreeKickManager.CanSkipInitialTakerPlacement` gates initial skip, and the corner and free-kick paths diverge. | E07/E08 and PR #104. See `FreeKickManager` 506–512 and 2028–2041. Document mandatory corner selection and optional deferred free-kick selection before execution. |
| High / D16 | Passing 27 and 32, Goalkeeper 24 and Quick Guide 108 require an occupied teammate target. `HighPassManager.TryValidateHighPassTarget` 1362–1377 and 1429–1466 allows an empty target reachable by an eligible attacker within three moves, for regular High Pass and goalkeeper kick. Corner uses a distinct guard. | Source-confirmed through the real click validator. Describe targeting reachable space, retaining range, adjacency, offside and keeper opposite-third constraints. E12 exercised a legal three-step preview and ordinary target confirmation. A committed empty target through actual moved/declined receiver resolution remains open. |
| Medium / D17 | Set Pieces 18 and Quick Guide 59 can read as unrestricted selection of any box hex. `HighPassManager.TryValidateHighPassTarget` 1379–1397 requires an attacker on the target, then accepts that target in the relevant box or within normal High Pass range. | Source-confirmed. Document both the occupied-target requirement and permitted out-of-box targets. Retain the Advanced no-duplicate-move rule. |
| Medium / A01 | Set Pieces 26–31 equates throw range to header range, then specifies a six-hex feet throw. Quick Guide 66–67 sets both at FTP distance. | Ambiguous unless header range is explicitly established for the same context. `ThrowInManager` shares a six-hex maximum for feet and head. Verify the input at six versus seven and both continuations before editing. |
| Medium / A02 | Passing 36 says “3 clear hexes,” which can mean three intervening hexes. The approved boundary is three hex steps. | Preserve the settled boundary and use “at least three hex steps.” |
| Medium / A03 | Shooting 8–10 and 58 and Quick Guide 8–9 and 22 list penalties individually, without the approved combined cap of -2. Wording can imply an outside difficult-angle snapshot incurs -3. | State the cap explicitly. Preserve difficult-angle geometry and existing score-floor policy. |
| Medium / D18 | Heading 68–76, Passing 50 and Quick Guide 119 restrict control to cases with no opponent close enough to challenge. Heading 59 allows a defender decline. `HeaderManager.OfferUnchallengedAttackChoiceAfterDefenseForfeit` 1479–1509 offers control after eligible defenders decline, except when an already-declared headed shot proceeds. | Source-confirmed. Describe the eligible decline and already-declared-shot exception. Replay control, corner and GK-kick contexts before adjusting their separate summaries. |
| Medium / D19 | Heading 6 requires a preceding High Pass. Set Pieces 31 and Quick Guide 67 also allow throw-to-head, and `ThrowInManager.CommitThrowToHead` 369–386 sends it to the same header pipeline. | Source-confirmed. Include a legal throw to head in the Heading introduction. E19 executes a head delivery through a real throw selection in three cases. Header-versus-control and final match continuations after receipt remain open. |
| Low / A05 | Index and prose use distance stick, cards, sand timer and physical placement terminology. Several passages refer to printed supplies or instructions without naming the equivalent digital affordance. | Determine whether intended as flavor or player instructions. Keep range and turn rules intact. |

## Reconciliation matrix

### Index and Getting Started

| Source | Clause | Implementation / playable path | Relevant evidence and remaining check | Status |
| --- | --- | --- | --- | --- |
| index 1–31 | Scope, Advanced precedence, chapter links, offline English attribution | `RulesViewerEditorTools.Pages/LoadDocument` → `RulesDocument.Parse/ValidateLinks` → shared prefab entries in Main Menu and Room | E01/E02/E15 verify current viewer. Attribution and language links are publication metadata. | Reconciled |
| getting_started 6–8, 29 | Squad size 16/18, exactly two keepers | Setup → `DraftManager` pool and roster constraints → Room roster | `DraftSettingsRulesEditorTests`; still trace roster completion under all modes and resumed draft. | Unverified |
| getting_started 12–23 | Independent outfield Regular batch shuffle/turn order, Free Regular depletion, Arcade repeats and return; GK Deal slots 1/12, GK Free alternation, GK Arcade repeats and return | Setup choices → eligible card pools → GK then outfield draft → lineup | E17 verifies table descriptions and bundled content. `OfflineDraftPresentationPlayModeTests`; check pool depletion, repeated selection, alternating starts, UI ownership and CPU picks per variant. | Unverified |
| getting_started 25 | International locked settings, 18, national rosters prefilled | International setup → roster handoff | E17 verifies locked International settings and switching back to Regular. The national roster and online handoff remain open. | Unverified |
| getting_started 31, 35–41 | Legacy GK and outfield deals, 15/14 outfielders, alternating initial pick; XI and substitutes | Current digital draft selection and lineup handoff | D06. Starting XI, bench slots and ownership need separate verification. | Discrepancy |
| getting_started 33, 43 | Missing attributes zero, including outfield keeper | Player attributes → `GameplayScore`, header/shot/keeper decisions | `AttributeScoreFloorEditorTests`, `StationaryKeeperHeaderPlayModeTests`; outside landing proved in recent XML, emergency keeper all attributes unverified. | Unverified |
| getting_started 47 | Random referee choice and placement | Match setup and referee inspection; match leniency loaded by `MatchManager` | Verify random/explicit referee policy per creation mode and loaded saves. | Unverified |
| getting_started 51 | Dice plus leniency, 7 regular/3 extra, penalty extension only | `DetermineExtraActions` → stoppage prompt → `ResolveActionBeforeFinalThird` / half end | E16 verifies roll plus leniency and both period caps. Verify the last-action penalty exception and actual half-end continuations. | Unverified |
| getting_started 53–58 | Counted actions and throw first movement, nutmeg, final thirds exclusions | `ResolveActionBeforeFinalThird` called by action-specific managers; ThrowInManager distinguishes phases | `LegacyRestartClockPlayModeTests`; check each counter delta, blocked/canceled paths and save/load. | Unverified |
| getting_started 62–67 | D12 eligible STAR, simultaneous STAR tie, accuracy and control automatic success, numeric six fallback, floor after modifiers, natural one exceptions | Gameplay dice and `GameplayScore` → `LongBallManager`, `HighPassManager`, `HeaderManager`, `ShotManager`, `MovementPhaseManager` | `ApprovedRuleDecisionsEditorTests`, `ApprovedRuleDecisionsPlayModeTests`, score-floor fixtures; audit tie origin, ordinary dice-only contexts, injuries and penalties across actions. | Unverified |

### Passing

| Source | Clause | Implementation / playable path | Relevant evidence and remaining check | Status |
| --- | --- | --- | --- | --- |
| passing 6–13 | Core vs Advanced, normal 11/6/15 ranges and maximum | Pass preview/commit → ground/FTP/high target validators; shot geometry separate | `LegacyGroundPassPlayModeTests`, `LegacyFirstTimePassPlayModeTests`, `LegacyHighPassSelectionPlayModeTests`; verify maximum, one beyond and direction for each. | Unverified |
| passing 17–19, 23 | Enemy path blockage, teammate passage, adjacent ZOI 6/10, passer can collect later | `GroundBallManager` → `GroundPassCommon` path and relevant hexes → roll → collection | `LegacyGroundPassPlayModeTests`; check goalkeeper wall and recipient-occupied exceptions separately. | Unverified |
| passing 21, 98 | Interceptor owns ball at own hex; Any Other Scenario supposed to allow short FTP treated as Standard Pass | Ground recovery → `MatchManager` 5927–5943 offers the six-hex Short Standard Pass and disables FTP | D04 and E11. Interceptor movement and six-hex offer are observed. Acceptance of an actual follow-up target at six versus seven and mirrored recovery remain open. | Discrepancy |
| passing 27–32 | High Pass adjacent path block, teammate target, 3-hex movement each, pre-movement offside, entry move and exclusive keeper rush; GK kick teammate target | `HighPassManager` preview, commit, pre-moves, accuracy, landing; `HeaderManager` nomination and offside → restart | `HighPassOffsidePlayModeTests` native evidence below. D16 for reachable space. Still verify pre-move offside changes, used-move rush rejection and kickoff restrictions. | Discrepancy |
| passing 34–36 | High Pass 8+, minimum 3 steps, passer cannot head own pass, scatter onto passer continues Any Other Scenario | `HighPassManager` target/accuracy/landing → `HeaderManager` eligibility | A02; `LegacyHighPassSelectionPlayModeTests`, `LegacyHighPassHeaderPlayModeTests`. Verify exact 2/3 and self-land/no-self-header routes. | Ambiguous |
| passing 40–46, 54 | Inaccurate aerial straight flight to new landing, no interception, exit restart, header/control nearby or Movement | `HighPassManager` accuracy → `LooseBallManager` scatter → header setup or movement/restart | `LegacyHighPassBoxSequencePlayModeTests`, `LegacyHighPassHeaderPlayModeTests`; check all exits, empty landing, keeper box response and cancellation. | Unverified |
| passing 50–53 | Unopposed header/control, 9+, successful tackle-style continuation or loose ball | `HeaderManager` selection, control roll, possession and scatter | D18; `LegacyDefensiveControlPlayModeTests`. Verify both directions, modifier, controls after declines and attribution. | Discrepancy |
| passing 58–64 | Long unrestricted range but adjacent blocking, teammate radius 5, enemy adjacency, self collection | `LongBallManager` target filtering → movement/landing | `LegacyLongBallPlayModeTests`; verify exactly 5/6, defender occupancy/ZOI, self recovery. | Unverified |
| passing 68–74 | 9+ generally, 10+ opposite thirds, scatter directly without airborne interception or header | `LongBallManager.AccuracyThresholdFor` → accuracy/scatter → ground landing | `LongBallGoalkeeperPacePlayModeTests`, `LegacyLongBallOobPlayModeTests`; verify borderline score, STAR and scatter travel/attribution. | Unverified |
| passing 78–80 | In-bounds keeper Pace or decline after optional entry move, then recheck occupancy/ZOI, direct defense automatic, no stale continuation | `LongBallManager` arrival → keeper response → recovery → action boundary | Dedicated Long Ball verification reports both directions, blocking, cancellations, direct/ZOI and rechecks. Historical XML unavailable locally in sampled paths. The older Delivery helper calls confirmation directly and can place a receiver inside the excluded target radius. Its nearby scatter cases demonstrate a continuation branch independently of legal targeting. | Unverified |
| passing 82 | Always follows Movement | `MatchManager` 5896–5907 offers qualifying Snapshot alongside Movement after keeper response and Final Thirds | D12/E14. Tested legal target, inaccurate rolls, landing, goalkeeper response, Final Thirds, possession, stats and S input through defender response in both directions. | Discrepancy |
| passing 86–96 | FTP target first, attack then defense 1-step responses; direct 5/6 or 10, ZOI 6/10, near passer natural-one foul; no self reception or extension from sixth hex | `FirstTimePassManager` selection/immediate moves → ordered path interactions and fouls → recovery | `LegacyFirstTimePassPlayModeTests`; check exact sixth, occupied teammate movement, direct intended receiver, interruption and stats. | Unverified |
| passing 104–110 | pass_1, R4 to R5 blocked by W7, R10 ZOI, R7 occupancy shields from W5 | GroundBallManager → GroundPassCommon occupied/path/ZOI logic | Diagram mapped to specific geometry; replay all three paths mirrored. | Unverified |
| passing 112–118 | pass_2, directional asymmetry of two Blue attempts vs no Red attempts | `GroundPassCommon.GetRelevantInterceptionHexes` → ordered candidates | Recreate both passes on the illustrated board. | Unverified |
| passing 120–125 | interceptions, Red diagonal; occupied transit shield and defenders behind R11; same after FTP responses | GroundPassCommon shared candidates + FTP response pass | Recreate R3/R8/R11 targets and both directions, then FTP after pre-moves. | Unverified |
| passing 129–138 | pass_3, adjacent W7 blocks towards R7 but not R10; same adjacent rule for Long Pass | HighPassManager and LongBallManager target legality | Recreate the two rays and reversed board; separately validate legal receiver/range. | Unverified |
| passing 142–152 | pass_4, R10 and W7 responses, W7 direct 5/6 or 10+, fail allows R10 receipt and no W5 roll | FirstTimePassManager response and ordered interception flow | Verify both outcomes, actual moved recipient and W5 exclusion on the diagram board. | Unverified |

### Movement Phase

| Source | Clause | Implementation / playable path | Relevant evidence and remaining check | Status |
| --- | --- | --- | --- | --- |
| movement_phase 6–14 | Movement availability, chained phases, Pace/blocking, 4-5-2 and two new 2-hex movers, keeper eligibility | MatchManager options → MovementPhaseManager activation, selection, reach and phases | LegacyMovementPlayModeTests; verify skips, forfeits, post-header/stun exclusions, CPU alternation and kickoff/other special modes. | Unverified |
| movement_phase 16–21, 106–108 | Mandatory ZOI steal, 6/10, natural-one foul, one attempt per defender, consequence and remaining Pace | MovementPhaseManager dribble steps → steal prompt → foul/recovery/continue | LegacyMovementRecoveryAuditsPlayModeTests and LegacyFoulPlayModeTests; check repeated contact, same-hex occupancy, statistics and post-foul movement. | Unverified |
| movement_phase 23–27, 32 | No pass mid-phase, shot while carrying in box, defender adjacency tackle and immediate possession/phase transition | MovementPhaseManager decision waits → ShotManager or tackle → MatchManager continuation | D08 for snapshot premise; LegacyTackleContinuationPlayModeTests for adjacent tackles, still need all other action keys/controls and clock holds. | Unverified |
| movement_phase 34–38 | Tie scatter continuation; natural-one foul; winner repositions around opponent; successful defense ends movement | CompareTackleRolls → LooseBallManager or reposition → continuation | LegacyTackleContinuationPlayModeTests and LegacyMovementScatterPlayModeTests. Empty scatter and whether optional reposition is offered in each subtype remain open. | Unverified |
| movement_phase 42–44, 58–61 | Leniency/injury and advantage, penalty choice, mandatory cessation, own-box keeper exception | HandleFoulProcess → card → injury → A/F or mandatory restart | D14 for prose sequence. ApprovedRuleDecisionsPlayModeTests for real advantage and mandatory policy; verify every foul source including FTP. | Unverified |
| movement_phase 48–54 | Resilience threshold, instant -1 all attributes, reduced remaining Pace, second injury mandates substitution | MovementPhaseManager injury roll → PlayerToken injury → MatchManager forced substitution | LegacyFoulPlayModeTests and AttributeScoreFloorPlayModeTests; check no eligible bench, modal teardown and full-game save state. | Unverified |
| movement_phase 62, 66–79 | Keeper sending-off scope, two rear hexes and natural 1/2, dangerous card range, last-man policy | MovementPhaseManager.IsCurrentTackleDangerous → HandleFoulProcess and card resolution | D03/D11. From-behind threshold geometry and mandatory exit need both-side verification independently of obsolete last-man prose. | Discrepancy |
| movement_phase 83–103, 109–110 | Nutmeg approach, two Pace, mandatory +1 duel; success, stun, reposition, repeat; loss, tie, foul origin, other defenders steal | MovementPhaseManager dribble input → nutmeg preview/duel → reposition or foul/loose ball → continuation | LegacyNutmegSelectionPlayModeTests, LegacyTackleContinuationPlayModeTests. Check exactly two Pace, blocked exits, losing/tied stuns, injury/Pace and online ownership. | Unverified |
| movement_phase 111 | Partial pitch hexes and theoretical out-of-bounds, restarts/goals | HexGrid markings, Ball movement and loose-ball award | LegacyLongBallOobPlayModeTests; check playable edge, goal line and touchline for both attack directions. | Unverified |
| movement_phase 112, 115–116 | Defender collection/adjacent steal of loose ball, ownership and immediate movement end; eligible own-box keeper uses hands | MovementPhaseManager collection → goalkeeper provenance → Save and Hold or Any Other Scenario | GoalkeeperPickupPlayModeTests and LegacyMovementRecoveryAuditsPlayModeTests; check defender/attacker eligibility, opponent vs teammate touch, collection statistics. | Unverified |
| movement_phase 113–114 | Entry move, repeat after leave and reenter, dribble resumes | GoalKeeperManager entry gate and movement response | D09. GoalkeeperBoxEntryPlayModeTests; remaining exact reentry and cancellation coverage. | Discrepancy |
| movement_phase 123–133 | movement_1, 4 moves, B10 enters R8 twice and R4, steals/foul/no effect, stationary defender tackle counts, reposition box/no snapshot | MovementPhaseManager movement/steal and tackle phases → keeper entry | Replay exact diagram, mirrored, all three R4 rolls and positional endpoint. | Unverified |
| movement_phase 137–145 | movement_2, Pace 5 successive nutmegs then snapshot face 1; Pace 4 fails second attempt | MovementPhaseManager nutmeg reposition and Snapshot → ShotManager | Replay exact geometry and Pace boundary; existing consecutive-nutmeg historical scenario is a lead. | Unverified |
| movement_phase 149–151 | movement_3, two independent optional keeper moves on a single dribble | Ball box transitions → GoalKeeperManager → resume dribble | Replay both entry events mirrored, move/decline and no stale continuation. | Unverified |

### Shooting and Loose Ball

| Source | Clause | Implementation / playable path | Relevant evidence and remaining check | Status |
| --- | --- | --- | --- | --- |
| shooting 6–14, 58, 62 | Shot vs save, outside/snapshot/angle modifiers, outside-shot keeper move, all goal targets from inside and range outside | MatchManager.ShouldShotBeAvailable → ShotManager preview/confirm → HexGrid trajectories and GameplayScore | A03. LegacyShootingBranchPlayModeTests and AttributeScoreFloorPlayModeTests. Open geometry, angle cap in combinations and exact range boundary. | Unverified |
| shooting 16–22 | Higher shot scores, higher save rolls Handling strictly below, equal ties scatter; corner direction on failed hold | ShotManager roll resolution → possession/distribution or LooseBallManager → restart/goal | ShotOutcomeStatsPlayModeTests, LegacyKeeperRemainingPlayModeTests. Check Handling equality, both directions, corner orientation, restarted input and stats. | Unverified |
| shooting 27–46 | Snapshot sources and eligibility (including loose-ball shot range), one defending response up to 2, keeper penalties, choose target then blocks then rolls; direct shot skips response | MatchManager and MovementPhaseManager/LooseBallManager → ShotManager targeting, response, blockers and save | LegacyLooseSnapshotGoalPlayModeTests and LegacyShootingBranchPlayModeTests. Open modality, ownership, ordinary vs free kick sequence, keeper penalties and clock. | Unverified |
| shooting 48–54 | Defensive reposition cannot snapshot; deflection onto shooter or another moved attacker can; aerial keeper may still respond | Movement/loose-ball continuations, shot availability and keeper special moves | D08 against Quick Guide. LegacyLooseSnapshotGoalPlayModeTests, LegacyHeaderSaveJumpersPlayModeTests. | Unverified |
| shooting 66–71 | Straight finite-radius trajectory, parallel seven-hex wall, closest contact | HexGrid shooting geometry → GoalKeeperManager.SelectTrajectoryWallHex | D13. Wall geometry and in-box preference evidence below. | Discrepancy |
| loose_ball 6–17 | Triggers: shot block, inaccurate HP/LB, duel ties and failed Handling; source-specific origin, faces 1–6, distance | LooseBallManager exact trigger route, directional map, roll and flight | LooseDirectionCompassEditorTests and LegacyMovementScatterPlayModeTests. Verify origins independently including keeper ties and failed control, no distance roll on immediate corner. | Unverified |
| loose_ball 19–23 | ZOI attempt 6/10; empty vs attacker vs defender; continue or start movement, snapshot, defender recovery and ownership | LooseBallManager collision/landing → movement or Any Other Scenario | LooseBallMovementEligibilityPlayModeTests and LegacyBoxLooseContinuationPlayModeTests. Verify attacker moved/stunned, collision vs landing, ZOI ordering and statistics. | Unverified |
| loose_ball 24–25 | Inaccurate passes fly from passer to new destination; High Pass aerial resolution; Long Ball ground | LooseBallManager scatter → HighPassManager or LongBallManager landing pipeline | See Passing 40–46 and 68–82. Include out-of-bounds and keeper response. | Unverified |
| loose_ball 26 | Loose-ball goals and keeper 5/6 or Saving 10+ within one hex, no save farther | LooseBallManager goal and keeper recovery → MatchManager scoring and restart | LegacyOwnGoalPlayModeTests and LegacyMovementGoalPlayModeTests. Verify scorer/own-goal/assist, die boundaries and different origins. | Unverified |
| loose_ball 29–30 | Shot direct block 5/6 or 10+, adjacent block 6/10+, then deflection | ShotManager blocker ordering → LooseBallManager | ShotOutcomeStatsPlayModeTests, LegacyShootingBranchPlayModeTests. Verify direct/adjacent, no duplicate attempt, ineligible defender and free-kick exception. | Unverified |

### Heading and Goalkeeper

| Source | Clause | Implementation / playable path | Relevant evidence and remaining check | Status |
| --- | --- | --- | --- | --- |
| heading 6–20 | High delivery, up to 2 outfielders per side, 1/2-hex range and penalty, separate keeper, landing and ties excluding jumpers | HighPassManager → HeaderManager eligibility, rolls, match score and LooseBallManager | Contact and stationary XML support keeper subset only. D07 and D19 for misleading scope. Check limits, team ownership, ties and jumpers. | Discrepancy |
| heading 24–27 | Unchallenged shot/pass, raised target and H alternative, one passer/two shooters, best natural-one miss; no blocks, no reroll after duel | HeaderManager choice/roll → ShotManager header save or goal | UnchallengedHeaderShotPlayModeTests, LegacyHeaderGoalBranchPlayModeTests. Verify goal range, blocks and paused/resumed presentation. | Unverified |
| heading 32–36 | Headed pass origin, no consecutive headers, possession flip, defensive winning choice; categorical no interception | HeaderManager → CheckForHeaderInterception → target and phase continuation | D02. DefensiveHeaderShotPlayModeTests for shot choice; verify exact headed-pass distance, opponent interception and no immediate second header. | Discrepancy |
| heading 40 | Jumpers sit out subsequent Movement Phase | HeaderManager jumper state → MovementPhaseManager eligibility | LegacyHeaderSaveJumpersPlayModeTests; check after close/skip, separate keeper moves, next phase restoration and snapshots. | Unverified |
| heading 44–48 | Hand/feet after teammate header open play/corner; catch D6 2–6 or scatter on 1, outside feet, nearby pickup and persistence | HeaderManager reception → hands prompt, rolling or feet → goalkeeper handling provenance | HeadedBackPassPlayModeTests and GoalkeeperPickupPlayModeTests. Historical documentation describes both directions and stable snapshot; rerun separately. | Unverified |
| heading 52–61 | Target and pre-moves, actual landing, type, nominations/roll order, natural one, GK tie priority and keeper attribute | HighPassManager → HeaderManager prompt/nomination/roll → team best comparison | Stationary roll native evidence below. ApprovedRuleDecisionsPlayModeTests for tie priority; remaining attacker tie and additional nominations/roll order. | Unverified |
| heading 62–65 | Attack shot vs keeper/no keeper, defensive shot choice or headed pass; airborne and landing ZOI distinction; ties skip jumpers, possession or movement | ResolveHeaderChallenge → shot, headed pass or LooseBallManager recovery | D02/D07 for contradictory summaries. LegacyHeaderResolutionPlayModeTests and LegacyHeaderGoalBranchPlayModeTests for remaining branches. | Unverified |
| heading 68–84 | Advanced control 9+, -1 at distance 2, attract to player; failure origin, last touch and scoring; no Movement bypass for eligible landing | HeaderManager control selection, scoring and state → LooseBallManager | D18; LegacyDefensiveControlPlayModeTests and LegacyOwnGoalPlayModeTests. Check method input, possession, scorer records and interrupted rolls in both directions. | Discrepancy |
| goalkeeper 6, 10 | Keeper movement, opponent box entry only, 3-hex save wall | GoalKeeperManager entry gate and trajectory selection | D09 only applies to the contradictory Quick Guide/Movement summaries. GoalkeeperBoxEntryPlayModeTests and recent wall evidence. | Unverified |
| goalkeeper 14–25 | Held/caught/recovered distribution; keeper side first, Final Thirds players/Pace/ZOI, Quick Throw; kick restrictions, 8+, moves/accuracy; drop to feet and no repickup | ShotManager/GoalKeeperManager → FinalThirdManager or GroundBallManager quick throw → high-pass pipeline or outfield choices | FreeKickSaveContinuationTests and wall Quick Throw cases for bounded subsets. Verify all finals movement, left/right opponent-third rules, recipient control, and AI. | Unverified |
| goalkeeper 27, 32 | Natural-one goal kick requires Final Thirds and keeper in six-yard box; ground or kick; Handling spill direction and restart | ShotManager off-target/handling → LooseBallManager or MatchManager and FinalThirdManager goal kick | OnlineGoalkeeperKickPlayModeTests, LegacyKeeperRemainingPlayModeTests; check off-target block exceptions, exact placement, direction outcome and action ownership. | Unverified |
| goalkeeper 36–42 | Keeper rush once, legal reception attribute from landing, displacement, inside hold vs outside pass, later movement restrictions and free responses | HighPassManager post-accuracy → HeaderManager keeper nomination and winner contact | Native E03/E04 support specific contact and stationary flows. D07 for blanket outcomes. Remaining rush/decline, attack-wins pass vs shot and movement exception combinations. | Unverified |
| goalkeeper 46–52, 104–106 | Ground/FTP wall and ZOI thresholds, natural faces, goalkeeper displacement and intended destination, no en-route Quick Throw | GroundPassCommon candidates → GroundBallManager / FirstTimePassManager roll and recovery | D05 and E05. Check ZOI-only and direct intended destination separately, including hidden GK choice and possession statistics. | Discrepancy |
| goalkeeper 56–74 | Saving vs Dribbling dive, defending adjacency/attacking wall, third penalty, push, foul and recovery; feet-zero or outside handball red | MovementPhaseManager keeper challenge → GoalKeeperManager/GKPushManager → card or Save and Hold | LegacyGoalkeeperShotPlayModeTests and LegacyKeeperRemainingPlayModeTests; check natural one outside and whether behind face two applies to each offer. | Unverified |
| goalkeeper 78–88 | Contact legality/closest in-box, outside-shot illegal hand/block, occupied pushes, handling, snapshot wall penalties | SelectTrajectoryWallHex → ShotManager / GroundPassCommon → GKPushManager and restart or Handling | E05 supports tested cases. Remaining snapshot penalty combinations, blocked push chains and interrupted cards. | Unverified |
| goalkeeper 92 | Pickup after completed movement only, H/F, Q vs K, possession/provenance persists, no kicked back-pass hands or deliberate-drop pickup | MatchManager.GoalkeeperHandling → EndMovementPhase/BroadcastSafeEndofMovementPhase → GoalKeeperManager.Pickup → distribution | GoalkeeperPickup verification supersedes deferral. E10 proves owned test paths in both directions. Packaged paired play, manual checkpoint files and combinations beyond these cases remain open. | Reconciled |
| goalkeeper 96, 100, 108 | Six-yard marking; own-box ordinary discipline, outside ordinary discipline/handball; missing stats zero | FreeKickManager placement, MovementPhaseManager foul, GameplayScore consumers | D11 for conflicting Movement wording. Verify all restart stages, both sides and emergency GK. | Unverified |

### Set Pieces

| Source | Clause | Implementation / playable path | Relevant evidence and remaining check | Status |
| --- | --- | --- | --- | --- |
| set_pieces 6 | Both keepers may be repositioned immediately for every set piece | Restart type dispatch → FreeKickManager / ThrowInManager / penalty setup | LegacyRestartPreparationPlayModeTests. Check each restart type, exact ordering and restrictions. | Unverified |
| set_pieces 10–16 | Corner taker, 6 each 2 at a time attack first, no keeper adjacency in six-yard box, two clear from flag | FreeKickManager setup/taker and position rules | D15, RestartTakerEditorTests and corner legacy case. Check full sequence, illegal placements, skips and online ownership. | Discrepancy |
| set_pieces 18–24 | Advanced one 3-hex move each before choice, no additional aerial moves, 8+ inside-box cross and header; short FTP-length ground without FTP follow-on | FreeKickManager options and pre-move steps → HighPassManager or GroundBallManager → continuation | D17 for aerial target choice. Verify corner control exception, short limit and post-pass options, off-target exits and roll stats. | Discrepancy |
| set_pieces 28–31 | Throw taker, mandatory then optional movement, feet interceptible at limit 6; header delivery and mandatory header | ThrowInManager → MovementPhaseManager or pass action → HeaderManager or ground continuation | A01; E19 verifies the six-hex feet offer, mandatory movement and head delivery. Exact target boundaries, optional phase counting and interruption remain open. | Ambiguous |
| set_pieces 35, 39–42 | Straddling hex penalty; advantage or penalty after checks, full placement outside box/arc except taker/keeper, keeper -2, tie scatter | MovementPhaseManager foul award → FreeKickManager / ShotManager penalty mode | LegacyFoulPlayModeTests, RestartTakerEditorTests, OnlinePenaltyPlayModeTests. Verify both direction boundary, direct tie goal and mandatory substitution prior to restart. | Unverified |
| set_pieces 46–61 | Free-kick spot/clearance, original nutmeg location, 2/2/2/2/3/2, marking limits, nearby eligible taker, repeated moves | FreeKickManager restart setup → valid taker → execution | FreeKickDeferredTakerPlayModeTests and LegacyRestartPreparationPlayModeTests. D15 for deferred selection. Remaining 2-clear meaning, all stages and retake/ownership. | Discrepancy |
| set_pieces 63–69 | Three pass types or shot; 9+ bypasses blocks, lower may score, natural-one off target still blockable, outside penalty | FreeKickManager available actions → ShotManager block or keeper branch → handling/goal/restart | LegacyFreeKickShotPlayModeTests and E06. Remaining exact 8/9, natural one, angle and tactical availability. | Unverified |

### Quick Guide

| Source | Clause | Implementation / playable path | Relevant evidence and remaining check | Status |
| --- | --- | --- | --- | --- |
| quick_guide 8–10 | Outside/angle penalties, natural one miss | ShotManager and GameplayScore | Shooting 6–14, 58; A03. Verify combined cap and block ordering. | Unverified |
| quick_guide 14–16 | Direct 5/6 or 10+, adjacent 6/10+, loose ball | ShotManager → LooseBallManager | Loose Ball 29–30; same branch coverage and free-kick exception. | Unverified |
| quick_guide 20–23 | Inside/outside Snapshot availability, -1, one defending player up to two hexes | MatchManager / MovementPhaseManager → ShotManager | D08; Shooting 29–54. | Discrepancy |
| quick_guide 27–33 | Box entry, 3-hex wall and penalties, Handling/spill and dive at feet | GoalKeeperManager and ShotManager / MovementPhaseManager | D09; other clauses mapped to Goalkeeper 6, 32, 54–88 and Shooting 16–22. | Discrepancy |
| quick_guide 37 | No pre-move; standard length Quick Throw; no interceptions | ShotManager or deferred pickup → GroundBallManager → GroundPassCommon landing-only filter | D01. | Discrepancy |
| quick_guide 39–41 | Drop/Movement and kick/other passing | FinalThirdManager distribution and availability | D10. | Discrepancy |
| quick_guide 45–50 | Scatter direction & distance, player collision, empty landing, inaccurate High Pass aerial or grounded | LooseBallManager → HeaderManager or MovementPhaseManager | Loose Ball 6–25; verify special cases where quick reference glosses over ineligible players and ZOI. | Unverified |
| quick_guide 54–60 | Corner taker, alternation 6 each two at a time, pre-moves, 8+ aerial, short low pass excludes FTP | FreeKickManager → HighPassManager or GroundBallManager | D15/D17; other corner clauses remain open. | Discrepancy |
| quick_guide 64–67 | Throw taker, optional second phase, feet path interception and head-only delivery | ThrowInManager → ground or aerial continuation | A01; Set Pieces 28–31. | Ambiguous |
| quick_guide 71–77 | Clearance, placement rhythm, pass/shot, 9+ bypass, outside penalty, nearby taker | FreeKickManager → ShotManager | Set Pieces 46–69; E06 proves only keeper continuation after a successful save. | Unverified |
| quick_guide 81–83 | Reposition all, exclude box/arc except taker/GK, -2 | Penalty setup → ShotManager | Set Pieces 39–42. | Unverified |
| quick_guide 87–88 | Standard path and ZOI | GroundBallManager → GroundPassCommon | Passing 17–21; goalkeeper exception D05. | Unverified |
| quick_guide 92–94 | FTP one-hex pre-moves and adjacent/direct odds | FirstTimePassManager → GroundPassCommon | Passing 86–96. | Unverified |
| quick_guide 98–102 | Long target restrictions, keeper sequence, 9/10 accuracy | LongBallManager → keeper → receiving action availability | Passing 58–80. | Unverified |
| quick_guide 106–109 | High Pass blocking/response/target, 8+ | HighPassManager → HeaderManager | D16 for reachable space. Passing 27–34 and E03/E04 for other checks. | Discrepancy |
| quick_guide 113–115 | Header cap, selection and 2-hex penalty | HeaderManager nominations and rolls | Heading 6–20, 52–62. | Unverified |
| quick_guide 119–120 | Unopposed control 9+ | HeaderManager control pathway | D18. | Discrepancy |
| quick_guide 124, 128–131 | Steal adjacency and 6/10, tackle adjacency, scores, foul and reposition | MovementPhaseManager roll and continuation | Movement 16–38. | Unverified |
| quick_guide 134–138 | Rear two hexes, facing goal, 1/2 foul, harsh leniency | MovementPhaseManager positioning and card logic | Movement 58–71, including own-box exception. | Unverified |
| quick_guide 142–145 | Booking, injury, red stop and subsequent choice | HandleFoulProcess → mandatory stop or advantage | D14. | Discrepancy |
| quick_guide 149–153 | Nutmeg Pace, +1, natural one, winning stun, tied mover cannot continue | MovementPhaseManager nutmeg and LooseBallManager | Movement 83–110. Verify named participant and stun duration in ties and losses. | Unverified |

### Keyboard Shortcuts

Each row retains all contexts in the shipped bullet. A single key dispatch or
synthetic event is evidence only for the context and device abstraction exercised.

| Source | Key and contexts | Implementation / playable path | Relevant evidence and remaining check | Status |
| --- | --- | --- | --- | --- |
| keyboard_shortcuts 3 | Phase, ownership, focused control, one press | GameInputManager dispatch → phase handler or online authority admission | E18 verifies selected modifier routing and authored content. Physical keyboard and ownership negatives per context open. | Unverified |
| keyboard_shortcuts 7 | P ground, set piece, throw feet, goal-kick ground | GroundBallManager, FreeKickManager, ThrowInManager, MatchManager | KeyboardShortcutsEditorTests / OnlineContextKeys; complete mode crossings pending. | Unverified |
| keyboard_shortcuts 8 | L Long Ball or set-piece Long Ball | LongBallManager / FreeKickManager | KeyboardShortcutsEditorTests; restart legality and online route pending. | Unverified |
| keyboard_shortcuts 9 | C High Pass, cross/set piece and throw head | HighPassManager / FreeKickManager / ThrowInManager | KeyboardShortcutsEditorTests and LegacyThrowInPlayModeTests; negative ownership/focus pending. | Unverified |
| keyboard_shortcuts 10 | F FTP, pickup/back-pass feet or take foul | FirstTimePassManager / GoalKeeperManager / HeaderManager / MovementPhaseManager | GoalkeeperPickup and HeadedBackPass features; remaining FTP and foul-modal routing. | Unverified |
| keyboard_shortcuts 11 | M Movement or pre-throw Movement | MovementPhaseManager / ThrowInManager | LegacyThrowInPlayModeTests; invalid phase and modal checks. | Unverified |
| keyboard_shortcuts 12 | S preview/confirm, Snapshot, eligible FK shot | ShotManager / MovementPhaseManager / FreeKickManager | LegacyShootingBranchPlayModeTests and LegacyFreeKickShotPlayModeTests. | Unverified |
| keyboard_shortcuts 13 | R active roll, coin, intercept, accuracy, scatter, header/control, tackle/nutmeg/foul/injury, shot/save, stoppage | GameInputManager → manager roll handlers or timed dispatch | E03/E04 verify aerial subsets; owner, panel focus, auto-roll and remaining contexts open. | Unverified |
| keyboard_shortcuts 14 | A select all header/advantage | HeaderManager / MovementPhaseManager | E03 and ApprovedRuleDecisionsPlayModeTests. Other nomination and mandatory-stop negatives open. | Unverified |
| keyboard_shortcuts 15 | B control or keeper block | HeaderManager / ShotManager | GoalkeeperTrajectoryWallPlayModeTests.OutsideShotChoice; lack of block reach and control gating. | Unverified |
| keyboard_shortcuts 16 | D dive, hands on shot, Drop Ball | MovementPhaseManager / ShotManager / FinalThirdManager | Wall and pickup cross-links; verify modal priority and no dual dispatch. | Unverified |
| keyboard_shortcuts 17 | G keeper stays at aerial prompt | HighPassManager / HeaderManager | E04 covers both directions including a stale wait. | Reconciled |
| keyboard_shortcuts 18 | H header/headed pass, back-pass/keeper hands | HeaderManager / GoalKeeperManager.Pickup | HeadedBackPass and GoalkeeperPickup, shot/pass targeting and modal locks open. | Unverified |
| keyboard_shortcuts 19 | K keeper kick or Final Thirds | ShotManager / FinalThirdManager / MatchManager | E06, plus OnlineGoalkeeperKickPlayModeTests for goal kick. | Unverified |
| keyboard_shortcuts 20 | N stand off, decline dive, nutmeg | MovementPhaseManager | LegacyNutmegSelectionPlayModeTests. Verify three contexts and online control. | Unverified |
| keyboard_shortcuts 21 | Q quick keeper distribution or quick pass | ShotManager / GoalKeeperManager.Pickup / GroundBallManager | E06 proves held FK Q. Other offers and landing behavior open. | Unverified |
| keyboard_shortcuts 22 | T tackle or immediate throw | MovementPhaseManager / ThrowInManager | LegacyThrowInPlayModeTests and LegacyTackleContinuationPlayModeTests. | Unverified |
| keyboard_shortcuts 23 | V claim Long Ball or move onto loose ball | LongBallManager / MovementPhaseManager | LongBallGoalkeeperPacePlayModeTests and LooseBallMovementEligibilityPlayModeTests. | Unverified |
| keyboard_shortcuts 24 | X movement, setup, dribble, nutmeg/snapshot, blockers or target cancel | Phase-specific managers and input ownership | RestartTakerEditorTests for mandatory corner skip rejection. Remaining contexts open. | Unverified |
| keyboard_shortcuts 25 | Enter/numpad kickoff, header, penalty, Final Thirds, online target/confirm | Phase-specific manager or online authority | LegacyKickoffPlayModeTests and online context keys; two physical Enter keys and negative contexts open. | Unverified |
| keyboard_shortcuts 29–34 | Camera hold/zoom and presets; card, stats, Esc routing and Enter hold/dismiss | Camera and panel managers → RoomInputOwnership / PauseMenuManager / RulesViewer, decision overlays | KeyboardShortcutsEditorTests and RulesViewerPlayModeTests; physical all-key and pause/online overlap open. | Unverified |
| keyboard_shortcuts 38–40 | Shot/header unoccupied overlays, Novice reach chords, key-up cleanup | Board highlights, MovementPhaseManager and input modifiers | E18 verifies Novice reach gating and L chord dispatch. Physical platform, other overlay keys and phase/window focus remain open. | Unverified |
| keyboard_shortcuts 44–49 | Splash/F11, menu navigation/submit, Esc for each screen, Tab targets, kit selection, draft R | Scene-specific controllers, desktop preferences, RulesViewer, DraftManager | KeyboardShortcutsEditorTests and DesktopTextNavigationEditorTests. Physical packaged matrix and online draft ownership pending. | Unverified |
| keyboard_shortcuts 53–57 | Platform-specific selection, clipboard, word/line/document navigation and deletion | Desktop text field handlers and native keyboard event routes | DesktopTextNavigationEditorTests; check real macOS/Windows input, focus preservation and platform clipboard. | Unverified |

### Cross-cutting checks without a single normative clause

| Area | Reachable path to audit | Exact broader user-run fixtures | Status |
| --- | --- | --- | --- |
| Input and ownership | GameInputManager dispatch and consumed inputs → active manager; online authenticated authority admission, host mutation, guest/spectator projection; pause, forced decisions and back-to-menu | `Assets/Tests/PlayMode/Features/OnlineNativeRoom/` → `OnlineNativeRoomPlayModeTests`; `Assets/Editor/FeatureTests/KeyboardShortcuts/` → `KeyboardShortcutsEditorTests` | Unverified |
| AI | Single Player `RoomDecisionManager` reads `RoomDecisionContext`, selects a legal action through its subscribed providers and dispatches synthetic key/token/hex events (4090, 4125, 4160). Audit candidate availability, defensive ownership, timeout fallback, restart choices, prompt decline and stale-state cleanup | `Assets/Tests/PlayMode/` → `LegacyCodexKickoffPlayModeTests`, plus `Assets/Tests/PlayMode/Features/DecisionTiming/` → `DecisionTimingPlayModeTests` and `DecisionTimingLiveClockPlayModeTests`. `Assets/Editor/` → `RoomAITacticalPlannerEditorTests` for decision candidates and policy. Additional per-branch AI choice tests still needed. | Unverified |
| Stats | MatchManager touch, expected and actual event counters, team vs individual scoring, assist/own goal, save/hold vs handling error, interception, advantage, action count and replay duplication | `Assets/Tests/PlayMode/Features/ShotOutcomeStats/` → `ShotOutcomeStatsPlayModeTests`; `Assets/Tests/PlayMode/` → `LegacyOwnGoalPlayModeTests` | Unverified |
| Restarts and interruptions | Full exits from foul, out-of-bounds, score, half/end and optional prompt cancellation; pause/timeout during pending movement/roll | `Assets/Tests/PlayMode/` → `LegacyRestartClockPlayModeTests`, `LegacyRestartPreparationPlayModeTests`, `LegacyLongBallOobPlayModeTests`; `Assets/Tests/PlayMode/Features/DecisionTiming/` → `DecisionTimingReportedIssuesPlayModeTests` | Unverified |
| Saves | `RoomSaveService` → `CanCreateRuntimeSnapshot` (MatchManager 6009) → stable action state or special Movement opening → serialize → `ApplyRuntimeSnapshot` (6317) → reload touches/handling, ball, stats, clock and manager state. Online additionally checks host, connection and publication stability. Audit legacy defaults and actual restart/clock ownership after restore. | `Assets/Editor/FeatureTests/OnlineSaveResume/` → `OnlineSaveResumeEditorTests`; `Assets/Tests/PlayMode/Features/OnlineSaveResume/` → `OnlineSaveResumePlayModeTests`; `Assets/Tests/PlayMode/Features/OnlineRollingAutosave/` → `OnlineRollingAutosavePlayModeTests`; `Assets/Tests/PlayMode/Features/GoalkeeperPickup/` → `GoalkeeperPickupPlayModeTests`; `Assets/Tests/PlayMode/Features/MovementOpeningSave/` → `MovementOpeningSavePlayModeTests`; `Assets/Editor/FeatureTests/FirstManualCheckpoint/` → `FirstManualCheckpointTests` | Unverified |

## December 12 merged PRs and bundled wording

| PR | Effect in the shipped article | Remaining recommendation |
| --- | --- | --- |
| #104 goalkeeper outside box and restart follow-ups | Goalkeeper 80–84 and 104–106 include contact legality, wall and ordinary block, push and recovery rules. The article still contains the earlier pass language and unrestricted closest-contact summary. | D05 and D13. Set Pieces should explain mandatory outfield corner taker and deferred free-kick taker (D15). Camera-vs-wide miss distribution is presentation detail unless the article chooses to expose those odds. |
| #108 held free-kick continuation | Goalkeeper 14–18 already gives the general held-save distribution. | Keep that rule; consider a Set Pieces cross-reference because it is now verified to apply after a held free kick. |
| #109 keeper recovery roll panel | Existing roll rule is shown through the correct panel. | Current rule requires no rewrite for a panel repair. |
| #110 High Pass offside instructions | Passing 29 already says when offside position is assessed. | Add a concise restart cross-reference if documenting the consequence of an actual offside nomination; clearing stale instructions is presentation. |
| #111 stationary goalkeeper header rolls | Goalkeeper 38 and Heading 61 describe the attribute rule; G is listed in Keyboard Shortcuts. | Correct broader summaries under D07. Resetting stale nominations itself is implementation detail. |
| #112 High Pass keeper contact | Goalkeeper 38 and Heading 17, 61 include landing-based Aerial/Heading 0 and the resulting possession/landing behavior. Goalkeeper 38 includes displacement. | Harmonize old keeper paragraphs under D07. No additional substantive wording change is needed for the bounded behavior proved in E04. |

## Viewer and diagram check

The authored prefab is `Assets/Prefabs/RulesViewer.prefab`.
`RulesViewerEditorTools.LoadDocument` reads the 11 sources in chapter order and
uses `RulesDocument.Parse` to build text, headings and image placeholders. At
runtime `RulesViewer.OpenRules` opens the instance in the active scene. E01
verified shared prefab and button wiring in Main Menu and Room, parsed links,
chapter presence, eight diagram objects and entry bindings. E02 compared each
serialized article text entry to its parsed source in order. A separate static
prefab check resolved every RawImage texture GUID to the identically named
`Assets/Docs/Wiki/Images/` asset. All eight PNGs were visually inspected against
their captions. The board in each diagram still needs its exact live reproduction.
E15 supplies current UI navigation, selection and pause-state assertions. Per-glyph clipping and layout at
all window sizes, desktop-input behavior and packaged render parity remain open.

## Native results

Paths are relative to `TestResults/GameplayRegression/Runs/` (local and
git-ignored). Pass/fail/skip counts are native XML totals, not discovery counts.
Result references scope the assertions and do not imply broader parity.

| Ref | Filter / assertion scope | Passed / failed / skipped | Native XML |
| --- | --- | --- | --- |
| E01 | Current audit, EditMode `RulesViewerEditorTests` | 11 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261213T092709326Z/results.xml) |
| E02 | Current audit, EditMode `GoalkeeperPickupEditorTests.RulebookTextMatchesSource` | 1 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261213T092824826Z/results.xml) |
| E03 | Prior native artifact inspected, High Pass offside nomination via pitch or Select All in both directions. Indirect free kick with clean instructions. | 4 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261212T195802023Z/results.xml) |
| E04 | Prior native artifacts inspected, High Pass keeper contact and stationary goalkeeper. Inside/outside attribute and continuation, three occupancy/displacement cases, stationary both ways including stale nomination. | 8 / 0 / 0 and 4 / 0 / 0 | [contact XML](../../TestResults/GameplayRegression/Runs/20261212T211404052Z/results.xml), [stationary XML](../../TestResults/GameplayRegression/Runs/20261212T211453025Z/results.xml) |
| E05 | Current audit, PlayMode `GoalkeeperTrajectoryWallPlayModeTests.PassWallContact`. Ground/FTP, both directions, inside/outside, success/failure. | 16 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261213T092902924Z/results.xml) |
| E06 | Prior native artifact inspected, held free kick in both directions with Q/K continuation | 4 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261212T181317669Z/results.xml) |
| E07 | Prior native artifact inspected, deferred free-kick taker plus outside-shot and miss presentation cases | 6 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261212T133015073Z/results.xml) |
| E08 | Prior native artifact inspected, restart takers plus online checkpoint compatibility | 16 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261212T132931910Z/results.xml) |
| E09 | Prior native artifact inspected, `RulesViewerPlayModeTests` search/navigation, selection and live Room/paused Room | 4 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261212T231303943Z/results.xml) |
| E10 | Current audit, PlayMode `GoalkeeperPickupPlayModeTests`. 32 deferred pickup combinations plus nine prompt, persistence, phase-end and target-release cases. | 41 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261213T093157158Z/results.xml) |
| E11 | Current audit, PlayMode `LegacyGroundPassPlayModeTests`. Includes `quick_throw` and `second_interceptor` for D01 and D04. | 5 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261213T093457786Z/results.xml) |
| E12 | Current audit, PlayMode `LegacyHighPassSelectionPlayModeTests`. Three-step minimum, easy/hard confirmation, goalkeeper kick range and opposite-third rejection. | 3 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261213T093552797Z/results.xml) |
| E13 | Current audit, PlayMode `LegacyHeaderResolutionPlayModeTests.HeaderResolution("attack_space")`. Real nominations and duel, followed by two ordered landing interception offers and recovery continuation. | 1 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261213T093658870Z/results.xml) |
| E14 | Current audit, PlayMode `LongBallGoalkeeperPacePlayModeTests.InaccurateLandingOffersSnapshot`. Illegal occupied/five-hex targets, legal six-hex target, real accuracy/scatter and keeper waits, receiving ownership/stats, Snapshot input and defending response. | 2 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261213T094043402Z/results.xml) |
| E14 first attempt | The isolated test calculated match paths but did not install per-hex shooting paths, so the shot input rejected both origins. The fixture now loads Room's precomputed paths and uses the normal L/target input path. Gameplay and expected outcomes stayed the same. | 0 / 2 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261213T093900040Z/results.xml) |
| E15 | Current audit, PlayMode `RulesViewerPlayModeTests`. Search/navigation, article selection, preservation of live play and preservation of existing pause. | 4 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261213T094129087Z/results.xml) |
| E16 | Current audit, EditMode `ExtraTimeStoppageEditorTests`. Actual stoppage roll entry point, low/high rolls and leniency across all four halves, cap and remaining actions. | 16 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261213T094202932Z/results.xml) |
| E17 | Current audit, EditMode `DraftSettingsRulesEditorTests`. Authored descriptions and links, searchable table rows and International setting locks. | 4 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261213T094223330Z/results.xml) |
| E18 | Current audit, EditMode `KeyboardShortcutsEditorTests`. Novice reach gating, Long Ball versus reach chord routing, keyboard chapter and prefab text parity. | 9 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261213T094246441Z/results.xml) |
| E19 | Current audit, PlayMode `LegacyThrowInPlayModeTests`. Real mandatory movement, six-hex feet offer, selection/confirmation and head delivery, displacement and restricted movement. | 5 / 0 / 0 | [results.xml](../../TestResults/GameplayRegression/Runs/20261213T094325291Z/results.xml) |

Current focused cases passed **41 EditMode and 77 PlayMode**, with zero failures or skips on the final runs. The two initial fixture failures are retained above and excluded from the final distinct-case totals.

Pipeline reported clean compilation at audit startup and after recompiling the final audit test. The active Editor log was inspected separately.
The initial compound viewer filter selected zero tests because this Pipeline
uses literal matching. E01 and E02 are successful serial reruns with individual
filters. November pickup and Long Ball artifacts cited by historical checklists
were not available at the sampled native paths on this checkout.

## Broader user-run fixture groups

The section rows carry the exact missing behavior. These fixture groups cross the
boundaries most exposed by the findings. The current audit ran only the filters
in the native results table. No complete suite was started.

| Check | Unity Test Runner mode and fixture names |
| --- | --- |
| Possession to continuation, especially six-hex Short Standard Pass, passing behind and after FTP response, and landing choices | PlayMode under `Assets/Tests/PlayMode/`: `LegacyFirstTimePassPlayModeTests`, `LegacyMovementRecoveryAuditsPlayModeTests`, `LegacyLongBallPlayModeTests`, `LegacyLongBallOobPlayModeTests`. |
| Aerial possession and keeper decisions after roll, denial, offside or scatter | PlayMode under `Assets/Tests/PlayMode/`: `LegacyHeaderSelectionPlayModeTests`, `LegacyHeaderGoalBranchPlayModeTests`, `LegacyHeaderSaveJumpersPlayModeTests`, `LegacyDefensiveControlPlayModeTests`; under `Assets/Tests/PlayMode/Features/HeadedBackPass/`: `HeadedBackPassPlayModeTests`. |
| Clock, advantage, substitution, restart alternatives and deflected Snapshot | PlayMode under `Assets/Tests/PlayMode/`: `LegacyFoulPlayModeTests`, `LegacyRestartClockPlayModeTests`, `LegacyRestartPreparationPlayModeTests`, `LegacyThrowInPlayModeTests`, `LegacyLooseSnapshotGoalPlayModeTests`, `LegacyFreeKickShotPlayModeTests`. |
| Behavior crossing offensive direction or team ownership | The exact AI, online, stats, timing and save fixtures in [Cross-cutting checks without a single normative clause](#cross-cutting-checks-without-a-single-normative-clause). |

The fixture groups do not replace exact diagram replays or per-platform packaged
checks. For any row still marked **Unverified**, use its evidence column to
identify what is missing, including cases with source and partial native evidence.
