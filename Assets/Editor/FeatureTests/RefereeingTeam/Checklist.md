# Refereeing team verification

- [ ] Run `RefereeingTeamTests` for both end-specific offside display lines.
- [x] Run PlayMode category `ShootoutOfficialsPositions` for both goals. Check the waiting keeper mirrors the goal-line assistant, keepers can swap or take a kick, and R4 reaches `(0, -13)` after the shootout.
- [ ] Run `RefereeingTeamPlayModeTests` in the authored Room for both shootout ends and live header and restart tracking.
- [ ] Verify lane parity, halftime and goal reset.
- [ ] Verify referee routing, blocked destinations and kickoff sidesteps.
- [ ] Verify pass selection and confirmation through officials in offline and online Room.
- [ ] Verify referee name hover, card toggle and kit in Room.

Unity compiled with zero errors. The focused shootout run passed 4 cases with
zero failures or skips. Native results are in
`TestResults/GameplayRegression/Runs/20261207T065706901Z/results.xml`.
