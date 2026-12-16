# Cursor presentation

- Run the EditMode fixture `RoomHandCursorEditorTests` for frontend mode selection, overlay ordering, and team color selection.
- Check the ball in the frontend menus and in Single Player and Hotseat Setup and Draft.
- With two connected players, check both team-colored hands in Online Setup, Draft, and Room. Hover over the draft filter and verify the ball remains hidden.
- In Single Player Room, verify the hand keeps the human kit color across CPU turns. Check hover, left-click, and right-button camera drag.
- In Hotseat Room, verify the current manager's hand follows the shared mouse and the other manager's hand stays at its last position. Verify colors during manager handover and pause.
- In Room, open pause and other panels and overlays. Verify the hands render above them and the ball stays hidden. Return to the main menu and verify the ball returns.

Unity 6000.7.0f1 compiled cleanly. The `RoomHandCursorEditorTests` and `OnlineHandPointerEditorTests` fixtures passed 12 and 10 tests respectively, with zero failures or skips. Native XML is under `TestResults/GameplayRegression/Runs/` in `20261216T212632021Z` and `20261216T212643095Z`. In-game pause and paired packaged checks are pending.
