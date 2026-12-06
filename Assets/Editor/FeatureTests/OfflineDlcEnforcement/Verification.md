# Offline DLC enforcement verification

- Run EditMode fixture `OfflineDlcEnforcementTests`. It uses the mock entitlement provider and disposable saves. The club campaign case confirms a base-game account can complete the draft, create a save, and advance to a player fixture.
- Verify the default Red home and Blue away outfield kits in Hot Seat, Single Player, and a new Online host lobby. Reloading chosen kits in offline setup preserves the selections.
- Check both home and away assignments. A new fixture uses an owned outfield and goalkeeper kit for the player. A CPU opponent can use its preferred DLC shirt, including the body color and decal applied by the match token renderer.
- Both pause-menu outfield dropdowns mark unowned replacements, reject the selection, and restore the active option. All four kit controls share the same ownership check. An existing match can keep its saved kit.
- With the Entitlements window, try base-only, owned, revoked, and unavailable states in an offline match. Open Pause → Edit Settings and check the kit labels and rejection feedback. Start a club campaign and inspect both teams' tokens in Room.
- Check that the packaged main menu shows 0.14.10. Repeat the ownership check with an actual Steam account when a Steam build is available.

Unity compilation completed with zero errors. The focused run passed 11 tests with zero failures or skips. Native XML is at `TestResults/GameplayRegression/Runs/20261206T103128800Z/results.xml`.

After the starting-kit follow-up, Unity compiled cleanly and the same fixture passed 14 tests with zero failures or skips. Native XML is at `TestResults/GameplayRegression/Runs/20261206T110250717Z/results.xml`.
