# Campaign match resume

- Run `CampaignMatchResumePlayModeTests` for Save and Return, match identity, restored score, both confirmation overlays, restart, and manual checkpoint recovery after simulation.
- In the packaged game, check that the longer hub and confirmation labels fit and that controller navigation stays within the open confirmation.
- Manually save the campaign on the pending matchday, save the Room match, then simulate without saving the campaign again. Reload the manual campaign checkpoint and load the saved Room match.

Editor compilation passed. The focused run passed 1 test with 0 failures and 0 skips. Native XML and both confirmation captures are in `TestResults/GameplayRegression/Runs/20261203T084905958Z/`. Packaged checks remain pending.
