# Campaign Hub

- Run `CampaignHubEditorTests` for saved lineup validation, roster identity, national squads, and next fixture lookup.
- Run `CampaignDraftPlayModeTests.FinishedRosterCanBeRearrangedThenConfirmed` for the authored hub, lineup save and reload, schedule, and player team filter.
- In a packaged player, open Campaign Hub and check the menu card, stats dropdown, sort headers, formation swaps, manual save, and main-menu version.

Unity compiled successfully. The focused run finished with five EditMode passes and one PlayMode pass, with no unresolved failures or skips.

- `TestResults/GameplayRegression/Runs/20261202T155944216Z/results.xml` covers the hub data and lineup store.
- `TestResults/GameplayRegression/Runs/20261202T160119180Z/results.xml` covers the full draft-to-hub and load flow. The first run ended on a Pipeline connection reset before the hub assertions.
- `TestResults/GameplayRegression/Runs/20261202T160149926Z/results.xml` checks the shared national roster selection for both online host sides.

## Menu card and Player Stats follow-up

- Verify the eight hub views open from the main-menu-style card and return to it.
- Run `CampaignStatsEditorTests` for the default ranking, the three-click sort cycle, and manual versus working-copy JSON.
- Run the focused draft-to-hub PlayMode case for the authored table, team dropdown, formation, periodic snapshot, and manual save and reload.

Unity compiled successfully. The follow-up passed two EditMode cases and the focused PlayMode case, with zero failures or skips.

- `TestResults/GameplayRegression/Runs/20261202T162432830Z/results.xml` covers stats ordering and file isolation.
- `TestResults/GameplayRegression/Runs/20261202T162600268Z/results.xml` covers the authored menu, stats filter and sort, and campaign save and reload.

## Right-hand panels and Draft formation

Unity compiled successfully. One EditMode and one PlayMode case passed with zero failures or skips.

- `TestResults/GameplayRegression/Runs/20261202T174303524Z/results.xml` verifies standings from saved scores, head-to-head precedence, and scope of team totals.
- `TestResults/GameplayRegression/Runs/20261202T174334942Z/results.xml` verifies the authored tables, Player Stats filter and headers, Draft-slot drag highlights, shirt swaps, and the save and reload flow.

## Season labels, Rosters, and cup bracket

Unity compiled successfully. The focused Season PlayMode case passed with zero failures or skips. It verifies the unified schedule score separator, League/Cup selector and bracket, read-only Draft roster slots, and the existing formation save flow.

Native XML is under `TestResults/GameplayRegression/Runs/20261202T175849305Z/`.

## Single-column squads and 15-player pages

`FinishedRosterCanBeRearrangedThenConfirmed` passed. It checks the authored 15-row Player Stats table, bench placement below the starters, the Draft-calculated team average, and formation drag and save. Native XML is under `TestResults/GameplayRegression/Runs/20261202T230142686Z/`. Standalone visual review is pending.

## Draft roster styling and dropdown fit

Unity compiled cleanly. The focused `FinishedRosterCanBeRearrangedThenConfirmed` PlayMode case passed. It checks the larger squad rows, goalkeeper and outfield prefab colors, the divider above slot 12, formation drag and save, and the actual rendered height and option count of all three dropdowns. Native XML is under `TestResults/GameplayRegression/Runs/20261202T232143322Z/`.

## 0.13.0 menu layout check

Unity compiled cleanly. The focused `FinishedRosterCanBeRearrangedThenConfirmed` PlayMode case passed with the saved Campaign Hub scene. It verifies that the authored menu buttons receive a positive width and height in Play Mode and appear in order. Native XML is under `TestResults/GameplayRegression/Runs/20261202T233124530Z/`.
