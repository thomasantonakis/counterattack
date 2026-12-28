# Steals after a won tackle

Rule, confirmed by the project owner on 2026-12-28:

- The winner of a tackle who stays keeps the ball. No opponent rolls to steal it.
- A winner who steps around the beaten player into the reach of another opponent gives that opponent a roll.
- The beaten player never rolls.

Tests: `StealAfterTacklePlayModeTests` (stay, step next to the other opponent, step away from both; both directions) and
`ActionSequenceEditorTests.SpentSupportMayStealBackButStunnedSupportMayNot` for what the CPU expects.
