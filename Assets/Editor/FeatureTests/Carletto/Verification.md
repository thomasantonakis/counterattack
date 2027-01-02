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

## The owner's verdicts on the first night league, 2 January 2027 (`CarlettoTests.Night.cs`, on the recorded boards)
- [x] Throw-in near the own goal: the goalkeeper comes close in both phases and can be thrown to. He stays in goal for a throw further up.
- [x] Running back: another good tackler goes instead of Pavlovic. Murphy had just jumped for a header and could not move in that phase.
- [x] Free kick through an arc: a high pass, a pass back, or a pass at the same risk that ends in a shot. Not one into a corner without a shot.
- [x] One of those who stay behind marks the finisher the opponents left upfield, also when he stands further than 15 hexes from the ball.
- [x] Near the goalkeeper: he can dive at a dribbler up to three hexes away in his own column. That is counted on a run, and a good shot is taken at once.

By the owner:
- [ ] The packaged main menu shows the new version, and Carletto can be chosen in Single Player.
- [ ] A draft and a match against him.
