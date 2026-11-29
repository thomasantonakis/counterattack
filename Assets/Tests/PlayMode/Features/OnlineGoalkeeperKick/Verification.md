# Online goalkeeper kick verification

- [x] Reproduce both missing goal-kick commands before the fix with
  `OnlineGoalkeeperKickPlayModeTests`. Both directions fail to map [K] at
  the restart and after a standard-pass preview. Both held-save cases pass.
  Native results are in `TestResults/GameplayRegression/Runs/20261129T194512117Z/results.xml`.
- [x] Run the same fixture after the fix. Unity compiled with zero errors.
  All six PlayMode cases passed, including wrong-team rejection and
  goalkeeper-kick targeting. Native results are in
  `TestResults/GameplayRegression/Runs/20261129T194646674Z/results.xml`.
- [ ] In a paired Windows/macOS match, repeat [K] after an off-target shot
  and after a clean save and hold. Also repeat save, spill, and distance-1
  recovery. Check both managers see the appropriate restart and targeting.
