# Hotseat Away outfielder kit thumbnails

- [x] Author caption and item thumbnail slots in Create New Game.
- [x] Bind the Hotseat Away outfielder's selected kit and expanded options using the existing #10 face and number styles.
- [x] Match the 128 × 128 outside preview in the closed Hotseat away outfield dropdown. Match the open list to the compact Hotseat home outfield rows and keep the outside preview for comparison.
- [x] Run the EditMode `HotseatAwayKitThumbnailsEditorTests` fixture for preview size, option mapping, full-row hover and hit areas, entitlement sprites, and compact sizing in Single Player and Online. Unity compiled cleanly and the fixture passed 3 tests with zero failures or skips. Native results are in `TestResults/GameplayRegression/Runs/20261207T214406787Z/results.xml`.
- In the packaged Hotseat menu, compare both previews and check the number proportions and status icons while scrolling. Check that the main menu shows 0.15.9.

- Verify expanded options have a full-row pointer target that covers the kit
  face and routes to the option Toggle. EditMode passed in
  `TestResults/GameplayRegression/Runs/20261203T200623935Z/`.

- DLC status coverage compiled cleanly and passed 1 EditMode test with zero failures or skips. Native results are in `TestResults/GameplayRegression/Runs/20261206T105632638Z/results.xml`.
