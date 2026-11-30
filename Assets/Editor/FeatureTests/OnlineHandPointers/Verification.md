# Online hand pointers

- Run EditMode fixture `OnlineHandPointerEditorTests`. It covers Room screen coordinates, frontend peer identity and stale frames, live setup kits, spectator cursor projection, and the authored overlay.
- In a paired Windows and macOS match, move across the pitch, margins, UI, and shared pause menu. Confirm each device keeps its own hand under the pointer and the peer hand follows. Check focus loss clears the peer hand.
- In Online Game Setup, check the preselected outfielder kits and change each kit before readying. Hover and select entries with a dropdown open, checking that hands stay visible above the list and rows remain clickable. Check both hands update across devices, then continue into Draft.
- Join as a spectator and check for a white local hand and both team-colored manager hands in Setup, Draft, and Room. Check offline Setup and Draft still use the system pointer.

Windows Editor compilation completed with zero errors. The focused EditMode run on November 30, 2026 passed all 10 cases with zero failures or skips. Native XML is retained locally at `TestResults/GameplayRegression/Runs/20261130T124609634Z/results.xml`. Paired packaged checks are pending.

The dropdown follow-up compiled cleanly and passed `AuthoredOverlayRendersAboveOpenDropdownsWithoutInterceptingInput` with zero failures or skips. Native XML is retained locally at `TestResults/GameplayRegression/Runs/20261130T154300416Z/results.xml`.
