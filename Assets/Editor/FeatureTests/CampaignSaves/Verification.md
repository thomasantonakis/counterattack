# Campaign saves

- [x] Run the `CampaignSaveEditorTests` EditMode fixture with temporary saves. Check setup and Season cup draw round trips, numbered human and CPU rosters, unsupported saves, and deletion by slot.
- [x] Run `CampaignDraftPlayModeTests.FinishedRosterCanBeRearrangedThenConfirmed`. Check the draft confirmation writes the final rosters and opens Campaign Hub. Open the authored Load Campaign button, use Back, reload the roster into Campaign Hub, and delete the save.
- [ ] In a packaged player, open Campaign → Load Campaign. Check the empty list, Back, loading a campaign into Campaign Hub, and Delete. Check the main menu shows the release version.

Unity compiled successfully. The focused run had three EditMode passes and one PlayMode pass, with zero failures or skips.

- `TestResults/GameplayRegression/Runs/20261202T133338518Z/results.xml` covers the save store.
- `TestResults/GameplayRegression/Runs/20261202T133414834Z/results.xml` covers confirmation, loading, Back and Delete.
- `TestResults/GameplayRegression/Runs/20261202T133447116Z/results.xml` covers the authored Campaign submenu button.
