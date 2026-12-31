# Ted Lasso: verification checklist

Ted Lasso is the CPU manager after Mike Bassett. Mike stays in the game exactly as he is. `ManagerTactics.generation` says who is
playing, and every new idea is behind `QuickManager.IsTed`.

Fixture: `TedLassoTests` (EditMode, category `TedLasso`). The boards come from the matches of 29 and 30 December 2026
against Mike Bassett and Ted Lasso, with the real squads and shooting lines. Each runs in both attacking directions. Where Mike plays the same board, the
test expects what he did in the match, so that a change to him is seen.

- [ ] A manager keeps the generation when saved and loaded, and old files load as Mike Bassett.
- [ ] A long ball is only worth what the rules allow (24:10).
- [ ] A ball that the opponents will collect is defended (10:23).
- [ ] An attack that is over moves to defend (44:40).
- [ ] A run with the ball has its end before it starts, and takes the offside line along (31:03, 20:46).
- [ ] The free step after a tackle starts the run, or opens the way back (24:10, 42:44).
- [ ] A pass is played where nobody rolls for it (30:03), and the goalkeeper is the way out (42:53).
- [ ] No roll is given away in front of a receiver who can have the ball to feet (30:03 against Mike Bassett, 30 December 2026).
- [ ] A short pass after a loose ball goes six hexes at most. The goalkeeper runs on to a back pass and backs off, but only if he gets clear of every
  tackle. Otherwise it is the short pass or the long ball, whichever is worth more (8:29 against Ted).
- [ ] A loose ball that is certain is picked up with the last move that helps (8:21).
- [ ] Nobody runs back and forth: not the goalkeeper with the ball after he fetched it, and nobody without the ball while the same team attacks and
  the ball stays in the same area (match 014 of the round of 30 December 2026). To fetch the ball and come back with it is fine.
- [ ] A player who looks for a better angle keeps one plan for the whole run, and the goalkeeper does not walk across his box and back while the
  ball lies still (matches 010 and 007 of the second round of 30 December 2026).
- [ ] With too few players behind the ball, the moves go to whoever can still get to the player on the ball (22:42 and 24:07 of the owner's match).
- [ ] A tackle comes last: with moves to spare somebody first runs into the space where a pass reaches him (22:00 of the owner's match).
- [ ] With the ball the back players go up too, and together when the moves are free (10:58 and 17:48).
- [ ] A corner goes to the good header when that is worth more than the short pass (17:48).
- [ ] At a corner one man more stays behind than opponents who wait there onside, and the best headers go up first (17:48).
- [ ] A first-time pass goes a hex ahead of the receiver, who steps on to it (9:59).
- [ ] With nobody near, a player with hexes left runs on (40:57).
- [ ] After a foul the free step does not go into the reach of a tackler, and with tacklers in reach of every step it is the free kick (45+).
- [ ] Who jumps for a header is weighed against the hole that is left, and the best header around gets there first (13:53).
- [ ] With one added action left he shoots, and with more he may still run (half-time).
- [ ] A weak tackler does not go in from behind early in the match (3:59).
- [ ] After a kick-off the defenders move before the goalkeeper (0:27).
- [ ] The free hex at a first-time pass goes to whoever makes the shot or the pass harder, near or far from the goal.
- [ ] A lost ball costs more when opponents are free to run (17:48, 18:27).
- [ ] The goalkeeper steps for who gets the ball, does not leave the goal for a loose ball, and stands where the shot still has to pass (15:35, 27:49, 12:57).
- [ ] The best headers go up for a corner, and the goalkeeper stays in goal.
- [ ] The nearest defender stays with a forward who can get the ball next, also with a team-mate in the passing lane. Somebody gets between a runner and the goal.
- [ ] Throw-ins (31 December 2026): the taker is a good dribbler from far away, somebody comes within six hexes, and with nobody open the optional phase is
  played before the throw. The goalkeeper goes to a loose ball near his goal that nobody else reaches.
- [ ] The order at a throw-in: a team-mate in reach who keeps it or plays it back to the taker, then a short throw that somebody picks up and keeps,
  and only then the optional phase. A marked receiver plays it back to the taker.
- [ ] At a corner against him the best headers have somebody within two hexes, not only the short passes.
- [ ] Own corner: a good passer who is not needed in the box takes it, the two best headers stand near the penalty spot, a quick shooter waits for the
  short pass, and at least two stay behind.
- [ ] Own penalty: four on the halfway line and nobody deeper. In the last minutes the other five stand slightly higher, earlier at the edge of the box.
- [ ] Before the last minutes he does not tackle from behind for a small gain.
- [ ] After a forward pass the passer steps up into the line, so that opponents behind it are offside.
- [ ] A defender who stands next to the ball is offered [T] when he is selected, and tackles without moving when that is his best move. The missing option was a fault in the list for every CPU, so Mike Bassett has it too.
- [ ] A pass next to a team-mate who can shoot in the box is compared with a run and a cross. A snapshot is taken at once unless a run brings clearly more.
- [ ] Nobody runs back near the place he left, also when no action was counted in between. The better dribbler picks up a loose ball.
- [ ] `QuickManagerTests`, `TheGafferTests` and the `CpuLeague` tests still pass: Mike is unchanged.
- [ ] Full matches Ted v Mike on seeds not used before, with the criterion written down before they start: wins minus losses at least
  twice the square root of wins plus losses, and no freeze.

29 December 2026: **a trial version.** Ted can be chosen because the owner wants to play him, not because he passed. Two sets of 48 matches
missed the criterion: 23 won, 8 drawn, 17 lost, and 23, 12, 13 with a later version. The version of today won 11, drew 11 and lost 10. No match froze.

31 December 2026: a third set, 144 matches with version 7713e948, missed the criterion as well: 58 won, 46 drawn, 40 lost. A fourth set of 144 new matches
was fixed before it started, with the version of the throw-ins and the tackle without moving. It passes with wins minus losses of at least twice the
square root of wins plus losses, and no freeze. No matches are added to it afterwards.

Result of the fourth set (version 51cff180): passed. 66 won, 35 drawn, 43 lost, a lead of 23 where 20.9 was needed; goals 114 to 87, chances 0.78 to
0.53 per match, no freeze. Goals recounted from the replays agree, and no match is a copy of another. Read it with care: it was the fourth attempt, the
margin is small, and the nine blocks are uneven (the first six 33 to 34, the last three 33 to 9). The better chances are the firmer evidence.
