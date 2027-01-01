# Running gameplay regressions

Run PlayMode fixture `FinalThirdBudgetPlayModeTests` for pooled Final Third time.
Novice, Intermediate and Experienced receive 18, 15 and 10 seconds per eligible
player respectively. Changing assistance starts a fresh pool for the remaining
players, including a selected player awaiting a destination. Normal moves share
the existing balance. Goal kick setup uses the same rates under the existing
stoppage rules.

For Experienced decision timeouts, use EditMode fixture
`ExperiencedTimeoutEditorTests` and PlayMode fixture `ExperiencedTimeoutPlayModeTests`.
They cover the 500 ms fallback buffer, clock release, pass-target expiry and
Final Third movement already underway or awaiting a destination. Experienced
Final Third phases start with 10 seconds per eligible player and accept legal
input during the 500 ms grace period. See the
[verification checklist](../../Assets/Editor/FeatureTests/ExperiencedTimeouts/Verification.md).

For offline kit entitlements, use EditMode fixture `OfflineDlcEnforcementTests`
under `Assets/Editor/FeatureTests/OfflineDlcEnforcement/`. It verifies base-game
campaign creation, CPU kit rendering with DLC unowned, and rejection of locked
pause-menu kit changes. See the [verification checklist](../../Assets/Editor/FeatureTests/OfflineDlcEnforcement/Verification.md).

For shot outcome statistics, run PlayMode fixture `ShotOutcomeStatsPlayModeTests`
under `Assets/Tests/PlayMode/Features/ShotOutcomeStats/`. It checks defender
blocks on either side of the goalkeeper roll, a natural-one miss, a held save,
and direct and deflected goals. Header keeper ties run toward both goals.

For goalkeeper [K] after a shot, run PlayMode fixture
`OnlineGoalkeeperKickPlayModeTests` under
`Assets/Tests/PlayMode/Features/OnlineGoalkeeperKick/`. It covers clean saves
and off-target goal kicks, including switching from an uncommitted [P] preview.
See the [verification checklist](../../Assets/Tests/PlayMode/Features/OnlineGoalkeeperKick/Verification.md).

For the normal Online match scene, use PlayMode fixture
OnlineNativeRoomPlayModeTests under
Assets/Tests/PlayMode/Features/OnlineNativeRoom/. It checks both Online roles,
Hot Seat and Single Player in Room, then applies host movement, duel, header
and stoppage publications to a fresh guest. It requires no EOS login. Packaged
presentation acceptance still uses the Windows and macOS paired walkthrough.

For shared online hover before target confirmation, filter PlayMode by
`OnlineTargetHoverPlayModeTests`. The fixture covers Ground Ball Pass, First
Time Pass, High Pass, Long Ball, and their restart variants. See the
[verification checklist](../../Assets/Tests/PlayMode/Features/OnlineTargetHover/Verification.md)
for the case scope and retained results.

For lifted CanShootTo colors and hover, run PlayMode fixture
`OnlineRaisedGoalTargetsPlayModeTests`. It checks white at rest and orange on
hover across the manager and spectator views. See the
[raised goal target checklist](../../Assets/Editor/FeatureTests/OnlineRaisedGoalTargets/Verification.md)
for test results and the packaged check.

For online Room card inspection, filter PlayMode by
`OnlineNativeRoomPlayModeTests.BothRolesStartInAuthoredRoom` and
`OnlineSpectatorViewPlayModeTests.FollowsHostAndProjectsRoomWithoutManagerControls`.
These cases check a preview double-click, Space over the preview, and Space
with the lineup hover target set. In packaged Room, repeat those interactions
with the macOS guest and a spectator, using the host as a reference.

For the paired walkthrough follow-up, use the scoped filters and native result
links in [Online Room walkthrough follow-up](OnlineRoomWalkthroughFollowUp.md).
The checks cover authored Draft and setup views, native roll and pause projection,
shootout staging, team pointers, moved-player numbers and substitutions.

For offline Draft presentation and first-pick rolls, use PlayMode fixture
`OfflineDraftPresentationPlayModeTests` under
`Assets/Tests/PlayMode/Features/OfflineDraftPresentation/`. It uses fresh
temporary saves and checks the dealt card layers, eligible slot hover and drop,
single-line first-pick footer with kickoff placement, and automatic rolls for
both teams at first pick and kickoff.

For regular online full-time results, use EditMode
`OnlineMatchConclusionEditorTests` (8 cases) and PlayMode
`OnlineMatchConclusionPlayModeTests` (18 cases), category `OnlineMatchConclusion`,
in the same-named Editor/PlayMode feature folders. They cover win/draw,
regulation/extra-time endings, terminal input and safe host/guest Leave.

For the authored online Full Time report, run `OnlineFullTimeReportEditorTests`
and `OnlineFullTimeReportPlayModeTests` in the same-named feature folders,
category `OnlineFullTimeReport`. EditMode checks multi-part Pitch and Luck
history, parity and validation. PlayMode checks the native Room panel for a
resumed win, draw, extra time, penalties and unavailable history. It also
checks guest recovery after a dropped transfer and verifies that the spectator
can open Pitch and Luck with the host's data. See the
[online Full Time report plan](../Plans/OnlineFullTimeReport.md) for packaged
verification.

For host/Home and guest/Away assignment, use `OnlineSeatOwnershipEditorTests`
and `OnlineSeatOwnershipPlayModeTests`, category `OnlineSeatOwnership`, in the
same-named feature folders. They cover authenticated setup edits, older-build
rejection, Draft handoff into the authored Room, kickoff command ownership and
replica startup.

For the paired Draft, aiming, status and penalty-toss regressions, use
`OnlinePairedFeedbackPlayModeTests` under `Assets/Tests/PlayMode/Features/OnlinePairedFeedback/`,
category `OnlinePairedFeedback`. The authored scene cases cover Draft averages,
Novice and Experienced kickoff aiming, guest CanShootTo elevation and movement
status rows, and penalty-toss input and resume after a tied final whistle.
`GuestRendersRaisedHeaderTargetsAndAllTokenStatuses` also checks that host hover
keeps the guest's goal-line target raised and highlighted until aiming ends.
Use PlayMode category `TokenResetMovement` for the focused goal, halftime and
shootout occupancy cases in online and offline Room.
`GuestAcceptsEachPenaltyTossCountdownPublication` checks the encoded
countdown updates advance their publication sequence without changing the roll decision.

For raised CanShootTo highlights, use PlayMode category `OnlineRaisedGoalTargets`
in `Assets/Tests/PlayMode/Features/OnlineRaisedGoalTargets/`. It checks the
guest's highlight and elevation before, during and after host hover across shot
aiming, headers, goal-mouth movement and the committed shootout marker.
Filter `PeerReceivesAndClearsOrangeHoverBeforeTargetCommit` to check the transient
orange hover shared by the two managers.

For simultaneous player names and local preview cards in the authored Room,
run `BothNamesAppearWhileOnlyLocalHoverUpdatesThePreview` in
`Assets/Tests/PlayMode/Features/OnlineTeamPointers/`. Both roles receive the
peer hover and keep their own preview selection.

For hand pointers across Online Game Setup, Draft, and Room, use EditMode
fixture `OnlineHandPointerEditorTests` under
`Assets/Editor/FeatureTests/OnlineHandPointers/`. Follow its
[verification checklist](../../Assets/Editor/FeatureTests/OnlineHandPointers/Verification.md)
for paired packaged checks.

For Room coin toss/half transitions, use EditMode `OnlineRoomCoinTossEditorTests`
(13 cases) and PlayMode `OnlineRoomCoinTossPlayModeTests` (24 cases), category
`OnlineRoomCoinToss`, under the same-named Editor/PlayMode feature folders.
The PlayMode fixture separates 16 real toss transitions, 2 held ties, 4 ordinary
half swaps and 2 legacy/input-hold guards. Iterate by explicit method filter.
The filter `RoomCoinTossEditorTests` also matches the online fixture; inspect
per-case class names when counting legacy-only results.

For online shootouts, run EditMode fixture `OnlineShootoutEditorTests` (19 cases)
and PlayMode fixture `OnlineShootoutPlayModeTests` (32 cases), category
`OnlineShootout`. Use the fixture in `Assets/Tests/PlayMode/Features/OnlineShootout/`
to run ordering (8), paused substitution reconciliation (4), first-kick
outcomes (16), or regulation and sudden-death completion (4). Ten cases
round-trip captured host snapshots through the network format into a fresh
authored Online Room. The other cases exercise the host through the relevant
order or kick behavior. Use focused method filters serially and retain native
XML and per-case progress.

