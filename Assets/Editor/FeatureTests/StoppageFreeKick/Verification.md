# Free kick after the added-actions roll

A foul that ends the action in a final third after regulation time needs three things in order: the added-actions roll, the Final Third moves, the free kick. The free kick waited only for the dice, not for the result panel to close, so it started before the Final Third moves and both asked for input. Found by the CPU match player (Trello card 315), seed 1, end of the first half.

The same wait is used by the outside-box goalkeeper handball, the held save, the penalty and the out-of-bounds restart, so they were corrected together.

- [ ] PlayMode category `StoppageFreeKick`, both attacking directions
- [ ] Related: PlayMode `DecisionTimingPlayModeTests.StoppageManualReview`
