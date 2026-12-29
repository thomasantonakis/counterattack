# Quick manager

A CPU manager for unattended matches. It answers at once from numbers instead of the normal search, and only ranks actions
the game itself lists as legal. Used only when a team is given a `ManagerTactics` in `CpuMatchOptions`; normal play is unchanged.

- `ManagerTactics`: one multiplier around 1 per `Tactic`. This is what a league keeps, breeds and drops.
- `TacticalBoard`: one number for how promising the position is for the team in attack.
- `QuickManager`: picks the action, and moves the player who changes that number most, one move after another.

- [x] EditMode category `QuickManager`: 110 passed (the shape test fails without the new prices), with the goalkeeper's dive and free move, who tackles whom, and the two stalls below
- [x] PlayMode, by name: `QuickShortMatch(1..3)`, `QuickFullMatch(1)`

Red cards, 25 December: with the strictest referee (Webster, leniency 2) two full matches had 13 reds. All were second yellows, none
came from behind, and all were chosen 11 to 20 hexes from goal. Fouls: 52 in 373 duels, 0 in 36 steals (a steal is a foul
only against a running dribbler). Unattended matches now use the most lenient referee (Read, leniency 5).

## Tackle or stand off

A tackle is compared with only standing there, which blocks passes, crowds the dribbler and may steal the ball if they run on.
The board is valued after each outcome (won, lost, loose ball, foul), with the free step the winner gets and the loser stunned.

- 7, 9, 10 and 11 always tackle a player who builds up near their own box (8 or more hexes from the halfway line), even
  against the odds. They also run there to get in reach. A substitute counts while among the team's four furthest forward.
- Everyone else weighs the odds.
- Cards hardly matter, except for a player who is much better than the rest of the team, and less towards the end.
- The reason ("wins 20%, worth +0.05 against standing off") is kept in the replay.

## Keeping a team shape

Each move used to be judged only by what it does for the ball. The same good hex drew several players: full-backs and centre-backs
stood shoulder to shoulder, and nobody held a line. `TacticalBoard.ShapeCost` now adds two prices, which the league can breed
(`Tactic.Shape`, `Tactic.Spacing`):

- Distance from the player's place in the game's 4-4-2, by shirt number. The lines follow the ball up and down, lean to its side,
  spread with the ball and close up without it. The first 2.5 hexes are free. A substitute takes the free place.
- Standing within 3 hexes of a team-mate (2 when defending). Two defenders may still close in on the ball together.

The player on the ball and the goalkeeper are not affected.

## Two ways to stand still, found in recordings

- A loose ball nobody wanted. The taker of a throw-in may not touch the ball next, but the manager kept choosing that player to
  fetch it. And when no player was in reach, each found the own position worth more than the run. Now each phase somebody
  has to come closer to a loose ball than the whole team was. A throw that nobody reaches goes towards a team-mate;
  before, it went to the first hex in the list, next to the own goal line.
- A player walled in at the touchline. Defenders on the three hexes inside the pitch block every kick, so only a nutmeg helps.
  The game did not offer that player to a CPU, because there was no free hex, although a person can choose the player. Now it
  does. The team gets one phase to help, then the nutmeg comes first.

## Set pieces, snapshots and the kick-off, 26 December

From the owner's remarks on the recordings:

- Half of all set-piece moves went to a player who had already moved. Each move now brings another player, who may go anywhere
  the rules allow. Before, only places within six hexes were considered.
- A snapshot is compared with what follows without it: a better place in the same run, or a full shot if no tackle comes first
  (`WantsSnapshot`). A dribbler also runs towards a snapshot that is within the pace left (`SnapshotAhead`).
- Having the ball where an opponent can run up and tackle has a price (`RiskOf`, bred as `Tactic.BallSafety`). It counts for
  passes and dribbles, and much more after a kick-off, so the ball goes back to somebody out of reach. It does not count for a
  player who has a good snapshot at once. At full strength it halved the duels and kept players out of the box.
- Declining a snapshot no longer ends the run: with pace left the dribbler takes another step if that leads to a better place.
- Most declined snapshots were not a choice at all: see `CpuInputAcceptance/Verification.md`.

Measured in the `Human` league, 48 matches between managers per season. Season 1 is from before this change.

| | Season 1 | Season 2 | Season 3 |
|---|---|---|---|
| Set-piece moves by a player who had already moved | 49% | 21% | 24% |
| Different players moved, per side and set piece | 4.8 | 7.9 | 7.9 |
| Snapshot offers taken | 72% | 94% | 96% |
| Receiver of the kick-off tackled in the first Movement Phase | 53% | 3% | 2% |
| Duels per match | 70 | 35 | 27 |
| Goals per match (human matches: 2.54) | 2.85 | 2.40 | 1.94 |

