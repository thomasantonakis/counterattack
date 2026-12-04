# Campaign opponent kits

- Run the EditMode fixture `CampaignOpponentKitsTests`. It checks coverage for all 26 named opponents, all three choices per opponent, clash fallback, seeded goalkeeper variation in both fixture orientations, and legacy kit ID lookup.
- In the packaged game, check that the main menu shows 0.14.1. Open a Campaign fixture against a named opponent and check its shirt and the two goalkeeper kits in prematch and Room.
- For broader checks, use `CampaignPrematchEditorTests` and `CampaignSetupEditorTests` for fixture selection and restored Campaign setup. Use `HotseatAwayKitThumbnailsEditorTests` for the shared catalog's Hot Seat picker.

Unity compiled without errors. Before the implementation, the focused fixture had two passes and nine failures. After the implementation all 11 passed, with zero failures or skips. The native XML and per-test progress are under `TestResults/GameplayRegression/Runs/20261204T053905562Z/` and `TestResults/GameplayRegression/Runs/20261204T054027976Z/`.
