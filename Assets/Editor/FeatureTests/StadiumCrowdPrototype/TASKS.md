# Stadium crowd prototype

- [x] Bake seated-to-standing and independent arm offsets into lower section 04.
- [x] Keep the existing outfit indices and expand the mesh bounds for the raised and hopping poses.
- [ ] In Room, use **CounterAttack > Room > Crowd Prototype** to compare the poses from the match camera and inspect feet, limbs, and row clearance up close. Select **Seated** to reset the preview.
- [x] Run `StadiumCrowdPrototypeEditorTests` in Edit Mode. All 28 passed, including packed poses in every section and the shader's home, away, and neutral selection. Native XML is at `TestResults/GameplayRegression/Runs/20261208T140422490Z/results.xml`.
- [x] Confirm that the standing pose is visually distinct before adding ambient motion.
- [x] Add staggered ambient movement in lower section 04 and an Edit Mode preview.
- [x] Review the ambient animation and rotate the groups and gestures between cycles.
- [x] Use the credited goal side through the goal return and the current score after cleanup.
- [ ] Rerun `StadiumCrowdRoomPlayModeTests` for the full stadium. The focused run was interrupted by a Unity Pipeline command-discovery socket error. Native XML is at `TestResults/GameplayRegression/Runs/20261208T141117260Z/results.xml`. The earlier single-section test passed.
- [ ] Check the camera view in live matches, including an own goal, an equalizer, and a skipped reset. Confirm paired host and guest reactions and profile frame times in a packaged full-stadium match.