Play has become more careful than people play. The change to the price of losing the ball halved the duels, and the league goes on in that
direction: the average `LossFear` rose from 1.02 to 1.53.

## Care in the build-up, courage near the goal, and the best angle, 26 December

From the owner's remarks after season 3:

- The price of being tackled (`RiskOf`) and of losing the ball (`LossPrice`) falls from the halfway line to the opposing box.
  How much of its care a team gives up there is bred as `Tactic.Boldness`.
- Near the opposing goal a player is worth what the player can do with the ball (`TakeOn`): more for a good dribbler, less with
  strong tacklers in reach. It counts for passes, throw-ins, dribbles and the choice between them.
- A dribbler in the box looks at every hex within the pace left (`SnapshotInRun`), goes to the best angle and shoots from
  there. Each step next to a defender can lose the ball, and that counts.
- A snapshot is worth what is left after the defence's best answer: one defender or the goalkeeper moves two hexes
  (`ShotAfterAnswer`). A stunned defender may not. The defending CPU now makes exactly that move; before, it went to the hex closest to the middle of
  the goal.

From the owner's interview (`Documentation/Plans/CpuTacticsPlaybook.md`), first part:

- The score and the clock change the tactics (`AdaptToTheScore`): behind near the end, more players forward and everybody
  tackles; ahead, fewer risks with the ball but the same wish to score.
- A shot at a goalkeeper with poor handling is worth more to a team with good headers (`CornerHope`). With three of them against
  handling 3 or less, every snapshot is taken (`CornersAreWelcome`).
- A won header goes to a good dribbler, or to a player who can shoot from there or reach the box (`AfterTheHeader`).

A plan for every attack (`TacticalBoard.Plan.cs`, bred as `Tactic.Planning`):

- The best chain of up to three passes, on the ground or in the air, to a player who can finish. It is looked for again at every
  choice, so it changes when the defence closes a way, and otherwise only for one that is clearly better.
- Passes, throw-ins, dribbles and every move of a player count what can follow. Defenders move against the plan as well.
- The replay shows the plan with each pass and each choice of action.

- [x] Compiles in the Editor
- [x] `ASnapshotIsWorthWhatTheGameGivesAfterTheBestAnswer`: same numbers as `ShotManager` for every possible answer
- [x] `QuickManagerTests`: 196 passed, 26 December
- [x] `ADribblerWhoDoesNotShootYetGoesOn` in the middle now goes on when the game's own numbers are better from another hex in
      reach. Before, it had to shoot at once
- [x] One full match: 56 seconds, 3-2, no freeze and no error
- [ ] A new league season: goals, duels, shots and time per match against season 3

The tests found that the search for a snapshot skipped places beside the goalkeeper, where the shot is worth most. Fixed.

Defending, from the search for bad moves in the recordings (27 December, `TacticalBoard.Runs.cs`):

- A defender's step is judged with the offside line it makes (`Tactic.OffsideTrap`).
- Free places in the box that a forward reaches in one run are a danger that defenders close (`Tactic.BoxRuns`). A defender
  between the ball and the goal makes a run with the ball worth less, one who runs behind does not.
- The goalkeeper comes out while the ball is far away (`Tactic.KeeperSweeps`) and stays in reach of a long ball in the air.
- The back four stays deeper (`Tactic.LineDepth`).
- A long ball is worth less from a player whose long balls rarely arrive, and nothing in reach of the goalkeeper.

- [x] Compiles in the Editor
- [x] `QuickManagerTests`: 220 passed, 27 December. The run did not write its result file, because the Editor stopped behind
  the lock screen after the last test. The cases are in its `progress.jsonl`
- [x] `CpuMatchPlayerEditorTests` again with the deeper line: 16 passed
- [x] Full matches against the CPU without it: numbers in `Documentation/Plans/CpuTacticsPlaybook.md`
- [ ] Free shooters in the box did not become fewer. Not solved

Care and the height of the line (27 December, later):

- Much more care with the ball in the build-up, which fades towards the opposing box (`RiskOf`).
- The back four holds the line the pace of the main shooter + 1 hexes in front of the box (`Tactic.HoldLine`), the owner's rule.

