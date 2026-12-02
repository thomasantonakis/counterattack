# Campaign Hub

- Run `CampaignHubEditorTests` for saved lineup validation, roster identity, national squads, and next fixture lookup.
- Run `CampaignDraftPlayModeTests.FinishedRosterCanBeRearrangedThenConfirmed` for the authored hub, lineup save and reload, schedule, and player team filter.
- In a packaged player, open Campaign Hub and check the sidebar, team selector, lineup swaps, and main-menu version.

Unity compiled successfully. The focused run finished with five EditMode passes and one PlayMode pass, with no unresolved failures or skips.

- `TestResults/GameplayRegression/Runs/20261202T155944216Z/results.xml` covers the hub data and lineup store.
- `TestResults/GameplayRegression/Runs/20261202T160119180Z/results.xml` covers the full draft-to-hub and load flow. The first run ended on a Pipeline connection reset before the hub assertions.
- `TestResults/GameplayRegression/Runs/20261202T160149926Z/results.xml` checks the shared national roster selection for both online host sides.
