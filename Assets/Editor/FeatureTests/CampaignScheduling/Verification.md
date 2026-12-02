# Campaign scheduling

- Run `CampaignScheduleEditorTests` for league cycles and byes, seeded group and knockout brackets, return legs, Season spacing, and JSON persistence.
- Run the affected Campaign Setup and Campaign Save fixtures for dropdown restrictions and compatibility.
- Confirm a campaign in a packaged player and inspect its `calendar` in the saved JSON. Confirm the packaged main menu shows the release version.

Unity compiled successfully. All 42 distinct focused EditMode cases passed after correcting the Setup fixture's Editor-only listener configuration. No cases were skipped.

- `TestResults/GameplayRegression/Runs/20261202T140234008Z/results.xml` covers the 24 scheduling cases.
- `TestResults/GameplayRegression/Runs/20261202T140254823Z/results.xml` covers the initial Setup run with 15 passes and one fixture failure.
- `TestResults/GameplayRegression/Runs/20261202T140405007Z/results.xml` covers the passing rerun of the Setup scene case.
- `TestResults/GameplayRegression/Runs/20261202T140425204Z/results.xml` covers both save cases.

The cup spacing follow-up puts the opening round and later round starts at balanced intervals, while keeping the final before the last league matchday. Unity compiled successfully. The follow-up passed 28 focused EditMode cases with zero failures or skips.

- `TestResults/GameplayRegression/Runs/20261202T140857148Z/results.xml` covers the 27 scheduling cases.
- `TestResults/GameplayRegression/Runs/20261202T140914516Z/results.xml` verifies the Season calendar survives a save and reload.