For penalty walk-ups and dice panel framing, use PlayMode fixture
`PenaltyShootoutCinematographyPlayModeTests` in
`Assets/Tests/PlayMode/Features/PenaltyShootoutCinematography/`. It covers
the halfway lineup, both managers confirming, and the locked kick view and
docked roll panel for both goals on the host and guest. It also checks that
walk-ups and the winner’s celebration wait for the result panel to close. For guest contestant
cards, use `OnlineGuestShootoutPresentation` in
`Assets/Tests/PlayMode/Features/OnlineGuestShootoutPresentation/`.

For in-flight full Room snapshot continuity, run EditMode fixture
`OnlineSnapshotPoseEditorTests` (9 cases) and PlayMode fixture
`OnlineSnapshotPosePlayModeTests` (5 cases), category `OnlineSnapshotPose`.
Folders: `Assets/Editor/FeatureTests/OnlineSnapshotPose/` and
`Assets/Tests/PlayMode/Features/OnlineSnapshotPose/`. The latter uses real
movement and a fresh guest; it does not require EOS login or another machine.

For online checkpoint save and resume, run the focused EditMode fixture
`OnlineSaveResumeEditorTests` and PlayMode fixture `OnlineSaveResumePlayModeTests`,
category `OnlineSaveResume`. The native Room cases use temporary save slots and
exercise both attacking teams, a guest-owned pause and the two Ready confirmations.
The loose-ball opening and stoppage cases round-trip those checkpoints and
continue play. Offline coverage uses `LooseBallOpeningAtSettledStoppageSavesAndRestores`
in `Assets/Tests/PlayMode/Features/MovementOpeningSave/`.
See the [online save and resume plan](../Plans/OnlineSaveAndResume.md) for the
paired packaged walkthrough.

For defensive fouls followed by advantage, filter
`DefensiveFoulRepositionKeepsUnusedAttackerAvailableInTwoForTwo` in
`Assets/Tests/PlayMode/Features/OnlineGroundDuels/`. The cases use both directions
and cover a first injury and no injury.

The paired feedback regressions compiled in Unity 6000.5.3f1 with zero errors.
Native XML and progress for the focused runs are under
`TestResults/GameplayRegression/Runs/`.

| Focused coverage | Passed | Run directory |
| --- | ---: | --- |
| Online checkpoint EditMode | 23 | `20261125T195133511Z` |
| Defensive foul and 2-for-2 | 4 | `20261125T195150060Z` |
| Online loose-ball and stoppage saves | 4 | `20261125T214324800Z` |
| Offline movement-opening saves | 9 | `20261125T214704490Z` |
| Resumed Full Time history | 1 | `20261125T214725171Z` |
| Raised goal-line targets and orange hover | 15 | `20261125T214820810Z` |
| Team pointers and names | 8 | `20261125T215036306Z` |
| Full Time hover suppression | 2 | `20261125T215133155Z` |

For required online goalkeeper decisions, use PlayMode fixture
`OnlineRequiredKeeperPlayModeTests` (category `OnlineRequiredKeeper`, 33 cases)
in `Assets/Tests/PlayMode/Features/OnlineRequiredKeeper/`. Its three methods are
independently selectable. The existing pause/substitution features are
`OnlineRoomMenuPlayModeTests` and `OnlineSubstitutionsPlayModeTests` in their
same-named feature folders. Save dirty loaded scenes and wait for compilation
before starting each focused run. Native results remain under
`TestResults/GameplayRegression/Runs/`. Paired Mac acceptance is deferred.

Shots use PlayMode category `OnlineShots`: 30 passed, zero failed/skipped,
compilation separately clean. Fixtures are `OnlineHeaderShotPlayModeTests` (16)
and `OnlineGroundShotPlayModeTests` (14).
Exact native XML and initial failures are recorded in
`Assets/Editor/FeatureTests/OnlineShots/Verification.md`; native tests live under
`Assets/Tests/PlayMode/Features/OnlineShots/`. Includes targeting, snapshot defender
movement, held saves, rebound and preview interruption. The later
`OnlineShotBlockPlayModeTests` extension has 10 focused passes, bringing the
feature to 40 distinct passing outcomes across scoped runs. No complete suites
ran. General keeper moves/goals/restarts remain pending.

The currently installed Pipeline's `testName` filter compares literal substrings;
it does not interpret regex. A method name selects all its parameter cases. For
one failed case, use its native XML FullName and preserve embedded quotes when
passing it through Windows PowerShell (for example `\"tie\"`). A zero-test result
is not validation. Keep runs serial and inspect the native counts.

Loose balls use PlayMode category `OnlineLooseBall`: 18 distinct cases passed,
zero failed/skipped, compilation separately clean. Test/checklist/XML locations:
`Assets/Tests/PlayMode/Features/OnlineLooseBall/` and
`Assets/Editor/FeatureTests/OnlineLooseBall/`. Covers actual tied headers and keeper
spills through direction/distance/recovery, automatic deadlines, holds and
cancelled/replaced result continuations. Broader shot/keeper/restart paths remain.

Goalkeeper distribution uses PlayMode category `OnlineKeeperDistribution`:
14 distinct cases passed, zero failed/skipped, compilation separately clean.
Tests/checklist/XML are under `Assets/Tests/PlayMode/Features/OnlineKeeperDistribution/`
and `Assets/Editor/FeatureTests/OnlineKeeperDistribution/`. Covers real catches
through owned quick throws and Final Third drop/kick targeting, both teams and
directions, holds and invalidated choices.

Online headers use category `OnlineHeaders`: 10 EditMode and 40 PlayMode passed,
zero failed/skipped, compilation separately clean. Select only this category in
the corresponding tabs. Tests/checklist and retained XML paths are under
`Assets/Editor/FeatureTests/OnlineHeaders/` and
`Assets/Tests/PlayMode/Features/OnlineHeaders/`. Includes actual high-pass-to-header
contests, typed nominations/rolls/collection, keeper back-passes, landing
interceptions, result holds/cancellation and v7 guest observations. Headed goals
and loose-ball ties remain subsequent.

Online high passes use PlayMode category `OnlineHighPass`: 21 passed, zero
failed/skipped, compilation separately clean. Tests live under
`Assets/Tests/PlayMode/Features/OnlineHighPass/`; implementation/verification
checklist and exact XML are in `Assets/Editor/FeatureTests/OnlineHighPass/`.
The affected manual exchange (7) and offline box sequence (1) also passed.

Online automatic deadline admission uses PlayMode category `OnlineAutomaticRoll`
under `Assets/Tests/PlayMode/Features/OnlineAutomaticRoll/`: 4 passed, zero
failed/skipped, compilation separately clean. The Editor feature folder records
the reproduced race, actual native XML and affected long/pause/offline cases.

Online Final Third uses PlayMode category `OnlineFinalThird` under
`Assets/Tests/PlayMode/Features/OnlineFinalThird/`: 6 passed, zero failed/skipped,
compilation separately clean. See `Assets/Editor/FeatureTests/OnlineFinalThird/`
for the race reproduction, native XML and unexecuted special restart branches.

Basic online movement uses category `OnlineMovement`: 6 EditMode and 7 PlayMode
passed, zero failed/skipped, compilation separately clean. Tests are under
`Assets/Editor/FeatureTests/OnlineMovement/` and
`Assets/Tests/PlayMode/Features/OnlineMovement/`. See the Editor folder checklist
for native XML, affected checks and remaining Final Third/interaction coverage.

Typed online long passes use PlayMode category `OnlineLongPass` under
`Assets/Tests/PlayMode/Features/OnlineLongPass/`: 16 passed, zero failed/skipped,
compilation separately clean. Fixtures cover isolated real rules, authored
semantic controls and actual Room managers. See
`Assets/Editor/FeatureTests/OnlineLongPass/Verification.md` for native XML and
remaining movement/aerial/shot/restart integration.

Online result continuation uses PlayMode category `OnlineResultHold` /
`OnlineResultHoldPlayModeTests` under
`Assets/Tests/PlayMode/Features/OnlineResultHold/`: 6 passed, zero failed/skipped.
Affected shared-pause 13 and offline DuelManualReview 4 also passed; compilation
separately clean. See `Assets/Editor/FeatureTests/OnlineResultHold/Verification.md`.

Authoritative dice observations use focused EditMode category `OnlineRollResults`
/ fixture `OnlineRollResultsEditorTests` in
`Assets/Editor/FeatureTests/OnlineRollResults/`. This covers real authority rolls,
no guest RNG, detached bounded history, run isolation and atomic replica rejection.
See that folder for actual results; this is separate from paired acceptance.

