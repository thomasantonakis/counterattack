# Campaign fixture conditions

- Verify kickoff slots on early matchdays with two, three, and five fixtures.
- Verify common kickoffs in the last two league rounds and in each group on its final matchday.
- Confirm a same-group result stays pending until the player's match finishes.
- Verify weather roll boundaries across all five season bands and saved JSON round trips.
- Verify the schedule's clock and weather tags resolve to the intended sprites.
- In the packaged game, check the last Schedule column at menu scale and open a snowy fixture to confirm the pitch and orange ball. Confirm the main menu matches the packaged release version.

## Verification result

Unity 6000.5.3f1 compiled cleanly. The `CampaignFixtureConditionsTests` EditMode fixture passed 19 cases with 0 failures and 0 skips. Native XML is in `TestResults/GameplayRegression/Runs/20261203T165259245Z/results.xml`.

For broader coverage, run `CampaignScheduleEditorTests` to check pairing and bracket invariants and `CampaignMatchResumePlayModeTests` to check launch, checkpoint resume, and restart in Room. The packaged visual check remains pending.
