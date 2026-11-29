# Loose-ball movement eligibility and online test rolls

- [x] Reproduce the hidden moved-player entry in both attacking directions.
- [x] Run `LooseBallMovementEligibilityPlayModeTests` and verify an unused carrier can spend one two-for-two move after a tied tackle scatters into space. A carrier who moved during attacking movement stays ineligible.
- [x] Exercise each manager's default rig-roll input through command encoding and authority admission. Verify rejection for non-roll actions and submissions from the other manager.
- [x] Verify a rigged shot block keeps its roll across the coroutine's one-frame delay.
- [x] Verify the offline shortcuts rig both direction and distance in an actual loose-ball scatter.
- [ ] Run a two-machine Room match using the standard player launches.

Unity compilation completed with zero errors. Native PlayMode results show
7 passed, 0 failed, 0 skipped in
`TestResults/GameplayRegression/Runs/20261129T121259435Z/results.xml`.

The existing `LegacyMovementScatterPlayModeTests.LooseBallBoxEntryMovesKeeperBeforeFlightAndResumesDefense`
case passed in `TestResults/GameplayRegression/Runs/20261129T120737951Z/results.xml`.