Room online startup uses category `OnlineRoomStartup`: EditMode fixture
`OnlineRoomStartupEditorTests` in `Assets/Editor/FeatureTests/OnlineRoomStartup/`
(2 passed) and PlayMode fixture `OnlineRoomStartupPlayModeTests` in
`Assets/Tests/PlayMode/Features/OnlineRoomStartup/` (1 passed).
The owned real Room action uses category `OnlineRoomAction`: EditMode
`OnlineRoomPublicationEditorTests` in `Assets/Editor/FeatureTests/OnlineRoomAction/`
(6 passed), PlayMode `OnlineRoomActionPlayModeTests` in
`Assets/Tests/PlayMode/Features/OnlineRoomAction/` (6 passed).
All have zero failed/skipped tests; compilation separately clean. Native XML,
fixture boundaries and external acceptance are in those Verification.md files.
Do not count these as a full regression suite or paired online Room acceptance.
Broader user-run checks: `Assets/Tests/PlayMode/LegacyGroundPassPlayModeTests.cs`
(`LegacyGroundPassPlayModeTests`) for offline passes;
`Assets/Editor/RoomSaveBrowserEditorTests.cs` (`RoomSaveBrowserEditorTests`) for
offline save browsing; and `Assets/Tests/PlayMode/Features/DecisionTiming/`
(`DecisionTimingPlayModeTests.FileTimingRestore`) for offline timing persistence.
Run only affected cases if failures
are reported; no broad suites were started by these online batches.

Manual prepared-board controls and recovery exchange use explicit PlayMode
category/fixture `OnlineManualControls` / `OnlineManualControlsPlayModeTests`
under `Assets/Tests/PlayMode/Features/OnlineManualControls/`. Final scope: 7
passed, zero failed/skipped, compilation separately clean. Three cases cover
authored button/input behavior; four run real host/guest exchange iterators
through encoded interrupted fake transport. See
`Assets/Editor/FeatureTests/OnlineManualControls/Verification.md` for native XML,
paired local evidence and unexecuted EOS/Room acceptance.

Online recovery infrastructure uses explicit category `OnlineRecovery`:
`Assets/Editor/FeatureTests/OnlineRecovery/OnlineRecoveryEditorTests.cs` and
`Assets/Tests/PlayMode/Features/OnlineRecovery/OnlineRecoveryPlayModeTests.cs`.
Focused results: 8 EditMode + 8 PlayMode passed, zero failures/skips;
compilation separately clean. See the Editor folder's Verification.md for XML
and remaining transport integration. These are injected-clock authority tests,
not a standalone reconnect or Room acceptance claim.

Prepared online shared pause uses category `OnlineSharedPause`: EditMode
`OnlineSharedPauseEditorTests` under `Assets/Editor/FeatureTests/OnlineSharedPause/`
and PlayMode `OnlineSharedPausePlayModeTests` /
`OnlineSharedPausePresentationPlayModeTests` under
`Assets/Tests/PlayMode/Features/OnlineSharedPause/`. Focused results: 11 EditMode
+ 13 PlayMode passed, zero failed/skipped; compilation separately clean.
See the Editor feature folder's Verification.md for native XML and the v2
packaged/paired pause proof checklist. No broad suites ran.
The paired Windows-host/Mac-guest pause proof also passed, with matching state
digests, sharedPauseRevision=2 and one authority roll; see that verification
file for both retained application report paths. This is separate from the
11 EditMode + 13 PlayMode framework counts.

EOS gameplay command/state and authored replica proof uses explicit category
`OnlineGroundPassNetwork`: EditMode fixture `OnlineGroundPassWireEditorTests`
under `Assets/Editor/FeatureTests/OnlineGroundPassNetwork/` and PlayMode fixture
`OnlineGroundPassNetworkPlayModeTests` under
`Assets/Tests/PlayMode/Features/OnlineGroundPassNetwork/`. Focused results:
13 EditMode + 2 PlayMode passed, zero failed/skipped; compilation separately
clean. Windows/Mac packaged checks and the separate-network paired gameplay
run passed with matching final-state digests and one host-only roll; commands and limits are in
`Documentation/Setup/OnlineGroundPassNetwork.md`. These probes are automated
prepared-board checks, not full M1 or an interactive Room match.

The first isolated online gameplay authority slice uses category
`OnlineGroundPass`: EditMode fixture `OnlineGroundPassBoundaryEditorTests` under
`Assets/Editor/FeatureTests/OnlineGroundPass/` and PlayMode fixture
`OnlineGroundPassPlayModeTests` under `Assets/Tests/PlayMode/Features/OnlineGroundPass/`.
Final focused scope: 1 EditMode + 14 PlayMode passed, zero failed/skipped;
compilation separately clean. See the Editor feature folder's `Verification.md`
for native XML, coverage and unexecuted affected checks. This gateway is not
wired into Room or EOS; guest replication and complete M1 remain pending.

Standalone EOS packaging uses the dedicated authored scene
`Assets/Scenes/EOSStandaloneProof.unity` and instructions in
`Documentation/Setup/EOSStandaloneProof.md`. Argument validation uses only
EditMode category `EOSStandaloneProof`, fixture `EOSStandaloneProofEditorTests`
under `Assets/Editor/FeatureTests/EOSStandaloneProof/` (9/9 passed).
Standalone application reports are JSON with local Player.log, separate from
native Unity Test Framework XML. Windows/Mac builds, logins and paired standalone
relay packets passed on user-reported separate networks. No gameplay suites are needed for
this isolated probe. See that feature folder's `Verification.md` for evidence.

Online multiplayer's initial protocol foundation uses `OnlineMatchProtocolEditorTests`
(EditMode category `OnlineMatchProtocol`) under
`Assets/Editor/FeatureTests/OnlineMatch/`. Run only that explicit fixture for its
isolated account/team, compatibility, revision and retry checks. Current evidence:
27 passed, zero failed/skipped; compilation separately clean. See its
`Verification.md` for native XML and unexecuted networking/gameplay coverage.
This code is not wired into Room, and does not yet prove internet connectivity.

Live EOS probes live under `Assets/Editor/FeatureTests/OnlineEOSConnectivity/`.
They require the ignored local EOS configuration. The shared EOSProbeSession
helper supports sequential probes in one Editor process, keeping the native
SDK initialized and releasing each platform handle after use.
Create the one-use `Temp/OnlineEOSConnectivity.run` marker before running only
`EOSConnectLoginEditorTests.DeviceIdentityCanLogInThroughConnect` by exact EditMode
test-name filter; without the marker, routine runs skip the case. It passed 1/1
on this Mac. The separate `EOSPrivateLobbyEditorTests` case uses
`Temp/OnlineEOSLobby.run` and also passed 1/1. An Editor that ran older probes
which called SDK Shutdown needs a manual restart first. Room must be clean before
running a fixture. See `OnlineEOSConnectivity/Verification.md` for results and
native XML. These probes never start ordinary gameplay.
The two-Mac host/guest lobby join and relay packet cases passed; Windows
session reuse also passed 1/1. Windows/macOS packets remain pending. Exact
filters, one-use markers and local lobby-ID handoff are in the same
`Verification.md`. Do not run the host's five-minute wait until both Editors
are ready. Lobby joining alone does not prove P2P packet delivery.

Shooting geometry inspection is an isolated diagnostic scene at
`Assets/Scenes/ShootingPathInspection.unity`. Its focused filters are
`DiscPathGeometryEditorTests` (disc versus hex-polygon boundaries) and
`ShootingPathInspectorEditorTests` (stored/physical/difference views) under
`Assets/Editor/FeatureTests/ShootingPathInspection/` and
`ShootingPathInspectorPlayModeTests` under
`Assets/Tests/PlayMode/Features/ShootingPathInspection/` (category
`ShootingPathInspection`). The feature's `TASKS.md` records controls, isolation,
native results and the remaining manual keyboard/mouse check. These checks do
not constitute full gameplay regression validation.

Stadium goal lighting: `StadiumGoalEffectsEditorTests` (category
`StadiumGoalEffects`) under `Assets/Editor/FeatureTests/StadiumGoalEffects/`.
Latest focused scope: 14 EditMode passed, zero failed/skipped; compilation clean.
Native evidence and pending in-match visual review: feature `TASKS.md`.
This is presentation-only; gameplay suites were not run.

