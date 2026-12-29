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
- [ ] `QuickManagerTests`, `TheGafferTests` and the `CpuLeague` tests still pass: Mike is unchanged.
- [ ] Full matches Ted v Mike on seeds not used before, with the criterion written down before they start.
