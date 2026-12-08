# Stadium crowd prototype

- [x] Bake seated-to-standing and independent arm offsets into lower section 04.
- [x] Keep the existing outfit indices and expand the mesh bounds for the raised and hopping poses.
- [ ] In Room, use **CounterAttack > Room > Crowd Prototype** to compare the poses from the match camera and inspect feet, limbs, and row clearance up close. Select **Seated** to reset the preview.
- [x] Run `StadiumCrowdPrototypeEditorTests` in Edit Mode. All 27 passed, including the authored midpoint placement and single animated section check. Native XML is at `TestResults/GameplayRegression/Runs/20261208T132933906Z/results.xml`.
- [x] Confirm that the standing pose is visually distinct before adding ambient motion.
- [x] Add staggered ambient movement in lower section 04 and an Edit Mode preview.
- [x] Review the ambient animation and rotate the groups and gestures between cycles.
- [x] Use the credited goal side through the goal return and the current score after cleanup.
- [x] Run `StadiumCrowdRoomPlayModeTests` in the authored Room. One passed, with zero failed or skipped. The test verifies ambient startup, miss/save/foul reactions and reset, and goal cheer through the player return before settling into the leading reaction. Native XML is at `TestResults/GameplayRegression/Runs/20261208T134323805Z/results.xml`.
- [ ] Check the camera view in live matches, including an own goal, an equalizer, and a skipped reset. Confirm paired host and guest reactions before expanding beyond lower section 04.
