# Restarts that froze

## Final Thirds when nobody on the goalkeeper's side may move

After a save the goalkeeper can press [K]: first the players on the goalkeeper's side make their Final Third moves, then those
on the other side, then the goalkeeper chooses what to do with the ball. If everybody on the first side was excluded (stunned, or
jumped for the last header), the game dropped the whole phase. Nobody had a move left and the match froze. It happens to people too.
Found in a CPU league match (Large, season 2, match 87, 14:17). Now the empty side is skipped and the phase goes on.

- [x] 4 cases passed: both attacking directions, with and without somebody on the other side. All 4 failed without the change.

## The goalkeeper holds the last shot of the half

When the last added action was a shot that the goalkeeper held, the goalkeeper was still offered [Q] and [K] after the whistle.
After a snapshot the whistle even came late, in the middle of the goalkeeper's Final Third moves: the Movement Phase it came from was
counted only after the choice. Those moves then ran together with the kick-off set-up and the match froze. It happens to people too.
Found in a CPU league match (Human, season 1, match 3, half-time). Now that phase is counted first, and after the whistle nobody
is offered anything.

- [x] 4 cases passed: both attacking directions, shot and snapshot. All 4 failed without the change.

## The goalkeeper spills the last shot of the half

When the last added action was a shot that the goalkeeper could not hold, the whistle went only after the loose ball had already
opened Final Third moves and a Movement Phase, or a corner. Those ran together with the kick-off set-up of the next half and the match
froze. A blocked last shot takes the same way. It happens to people too. Found in a CPU league match (Human, season 2, match 40,
half-time). Now the ball still ends where it rolls, and then the whistle goes with nothing left open.

- [x] 8 cases passed: both attacking directions, and the ball reaching nobody, a team-mate, an opponent or the goal line (corner). All 8
  failed without the change.

## The last snapshot of the half goes wide

A snapshot also ends the Movement Phase that it came from. When that phase was the last added action it was counted only after the goal
kick had been set up. The whistle then went in the middle of the goal kick, its Final Third moves ran together with the kick-off set-up of
the next half, and the match froze. It happens to people too. Found in a CPU league match (Human, season 3, match 49, half-time). Now the
phase is counted first, and after the whistle there is no goal kick.

- [x] 2 cases passed, one per attacking direction. Both failed without the change.

## A high pass when regulation time runs out

The added-time roll comes before what happens to the ball, but by then the high pass had cleared its own target. Out of bounds
nobody was given the restart and the match froze. Inside the pitch nobody was allowed to head the ball. It happens to people too.
Found in a CPU league match (Human, season 2, match 2, end of the first half). The other passes keep their own copy already.

- [x] 4 cases passed: both attacking directions, inside the pitch and out of bounds. All 4 failed without the change.

## A blocked snapshot that reaches a team-mate outside the box

During the attacking side's own moves (the first four or the two after the defence) a loose ball could reach a team-mate of the dribbler.
Inside the box that team-mate was offered a snapshot. Outside the box nobody was asked for anything, and the match froze. It happens to
people too, after a blocked snapshot, a tied nutmeg or a tied goalkeeper dive. Found in a CPU league match (Full, season 2, match 21,
58:31). Now the dribbler's move is spent and the side goes on with its next player, as it does when the team-mate refuses the snapshot.

- [x] 4 cases passed: both attacking directions, in the first moves and in the two after the defence. All 4 failed without the change.
  They play the blocked snapshot. The tied nutmeg and goalkeeper dive use the same line of code and have no case of their own.

## A blocked snapshot that reaches a team-mate in the box, in the last added action or not

Inside the box that team-mate may take a snapshot [S] or go on without shooting [X]. When the shot that was blocked was tidied up, that new
choice was wiped as well: only [S] was left, so whoever did not want to shoot could not go on. When the Movement Phase was the last added
action, snapshots are not allowed any more, so nothing was left to press and the match froze. It happens to people too. Found in a CPU
league match (NewVOld4, season 1, match 6, first half, added action 7 of 7). Now the choice stays, and when no snapshot is allowed the side
goes on with its next player.

- [x] 8 cases passed: both attacking directions, in the first moves and in the two after the defence, in normal time and in the last added
  action. All 8 failed without the change.

All parts: PlayMode category `RestartStalls`, 34 cases. The 12 with a blocked snapshot were run on 28 December after this change.

The other freeze found that day, a penalty taker who already stood on the spot, has its own folder: `PenaltyTakerOnSpot`.
