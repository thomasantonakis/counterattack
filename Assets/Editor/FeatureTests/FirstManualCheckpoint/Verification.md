# First manual checkpoint

- Run the `FirstManualCheckpointTests` EditMode fixture to check new matches,
  loaded setup files, deleted checkpoints, and existing named and legacy saves.
- In Room, choose Save Game in a new match and cancel the name dialog. Reopen
  it, enter a name, and confirm. Verify that Load Game shows that name.
- Save again in the same match and after loading the checkpoint. Verify that
  Save Game updates the same slot without opening the name dialog.
- In another new match, choose Save and Leave. Verify that the name dialog
  appears and a successful named save returns to the main menu.

Unity compilation succeeded. The focused EditMode fixture passed 5 tests with
0 failures and 0 skips. Native results are in
`TestResults/GameplayRegression/Runs/20261209T163649155Z/results.xml`.
The in-game checks above are pending.
