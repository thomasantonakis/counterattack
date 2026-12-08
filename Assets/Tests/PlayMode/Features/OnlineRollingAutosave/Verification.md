# Online rolling autosave

Run the PlayMode fixture `OnlineRollingAutosavePlayModeTests` or category `OnlineRollingAutosave`.

- Verify unsettled kickoff, active movement, and a connection hold preserve the last valid recovery point.
- Verify a new settled checkpoint replaces the single autosave. Ordinary clock updates do not rewrite it.
- Verify manual saves and the autosave preserve one another and have distinct Online → Load Match rows.
- Verify the host and guest waiting messages, including the last recovery point sent in a Room update.
- Restore the autosave and verify the saved board, score, clock, and Ready flow in both attacking directions.

Unity compilation completed with zero errors. The two focused PlayMode cases passed
with zero failures or skips. Native XML and per-case progress are retained under
`TestResults/GameplayRegression/Runs/20261207T104830517Z/`. Paired packaged EOS
recovery and the packaged main-menu version check are pending.
