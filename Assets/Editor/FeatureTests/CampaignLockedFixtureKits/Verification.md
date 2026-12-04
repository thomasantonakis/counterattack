# Campaign locked fixture settings

- Run `CampaignLockedFixtureKitTests` in EditMode. Check that the Liverpool shirt stays selected and Swanley Wanderers use Lyon Home when their Arsenal shirt is too close. Check both goalkeeper kits against the selected outfield pair.
- Run `CampaignLockedFixtureSettingsPlayModeTests`. Launch from Campaign, open Pause Settings, and check that the tie-breaker control is disabled. Attempt to apply a different value and verify that the fixture rule survives the attempt and a save/resume.
- In the packaged game, check kit readability in Room and verify that the main menu shows 0.14.2.

Both cases reproduced the reported behavior before the fix. Unity compiled without errors after the changes. EditMode and PlayMode each passed one case, with no failures or skips. Native results are under `TestResults/GameplayRegression/Runs/20261204T072828478Z/` for the kit test and `TestResults/GameplayRegression/Runs/20261204T072924648Z/` for the pause settings test.