Jersey list height: `KitDropdownHeightPlayModeTests` (category `KitDropdownHeight`)
under `Assets/Tests/PlayMode/Features/KitDropdownHeight/`. Latest: 10 passed,
zero failed/skipped; compilation clean. Tests verify actual TMP popups for both
setup modes, home/away, goalkeeper and international list sizing. Native artifacts
and scope: `Assets/Editor/FeatureTests/KitDropdownHeight/TASKS.md`.

Menu interaction audio: run only `MenuAudioEditorTests` under
`Assets/Editor/FeatureTests/GameplayAudio/UI/` and `MenuAudioPlayModeTests` under
`Assets/Tests/PlayMode/Features/GameplayAudio/UI/` (category `MenuAudio`). Latest:
11 EditMode and 11 PlayMode passed, zero failed/skipped, including checkboxes and
pre-match dice. Match dice audio: `GameplayDiceAudioPlayModeTests` under
`Assets/Tests/PlayMode/Features/GameplayAudio/Dice/` (category `GameplayDiceAudio`),
8 passed, zero failed/skipped. Compilation separately clean. Exact artifacts and
pending listening checks are in the respective feature TASKS.md files and
`Documentation/Plans/UiAudio.md`. No whole gameplay suites were run.

For multiplayer menu audio, run `OnlineMenuAudioPlayModeTests` under
`Assets/Tests/PlayMode/Features/OnlineMenuAudio/` (category `OnlineMenuAudio`).
It exercises lobby and checkpoint navigation, online draft paging, and the
Room pause menu and Rules Viewer using their authored controls.

Recovery audio: run only `GameplayRecoveryAudioPlayModeTests` (category
`GameplayRecoveryAudio`) under `Assets/Tests/PlayMode/Features/GameplayAudio/Recovery/`.
Latest: 41 passed, zero failed/skipped; Editor compilation clean. Native artifact
and precise scope: `Assets/Editor/FeatureTests/GameplayAudio/Recovery/TASKS.md`.

Snapshot availability / international mix uses `GameplaySnapshotAudioPlayModeTests`
(category `GameplaySnapshotAudio`) under `Assets/Tests/PlayMode/Features/GameplayAudio/SnapshotAndMix/`.
Latest: 13 passed, zero failed/skipped; Editor compilation separately clean.
Native reproduction/results, exact scope and pending real-clip listening:
`Assets/Editor/FeatureTests/GameplayAudio/SnapshotAndMix/TASKS.md`.

Foul timing/card follow-up uses `GameplayFoulAudioTimingPlayModeTests` (category
`GameplayFoulAudioTiming`), under `Assets/Tests/PlayMode/Features/GameplayAudio/FoulTiming/`.
Latest focused new-fixture result: 48 passed, zero failed/skipped; Editor compilation
separately clean. Covers early tackler foul audio and actual leniency/card responses,
including normal/dangerous thresholds, nutmegs, jackpot, both teams/directions and
no duplicate after later foul stats. Affected `GameplayIncidentAudioPlayModeTests`: 74 passed, zero failed/skipped.
Final follow-up scope: 122 PlayMode passes, no whole gameplay suites.
Native evidence and reproduction history:
`Assets/Editor/FeatureTests/GameplayAudio/FoulTiming/TASKS.md`.

Confirmed-goal audio uses `GameplayGoalAudioPlayModeTests` (category
`GameplayGoalAudio`) under `Assets/Tests/PlayMode/Features/GameplayAudio/Goals/`.
Run that explicit fixture only. Latest: 16 passed, zero failed/skipped; Editor
compilation separately clean. Tests cover live normal/own-goal attribution for
both teams/directions, duplicate delivery, pause/mute, missing clips, disabled
audio and silent scorer-history restoration. Native artifacts and listening
criteria: `Assets/Editor/FeatureTests/GameplayAudio/Goals/TASKS.md`.

Other match incidents use `GameplayIncidentAudioPlayModeTests` (category
`GameplayIncidentAudio`) in `Assets/Tests/PlayMode/Features/GameplayAudio/Incidents/`.
Its 74 cases passed across the initial 72-case run and two new handball cases;
the two snapshot cases were also rerun after adding break/setup guards. Zero
failed/skipped. Dedicated task checklist, exact native paths, test scope and
pending actual-clip listening: `Assets/Editor/FeatureTests/GameplayAudio/Incidents/TASKS.md`.
The revised 70/30 mix and goals filling remaining stand gain additionally passed
the 23 EditMode and six existing ambience playback cases, without whole suites.

For the stadium mix revision, use PlayMode fixture `GameplayStadiumMixPlayModeTests`
under `Assets/Tests/PlayMode/Features/GameplayAudio/StadiumMix/`. See the
[verification checklist](../../Assets/Editor/FeatureTests/GameplayAudio/StadiumMix/Verification.md)
for test scope and packaged listening checks.

Gameplay audio uses `GameplayAudioEditorTests` under
`Assets/Editor/FeatureTests/GameplayAudio/` and
`GameplayAudioPlaybackPlayModeTests` under
`Assets/Tests/PlayMode/Features/GameplayAudio/` (category `GameplayAudio`).
Run these explicit fixture filters only; PlayMode requires async execution over
Pipeline HTTP and inspection of the completed result. Latest foundation scope:
23 EditMode and 6 PlayMode passes, zero failed/skipped; compilation separately
clean. The playback cases use owned silent clips, preserve local preferences,
and do not load live saves. They cover continuous crossfades for zero/one/two/many
clips, bounded gain, mute during a crossfade, stop/restart and fading chants while
Walla continues under event reactions. Checkbox tests cover all three categories, binding
cleanup, persistence and ignoring obsolete slider values. Native XML and pending real-asset listening/UI
acceptance are recorded in the feature TASKS.md. No full suites ran.

Restart selection feedback uses RestartSelectionFeedbackPlayModeTests, category
RestartSelectionFeedback, under Assets/Tests/PlayMode/Features/RestartSelectionFeedback/.
Method filters: ThrowSelectionTiming, PostHeaderMovementTiming, CornerTargets,
FinalThirdHover. Latest: 24 new plus 11 affected PlayMode cases passed; compilation
separately clean. Native paths/limitations are recorded in
Assets/Editor/FeatureTests/RestartSelectionFeedback/TASKS.md. No full suites ran.

Restart taker eligibility uses the EditMode fixture `RestartTakerEditorTests` in
`Assets/Editor/FeatureTests/RestartTakers/`. For the two scene-dependent
checks, run the `free_kick_keeper` and `corner_keeper` cases in
`Assets/Tests/PlayMode/LegacyRestartPreparationPlayModeTests.cs`.

Seven reported decision-timing issues use DecisionTimingReportedIssuesPlayModeTests
(category DecisionTimingReportedIssues): SnapshotConsumesOneMove, FinalThirdMotion,
TacklePanel and PenaltyKeeperImmediately. Run explicit fixture/method filters only.
Affected checks: DecisionTimingBannerEditorTests, DribblePaceChoice and
SnapshotDeclarationPanel on DecisionTimingLiveClockPlayModeTests,
TiedPenaltyPanelPlayModeTests and DecisionTimingPlayModeTests.ShootoutReview.
Latest final scope: 17 EditMode + 48 distinct PlayMode passes; compile separately
clean. Events/timing now display simultaneously; older preemption claims are historical.
See Verification.md for native XML, original missing-slot log evidence and reruns.

Latest immediate-display checks: DecisionTimingBannerEditorTests (17 EditMode)
and DecisionTimingLiveClockPlayModeTests.DribblePaceChoice (12 PlayMode). The latter
covers both directions/difficulties and inside/outside snapshot range. Countdown
threshold defaults to 0f; 0.5f restores halfway display. Latest affected focused scope
passed 17 EditMode + 44 distinct PlayMode cases; Verification.md lists native runs.

Current concurrent MP choice checks use `DecisionTimingLiveClockEditorTests`,
`DecisionTimingBannerEditorTests`, `DecisionTimingLiveClockPlayModeTests.SnapshotUsesPhase`,
`.SnapshotDeclarationPanel`, `DecisionTimingPlayModeTests.Duel` and `.FoulFollowup`.
Latest final outcomes: 38 EditMode + 45 PlayMode distinct cases passed; compile
separately clean. Choice timers now consume their owning MP concurrently. See the
first section of Verification.md for native XML and the failed-case rerun record.

Latest decision-timing revision uses explicit fixtures
`DecisionTimingLiveClockEditorTests` and `DecisionTimingLiveClockPlayModeTests`
(category `DecisionTimingLiveClock`). It verifies shared diff 1–2 preview time,
immediate diff 3 commitment, live rolls/reviews/MP motion, and MP snapshot charging.
Countdown boundary/event priority uses `DecisionTimingBannerEditorTests`. Latest
focused runs passed 33 EditMode and 136 PlayMode cases, zero failed/skipped; compilation
is separate. Verification.md lists every affected filter and retained native XML.
Older result summaries below describe earlier policies; mandatory rolls and normal
reviews now keep time running, while Enter manual holds/pause suspend timing.


