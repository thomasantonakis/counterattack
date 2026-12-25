# CPU vs CPU match player

Trello card 315. Plays a match between two CPUs in Room with the game's own managers, and reports the result and timings.

## How the clock is kept

The match clock is charged what token moves, ball moves and result panels take at normal speed. A wait is covered in one
frame, but in the same steps of 1/60 s, so durations, box entries and interruptions stay the same. With the normal planner,
thinking is charged as on a steady 60 fps machine. Quick managers answer at once, so no thinking time is charged.

## Limits

The watchdog only watches. It ends a match after 60 game seconds without change, 300 game seconds without progress, 120 real
seconds in one analysis or 90 real minutes in total, and says what was stuck. It never plays a move.
A team left with fewer than 7 players abandons the match. This applies to the match player and the league only.
The event log, the decision trace, GameDebugMonitor and other displays are off in unattended matches.

## Checks

- [x] PlayMode category `CpuMatchPlayer`: 13 passed
- [x] EditMode `ForcedChangesTests`: 6 passed (before the latest manager changes)
- [x] `QuickShortMatch(1..3)`: finished without errors, 62 to 90 s each
- [x] `QuickFullMatch(1)`: 2 x 45 minutes in 7 min 8 s, no errors, no lock
- [x] `QuickFullMatch(2)` and `(3)`: no errors, no lock. Both ended early because one team fell below 7 players (red cards and
  injuries): seed 2 after 167 s, seed 3 after 294 s. Only seed 1 has been played for the whole 90 minutes.
- [ ] `ShortMatch(1)` and `FullMatch(1)` with the normal planner, after the latest changes

Each match writes `report.json` and its save to `TestResults/CpuMatches/<time>-<length>-seed<seed>/`.

## Not covered yet

Matches end level (tiebreaker `None`), so extra time and shootouts are not exercised. PR 94 lists known CPU gaps there.
"Rejected inputs" in a report includes accepted header and set-piece clicks that the game does not mark as used.
