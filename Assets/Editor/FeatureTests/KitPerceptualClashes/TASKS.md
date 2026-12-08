# Perceptual kit clashes

- Reproduce Blue and Chelsea Blue at 61.4% similarity for both components under the original rule.
- Count body color for 75% of the displayed similarity index. Use Oklab to detect nearby body colors the RGB comparison missed, with less emphasis on saturation differences between colored bodies. Keep the existing component thresholds and top-face comparison.
- Verify that the reported pair is rejected in both team orders, locally and in online setup. Check that the lighter blue, red, and purple comparison kits remain compatible.
- Advance the online rules label because mixed builds can disagree about accepted selections. Verify that v18 and v19 Room checkpoints still load.
- In the packaged build, check that Blue and Chelsea Blue are rejected and verify 0.15.9 on the main menu.

Unity compiled cleanly. The focused `KitPerceptualClashes` EditMode category passed 9 tests with 0 failures and 0 skips. Native results are in `TestResults/GameplayRegression/Runs/20261207T230154635Z/results.xml`.
