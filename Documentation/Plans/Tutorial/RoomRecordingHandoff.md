# Tutorial Room recording handoff

## Start here — author review (3D)

Fill in **Coaching text** in [RoomActions.csv](RoomActions.csv) before runtime implementation. Keep Event ID unchanged. Any regeneration must merge authored text by ID and flag missing IDs for review. The sheet has 191 inputs, with 91 Home actions and 100 separate Away Next presses. Token coordinates describe the clicked player's position. Following evidence IDs refer to recorded outcomes before the next input. Blank evidence cells can occur for selections and decisions.

### Recording checks

- Checked all 763 sequence numbers. Checkpoint prefixes through 3, 110 and 196 match apart from timestamps. All 32 names match Start by side and shirt. All 28 outfield picks match the local Draft asset after both swaps. Recheck the asset before playback because it has local edits.
- Replayed token positions from snapshot 1 through 711 against every intervening snapshot and token click. Included all 17 setup moves. Hot Seat resolves neutral Enter 91 as Home, then 92 as Away.
- Excluded pause 2, camera keys 5, 113 and 198, and empty clicks 402 and 680 while waiting for token selection. Kept 221, 222 and 223 as selection, switch and confirmation. No unresolved input assignments.
- Checked all 15 forced faces against the chords and R prompts. Verified separate Away steps 693 and 695, target 700, rolls 702 and 706, and goal 712. No restart inputs. CSV round-trip passed with commas, accents, quotes and multiline coaching in memory. Runtime playback and celebration remain untested.

### Selected recording

- Keep the original local file intact at `~/Library/Application Support/DefaultCompany/CA from Chatgpt/SavedGames/__TutorialRecording/20261222-185218-8477a3cba694462e829e398acdb6d6da/Final-GoalScored.json`. Use the same folder's `Start.json`. Keep raw recordings and personal paths out of the shipped script.
- The attempted GoalScored checkpoint stayed queued. The final export was recovered directly from session `37aae1535b9d4ee3af0e262f6a2e6251`, started `2026-12-22T19:34:45.922012Z`. Its 763 ordered events include 15 dice rolls. The inherited prefix ends at 196 from `Checkpoint-AwayMove.json`, via `Checkpoint-PreKickoff and Pass_2.json` (110) and `Checkpoint-PreKick Off and Pass.json` (3). Never append those events again.
- The recorded squads and outcomes supersede earlier outline names. Match the finalized tutorial Draft by side and shirt and verify the names before playback. Home 11 Soares scores at 11′ for 1–0. The export includes a subsequent restart, so its final board is later than the intended ending.

### 3D — prepare the author's spreadsheet

Maintain `Documentation/Plans/Tutorial/RoomActions.csv` in UTF-8, in play order, with these leading columns. Use standard CSV quoting so commas, quotes, line breaks and accented names survive spreadsheet editing.

| Column | Filled by | Meaning |
|---|---|---|
| Event ID | Agent | Original recording sequenceNumber of the input. Preserve IDs and gaps when filtering. |
| Event description | Agent | Plain-language action with the player, purpose and target where applicable. |
| Keypress | Agent | Required key and modifiers for a key action. Keep the recorded roll shortcut traceable separately from the learner's normal roll control. |
| Token | Agent | Clicked token by side, shirt and name. Distinguish token clicks from clicks on a hex. |
| X | Agent | Signed target hex x coordinate for a click. |
| Z | Agent | Signed target hex z coordinate for a click. |
| Acting team | Agent | Home or Away, determined from the acting player or decision, even when defending. |
| Required input | Agent | Exact Home click or keypress, or Next for Away. Retain the underlying Away command in the preceding fields. |
| Coaching text | Author | Leave blank for the author on every row. Display this text in the dedicated Room panel. |

Append technical columns as needed for input type, original key chord, dice event ID, context, actor, resolved face, jackpot, expected state and completion evidence. Leave irrelevant fields empty. Preserve zero coordinates. Keep coaching attached to stable event IDs across edits and regeneration. Never overwrite the author's text.

