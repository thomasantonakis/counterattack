# Online shootout scoreboard

- [x] The guest and spectator see both the regular-time score and shootout goal counters.
- [x] Pending, scored and missed kicks use the authored dot colors, and both rows advance together into sudden death.
- [x] The clock is visible before penalties and hidden while the penalty dots are shown.
- [ ] Verify the scoreboard and main-menu version in packaged EOS clients.

`OnlineShootoutScoreboardPlayModeTests` reproduced missing dots for both roles
in run `20261130T173156749Z` and passed both cases in `20261130T173426357Z`.
`OnlineSpectatorRoomWireEditorTests` passed all five cases in
`20261130T173556221Z`. Native XML is under `TestResults/GameplayRegression/Runs/`.
