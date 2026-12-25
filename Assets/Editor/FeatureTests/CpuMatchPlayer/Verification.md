# CPU vs CPU match player

Trello card 315. Plays a match between two CPUs in Room with the game's own managers, and reports the result and timings.

## How the clock is kept

The match clock is charged what token moves, ball moves and result panels take at normal speed. A wait is covered in one
frame, but in the same steps of 1/60 s, so durations, box entries and interruptions stay the same. With the normal planner,
thinking is charged as on a steady 60 fps machine. Quick managers answer at once. In a
match with `humanPace`, the match clock is also charged what a person takes per choice (`HumanPace`: 1 s for a roll or a
confirmation, 2 s to pass, 4 s for a target, 5 s for a player, 6 s for an action). Nobody waits, and a clock that the rules stop stays
stopped. A 2 x 45 match then has about 21 choices per minute on the clock. In the saved Hot Seat games on this Mac people made 21.6.
The league uses 1.3 times those seconds: with 1.0 it had 3.6 goals per 90 minutes (13 matches), with 1.3 it has 2.8 (52 matches). About
1,200 human matches had 2.54.
Without it, a 15-minute match holds more football than a human 90 minutes.

## Limits

The watchdog only watches. It ends a match after 60 game seconds without change, 300 game seconds without progress, 400
choices in a row while the ball stays on its hex, 120 real seconds in one analysis or 90 real minutes in total, and says what
was stuck. It never plays a move. Healthy play stays below 170 choices with the ball at rest.
A team left with fewer than 7 players abandons the match. This applies to the match player and the league only.
The event log, the decision trace, GameDebugMonitor and other displays are off in unattended matches.

## Checks

- [x] EditMode `CpuMatchPlayerEditorTests`: 16 passed
- [x] PlayMode category `CpuMatchPlayer`: 13 passed
- [x] EditMode `ForcedChangesTests`: 6 passed (before the latest manager changes)
- [x] `QuickShortMatch(1..3)`: finished without errors, 62 to 90 s each
- [x] `QuickFullMatch(1)`, 25 December, final code, referee Read (5): 2 x 45 minutes in 5 min 10 s, 12-13, 4 red cards, no
  errors. The ball never rested for more than 86 choices.
- [x] `QuickFullMatch(2)`, same code: no errors, no lock, but it ended early in the 46th minute, 1-11: the home team had 5
  players sent off and fell below 7. The ball never rested for more than 81 choices.
- Full matches before that were reported as free of locks, and were not. In several of them the ball lay still for 3 to 37
  minutes while both managers kept playing phases that led nowhere, which the old watchdog took for progress.
- [ ] `ShortMatch(1)` and `FullMatch(1)` with the normal planner, after the latest changes

Each match writes `report.json` and its save to `TestResults/CpuMatches/<time>-<length>-seed<seed>/`.

## Not covered yet

Matches end level (tiebreaker `None`), so extra time and shootouts are not exercised. PR 94 lists known CPU gaps there.
"Rejected inputs" in a report includes accepted header and set-piece clicks that the game does not mark as used.
