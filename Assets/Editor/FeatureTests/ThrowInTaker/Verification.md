# One throw-in, one taker

The owner's match on 30 December 2026: at 35:53 two players were chosen for the same throw-in. Both went to the ball, and one of them
then left with it in the movement phase (Trello card 328).

The choice stayed open for the whole second in which the first taker jumps to the ball. A second click, a second choice of the CPU, or
the time running out in Experienced sent another player to the same hex and started a second movement phase.

`ThrowInManager` now closes the choice when the first taker is accepted (`IsResolvingTaker`). Until the taker arrives, clicks are
ignored, no other taker is offered, and the decision time waits. Online matches already had this rule.

- [x] `ThrowInTakerPlayModeTests` (PlayMode, both sides of the pitch): two players, the same player twice, somebody on the hex, the time
  running out before and after the choice, the next throw-in, and what is offered. All 14 failed before the change
- [x] Nobody can win the ball before the throw: an opponent next to the taker has no tackle (2 cases, passed before and after)
- [ ] By hand: click two players quickly at a throw-in
