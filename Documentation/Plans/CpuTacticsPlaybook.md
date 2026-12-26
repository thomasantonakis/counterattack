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
- Today: the offside line is only read, never used on purpose. Long-ball targets are not foreseen in defence.
