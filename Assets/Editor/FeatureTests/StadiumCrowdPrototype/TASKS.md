# Stadium crowd prototype

- [x] Bake seated-to-standing and independent arm offsets into lower section 10.
- [x] Keep the existing outfit indices and expand the mesh bounds for the raised and hopping poses.
- [ ] In Room, use **CounterAttack > Room > Crowd Prototype** to compare the poses from the match camera and inspect feet, limbs, and row clearance up close. Select **Seated** to reset the preview.
- [x] Run `StadiumCrowdPrototypeEditorTests` in Edit Mode. Two passed, with zero failed or skipped. The native XML is at `TestResults/GameplayRegression/Runs/20261208T055604469Z/results.xml`.
- [ ] Review the prototype before adding staggered movement, match events, and the remaining sections.
