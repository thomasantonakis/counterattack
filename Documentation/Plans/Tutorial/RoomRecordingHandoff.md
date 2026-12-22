# Tutorial Room recording handoff

## Scope and decisions

3A prepares a two-human Hot Seat Room from the actual finalized tutorial Draft panels and opening setup. Keep an immutable start outside ordinary saves. Allow fresh attempts without Intro or Draft, named checkpoints, retries and a final take.
3B checks capture and reconstruction before the author spends time on a full match. Preserve the successful prefix once and exclude abandoned branches. Verify the starting squads, opening, accepted inputs, targets, dice and resulting board.

## Later sessions

3C is the author's recording. Follow [the match outline](03-Room.md), saving before difficult decisions. Identify the chosen final take explicitly.
3D converts its ordered events into editable steps. Ignore incidental inputs, match dice by context and actor, and verify state transitions against checkpoints. Flag ambiguous inputs for review.
3E requires a coaching panel BEFORE EVERY Away action. Each Next authorizes exactly one action, even for consecutive Away actions. Wait for gameplay to settle and show the next panel. Never advance on a timer.
3F gates Home clicks, keys and UI to the instructed action, highlights the target and preserves pause and exit. Use authored scene or prefab panels. Both sides use real gameplay, animations and recorded dice.
3G verifies the complete lesson, restart and cleanup. Recording mode itself must allow the author to play both teams freely.

## Status

3A implemented on feature/tutorial-recording, dependent on PR #117. 3B focused verification passed on 2026-12-22. Unity compilation clean. Native PlayMode results under TestResults/GameplayRegression/Runs/ (local only), 2 passed, 0 failed, 0 skipped on final runs.

- 20261222T182139680Z/results.xml — TutorialRecordingPlayModeTests verified a forced stoppage roll through keyboard dispatch, selection, checkpoint restore, new session, hex move, discarded branch exclusion, resolved dice and final token position.
- 20261222T182215498Z/results.xml — TutorialDraftPlayModeTests.SevenRoundsAndTwoSwapsReachRoom verified the finalized drafted outfield players on both sides, Hot Seat, human Away, kickoff and direction through Room loading.

Next is a short author trial. Manual window interaction, native open dialog, full-match coverage of UI choices, every individual roll prompt and a complete scripted replay remain unverified. No final author take yet. After the trial, record the chosen file and any gaps here. The draft scenario in the local checkout had uncommitted designer edits during verification. Keep the actual seed with the recording. Packaged version 0.15.32 pending verification assuming #117 ships first.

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
