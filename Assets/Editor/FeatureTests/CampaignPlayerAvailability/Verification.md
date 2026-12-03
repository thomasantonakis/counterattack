# Campaign player availability

- Run EditMode fixture `CampaignPlayerAvailabilityTests` for starting streaks,
  first-half substitutes, exhaustion, league byes, D12 absences, and Apps sorting.
- Open a completed fixture's report by hovering over its row or clicking to pin.
  The Schedule keeps one row per fixture.
- Check the formation and roster headers, the Apps sort on Rosters, and the next
  eligible matchday in the Suspension and Injury columns.

## Verification

Unity 6000.5.3f1 compiled cleanly. The focused EditMode runs passed with zero
failures or skips.

| Fixture | Passed | Native run directory |
| --- | ---: | --- |
| CampaignPlayerAvailabilityTests | 4 | `TestResults/GameplayRegression/Runs/20261203T054432107Z/` |
| CampaignChanceSimulationTests | 9 | `TestResults/GameplayRegression/Runs/20261203T054444917Z/` |
| CampaignMatchDayEditorTests | 7 | `TestResults/GameplayRegression/Runs/20261203T054504061Z/` |

The focused Room-to-Hub PlayMode case passed with zero failures or skips.
It verifies the completed fixture's scorer in the hover report and the authored
Rosters and Formation columns. Native results are under
`TestResults/GameplayRegression/Runs/20261203T054834038Z/`.
