# Outside-box goalkeeper interceptions

- [x] Run `OutsideBoxKeeperWallEditorTests` in EditMode. Check both defending ends, the penalty-area boundary and the opposite penalty area.
- [x] Run `OutsideBoxKeeperInterceptionPlayModeTests` in PlayMode. Check the authored roll panel and the success/failure boundary for ground passes, first-time passes and Quick Throws in both directions. Check automatic FTP recovery at the destination and Quick Throw destination legality.
- [ ] Confirm the packaged main menu shows 0.15.19.

Unity 6000.7.0f1 compiled cleanly. The focused EditMode run passed 2 cases and the focused PlayMode run passed 18, with zero failures or skips. Native XML is in `TestResults/GameplayRegression/Runs/20261212T080751426Z/results.xml` and `TestResults/GameplayRegression/Runs/20261212T080831390Z/results.xml`.
