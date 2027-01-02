# Tactics playbook for the CPU

How the owner plays, from interviews that started on 26 December 2026. It is the source for the league CPU's rules
(`Assets/Scripts/Simulation/QuickManager.cs`). "Today" says what that CPU does at the moment.

## Round 1

### Where the goals come from
- The eleven players decide the main way to attack. Judge it before the match and act on it.
- Good headers in central defence, defensive midfield and up front are targets for high passes when the build-up is difficult.
  Win the header and head the ball to a better dribbler, or to a striker with enough pace to reach the box for a snapshot.
- Against a goalkeeper with poor handling: as many snapshots as possible, because spilled shots give corners. At corners all
  good headers go into the box and head at goal.
- Today: no plan from the eleven, handling is not looked at, and a header goes to a free team-mate further forward,
  whoever that is.

### The best dribbler just outside the box, two good tacklers in reach, no good shot
- It depends on the team-mates' positions, the time and the score. Going back to rebuild makes no sense: the tacklers will
  always be there.
- In this order: a ground pass to a forward who shoots well, for a snapshot; a high pass to a forward who heads well, for a
  header at goal or a headed pass to a better shooter; otherwise stall in the corner, or dribble on.
- A poor shooter against a good goalkeeper (dribbling 4, shooting 3, saving 4) does better to dribble past the goalkeeper and
  walk the ball in.
- Today: the score is not looked at, and neither stalling nor dribbling past the goalkeeper is known.

### The opponent has the ball with a defender in their own half
- First close the paths of ground passes to their good dribblers. Then mark.
- Push the defensive line up, so that their strikers, who rarely dribble well, are in range of a couple of tackles when they
  get the ball.
- Always watch forwards and wingers with pace 6 for long balls.
- If the ball cannot be won now, take positions that give better chances in the next actions: pass, movement, high pass, header.
- Today: lanes and distances count, but every receiver counts by position, not by dribbling, and pace behind the line is not seen.

### Their best dribbler runs at our box
- Rush them, to bring a better tackler in range. Above all when the nearest player tackles worse than the dribbler dribbles.
  Duels are for the best expected tackle.
