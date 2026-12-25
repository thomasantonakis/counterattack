# CPU inputs that the game accepts

Found by the CPU match player (Trello card 315), seed 1.

- With assistance on, a free-kick shot needs [S] twice. After the first press the free kick listed no action, so a CPU taker waited forever. The second press is now listed as the confirmation.
- When a shot was still available from open play, the shot manager listed that second press too. Its copy came first and was refused, because the free kick owns the input. The shot manager now lists nothing until the shot starts, as its instructions and key handling already did.
- The kick-off taker click and the shot target click worked but were never marked as used, so the CPU logged them as rejected.

- [ ] PlayMode category `CpuInputAcceptance`, both attacking directions
