# Campaign Setup

- Run `CampaignSetupEditorTests` and `CampaignMenuEditorTests` in EditMode.
- In the packaged player, open each format from Campaign and check its controls, team-count dropdown, and Back navigation.
- For Season, select 24 teams and check the cup summary shows eight random byes and eight qualifying matches.
- Select different home, away, third and goalkeeper kits and try a duplicate or clashing kit. Go to Draft should validate a legal setup and stay on this screen.
- Check the version on the packaged Main Menu.
- Check the jersey previews fit in Common Settings and that Competition Settings uses the same spacing.
- In World Cup, check that the first visible Common Settings row starts at the top and that Play As supplies the campaign name and the country's outfield kits. Check that the third kit is hidden and the goalkeeper kit is still validated.
- In the other formats, check that Team Name is the first Common Settings row and that Go to Draft requires a name.
- Listen for the Back cue when returning from Setup and when returning from the Campaign submenu.

For 0.15.15, Unity compiled cleanly and the focused
`CampaignSetupEditorTests.SetupSceneFiltersOptionsAndValidatesWithoutLaunchingDraft`
case passed with 0 failures and 0 skips. It verified the compacted World Cup form,
goalkeeper kit validation, and all 16 national team names after a save round-trip.
Native results are in `TestResults/GameplayRegression/Runs/20261209T172251312Z/results.xml`.

The Play As preview follow-up compiled cleanly and the same EditMode case passed
with 0 failures and 0 skips. It checked the selected thumbnail pair, cloned option
rows, and independent 3D render targets to the left of the dropdown. Native results
are in `TestResults/GameplayRegression/Runs/20261209T172951689Z/results.xml`.
In the packaged player, open Play As, scroll through the countries, and choose a
different nation. Check that the open and closed rows show the home and away
thumbnails and that the two 3D tokens update together.

The visibility and height fix compiled cleanly and the same EditMode case passed
with 0 failures and 0 skips. It checked the displayed image tint, sampled opaque
token pixels in both render targets, and opened the real 480-unit TMP popup while
confirming the closed picker matches the goalkeeper dropdown. Native results
are in `TestResults/GameplayRegression/Runs/20261209T173402767Z/results.xml`.

The default-kit follow-up compiled cleanly and the same EditMode case passed
with 0 failures and 0 skips. It checked Ajax, Juventus, Betis and Orange in
League, Knockout Cup, Group and Knockout Cup, and Season, plus multiple seeded
World Cup starts with compatible goalkeeper defaults and editable kit choices.
Native results are in `TestResults/GameplayRegression/Runs/20261209T173916756Z/results.xml`.
