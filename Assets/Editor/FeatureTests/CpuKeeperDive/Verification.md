# CPU goalkeeper answers a dribbler in reach

A dribbler who runs into the goalkeeper's reach waits while the goalkeeper chooses to dive or not. The CPU refused to
decide, or to roll, because the dribbler was still marked as moving, so the match stopped. This also happened in a normal
match against the CPU. Found by the CPU league, season 2, match 1.

A quick manager weighs the dive: the chance to win the ball against a possible penalty and card (`DiveWill`, `CardFear`).
When the ball enters the box, the goalkeeper takes the free move only if it gives a better position. Tests: `QuickManagerTests`.

- [x] PlayMode category `CpuKeeperDive`: choice and rolls, both attacking directions. All 4 fail without the change.
