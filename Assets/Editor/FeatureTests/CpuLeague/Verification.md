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

`CpuMatchReview` reads each recording and flags moments. The page lists them first, plays each from 9 seconds before, and
keeps your answers ("Looks fine", "Problem", a note) in that browser. "My notes" gives them as text to paste.

- Broken: froze, errors.
- Looks odd: red card, a forward who did not tackle near the opposing box, a goalkeeper who stayed before a goal, the same
  choice 4 times, nothing for 15 seconds, the ball at rest for 60 seconds, abandoned.
- Worth watching: penalty, a duel won high that led to a goal, a late goal that changes the result, a win by 5 or more.

`season-NNN.json` holds the managers and fixtures, `season-NNN-table.json` the final table, `season-NNN-matches/` the results.

- [x] EditMode `CpuLeagueTests`: 10 passed, with the report, the recording and the moments to check
- [x] League in the Editor, 25 December: 3 seasons, 76 matches of 10 minutes, no locks or errors after the last fix. The season 2
  champion won 2 and drew 2 of its 4 direct matches against `Baseline` (goals 9-4, expected goals 11.6-2.8). That is a small sample.
- [ ] Built game with `-cpuLeague`, one copy and then two. Not run yet: the build is started by hand.
