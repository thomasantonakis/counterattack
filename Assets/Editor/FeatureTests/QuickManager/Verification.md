# Quick manager

A CPU manager for unattended matches. It answers at once from numbers instead of the normal search, and only ranks actions
the game itself lists as legal. Used only when a team is given a `ManagerTactics` in `CpuMatchOptions`; normal play is unchanged.

- `ManagerTactics`: one multiplier around 1 per `Tactic`. This is what a league keeps, breeds and drops.
- `TacticalBoard`: one number for how promising the position is for the team in attack.
- `QuickManager`: picks the action, and moves the player who changes that number most, one move after another.

- [x] EditMode category `QuickManager`: 18 passed
- [x] PlayMode, by name: `QuickShortMatch(1..3)`, `QuickFullMatch(1)`

Known weaknesses: too many fouls, red cards and injuries. Two of three full matches were abandoned with fewer than 7 players. There are also far more goals than real football. Moves are chosen one by one, so
combinations of two moves are not seen.
