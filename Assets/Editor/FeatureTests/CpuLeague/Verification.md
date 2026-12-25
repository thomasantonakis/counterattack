# CPU league

Managers play each other, the best stay, their children and a few newcomers take the other places. Everything is kept as
files in one folder, so several copies of the game can play in the same league.

1. Put a `league.json` in the folder (fields: `CpuLeague.Settings`; `sourcePath` is the absolute path of the squads).
2. In the Editor: run `CpuMatchPlayerPlayModeTests.League(60)` by name. It continues `TestResults/CpuMatches/League`.
3. With the built Mac game: `bash Documentation/Setup/RunCpuLeagueMac.sh 2` plays two matches at a time.
4. To stop after the current match, create a file named `stop` in the folder.

`season-NNN.json` holds the managers and fixtures, `season-NNN-table.json` the final table, `season-NNN-matches/` the results.

- [x] EditMode `CpuLeagueTests`: 7 passed
- [x] League in the Editor, 25 December: 3 seasons, 76 matches of 10 minutes, no locks or errors after the last fix. The season 2
  champion won 2 and drew 2 of its 4 direct matches against `Baseline` (goals 9-4, expected goals 11.6-2.8). That is a small sample.
- [ ] Built game with `-cpuLeague`, one copy and then two. Not run yet: the build is started by hand.
