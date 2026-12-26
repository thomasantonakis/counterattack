# CPU inputs that the game accepts

Found by the CPU match player (Trello card 315), seed 1.

- With assistance on, a free-kick shot needs [S] twice. After the first press the free kick listed no action, so a CPU taker waited forever. The second press is now listed as the confirmation.
- When a shot was still available from open play, the shot manager listed that second press too. Its copy came first and was refused, because the free kick owns the input. The shot manager now lists nothing until the shot starts, as its instructions and key handling already did.
- The kick-off taker click and the shot target click worked but were never marked as used, so the CPU logged them as rejected.

- A pass chosen from a free kick was listed by the pass manager, but the free kick still owned the instruction, so the CPU's target click was refused for ever. Those passes may now answer while a free kick is being taken.

- The goalkeeper's free move runs inside a dribble step. When it ended it marked all movement as finished, so [X] could end the dribble a frame early and leave the step without a player (an exception). The step now stays marked as moving.

- After a CPU chose to run or to collect the ball, its list was locked to that run. In the penalty area the game offers a snapshot between the steps, but [S] was filtered out, so no CPU could shoot during a run with pace left. A snapshot is now a new choice, next to the further steps and [X].

- [ ] EditMode category `CpuInputAcceptance`: 11 cases
- [ ] PlayMode category `CpuInputAcceptance`, both attacking directions
