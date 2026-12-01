# Substitution roster attributes

- Run the EditMode fixture `SubstitutionRosterAttributesEditorTests`.
- Check both team columns at 1920 × 1080 with Match Stats open. Playing and Bench must align with the same seven centered badges, and the footer must remain visible.
- In an offline and an online Room match, verify that existing status colors and substitutions still work. Check live ratings after an injury and the goalkeeper-specific columns.
- Join a Room match as a spectator and open Squads from the pause panel. Verify both rosters refresh and Back closes the read-only panel.

Unity 6000.5.3f1 compiled cleanly. The focused run was 4 passed, 0 failed,
0 skipped (`TestResults/GameplayRegression/Runs/20261201T141039787Z/results.xml`).
Editor geometry checks confirmed 252 badges centered against their headers and
positive clearance from open Match Stats at both 16:9 and 16:10.

The readability follow-up passed all four EditMode cases in
`TestResults/GameplayRegression/Runs/20261201T142552252Z/results.xml`. For
`OnlineSharedSubstitutionReviewPlayModeTests`, the both-manager and cancellation
cases passed in `20261201T142835295Z`. The single-manager case passed in
`20261201T143020250Z` after a Pipeline transport error interrupted that case in the preceding run.

Final focused EditMode run: 6 passed, 0 failed, 0 skipped in
`TestResults/GameplayRegression/Runs/20261201T144648840Z/results.xml`. It
checks visible badge glyphs, trailing status sprites, and the incoming
goalkeeper at the top of Playing for each side.