Decision allowances and automatic rolls use category `DecisionTiming`. EditMode fixtures are
`DecisionTimingEditorTests` and `DecisionTimingBannerEditorTests` under
`Assets/Editor/FeatureTests/DecisionTiming/`; PlayMode uses `DecisionTimingPlayModeTests`
under `Assets/Tests/PlayMode/Features/DecisionTiming/`. Run these filters serially, following
the clean-scene/recompile checks below. Budgets apply only while the underlying game clock
can run; substitution/forced-replacement budgets are removed. Mandatory rolls still have
five-second deadlines during built-in stoppages, with gameplay pauses respected.
See `Assets/Editor/FeatureTests/DecisionTiming/Verification.md` for 192 EditMode and 35
distinct initial PlayMode passes, subsequent focused duel runs, native XML under `TestResults/GameplayRegression/Runs/`, and
broader user-run checks. Identified focused acceptance gaps are now verified; this is not a complete regression result.

The 2026-11-09 continuation adds 22 passing focused cases. Use single method filters
`DecisionTimingPlayModeTests.JumperSelection`, `.JumperContinuation`,
`.ManualHeaderResult`, `.InspectionTiming`, `.GameplayTimingRestore` and
`.GameplayRollRestore` (expand each suffix to the full fixture name). A semicolon
combination matched zero cases on this Pipeline; inspect actual counts. Verification.md
records native artifacts and remaining acceptance combinations, including Rules pause
behavior and interrupted parent/child restoration.

Follow-up filters: `DecisionTimingBannerEditorTests` (all 14 announcement kinds),
`DecisionTimingPlayModeTests.RulesTiming`, `.CpuRollTiming`, `.DuelManualReview`,
and `.JumperOverflow`; use the full fixture prefix for each method. The affected
existing Rules checks use `RulesViewerPlayModeTests.Room` (live and paused paths).
These focused runs passed 14 EditMode and 12 PlayMode cases. Rules opened beside
instructions leaves gameplay/CPU/automatic rolls active; opening through Pause
preserves that pause. Event announcements take priority over the separate timing
display. Native XML and remaining acceptance work are recorded in Verification.md.

The formerly pending filters `DecisionTimingPlayModeTests.StoppageManualReview`,
`.FileTimingRestore` and `.InterruptedTimingRestore` passed 12 focused PlayMode cases.
The latter verifies the stable-save guard and stale timing cleanup, not resumable
mid-action saves. File tests use disposable paths and restore application/prefs state.
Their native XML is retained in runs `20261109T123543740Z`, `20261109T123616744Z`
and `20261109T123647770Z`; see Verification.md for the remaining acceptance audit.

Remaining-test batch is complete: single filters `DecisionTimingPlayModeTests.TargetReopening`,
`.KeeperFollowup`, `.ShotFollowup`, `.FoulFollowup`, `.NonblockingScatter` and `.ShootoutReview`
(expand the fixture prefix) passed 42 new cases. Affected `.DuelManualReview` and
`.RealAccuracyRoll` reruns passed 8 cases. No full suites ran. The fixed nonblocking
scatter result allows travel/possession time while recovery rolls and blocking reviews
retain their holds. Verification.md records final XML paths and the completed focused audit.


Intro clock visibility uses `IntroClockVisibilityEditorTests` under
`Assets/Editor/FeatureTests/IntroClockVisibility/`. Run only that fixture for
the presentation change; its `TASKS.md` records results for hiding during intro,
restoring after completion/skip/disable, and preserving shootout clock hiding.

Match event banner presentation uses `MatchEventBannerEditorTests` under
`Assets/Editor/FeatureTests/MatchEventBanners/` and `MatchEventBannerPlayModeTests`
under `Assets/Tests/PlayMode/Features/MatchEventBanners/`. Run only these fixture
filters (PlayMode category: `MatchEventBanners`). Their `TASKS.md` records the
native results. These test the presentation queue, notifications, sprite wiring,
unscaled animation and cleanup; they do not constitute full gameplay regression
validation.

Goalkeeper pickup after movement uses `GoalkeeperPickupEditorTests` under
`Assets/Editor/FeatureTests/GoalkeeperPickup/` and `GoalkeeperPickupPlayModeTests`
under `Assets/Tests/PlayMode/Features/GoalkeeperPickup/`. Use only these explicit
filters; category `GoalkeeperPickupFollowup` selects the outside-phase, target
cleanup and catch-percentage follow-ups. The dedicated Verification.md records
execution evidence and exact broader user-run fixtures.

Long Ball Pace ordering uses only `LongBallGoalkeeperPacePlayModeTests` in
`Assets/Tests/PlayMode/Features/LongBallGoalkeeperPace/`, backed by the owned board
in `Assets/Editor/FeatureTests/LongBallGoalkeeperPace/`. See its Verification.md
for scope, retained native results and broader user-run fixtures. Serialize runs
and recompiles across sessions sharing this Editor.


Kickoff Ground Pass has fixture `KickoffGroundPassPlayModeTests` in
`Assets/Tests/PlayMode/Features/KickoffGroundPass/`. It covers opening action
availability across game modes, own-half uncapped passes at every difficulty,
normal Standard Pass limits/interceptions for opponent-half and x=0 targets,
both directions, post-goal and later-half restarts, ordinary-pass cleanup, and
old/new snapshot options. Run only this fixture for the feature. Results and
additional user-run checks are recorded in
`Assets/Editor/FeatureTests/KickoffGroundPass/Verification.md`.
For the snapshot-free Room seed exception, use the focused case filter
`SeedWithoutSnapshotPreservesOpeningChoices`; it checks P/C/L availability,
ordinary new-match restrictions, P activation and hover previews without live-save writes.

Headed back-passes use dedicated fixtures `HeadedBackPassEditorTests` under
`Assets/Editor/FeatureTests/HeadedBackPass/` and `HeadedBackPassPlayModeTests` under
`Assets/Tests/PlayMode/Features/HeadedBackPass/`. Extra-time action caps use
`ExtraTimeStoppageEditorTests` under `Assets/Editor/FeatureTests/ExtraTimeStoppage/`.
Run these explicit fixture filters for this change. Their checklists record results
and broader user-run coverage. Delayed goalkeeper pickup is implemented separately
in the GoalkeeperPickup fixtures described above; its approved scope remains in
`GoalkeeperPickupFutureSessionPrompt.md`.


The shared score floor has dedicated fixtures `AttributeScoreFloorEditorTests`
in `Assets/Editor/FeatureTests/AttributeScoreFloor/` and
`AttributeScoreFloorPlayModeTests` in
`Assets/Tests/PlayMode/Features/AttributeScoreFloor/`. They verify pre-roll
clamping, injuries (including GK skills), snapshot/save/control entry points,
probabilities, labels and jackpot/natural-one preservation. Run only these filters
for the feature; its Verification.md records native results and broader user-run
checks. Do not substitute historical approved-decision results for this batch.

Approved wiki decisions have dedicated fixtures `ApprovedRuleDecisionsEditorTests`
in `Assets/Editor/FeatureTests/ApprovedRuleDecisions/` and
`ApprovedRuleDecisionsPlayModeTests` in
`Assets/Tests/PlayMode/Features/ApprovedRuleDecisions/`. They cover HP/LB/control
jackpots, keeper header attributes/rushes, own-box card policy and mandatory foul
stoppages. Use the explicit fixture filters, not all tests. The feature's
`Verification.md` records actual native results and broader user-run coverage.
The outside-keeper nomination/zero-Heading follow-up uses PlayMode category
`OutsideKeeperHeaders`, which selects the two new cases plus related keeper
header, rush and jackpot-tie cases without unrelated foul or accuracy checks.

Possession time has focused fixtures `PossessionTimeEditorTests` in
`Assets/Editor/FeatureTests/PossessionTime/` and `PossessionTimePlayModeTests` in
`Assets/Tests/PlayMode/Features/PossessionTime/`. Regulation credits actual live
game-clock seconds to the current attacking team, switching immediately on
recovery or a restart possession change, before the next action is committed.
Each consumed stoppage action credits its starter 60 seconds, without wall-time
accumulation. Timed totals and the current action starter survive save/load;
older saves begin accumulating timed possession from zero. See the feature's
`Verification.md` for the focused execution results and durable artifacts.

