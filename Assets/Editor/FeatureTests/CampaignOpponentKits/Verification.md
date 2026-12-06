# Campaign opponent kits

- Run the EditMode fixture `CampaignOpponentKitsTests`. It checks coverage for all 26 named opponents, all three choices per opponent, CPU-only kit assignment, seeded goalkeeper variation in both fixture orientations, and legacy kit ID lookup.
- In the packaged game, check that the main menu shows 0.14.10. Open a Campaign fixture against a named opponent and check its shirt and the two goalkeeper kits in prematch and Room.
- For broader checks, use `CampaignPrematchEditorTests` and `CampaignSetupEditorTests` for fixture selection and restored Campaign setup. Use `HotseatAwayKitThumbnailsEditorTests` for the shared catalog's Hot Seat picker.

- Run the EditMode category `CpuOnlyKit` to check the Create New Game, Campaign Setup and offline and online pause kit options, reserved CPU assignment, and the reserve-team draw. The reserve appears in a 26-team League or Season when a conflicting player club name removes a regular opponent. The CPU still needs a compatible shirt for the fixture.

Unity compiled without errors. Before the implementation, the focused fixture had two passes and nine failures. After the implementation all 11 passed, with zero failures or skips. The native XML and per-test progress are under `TestResults/GameplayRegression/Runs/20261204T053905562Z/` and `TestResults/GameplayRegression/Runs/20261204T054027976Z/`.

For the CPU-only kit change, Unity compiled without errors and all 19 focused EditMode cases passed, with zero failures or skips. Results are in `TestResults/GameplayRegression/Runs/20261206T110945588Z/results.xml`. The broader `SetupSceneFiltersOptionsAndValidatesWithoutLaunchingDraft` case still refers to the absent legacy `juvea` preset. The focused campaign picker case uses the current catalog.
