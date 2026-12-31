# The Gaffer: verification

The Gaffer is the CPU that learns in the league (`QuickManager`), selectable as **AI difficulty: Mike Bassett** or **Ted Lasso** in a new
single-player match. Its matches write a live record (`LiveMatchFeed`) for the page in `Documentation/Setup/LiveMatch`.

- [x] `TheGafferTests` (EditMode): who is played by it, the option on the new match screen, explanations change nothing,
  substitutes in the record.
- [x] `CpuMatchPlayerPlayModeTests.AgainstTheGaffer` (PlayMode, explicit): a match in Room with the home team as a person's.
  It has to finish, and the record has to have every choice of both sides.
- [ ] In the packaged game: the option is on the new match screen, the match starts, the page follows it.

Run on 28 December 2026: `TheGafferTests` 11 of 11, `AgainstTheGaffer(1)` passed (one half of 15 minutes, 90 s).
`WholeMatchWithTheGaffer(1)` (two halves of 45 minutes) has its own case.

Later on 28 December 2026, with the version that answers the owner's 50 comments: `TheGafferTests` 11 of 11, `AgainstTheGaffer(1)` and
`WholeMatchWithTheGaffer(1)` passed without an error. They had found two: the ball is not on a hex yet in the first frame, and a choice
without a target could not be written down. Free moves before a kick-off are no longer counted as clicks of a person.

29 December 2026: the present version is called Mike Bassett (`AIManager.GafferPersona`). A clearly stronger one gets the name of a
better manager: Ted Lasso, Big Sam, The Tinkerman, The Special One, Fergie. Matches saved under The Gaffer go on against the present
version. `TheGafferTests` 13 of 13, and `AgainstTheGaffer(1)` passed under the new name.

30 December 2026: `GafferThrowInPlayModeTests` (PlayMode, 4 cases): at a person's pace Ted Lasso and Mike Bassett send one player to a
throw-in. With the earlier `ThrowInManager` both sent two, as in the owner's match. League matches skip the jump and never showed it.
`CpuMatchPlayerPlayModeTests.SavedMatches` (explicit) goes on with the copies of saved matches in `TestResults/CpuMatches/Saved`. Each
one has to come back as it was saved (score, half, ball, players, injuries, bookings) and to end. The original save is only read.
