# Free-kick save continuation

- Run the PlayMode fixture `FreeKickSaveContinuationTests`.
- Aim an outside-box free kick in both attacking directions and resolve a save
  followed by a successful handling roll.
- Verify that the goalkeeper has possession and that the instruction and
  decision context offer Quick Throw and Final Thirds.
- Verify that each keyboard choice advances to its distribution phase.

The four cases reproduced the empty prompt before the fix and passed afterward.
Native XML is under `TestResults/GameplayRegression/Runs/` in
`20261212T181205377Z` (before) and `20261212T181317669Z` (after).
