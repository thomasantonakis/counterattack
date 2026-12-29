# Ted Lasso: verification checklist

Ted Lasso is the CPU manager after Mike Bassett. Mike stays in the game exactly as he is. `ManagerTactics.generation` says who is
playing, and every new idea is behind `QuickManager.IsTed`.

Fixture: `TedLassoTests` (EditMode, category `TedLasso`). The boards come from the match of 29 December 2026
against Mike Bassett, with the real squads and shooting lines. Each runs in both attacking directions. Where Mike plays the same board, the
test expects what he did in the match, so that a change to him is seen.

- [ ] A manager keeps the generation when saved and loaded, and old files load as Mike Bassett.
- [ ] A long ball is only worth what the rules allow (24:10).
- [ ] A ball that the opponents will collect is defended (10:23).
- [ ] An attack that is over moves to defend (44:40).
- [ ] A run with the ball has its end before it starts, and takes the offside line along (31:03, 20:46).
- [ ] The free step after a tackle starts the run, or opens the way back (24:10, 42:44).
- [ ] A pass is played where nobody rolls for it (30:03), and the goalkeeper is the way out (42:53).
- [ ] The goalkeeper steps for who gets the ball, does not leave the goal for a loose ball, and stands where the shot still has to pass (15:35, 27:49, 12:57).
- [ ] The best headers go up for a corner, and the goalkeeper stays in goal.
- [ ] The nearest defender stays with a forward who can get the ball next, also with a team-mate in the passing lane. Somebody gets between a runner and the goal.
- [ ] `QuickManagerTests`, `TheGafferTests` and the `CpuLeague` tests still pass: Mike is unchanged.
- [ ] Full matches Ted v Mike on seeds not used before, with the criterion written down before they start: wins minus losses at least
  twice the square root of wins plus losses, and no freeze.

29 December 2026: **a trial version.** Ted can be chosen because the owner wants to play him, not because he passed. Two sets of 48 matches
missed the criterion: 23 won, 8 drawn, 17 lost, and 23, 12, 13 with a later version. The version of today won 11, drew 11 and lost 10. No match froze.
