# Menu kit pickers

- [x] Apply the Hotseat Away format in match setup, campaign setup, and offline and online pause settings.
- [x] Verify the large closed face, compact expanded thumbnails, status icons, full-row hover, and the 45° orthographic outside token. Keep the existing 62-unit pause picker and row heights.
- [x] Verify the four slots on each authored screen, independent token updates, and hidden kit names. Keep the campaign placeholder and existing edit permissions, option filtering, and selection rules.
- [x] Run the EditMode `MenuKitPickers` category. Unity compiled cleanly and 10 tests passed with 0 failures and 0 skips. Native results are in `TestResults/GameplayRegression/Runs/20261207T223012444Z/results.xml`.
- In a packaged build, check the kit controls in Hotseat, Single Player, Online, campaign setup, and Edit Settings. Confirm the main menu shows 0.15.9.
- [x] Align the closed kit arrows with the other settings in Campaign Setup and Edit Settings, place the 3D tokens on the left, and enlarge the pause footer Back label. Unity compiled cleanly and the focused category passed 10 tests with 0 failures and 0 skips. Native results are in `TestResults/GameplayRegression/Runs/20261207T223903366Z/results.xml`.
- [x] Use slot names in Create New Game and pause kit-clash messages. Unity compiled cleanly. The focused category passed 11 cases with 1 fixture-ID failure and 0 skips in `TestResults/GameplayRegression/Runs/20261207T225102334Z/results.xml`. After correcting the fixture to use the current blue kit, its targeted rerun passed in `TestResults/GameplayRegression/Runs/20261207T225212024Z/results.xml`.
