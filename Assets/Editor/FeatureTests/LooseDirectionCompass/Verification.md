# Loose-ball direction compass

- [x] Author a reusable uGUI compass with a red arrow centered on the rose.
- [x] Place it immediately to the right of the direction die in standalone, attached and header scatter.
- [x] Use the six pitch bearings from the die and exclude shootout deflections.
- [x] Compile and run the focused EditMode category `LooseDirectionCompass`. Unity compiled cleanly and all 12 cases passed. Native XML is under `TestResults/GameplayRegression/Runs/20261206T160600977Z/`.
- [ ] Verify the main-menu version in the packaged 0.15.1 game.

| Layout | Width available right of the die | Compass |
| --- | ---: | ---: |
| Standalone loose ball | 162 UI units | 108 × 108 |
| Attached scatter | 174–334 UI units, depending on panel mode | 100 × 100 |
| Header scatter | 656 UI units | 84 × 84 |

The gap is 12 UI units in all three layouts. The numbers are measured in panel space before canvas scaling. The arrow extends past the rose, so leave a small margin around it when resizing.

The compass rose is centered and cropped from [Simple Purple Compass Rose with N E S W](https://freesvg.org/simple-purple-compass-rose-with-n-e-s-w), published by OpenClipart under CC0. The cardinal labels and red arrow were redrawn for the panel.
