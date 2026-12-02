# Campaign matchday

- Run `CampaignMatchDayEditorTests` for pre-match simulation, the human result, trailing fixtures, roster credits, aggregate, away goals, extra time, and shootout.
- Run `CampaignMatchDayPlayModeTests` for the authored matchday button, Room launch, full-time transition, and working JSON.
- In the packaged game, check both dropdown icons against Single Match Setup and play a human campaign fixture to full time.

Unity 6000.5.3f1 compiled cleanly. The focused feature runs passed 4 EditMode cases and 1 PlayMode case with zero failures or skips. Native results are under `TestResults/GameplayRegression/Runs/20261202T221925121Z/` and `TestResults/GameplayRegression/Runs/20261202T222248850Z/`. The Room case logs a goal through the native game log and exercises the end panel to verify the result and return to the Hub.

## Schedule and bracket follow-up

- `CampaignMatchDayEditorTests` passed all five cases, including consecutive advances through a league day with no human fixture and a cup round with no human fixture. Native XML is under `TestResults/GameplayRegression/Runs/20261202T225852845Z/`.
- `HumanFixtureReturnsFromRoomWithTheCompletedMatchday` passed and checks that advancing, finishing in Room, simulating, and manually reopening Schedule show the appropriate matchday at the top. Native XML is under `TestResults/GameplayRegression/Runs/20261202T225924205Z/`.
- `GroupScheduleAndCupBracketShareTheAuthoredHub` passed and checks the four group subheaders within the first World Cup matchday and the mirrored semifinal and quarter-final card positions. Native XML is under `TestResults/GameplayRegression/Runs/20261202T230114424Z/`.

## Immediate Cup advancement

Unity compiled cleanly. All seven `CampaignMatchDayEditorTests` cases passed. The added cases cover a CPU result before the human fixture, a CPU result after the human fixture, immediate Final and Third Place opponents, JSON round-trip, and restoration from completed ties in older saves. The return-leg case also verifies that the first leg leaves the next opponent open. Native XML is under `TestResults/GameplayRegression/Runs/20261202T232754253Z/`.