Open **Window → General → Test Runner** in Unity. This is the same Unity Test
Framework suite used by the CLI/Pipeline automation; there is no separate automated
scenario runner to launch with ordinary Play.

- **EditMode** tests cover isolated rules, calculations, decisions and data/UI formatting.
- **PlayMode** tests cover gameplay input, movement, coroutines, interruption,
  presentations and continuations. Unity enters and exits Play Mode for these tests.
- Select a fixture or case and choose **Run Selected** while iterating. After a change,
  run only the feature's dedicated fixture or category filter. Create a dedicated
  feature folder with its Unity tests and a short task/verification checklist.
  Do not automatically start or wait for whole suites; those require an explicit
  user request.

At feature handoff, Codex identifies any additional affected test folders by exact
path and Test Runner fixture/category, explaining why they need verification.
The user runs these broader checks. When a complete regression check is warranted,
Codex prompts the user to press **Run All** on the appropriate EditMode and/or
PlayMode tabs, then hands over without waiting. The user reports failures for
Codex to inspect and fix. Codex does not execute broader checks unless explicitly
asked to do so.

Wait for an active run to finish before editing scripts: a domain reload can interrupt
PlayMode execution. Native cases build and clean up their own deterministic boards;
they do not use a mutable live save as their fixture.

Before starting tests, finish compilation/reload, save dirty loaded scenes through
Unity CLI `editor save_all`, and verify their dirty flags are clear. Check after reload:
editor initialization can modify Room. A pending scene-save dialog blocks test
startup and can make CLI commands time out; resolve an already-open dialog manually
with Save before continuing.

Historical discovery before Room presentation additions: **748 EditMode + 362 PlayMode = 1,110 tests**. See
[GameplayRegressionMigration.md](GameplayRegressionMigration.md) for actual completed
run counts; discovery and compilation are not test results.

The CLI/Pipeline drives Unity's same TestRunner API. The Test Runner window shows
individual tests and failures; automation additionally writes durable NUnit XML,
per-case progress and the current case under `TestResults/GameplayRegression/Runs/`.
An async CLI response saying `running` does not mean the suite passed.

Room presentation work on 2026-11-07 adds native fixtures
`RoomPresentationEditorTests` and `RoomPresentationPlayModeTests`; the discovery
count above predates these additions. Their view tests require the edit-mode export
from `RoomPresentationEditorTools.Author()`. See
[RoomPresentationImplementation.md](RoomPresentationImplementation.md) for the
actual focused results and frame captures. The user explicitly reserved the complete
EditMode/PlayMode suites for their own execution; Codex ran only the focused Room
fixtures for this change (13 EditMode and 22 PlayMode cases, including final
preview double-click and shutdown follow-ups).

The retained historical `GameTestScenarioRunner` sequence was a different system:
ordinary Play ran a serial scenario script and logged its assertions. Its replacements
are independently selectable framework tests with cleanup on failure. The migration
inventory records which originals have actually passed before retirement.

Review [MorningReview.md](MorningReview.md) for expectation drift decisions and any
unresolved rules questions. These tests currently target Unity Editor EditMode/PlayMode,
not standalone player test builds.

## Online Draft focused filters

Use category `OnlineDraftDeparture` for Arcade pool returns and the confirmation
boundary, terminal peer departure, and the Room's Pause, checkpoint and lobby-code
controls. See the [departure and Arcade checklist](../../Assets/Editor/FeatureTests/OnlineDraftDeparture/Verification.md).

Use category `OnlineDraftPolish` for Hot Seat dice cue and timing parity,
required online team names, goalkeeper dribbling, and the pre-match departure
notice. The authored pool height is checked by
`PoolRowsAndPageControlsFitBetweenTheRosters`. See the [polish checklist](../../Assets/Editor/FeatureTests/OnlineDraftPolish/Verification.md).

Use `OnlineDraftReturnEditorTests` and `OnlineDraftReturnPlayModeTests`, category
`OnlineDraftReturn`, for the Draft footer's **Back to Match Setup** action, both
manager roles, a fresh draft after reconfirmation and stale packet rejection.
See the [return-to-setup checklist](../../Assets/Editor/FeatureTests/OnlineDraftReturn/Verification.md).

Free and Arcade interactions use EditMode `OnlineDraftInteractionRulesTests`
and PlayMode `OnlineDraftInteractionsPlayModeTests`, category
`OnlineDraftInteractions`. They cover keeper/outfield roll parity, exact slot
eligibility, local controls for both managers, crossing Arcade picks and the
spectator Draft view. See the [feature checklist](../../Assets/Editor/FeatureTests/OnlineDraftInteractions/Verification.md).

Regular Draft: EditMode `OnlineDraftAuthorityEditorTests` (40) and
`OnlineDraftChannelEditorTests` (16); PlayMode `OnlineDraftScenePlayModeTests` (20).
Variants: EditMode `OnlineDraftVariantEditorTests` (38),
`OnlineDraftCatalogEditorTests` (2); PlayMode
`OnlineDraftVariantScenePlayModeTests` (10). Use explicit fixture/testName filters,
not whole suites. Each folder's Verification.md records native run evidence and
remaining boundaries. Mac/paired execution remains explicitly deferred.

Opening toss filters: `OnlineOpeningEditorTests` (20 EditMode),
`OnlineOpeningScenePlayModeTests` (4 PlayMode). Regular/variant Start assertions
now lead into opening-roll; the opening fixture verifies room-ready continuation.

Room launch: `OnlineRoomLaunchEditorTests` / category `OnlineRoomLaunch`
(36 EditMode cases) exercises real data loading, stat graph linkage and persistence
isolation without live save fixtures. Full Room runtime acceptance is separate.

Full authored online Room: `Assets/Tests/PlayMode/Features/OnlineFullRoom/`, fixture `OnlineFullRoomPlayModeTests`, category `OnlineFullRoom` (16 cases). Covers actual pitch/roster startup, real kickoff and inert guest score/time/hex projection. Broader affected offline Room/startup and gameplay checks remain selectable independently; no complete suite was run.

Online Room handoff lifecycle: `Assets/Editor/FeatureTests/OnlineRoomHandoff/`, fixture `OnlineRoomHandoffEditorTests`, category `OnlineRoomHandoff` (13 cases). Encoded full Room kickoff: fixture `OnlineFullRoomPlayModeTests`, category `OnlineRoomHandoffTransport` (four cases); full fixture contains 20. Native test results and red/green teardown evidence are retained in the feature verification checklist.

Online roster status: `Assets/Editor/FeatureTests/OnlineRosterReplication/`, fixture `OnlineRosterReplicationEditorTests` (13 EditMode cases), and `Assets/Tests/PlayMode/Features/OnlineRosterReplication/`, fixture `OnlineRosterReplicationPlayModeTests` (four PlayMode cases); category `OnlineRosterReplication`. Tests use real booking/injury/substitution/goalkeeper entries, then load the inert guest and assert roles, attributes, complete stats and direction. No complete regression suite was run.

Authored online Room menu: `Assets/Editor/FeatureTests/OnlineRoomMenu/`, fixture `OnlineRoomMenuEditorTests` (two EditMode close cases), and `Assets/Tests/PlayMode/Features/OnlineRoomMenu/`, fixture `OnlineRoomMenuPlayModeTests` (six PlayMode ownership/hold/leave cases). Category `OnlineRoomMenu`. Only four affected encoded full Room kickoff cases and 13 lifecycle cases were rerun for this UI/close batch; no complete suite was run.

Online substitutions: `Assets/Tests/PlayMode/Features/OnlineSubstitutions/`, fixture `OnlineSubstitutionsPlayModeTests`, category `OnlineSubstitutions` (18 cases). Full Room snapshot capacity: `Assets/Editor/FeatureTests/OnlineFullRoomPayload/`, fixture `OnlineFullRoomPayloadEditorTests`, category `OnlineFullRoomPayload` (15 cases). These retain failed reproducers and actual final counts in their Verification.md files. Forced keeper/emergency/shootout coverage remains separate; no complete suite was run.

Recent frontend and transport filters (focused PlayMode fixtures only):

- `Assets/Tests/PlayMode/Features/OnlineDraftDrag/`: `OnlineDraftDragPlayModeTests`, category `OnlineDraftDrag`, 68 cases for authenticated authored drag/drop, variants and stale/pending input.
- `Assets/Tests/PlayMode/Features/OnlinePublicationCadence/`: `OnlinePublicationCadencePlayModeTests`, category `OnlinePublicationCadence`, 16 cases for immediate changed decisions/holds, idle heartbeat and bounded clock refresh without stale commands.
- `Assets/Tests/PlayMode/Features/OnlineMotionSmoothing/`: `OnlineMotionSmoothingPlayModeTests`, category `OnlineMotionSmoothing`, six cases for guest pose interpolation, reliable corrections, holds and the enabled Update loop.

