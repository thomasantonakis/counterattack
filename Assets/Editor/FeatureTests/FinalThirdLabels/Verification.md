# FINAL THIRD labels: verification

The FINAL THIRD labels on the pitch flash in the colours of the team that can move there. After Save and Hold with [K] and the moves
of both sides, the goalkeeper chooses [D] or [K]. Nobody can move any more, so nothing flashes.

- [x] `FinalThirdLabelsPlayModeTests` (PlayMode, 8 cases): a held shot and a picked up ball, both directions, [D] and [K]. The labels
  flash during the moves and stop at the choice. All 8 failed on the earlier code.
- [x] 30 December 2026: these 8, EditMode `RoomPresentation` 19, PlayMode `FreeKickSaveContinuation` 4 and `GoalkeeperPickup` 41 passed.
- [ ] In the packaged game: hold a shot, press [K], finish the free moves. The label is still at the [D] or [K] choice.
- [ ] Online: the guest sees the same. The host sends the label state from the same function.
