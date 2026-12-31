# Repeated work during a match

Trello cards 322, 320 and 319. Measured in the Editor on a 4-core Intel Mac, 31 December 2026, version 0.16.2, median times.

| Work | Before | After |
|---|---|---|
| Fingerprint of the match, usually twice per logged event | 5.0 to 5.5 ms | 0.3 to 0.7 ms |
| Stats panel, once per second | 13.8 to 14.7 ms | 1.2 to 1.3 ms |
| Recording a person's click in Single Player, 1st to 300th | 8 to 14 ms | 1.5 to 4.2 ms |
| Highest event number, 4,415 events | 0.10 ms, growing | below 0.001 ms |
| CPU match of 15 minutes with the event log, seed 1 | 144 s | 87 s |

Nearly all of it was one search of the whole scene for the players. `PlayerToken.InLoadedScenes` remembers the result until a
player is made or removed or a scene is loaded. Hexes no longer poll their highlight switch: the Inspector reports a change
through `OnValidate`, and code uses `SetOccupancyHighlightsVisible`.

## Checks

- [x] The same match, seed 1, before and after: all 4,415 saved events are equal, including both fingerprints of each event.
  Only time stamps and the random contest numbers were left out. The rest of the save differs only in `lastLogWrittenUtc`.
- [x] EditMode `MatchPerformanceEditorTests`: 6 passed
- [x] PlayMode category `MatchPerformance`: 1 passed
- [x] Existing EditMode fixtures for saves, statistics, substitutions, lineups, traces, hexes and managers: 398 passed
- [x] Existing PlayMode fixtures for the same, for online saves and rosters, and a match against each manager. Results are in
  `TestResults/GameplayRegression/Runs/20261231T16*`
- [x] Complete EditMode suite: 3,498 passed, 0 failed, 9 skipped (live online tests), 21 min 31 s, `20261231T173705614Z`
- [x] Complete PlayMode suite: 2,781 passed, 6 failed, 31 skipped (started by hand only), 4 h 51 min, `20261231T183510967Z`.
  The six were two older tests that still expected rules changed before 0.16.2: [M] during a High Pass that is being aimed,
  and a snapshot offer after a blocked shot. Both tests now follow those rules and pass
- [ ] A packaged game, and online play on two machines

`MeasuredMatch` (Explicit, about 90 s) prints the costs again and keeps the match in `TestResults/CpuMatches/`.
