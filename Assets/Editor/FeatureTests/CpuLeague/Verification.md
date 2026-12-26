# CPU league

Managers play each other, the best stay, their children and a few newcomers take the other places. Everything is kept as
files in one folder, so several copies of the game can play in the same league.

1. Put a `league.json` in the folder (fields: `CpuLeague.Settings`; `sourcePath` is the absolute path of the squads).
2. In the open Editor: `bash Documentation/Setup/RunCpuLeagueMac.sh editor 60`.
3. With the built Mac game: `bash Documentation/Setup/RunCpuLeagueMac.sh game 2` plays two matches at a time.
4. `... stop` stops after the current matches, `... report` opens the report. The script lists the settings for a new league.

The script makes the `league.json` itself. The report is `index.html` in the league folder. It is written before and after every
match and opens straight from disk. `matches.csv` holds the same list for a spreadsheet. Each match keeps a recording of about
0.2 to 1 MB: a replay shows what happened, also in a frozen match, and does not play the match again.

`CpuMatchReview` reads each recording and flags moments. The page plays a match by itself, one row and one movement per
action, then the next match. Freezes come first and are counted at the top. "To check" lists the flagged moments and
keeps your answers ("Looks fine", "Problem", a note) in that browser. "My notes" gives them as text to paste.

- Broken: froze, errors, going in circles (400 choices while the ball stays where it is).
- Looks odd: a forward who did not tackle near the opposing box, a goalkeeper who stayed before a goal, the same
  choice 4 times, nothing for 15 seconds, the ball at rest for more than 170 choices, abandoned.
- Worth watching: red card, penalty, a duel won high that led to a goal, a late goal that changes the result, a win by 5 or more.

`season-NNN.json` holds the managers and fixtures, `season-NNN-table.json` the final table, `season-NNN-matches/` the results.

- [x] EditMode `CpuLeagueTests`: 16 passed, with the report, the recording and the moments to check. A child differs from its
  parents in at least 4 tactics; one in 10,000 used to be an exact copy.
- [x] League in the Editor, 25 December: 3 seasons, 76 matches of 15 minutes, no locks or errors after the last fix. The season 2
  champion won 2 and drew 2 of its 4 direct matches against `Baseline` (goals 9-4, expected goals 11.6-2.8). That is a small sample.
- [x] Larger league (`Large`, 16 managers), 25 December: 150 matches of 15 minutes, no errors, about 40 s each. Nothing was
  reported as frozen, but the recordings showed 5 matches in which the ball lay still for 3 to 14 minutes. Causes and
  fixes: see `QuickManager/Verification.md`. The same 5 fixtures, and one with a long rest, were played again with the same
  managers and seeds after the fix: all 6 played out in 38 to 44 s.
- [x] `Human` league (12 managers, human pace), 26 December: 3 seasons, 160 matches, all finished, no errors. Two matches froze at half-time
  and were played to the end with the same seeds after the fixes: see `RestartStalls/Verification.md`. The champions are not
  clearly better than `Baseline`: season 1's champion won 3, drew 3 and lost 2 of 8 matches (goals 8-6), season 2's won 3, drew 2
  and lost 3 (goals 12-12).
- The Editor does not give back all graphics memory between matches. After 26 hours of matches and tests it held 15 GB and a match took 64 to
  83 s instead of about 31 s. Restart the Editor before a long league.
- [ ] Built game with `-cpuLeague`, one copy and then two. Not run yet: the build is started by hand.
