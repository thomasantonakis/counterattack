# Stadium crowd prototype

- [x] Bake seated-to-standing and independent arm offsets into lower section 10.
- [x] Keep the existing outfit indices and expand the mesh bounds for the raised and hopping poses.
- [ ] In Room, use **CounterAttack > Room > Crowd Prototype** to compare the poses from the match camera and inspect feet, limbs, and row clearance up close. Select **Seated** to reset the preview.
- [x] Run `StadiumCrowdPrototypeEditorTests` in Edit Mode. Three passed, with zero failed or skipped, including a render test for changes over time. Native XML is at `TestResults/GameplayRegression/Runs/20261208T062646925Z/results.xml`.
- [x] Confirm that the standing pose is visually distinct before adding ambient motion.
- [x] Add staggered ambient movement in lower section 10 and an Edit Mode preview.
- [ ] Review ambient motion from the match camera before adding match events and the remaining sections.
