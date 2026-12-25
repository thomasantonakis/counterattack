# Quick manager

A CPU manager for unattended matches. It answers at once from numbers instead of the normal search, and only ranks actions
the game itself lists as legal. Used only when a team is given a `ManagerTactics` in `CpuMatchOptions`; normal play is unchanged.

- `ManagerTactics`: 21 multipliers around 1. This is what a league can keep, breed and drop.
- `TacticalBoard`: one number for how promising the position is for the team in attack.
- `QuickManager`: picks the action, and moves the player who changes that number most, one move after another.

- [ ] EditMode category `QuickManager`
- [ ] PlayMode, by name: `QuickShortMatch`, `QuickFullMatch` (whole matches, minutes each)
