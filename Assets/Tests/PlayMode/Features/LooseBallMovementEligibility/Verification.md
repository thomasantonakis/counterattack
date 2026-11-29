# Loose-ball movement eligibility and online test rolls

- [x] Reproduce the hidden moved-player entry in both attacking directions.
- [x] Run `LooseBallMovementEligibilityPlayModeTests` and verify an unused carrier can spend one two-for-two move after a tied tackle scatters into space. A carrier who moved during attacking movement stays ineligible.
- [x] Exercise each manager's rig-roll input through command encoding and authority admission. Verify rejection when test rolls are disabled or the submitting manager does not own the roll.
- [x] Verify a rigged shot block keeps its roll across the coroutine's one-frame delay.
- [ ] Run a private two-machine Room match with both players launched using `-ca-online-rig-rolls`.

Unity compilation completed with zero errors. Native PlayMode results show
6 passed, 0 failed, 0 skipped in
`TestResults/GameplayRegression/Runs/20261129T120701313Z/results.xml`.

The existing `LegacyMovementScatterPlayModeTests.LooseBallBoxEntryMovesKeeperBeforeFlightAndResumesDefense`
case passed in `TestResults/GameplayRegression/Runs/20261129T120737951Z/results.xml`.
