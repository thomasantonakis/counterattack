# Campaign fixture detail

- Run EditMode fixture `CampaignFixtureDetailTests` for JSON round-tripping, squad
  and event formatting, and cumulative yellow thresholds.
- Run the Room-to-Hub PlayMode case for played squad capture, both save paths,
  the full-panel click report, and returning to Schedule.

## Verification

Unity 6000.5.3f1 compiled cleanly. The focused EditMode cases passed with zero
failures or skips. Native runs are under `TestResults/GameplayRegression/Runs/`.

| Fixture | Passed | Run |
| --- | ---: | --- |
| CampaignFixtureDetailTests | 6 | `20261203T070522539Z` |
| CampaignChanceSimulationTests | 9 | `20261203T070542338Z` |

The Room-to-Hub PlayMode case passed with zero failures or skips in native run
`20261203T070752443Z`. The initial PlayMode attempt received an unrelated Pipeline
transport error. The rerun verified the report and both campaign save files.

The split report layout uses the measured height of both scorer lists to place
cards and injuries on a shared row. Both bench sections are aligned the same
way. The score text includes extra time and shootout scores when present.
`CampaignFixtureDetailTests` passed 6 cases in native run `20261203T074309962Z`.
The Room-to-Hub PlayMode case passed in native run `20261203T074343308Z`.
It verifies the score heading, opposing goal alignments, shared incident row,
and aligned bench sections.
