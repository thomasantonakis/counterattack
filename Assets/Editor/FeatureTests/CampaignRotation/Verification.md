# Campaign lineup rotation

- Run EditMode fixture `CampaignRotationTests` for repeated rotation, cup and table
  priorities, goalkeeper exemption, unavailable players, and lineup persistence.
- Simulate a fixture and hover over its score. Verify the report lists the two
  formations and counts of changes from their strongest XIs.
- Manual Room launches still use the chosen Formation with availability enforced.

## Verification

Unity 6000.5.3f1 compiled cleanly. All focused EditMode cases passed, with zero
failures or skips.

| Fixture | Passed | Run directory under `TestResults/GameplayRegression/Runs/` |
| --- | ---: | --- |
| CampaignRotationTests | 4 | `20261203T064705817Z` |
| CampaignChanceSimulationTests | 9 | `20261203T064725315Z` |
| CampaignMatchDayEditorTests | 7 | `20261203T064752316Z` |
