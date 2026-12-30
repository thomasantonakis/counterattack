# [G] sends the defending goalkeeper back to the middle of the goal line: verification

- [x] `GoalkeeperBackToGoalPlayModeTests` (PlayMode, 44 cases), both directions.
  - Corner and free kick, before the moving sequence and just before the kick, with and without the goalkeeper selected first: the goalkeeper goes there and the set piece goes on to its normal next step. These 16 cases failed on the earlier code.
  - A team-mate or an opponent on the hex, or the goalkeeper already there: not offered, and the key does nothing.
  - No other set-up step has the key.
  - Online: only the defending team gets the action, and not when somebody stands there.
- [x] 30 December 2026, related sets: EditMode `OnlineContextKeys` 45, `OnlineSaveResume` 45, `KeyboardShortcuts` 9, `RulesViewer` 11, `TacticalRules` 27; PlayMode `StationaryKeeperHeader` 4 ([G] at a high pass), `SetPiece` 74 (40 of them are the cases above), `FreeKick` 36, `ApprovedRuleDecisions` 37, `RulesViewer` 4.
- [ ] `RulesViewerPlayModeTests.RoomPreservesExistingPause` failed once in five runs, at the check after a clicked link, and passed in the other four. Watch it.
- [ ] In the packaged game: a corner against, with [G] at both goalkeeper moves.
- [ ] Online on two machines: the other manager sees the goalkeeper move.
