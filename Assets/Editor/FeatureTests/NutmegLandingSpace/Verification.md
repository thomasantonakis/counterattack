# Where a nutmeg leads

The owner's rule, 29 December 2026:

- The dribbler needs 2 more pace, and one of the three hexes around the defender that the dribbler does not touch must be free.
- Those hexes may also be in the goal the dribbler attacks (`isInGoal`), also just outside the post. The own goal never counts.
- After the nutmeg the dribbler must go to one of them. Stepping into the goal scores. The goalkeeper can be nutmegged too.

`GetNutmegLandingHexes` answers for the offer and for the choice. Before, the offer counted goal hexes and the choice left them out,
unless the dribbler already stood on the goal line. A nutmeg won against a defender on the goal line, with the goalkeeper beside
that defender, left nowhere to go, and the match froze. The same could happen in front of the own goal.

- [x] `NutmegLandingSpaceTests` (EditMode, 10 cases, each in both directions): 5 failed before the change, 10 passed after it
- [x] `NutmegIntoGoalPlayModeTests` (PlayMode, 4 cases): the moment that froze, played with real keys, clicks and dice. All 4 failed
  before the change, all passed after it
- [ ] By hand: win a nutmeg on the goal line and step into the goal