- [x] `QuickManagerTests`: 276 passed. `CpuMatchPlayerEditorTests`: 16 passed
- [x] 204 full matches (`Care2`, `Care3`, `Hold2`): no freeze. Numbers in the playbook
- [x] The line is where the rule wants it at 147 of 191 passes, measured in the recordings
- [x] `TheGoalkeeperPlaysTheBallBeforeAForwardCanTackle`: failed before the fix, 6 passed after it
- [x] With the goalkeeper fix `QuickManagerTests`: 282 passed, `CpuMatchPlayerEditorTests`: 16 passed, 24 full matches: no freeze
- [ ] Stronger than the CPU of 26 December: not shown. It took fewer points in 24 matches (`Now1`)

The Gaffer after the owner's first match against it (28 December, from 50 comments; category `LiveMatch`):

- Keeps the ball. A pass, a run and a long ball each count what losing the ball there leads to, measured in the matches.
- A pass counts for the whole attack: it arrives, the receiver keeps the ball, and what follows, multiplied.
- Trapped in front of the own goal, the ball is cleared. A pass or a movement phase that costs more than it brings now counts
  with its cost. Before, neither could count less than nothing, so a clearance never won.
- Tackles count as they went in the matches: in the own half as the duel says, in the other half less, and less again from further away.
- Whoever wins a tackle uses the free step for safety, a pass or a better place.
- A free header goes to a hex that a team-mate, or the player who heads it, surely reaches first.
- The goalkeeper, the back line and the forwards: loose balls, long balls, free kicks and offside, one test per comment.

- [x] Compiles in the Editor
- [x] `QuickManagerTests` 424 passed, `TheGafferTests` 11, `CpuMatchPlayerEditorTests` 16, `ActionSequenceEditorTests` 14, PlayMode
  `StealAfterTacklePlayModeTests` 6, `RestartStallsPlayModeTests` 34, `AgainstTheGaffer(1)` and `WholeMatchWithTheGaffer(1)`: none failed
- [x] 16 full matches of this version against the one of that morning (ef88abf0), league `NewVOld11`: 9 won, 4 drawn, 3 lost, no freeze.
  1.62 goals against 0.75, 1.3 long balls a match against 3.5, 48 minutes on the ball against 34. Two rounds with other seeds just before
  the last fixes: 10 won, 3 drawn, 3 lost and 10 won, 2 drawn, 4 lost
- [ ] All 8 balls it lost near its own goal in those 16 matches became a shot against it
- [ ] It is still tackled more often than the version before (3.6 a match against 2.3), mostly in the other half

The Gaffer, night of 28 to 29 December (losing the ball near the own goal, and two mistakes from the matches):

- The player on the ball looks over the whole run that is left to get out of the tacklers' reach (`RiskAhead`), not only at the next step.
- The goalkeeper does not leave the box to tackle, because there his hands do not count (`TackleGain`), and an empty goal has its price (`KeeperGain`).
- Defenders get back between the ball and the goal (`Guards`).
- After a foul only defenders who can still move count as a danger for playing on (`PlaysOn`).
- A nutmeg next to the goal line needed a hex on the pitch (`NutmegLandingSpace`). Replaced the same day by the owner's rule, below.

- [x] Each new test failed without its change. Exceptions are the cases that guard what must stay the same
- [x] `QuickManagerTests` 462 passed, `TheGafferTests` 11, `CpuMatchPlayerEditorTests` 16, `ActionSequenceEditorTests` 14,
  `NutmegLandingSpaceTests` 4, PlayMode `StealAfterTacklePlayModeTests` 6, `RestartStallsPlayModeTests` 34,
  `LegacyNutmegSelectionPlayModeTests` 15, `AgainstTheGaffer(1)` and `WholeMatchWithTheGaffer(1)`: none failed
- [x] 48 full matches against the version before (0795fbc9), leagues `NewVOld16` to `NewVOld18`: 26 won, 12 drawn, 10 lost, 65 goals
  against 37, expected goals +0.65 +-0.17 a match, no freeze
- [x] Lost the ball near its own goal by a tackle or a ground pass 11 times in those matches, the version before 40 times. A shot followed 8 and 31 times
- [ ] Less dribbling and more care (`DribbleUrge`, `LossFear`, `BallSafety`) looked better in 127 matches, but not clearly in 64
  separate ones (25 won, 16 drawn, 23 lost). Values unchanged
- [ ] Still tackled as often as the version before, now mostly higher up the pitch

Nutmegs on the goal line (29 December, the owner's rule, `NutmegLandingSpace/Verification.md`):

- The goal counts as a free place behind the defender. The Gaffer steps into it whenever it is offered.

- [x] `ANutmegOnTheGoalLineEndsInTheGoal`: after a nutmeg past the goalkeeper it stopped beside the open goal, 2 of 4 failed before the
  change, 4 passed after it

Known weaknesses: moves are chosen one by one, so
combinations of two moves are not seen.
