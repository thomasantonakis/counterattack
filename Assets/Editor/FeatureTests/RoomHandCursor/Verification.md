# Cursor presentation

- Run the EditMode fixture `RoomHandCursorEditorTests` for frontend mode selection, overlay ordering, and team color selection.
- Check the ball in the frontend menus and in Single Player and Hotseat Setup and Draft.
- With two connected players, check both team-colored hands in Online Setup, Draft, and Room. Hover over the draft filter and verify the ball remains hidden.
- In Single Player Room, verify the hand keeps the human kit color across CPU turns. Check hover, left-click, and right-button camera drag.
- In Hotseat Room, verify exactly one hand follows the shared mouse. Check that it changes to the active manager's team color when control passes and keeps its color while paused.
- In Room, open pause and other panels and overlays. Verify the hands render above them and the ball stays hidden. Return to the main menu and verify the ball returns.
- With the in-game pause menu open, move the mouse across the Game view and back from another window. Check the actual desktop pointer. Unity's Game view capture does not include the native cursor.

Unity 6000.7.0f1 compiled cleanly. The `RoomHandCursorEditorTests` and `OnlineHandPointerEditorTests` fixtures passed 14 and 10 tests respectively, with zero failures or skips. Native XML is under `TestResults/GameplayRegression/Runs/` in `20261216T213708612Z` and `20261216T213718450Z`. In-game pause and paired packaged checks are pending.
