# The target of a confirmed ground pass stays orange: verification

From the confirming click until the ball arrives or somebody intercepts it, the target hex is orange. In every assistance level: a
confirmed target is no secret, and the other manager has to know where to defend. The colour alone does not make the hex a legal
goalkeeper move.

- [x] `PassTargetStaysOrangePlayModeTests` (PlayMode, 36 cases), three levels, both directions. All 36 failed on the earlier code.
  - `ShortCorner`: the goalkeeper moves, stays with [X], or goes to the target itself.
  - `OpenPlay`: nobody near the pass, a failed interception and a won one.
- [x] High Pass and Long Ball: read in the code, no change. The goalkeeper's free move comes after the ball has landed.
- [x] 30 December 2026: PlayMode `GroundPass` 79, `PublishedHighlights` 4 and `OnlineActionPreviews` 22, EditMode `GroundPass` 20 passed.
- [ ] In the packaged game: a short corner into the box, with the goalkeeper's free move.
- [ ] Online: the guest sees the same hex. The test checks only what the host sends.