Each feature's `Assets/Editor/FeatureTests/<feature>/Verification.md` records
actual run artifacts, fixture corrections and affected filters. These are local
native checks, not paired internet latency or complete-suite validation. Every
new case has an individual deferred entry in OnlineMacTestManifest.json.

Online Room pitch previews: PlayMode `OnlinePublishedHighlightsPlayModeTests` (four), category `OnlinePublishedHighlights`. The fixture in `Assets/Tests/PlayMode/Features/OnlinePublishedHighlights/` checks that the host and guest omit prototype overlays while the guest can render published gameplay previews.

Authored online instructions: `Assets/Editor/FeatureTests/OnlineInstructions/` / `OnlineInstructionsEditorTests` (13 EditMode) and `Assets/Tests/PlayMode/Features/OnlineInstructions/` / `OnlineInstructionsPlayModeTests` (ten PlayMode), category `OnlineInstructions`. The authored monitor stays disabled; tests cover exact host/guest text, bounded optional observations, kickoff ownership, live pass continuation and hold recovery. Room catalog v19, wire v7.

Authority action previews use `Assets/Editor/FeatureTests/OnlineActionPreviews/` / `OnlineActionPreviewsEditorTests` (22 EditMode) and `Assets/Tests/PlayMode/Features/OnlineActionPreviews/` / `OnlineActionPreviewsPlayModeTests` (22 PlayMode), category `OnlineActionPreviews`. Use the test-name filter `OnlineActionPreviewsPlayModeTests.SharedNovice` for the six shared Novice shot, snapshot and direct free-kick preview cases. The feature Verification.md records exact runs and broader affected fixtures.

Movement Phase availability uses `Assets/Tests/PlayMode/Features/MovementAvailability/` and the test-name filter `MovementAvailabilityPlayModeTests`. The fixture checks stable moved-token entries, phase transitions, assistance levels, and manager and spectator highlight rendering.


Online off-target camera misses now publish their real ball motion through the
existing Room v20 / wire v7 pose lanes and retire stale flight/restart work on
shot reset. Twenty new native cases passed (14 full-shot, six snapshot), plus ten
focused shot/possession regressions and 13 report-tool unit tests. Every new case
has a separate deferred Mac manifest entry. All three Windows exports succeeded
at 08:32-08:33 UTC November 17; packaged Room/local, Gameplay/local and Room/EOS
login checks passed at 08:36 UTC. Builds retain the known nonfatal vswhere
post-build diagnostic; compilation has zero errors. See
Assets/Editor/FeatureTests/OnlineOffTargetCamera/Verification.md.
Next audit: lob/wide off-target continuation cancellation. Paired testing and
measured internet latency remain deferred until requested.


Off-target lob continuation is now cancellation-safe: eight new full-shot and
snapshot cases passed in both directions after reproducing four stale-flight
failures. Four focused long-pass cases and 13 report-tool checks passed. All
eight additions are individually registered for the deferred Mac run. All three
Windows exports succeeded at 10:38-10:39 UTC November 17, retaining the known
nonfatal vswhere diagnostic and zero C# compilation errors. See
Assets/Editor/FeatureTests/OnlineOffTargetLob/Verification.md. Room stays v20 /
wire v7. Next: wide-miss ball-motion cancellation. Paired testing remains deferred.


Wide off-target misses now cancel safely through GroundBallManager and Ball,
including replacement movement ownership and rejection before ownership. Twelve
new full-shot/snapshot cases passed in both directions; four strengthened
replacement reruns and ten affected ground-pass/goalkeeper box-entry cases also
passed. Compilation clean; 13 report-tool checks passed. All twelve cases have
individual deferred Mac entries. All three Windows exports succeeded at
10:57-10:58 UTC November 17 with the known nonfatal vswhere post-build diagnostic.
See Assets/Editor/FeatureTests/OnlineOffTargetWide/Verification.md. Room stays
v20 / wire v7. Full-match paired acceptance and actual internet latency remain
unmeasured and deferred until requested. Continue remaining interruption/result
presentation audit; preserve unresolved shared-settings and outfield-X rule
questions in GameplayReview.md.


Mac verification follow-up (2026-11-17): original report
verification/sons-mac-20261117T111338Z-81219 contains 1,736 native passes,
four ground-cleanup assertion failures and one skipped one-use EOS session test.
All three Mac builds and both local probes passed; packaged EOS device creation
failed without an enum in its old message. No pairing occurred: Windows slept
through the host-request window (confirmed lid/button power events).
The four fixture expectations are corrected and pass on Windows, without
changing gameplay. Tooling now supports exact --fixture / explicit --skip-native,
gates host waits on successful EOS login and expires host requests at the guest
deadline. EOS failure messages now include result enums. Seventeen tooling checks
passed. See Documentation/Testing/OnlinePairingRecovery.md for evidence and the
short retry command. Do not repeat all 127 fixtures by default; do not claim
paired success or a fixed Mac identity until the short Mac run proves it.


Paired follow-up, 2026-11-17: verification/sons-mac-20261117T141510Z-88348
passed all 14 selected native cases, all three Mac builds, EOS login and both
local checks. Both actual Windows-host/Mac-guest probes also passed over
ForceRelays with matching digests, one host roll, pause revision 2 and inactive
guest rules. The original verifier marked pairing failed because the Windows
final report (~53 KB before base64) exceeded the Windows command-line limit.
Both Windows result files were preserved locally as passed; their complete
reports have now been republished successfully and checked remotely.
The original failed Mac report remains unchanged. Explicit reconciliation is
retained in TestResults/GameplayRegression/Runs/20261117T141054275Z-WindowsVerificationHost/20261117T141510Z-88348-paired-comparison.json.
Host uploads now use a temporary UTF-8 --input file; 19 tooling tests pass,
including a >32 KB Unicode payload, create/update SHA behavior and failed-upload
cleanup. This is a tooling-only repair; Unity source/builds are unchanged.
No new Mac run is required to establish these two recovered probe passes.
Normal-game human Host/Join -> team/kit agreement -> Draft -> full Room play,
actual network interruption/recovery and measured latency remain unverified.
These paired attempts recorded recoveryGenerations=0; do not claim reconnect.

Post-match report tabs and leaderboards: use only `PostMatchReportEditorTests`
(category `PostMatchReport`) in `Assets/Editor/FeatureTests/PostMatchReport/`.
Latest revised scope: 25 EditMode passed, zero failed/skipped; compilation clean.
Full-time audio uses only `PostMatchAudioPlayModeTests` under
`Assets/Tests/PlayMode/Features/PostMatchReport/`: 2 passed, zero failed/skipped.
Pitch and hover heatmaps use `PostMatchPitchEditorTests` under
`Assets/Editor/FeatureTests/PostMatchPitch/`: 18 cases passed. Real popup opening,
selection, complete option visibility and reopening use
`PostMatchDropdownPlayModeTests` in the PostMatchReport PlayMode folder: 1 passed.
Affected existing regressions also executed: `EndGamePanelOwnershipEditorTests`
(3 passed), `PauseMusicPlayModeTests` (1 passed), and
`GameplayAudioPlaybackPlayModeTests` (7 passed). Total distinct current coverage:
46 EditMode and 11 PlayMode passed, zero failed/skipped in final runs.
Each feature TASKS.md records native
XML, rendered previews, exact scope and broader user-run checks. Gameplay rules,
recording and save schemas are unchanged; no whole gameplay suites were run.

F3 action ownership and reposition hover: select only
`F3RepositionInputPlayModeTests` (category `F3RepositionInput`) under
`Assets/Tests/PlayMode/Features/F3RepositionInput/`. Final run: 12 passed,
0 failed/skipped, native XML `TestResults/GameplayRegression/Runs/20261117T173625893Z/results.xml`.
Compilation completed separately with zero errors. The feature checklist at
`Assets/Editor/FeatureTests/F3RepositionInput/TASKS.md` records reproductions,
fixture corrections and exact broader user-run regression fixtures. No full
EditMode/PlayMode suites were executed for this fix.
At the user's request, 20 existing affected PlayMode regressions also passed:
FinalThirdHover (6), LegacyMovementRecoveryAudits (3), tackle_reposition (4),
lost_foot (6 including legacy duel presentation), and LegacyHighPassBoxSequence
(1). With the 12 new cases: 32 passed, zero failed/skipped in final runs. Exact
XML paths and the corrected high-pass fixture setup are recorded in TASKS.md.

