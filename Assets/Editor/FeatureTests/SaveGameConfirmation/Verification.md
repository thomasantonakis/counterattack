# Save Game shows that it saves, and leaves the match paused: verification

- [x] `SaveGameConfirmationPlayModeTests` (PlayMode, 8 original cases) in the real Room, with every file in a temporary folder. The four window cases failed on the earlier saving code.
  - Saved: "Saving Game..." is on the screen before anything is written, the menu cannot be clicked, a second click does not save again, then "Game Saved" with the name. The match stays paused until Resume.
  - Failed: the reason is shown and the earlier save is unchanged.
  - A match without a name opens Save Game As first.
- [x] 30 December 2026, related sets: EditMode `FirstManualCheckpoint` 5, `MenuExitConfirmation` 2, `DesktopTextNavigation` 38, `RoomSave` 31; PlayMode `MenuExitConfirmation` 2, `CampaignMatchResume` 1.
- [x] The window was looked at in the pictures of the test run (`saving.png`, `saved.png`, `not-saved.png`).
- [ ] In the packaged game: the real [Escape] key closes the window and does not resume the match. The test calls the window's close function.
- [x] Save As selects the suggested name. Both field submission and clicking Save write the named file, show Game Saved and leave the match paused after OK.
- [x] The player verified Enter, Escape and staying paused after Save As.
- [x] Reopening Save As selects the last successful name in the current match. A cancelled edit leaves it unchanged.
- [ ] Check overwrite and Save and Leave separately.

- [x] Additional focused PlayMode case `OkHoverKeepsKeyboardFocus` passed. The arrow appeared on hover and hid on exit. Enter closed the dialog and left the game paused. Verified `ok-hover.png`.

Online saving has its own window and is unchanged.