- A poor tackler who is near may still tackle early for an injury, if the expected injury (the dribbler's resilience) is worth
  more than the expected booking (the referee's leniency).
- Standing next to a dribbler without a tackle also blocks passes.
- A great dribbler is rarely a great shooter, so the shot may be left free.
- Today: the best expected tackle is chosen and cards have a price. Injuries and resilience are not looked at.

## Round 2

### The plan before kick-off
- All four comparisons count: dribbling against tackling, heading against heading, pace against their defence, and shooting
  against their goalkeeper. No thresholds given.

### One goal behind, about 15 minutes left
- Press with everyone, and put more players forward. Not: worse shots, or skipping the build-up.

### One goal ahead, about 15 minutes left
- Lower risks and safer ground passes are fine, but there is always a plan to attack. Passing between the central defenders
  and the goalkeeper until the end is unsporting, and the CPU must not do it.
- Best is an attack that ends with a shot in the extra actions, so that no counter-attack can follow. Against good players
  that is not always possible.

### A high line against a fast forward
- First of all, do not give the long ball as an option: leave the fast forward offside. The forward can get out of it with the
  2f2 moves of the Movement Phase, or by going back to the halfway line.
- See it coming before the own defensive moves. If the long ball will be possible, drop back a little and put defenders near
  the hex where it would land.
- The goalkeeper moves up too, to use the free rush on a long ball. Only the goalkeeper's pace makes that possible:
  - target with pace 6: the goalkeeper controls the hexes within one times their own pace;
  - target with pace 5: within two times their own pace, because that forward needs two Movement Phases to reach an accurate
    long ball.
- The goalkeeper stands a little to the side of the target, and a little outside the box.
- Now: a defender's step is judged with the offside line it makes, so the last defender steps up when that leaves a forward
  offside and nobody drops behind the line. Free places in the box that a forward can reach in one run are a danger that
  defenders close. The goalkeeper comes out to about column 14 or 15 while the ball is far away and goes back when it is near.
- Not yet: the goalkeeper stands in the middle and not to the side of the target, and pace 5 and pace 6 forwards are treated
  almost alike.

## Round 3

### Attacking moves of a Movement Phase in the build-up
- All of them, and deception: dangerous wingers go wide to draw a defender; the best headers come within 15 hexes of the ball;
  players move to pull their markers out of the passing lanes.
- The best dribblers usually wait for the 2f2 moves. The defence has closed its lanes by then, and the dribblers free
  themselves afterwards. The player on the ball may wait too, if nobody can reach them.
- Condition: the player on the ball must be safe from tackles. A tackle that succeeds ends the phase before the 2f2 moves.
- Today: moves are chosen one by one for the best position now. Nobody is kept for the 2f2 moves on purpose.

### Snapshots against poor handling
- With three good headers (heading 5 or more) in the eleven: snapshot on sight, even with shooting 3 or less. Handling 2 usually
  comes with saving 5. The owner's estimate is about 16% for a goal and at least two in three for a corner, which is worth it.

### A duel in midfield
- With the attack ready for a counter: tackle even with tackling two or three below their dribbling.
- Ready means that one or two defensive moves were spent first: two attackers within ground-pass range of the place where the
  tackler would have the ball, and another within first-time-pass range if needed, so that the box can be reached for a snapshot.
- If the dribbler has good options ahead and there is no hurry (score, time): stand in front and close high-pass, long-ball
  and ground-pass paths.
- Today: the odds are weighed against the position after the duel, but no move prepares that position.

### Before any tackle: a way out for the ball (added after round 3)
- This holds for every tackle, not only for those against the odds.
- The likely winner of the ball must always have at least one way out:
  - give it to a good dribbler;
  - free it to a dribbler who can stay away from tackles;
  - play a high pass forward.
- What follows the tackle depends on the time and the score: counter-attack at once, or win the ball first and then see.

### Defending corners and high passes into the box
- Man to man, on the next hex: the best headers on their best headers.
- There are at most four header targets, so the attack also prepares a short pass for a snapshot. Mark that snapshot, not the
  pass: a good tackler within two hexes of its line. Heading does not matter for that player.

### Every attack has a plan (added after round 3)
- Each attack, of either team, always has a plan. The options are explored again as the defence reacts. Never just go forward
  blindly.
- Now: `TacticalBoard.Plan.cs` looks for the best chain of up to three passes, on the ground or in the air, to a player who can
  finish with a run into the box or a header. It does so again for every choice. A pass or a dribble is worth what can follow
  from there. The plan only changes for one that is clearly better, and the replay shows it.
- Not yet: the plan sees the defenders where they stand, and only guesses that their answer costs a part of it.

### A forward who can reach the box in one run (answered 27 December 2026)
- The question itself is wrong: if nobody can get in front of the forward in time, the line was already too deep.
- The defence must hold the offside line high enough that the striker does not reach the box in one run: the pace of their main
  shooter + 1 hexes in front of the box.
- Read as: box edge on column 12, so the line is on column 7 against pace 4, 6 against pace 5 and 5 against pace 6. The owner
  has not confirmed this reading yet.
- Before: the back four stayed on column 9.5. In `Care2` the line kept the rule at 68 of 664 passes that were played before the
  ball came near the box, kick-offs left out, and stood about 2 hexes in front of it.
- Now: `Tactic.HoldLine`. The line holds and only drops when the ball is within 2.5 columns of it. A place in the formation
  alone did not hold it (`Hold1`): one defender who steps up leaves nobody offside while another one is deep, so nobody did.
  Each of the four now pays for every column behind the line.

### A high pass in midfield: the header can be left (30 December 2026, the owner against Ted Lasso)
- The attacker plays the high pass where it lures one defender into the jump: the one who guards the forward behind. That
  forward then starts a run of two Movement Phases to the box, and nobody tackles in the first one.
- The owner's answer: do not challenge for the header. Use the free move of the high pass to put the best tackler next to that
  forward, let the header be won, and tackle when the ball gets there. Losing the header does not matter if it means that the
  best tackler meets a bad dribbler who is a lethal shooter.
- The example (13:58): Gaham, heading 6, against Denier, heading 5 and tackling 6. Mbenga, dribbling 2 and shooting 6, stood
  free. By the dice, Denier wins that header about 28% of the time and that tackle, from the front, about 80%.
- **The rule, as the owner put it later that day:** the defender leaves the header only if he can reach the runner before the snapshot
  is offered. If he cannot, he has to challenge for the header. Luring a defender out like this is the owner's own style, not a must.
- So before anybody jumps: who is the only one near a forward, and does he get there in time? Compare every jumper, and nobody, by
  the pitch after a won and after a lost header.
- Not yet: Ted and Mike send a defender to the ball by a fixed order, and always jump.

### The price of a lost ball (30 December 2026)
- The owner scored twice from balls that Ted Lasso lost with nobody back. Ted's price only looked at where the ball was lost.
- Counted from 10,035 lost balls in 479 full matches between managers, a goal within two and a half minutes: in front of the own
  goal 24 to 30 in 100, whoever is free. Beyond halfway 1 to 2 in 100 when at most one runner is free, and about 4 with three or more.
  Free means onside, with at most one opponent who can still get in front after one run each.
- Managers seldom punish an open defence. People do, so these numbers are a lower limit for a match against a person.
- Now, for Ted only: `CounterAttackPrice` and `TacticalBoard.FreeRunners`. Not yet: keeping more men back for it at a corner.
- After a loose ball the short pass goes six hexes, not eleven. Ted now knows that before he chooses the pass (8:29).
- A clearance is no longer fined for giving the ball away when it is about to be lost in front of the own goal anyway (8:29).

### To feet, into space and back to the goalkeeper (30 December 2026)
- 30:03 against Mike Bassett: a pass in front of Stewart, the left back, gave Mbenga a roll. To his feet it was clear, and from there
  he could have run with the ball to the same hex. **Rule:** no roll is given away for a place that the receiver can carry the ball to.
- 8:29 against Ted Lasso: the goalkeeper was nine hexes away and only six were allowed. The pass can still go back into space: the
  goalkeeper runs on to it and backs off with the ball. **Only** if he then has enough pace left to stay clear of every tackle.
  Otherwise the back pass is the wrong decision.

### A loose ball that is ours for certain (30 December 2026)
- A defender who picks up a loose ball ends the Movement Phase, and the moves that are left are lost (8:21: Sang fetched it with the
  first of five).
- **Rule:** when a defender is sure to get there in this phase, the first four moves prepare the attack that follows, and the ball is
  picked up with the fifth. Nobody may close the way of the one who fetches it.
- For Carletto: choose those four moves together, as a plan for the first pass after the pick-up.

### Before a tackle, and behind an attack (30 December 2026)
- The owner, 22:00: "I expect Murphy to win the following tackle, so I give him a passing option". A won tackle ends the phase, so the outlet has to
  move first. Moves for the defence can wait: after a lost tackle they are still there, and after a won one nobody needs them.
- A player who can be reached with a ground pass and has nobody in front of him but the goalkeeper is worth .2 goals. That is an estimate: in 10,035
  lost balls of the CPU matches there was hardly ever such a player, because no manager looked for him.
- With the ball the last man goes up as well, so there is less room behind when the ball is lost. Free moves in the final third are used for that by
  everybody who is behind the line, together (10:58, 17:48).

### Corners (30 December 2026)
- The owner, 17:48: "You have a 6 header in the box ... and you pass to Cuzman to snapshot." A header at goal is now worth what the dice of the game
  say: up to two players of each team jump, one point less from two hexes, and the goalkeeper saves or jumps, whichever is better for him.
- "This is too offensive. If I win the ball, you are dead." One man more stays behind than opponents who wait there onside, four at most.
  The best headers go up first, and whoever is left stays.

### First-time passes, runs and fouls (30 December 2026)
- A first-time pass goes a hex ahead of the receiver when it is just as safe there: he steps on to it before the ball comes (9:59).
- With nobody near, the free hexes are used (40:57). A mistake in the comparison had cost every run about four points.
- After a foul Ted compares playing on with the free kick, with the numbers the fouled player has now and the defenders who can still move.
  The free step does not go into the reach of a tackler. At 45+ Delgado was safe where he stood, and stepped two hexes towards Taylor.

### Headers, cards and the last action (30 December 2026)
- 13:53, the owner lured the centre back: "I tried to play the high pass to a hex where Denier would be lured to jump." Whoever jumps cannot move in the
  next phase. So the run while the ball is in the air and the choice of who jumps are weighed by the chance to win it and by what the attack can do when
  it is lost. Nobody has to jump. On that board the best header, Dionte, gets there and jumps with Denier.
- A straight red card costs Ted half a goal per whole match that is left. So a player with tackling 1 does not go in from behind in the fourth minute.
- With one added action left only a shot counts, because a run into the box leaves no action for the snapshot.
- While nobody can shoot, the goalkeeper's walks count half: the players in front of him have more to do (0:27).

### Throw-ins, tackles without moving and comparing ways to score (31 December 2026)
All of this is for Ted Lasso only, except the tackle without moving: every CPU was missing it, and that was a fault in the game.
- The owner: the taker comes from far away and dribbles well, and the nearest players stay to receive the ball. Ted's nearest three now stay.
- In 39 of Ted's 43 throw-ins in 144 matches nobody stood within the six hexes a throw goes, and the optional Movement Phase was never used. Now
  players come within reach first, and with nobody open the optional phase is played, unless it would use up the last action.
- The owner's order: a team-mate in reach, then a short throw into space that somebody picks up and keeps in the phase that follows, and only then the
  optional phase. After it the ball goes to a team-mate and back to the taker. Each throw is rated by the chance that the team still has the ball
  after the opponents have answered, and 7 in 10 is good enough to throw at once.
- A loose ball near the own goal that no opponent reaches in one run is the goalkeeper's: he goes towards it, and picks it up in the next phase.
- Kalla stood next to Paterson and ran away from the ball. Once a player was selected, the CPU's list only kept the places to run to, so [T] was
  never offered: all 1,547 tackles of 144 matches came after a run. People always had it. Now every CPU has it, and Ted compares it with a tackle
  from another hex and with only standing there. It is rare: 16 times in 144 matches a free defender of his stood next to the ball.
- Yaneva at the byline: his run and snapshot is worth 14 in 100, the cross for Pavlovic's header about 17 by Ted's own estimate, and the pass
  next to Ulisses, who shoots, 25. Ted only compared passes to feet. Now the space around team-mates close to the box counts as well.
- A snapshot at once leaves the shooter his run for the rebound. That is worth 1 to 2 in 100, so a run has to bring more than that.
- Whoever picks a loose ball up is chosen with the tackle that follows in mind.
- For Carletto: a goalkeeper with the ball at his feet outside the box runs back and picks it up by hand, and defenders come to offer him a pass.
- For Carletto: compare the pace of both players before a tackle from behind, and cover the better shooter first.

### Corners, penalties and tackles from behind (31 December 2026, Ted only)
- The owner, about a corner: "Ted is fully covering the short passes, but ignores the HP options." Ted thought his defenders could still run three
  hexes while the ball is in the air. At a corner nobody can. Now each defender's place also counts for the headers it stops, and most for the best one.
- The owner's plan for an own corner. The taker passes high well and heads, shoots and dribbles badly, because the others are needed in the box. The
  two best headers go near the penalty spot, and shooters with pace wait on the side of the kick for a short pass. Two headers and one shooter come first,
  because there are only six moves and the taker. "2 players back is not a catastrophe": two is the least that stays behind.
- Then Ted compares two chances: short pass, dribble and snapshot, with the block and the save, against high pass and header, with the defenders nearby
  and the goalkeeper. He can jump for every header up to five hexes away, three to run and two to jump. Ted had only counted two.
- When both are worth about the same he takes the header: it comes at once. Deciding again after the last move of three hexes is for Carletto.
- The owner, about a penalty in added time: "the whole defense could have lined up in the half way line. 5 players slightly higher and only the kicker
  on the spot." So it is in the last minutes. Before that the other five wait at the edge of the box for a rebound, which was not the owner's idea.
- A tackle from behind has to be clearly better than standing in the way: 0.1 goals at kick-off, 0.05 at half-time, nearly nothing at the end. A red card
  itself still costs half a goal per whole match. In 23 matches with one sending-off it was 0.53, from few goals.
- For Carletto: the goalkeeper comes out for a high pass against a weaker header, a player who beats a tackle goes on forward, and team-mates move for him.

### No running back and forth (30 December 2026)
- The owner: to run to the ball and come back with it is fine. Back and forth with the ball all the way, or without it all the way, is not
  acceptable: "it reveals that you do not know what you are doing".
- Now, for Ted only: nobody goes back to a place he left in the last three phases while the same team attacks and the ball is within seven hexes
  of where it was. When the ball has gone somewhere else, there is a reason to go back.

### Who reacts in defence (30 December 2026)
- Built for Ted: with fewer than three outfield players behind the ball, each defender is rated by his chance to get to the player on the ball before
  the last run and the shot. His pace counts as much as his place, so it is not always the last man. Who has no chance any more waits.
- Built for Ted: a defender's move is compared with staying where he is, so whoever already stands well in the way stays there.
- No fixed rule that the last man goes first. A move goes to whoever can really stop the attack: the run, the shot, a tackle, the
  free man. That is often somebody near the ball, and sometimes the last man.
- Now, for Ted only: the free hex at a first-time pass is chosen by what it does to the pass and to the shot that follows.

### Still to ask
- What does "strange positioning" look like? One example from any match. The owner asked to be reminded later.

## Mistakes the owner should not have to find (27 December 2026)

The league only shows which CPU beats another CPU. A mistake that all of them make is never punished. So the recordings are
searched for bad play, and every change is played against the CPU without it. Counts per match come from 201 matches of the
league `Full`, before the changes above:
- a shooter left free while defenders close by mark nobody: 1.5;
- one defender 1 to 3 hexes behind the line who keeps forwards onside, and the ball or a shot follows: 0.55;
- the ball given to a weak dribbler who is soon tackled, with a safer player free: 0.15;
- a weak dribbler who runs into a strong tackler: 0.09.

About 40% of the goals followed a long ball. Of 209 long balls that landed in reach of the goalkeeper none became a goal. Of
898 others 108 did. The goalkeeper stood on column 16 nearly all the time.

What the comparisons showed so far. Every match is a full one; "chances" is expected goals for minus against, per match.
- `Line2`, 96 matches, 48 for each manager: the new defending has +0.21 ± 0.16 chances and 1.48 points a match, the CPU
  without it -0.30 ± 0.15 and 1.15. Against each other they won 8 and 6 of 16, so this is a sign and not a proof.
- Free shooters did not become fewer: 0.71 a match with the new defending, 0.65 without. In 25 of 27 looked at, where the
  shooter had the ball and nobody was goal-side, no defender could have got in between any more. The mistake is made earlier,
  with a line that is too high.
- `Line3`, 72 matches: a deeper line had the best chances (+0.19 ± 0.17 against -0.17 ± 0.18 for the high one). The
  difference is about one and a half times its error. The back four now stays deeper (`Tactic.LineDepth`).
- Long balls went from 7.3 a match in `Line2` to 4.3 in `Line3`. Two things changed in between: a pass that may miss its target
  is worth less (`LongBallArrives`), and three of the four managers had a deeper line. How much each did is not known.
- 1350 ground passes in `Line2`: in midfield, with an opponent within 6 hexes, the receiver's side lost the ball in 45 to 81%
  of the cases by the end of the next Movement Phase. With nobody within 6 hexes it was 3% for dribbling 3 and better.
- `Care1`, 80 matches, 32 for each manager: `BallSafety` 5 took 1.75 points a match and +0.16 ± 0.19 chances, the values of the
  best manager of the league `Full` 1.53 and +0.24 ± 0.18, the normal values 1.12 and -0.11 ± 0.16. Too close to choose, so
  they play each other again before the normal values change.
- `Care2`, 72 matches, 36 for each manager, the same question again. `BallSafety` 5: 1.72 points and +0.39 ± 0.17 chances.
  `BallSafety` 5 with the other values: 1.64 and +0.27 ± 0.16. The normal values: 1.14 and -0.18 ± 0.18. The other values
  alone: 0.81 and -0.48 ± 0.16, so what they showed in `Care1` was luck. `Tactic.BallSafety` 1 is now what 5 was. A manager
  saved before 27 December plays more carefully than it did when it won.
- Care everywhere broke the owner's rule about risks near the goal, so the extra care now fades towards the opposing box.
  `Care3`, 72 matches, 36 for each manager: this version 1.50 points, almost no extra care (`BallSafety` .2) 1.56, care nearly
  everywhere 1.11, bolder near the goal 1.22. The chances were equal for all four.
- Care against no care directly, by pairs of matches with the same dice: -0.02 ± 0.10 (`Care1`, 4 pairs), +0.49 ± 0.14 (`Care2`,
  24 pairs), +0.06 ± 0.15 (`Care3`, 12 pairs). So it is not proven that care wins more. It stays because it does not cost
  anything and the owner's complaint became rarer in `Care3`: 0.06 risky passes a match against 0.17, few cases.
- `Hold2`, 60 matches, 40 for each manager, the owner's back line against the deep one: 1.43 points with the rule, 1.35 with the
  rule held more firmly, 1.32 deep. Chances -0.09 ± 0.21, -0.01 ± 0.16 and +0.10 ± 0.19, free shooters 0.80, 0.85 and 0.80 a
  match. No difference that can be seen. With the rule the line was high enough at 147 of 191 passes, deep at 11 of 220. It
  stays because it is how the owner defends, not because it won. 2.18 goals a match.
- The goalkeeper dropped the ball and started a Movement Phase with a forward in reach 14 times in 132 matches (`Care3`, `Hold2`),
  was tackled 11 times and 4 goals followed. The danger of a tackle was not counted for the goalkeeper (`MoveValue`). Now it is:
  11 drops in `Now1`, no tackle.
- `Now1`, 24 matches, everything above against the CPU without the held line and the care: 6 won, 7 drawn, 11 lost, 1.04 points
  to 1.67, -0.22 ± 0.25 by pairs of matches. Too few to call it weaker, and no sign that it is stronger. Risky passes 0 against
  0.04 a match, runs into a tackle 0 against 0.17. 1.92 goals a match.
- Where free shooters come from, 202 cases in `Line3` and `Care1`: in 112 no defender moved between the reception and the shot,
  and in 99 nobody was goal-side at the reception. About half began with a loose ball or a long ball behind the defence. The
  space has to be covered before that ball is played. Chasing the shooter comes too late.

## Carletto, round 1 (1 January 2027, from the owner's interview)

He plays as Ted does. Everything below is only his (`QuickManager.IsCarletto`), and Mike and Ted stay as they are.
- Draft: a 6 counts extra in the role where it helps, a good dribbler (5 or more) is taken when one is found, the quicker one first. Before each pick he also
  counts what the other manager loses when that player is gone. Without a good dribbler he looks for headers, quick wingers and high passers.
- In 40 simulated drafts against the shared draft, 103 good dribblers started for him and 42 for the other team. Starters with a 6: 126 and 126.
- Ending the half: he offers, and accepts, when no goal is possible even if everything works, counted in high passes of 15 hexes and a shot or header at the
  end. When he wins with the whistle he always does. Mike and Ted are asked too, and always play on.
- The opponents' finishers (shooting 5 or more) who do not have the ball: the line steps up and leaves them offside, or a marker stays next to them. Waiting
  behind the line still counts when a runner with the ball can put them onside.
- Free kicks that a high pass can bring to the penalty spot. A shot is allowed up to four hexes outside the box. Then the best shooter and the best high
  passer stand over the ball, and the one with the better kick takes it. Two headers wait onside, one or two shooters wait for the short pass.
  Headers at goal are only possible from column 13, so a high line takes them away.
- Defending it: what the shot, the headers and the pass to a shooter are still worth decides each of the six moves. The goalkeeper goes to the middle of the
  goal line. Before, every CPU goalkeeper skipped both of his moves at a set piece, and Mike's and Ted's still do.

### The owner's verdicts on the first night league (2 January 2027)

288 matches: clearly better than Mike (85 won, 37 drawn, 22 lost), level with Ted (50, 45, 49). From the owner's comments on five moments, only for Carletto:
- Throw-ins near his own goal: the goalkeeper comes close in both phases and can be thrown to. The code left him out as a mover, as a receiver and as a
  safe throw.
- Running back: a run of three hexes or more costs more for a slow player or a weak tackler. On the board of match 253 Ted still sends Pavlovic.
- A goalkeeper in his box can dive at a dribbler up to three hexes away in his own column. That is now counted on every run, and a shot at once is taken
  unless a run brings clearly more.
- A ball into space outside the box is no longer valued as if the receiver could shoot when he gets there. At a free kick a header into space counts.
- One of those who stay behind at a free kick marks the finisher left upfield. He could not be sent there before: places further than 15 hexes from the ball
  were never looked at.

## Order of work

Written: the score and the clock, corners from spilled saves, headers to the right player, courage near the goal,
the best shooting angle, the two-hex block, and a plan for every attack. The verification list is in
`Assets/Editor/FeatureTests/QuickManager/Verification.md`.

Next, by expected effect:
1. Movement Phase in the build-up: the best dribblers wait for the 2f2 moves, headers come within 15 hexes, wingers go wide.
2. Defence: close passes to good dribblers first, foresee long balls to fast forwards, leave them offside, goalkeeper up.
3. Before any tackle, give the likely winner a way out: a good dribbler, a dribbler away from tackles, or a high pass
   forward. The time and the score decide between an immediate counter-attack and keeping the ball.
4. Man-marking of headers at corners, and a tackler for the short pass that sets up a snapshot.
5. A plan from the eleven before kick-off.
6. Injuries against bookings, stalling in the corner, dribbling past the goalkeeper, the last attack in the extra actions.
