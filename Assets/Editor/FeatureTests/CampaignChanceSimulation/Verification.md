# Campaign chance simulation

- Run EditMode fixture `CampaignChanceSimulationTests`. The rigged fixtures cover all five chance types in both directions, nine-minute bins, scorer and assist attribution, defensive ties, fouls, penalties, cards, substitutions, and availability across fixtures and save round-trips.
- In the Campaign Hub, simulate a matchday and inspect Schedule for timed events. Rosters and Lineup display the remaining matches out. Injured players and suspended players are unavailable for both simulated and played fixtures.
- A deciding cup match configured for extra time gives each team one additional chance, followed by the existing shootout if the scores stay level. If the shootout is still tied after 30 kicks per side, a random deciding kick resolves the bracket.

## Verification

Unity 6000.5.3f1 compiled cleanly. The focused feature fixture passed 8 cases with
zero failures or skips. Native XML and per-case progress are under
`TestResults/GameplayRegression/Runs/20261202T234208560Z/`.
The directly affected `CampaignMatchDayEditorTests` passed 7 cases with zero
failures or skips. Native results are under
`TestResults/GameplayRegression/Runs/20261202T234228293Z/`.
The Room-to-Hub PlayMode fixture and packaged menu version check are pending.
