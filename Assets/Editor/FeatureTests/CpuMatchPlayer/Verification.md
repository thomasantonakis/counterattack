# CPU vs CPU match player

Trello card 315. Plays a match between two CPUs in Room with the game's own managers, and reports the result and timings.

## How the clock is kept

Each frame advances game time by 1/60 s and runs as fast as the machine allows. Token and ball movement, result panels and the match clock therefore keep their normal durations. No clock or rules code changes. CPU thinking runs in its normal 6 ms per frame, so it charges what a steady 60 fps machine would charge. Frames that take longer than 1/60 s are not charged for the excess; the report shows the total as `slowFrameSecondsNotCharged`.

## Watchdog

The watchdog stops a match after 60 game seconds without any change, 300 game seconds of activity without board progress, 120 real seconds in one CPU analysis, or 90 real minutes in total. It never plays a move. Matches use Novice assistance, because Experienced plays a move when a decision times out.

## Focused checks

- [ ] EditMode fixture `CpuMatchPlayerEditorTests`
- [ ] PlayMode category `CpuMatchPlayer`: fixed step and ball movement duration

## Matches (run by name, category `CpuMatch`)

- [ ] `CpuMatchPlayerPlayModeTests.ShortMatch(1)`, one 15-minute half
- [ ] `ShortMatch(2)` and `ShortMatch(3)`
- [ ] `FullMatch(1)`, two 45-minute halves, under 15 real minutes

Each match writes `report.json` and its save to `TestResults/CpuMatches/<time>-<length>-seed<seed>/`.

## Not covered yet

Matches end level (tiebreaker `None`), so extra time and shootouts are not exercised. The audit in PR 94 lists known CPU gaps there and in goalkeeper replacement.
