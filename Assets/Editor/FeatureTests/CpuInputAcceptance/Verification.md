# CPU inputs that the game accepts

Found by the CPU match player (Trello card 315), seed 1.

- With assistance on, a free-kick shot needs [S] twice. After the first press the free kick listed no action, so a CPU taker waited forever. The second press is now listed as the confirmation.
- When a shot was still available from open play, the shot manager listed that second press too. Its copy came first and was refused, because the free kick owns the input. The shot manager now lists nothing until the shot starts, as its instructions and key handling already did.
- The kick-off taker click and the shot target click worked but were never marked as used, so the CPU logged them as rejected.

- A pass chosen from a free kick was listed by the pass manager, but the free kick still owned the instruction, so the CPU's target click was refused for ever. Those passes may now answer while a free kick is being taken.

- The goalkeeper's free move runs inside a dribble step. When it ended it marked all movement as finished, so [X] could end the dribble a frame early and leave the step without a player (an exception). The step now stays marked as moving.

- After a CPU chose to run, its list was locked to that run. In the penalty area the game offers a snapshot after every step, but with pace left [S] was filtered out, so no CPU could shoot before its pace had run out. The snapshot is now a new choice, next to the further steps and [X].
- The planner gives every shot on offer a high bonus, so with [S] listed the CPU would shoot after its first step in the box, from any angle. With pace left it now compares the expected goals of the snapshot with those of carrying on, which count the chance of losing the ball first. Carrying on is the best next step, because [X] ends the run. A chosen snapshot also ends a dribble route that was planned before.
- Without pace left the choice between [S] and [X] is as before.

- [x] EditMode category `CpuInputAcceptance`: 18 passed
- [x] PlayMode category `CpuInputAcceptance`: 12 passed, both attacking directions
