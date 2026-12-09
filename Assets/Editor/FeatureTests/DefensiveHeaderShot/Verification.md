# Defensive header at goal

Run the PlayMode fixture `DefensiveHeaderShotPlayModeTests` and the EditMode
category `DefensiveHeaderShotCompatibility`.

- [x] Verify a defensive winner can shoot or head a pass after possession changes.
- [x] Verify both directions, including a ball in range only for the original attack.
- [x] Reuse the winning roll and verify the keeper save, jumped keeper and natural-1 miss.
- [x] Verify two attackers against two defenders and check duel, shot, and save attribution.
- [x] Preserve Save and Hold for a winning legal catch.
- [x] Verify online ownership changes to the winner for goal choice and back to the keeper for the save.
- [x] Verify a rules-v22 checkpoint remains readable under v23.

Unity compilation completed without errors.

- PlayMode had 16 passed, 0 failed and 0 skipped.
  See `TestResults/GameplayRegression/Runs/20261209T185922758Z/results.xml`.
- EditMode checkpoint compatibility had 1 passed, 0 failed and 0 skipped.
  See `TestResults/GameplayRegression/Runs/20261209T185713050Z/results.xml`.
- Packaged replay and the main-menu version check are pending.
