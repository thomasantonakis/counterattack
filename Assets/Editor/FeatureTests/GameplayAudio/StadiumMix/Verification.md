# Stadium mix verification

- Run PlayMode fixture `GameplayStadiumMixPlayModeTests`. It covers both attacking
  directions, the baseline and zone transitions, the attacking-box chant gate,
  both scoring stands, kickoff and duel continuity, and natural, save and penalty
  fades with owned silent clips.
- In the packaged game, check the main-menu version, both match-type stand
  balances, and perceived loudness across real walla and chant changes. Score
  for both sides, let the post-goal chant play through kickoff, and verify
  the mix across open play, attacking final-third and box entries, saves,
  off-target headers and shots, and a penalty award.
- In a paired match, verify the host starts the scoring stand chant on the
  walk-back and the guest starts it on the replicated post-goal kickoff setup.

Unity 6000.5.3f1 compiled cleanly. The focused PlayMode fixture passed 8 cases,
with zero failures or skips. Native results and per-case progress are under
`TestResults/GameplayRegression/Runs/20261207T175141728Z/`. Packaged listening,
paired Online presentation and the packaged main-menu version check are pending.
