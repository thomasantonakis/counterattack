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

## Shootout report and wrapping

The latest EditMode runs passed with zero failures or skips. The fixture detail
tests verify per-side kick order and marks. The matchday shootout case verifies
that the completed fixture preserves takers and outcomes through JSON.

| Scope | Passed | Native run |
| --- | ---: | --- |
| CampaignFixtureDetailTests | 7 | `20261203T075559128Z` |
| CupUsesExtraTimeThenShootoutAndAdvancesTheWinningSlot | 1 | `20261203T075612329Z` |
The Room-to-Hub PlayMode case passed in `20261203T075646798Z`, verifying that
a long scorer line wraps, shootout marks render, and incidents appear below
the shootout rows. Unity 6000.5.3f1 compiled cleanly.

## Goal totals, checkpoints, and kick alignment

The simulated cup shootout kept the match, player, and team goal totals at 2–2
after a 3–0 shootout and preserved the kick sequence in JSON.
`CupUsesExtraTimeThenShootoutAndAdvancesTheWinningSlot` passed in native run
`20261203T080230572Z`. The real Room conversion left the player's goals, team
goals, and match scorer list unchanged in native run `20261203T080325900Z`.
`CampaignFixtureDetailTests` passed 7 cases in `20261203T080254178Z`.
The Room-to-Hub case passed in `20261203T080404101Z`. It reads the working JSON
immediately after a played matchday, two simulated matchdays, and a CPU-only
matchday. It compares each completed day's fixtures to the in-memory results
and verifies that a later autosave leaves the manual checkpoint untouched.
The same case measures the larger miss glyph and verifies equal taker-name
alignment across a miss and a goal.
