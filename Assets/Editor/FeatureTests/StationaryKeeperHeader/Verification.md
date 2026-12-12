# Stationary goalkeeper header rolls

- Land an accurate High Pass just outside the penalty box with the defending goalkeeper two hexes away inside their own box.
- Press G without moving the goalkeeper. Verify that the attacker rolls first, the keeper rolls with Heading 0 for an outside landing, and the winner can choose a headed pass.
- Exercise both directions with a normal landing and with a stale attacking nomination wait, matching the timing banner shown in the report.
- Run the PlayMode fixture `StationaryKeeperHeaderPlayModeTests`.

Baseline run `20261212T201946804Z` passed the two normal landings and reproduced the blocked first roll in both stale-state cases.

Unity 6000.7.0f1 compiled without errors. After the fix, all four cases passed
with zero failures or skips in `20261212T202059995Z`. The native XML and
per-case progress for both runs are under `TestResults/GameplayRegression/Runs/`.
