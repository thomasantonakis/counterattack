# Penalty taker already on the penalty spot

The ball came to the penalty spot only together with a taker who had to walk there. If the chosen taker already stood on the
spot, the ball stayed where the foul happened, the last [Enter] of the setup was refused, and the match could not go on.
Found in a CPU league match. It happens to people too.

- [x] PlayMode category `PenaltyTakerOnSpot`, both attacking directions: the ball comes to the taker, who is the last to have
  touched it, and the third confirmation starts the penalty. Both fail without the change.
- [ ] `OnlinePenaltyPlayModeTests`, a taker who has to walk to the spot. It cannot run on `master` at the moment: the shared panel
  fixture (`RoomResolutionPanels`) does not match the current Room scene. Run it where that fixture is refreshed.
