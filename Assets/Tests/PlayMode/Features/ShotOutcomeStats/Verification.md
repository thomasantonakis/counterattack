# Shot outcome statistics verification

- [x] Defender blocks before the keeper roll count as blocked shots.
- [x] Defender blocks after the keeper roll preserve the shot on target and the defender's block.
- [x] A natural-one miss after failed blocks counts as off target, with no goalkeeper attempt.
- [x] A held save and a direct headed goal each count as one shot on target.
- [x] Tied goalkeeper rolls on shots and headers count as one shot on target. Scatter that stays out adds a save. Scatter into the keeper's own net adds an own goal and no save.
- [x] Both attacking directions are covered for headed-shot ties.

Windows Editor compilation completed with no errors. The focused PlayMode fixture
`ShotOutcomeStatsPlayModeTests` passed 11 cases with zero failures or skips.
Native results are in `TestResults/GameplayRegression/Runs/20261130T122939357Z/results.xml`.
