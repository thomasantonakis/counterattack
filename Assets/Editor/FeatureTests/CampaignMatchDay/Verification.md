# Campaign matchday

- Run `CampaignMatchDayEditorTests` for pre-match simulation, the human result, trailing fixtures, roster credits, aggregate, away goals, extra time, and shootout.
- Run `CampaignMatchDayPlayModeTests` for the authored matchday button, Room launch, full-time transition, and working JSON.
- In the packaged game, check both dropdown icons against Single Match Setup and play a human campaign fixture to full time.

Unity 6000.5.3f1 compiled cleanly. The focused feature runs passed 4 EditMode cases and 1 PlayMode case with zero failures or skips. Native results are under `TestResults/GameplayRegression/Runs/20261202T221925121Z/` and `TestResults/GameplayRegression/Runs/20261202T222248850Z/`. The Room case logs a goal through the native game log and exercises the end panel to verify the result and return to the Hub.
