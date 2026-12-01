# Halftime kickoff state

- [x] Reproduce the live rollback from second-half kickoff setup to halftime by applying a clock-speed Inspector edit queued during the formation reset.
- [x] Verify the second-half state and clock survive that edit and both kickoff setup confirmations reach taker selection and the kickoff pass.
- [x] Verify the online rules version advances and the protocol version stays at its current value.

Run only `HalftimeKickoffStatePlayModeTests` for this fix. The fixture loads Room with a temporary Hotseat save, uses the production halftime reset and kickoff input, and restores the normal test scene and globals during teardown.

For broader verification, run `KickoffGroundPassPlayModeTests` in `Assets/Tests/PlayMode/Features/KickoffGroundPass/` for kickoff legality and `OnlinePairedFeedbackPlayModeTests.HalfTimeResetHandlesOccupiedDestination` in `Assets/Tests/PlayMode/Features/OnlinePairedFeedback/` for native and online halftime formation resets.

Unity compiled cleanly. The baseline regression reproduced the rollback to `HalfTime` in
`TestResults/GameplayRegression/Runs/20261201T191702797Z/results.xml`. The final run passed
one test, with zero failed or skipped, in
`TestResults/GameplayRegression/Runs/20261201T192047522Z/results.xml`.