Post-match luck: `PostMatchLuckEditorTests` (22 cases) and
`PostMatchLuckPlayModeTests` (12 cases), category `PostMatchLuck`, under the
corresponding feature folders. Final affected UI checks used the explicit
`PostMatch` name filter: 65 EditMode passed in `20261118T053028941Z/results.xml`
and 17 PlayMode passed in `20261118T053211710Z/results.xml`, under the native Runs
folder. Nine existing movement/recovery and header-save/spill PlayMode regressions
also passed. Total distinct scope: 91 passed, no failed/skipped final cases;
compilation clean. No complete suites executed. See PostMatchLuck/TASKS.md for
exact scope, model/legacy limitations and the rendered preview.

Player ratings prototype: `PostMatchRatingEditorTests` (9 cases), category
`PostMatchRatings`, in `Assets/Editor/FeatureTests/PostMatchRatings/`. Final
affected `PostMatch` filter: 74 EditMode passed in `20261118T063118596Z/results.xml`
and 17 PlayMode passed in `20261118T063325939Z/results.xml`. With the nine existing
gameplay regressions already recorded for luck, distinct completed scope is
100 passed, zero failed/skipped in final runs. No complete suites executed.
The prototype has no gameplay/statistics/save mutations; calibration and manual
acceptance remain separate. See its TASKS.md for the formula, limitations,
retained XML and three rendered previews.

Halftime kickoff state: select `HalftimeKickoffStatePlayModeTests` in
`Assets/Tests/PlayMode/Features/HalftimeKickoffState/`. The case queues a
fast-clock Inspector edit during the halftime reset and applies it after kickoff
setup opens, then drives both confirmations and taker selection through game
input. See the [feature checklist](../../Assets/Editor/FeatureTests/HalftimeKickoffState/TASKS.md)
for native results and related fixtures.

## Campaign chance simulation

Run the EditMode fixture `CampaignChanceSimulationTests` in
`Assets/Editor/FeatureTests/CampaignChanceSimulation/` for the ten regulation
chances, attribution, fouls, substitutions, and persisted player availability.
The [feature checklist](../../Assets/Editor/FeatureTests/CampaignChanceSimulation/Verification.md)
covers the Campaign Hub match report and roster indicators.

For appearance sorting, consecutive selection, league byes and D12 availability,
run `CampaignPlayerAvailabilityTests` in
`Assets/Editor/FeatureTests/CampaignPlayerAvailability/`.
The PlayMode case `CampaignMatchDayPlayModeTests.HumanFixtureReturnsFromRoomWithTheCompletedMatchday`
also exercises the authored Schedule report and roster/formation columns.

For the simulated starting-XI planner, run `CampaignRotationTests` in
`Assets/Editor/FeatureTests/CampaignRotation/`. The fixture covers an eight-match
rotation, formation role fit, league and cup priorities, and goalkeeper availability.

For the click-open fixture detail and cumulative yellow suspensions, run
`CampaignFixtureDetailTests` in `Assets/Editor/FeatureTests/CampaignFixtureDetail/`.
The Room-to-Hub PlayMode case also checks squad history in both campaign save files
and returning from the report to Schedule.

## Campaign match resume

Use the PlayMode fixture `CampaignMatchResumePlayModeTests` to verify campaign
match saves and restores, the two hub confirmations, and recovery from an
earlier manual campaign checkpoint after restarting or simulating. The focused
[verification checklist](../../Assets/Editor/FeatureTests/CampaignMatchResume/Verification.md)
covers the packaged-game handoff.

## Campaign prematch

Run `CampaignPrematchEditorTests` in EditMode for kit selection,
`CampaignCoinTossEditorTests` for roll ownership and CPU direction choices, and
`CampaignPrematchPlayModeTests` in PlayMode for the authored lineup panel, an
eligible starter swap, the coin toss, Room launch, checkpoint resume and
start-over, and the pause settings locks. See the
[verification checklist](../../Assets/Editor/FeatureTests/CampaignPrematch/Verification.md)
for recorded results and packaged checks.

## Campaign prematch and formation availability

Run `CampaignPrematchAvailabilityPlayModeTests` for the authored attribute
headings, dimmed unavailable players, and the tired marker in both squad views.
The test launches the fixture and checks which players Room spawns.
See the [verification checklist](../../Assets/Editor/FeatureTests/CampaignPrematchAvailability/Verification.md).

## Campaign locked fixture settings

Run `CampaignLockedFixtureKitTests` in EditMode for the Liverpool and Arsenal
fixture and its contrasting fallback. Run `CampaignLockedFixtureSettingsPlayModeTests`
to verify that the fixture tie-breaker stays locked in Room before and after resume.
See the [verification checklist](../../Assets/Editor/FeatureTests/CampaignLockedFixtureKits/Verification.md).

## Campaign Room lineups

Run `CampaignRoomLineupsEditorTests` for the legacy jersey and role defaults.
Run `CampaignRoomLineupsPlayModeTests` to launch a Season fixture with No. 12
in goal and No. 14 in an outfield slot, verify the formation reset and
MatchStats columns, then resume the saved fixture through Campaign.
See the [verification checklist](../../Assets/Editor/FeatureTests/CampaignRoomLineups/Verification.md).

## Campaign season restart

Run the PlayMode fixture `CampaignSeasonRestartPlayModeTests` for the final
matchday boundary, shared confirmation overlay, and both restart paths in each
drafted format. The World Cup case checks the completed campaign screen. The
[verification checklist](../../Assets/Editor/FeatureTests/CampaignSeasonRestart/Verification.md)
covers roster continuity, draft cancellation, and separate campaign saves.

## Unchallenged headed shots

Run `UnchallengedHeaderShotPlayModeTests` to check the goal-target preview,
one- and two-attacker shots, the nomination limit, headed passes and ball
control in both attacking directions, including scorer attribution when a failed
control scatters directly into either goal. Run the EditMode category
`UnchallengedHeaderShotCompatibility` to verify that an existing online
checkpoint loads after the rules version bump.

## Defensive headers at goal

Run `DefensiveHeaderShotPlayModeTests` for the post-duel shot or pass choice,
winning score, keeper participation, miss and catch continuations, plus online
decision ownership in both attacking directions. Run the EditMode category
`DefensiveHeaderShotCompatibility` for rules-v22 checkpoint compatibility.

## Outside-box goalkeeper interceptions

Run `OutsideBoxKeeperWallEditorTests` in EditMode for the saving wall at both
defending ends and across the box boundary. Run
`OutsideBoxKeeperInterceptionPlayModeTests` in PlayMode to verify the roll panel,
Tackling 0 thresholds, First-Time Pass path and destination outcomes, and
Quick Throw landing rules in both directions.

## Goalkeeper trajectory wall

Run `GoalkeeperTrajectoryWallEditorTests` and `LegacyGoalkeeperWallEditorTests`
in EditMode for wall contact priority and ordering. Run
`GoalkeeperTrajectoryWallPlayModeTests` in PlayMode for saves from outside the
box, pass wall pushes, failed rolls, the zone-of-influence fallback, and the
outside-only shot decision. Run `OutsideBoxKeeperInterceptionPlayModeTests` for
the FTP destination exception, ordinary interception, and Quick Throw
regressions.

## Unattended CPU matches

- `CpuMatchPlayer` (PlayMode category): clock and timing of the match player, seconds.
- `RestartStalls` and `PenaltyTakerOnSpot` (PlayMode categories): restarts that froze, seconds.
- `QuickManager`, `HighPassSwitch`, `ThrowInZone`, `UnreachedHighPass` (EditMode categories) and fixture `CpuLeagueTests`.
- Whole matches run only when selected by name in `CpuMatchPlayerPlayModeTests`: `QuickShortMatch` takes about 90 seconds,
  `QuickFullMatch` about 5 minutes, `HumanPacedMatch` (2 x 45 minutes with thinking time on the clock) about 1 minute, `ShortMatch` and `FullMatch` use the normal planner and take longer.
- `League(5|60|480)` plays a league for that many minutes. `bash Documentation/Setup/RunCpuLeagueMac.sh` starts it, with the
  open Editor or the built game, and opens the report: the table, every match, what froze and replays.

Checklists: `CpuMatchPlayer`, `QuickManager`, `CpuLeague`, `ThrowInZone`, `HighPassSwitch`, `UnreachedHighPass` `CpuKeeperDive`,
`RestartStalls` and `PenaltyTakerOnSpot` in
`Assets/Editor/FeatureTests/`.
