# High pass that nobody can reach

An inaccurate high pass can land where no player may jump. The Movement Phase that follows still counted the ball as
the attack's, so a defender who arrived beside it was offered a tackle on nobody and the match stopped after the roll.
The ball is now loose, as after a long ball, and the defender rolls to win it.

- [x] EditMode: `UnreachedHighPassTests`, both directions. They fail without the change. The team that played the pass gets a Movement Phase and nothing else.
- [x] Found by an unattended CPU match (`QuickFullMatch(1)`).
