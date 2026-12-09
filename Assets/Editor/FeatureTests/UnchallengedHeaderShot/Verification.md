# Unchallenged headed shots

Run the PlayMode fixture `UnchallengedHeaderShotPlayModeTests` and the EditMode
category `UnchallengedHeaderShotCompatibility`.

- [x] Verify a free header from a shooting hex raises the goal-line targets.
- [x] Verify a shot accepts one or two attackers, rejects a third, and uses the best score against the keeper.
- [x] Verify pressing H clears the raised targets and opens a single-attacker headed pass. Outside heading range, verify pass selection opens directly.
- [x] Verify Ball Control asks for one eligible player to roll.
- [x] Verify cancellation closes the shot choice and clears the raised targets.
- [x] Repeat in both attacking directions.
- [x] Verify a stable online checkpoint from rules v21 remains readable under v22.

Unity compilation completed without errors.

- Original reproduction had 2 passed and 4 failed. Both directions skipped
  the shot choice. See `TestResults/GameplayRegression/Runs/20261209T175047358Z/results.xml`.
- Final PlayMode run had 12 passed, 0 failed and 0 skipped.
  See `TestResults/GameplayRegression/Runs/20261209T175511847Z/results.xml`.
- EditMode checkpoint test had 1 passed, 0 failed and 0 skipped.
  See `TestResults/GameplayRegression/Runs/20261209T175407789Z/results.xml`.
- Packaged corner-kick replay and main-menu version check are pending.
