# Campaign Room lineups

- Run `CampaignRoomLineupsPlayModeTests` to launch a Season fixture through prematch and the coin toss. Check No. 12 in goal, No. 14 in formation slot 4, both player records and bench membership, and the two authored MatchStats number columns in confirmed formation and bench order.
- Check formation reset and resume from a saved in-progress match. The original starting XI and MatchStats order must persist.
- Run `CampaignRoomLineupsEditorTests` to check the legacy role and slot defaults when the lineup metadata is missing.
- In the packaged game, check the MatchStats columns at your usual display size and confirm the main menu shows 0.14.2.

Unity compiled without errors. EditMode passed 4 of 4 and PlayMode passed 1 of 1, with no failures or skips in the final runs. The native results are under `TestResults/GameplayRegression/Runs/20261204T064654293Z/` and `TestResults/GameplayRegression/Runs/20261204T065158166Z/`. The latter also contains the Room MatchStats capture and resume confirmation.

The MatchStats follow-up verifies the confirmed formation and bench order and the wider jersey-number area at launch and after resume. Unity compiled without errors, and the focused PlayMode test passed with no failures or skips. Results and the updated Room capture are under `TestResults/GameplayRegression/Runs/20261204T070637169Z/`.

The spacing follow-up checks the actual 80-unit number area in Room before and after resume. Unity compiled without errors and the focused PlayMode test passed with no failures or skips. The result and reviewed MatchStats crop are under `TestResults/GameplayRegression/Runs/20261204T071638007Z/`.