1. Reconstruct the initial formation and accepted steps from the selected history. Include each required selection, target, confirmation, decision and roll separately. Exclude incidental camera, pause, invalid and duplicate inputs. Treat automatic outcomes, movement frames and telemetry as evidence for the corresponding step. Review dispatched clicks even when consumed is false. Use subsequent moves, instructions and outcomes to resolve them.
2. Check the sequence against the board, both squads and all 15 dice outcomes. Distinguish genuine repeated confirmations from noise. Flag ambiguities with their source IDs instead of guessing. For forced rolls keep the captured chord and result, and identify the normal player-facing equivalent for review.
3. Spot-check the finish. Away selects Hrstkova (#2) at event 693 and moves to (13, 3) at 695. These need **two separate Next presses**. Home clicks (19, 2) at 700, then rolls at 702 (result 6 at 703). Away rolls at 706 (result 2 at 707). Goal event 712 is the terminal gameplay outcome.
4. Deliver the populated CSV and any review questions. The author fills in Coaching text. Update this handoff with the CSV location, validation results and unresolved rows. Leave runtime work for the subsequent implementation phase.

### 3E–3F — guided Room after author review

- Use the regular Hot Seat Room and the actual settled Draft rosters. Author a separate, inspectable Room coaching panel in the scene or prefab. Keep the normal gameplay UI and designer-owned stats layout intact. Read the current row's coaching text before **every** action on either side.
- **Home** waits for exactly the recorded token, hex (x, z) or required keypress. Highlight that target. Reject unrelated clicks, keys, shortcuts and UI actions before gameplay handles them. No Next bypass. Keep deliberate pause and exit available.
- **Away** waits for the learner to click Next. One press executes exactly one recorded Away input through normal gameplay. Block other gameplay input and prevent double presses or held input from advancing another row. Show the next coaching box even on consecutive Away actions.
- Wait for actual gameplay acceptance and completion before advancing. Preserve dice presentation, animations, possession changes and deterministic outcomes. If the board diverges, stop at the affected event and report the mismatch.

### 3G — celebration, completion and checks

Event 712 starts the ending. Stop requesting player actions and let scoring, ball movement, score updates and the **entire normal celebration** finish. Use the celebration completion signal, not a fixed delay. Intercept the transition before post-goal pre-kickoff setup. No restart positioning, kickoff confirmation, second kickoff or restart pass. Then show tutorial completion and return to Main Menu. Preserve the opening kickoff.

Verify both input gates, consecutive Away steps, CSV text round-tripping, recorded dice and the 1–0 finish. Confirm the celebration plays once in full, the restart never begins, and exit or retry clears tutorial state without affecting ordinary Hot Seat matches.

## Recording tools and prior verification

3A implemented on feature/tutorial-recording, dependent on PR #117. 3B focused verification passed on 2026-12-22. Unity compilation clean. Native PlayMode results under TestResults/GameplayRegression/Runs/ (local only), 2 passed, 0 failed, 0 skipped on final runs.

- 20261222T182139680Z/results.xml — TutorialRecordingPlayModeTests verified a forced stoppage roll through keyboard dispatch, selection, checkpoint restore, new session, hex move, discarded branch exclusion, resolved dice and final token position.
- 20261222T182215498Z/results.xml — TutorialDraftPlayModeTests.SevenRoundsAndTwoSwapsReachRoom verified the finalized drafted outfield players on both sides, Hot Seat, human Away, kickoff and direction through Room loading.

The draft scenario had uncommitted designer edits during recording. Verify against the captured squads. Packaged version 0.15.32 pending verification assuming #117 ships first.

## Recording in the Unity Editor

1. Enter Play Mode at MainMenu. Choose **Tools → Tutorial Recording → Capture Next Tutorial Draft** during Play Mode. Complete Tutorial Draft once, including swaps and the Left to Right choice. Both sides are human. Ordinary tutorial starts without this command remain temporary.
2. Each capture creates a unique folder under `Application.persistentDataPath/SavedGames/__TutorialRecording/`. Keep its Start.json and PlaySessions directory together. Re-capture after changing the draft. The local scenario may differ from the outline. Check shirts and names before planning coaching.
3. Play both teams. For prompts supporting roll overrides, use Ctrl+Shift+1 through 6 or Ctrl+Shift+8 for jackpot. Record a short trial first. Check the Console after each recording command.
4. Choose **Save Checkpoint** from the same Tools menu. Leave the utility window open beside the Game view. Enter a plain name such as PreKick Off and Pass. The preview adds Checkpoint- and .json automatically. Click **Save checkpoint**, check **Last saved** and return focus to Game. Continue playing and click again to create a numbered copy without overwriting earlier checkpoints. Use **Show last saved file** to locate it. Avoid the normal Room Save and Save As during recording.

   If an action is active, **Queue at next resumable position** waits for the next eligible board state. This saves the later position, not the moment you clicked. Keep playing with the window open until the saved filename changes. Closing the window, stopping play or leaving the recording cancels the request. You can also cancel it explicitly. Save before committing a move or duel if you need that exact starting position.
5. Return to MainMenu in Play Mode and choose **Open Start or Checkpoint**. Select Start.json to restart or a Checkpoint-*.json to branch. No Intro or Draft required. Each opens a separate run. Keep earlier checkpoints.
6. After the last action settles, before leaving Room, choose **Finish Recording**. Click **Export recording** in the Final export tab. The window adds Final- automatically. This exports evidence even outside resumable states. It cannot be loaded as a checkpoint. Share the chosen file path with the next session. Take a new export after any corrections.

## Reading a take

For a live match first identify the active path through ApplicationManager.Instance.GetLastSavedFilePath() via Unity CLI. For a finished take read the chosen Final file, its Start and the chain of sourceSavePath checkpoints. Match playSessionId, playSessionStartedUtc and inheritedEventSequence. The final events already include inherited history. Never concatenate all siblings or append the parent history again. Use the matching run's live events index and JSONL only for diagnostics. Review input consumption, result.outcome, actorTokenKey, targetHex, choices, instruction changes, dice context and resolved roll, movement paths and finalBoard. Consumed inputs can still be rejected. Check each outcome before converting it to a lesson step. Report any missing UI choices or ambiguous transitions before scripting.

## Repeat-save follow-up

Unity compiled cleanly. TutorialRecordingPlayModeTests passed 2/2 with zero failures or skips in TestResults/GameplayRegression/Runs/20261222T193258610Z/results.xml. QueueThenSaveAgainInSameRun verifies deferral through a blocked roll, a single save when eligible, a second same-name checkpoint after input, unchanged earlier contents and successful resume. The utility window itself still needs an author smoke test.
