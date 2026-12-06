# Hotseat Away outfielder kit thumbnails

- [x] Author caption and item thumbnail slots in Create New Game.
- [x] Bind the Hotseat Away outfielder's selected kit and expanded options using the existing #10 face and number styles.
- Run the EditMode `HotseatAwayKitThumbnailsEditorTests` fixture to verify hidden kit names, proportional face and number scaling, selection, expanded option mapping, and Single Player scope. Verify lock and unavailable sprites on the selected kit and expanded rows, plus live updates after a grant.
- In the packaged Hotseat menu, open the Away outfielder dropdown and check the number proportions and status icons while scrolling. Check that the main menu shows 0.14.10.

- Verify expanded options have a full-row pointer target that covers the kit
  face and routes to the option Toggle. EditMode passed in
  `TestResults/GameplayRegression/Runs/20261203T200623935Z/`.

- DLC status coverage compiled cleanly and passed 1 EditMode test with zero failures or skips. Native results are in `TestResults/GameplayRegression/Runs/20261206T105632638Z/results.xml`.
