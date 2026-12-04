# Desktop text editing

- [x] Inventory authored game fields. DesktopTextInputField covers team names in Single Player, Hotseat, Online and Campaign, match Save As and Tactical Notes, Rules search, lobby codes, and draft filters. Free Draft also uses it for fields created by its table filter controller.
- [x] Compile in the live Editor with zero errors and warnings.
- [x] Run EditMode fixture `DesktopTextNavigationEditorTests`. 38 passed, 0 failed, 0 skipped.
- [ ] In a Windows player, try Ctrl+Left/Right, Ctrl+Backspace/Delete, Home/End, Ctrl+Home/End, Ctrl+A, and Shift selection.
- [ ] In a macOS player, try Option+Left/Right, Option+Backspace/Delete, Cmd+Left/Right and Cmd+Up/Down, Cmd+Backspace, Cmd+A, and Shift selection.
- [ ] In both players, try double-clicking a word and triple-clicking to select the entire field. Check plain Backspace/Delete, typing, clipboard shortcuts, Return, Escape, and IME. Check the main menu shows 0.14.6.

The automated cases simulate both shortcut maps in one Editor. Player checks exercise the physical keyboard and mouse on each operating system.

Native XML and per-case progress are retained under `TestResults/GameplayRegression/Runs/20261204T195037634Z/`.
