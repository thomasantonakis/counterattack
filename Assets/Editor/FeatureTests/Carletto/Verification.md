# Carletto: verification checklist

Carletto is the CPU manager after Ted Lasso. He plays as Ted does, and everything new is behind `QuickManager.IsCarletto`. Mike and Ted do not change.

Fixture: `CarlettoTests` (EditMode, category `Carletto`).

## Round 1: draft, end of the half, the best finisher, free kicks
Tested:
- [x] Carletto is the third manager in the list for Single Player. The same list is used in Campaign, where the draft is not his own yet.
- [x] Draft: a 6 counts extra, a good dribbler (5 or more) is taken when one is found, the quicker one first, and a player can be kept from the other manager.
- [x] Line-up: the squad Ted had against the owner starts with Poulsen in it. A dribbler who shoots is the number 10.
- [x] Stoppage time: he offers and accepts when a goal is out of reach in the best case, and always when he wins with the whistle. Mike and Ted play on.
- [x] The opponents' good finishers are offside or marked before the ball comes, and one behind the line counts when a runner with the ball can put them onside.
- [x] Free kicks: two takers, headers onside, a shooter for the short pass. Shot, short pass or cross, whichever the defence leaves. A wall and marked headers
  when defending, and the goalkeeper in the middle of the goal line.
- [x] Full matches (`CpuMatchPlayerPlayModeTests.CarlettoAgainstTed` and `CarlettoAgainstHimself`, explicit): no freeze, no error.

By the owner:
- [ ] The packaged main menu shows the new version, and Carletto can be chosen in Single Player.
- [ ] A draft and a match against him.
