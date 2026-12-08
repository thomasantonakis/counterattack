# Stadium crowd prototype

- [x] Bake seated-to-standing and independent arm offsets into lower section 10.
- [x] Keep the existing outfit indices and expand the mesh bounds for the raised and hopping poses.
- [ ] In Room, use **CounterAttack > Room > Crowd Prototype** to compare the poses from the match camera and inspect feet, limbs, and row clearance up close. Select **Seated** to reset the preview.
- [x] Run `StadiumCrowdPrototypeEditorTests` in Edit Mode. All 25 passed, including staggered jumps, foul reactions, and identifying the shooting side for misses and saves. Native XML is at `TestResults/GameplayRegression/Runs/20261208T131825904Z/results.xml`.
- [x] Confirm that the standing pose is visually distinct before adding ambient motion.
- [x] Add staggered ambient movement in lower section 10 and an Edit Mode preview.
- [x] Review the ambient animation and rotate the groups and gestures between cycles.
- [x] Use the credited goal side through the goal return and the current score after cleanup.
- [ ] Verify both goal directions, an own goal, an equalizer, and a skipped reset in live matches, plus a foul, an off-target shot, and a save. Confirm host and guest reactions before expanding beyond lower section 10.
